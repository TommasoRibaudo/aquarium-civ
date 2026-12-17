// #862 (docs/design/animation-specs.md B84.a-f): CampLife's side of the market plaza. In a town with a plaza it decides which market beat
// starts (the D rules as the village's: life uses take free time; the stallholders' setting out and packing up are their own work at 8 h
// and 16 h), works out the spots from the plaza's stalls (SimLayout.PlazaStallSpots, the same the box draws), chains a shopper's browse into
// a buy, and draws what the beats hold: the crate and the goods dots on a counter, an item in a hand, the coin, the fruit. The stall goods
// (StallProps) are bare before the setting out and after the packing up. The scenes are pure builders in View/Beats/MarketScenes.cs.
// Cheats: the "Market plaza (#862)" block in SliceDebugPanel.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsMarketUse(CampUse u) => u >= CampUse.StallSetOut && u <= CampUse.StallUnder;
        const int ThingPlaza = ThingVillageBase + 400, ThingStallBase = ThingVillageBase + 410;

        /// <summary>#862: is each stall's goods out on the counter (set out this morning, not packed up yet)? By the plaza stall's index.</summary>
        readonly bool[] stallOut = new bool[5];
        long stallDay = long.MinValue;
        /// <summary>#862: shoppers who browsed today and buy next (key → the stall they buy at).</summary>
        readonly Dictionary<int, int> buyNext = new();
        /// <summary>#862: shoppers whose buy is done today (key), and those whose carry home has been decided.</summary>
        readonly HashSet<int> boughtToday = new(), carryDecided = new();

        /// <summary>#862: is stall <paramref name="i"/>'s counter bare now (before the setting out, after the packing up)? StallProps asks.</summary>
        public bool StallBare(int i) => PlazaNow(out _, out _) && i >= 0 && i < stallOut.Length && !stallOut[i];

        /// <summary>#862: the plaza (a town's) and its stalls as drawn: the counter's middle and its customer side.</summary>
        bool PlazaNow(out Lot plaza, out List<(Vector2 counter, Vector2 front)> stalls)
        {
            plaza = null; stalls = null;
            if (sim == null || sim.State.era != Era.Town || sim.Settlement == null) return false;
            plaza = sim.Settlement.Plaza();
            if (plaza == null) return false;
            stalls = new List<(Vector2, Vector2)>();
            foreach (var (at, yaw, _) in SimLayout.PlazaStallSpots(sim.Settlement, plaza, sim.Settlement.PlazaStallCount(plaza)))
                stalls.Add((at, new Vector2(-Mathf.Sin(yaw * Mathf.Deg2Rad), -Mathf.Cos(yaw * Mathf.Deg2Rad))));
            return true;
        }

        Vector2 HallDoor(Lot plaza)
        {
            foreach (var l in sim.Settlement.Lots) if (l.kind == LotKind.Market && !l.retired) return MarketLooks.HallDoor(l, MarketLooks.Now(sim.Settlement, sim.State.era)); // #922: CT2's door is in its end
            return new Vector2(plaza.doorX, plaza.doorZ);
        }

        /// <summary>The plaza stall whose stallholder this is (MindStall at the plaza: the slot's stall, as PeopleView seats them).</summary>
        static int StallOf(in PersonActivity a, int n) => n <= 0 ? 0 : Mathf.Abs(a.slot) % n;

        int HolderAt(IReadOnlyList<PersonActivity> acts, int stall, int n)
        {
            foreach (var a in acts)
                if (a.kind == ActivityKind.MindStall && a.place.kind == PlaceKind.Plaza && !a.moving && StallOf(a, n) == stall && Mathf.Abs(a.slot) < n // #979: the stall's own holder, not a second one sharing it (a plaza with fewer stalls than holders)
                    && !byKey.ContainsKey(a.who.Key) && At(a.who.Key).HasValue) return a.who.Key;
            return Nobody;
        }

        /// <summary>The first stall with produce on it (the fruit stall; -1: none, so the kids never reach at an empty stall).</summary>
        int FruitStall(int n)
        {
            for (int i = 0; i < n; i++) { var st = TownStalls.StockFor(sim, i, n); if (st.produce > 0 && !StallBare(i)) return i; }
            return -1;
        }

        static float Hash(long day, int key, int salt) => BeatHash.U01((int)(day & 0x7fffffff), key, 8620 + salt);

        // ================================================================== each frame in a town (called from StepVillage)
        /// <summary>The stalls' state for the day and the chained buys: runs even with only the cheats on.</summary>
        void KeepMarket(IReadOnlyList<PersonActivity> acts, float time)
        {
            StallProps.Bare = StallBare;
            if (!PlazaNow(out _, out var stalls)) return;
            if (now.day != stallDay)
            {
                stallDay = now.day; buyNext.Clear(); boughtToday.Clear(); carryDecided.Clear();
                for (int i = 0; i < stallOut.Length; i++) stallOut[i] = Hour >= 8.6f && Hour < 16.4f; // a box opened mid-morning finds them out
            }
            // nobody free to set out or pack up: it is done off the plaza's view by 9 h / 16.8 h
            for (int i = 0; i < stallOut.Length; i++)
            {
                if (!stallOut[i] && Hour >= 9f && Hour < 16f && !ThingBusy(ThingStallBase + i)) stallOut[i] = true;
                if (stallOut[i] && (Hour >= 16.8f || Hour < 7.5f) && !ThingBusy(ThingStallBase + i)) stallOut[i] = false;
            }
            // a browse ends: that shopper buys next, at the stall they looked at last
            var done = new List<int>();
            foreach (var kv in buyNext)
            {
                if (byKey.ContainsKey(kv.Key)) continue;
                if (!StallFree(kv.Value % stalls.Count, kv.Key)) continue; // #885: one buyer at a stall at a time (two stood on one spot); this one waits its turn
                done.Add(kv.Key);
                if (!(At(kv.Key) is Vector2 p)) continue;
                var (counter, front) = stalls[kv.Value % stalls.Count];
                int h = HolderAt(acts, kv.Value % stalls.Count, stalls.Count);
                bool haggle = Hash(now.day, kv.Key, 1) < MarketScenes.HaggleShare;
                var s = MarketScenes.Buy(kv.Key, p, h, h != Nobody ? At(h).Value : counter, counter, front, haggle, time);
                Add(Thing(s, ThingStallBase + kv.Value % stalls.Count));
                boughtToday.Add(kv.Key);
            }
            foreach (int k in done) buyNext.Remove(k);
        }

        /// <summary>Starts a market use when one is due (true: started).</summary>
        bool TryMarket(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            if (!PlazaNow(out var plaza, out var stalls)) return false;
            // B84.a: setting out at 8 h, packing up at 16 h (work: the stallholders' own)
            if (h >= 8f && h < 9f || h >= 16f && h < 16.8f)
            {
                bool pack = h >= 16f;
                for (int i = 0; i < stalls.Count && i < stallOut.Length; i++)
                {
                    if (stallOut[i] != pack || ThingBusy(ThingStallBase + i)) continue;
                    int k = HolderAt(acts, i, stalls.Count);
                    if (k == Nobody) continue;
                    if (TrySetOut(k, i, pack, plaza, stalls, time) == null) return true;
                }
            }
            // B84.b/c: a shopper at the plaza browses (then buys, KeepMarket)
            foreach (var a in acts)
            {
                if (a.kind != ActivityKind.Shop || a.place.kind != PlaceKind.Plaza || a.moving || byKey.ContainsKey(a.who.Key)) continue;
                if (boughtToday.Contains(a.who.Key) || buyNext.ContainsKey(a.who.Key) || HeldElsewhere(a) || !(At(a.who.Key) is Vector2 p)) continue;
                if (TryBrowse(a.who.Key, p, acts, stalls, time) == null) return true;
            }
            // B84.d: 1 trip home in 3 is shown to someone met on the way
            foreach (var a in acts)
            {
                if (a.kind != ActivityKind.Carry || a.prop != Prop.Basket || !a.moving || a.from.kind != PlaceKind.Plaza || byKey.ContainsKey(a.who.Key)) continue;
                if (!carryDecided.Add(a.who.Key) || Hash(now.day, a.who.Key, 2) >= MarketScenes.ShowShare) continue;
                if (TryCarry(a.who.Key, a, acts, false, time) == null) return true;
            }
            // B84.e: the kids at the fruit stall, mornings and the rest day (sometimes); at most one group
            bool rest = planner.IsRestDay(now.day);
            if ((h >= 9f && h < 12f || rest && h >= 10f && h < 16f) && !ThingBusy(ThingPlaza) && Roll(CampUse.StallKids) < Sometimes && LifeOk(CampUse.StallKids) && !doneToday.Contains(CampUse.StallKids))
            {
                // B84.e: most days they hang about the fruit stall; 1 in 4 they play tag round the stalls, 1 in 4 under a counter
                float pick = Hash(now.day, 0, 6);
                if (TryStallKids(acts, time, false, pick < 0.5f ? 0 : pick < 0.75f ? 1 : 2) == null) return true;
            }
            return false;
        }

        /// <summary>[est] How far apart along the hall's front the stallholders lift their crates.</summary>
        const float DoorStep = 0.08f;

        string TrySetOut(int holder, int stall, bool pack, Lot plaza, List<(Vector2 counter, Vector2 front)> stalls, float time)
        {
            var (counter, front) = stalls[stall];
            // Sign-off merge 2026-12-03: two stallholders setting out at once both lifted their crates on the one door spot (PeopleViewTests
            // "no two dolls stand on the same spot"); each stall's crate is lifted a step apart along the hall's front.
            var door = HallDoor(plaza); var toPlaza = new Vector2(plaza.x, plaza.z) - door;
            var along = toPlaza.sqrMagnitude > 1e-6f ? new Vector2(-toPlaza.y, toPlaza.x).normalized : Vector2.right;
            door += along * ((stall - (stalls.Count - 1) * 0.5f) * DoorStep);
            var s = MarketScenes.SetOut(holder, At(holder).Value, door, counter, front, pack, time);
            StallProps.ShowStock = false;
            stallOut[stall] = !pack; // the stall's goods (StallProps) follow at its next look; meanwhile the scene's own dots show the lifts
            Add(Thing(s, ThingStallBase + stall));
            doneToday.Add(pack ? CampUse.StallPackUp : CampUse.StallSetOut);
            return null;
        }

        string TryBrowse(int shopper, Vector2 at, IReadOnlyList<PersonActivity> acts, List<(Vector2 counter, Vector2 front)> stalls, float time)
        {
            int n = stalls.Count, first = (int)(Hash(now.day, shopper, 3) * n) % n, two = Hash(now.day, shopper, 4) < 0.5f ? 2 : 1;
            var picks = new List<(Vector2, Vector2)>(); var holders = new List<int>(); var hAt = new List<Vector2>();
            int last = first;
            var pickedAt = new List<int>();
            for (int k = 0; k < two; k++)
            {
                int i = (first + k) % n;
                if (!StallFree(i, shopper)) continue;
                picks.Add(stalls[i]); pickedAt.Add(i);
                int h = HolderAt(acts, i, n);
                holders.Add(h); hAt.Add(h != Nobody ? At(h).Value : stalls[i].counter);
                last = i;
            }
            if (picks.Count == 0) return "every stall busy";
            var s = MarketScenes.Browse(shopper, at, picks, holders, hAt, time);
            Add(Thing(s, ThingStallBase + first));
            if (s != null) foreach (int i in pickedAt) browsing.Add((s, i));
            // #1013 (B7): they buy if the stall has food for the basket: a thin stall (a lean winter) more often sends them home with nothing
            var st = TownStalls.StockFor(sim, last, n);
            if (Hash(now.day, shopper, 5) < Mathf.Max(st.produce, st.bread) / (float)TownStalls.MaxLevel) buyNext[shopper] = last;
            return null;
        }

        /// <summary>polish-p9 resume (PeopleViewTests.ADay: a buyer and a browser on one counter front): the browses in play and every stall
        /// each one visits (a browse claims only its first stall as its thing).</summary>
        readonly List<(CampScene scene, int stall)> browsing = new();

        /// <summary>No scene stands at stall <paramref name="i"/>'s front now: none holds it as its thing and no other shopper's browse visits it.</summary>
        bool StallFree(int i, int who)
        {
            if (ThingBusy(ThingStallBase + i)) return false;
            browsing.RemoveAll(b => !scenes.Contains(b.scene));
            foreach (var (sc, st) in browsing) if (st == i && !sc.keys.Contains(who)) return false;
            return true;
        }

        string TryCarry(int shopper, in PersonActivity a, IReadOnlyList<PersonActivity> acts, bool force, float time)
        {
            if (!(At(shopper) is Vector2 at)) return "the shopper isn't shown";
            var home = planner.HomeOf(a.who);
            Vector2 door = at + Vector2.right * 0.8f;
            if (!home.IsNone && planner.Positions.TryGetPosition(home, out float hx, out float hz)) door = new Vector2(hx, hz);
            int other = VGrown(acts, Vector2.Lerp(at, door, 0.4f), force, new[] { shopper });
            if (other == Nobody && !force) return "nobody to show";
            var s = MarketScenes.CarryHome(shopper, at, door, other, other != Nobody ? At(other).Value : default, time);
            Add(Thing(s, 0));
            doneToday.Add(CampUse.ShopCarry);
            return null;
        }

        /// <summary>#862 "Kids at the stalls now" takes turns: the fruit stall, tag round the stalls, under a counter (B84.e).</summary>
        static int kidsCheatTurn;

        /// <summary>B84.e: the kids at the plaza. <paramref name="what"/>: 0 at the fruit stall (shooed or given one), 1 tag round the stalls, 2 under a counter.</summary>
        string TryStallKids(IReadOnlyList<PersonActivity> acts, float time, bool force, int what)
        {
            if (!PlazaNow(out var plaza, out var stalls)) return "no market plaza ('Plaza now' in a town first)";
            if (what == 1) return TryStallTag(acts, time, force, plaza);
            if (what == 2) return TryStallUnder(acts, time, force, stalls);
            int fruit = FruitStall(stalls.Count);
            if (fruit < 0) return "no stall with fruit on it (the kids never reach at an empty stall)";
            var (counter, front) = stalls[fruit];
            var c = new Vector2(plaza.x, plaza.z);
            plaza.Front(out float fx, out float fz);
            var open = new Vector2(fx, fz); var across = new Vector2(-fz, fx);
            var edge = c + open * (plaza.d * 0.5f - 0.04f);
            var kids = VKids(acts, edge, 3, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            var seats = new List<Vector2>();
            for (int i = 0; i < kids.Count; i++) seats.Add(edge + across * ((i - (kids.Count - 1) * 0.5f) * 0.07f));
            int h = HolderAt(acts, fruit, stalls.Count);
            if (h == Nobody && force) h = VGrown(acts, counter, true, kids);
            bool shoo = Hash(now.day, kids[0], 5) < MarketScenes.ShooShare;
            var s = MarketScenes.Kids(kids, AtAll(kids), seats, c, h, h != Nobody ? At(h).Value : counter, counter, front, shoo, time);
            Add(Thing(s, ThingPlaza));
            doneToday.Add(CampUse.StallKids);
            return null;
        }

        string TryStallTag(IReadOnlyList<PersonActivity> acts, float time, bool force, Lot plaza)
        {
            var c = new Vector2(plaza.x, plaza.z);
            plaza.Front(out float fx, out float fz);
            var across = new Vector2(-fz, fx);
            var kids = VKids(acts, c, 3, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            // the course: the oval in front of the counters (the shoppers' row is 0.12 u out from a counter, the counters ~0.12 u deep)
            float rx = Mathf.Max(0.12f, plaza.w * 0.5f - TagInset), rz = Mathf.Max(0.1f, plaza.d * 0.5f - TagInset);
            var s = MarketScenes.StallTag(kids, AtAll(kids), c, across, rx, rz, (int)(now.day & 0x7fffffff) ^ kids[0], time);
            Add(Thing(s, ThingPlaza));
            doneToday.Add(CampUse.StallKids);
            return null;
        }

        /// <summary>B84.e [est]: how far in from the plaza's edge the tag course runs (inside the counters and the shoppers' spots).</summary>
        const float TagInset = 0.24f;

        string TryStallUnder(IReadOnlyList<PersonActivity> acts, float time, bool force, List<(Vector2 counter, Vector2 front)> stalls)
        {
            int n = stalls.Count, first = (int)(Hash(now.day, 0, 7) * n) % n, stall = -1;
            for (int k = 0; k < n && stall < 0; k++) if (!ThingBusy(ThingStallBase + (first + k) % n)) stall = (first + k) % n;
            if (stall < 0) return "every stall busy";
            var (counter, front) = stalls[stall];
            var kids = VKids(acts, counter, 2, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            int h = HolderAt(acts, stall, n);
            var s = MarketScenes.StallUnder(kids[0], kids[1], At(kids[0]).Value, At(kids[1]).Value, h, h != Nobody ? At(h).Value : counter, counter, front, time);
            Add(Thing(s, ThingStallBase + stall));
            doneToday.Add(CampUse.StallKids);
            return null;
        }

        // ================================================================== cheats
        string ForceMarket(CampUse use)
        {
            if (!PlazaNow(out var plaza, out var stalls)) return "no market plaza ('Jump: a town box', then 'Plaza now')";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.StallSetOut:
                case CampUse.StallPackUp:
                {
                    bool pack = use == CampUse.StallPackUp;
                    for (int i = 0; i < stalls.Count; i++)
                    {
                        if (ThingBusy(ThingStallBase + i)) continue;
                        int k = HolderAt(acts, i, stalls.Count);
                        if (k == Nobody) k = VGrown(acts, stalls[i].counter, true);
                        if (k == Nobody) return "no grown-up";
                        return TrySetOut(k, i, pack, plaza, stalls, time);
                    }
                    return "every stall busy";
                }
                case CampUse.StallBuy:
                {
                    int i = 0;
                    int shopper = VGrown(acts, stalls[i].counter, true);
                    if (shopper == Nobody) return "no grown-up";
                    int h = HolderAt(acts, i, stalls.Count);
                    if (h == Nobody) h = VGrown(acts, stalls[i].counter, true, new[] { shopper });
                    bool haggle = Hash(now.day + (long)(clock * 10f), shopper, 1) < MarketScenes.HaggleShare;
                    var s = MarketScenes.Buy(shopper, At(shopper).Value, h, h != Nobody ? At(h).Value : stalls[i].counter, stalls[i].counter, stalls[i].front, haggle, time);
                    Add(Thing(s, ThingStallBase + i));
                    return null;
                }
                case CampUse.StallBrowse:
                {
                    // "Shoppers now": three grown-ups browse (then buy, KeepMarket); each carries the goods home after (their plan's walk)
                    var c = new Vector2(plaza.x, plaza.z);
                    var taken = new List<int>();
                    for (int k = 0; k < 3; k++)
                    {
                        int g = VGrown(acts, c, true, taken);
                        if (g == Nobody) break;
                        taken.Add(g);
                        var one = new List<(Vector2, Vector2)> { stalls[k % stalls.Count] };
                        int h = HolderAt(acts, k % stalls.Count, stalls.Count);
                        var s = MarketScenes.Browse(g, At(g).Value, one, new List<int> { h }, new List<Vector2> { h != Nobody ? At(h).Value : stalls[k % stalls.Count].counter }, time + k * 0.8f);
                        Add(Thing(s, 0));
                        buyNext[g] = k % stalls.Count;
                    }
                    return taken.Count == 0 ? "no grown-up" : null;
                }
                case CampUse.ShopCarry:
                {
                    int g = VGrown(acts, new Vector2(plaza.x, plaza.z), true);
                    if (g == Nobody) return "no grown-up";
                    PersonActivity a = default;
                    foreach (var x in acts) if (x.who.Key == g) a = x;
                    return TryCarry(g, a, acts, true, time);
                }
                case CampUse.StallKids:
                {
                    int what = kidsCheatTurn++ % 3; // #862: the fruit stall, tag round the stalls, under a counter, in turn
                    return TryStallKids(acts, time, true, what);
                }
            }
            return "not a market use: " + use;
        }

        // ================================================================== drawn
        Mesh MarketMesh(int which)
        {
            int key = 2000 + which;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8620 + which);
            switch (which)
            {
                case 0: mb.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.09f, 0.04f, 0.06f), Palette.WoodLight); break; // the crate
                case 1: mb.Ico(Vector3.zero, 0.013f, Vector3.one, Palette.Accents[0], 0.1f); break;                        // a goods dot (fruit, a pot)
                case 2: mb.Prism(Vector3.zero, 0.008f, 0.008f, 0.003f, 8, new Color(0.95f, 0.78f, 0.25f)); break;         // the coin
                default: mb.Ico(Vector3.zero, 0.012f, Vector3.one, new Color(0.85f, 0.3f, 0.25f), 0.1f); break;           // an apple
            }
            m = mb.ToMesh("Market_Use_" + which); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>What a market beat shows (the crate, goods dots, an item in a hand, the coin, the fruit), from its effects' times.</summary>
        void DrawMarket(Transform root, Material material, ref int used, CampScene s, float u, System.Func<Vector2, float, Vector3> g3, System.Func<CampScene, int, PegDollView> v, System.Func<PegDollView, Vector3> hand)
        {
            Transform P(int mesh, Vector3 at, ref int n, float scale = 1f) { var t = VPiece(root, material, n++, MarketMesh(mesh)); t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one * scale; return t; }
            var across = new Vector2(-s.p1.y, s.p1.x);
            float TimeOf(MarketFx k) { foreach (var f in s.fx) if (MarketScenes.FxOf(f) == k) return f.time; return float.MaxValue; }
            Vector3 OnCounter(CampFx f, float side) { var at = new Vector2(f.at.x, f.at.z) + across * side; return g3(at, MarketGeo.CounterTop + 0.012f); }
            switch (s.use)
            {
                case CampUse.StallSetOut:
                case CampUse.StallPackUp:
                {
                    bool pack = s.use == CampUse.StallPackUp;
                    float down = TimeOf(pack ? MarketFx.CrateUp : MarketFx.CrateDown);
                    if (pack ? u < down : u >= down) P(0, g3(s.p0, MarketGeo.CounterTop), ref used, 1f);
                    foreach (var f in s.fx)
                    {
                        var k = MarketScenes.FxOf(f);
                        if (k == MarketFx.GoodsOut && u >= f.time || k == MarketFx.GoodsIn && u < f.time) P(1, OnCounter(f, (f.scale - 1f) * 0.06f), ref used, 1f);
                    }
                    break;
                }
                case CampUse.StallBrowse:
                    foreach (var f in s.fx)
                        if (MarketScenes.FxOf(f) == MarketFx.PickUp && u >= f.time && u < f.time + 1.45f && v(s, 0) is PegDollView sv) P(1, hand(sv), ref used, 1f);
                    break;
                case CampUse.StallBuy:
                {
                    float give = TimeOf(MarketFx.HandOver), coin = TimeOf(MarketFx.Coin), swept = TimeOf(MarketFx.CoinSwept), basket = TimeOf(MarketFx.IntoBasket);
                    if (u >= give - 0.5f && u < give && s.Count > 1 && v(s, 1) is PegDollView hv) P(1, hand(hv), ref used, 1f);
                    else if (u >= give && u < basket && v(s, 0) is PegDollView sv) P(1, hand(sv), ref used, 1f);
                    foreach (var f in s.fx) if (MarketScenes.FxOf(f) == MarketFx.Coin && u >= coin && u < swept) P(2, OnCounter(f, 0.03f), ref used, 1f);
                    break;
                }
                case CampUse.StallKids:
                {
                    float give = TimeOf(MarketFx.FruitGive);
                    int holder = s.Count - 1;
                    if (give < float.MaxValue)
                    {
                        if (u >= give - 0.6f && u < give && v(s, holder) is PegDollView hv) P(3, hand(hv), ref used, 1f);
                        else if (u >= give && u < s.b && v(s, 0) is PegDollView kv) P(3, hand(kv), ref used, u < s.b - 2f ? 1f : 0.6f);
                        foreach (var f in s.fx)
                            if (MarketScenes.FxOf(f) == MarketFx.FruitShare && u >= f.time && u < s.b && v(s, f.member) is PegDollView mv) P(3, hand(mv), ref used, 0.6f);
                    }
                    break;
                }
            }
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#862 "Plaza now": the town's market plaza placed on this box (where the ground lets it), the box redrawn.</summary>
        public static string PlazaNow()
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            if (sim.State.era != Era.Town) return "not a town ('Jump: a town box' first)";
            var st = sim.Settlement;
            if (st.Plaza() is Lot have) return $"the plaza stands (lot #{have.id} at {have.x:0.00},{have.z:0.00})";
            if (!st.Has(LotKind.Market)) return "no market hall";
            var p = st.EnsurePlaza();
            if (p == null) return "no room beside the market hall: the stalls stay on the green";
            var pv = PeopleView.Find(); if (pv != null) pv.Planner?.Invalidate();
            var box = Object.FindAnyObjectByType<BoxView>(); if (box != null) box.Rebuild();
            return $"the plaza placed (lot #{p.id} at {p.x:0.00},{p.z:0.00}, {st.PlazaStallCount(p)} stalls)";
        }
        public static string ShoppersNow() => Do(CampUse.StallBrowse);
        public static string BuyNow() => Do(CampUse.StallBuy);
        public static string KidsAtStallsNow() => Do(CampUse.StallKids);
        public static string StallsSetOut() => Do(CampUse.StallSetOut);
        public static string StallsPackUp() => Do(CampUse.StallPackUp);
        public static string CarryHomeShow() => Do(CampUse.ShopCarry);
    }
}
