// #878 (B91, option B of both, signed off 2026-12-09): the smokehouse's and the tannery's uses in play. The beats are the beats worker's
// (View/Beats/SmokehouseScenes.cs, TanneryScenes.cs, RackGoScenes.cs); SmokeTanDirector builds them from a cast; this picks the cast and
// the hour. They are trade uses (IsTradeUse): DrawTrade draws their things, the bedtime cut and the cheats' Force reach them.
//
// When (B91.9): the plan drives the work it already plans: a fisher's HangFish at the smokehouse plays a.1 (the catch in), then the smoker
// splits and salts (a.2-a.3) and hangs the rods at the hatch (a.4); the rack-keeper's TakeDownFish there plays a.7; the tanner's ScrapeHide
// at the tannery plays c.3-c.4 (work mornings). The rest by the hour and a day's roll: a.5 morning and evening while fish hang, a.6 once a
// day, a.8 after a deer hunt's carry home, a.9 in the mat's months; c.1 when a hide comes in, c.2 work mornings, c.5 up to twice a day,
// c.7 / c.8 once; life at most once a view day each (b.3 and d.6 often, d.1 often for kids, b.1 and b.6 rare, the rest sometimes).
// B91.e: the racks go one a day (the fish rack, the hide rack, the mat) in the first year the smokehouse stands, at the first quiet hour.
// View-only: the counts stay the planner's (its fish chain moves the fish; a beat's Count fx moves nothing).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using LPlace = AquariumCiv.Life.Place;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        const int ThingSmokehouse = ThingVillageBase + 690, ThingTannery = ThingVillageBase + 691;

        long smokeTanDay = long.MinValue;
        readonly Dictionary<CampUse, int> smokeTanToday = new();
        readonly HashSet<int> caughtToday = new(), takenToday = new(), beamToday = new();
        /// <summary>a.1 → a.2-a.3 → a.4: the next step of the catch and when it may start (the smoker carried on).</summary>
        (CampUse use, float at, int worker)? smokeNext;
        /// <summary>B91.e: the racks already carried in this box (0 fish, 1 hide, 2 the mat); the cheat's next.</summary>
        readonly HashSet<int> racksGone = new();
        int racksCheatNext;
        int seenHides = -1;
        bool meatDue;
        readonly HashSet<CampScene> smokeFxFired = new();

        static bool IsSmokeTanUse(CampUse u) => SmokeTanDirector.IsSmokeTan(u);

        /// <summary>The smokehouse's (<paramref name="smoke"/>) or the tannery's lot as the beats see it. False before the town has it.</summary>
        bool SmokeTanLotNow(bool smoke, out SmokeTanLot lot, out Lot l)
        {
            lot = default; l = null;
            if (sim?.Settlement == null || sim.State.era != Era.Town) return false;
            l = smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery();
            if (l == null) return false;
            lot = SmokeTanBeats.LotOf(l.x, l.z, l.yaw, l.w, l.d);
            return true;
        }

        /// <summary>Whom the plan has at the building now (the smoker at the smokehouse, the tanner at the tannery), else Nobody.</summary>
        int PlannedAt(IReadOnlyList<PersonActivity> acts, PlaceKind kind, ICollection<int> not = null)
        {
            foreach (var a in acts)
                if (a.place.kind == kind && IsGrown(a) && !byKey.ContainsKey(a.who.Key) && (not == null || !not.Contains(a.who.Key)) && At(a.who.Key).HasValue) return a.who.Key;
            return Nobody;
        }

        bool IsElder(IReadOnlyList<PersonActivity> acts, int key)
        {
            foreach (var a in acts) if (a.who.Key == key) return planner.StageOf(a.who) == LifeStage.Elder;
            return false;
        }

        Vector2 StoreNear(SmokeTanLot lot) =>
            planner.Positions.TryGetPosition(LPlace.Land(PlaceKind.Stash), out float x, out float z) ? new Vector2(x, z) : lot.At(0f, -0.45f);

        /// <summary>B91.e: the camp rack's middle and its bar's way (0 fish, 1 hide, 2 the mat by the stash).</summary>
        bool RackOf(int which, out Vector2 rack, out Vector2 along)
        {
            rack = along = default;
            var place = which == 0 ? LPlace.Land(PlaceKind.FishRack, 1) : which == 1 ? LPlace.Land(PlaceKind.HideRack, 1) : LPlace.Land(PlaceKind.Stash, 1);
            if (!planner.Positions.TryGetPosition(place, out float x, out float z)) return false;
            rack = new Vector2(x, z);
            if (which == 2) rack += new Vector2(0.12f, -0.06f); // the mat lay beside the pile
            var fire = planner.FirePoint(out float fx, out float fz) ? new Vector2(fx, fz) : rack + Vector2.down;
            var d = rack - fire;
            along = d.sqrMagnitude > 1e-6f ? new Vector2(-d.y, d.x).normalized : Vector2.right;
            return true;
        }

        /// <summary>Starts <paramref name="use"/> (null: started, else why not). <paramref name="worker"/>: the person the plan sent (Nobody: the
        /// nearest grown-up); <paramref name="force"/>: a cheat (anyone not in a scene, from anywhere in the box).</summary>
        string StartSmokeTan(CampUse use, IReadOnlyList<PersonActivity> acts, float time, bool force, int worker = Nobody, int which = -1)
        {
            if (use == CampUse.RacksGo && which < 0) which = NextRack(force);
            if (use == CampUse.RacksGo && which < 0) return "the racks are already carried in";
            bool smoke = SmokeTanDirector.IsSmokehouse(use) || use == CampUse.RacksGo && which != 1;
            if (!SmokeTanLotNow(smoke, out var lot, out var l))
                return $"no {(smoke ? "smokehouse" : "tannery")} ('{(smoke ? "Smokehouse" : "Tannery")} now (jump to a town)' first)";
            int thing = smoke ? ThingSmokehouse : ThingTannery;
            if (ThingBusy(thing))
            {
                if (!force) return "the building is busy";
                foreach (var s in new List<CampScene>(scenes))
                    if (s.thing == thing) { foreach (int key in s.keys) byKey.Remove(key); scenes.Remove(s); }
                Index();
            }
            var (grown, kids) = SmokeTanDirector.Needs(use, which);
            var cast = new SmokeTanCast { a = Nobody, b = Nobody, which = Mathf.Max(0, which) };
            var taken = new List<int>();
            var near = lot.mid;
            if (grown > 0)
            {
                int a = worker;
                if (a == Nobody && !(use is CampUse.SmokeSniff or CampUse.TanShow))
                    a = PlannedAt(acts, smoke ? PlaceKind.Smokehouse : PlaceKind.Tannery);
                if (a == Nobody || !At(a).HasValue) a = VGrown(acts, near, force, taken);
                if (a == Nobody) return "no grown-up free";
                cast.a = a; cast.aAt = At(a).Value; taken.Add(a);
                if (grown > 1)
                {
                    int b = VGrown(acts, near, force, taken);
                    if (b == Nobody && use is not CampUse.SmokeWarmWall) return "a second grown-up needed";
                    if (b != Nobody) { cast.b = b; cast.bAt = At(b).Value; taken.Add(b); }
                }
            }
            if (kids > 0)
            {
                var ks = VKids(acts, near, kids, force, taken);
                if (ks.Count == 0 || use == CampUse.TanDare && ks.Count < 2) return "no kids near ('Two kids join the camp' first)";
                cast.kids = ks.ToArray();
                cast.kidsAt = new Vector2[ks.Count];
                for (int i = 0; i < ks.Count; i++) cast.kidsAt[i] = At(ks[i]).Value;
                if (grown == 0) { cast.a = ks[0]; cast.aAt = cast.kidsAt[0]; }
            }
            // the use's numbers and places
            int dry = sim.FishDryOn(now.day), hung = sim.FishOnRack;
            switch (use)
            {
                case CampUse.SmokeSplit: case CampUse.SmokeHang: cast.n = 4; break;
                case CampUse.SmokeCheck: cast.n = Mathf.Max(1, hung); cast.flag = force ? smokeTanToday.ContainsKey(use) : TradeHash(now.day, ThingSmokehouse, 11) < 1f / 3f; break;
                case CampUse.SmokeTakeDown: cast.n = Mathf.Max(1, dry > 0 ? dry : hung); cast.store = StoreNear(lot); break;
                case CampUse.SmokeSack: cast.store = StoreNear(lot); break;
                case CampUse.SmokeMeat: cast.n = 3; break;
                case CampUse.SmokeWarmWall: cast.elder = cast.b != Nobody ? IsElder(acts, cast.b) || force : IsElder(acts, cast.a); break;
                case CampUse.TanStretch: case CampUse.TanTakeDown: cast.which = (int)(now.day % 3); cast.pile = (int)(now.day % 2); break;
                case CampUse.RacksGo:
                    if (!RackOf(which, out cast.rack, out cast.along)) return "no camp rack to carry (no fire)";
                    cast.n = 2;
                    break;
            }
            if (use is CampUse.SmokeSniff or CampUse.TanNoses or CampUse.TanShow)
            {   // on past the yard to the other side of its front
                var from = use == CampUse.TanShow ? cast.bAt : cast.aAt;
                float side = Vector2.Dot(from - lot.mid, lot.Right) < 0f ? 1f : -1f;
                cast.to = lot.At(0.42f * side, -0.34f);
            }
            var u = SmokeTanDirector.Build(use, lot, cast, time);
            if (u == null) return "the cast is short";
            LabFace(lot.outward);
            AddHouse(u, thing);
            if (!scenes.Contains(u.scene)) return "refused (bedtime or a meal)";
            smokeTanToday[use] = smokeTanToday.TryGetValue(use, out int n0) ? n0 + 1 : 1;
            if (use == CampUse.RacksGo) racksGone.Add(which);
            return null;
        }

        int NextRack(bool force)
        {
            for (int i = 0; i < 3; i++) { int w = (force ? racksCheatNext + i : i) % 3; if (force || !racksGone.Contains(w)) { if (force) racksCheatNext = w + 1; return w; } }
            return -1;
        }

        /// <summary>Each frame in a village or town (KeepTrades): the day's reset, the chimney's thick smoke after a.5.</summary>
        void KeepSmokeTan()
        {
            if (now.day != smokeTanDay)
            {
                smokeTanDay = now.day; smokeTanToday.Clear(); caughtToday.Clear(); takenToday.Clear(); beamToday.Clear(); meatDue = false;
                if (smokeNext.HasValue && smokeNext.Value.at < clock - 600f) smokeNext = null;
            }
            if (planner != null && planner.SmokehouseFireKept(now)) FishRackView.KeepChimneyLit(0.5f); // tester 2026-12-10: the smoker's fire smokes
            foreach (var s in scenes)
            {
                if (KeepsChimneyLit(s.use)) FishRackView.KeepChimneyLit(0.5f); // round 2: a beat about the smoke shows smoke, fish on the rack or not
                if (s.use != CampUse.SmokeFeed || smokeFxFired.Contains(s)) continue;
                foreach (var f in s.fx)
                    if (SmokehouseScenes.FxOf(f) == SmokeTanFx.SmokeThick && clock - s.t0 >= f.time) { FishRackView.ThickenChimney(SmokehouseScenes.ThickFor); smokeFxFired.Add(s); break; }
            }
            if (smokeFxFired.Count > 8) smokeFxFired.RemoveWhere(s => !scenes.Contains(s));
        }

        /// <summary>#878 round 2: the smokehouse beats that are about its smoke: the chimney smokes while they play.</summary>
        static bool KeepsChimneyLit(CampUse u) => u is CampUse.SmokeHang or CampUse.SmokeFeed or CampUse.SmokeCheck or CampUse.SmokePlume
            or CampUse.SmokeSniff or CampUse.SmokeWarmWall;

        bool DueSmokeTan(CampUse u, float h, float from, float to, float chance, int max = 1)
        {
            if (h < from || h >= to || !LifeOk(u)) return false;
            int n = smokeTanToday.TryGetValue(u, out int c) ? c : 0;
            if (n >= max) return false;
            return TradeHash(now.day, (int)u, 300 + n) < chance;
        }

        /// <summary>Natural starts in a town (TryTrades): true when a B91 use started.</summary>
        bool TrySmokeTan(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            bool hasS = SmokeTanLotNow(true, out var sLot, out var sl), hasT = SmokeTanLotNow(false, out var tLot, out _);
            if (!hasS && !hasT) return false;
            bool rest = planner.IsRestDay(now.day);
            // the catch's next step (a.2-a.3, then a.4), the smoker carried on
            if (smokeNext is var (nu, nat, nw) && clock >= nat && !ThingBusy(ThingSmokehouse))
            {
                smokeNext = null;
                int smoker = nw != Nobody && At(nw).HasValue && !byKey.ContainsKey(nw) ? nw : Nobody;
                if (StartSmokeTan(nu, acts, time, false, smoker) == null)
                {
                    var last = scenes[^1];
                    if (nu == CampUse.SmokeSplit) smokeNext = (CampUse.SmokeHang, last.t0 + last.Length + 0.5f, last.keys.Count > 0 ? last.keys[0] : Nobody);
                    return true;
                }
            }
            // what the plan sends: a fisher's hang (a.1), the rack-keeper's take-down (a.7), the tanner's scrape (c.3-c.4)
            foreach (var a in acts)
            {
                int k = a.who.Key;
                if (a.moving || a.enRoute || byKey.ContainsKey(k) || !At(k).HasValue) continue;
                if (hasS && a.kind == ActivityKind.HangFish && a.place.kind == PlaceKind.Smokehouse && !caughtToday.Contains(k) && !ThingBusy(ThingSmokehouse))
                {
                    caughtToday.Add(k);
                    if (StartSmokeTan(CampUse.SmokeCatch, acts, time, false, k) == null)
                    {
                        var last = scenes[^1];
                        smokeNext = (CampUse.SmokeSplit, last.t0 + last.Length + 0.5f, Nobody);
                        return true;
                    }
                }
                if (hasS && a.kind == ActivityKind.TakeDownFish && a.place.kind == PlaceKind.Smokehouse && !takenToday.Contains(k) && !ThingBusy(ThingSmokehouse))
                {
                    takenToday.Add(k);
                    if (StartSmokeTan(CampUse.SmokeTakeDown, acts, time, false, k) == null) return true;
                }
                if (hasT && a.kind == ActivityKind.ScrapeHide && a.place.kind == PlaceKind.Tannery && h < 13f && !beamToday.Contains(k) && !ThingBusy(ThingTannery))
                {
                    beamToday.Add(k);
                    if (StartSmokeTan(CampUse.TanBeam, acts, time, false, k) == null) return true;
                }
                if (a.hunt == HuntPhase.CarryBack) meatDue = true; // a.8: a deer hunt's carry home
            }
            // B91.e: the racks go, one a day, in the smokehouse's first year (an older town's racks simply went)
            if (hasS && racksGone.Count < 3 && sim.State.month - sl.foundedMonth <= 12 && h >= 9f && h < 11f && !smokeTanToday.ContainsKey(CampUse.RacksGo)
                && StartSmokeTan(CampUse.RacksGo, acts, time, false) == null) return true;
            int cal = SeasonCalendar.OfMonth(now.day);
            var season = LifeClock.SeasonOf(now.day);
            bool fishHang = sim.FishOnRack > 0;
            // tester 2026-12-10: the day's smoker keeps the fire on a working day (LifePlanner.Smoker): the feeding, the check and the smoke's
            // life uses play while it smokes, fish hanging or not (a town with no catch never lit it)
            bool lit = fishHang || hasS && planner.SmokehouseFireKept(now);
            if (hasS && !ThingBusy(ThingSmokehouse))
            {
                bool cold = season == Season.Winter || season == Season.Autumn && cal >= 11 || season == Season.Spring && cal <= 3;
                if (lit && (DueSmokeTan(CampUse.SmokeFeed, h, 7f, 8.5f, 1f) || h >= 17f && DueSmokeTan(CampUse.SmokeFeed, h, 17f, 18.2f, 1f, 2)) && Go(CampUse.SmokeFeed)) return true;
                if (lit && DueSmokeTan(CampUse.SmokeCheck, h, 10f, 15f, 1f) && Go(CampUse.SmokeCheck)) return true;
                if (meatDue && DueSmokeTan(CampUse.SmokeMeat, h, 9f, 17f, 1f) && Go(CampUse.SmokeMeat)) return true;
                if (cal == BerryRabbitLife.SpreadMonth && DueSmokeTan(CampUse.SmokeBerries, h, 10f, 14f, 1f) && Go(CampUse.SmokeBerries)) return true;
                if (cal == BerryRabbitLife.SackMonth && DueSmokeTan(CampUse.SmokeSack, h, 10f, 14f, 1f) && Go(CampUse.SmokeSack)) return true;
                if (cold && DueSmokeTan(CampUse.SmokeWarmWall, h, 16f, 18.2f, season == Season.Winter ? Often : Sometimes) && Go(CampUse.SmokeWarmWall)) return true;
                if ((fishHang || sim.FishInPile > 0) && DueSmokeTan(CampUse.SmokeSneak, h, 10f, 16f, Rare) && Go(CampUse.SmokeSneak)) return true;
                if (lit && DueSmokeTan(CampUse.SmokePlume, h, 9f, 16.5f, Sometimes) && Go(CampUse.SmokePlume)) return true;
                if (smokeTanToday.ContainsKey(CampUse.SmokeTakeDown) && DueSmokeTan(CampUse.SmokeShare, h, 11f, 15f, Sometimes) && Go(CampUse.SmokeShare)) return true;
                if (lit && DueSmokeTan(CampUse.SmokeSniff, h, 9f, 17f, Sometimes))
                {
                    int w = Walker(acts, sLot.mid, false);
                    if (w != Nobody && StartSmokeTan(CampUse.SmokeSniff, acts, time, false, w) == null) return true;
                }
                if (DueSmokeTan(CampUse.SmokePup, h, 10f, 16f, VeryRare) && Go(CampUse.SmokePup)) return true;
            }
            if (hasT && !ThingBusy(ThingTannery))
            {
                if (seenHides < 0) seenHides = sim.HidesTotal;
                if (sim.HidesTotal > seenHides && h < 17f && Go(CampUse.TanHideIn)) { seenHides = sim.HidesTotal; return true; }
                if (!rest && DueSmokeTan(CampUse.TanStir, h, 7.5f, 9.5f, 1f) && Go(CampUse.TanStir)) return true;
                if (!rest && DueSmokeTan(CampUse.TanBark, h, 10f, 16f, Often, 2) && Go(CampUse.TanBark)) return true;
                if (!rest && DueSmokeTan(CampUse.TanStretch, h, 13f, 15f, 0.6f) && Go(CampUse.TanStretch)) return true;
                if (!rest && DueSmokeTan(CampUse.TanTakeDown, h, 15f, 16.5f, 0.5f) && Go(CampUse.TanTakeDown)) return true;
                if (!rest && DueSmokeTan(CampUse.TanWash, h, 16.5f, 17.5f, 1f) && Go(CampUse.TanWash)) return true;
                if (DueSmokeTan(CampUse.TanBreak, h, 12f, 13.5f, Often) && Go(CampUse.TanBreak)) return true;
                if (DueSmokeTan(CampUse.TanNoses, h, 9f, 17f, Often) && Walker(acts, tLot.mid, true) != Nobody && Go(CampUse.TanNoses)) return true;
                if (DueSmokeTan(CampUse.TanDare, h, 10f, 16f, Sometimes) && Go(CampUse.TanDare)) return true;
                if (DueSmokeTan(CampUse.TanShow, h, 10f, 16f, Sometimes))
                {
                    int w = Walker(acts, tLot.mid, false), t = PlannedAt(acts, PlaceKind.Tannery, new[] { w });
                    if (w != Nobody && t != Nobody && StartShow(acts, time, t, w)) return true;
                }
                if (DueSmokeTan(CampUse.TanBench, h, 17f, 18.2f, Sometimes) && Go(CampUse.TanBench)) return true;
            }
            return false;

            bool Go(CampUse u) => StartSmokeTan(u, acts, time, false) == null;
        }

        /// <summary>Someone walking past within 0.5 u of the building (a kid for d.1), else Nobody.</summary>
        int Walker(IReadOnlyList<PersonActivity> acts, Vector2 mid, bool kid)
        {
            foreach (var a in acts)
            {
                if (!a.moving || byKey.ContainsKey(a.who.Key) || a.hunt != HuntPhase.None || a.tent != TentPhase.None || HeldElsewhere(a)) continue;
                if (kid ? !IsKid(a) : !IsGrown(a)) continue;
                if (At(a.who.Key) is Vector2 p && (p - mid).sqrMagnitude < 0.5f * 0.5f) return a.who.Key;
            }
            return Nobody;
        }

        bool StartShow(IReadOnlyList<PersonActivity> acts, float time, int tanner, int neighbour)
        {
            if (!SmokeTanLotNow(false, out var lot, out _) || !(At(tanner) is Vector2 ta) || !(At(neighbour) is Vector2 na)) return false;
            float side = Vector2.Dot(na - lot.mid, lot.Right) < 0f ? 1f : -1f;
            var cast = new SmokeTanCast { a = tanner, aAt = ta, b = neighbour, bAt = na, to = lot.At(0.42f * side, -0.34f) };
            var u = SmokeTanDirector.Build(CampUse.TanShow, lot, cast, time);
            if (u == null) return false;
            AddHouse(u, ThingTannery);
            if (!scenes.Contains(u.scene)) return false;
            smokeTanToday[CampUse.TanShow] = 1;
            return true;
        }

        /// <summary>The cheats (CampCheats.SmokeTanUse → BeatHook → Do → Force → ForceTrade → here).</summary>
        string ForceSmokeTan(CampUse use) => StartSmokeTan(use, pv.Activities, clock, true);

        /// <summary>Tests and the panel: the B91 uses started today, and the racks carried in.</summary>
        public string SmokeTanStatus()
        {
            var sb = new System.Text.StringBuilder("B91 today:");
            foreach (var kv in smokeTanToday) sb.Append(' ').Append(kv.Key).Append(kv.Value > 1 ? " x" + kv.Value : "");
            sb.Append(" | racks gone: ").Append(racksGone.Count).Append(" | smokehouse ").Append(ThingBusy(ThingSmokehouse) ? "busy" : "free").Append(", tannery ").Append(ThingBusy(ThingTannery) ? "busy" : "free");
            return sb.ToString();
        }
    }
}
