// B87 (#928) and B90 (#932), docs/design/animation-specs.md: CampLife's side of the market's parts and the shop counter. It decides which
// beat starts, works out the spots from the pieces as drawn (the plaza's stalls, the market house's look, CV1's rack, Pieces.TradeLookFace for
// a shop's counter), and draws what the beats hold (a HouseUse's things: the shutter board turning on its hinge, the props, the bell and its
// rope, the fish, the coin, the goods, the bar, the apple). The scenes are pure builders in View/Beats/MarketPartScenes.cs and
// ShopCounterScenes.cs; AnimBench's b87-* / b90-* clips are written from the same builders.
// Cadence (the spec's ★ options, signed off 2026-12-07):
//   B87.a the AS2 / CS1 stall shutters go up at the setting out (8 h, before B84.a's crate) and down after the packing up (16 h);
//   B87.c the first stallholder rings AT1's / CT1's bell at 8 h (AT2: a clap; CT2: its keeper props the three booths);
//   B87.b a C village's CV1 rack gets the catch each morning (7 h), a shopper at the market buys one off it, a kid pokes one 1 day in 3,
//         the rest go in at 16 h;
//   B90.a a shop's counter comes down at 8 h and goes up at 16 h (the bakery's hatch 7-14 h); b a Shop visit at its counter is served
//         (the gold coin on the counter, a look only); c a neighbour leans on it to chat about once a day; d kids hang on it, shooed off,
//         at most once a day per shop (the apple 1 in 3).
// The parts follow the hour (DrawTradeParts): in play the box's chunks leave out the stall shutters, CV1's fish and the shop counters
// (Pieces.PartsMode.Without) and this draws them open or shut by MarketPartGeo.ShutterShownUp / RackFishShown and
// ShopGeo.CounterShownDown (the agreed hours, today's beats); a beat that moves a part hides the drawn one while it plays.
// Cheats: the "Market parts (B87)" block and the "B90 Shop counter" row in SliceDebugPanel.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsTradeUse(CampUse u) => u >= CampUse.MarketShutterUp && u <= CampUse.ShopKids || u == CampUse.ChurchBellRope || IsSmokeTanUse(u); // #926: the bell rope is a HouseUse too (CampLife.ChurchBell)
        /// <summary>600: the market house's opening beat (the bell, the clap, the booths); 602: CV1's rack; 610+i: plaza stall i's shutter;
        /// 700+: a shop (its piece's index among the shops, mod 200).</summary>
        const int ThingMarketOpen = ThingVillageBase + 600, ThingRack = ThingVillageBase + 602, ThingShutterBase = ThingVillageBase + 610, ThingShopBase = ThingVillageBase + 700;

        /// <summary>The HouseUses in play (their scene → the use, for its things).</summary>
        readonly Dictionary<CampScene, HouseUse> tradeHouseUses = new();
        /// <summary>Today's once-a-day beats: (the thing, the use).</summary>
        readonly HashSet<(int thing, CampUse use)> tradeToday = new();
        /// <summary>B87.a: the plaza stalls whose shutter is up today (by index); B87.b: the fish on CV1's rack and who hung them.</summary>
        readonly HashSet<int> shutterUp = new();
        int rackFish, rackKeeper = Nobody;
        /// <summary>B90.b: the shoppers served today (key).</summary>
        readonly HashSet<int> servedToday = new();
        long tradeDay = long.MinValue;
        /// <summary>Today's last shutter beat per plaza stall, open / shut beat per shop (thing), and rack beat (hour, -1: none): the drawn
        /// parts hold what the beat left until the next hour mark.</summary>
        readonly Dictionary<int, (bool up, float h)> shutterBeat = new();
        readonly Dictionary<int, (bool down, float h)> counterBeat = new();
        float rackBeatH = -1f;

        static float TradeHash(long day, int key, int salt) => BeatHash.U01((int)(day & 0x7fffffff), key, 9280 + salt);

        /// <summary>AnimLab (B86's LabCamYaw): the live camera looks at the part from its front, a little to the side.</summary>
        internal string PlazaShutterReady()
        {
            if (!PlazaNow(out _, out var st)) return "no plaza ('Plaza now' first)";
            for (int i = 0; i < st.Count; i++) if (StallHasShutter(st[i].counter)) return "ready: plaza stall " + i + " has a shutter";
            return "rerolled";
        }

        static void LabFace(Vector2 outward, float turn = 25f)
        {
            if (!LabYaw.HasValue || outward.sqrMagnitude < 1e-6f) return;
            float r = turn * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r);
            LabCamYaw = YawFor(new Vector2(outward.x * c - outward.y * sn, outward.x * sn + outward.y * c).normalized);
        }

        void AddHouse(HouseUse h, int thing)
        {
            if (h == null) return;
            Add(Thing(h.scene, thing));
            if (scenes.Contains(h.scene)) tradeHouseUses[h.scene] = h;
        }

        /// <summary>Each frame in a village or town (StepVillage): the day's reset and the finished uses let go.</summary>
        void KeepTrades()
        {
            KeepSmokeTan(); // #878
            if (now.day != tradeDay) { tradeDay = now.day; tradeToday.Clear(); servedToday.Clear(); shutterUp.Clear(); rackFish = 0; rackKeeper = Nobody; shutterBeat.Clear(); counterBeat.Clear(); rackBeatH = -1f; }
            if (flapThing.Count > 0) { List<CampScene> done = null; foreach (var sc in flapThing.Keys) if (!scenes.Contains(sc)) (done ??= new List<CampScene>()).Add(sc); if (done != null) foreach (var sc in done) flapThing.Remove(sc); }
            if (tradeHouseUses.Count == 0) return;
            List<CampScene> gone = null;
            foreach (var s in tradeHouseUses.Keys) if (!scenes.Contains(s)) (gone ??= new List<CampScene>()).Add(s);
            if (gone != null) foreach (var s in gone) tradeHouseUses.Remove(s);
        }

        // ================================================================== the pieces as drawn
        PieceData MarketPiece() { var l = PiecesOf(PieceKind.Market, Vector2.zero); return l.Count > 0 ? l[0] : null; }

        /// <summary>The stall piece drawn at a plaza stall's counter (its design: AS2 and CS1 have the propped shutter).</summary>
        PieceData StallPieceAt(Vector2 counter)
        {
            PieceData best = null; float d2 = 0.2f * 0.2f;
            foreach (var q in PiecesOf(PieceKind.Stall, counter)) { float d = (q.Pos - counter).sqrMagnitude; if (d < d2) { d2 = d; best = q; } }
            return best;
        }
        bool StallHasShutter(Vector2 counter) { var p = StallPieceAt(counter); if (p == null) return false; var d = MarketLooks.StallOf(p); return d == StallDesign.AS2 || d == StallDesign.CS1; }

        /// <summary>B90.0: a shop's or a bakery's counter from its look (Pieces.TradeLookFace: the counter's middle, top and length, the door, the
        /// bakery's bench), in the box. A2 (a town shop of set A, option 2) props its upper shutter as a canopy; the lintel is the counter's
        /// top + 0.083 [est] (A1 0.151 / A2 0.128 as drawn).</summary>
        static bool CounterOf(PieceData p, out ShopCounter c)
        {
            c = default;
            if (p == null || p.kind != PieceKind.Shop && p.kind != PieceKind.Bakery) return false;
            if (!Pieces.TradeLookFace(p, out var f) || !f.hasCounter) return false;
            bool a2 = p.kind == PieceKind.Shop && p.era == Era.Town && p.houseSet == HouseSet.A && p.houseLook == 1;
            c = new ShopCounter
            {
                mid = LotPoint(p, f.counter.x, f.counter.y), outward = LotDir(p, 0f, -1f), door = LotPoint(p, f.door.x, f.frontZ),
                top = f.counterY, len = f.counterLen, depth = ShopGeo.Depth, lintel = f.openTop > 0f ? f.openTop : f.counterY + 0.083f, canopy = a2 ? 0.074f : 0f,
                doorTop = f.doorTop, // #935: the shop door's room
                bakery = p.kind == PieceKind.Bakery, hasBench = f.hasBench, bench = f.hasBench ? LotPoint(p, f.bench.x, f.bench.y) : default,
            };
            return true;
        }

        /// <summary>The shops and bakeries with a counter now (their thing id: <see cref="ThingShopBase"/> + their index), nearest first.</summary>
        List<(PieceData p, ShopCounter c, int thing)> CountersNow(Vector2 near)
        {
            var list = new List<(PieceData, ShopCounter, int)>();
            int i = 0;
            // the thing ids by a fixed order (from the middle), so a cheat's nearest shop and the day's beats agree on a shop's id
            foreach (var kind in new[] { PieceKind.Shop, PieceKind.Bakery })
                foreach (var p in PiecesOf(kind, Vector2.zero))
                {
                    if (CounterOf(p, out var c)) list.Add((p, c, ThingShopBase + i % 200));
                    i++;
                }
            list.Sort((a, b) => (a.Item2.mid - near).sqrMagnitude.CompareTo((b.Item2.mid - near).sqrMagnitude));
            return list;
        }

        /// <summary>The keeper in a shop's opening: whoever serves there (Serve or Knead at its counter), else the nearest free grown-up [est]
        /// (PersonActivity carries no home lot, so "the household above" is the nearest one free).</summary>
        int KeeperAt(IReadOnlyList<PersonActivity> acts, ShopCounter c, bool force)
        {
            foreach (var a in acts)
                if ((a.kind == ActivityKind.Serve || a.kind == ActivityKind.Knead) && !a.moving && !byKey.ContainsKey(a.who.Key) && At(a.who.Key) is Vector2 p && (p - c.mid).sqrMagnitude < 0.3f * 0.3f) return a.who.Key;
            return VGrown(acts, c.mid, force);
        }

        // ================================================================== natural starts (StepVillage, before TryMarket)
        /// <summary>Starts a B87 / B90 beat when one is due (true: started).</summary>
        bool TryTrades(IReadOnlyList<PersonActivity> acts, float time, float h, bool town)
        {
            if (town && TryMarketParts(acts, time, h)) return true;
            if (town && TrySmokeTan(acts, time, h)) return true; // #878 (B91): the smokehouse and the tannery
            if (!town && TryRack(acts, time, h, false, -1) == null) return true;
            return TryShops(acts, time, h);
        }

        bool TryMarketParts(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            if (!PlazaNow(out var plaza, out var stalls)) return false;
            // B87.c: the market house opens at 8 h (the bell, the clap, the booths), once a day
            if (h >= 8f && h < 8.6f && !ThingBusy(ThingMarketOpen) && TryOpenHall(acts, time, plaza, stalls, false) == null) return true;
            // B87.a: the shutters up at 8 h (before B84.a's crate: the stallholder is busy until it is up), down after the packing up
            for (int i = 0; i < stalls.Count && i < stallOut.Length; i++)
            {
                if (ThingBusy(ThingShutterBase + i) || ThingBusy(ThingStallBase + i) || !StallHasShutter(stalls[i].counter)) continue;
                bool up = h >= MarketPartGeo.OpenHour && h < 9f && !shutterUp.Contains(i) && !stallOut[i];
                bool down = h >= MarketPartGeo.CloseHour && h < 17f && shutterUp.Contains(i) && !stallOut[i];
                if (!up && !down) continue;
                int k = GrownHolderAt(acts, i, stalls.Count);
                if (k == Nobody) continue;
                if (TryShutter(k, i, stalls, up, time) == null) return true;
            }
            return false;
        }

        /// <summary>B87: the grown-up minding plaza stall <paramref name="stall"/> (a kid helping at a stall shares its slot: a beat that
        /// took the kid stood them on the stallholder's spot, PeopleViewTests.ADay "no two dolls on the same spot").</summary>
        int GrownHolderAt(IReadOnlyList<PersonActivity> acts, int stall, int n)
        {
            foreach (var a in acts)
                if (a.kind == ActivityKind.MindStall && a.place.kind == PlaceKind.Plaza && !a.moving && !IsKid(a) && StallOf(a, n) == stall && !byKey.ContainsKey(a.who.Key) && At(a.who.Key).HasValue) return a.who.Key;
            return Nobody;
        }

        string TryShutter(int holder, int i, List<(Vector2 counter, Vector2 front)> stalls, bool up, float time)
        {
            var (counter, front) = stalls[i];
            var sh = StallShutter.Stall(counter, front);
            LabFace(sh.outward);
            var u = up ? MarketPartScenes.ShutterUp(holder, At(holder).Value, sh, time) : MarketPartScenes.ShutterDown(holder, At(holder).Value, sh, time);
            AddHouse(u, ThingShutterBase + i);
            if (!scenes.Contains(u.scene)) return "refused";
            if (up) shutterUp.Add(i); else shutterUp.Remove(i);
            shutterBeat[i] = (up, Hour);
            return null;
        }

        /// <summary>B87.c: AT1 / CT1: the first stallholder rings the bell (the two nearest look up, then go to their stalls); AT2: a clap at the
        /// arcade's edge; CT2: its keeper props the three booths. AV1 / CV1 (a village): nothing.</summary>
        string TryOpenHall(IReadOnlyList<PersonActivity> acts, float time, Lot plaza, List<(Vector2 counter, Vector2 front)> stalls, bool force)
        {
            var p = MarketPiece();
            if (p == null) return "no market house";
            var look = MarketLooks.LotLookOf(p);
            var use = look is MarketLook.AT1 or MarketLook.CT1 ? CampUse.MarketBell : look == MarketLook.CT2 ? CampUse.MarketBooths : look == MarketLook.AT2 ? CampUse.MarketBell : (CampUse?)null;
            if (use == null) return $"the market is {look}: no bell (force AT1, AT2, CT1 or CT2 in '#922 Market looks')";
            if (!force && tradeToday.Contains((ThingMarketOpen, use.Value))) return "done today";
            var hall = p.Pos; var outward = LotDir(p, 0f, -1f);
            LabFace(outward, -145f); // the rope hangs at the hall's left back corner: the camera behind that corner
            int n = stalls.Count;
            int first = n > 0 ? GrownHolderAt(acts, 0, n) : Nobody;
            if (first == Nobody && force) first = VGrown(acts, hall, true);
            if (first == Nobody) return "no stallholder";
            Vector2 Behind(int i) => stalls[i].counter - stalls[i].front * MarketScenes.BehindCounter;
            var near = new List<int>(); var nearAt = new List<Vector2>(); var nearTo = new List<Vector2>();
            for (int i = 1; i < n && near.Count < 2; i++)
            {
                int k = GrownHolderAt(acts, i, n);
                if (k == Nobody || k == first) continue;
                near.Add(k); nearAt.Add(At(k).Value); nearTo.Add(Behind(i));
            }
            var after = n > 0 ? Behind(0) : hall + outward * 0.4f;
            HouseUse u;
            if (look == MarketLook.CT2)
            {
                var booths = new List<StallShutter>();
                foreach (float bx in new[] { -MarketPartGeo.BoothGap, 0f, MarketPartGeo.BoothGap }) booths.Add(StallShutter.Booth(LotPoint(p, bx, -0.12f), outward));
                u = MarketPartScenes.Booths(first, MarketLooks.HallDoor(LotOfMarket() ?? plaza, look), booths, time);
            }
            else if (look == MarketLook.AT2)
                u = MarketPartScenes.Clap(first, At(first).Value, hall + outward * 0.2f, new Vector2(plaza.x, plaza.z), after, near, nearAt, nearTo, time);
            else
                u = MarketPartScenes.Bell(first, At(first).Value, MarketBell.AT1(hall, outward, 1f, look == MarketLook.CT1), after, near, nearAt, nearTo, time);
            AddHouse(u, ThingMarketOpen);
            if (!scenes.Contains(u.scene)) return "refused (bedtime or a meal)";
            tradeToday.Add((ThingMarketOpen, use.Value));
            return null;
        }

        Lot LotOfMarket() { foreach (var l in sim.Settlement.Lots) if (l.kind == LotKind.Market && !l.retired) return l; return null; }

        /// <summary>B87.b: CV1's fish rack (a village whose market is CV1): <paramref name="what"/> -1: whatever is due; 0 hang, 1 sell, 2 poke,
        /// 3 take in.</summary>
        string TryRack(IReadOnlyList<PersonActivity> acts, float time, float h, bool force, int what)
        {
            var p = MarketPiece();
            if (p == null || p.era >= Era.Town) return "no village market";
            if (MarketLooks.LotLookOf(p) != MarketLook.CV1) return $"the market is {MarketLooks.LotLookOf(p)}: the rack is CV1's (force CV1 in '#922 Market looks')";
            if (ThingBusy(ThingRack)) return "the rack is busy";
            var store = p.Pos; var outward = LotDir(p, 0f, -1f);
            var rack = FishRack.CV1(store, outward);
            LabFace(outward, 55f); // the rack stands at the store's right end
            var storeSide = -new Vector2(-outward.y, outward.x);
            var counter = LotPoint(p, 0.1f, -0.25f); var hatch = LotPoint(p, 0f, -0.13f);
            bool Due(int w) => force ? what == w : what < 0;
            HouseUse u = null;
            if (Due(0) && (force || h >= 7f && h < 8f && !tradeToday.Contains((ThingRack, CampUse.FishRackHang))))
            {
                int k = VGrown(acts, store, force);
                if (k == Nobody) return "no grown-up";
                u = MarketPartScenes.FishHang(k, At(k).Value, rack, storeSide, counter, 3, time);
                AddHouse(u, ThingRack);
                if (!scenes.Contains(u.scene)) return "refused";
                tradeToday.Add((ThingRack, CampUse.FishRackHang)); rackFish = MarketPartGeo.RackCatch; rackKeeper = k; rackBeatH = Hour;
                return null;
            }
            if (Due(1) && (force || rackFish > 0 && h < 16f))
            {
                int shopper = Nobody;
                foreach (var a in acts)
                    if (a.kind == ActivityKind.Shop && a.place.kind == PlaceKind.Market && !a.moving && !byKey.ContainsKey(a.who.Key) && !servedToday.Contains(a.who.Key) && At(a.who.Key).HasValue) { shopper = a.who.Key; break; }
                if (shopper == Nobody && force) shopper = VGrown(acts, counter, true);
                int k = rackKeeper != Nobody && !byKey.ContainsKey(rackKeeper) && At(rackKeeper).HasValue ? rackKeeper : force ? VGrown(acts, counter, true, new[] { shopper }) : Nobody;
                if (shopper != Nobody && k != Nobody)
                {
                    u = MarketPartScenes.FishSell(k, At(k).Value, shopper, At(shopper).Value, rack, storeSide, counter, Mathf.Max(1, rackFish), time);
                    AddHouse(u, ThingRack);
                    if (!scenes.Contains(u.scene)) return "refused";
                    servedToday.Add(shopper); rackFish = Mathf.Max(0, rackFish - 1); rackBeatH = Hour;
                    return null;
                }
                if (force) return "no shopper or keeper";
            }
            if (Due(2) && (force || rackFish > 0 && h >= 10f && h < 15f && TradeHash(now.day, 0, 1) < 1f / 3f && !tradeToday.Contains((ThingRack, CampUse.FishRackPoke))))
            {
                int kid = VKid(acts, rack.mid, force);
                if (kid == Nobody) return force ? "no kid" : "no kid free";
                var at = At(kid).Value;
                u = MarketPartScenes.FishPoke(kid, at, rack, Mathf.Max(1, rackFish), at + (at - rack.mid).normalized * 0.3f, time);
                AddHouse(u, ThingRack);
                if (!scenes.Contains(u.scene)) return "refused";
                tradeToday.Add((ThingRack, CampUse.FishRackPoke)); rackBeatH = Hour;
                return null;
            }
            if (Due(3) && (force || rackFish > 0 && h >= 16f && h < 17f))
            {
                int k = rackKeeper != Nobody && !byKey.ContainsKey(rackKeeper) && At(rackKeeper).HasValue ? rackKeeper : VGrown(acts, store, force);
                if (k == Nobody) return "no grown-up";
                u = MarketPartScenes.FishTakeIn(k, At(k).Value, rack, storeSide, hatch, Mathf.Max(1, rackFish), time);
                AddHouse(u, ThingRack);
                if (!scenes.Contains(u.scene)) return "refused";
                rackFish = 0; rackBeatH = Hour;
                return null;
            }
            return "nothing due";
        }

        bool TryShops(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            bool rest = planner.IsRestDay(now.day);
            foreach (var (p, c, thing) in CountersNow(Vector2.zero))
            {
                if (ThingBusy(thing)) continue;
                float open = c.bakery ? ShopGeo.BakeryOpen : ShopGeo.OpenHour, close = c.bakery ? ShopGeo.BakeryClose : ShopGeo.CloseHour;
                // a: the counter down at the opening hour, up at the closing one
                if (h >= open && h < open + 0.6f && !tradeToday.Contains((thing, CampUse.ShopOpen)) && TryShopUse(acts, c, thing, CampUse.ShopOpen, false, time) == null) return true;
                if (h >= close && h < close + 0.6f && tradeToday.Contains((thing, CampUse.ShopOpen)) && !tradeToday.Contains((thing, CampUse.ShopShut)) && TryShopUse(acts, c, thing, CampUse.ShopShut, false, time) == null) return true;
                if (!ShopGeo.CounterDownAt(h, c.bakery)) continue;
                // b: a Shop visit that ends at this counter is served
                if (TryShopUse(acts, c, thing, CampUse.ShopServe, false, time) == null) return true;
                // c: a neighbour leans on it, about once a day per shop
                if (h >= 10f && h < 15f && !tradeToday.Contains((thing, CampUse.ShopLean)) && TradeHash(now.day, thing, 2) < Sometimes && TryShopUse(acts, c, thing, CampUse.ShopLean, false, time) == null) return true;
                // d: kids on the counter, at most once a day per shop (mornings, or the rest day)
                if ((h >= 9f && h < 12f || rest && h >= 10f && h < 16f) && !tradeToday.Contains((thing, CampUse.ShopKids)) && TradeHash(now.day, thing, 3) < Sometimes && TryShopUse(acts, c, thing, CampUse.ShopKids, false, time) == null) return true;
            }
            return false;
        }

        string TryShopUse(IReadOnlyList<PersonActivity> acts, ShopCounter c, int thing, CampUse use, bool force, float time)
        {
            HouseUse u = null;
            LabFace(c.outward);
            switch (use)
            {
                case CampUse.ShopOpen:
                case CampUse.ShopShut:
                {
                    int k = KeeperAt(acts, c, force);
                    if (k == Nobody) return "no grown-up";
                    u = use == CampUse.ShopOpen ? ShopCounterScenes.OpenUp(k, c, time) : ShopCounterScenes.ShutUp(k, c, time);
                    break;
                }
                case CampUse.ShopServe:
                {
                    var shoppers = new List<int>();
                    foreach (var a in acts)
                    {
                        if (shoppers.Count >= 2) break;
                        if (a.kind != ActivityKind.Shop || a.moving || byKey.ContainsKey(a.who.Key) || servedToday.Contains(a.who.Key) || !(At(a.who.Key) is Vector2 sp)) continue;
                        if ((sp - c.Customer()).sqrMagnitude < 0.35f * 0.35f) shoppers.Add(a.who.Key);
                    }
                    if (force) while (shoppers.Count < 2) { int g = VGrown(acts, c.Customer(), true, shoppers); if (g == Nobody) break; shoppers.Add(g); }
                    if (shoppers.Count == 0) return "no shopper at the counter";
                    int k = KeeperAt(acts, c, true);
                    if (k == Nobody || shoppers.Contains(k)) { var not = new List<int>(shoppers); k = VGrown(acts, c.mid, true, not); }
                    if (k == Nobody) return "no keeper";
                    int second = shoppers.Count > 1 ? shoppers[1] : Nobody;
                    u = ShopCounterScenes.Serve(k, shoppers[0], At(shoppers[0]).Value, second, second != Nobody ? At(second).Value : default, c, time, c.bakery);
                    if (u != null) foreach (int s in shoppers) servedToday.Add(s);
                    break;
                }
                case CampUse.ShopLean:
                {
                    int k = KeeperAt(acts, c, force);
                    if (k == Nobody) return "no keeper";
                    int l = VGrown(acts, c.mid, force, new[] { k });
                    if (l == Nobody) return "no neighbour";
                    u = ShopCounterScenes.Lean(k, l, At(l).Value, Nobody, default, c, 3f, time);
                    break;
                }
                case CampUse.ShopKids:
                {
                    int k = KeeperAt(acts, c, force);
                    if (k == Nobody) return "no keeper";
                    var kids = VKids(acts, c.mid, 2, force, new[] { k });
                    if (kids.Count == 0) return "no kid";
                    int b = kids.Count > 1 ? kids[1] : Nobody;
                    bool gift = TradeHash(now.day, thing, 4) < 1f / 3f || force && ShopCheatTurn++ % 2 == 1;
                    u = ShopCounterScenes.Kids(k, kids[0], At(kids[0]).Value, b, b != Nobody ? At(b).Value : default, c, gift, time);
                    break;
                }
                default: return "not a shop use: " + use;
            }
            if (u == null) return "no scene";
            if (c.doorTop > 0f) u.scene.roofs.Add(c.DoorRoof); // #935: anyone in or out at the shop door is fitted to it
            AddHouse(u, thing);
            if (!scenes.Contains(u.scene)) return "refused (bedtime or a meal)";
            tradeToday.Add((thing, use));
            if (use == CampUse.ShopOpen || use == CampUse.ShopShut) { counterBeat[thing] = (use == CampUse.ShopOpen, Hour); flapThing[u.scene] = thing; }
            return null;
        }
        static int ShopCheatTurn;

        // ================================================================== cheats (CampCheats → Force → here)
        string ForceTrade(CampUse use)
        {
            if (use == CampUse.ChurchBellRope) return ForceBellRope(); // #926
            if (IsSmokeTanUse(use)) return ForceSmokeTan(use); // #878 (B91)
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.MarketShutterUp:
                case CampUse.MarketShutterDown:
                {
                    if (!PlazaNow(out _, out var stalls)) return "no market plaza ('Jump: a town box', then 'Plaza now')";
                    bool up = use == CampUse.MarketShutterUp;
                    for (int i = 0; i < stalls.Count; i++)
                    {
                        if (!StallHasShutter(stalls[i].counter) || ThingBusy(ThingShutterBase + i)) continue;
                        int k = GrownHolderAt(acts, i, stalls.Count);
                        if (k == Nobody) k = VGrown(acts, stalls[i].counter, true);
                        if (k == Nobody) return "no grown-up";
                        return TryShutter(k, i, stalls, up, time);
                    }
                    return "no AS2 / CS1 stall on the plaza ('Stalls: reroll' in '#922 Market looks')";
                }
                case CampUse.MarketBell:
                case CampUse.MarketBooths:
                {
                    if (!PlazaNow(out var plaza, out var stalls)) return "no market plaza ('Jump: a town box', then 'Plaza now')";
                    return TryOpenHall(acts, time, plaza, stalls, true);
                }
                case CampUse.FishRackHang: return TryRack(acts, time, Hour, true, 0);
                case CampUse.FishRackSell: return TryRack(acts, time, Hour, true, 1);
                case CampUse.FishRackPoke: return TryRack(acts, time, Hour, true, 2);
                case CampUse.FishRackIn: return TryRack(acts, time, Hour, true, 3);
                default:
                {
                    var list = CountersNow(ScreenMiddle());
                    if (shopCheatBakery) list.RemoveAll(x => !x.c.bakery); else if (use != CampUse.ShopServe) list.RemoveAll(x => x.c.bakery);
                    shopCheatBakery = false;
                    if (list.Count == 0) return "no shop or bakery with a counter in the box ('Jump: a town box')";
                    var (_, c, thing) = list[0];
                    if (ThingBusy(thing)) return "that shop is busy";
                    return TryShopUse(acts, c, thing, use, true, time);
                }
            }
        }
        /// <summary>The bakery cheats ("Bakery: open the hatch", "Bakery: first bread") pick the nearest bakery instead of a shop.</summary>
        internal static bool shopCheatBakery;

        Vector2 ScreenMiddle()
        {
            var cam = Camera.main;
            if (cam == null || pv == null) return Vector2.zero;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return Vector2.zero;
            var hit = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
            var local = pv.transform.InverseTransformPoint(hit);
            return new Vector2(local.x, local.z);
        }

        // ================================================================== the parts follow the hour (B87.1, B87.b, B90.1)
        /// <summary>The open / shut beats in play (their scene → the shop's thing): the drawn counter hides while one moves the flap.</summary>
        readonly Dictionary<CampScene, int> flapThing = new();
        /// <summary>The pieces with hour-following parts (rescanned every half second): the piece, what it is (0 a shutter stall, 1 CV1's
        /// rack, 2 a shop, 3 a bakery) and its index (the plaza stall's, the shop's thing; -1 none).</summary>
        readonly List<(PieceData p, int what, int index)> partPieces = new();
        float partsScanAt = float.NegativeInfinity;
        int partsScanCount = -1;
        readonly Dictionary<(int seed, int state, uint where), Mesh> partMeshes = new();

        bool FlapMoving(int thing)
        {
            foreach (var kv in flapThing) if (kv.Value == thing && scenes.Contains(kv.Key)) return true;
            return false;
        }

        void ScanTradeParts(BoxLayout L)
        {
            partsScanAt = Time.unscaledTime; partsScanCount = L.pieces.Count;
            partPieces.Clear();
            var stallIndex = new Dictionary<PieceData, int>();
            if (PlazaNow(out _, out var stalls))
                for (int i = 0; i < stalls.Count; i++) { var sp = StallPieceAt(stalls[i].counter); if (sp != null) stallIndex[sp] = i; }
            var shopThing = new Dictionary<PieceData, int>();
            foreach (var (sp, _, thing) in CountersNow(Vector2.zero)) shopThing[sp] = thing;
            foreach (var p in L.pieces)
            {
                if (p.live || p.era == Era.Camp) continue;
                switch (p.kind)
                {
                    case PieceKind.Stall:
                        if (p.era < Era.Town) break;
                        var d = MarketLooks.StallOf(p);
                        if (d == StallDesign.AS2 || d == StallDesign.CS1) partPieces.Add((p, 0, stallIndex.TryGetValue(p, out int si) ? si : -1));
                        break;
                    case PieceKind.Market:
                        if (p.era < Era.Town && MarketLooks.LotLookOf(p) == MarketLook.CV1) partPieces.Add((p, 1, 0));
                        break;
                    case PieceKind.Church: // #926: the town church's swinging bell and its rope (left out while the keeper rings)
                        if (ChurchBellRope.Has(Pieces.ChurchLookOf(p))) { partPieces.Add((p, 4, 0)); bellBase = new Vector2(p.x, p.z); }
                        break;
                    case PieceKind.Shop:
                    case PieceKind.Bakery:
                        if (CounterOf(p, out var c)) partPieces.Add((p, c.bakery ? 3 : 2, shopThing.TryGetValue(p, out int th) ? th : -1));
                        break;
                }
            }
        }

        /// <summary>What the parts show now (tests, the debug panel): "up"/"down" per shutter stall, the rack's fish, "down"/"up" per counter.</summary>
        public string TradePartsNow()
        {
            var L = Layout;
            if (L == null) return "no layout";
            ScanTradeParts(L);
            var sb = new System.Text.StringBuilder($"{Hour:0.0} h:");
            foreach (var (p, what, index) in partPieces)
            {
                int st = PartState(what, index);
                sb.Append(what == 4 ? " church bell rope" : what == 0 ? " stall " + (st == 0 ? "up" : "down") : what == 1 ? " rack " + (st - 10) + " fish" : (what == 3 ? " bakery " : " shop ") + (st == 0 ? "down" : "up"));
                if (st < 0) sb.Append(" (beat)");
                if (what == 0) sb.Append($" [#{index}{(shutterBeat.TryGetValue(index, out var b) ? $" beat {(b.up ? "up" : "down")} at {b.h:0.00}" : "")}]");
                else if (what >= 2 && counterBeat.TryGetValue(index, out var cb)) sb.Append($" [beat {(cb.down ? "down" : "up")} at {cb.h:0.00}]");
            }
            return partPieces.Count == 0 ? sb.Append(" no shutter stall, CV1 rack or counter").ToString() : sb.ToString();
        }

        /// <summary>The piece's parts state now: 0 open (the shutter up, the counter down), 1 shut, 10 + n: n fish on the rack; -1: a beat is
        /// moving them (not drawn).</summary>
        int PartState(int what, int index)
        {
            float h = Hour;
            switch (what)
            {
                case 0:
                {
                    if (index >= 0 && ThingBusy(ThingShutterBase + index)) return -1;
                    bool beat = shutterBeat.TryGetValue(index, out var b);
                    return MarketPartGeo.ShutterShownUp(h, beat, b.up, b.h) ? 0 : 1;
                }
                case 4: return ThingBusy(ThingChurchBell) ? -1 : 0; // #926
                case 1:
                    if (ThingBusy(ThingRack)) return -1;
                    return 10 + MarketPartGeo.RackFishShown(h, rackBeatH >= 0f, rackFish, rackBeatH);
                default:
                {
                    if (index >= 0 && FlapMoving(index)) return -1;
                    bool beat = counterBeat.TryGetValue(index, out var cb);
                    return ShopGeo.CounterShownDown(h, what == 3, beat, cb.down, cb.h) ? 0 : 1;
                }
            }
        }

        /// <summary>Each frame in a village or town (DrawVillage): the stall shutters, CV1's fish and the shop counters the chunks leave out,
        /// open or shut by the hour (<see cref="BoxView.TradePartsApart"/>).</summary>
        void DrawTradeParts(Transform root, Material material, ref int used)
        {
            var box = LandBox; var L = Layout;
            if (box == null || L == null || !box.TradePartsApart) return;
            if (Time.unscaledTime - partsScanAt > 0.5f || L.pieces.Count != partsScanCount) ScanTradeParts(L);
            foreach (var item in partPieces)
            {
                var (p, what, index) = item;
                int st = PartState(what, index);
                if (st < 0) continue;
                uint where = unchecked((uint)System.HashCode.Combine(System.HashCode.Combine(p.x, p.z, p.yaw, p.w, p.d, p.grow), (int)p.era, (int)p.houseSet, p.houseLook, p.variant, (int)p.kind,
                    what == 1 ? (int)MarketLooks.LotLookOf(p) : what == 4 ? 100 + (int)Pieces.ChurchLookOf(p) /* #926 */ : 0));
                var key = (p.seed, st, where);
                if (!partMeshes.TryGetValue(key, out var mesh))
                {
                    if (partMeshes.Count > 96) { foreach (var m in partMeshes.Values) if (m != null) Object.Destroy(m); partMeshes.Clear(); }
                    mesh = partMeshes[key] = box.TradePartsMesh(p, st == 1, what == 1 ? st - 10 : 0);
                }
                if (mesh == null) continue;
                var t = VPiece(root, material, used++, mesh);
                t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                if (what == 4) bellRestDrawn = true; // #926
            }
        }

        // ================================================================== drawn
        Mesh TradeMesh(HouseThingKind kind)
        {
            int key = 2800 + (int)kind;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(9280 + (int)kind);
            var gold = new Color(0.95f, 0.78f, 0.25f);
            switch (kind)
            {
                // a board hangs from its hinge (y 0 down to −1), a unit wide (scaled by its width and length)
                case HouseThingKind.Board: mb.Box(new Vector3(0f, -0.5f, 0f), new Vector3(1f, 1f, 0.008f), Palette.WoodLight); break;
                // rods (a prop, the rope, the bar): a unit long along y from 0 up (scaled by their length)
                case HouseThingKind.Stick: mb.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.007f, 1f, 0.007f), Palette.Timber); break;
                case HouseThingKind.Rope: mb.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.005f, 1f, 0.005f), new Color(0.55f, 0.43f, 0.27f)); break;
                case HouseThingKind.Bar: mb.Box(Vector3.zero, new Vector3(1f, 0.012f, 0.012f), Palette.Timber); break;
                case HouseThingKind.Bell: mb.Prism(new Vector3(0f, -0.028f, 0f), 0.018f, 0.009f, 0.026f, 8, new Color(0.84f, 0.66f, 0.27f)); break;
                // a fish hangs by its tail (y 0 down)
                case HouseThingKind.Fish: mb.Ico(new Vector3(0f, -0.025f, 0f), 0.009f, new Vector3(1f, 2.6f, 0.6f), new Color(0.7f, 0.75f, 0.8f), 0.08f); break;
                case HouseThingKind.Coin: mb.Prism(Vector3.zero, ShopGeo.CoinR, ShopGeo.CoinR, 0.002f, 8, gold); break;
                case HouseThingKind.Loaf: mb.Ico(new Vector3(0f, 0.008f, 0f), 0.012f, new Vector3(1.4f, 0.8f, 1f), new Color(0.78f, 0.55f, 0.3f), 0.08f); break;
                case HouseThingKind.Apple: mb.Ico(Vector3.zero, 0.009f, Vector3.one, new Color(0.85f, 0.3f, 0.25f), 0.1f); break;
                // #878 (B91): a fish lying flat along z, split open (the pale belly up), a meat strip hanging, the fish basket, a hide (a unit
                // square plate facing z, scaled by its half width), the long pole along z (scaled by its length), a sack, the dog's stand-in, the mat
                // (a plate along z, scaled by its length and width)
                case HouseThingKind.FishFlat: mb.Ico(new Vector3(0f, 0.005f, 0f), 0.009f, new Vector3(0.7f, 0.5f, 2.6f), new Color(0.7f, 0.75f, 0.8f), 0.08f); break;
                case HouseThingKind.FishOpen: mb.Box(new Vector3(0f, 0.002f, 0f), new Vector3(0.016f, 0.004f, 0.042f), new Color(0.88f, 0.62f, 0.42f)); break;
                case HouseThingKind.Strip: mb.Box(new Vector3(0f, -0.03f, 0f), new Vector3(0.015f, 0.06f, 0.004f), new Color(0.45f, 0.2f, 0.14f)); break;
                case HouseThingKind.Basket: mb.Prism(new Vector3(0f, 0.014f, 0f), 0.024f, 0.02f, 0.028f, 8, new Color(0.62f, 0.5f, 0.32f)); break;
                case HouseThingKind.Hide: mb.Box(Vector3.zero, new Vector3(2f, 2f, 0.06f), new Color(0.72f, 0.55f, 0.38f)); break;
                case HouseThingKind.Pole: mb.Box(Vector3.zero, new Vector3(0.008f, 0.008f, 1f), Palette.Timber); break;
                case HouseThingKind.Sack: mb.Ico(new Vector3(0f, 0.018f, 0f), 0.02f, new Vector3(1f, 1.2f, 0.8f), new Color(0.78f, 0.7f, 0.5f), 0.06f); break;
                case HouseThingKind.Dog: mb.Ico(new Vector3(0f, 0.035f, 0f), 0.03f, new Vector3(0.6f, 0.55f, 1.3f), new Color(0.55f, 0.4f, 0.26f), 0.08f); break;
                case HouseThingKind.Mat: mb.Box(Vector3.zero, new Vector3(2f, 0.08f, 1f), new Color(0.72f, 0.55f, 0.38f)); break;
                default: mb.Ico(new Vector3(0f, 0.008f, 0f), 0.011f, Vector3.one, Palette.Accents[0], 0.1f); break; // a good (a pot, fruit)
            }
            m = mb.ToMesh("Trade_Thing_" + kind); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>#926: the bell rope's sally, a unit long up y (scaled to 0.034): red between cream bands, as PiecesChurch draws it on the hook.</summary>
        Mesh SallyMesh()
        {
            const int key = 2800 + 98;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(9398);
            mb.Box(new Vector3(0f, 0.118f, 0f), new Vector3(0.008f, 0.236f, 0.008f), Pieces.CSallyCream);
            mb.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.008f, 0.53f, 0.008f), Pieces.CSally);
            mb.Box(new Vector3(0f, 0.882f, 0f), new Vector3(0.008f, 0.236f, 0.008f), Pieces.CSallyCream);
            m = mb.ToMesh("Church_Sally"); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>#926: the church bell at radius 1, its pivot at the hanger (PiecesChurch.Bell's shapes; y up).</summary>
        Mesh ChurchBellMesh()
        {
            const int key = 2800 + 99;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(9399);
            var bronze = Color.LerpUnclamped(Palette.Flowers[1], Palette.Bark, 0.45f);
            mb.Prism(new Vector3(0f, -1.25f, 0f), 1f, 0.62f, 0.95f, 8, bronze, capBottom: true);
            mb.Prism(new Vector3(0f, -0.3f, 0f), 0.62f, 0.3f, 0.35f, 8, bronze);
            mb.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.35f, 0.3f, 0.25f), Palette.Iron);
            m = mb.ToMesh("Church_Bell"); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>A B87 / B90 beat's things, each where its path holds it now (on the ground, in a hand, gone), easing between its steps.</summary>
        void DrawTrade(Transform root, Material material, ref int used, CampScene s, float u, System.Func<Vector2, float, Vector3> g3, System.Func<CampScene, int, PegDollView> v, System.Func<PegDollView, Vector3> hand)
        {
            if (!tradeHouseUses.TryGetValue(s, out var h)) return;
            Vector3? HandOf(int m, bool left)
            {
                if (!(v(s, m) is PegDollView dv)) return null;
                if (!left) return hand(dv);
                return root.InverseTransformPoint(dv.armL.TransformPoint(new Vector3(0f, -PegDoll.ArmLen * dv.scale, 0f)));
            }
            Vector3? PosOf(HouseHold st)
            {
                switch (st.grip)
                {
                    case HouseGrip.Ground: return g3(new Vector2(st.at.x, st.at.z), st.at.y);
                    case HouseGrip.HandL: return HandOf(st.member, true);
                    case HouseGrip.Hands: case HouseGrip.Front: case HouseGrip.Back:
                    {
                        var r = HandOf(st.member, false); var l = HandOf(st.member, true);
                        return r.HasValue && l.HasValue ? (r.Value + l.Value) * 0.5f : r ?? l;
                    }
                    case HouseGrip.Pair:
                    {
                        var a = HandOf(st.member, false); var b = st.member2 >= 0 ? HandOf(st.member2, true) : null;
                        return a.HasValue && b.HasValue ? (a.Value + b.Value) * 0.5f : a ?? b;
                    }
                    case HouseGrip.Gone: return null;
                    default: return HandOf(st.member, false);
                }
            }
            foreach (var th in h.things)
            {
                if (th.path.Count == 0) continue;
                int i = -1;
                for (int j = 0; j < th.path.Count; j++) if (th.path[j].t <= u + 1e-4f) i = j;
                if (i < 0) { if (th.path[0].grip != HouseGrip.Ground) continue; i = 0; }
                var cur = th.path[i];
                var at = PosOf(cur);
                if (!at.HasValue) continue;
                var pos = at.Value;
                float k = cur.move > 1e-4f ? Mathf.Clamp01((u - cur.t) / cur.move) : 1f;
                if (k < 1f && i > 0 && PosOf(th.path[i - 1]) is Vector3 from)
                {
                    float e = k * k * (3f - 2f * k);
                    pos = Vector3.Lerp(from, pos, e) + Vector3.up * (cur.arc * Mathf.Sin(Mathf.PI * k));
                }
                var out3 = new Vector3(th.outward.x, 0f, th.outward.y);
                if (out3.sqrMagnitude < 1e-6f) out3 = Vector3.back;
                float tilt = th.TiltAt(u);
                var t = VPiece(root, material, used++, th.kind == HouseThingKind.Bell && th.halfWidth > 0f ? ChurchBellMesh() : TradeMesh(th.kind));
                t.localPosition = pos; t.localScale = Vector3.one;
                switch (th.kind)
                {
                    case HouseThingKind.Board:
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(-tilt, 0f, 0f);
                        t.localScale = new Vector3(Mathf.Max(0.02f, th.halfWidth * 2f), Mathf.Max(0.02f, th.length), 1f);
                        break;
                    case HouseThingKind.Stick:
                    {
                        float len = th.length > 0f ? th.length : 0.16f;
                        var dir = (out3.normalized * Mathf.Sin(tilt * Mathf.Deg2Rad) + Vector3.up * Mathf.Cos(tilt * Mathf.Deg2Rad)).normalized;
                        bool set = cur.grip == HouseGrip.Ground && k >= 1f;
                        t.localPosition = set ? pos : pos - dir * len * 0.35f;
                        t.localRotation = Quaternion.FromToRotation(Vector3.up, dir); t.localScale = new Vector3(1f, len, 1f);
                        break;
                    }
                    case HouseThingKind.Rope:
                    {
                        var first = th.path[0];
                        var top = th.hangFrom is Vector3 hf ? g3(new Vector2(hf.x, hf.z), hf.y) : g3(new Vector2(first.at.x, first.at.z), first.at.y + th.length); // #926: from the church's window
                        var d = top - pos;
                        t.localPosition = pos; t.localRotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up);
                        t.localScale = new Vector3(1f, d.magnitude, 1f);
                        if (th.hangFrom.HasValue)
                        {
                            BellRopeEndY = pos.y; BellDrawnAt = clock; bellBeatParts |= 1; // #926: the PlayMode test reads the rope's end
                            var up = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up; // the sally rides up the rope from its end, as on the hook
                            var sally = VPiece(root, material, used++, SallyMesh());
                            sally.localPosition = pos + up * 0.008f; sally.localRotation = Quaternion.FromToRotation(Vector3.up, up); sally.localScale = new Vector3(1f, 0.034f, 1f);
                        }
                        break;
                    }
                    case HouseThingKind.Bar:
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(0f, 0f, -tilt);
                        t.localScale = new Vector3(Mathf.Max(0.04f, th.length), 1f, 1f);
                        break;
                    case HouseThingKind.Bell when th.halfWidth > 0f:
                        // #926: the church bell (PiecesChurch's shape at its radius), rolled across its opening about its hanger, as the clips swing it:
                        // + tilt takes the bell to the right seen from in front (AnimBench: right = (-outward.y, outward.x)); about the outward axis a
                        // + Euler z took it left (Editor phase 2026-12-09: the sign flipped to match the signed-off clips)
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(0f, 0f, -tilt);
                        t.localScale = Vector3.one * th.halfWidth;
                        BellTiltNow = tilt; bellBeatParts |= 2;
                        break;
                    case HouseThingKind.Pole: // #878: along its way, tilted up by its tilt
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(-tilt, 0f, 0f);
                        t.localScale = new Vector3(1f, 1f, Mathf.Max(0.04f, th.length > 0f ? th.length : 0.2f));
                        break;
                    case HouseThingKind.Hide: // #878: a plate facing its way out, a unit square scaled to its half width (folded leather: a small one)
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(-tilt, 0f, 0f);
                        t.localScale = Vector3.one * Mathf.Max(0.008f, th.halfWidth > 0f ? th.halfWidth : 0.03f);
                        break;
                    case HouseThingKind.Mat: // #878: lying along its way (rolled: short and narrow), tilted by its tilt
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(0f, 0f, tilt);
                        t.localScale = new Vector3(Mathf.Max(0.01f, th.halfWidth), Mathf.Max(0.01f, th.halfWidth), Mathf.Max(0.02f, th.length));
                        break;
                    case HouseThingKind.FishFlat: case HouseThingKind.FishOpen: case HouseThingKind.Strip: case HouseThingKind.Dog: case HouseThingKind.Basket: case HouseThingKind.Sack:
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(-tilt, 0f, 0f);
                        break;
                    case HouseThingKind.Bell:
                    case HouseThingKind.Fish:
                        // swung about the hanging point along its facing (the bell's across the louvre, the fish along the bar)
                        t.localRotation = Quaternion.LookRotation(out3) * Quaternion.Euler(-tilt, 0f, 0f);
                        break;
                    default:
                        t.localRotation = Quaternion.identity;
                        break;
                }
            }
        }
    }

    public static partial class CampCheats
    {
        // B87.10 "Market parts (B87)"
        public static string MarketBellNow() => Do(CampUse.MarketBell);
        public static string StallShuttersUp() => Do(CampUse.MarketShutterUp);
        public static string StallShuttersDown() => Do(CampUse.MarketShutterDown);
        public static string BoothsPropNow() => Do(CampUse.MarketBooths);
        public static string FishRackHang() => Do(CampUse.FishRackHang);
        public static string FishRackSell() => Do(CampUse.FishRackSell);
        public static string FishRackPoke() => Do(CampUse.FishRackPoke);
        public static string FishRackIn() => Do(CampUse.FishRackIn);
        // B90.10 "B90 Shop counter"
        public static string ShopOpenUp() => Do(CampUse.ShopOpen);
        public static string ShopShutUp() => Do(CampUse.ShopShut);
        public static string BakeryOpenHatch() { CampLife.shopCheatBakery = true; return Do(CampUse.ShopOpen); }
        public static string ShopServe() => Do(CampUse.ShopServe);
        public static string ShopTwoCustomers() => Do(CampUse.ShopServe);
        public static string BakeryFirstBread() { CampLife.shopCheatBakery = true; return Do(CampUse.ShopServe); }
        public static string ShopLean() => Do(CampUse.ShopLean);
        public static string ShopKids() => Do(CampUse.ShopKids);
        /// <summary>B87.1 / B90.1: what the stall shutters, CV1's rack and the counters show now.</summary>
        /// <summary>AnimLab live setup: "ready" once a plaza stall is an AS2 / CS1 (else the stalls reroll: call it again).</summary>
        public static string PlazaShutterStall()
        {
            if (Camp == null) return "no PeopleView";
            string r = Camp.PlazaShutterReady();
            if (r != "rerolled") return r;
            return "rerolled: " + StallsReroll();
        }
        /// <summary>AnimLab live setup: a shop built if the town has none, then every shop and bakery in <paramref name="design"/>
        /// (0 A1, 1 A2, 2 C1, 3 C2).</summary>
        public static string ShopReady(int design)
        {
            var src = UnityEngine.Object.FindAnyObjectByType<SimLayoutSource>();
            if (src == null || src.Sim == null) return "no sim";
            bool has = false;
            foreach (var l in src.Sim.State.settle.lots) if (l.kind == LotKind.Shop && !l.retired) has = true;
            string built = has ? "a shop stands" : SimLayoutSource.DebugBuild(BuildingType.Shop);
            var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
            if (box != null) box.Refresh();
            return built + " | " + TradeAllTo(design);
        }
        public static string TradePartsNow() => Camp == null ? "no PeopleView" : Camp.TradePartsNow();
        /// <summary>B87.1 / B90.1: the view hour to <paramref name="hour"/> (shut at 20, open at 12), then what the parts show.</summary>
        public static string TradePartsAt(float hour) { PeopleView.DebugSetHour(hour); return TradePartsNow(); }
    }
}
