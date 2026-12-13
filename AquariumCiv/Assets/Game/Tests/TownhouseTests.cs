using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain; // not UnityEngine.Terrain

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #861 step 2b (branch vs/861-step2b-townhouses, decisions.md 2026-12-03, for the owner to compare): once the church square stands,
    /// young households move out of crowded family homes into full-size houses on its edges (<see cref="Settlement.TryMoveOut"/>). The
    /// game's box (20 slots, married births as the game plays) is grown 130 years with the move-out houses and without (the step-2 layout) for
    /// the shot seeds 7 and 4242 and seed 11.
    /// </summary>
    public class TownhouseTests
    {
        // #979: the move-outs line the old church square; a church beside the green has only its forecourt (no house fronts): the whole
        // class pins the old centre (the new centre's move-outs: OverlapProbe979.Moves, 5 -> 1 over six seeds)
        [SetUp] public void OldCentre() => Placer.OldCentre = true;
        [TearDown] public void NewCentre() => Placer.OldCentre = false;

        static readonly int[] Seeds = { 7, 4242, 11 };
        /// <summary>The seeds whose squares have room for a full-size house away from the crowded home (seed 11's church square and plaza
        /// are hemmed in: no spot fits a full-size home, so nobody moves there, by the owner's rule of 2026-12-03: never shrunk).</summary>
        static readonly int[] MoveSeeds = { 7, 4242 };
        /// <summary>[est] the first move comes within this many years of the church square (measured 2026-12-03: 2, 3 and 3 years).</summary>
        const int FirstMoveWithinYears = 10;

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        static SimConfig GameBox() => new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };

        /// <summary>One grown box and what was seen on the way.</summary>
        internal sealed class Run
        {
            public SimCore sim;
            public long squareAt = -1, townAt = -1;
            public Dictionary<int, int> frontsAt20, frontsAtEnd;
            public readonly List<string> yearly = new List<string>();
            public readonly List<string> problems = new List<string>();
            public readonly List<(long month, MoveOut m)> moves = new List<(long, MoveOut)>();
            public int checkedLots;
        }

        static readonly Dictionary<(int, bool), Run> Runs = new Dictionary<(int, bool), Run>();

        /// <summary>The game box of <paramref name="seed"/> grown 130 years with the move-out houses on or off. Each month: whose home each living
        /// person had before it; each move is checked against it (the household's head lived in the old home, lives in the new one now,
        /// the new one is a house on a square); each new one keeps off the road mouths as they were.</summary>
        internal static Run Grow(int seed, bool on)
        {
            if (Runs.TryGetValue((seed, on), out var had)) return had;
            bool was = Settlement.TownhousesEnabled;
            Settlement.TownhousesEnabled = on;
            var r = new Run();
            try
            {
                var cfg = GameBox();
                var sim = r.sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                var st = sim.Settlement;
                var mouths = new List<int>();
                var homeBefore = new Dictionary<int, int>();
                var headBefore = new Dictionary<int, int>();
                for (int m = 0; m < 130 * 12; m++)
                {
                    homeBefore.Clear(); headBefore.Clear();
                    foreach (var n in sim.State.notables) if (n.alive) { homeBefore[n.id] = st.HomeOf(n)?.id ?? 0; headBefore[n.id] = st.HouseholdHead(n).id; }
                    SquareFrontage.Mouths(st, mouths);
                    int lotsBefore = st.Lots.Count, movesBefore = st.State.moves.Count;
                    Month(sim);
                    if (r.squareAt < 0 && st.ChurchSquare() != null) r.squareAt = sim.State.month;
                    if (r.townAt < 0 && sim.State.era == Era.Town) r.townAt = sim.State.month;
                    for (int i = lotsBefore; i < st.Lots.Count; i++)
                    {
                        var l = st.Lots[i];
                        if (l.kind != LotKind.SquareHome) continue;
                        r.checkedLots++;
                        foreach (int c in mouths)
                            if (SiteMap.PointRectDist(SiteMap.CXc(c), SiteMap.CZc(c), l.x, l.z, l.yaw, l.w, l.d) < SquareFrontage.MouthClear - 1e-4f)
                                r.problems.Add($"month {sim.State.month}: square house {l.id} closes off the road mouth at cell {c}");
                        if (st.SquareOfHome(l) < 0) r.problems.Add($"month {sim.State.month}: square house {l.id} fronts no square");
                    }
                    for (int i = movesBefore; i < st.State.moves.Count; i++)
                    {
                        var mv = st.State.moves[i];
                        r.moves.Add((sim.State.month, mv));
                        var head = sim.FindNotable(mv.head);
                        if (head == null || !head.alive) { r.problems.Add($"move {i}: the head {mv.head} is no living person"); continue; }
                        // the household lived in the old home when the month began (unless it was only formed this month: a wedding, a birthday)
                        bool sameHousehold = headBefore.TryGetValue(head.id, out int h0) && h0 == head.id;
                        if (sameHousehold && (!homeBefore.TryGetValue(head.id, out int was0) || was0 != mv.fromLot)) r.problems.Add($"move {i}: {head.name} lived in lot {was0}, not {mv.fromLot}");
                        var old = st.Lots.Find(l => l.id == mv.fromLot);
                        if (old == null || old.retired || old.id == mv.toLot || !Encyclopedia.IsHome(old.kind)) r.problems.Add($"move {i}: the old home {mv.fromLot} is no other home standing");
                        if (old != null && old.foundedMonth >= sim.State.month) r.problems.Add($"move {i}: the old home is new");
                        var now = st.HomeOf(head);
                        if (now == null || now.id != mv.toLot || now.kind != LotKind.SquareHome) r.problems.Add($"move {i}: {head.name} lives in {now?.id} ({now?.kind}), not the square house {mv.toLot}");
                        if (mv.partner >= 0 && st.HomeOf(sim.FindNotable(mv.partner))?.id != mv.toLot) r.problems.Add($"move {i}: the partner stayed behind");
                        if (sim.State.notables.Count(n => n.alive && st.HouseholdHead(n).id == head.id) < 2) r.problems.Add($"move {i}: {head.name} moved alone (a household is never one person)");
                    }
                    if (sim.State.month % 12 == 0)
                        r.yearly.Add($"{sim.State.month / 12} {sim.State.era} pop {sim.State.population} notables {string.Join(",", sim.State.notables.Select(n => n.id + (n.alive ? "" : "+")))} buildings {string.Join(",", sim.State.buildings.Select(b => b.type))}");
                    if (r.townAt >= 0 && sim.State.month - r.townAt == 20 * 12) r.frontsAt20 = SquareFrontage.Count(st);
                }
                r.frontsAtEnd = SquareFrontage.Count(st);
            }
            finally { Settlement.TownhousesEnabled = was; }
            Runs[(seed, on)] = r;
            return r;
        }

        static int Church(Dictionary<int, int> n) => n != null && n.TryGetValue(SquareCentres.Church, out int k) ? k : -1;
        static int Plaza(Dictionary<int, int> n) => n != null && n.TryGetValue(SquareCentres.Plaza, out int k) ? k : -1;

        [Category("Slow")]
        [Test]
        public void AHouseGoesUpOnTheChurchSquare_FilledByAHouseholdThatMovedOut([ValueSource(nameof(MoveSeeds))] int seed)
        {
            var r = Grow(seed, true);
            var st = r.sim.Settlement;
            Assert.GreaterOrEqual(r.squareAt, 0, "the church square stands");
            CollectionAssert.IsEmpty(r.problems);
            Assert.Greater(r.moves.Count, 0, "a household moved");
            var first = r.moves[0];
            Assert.LessOrEqual(first.month - r.squareAt, FirstMoveWithinYears * 12, $"the first move {first.month / 12} years in, the church square at {r.squareAt / 12}");
            var house = st.Lots.Find(l => l.id == first.m.toLot);
            Assert.AreEqual(LotKind.SquareHome, house.kind);
            Assert.AreEqual(SquareCentres.Church, st.SquareOfHome(house), "the first house lines the church square");
            // a normal full-size home (the owner, 2026-12-03: no narrow terrace houses, never shrunk)
            var hut = Encyclopedia.Of(LotKind.Hut);
            foreach (var l in st.SquareHomes())
            {
                Assert.That(l.w, Is.InRange(hut.wMin - 1e-4f, hut.wMax + 1e-4f), $"house {l.id}: a home's full width");
                Assert.That(l.d, Is.InRange(hut.dMin - 1e-4f, hut.dMax + 1e-4f), $"house {l.id}: a home's full depth");
            }
            Assert.LessOrEqual(st.HomesOn(SquareCentres.Church), Settlement.MaxOnChurch);
            Assert.LessOrEqual(st.HomesOn(SquareCentres.Plaza), Settlement.MaxOnPlaza);
            // real people live in every house that was moved into
            var home = new HashSet<int>();
            foreach (var n in r.sim.State.notables) if (n.alive && st.HomeOf(n) is Lot h && h.kind == LotKind.SquareHome) home.Add(h.id);
            Assert.Greater(home.Count, 0, "named people live on the square now");
            TestContext.Progress.WriteLine($"seed {seed}: church square year {r.squareAt / 12}, moves {string.Join("; ", r.moves.Select(x => $"year {x.month / 12} lot {x.m.fromLot} -> {x.m.toLot}"))}, houses {st.SquareHomes().Count}, lived in {home.Count}");
        }

        /// <summary>The moves only change which home a household keeps: the population, the named people (born, died, the same ids) and the
        /// economy's buildings are the same, year by year, as in the box without the move-out houses.</summary>
        [Category("Slow")]
        [Test]
        public void NobodyIsBornOrLost_TheEconomyIsTheSame([ValueSource(nameof(Seeds))] int seed)
        {
            Placer.OldCentre = true; // #979: the move-outs line the old church square (see AnOldSaveLoads_NothingMoves)
            (Run on, Run off) r;
            try { r = (Grow(seed, true), Grow(seed, false)); } finally { Placer.OldCentre = false; }
            var (on, off) = r;
            if (System.Array.IndexOf(MoveSeeds, seed) >= 0) Assert.Greater(on.moves.Count, 0);
            Assert.AreEqual(off.yearly.Count, on.yearly.Count);
            for (int i = 0; i < on.yearly.Count; i++) Assert.AreEqual(off.yearly[i], on.yearly[i], $"seed {seed}, year {i + 1}");
            Assert.AreEqual(0, off.sim.Settlement.SquareHomes().Count, "none without the rule");
            Assert.AreEqual(off.sim.State.buildings.Count, on.sim.State.buildings.Count, "no slot taken");
        }

        /// <summary>A move never goes next door: never within
        /// <see cref="Settlement.NearDoor"/> of the old door (seen in the first build: grown children stepping one house along).</summary>
        [Category("Slow")]
        [Test]
        public void NoMoveGoesNextDoor([ValueSource(nameof(MoveSeeds))] int seed)
        {
            var r = Grow(seed, true);
            var st = r.sim.Settlement;
            Assert.Greater(r.moves.Count, 0);
            foreach (var (month, m) in r.moves)
            {
                var from = st.Lots.Find(l => l.id == m.fromLot); var to = st.Lots.Find(l => l.id == m.toLot);
                float gap = Terrain.Dist(from.doorX, from.doorZ, to.doorX, to.doorZ);
                Assert.GreaterOrEqual(gap, Settlement.NearDoor, $"year {month / 12}: {m.fromLot} -> {m.toLot}, doors {gap:0.00} u apart");
            }
        }

        [Category("Slow")]
        [Test]
        public void TheSquareHousesAreSane_NoOverlaps_DoorsReached_MouthsOpen([ValueSource(nameof(MoveSeeds))] int seed)
        {
            var r = Grow(seed, true);
            var st = r.sim.Settlement; var map = st.Map;
            var s = SettleChecks.Check(st, r.sim.State.buildings);
            Assert.AreEqual(0, s.overlaps, s.ToString());
            Assert.AreEqual(0, s.unconnected, s.ToString());
            Assert.AreEqual(0, s.inMargin, s.ToString());
            Assert.Greater(r.checkedLots, 0);
            CollectionAssert.IsEmpty(r.problems);
            var reach = SettleChecks.ReachFromGreen(map);
            foreach (var l in st.SquareHomes())
            {
                Assert.IsTrue(map.lot[l.door] == 0 || Settlement.IsSquareLot(map.lot[l.door]), $"house {l.id}: its door on open ground");
                Assert.IsTrue(reach[l.door], $"house {l.id}: its door reached from the green");
                float e = SquareFrontage.Edge(SquareFrontage.Squares(st).Find(q => q.id == st.SquareOfHome(l)), l.doorX, l.doorZ, out _, out _);
                Assert.Less(e, SquareFrontage.Reach + 0.1f, $"house {l.id}: its door opens toward the square");
                SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, 0f, cells);
                foreach (int c in cells) Assert.IsFalse(map.square[c] || map.centreCell[c], $"house {l.id} on a square's or the centre's ground");
            }
            // the squares' own ground and furniture: nothing but the square on it
            for (int c = 0; c < SiteMap.N; c++)
                if (map.square[c]) Assert.IsTrue(map.lot[c] == 0 || Settlement.IsSquareLot(map.lot[c]), $"square cell {c} under lot {map.lot[c]}");
            // and the end state's road mouths are open ground, reached
            var mouths = new List<int>();
            SquareFrontage.Mouths(st, mouths);
            foreach (int c in mouths) { Assert.AreEqual(0, map.lot[c], $"mouth cell {c}"); Assert.IsTrue(reach[c], $"mouth cell {c} reached"); }
        }
        static readonly List<int> cells = new List<int>();

        /// <summary>The fronts on the church square (the step-2 count, each square house one front) at town + 20 years and at year 130:
        /// never fewer than the step-2 layout, more on every seed by year 130.</summary>
        [Category("Slow")]
        [Test]
        public void TheChurchSquareGetsMoreFronts([ValueSource(nameof(MoveSeeds))] int seed)
        {
            var on = Grow(seed, true); var off = Grow(seed, false);
            string both = $"seed {seed}: step 2 church {Church(off.frontsAt20)} / {Church(off.frontsAtEnd)}, plaza {Plaza(off.frontsAt20)} / {Plaza(off.frontsAtEnd)}; "
                          + $"with move-outs church {Church(on.frontsAt20)} / {Church(on.frontsAtEnd)}, plaza {Plaza(on.frontsAt20)} / {Plaza(on.frontsAtEnd)} (town + 20 / year 130)";
            TestContext.Progress.WriteLine(both);
            Assert.GreaterOrEqual(Church(on.frontsAt20), Church(off.frontsAt20), both);
            Assert.Greater(Church(on.frontsAtEnd), Church(off.frontsAtEnd), both);
            Assert.GreaterOrEqual(Church(on.frontsAtEnd) + Plaza(on.frontsAtEnd), Church(off.frontsAtEnd) + Plaza(off.frontsAtEnd), both);
        }

        /// <summary>A save from before the rule (no moves list, no square house) loads, keeps every lot where it was and grows on.</summary>
        [Test]
        public void AnOldSaveLoads_NothingMoves()
        {
            // #979: the move-outs line the old church square; a church beside the green has only its forecourt (no house fronts), so these
            // pin the old centre (the new centre's move-outs: OverlapProbe979.Moves)
            Placer.OldCentre = true;
            try {
            var cfg = GameBox();
            var sim = new SimCore(cfg, SimCore.NewWorld(4242, cfg));
            bool was = Settlement.TownhousesEnabled; Settlement.TownhousesEnabled = false;
            try { for (int m = 0; m < 46 * 12; m++) Month(sim); }
            finally { Settlement.TownhousesEnabled = was; }
            Assume.That(sim.Settlement.ChurchSquare() != null, "a church square by year 46");
            string json = JsonUtility.ToJson(sim.State);
            json = System.Text.RegularExpressions.Regex.Replace(json, ",?\\s*\"moves\"\\s*:\\s*\\[\\s*\\]", "");
            StringAssert.DoesNotContain("\"moves\"", json, "an old save has no moves list");
            var loaded = new SimCore(cfg, JsonUtility.FromJson<SimState>(json));
            var before = sim.State.settle.lots.Select(l => (l.id, l.kind, l.x, l.z, l.yaw, l.w, l.d)).ToList();
            var st = loaded.Settlement;
            CollectionAssert.AreEqual(before, loaded.State.settle.lots.Select(l => (l.id, l.kind, l.x, l.z, l.yaw, l.w, l.d)).ToList(), "every lot where it was");
            Assert.IsNotNull(loaded.State.settle.moves);
            for (int m = 0; m < 6 * 12; m++) Month(loaded);
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i], (loaded.State.settle.lots[i].id, loaded.State.settle.lots[i].kind, loaded.State.settle.lots[i].x, loaded.State.settle.lots[i].z, loaded.State.settle.lots[i].yaw, loaded.State.settle.lots[i].w, loaded.State.settle.lots[i].d), "old lots never move");
            Assert.Greater(loaded.State.settle.moves.Count, 0, "the loaded box's young households move out from then on");
            } finally { Placer.OldCentre = false; }
        }

        [Test]
        public void TheMoveOutLine_FollowsTheStyleGuide()
        {
            foreach (var line in new[]
            {
                SimCore.MoveOutText("Lambert", "Cobb", "Baldo", Era.Town, true), SimCore.MoveOutText("Quill", null, "Rosa", Era.Town, true),
                SimCore.MoveOutText("Hamo", null, null, Era.Town, true), SimCore.MoveOutText("Iris", "Lambert", null, Era.Village, false),
            })
            {
                Assert.LessOrEqual(line.Split(' ').Length, 30, line);
                Assert.IsFalse(line.Contains("—") || line.Contains("–"), line);
                foreach (var outside in new[] { "world", "city", "sea", "aquarium", "tank", "box" }) StringAssert.DoesNotContain(outside, line);
                Assert.IsTrue(char.IsUpper(line[0]) && line.EndsWith("."), line);
            }
            Assert.AreEqual("Lambert and Cobb left Baldo's crowded house for a house on the church square.", SimCore.MoveOutText("Lambert", "Cobb", "Baldo", Era.Town, true));
            StringAssert.Contains("hut", SimCore.MoveOutText("Iris", null, null, Era.Village, true), "the village's word");
        }

        /// <summary>The History line is written with its own id (the shared ids never shift) and names the household.</summary>
        [Category("Slow")]
        [Test]
        public void EachMoveHasItsHistoryLine()
        {
            var r = Grow(4242, true);
            var lines = r.sim.State.chronicle.Where(e => e.kind == SimCore.MovedOutKind).ToList();
            Assert.AreEqual(r.moves.Count, lines.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                Assert.AreEqual(SimCore.MoveLineIdBase + i, lines[i].id);
                Assert.AreEqual(r.moves[i].m.head, lines[i].notableId);
                StringAssert.StartsWith(r.sim.FindNotable(r.moves[i].m.head).name, lines[i].text);
            }
        }

        /// <summary>The panel's "Move a young household to the square now": a box whose church square stands gets the move at once.</summary>
        [Test]
        public void TheCheat_MovesAHouseholdNow()
        {
            // #979: the move-outs line the old church square; a church beside the green has only its forecourt (no house fronts), so these
            // pin the old centre (the new centre's move-outs: OverlapProbe979.Moves)
            Placer.OldCentre = true;
            try {
            var cfg = GameBox();
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            bool was = Settlement.TownhousesEnabled; Settlement.TownhousesEnabled = false;
            try { while (sim.Settlement.ChurchSquare() == null && sim.State.month < 60 * 12) Month(sim); }
            finally { Settlement.TownhousesEnabled = was; }
            Assume.That(sim.Settlement.ChurchSquare() != null);
            int pop = sim.State.population;
            string said = sim.DebugMoveOutNow();
            StringAssert.Contains("moved", said);
            Assert.AreEqual(1, sim.State.settle.moves.Count, said);
            // the cheat shows the carry: a couple (2+ people walk their things over), never one person alone
            var mv = sim.State.settle.moves[0];
            Assert.GreaterOrEqual(mv.partner, 0, said + ": the cheat moves a couple");
            Assert.GreaterOrEqual(sim.State.notables.Count(n => n.alive && sim.Settlement.HouseholdHead(n).id == mv.head), 2, said);
            Assert.AreEqual(1, sim.Settlement.SquareHomes().Count, "a house stands");
            Assert.AreEqual(pop, sim.State.population);
            } finally { Placer.OldCentre = false; }
        }

        /// <summary>Life: the household that moved has its square house as home (its door, its walks), not a stand-in; the move-out beat
        /// walks them to the old door and carries a bundle to the new one, then lets them back into their day.</summary>
        [Category("Slow")]
        [Test]
        public void TheHouseholdLivesThere_AndCarriesItsThingsOver()
        {
            // a fresh move (by the cheat, as soon as the church square stands): the box grown 130 years has outlived its movers
            var cfg = GameBox();
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            bool was = Settlement.TownhousesEnabled; Settlement.TownhousesEnabled = false;
            try { while (sim.Settlement.ChurchSquare() == null && sim.State.month < 60 * 12) Month(sim); }
            finally { Settlement.TownhousesEnabled = was; }
            Assume.That(sim.Settlement.ChurchSquare() != null);
            var st = sim.Settlement;
            StringAssert.Contains("moved", sim.DebugMoveOutNow());
            var m = sim.State.settle.moves.Last();
            var house = st.Lots.Find(l => l.id == m.toLot);
            var planner = LifePlanner.Wired(sim);
            var who = PersonRef.Notable(m.head);
            var home = planner.HomeOf(who);
            Assert.AreEqual(PlaceKind.Home, home.kind);
            Assert.AreEqual(house.buildingId, home.buildingId, "the square house is their home");
            Assert.IsTrue(planner.IsValidPlace(home));
            var cast = new List<int>();
            Assert.IsTrue(planner.MoveOutCast(m, cast, out int from, out int to));
            Assert.AreEqual(house.buildingId, to);
            CollectionAssert.Contains(cast, m.head);
            long day = sim.State.month;
            var at = new ViewTime(day, 10f);
            Assert.IsTrue(planner.StartMoveOut(cast, from, to, at, true, out float secs, out string why), why);
            Assert.That(secs, Is.InRange(LifePlanner.MoveOutTakeSeconds, LifePlanner.MoveOutMaxSeconds));
            bool carried = false, there = false;
            for (float s = 0f; s <= secs; s += 0.25f)
            {
                var a = planner.Plan(who, LifeClock.Advance(at, s));
                if (a.kind == ActivityKind.Carry && a.prop == Prop.Goods && a.place.buildingId == to) carried = true;
                if (!a.moving && a.place.buildingId == to) there = true;
            }
            Assert.IsTrue(carried, "carries a bundle to the new door");
            Assert.IsTrue(there, "stands at the new door");
            Assert.IsFalse(planner.InLifeStory(who, LifeClock.Advance(at, secs + 20f)), "back in the day");
        }

        [Explicit("probe: moves and fronts in the game box")]
        [Test]
        public void Probe_Moves([Values(7, 4242, 11)] int seed)
        {
            foreach (bool on in new[] { false, true })
            {
                bool was = Settlement.TownhousesEnabled; Settlement.TownhousesEnabled = on;
                try
                {
                    var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
                    var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                    var st = sim.Settlement; long town = -1;
                    for (int m = 0; m < 130 * 12; m++)
                    {
                        Month(sim);
                        if (town < 0 && sim.State.era == Era.Town) town = sim.State.month;
                        bool at20 = town >= 0 && sim.State.month - town == 20 * 12, end = m == 130 * 12 - 1;
                        if (at20 || end)
                        {
                            var n = SquareFrontage.Count(st);
                            TestContext.Progress.WriteLine($"seed {seed} {(on ? "after " : "before")} {(at20 ? "town+20" : "year 130")}: year {sim.State.month / 12} pop {sim.State.population} church sq fronts {(n.TryGetValue(SquareCentres.Church, out int c) ? c : -1)} plaza fronts {(n.TryGetValue(SquareCentres.Plaza, out int q) ? q : -1)} square houses {st.SquareHomes().Count} moves {st.State.moves.Count} | {SettleChecks.Check(st, sim.State.buildings)}");
                        }
                    }
                    if (on) foreach (var e in sim.State.chronicle) if (e.kind == SimCore.MovedOutKind) TestContext.Progress.WriteLine($"   year {e.month / 12}: {e.text}");
                    if (on) foreach (var l in st.SquareHomes()) TestContext.Progress.WriteLine($"   unit {l.id - Settlement.SquareHomeLotIdBase} sq {st.SquareOfHome(l)} ({l.x:0.00},{l.z:0.00}) {l.w:0.000}x{l.d:0.00} yaw {l.yaw:0} door {l.door}");
                }
                finally { Settlement.TownhousesEnabled = was; }
            }
        }

        [Explicit("probe: the frontage tries of the square houses")]
        [Test]
        public void Probe_RowTrace([Values(7, 11)] int seed)
        {
            ClusterPlacer.FrontageTrace = t => { if (t.Contains("SquareHome")) TestContext.Progress.WriteLine("   " + t); };
            try
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                for (int m = 0; m < 80 * 12; m++) Month(sim);
                var st = sim.Settlement;
                TestContext.Progress.WriteLine($"church sq {st.ChurchSquare()?.x:0.00},{st.ChurchSquare()?.z:0.00} plaza {st.Plaza()?.x:0.00},{st.Plaza()?.z:0.00}");
                var map = st.Map; var cs = st.ChurchSquare();
                for (int j = SiteMap.CellAt(0f, cs.z + 1.2f) / SiteMap.NX; j >= SiteMap.CellAt(0f, cs.z - 1.2f) / SiteMap.NX; j--)
                {
                    var rowS = new System.Text.StringBuilder($"{SiteMap.CZ(j),5:0.00} ");
                    for (int i = SiteMap.CellAt(cs.x - 1.4f, 0f) % SiteMap.NX; i <= SiteMap.CellAt(cs.x + 1.4f, 0f) % SiteMap.NX; i++)
                    {
                        int c = SiteMap.Index(i, j); int lot = map.lot[c];
                        char ch = lot == Settlement.ChurchSquareLotId ? 'C' : lot == Settlement.PlazaLotId ? 'P' : lot != 0 ? (char)('a' + st.LotById(lot).id % 26) : map.centreCell[c] ? '+' : map.Green(c) ? 'G' : map.square[c] ? 'T' : map.tier[c] >= PathNet.Trail ? '.' : ' ';
                        rowS.Append(ch);
                    }
                    TestContext.Progress.WriteLine(rowS.ToString());
                }
                foreach (var l in st.Lots) if (!l.retired && System.Math.Abs(l.x - cs.x) < 1.4f && System.Math.Abs(l.z - cs.z) < 1.2f) TestContext.Progress.WriteLine($"{(char)('a' + l.id % 26)} lot {l.id} {l.kind} ({l.x:0.00},{l.z:0.00}) {l.w:0.00}x{l.d:0.00} yaw {l.yaw:0}");
                TestContext.Progress.WriteLine(sim.DebugMoveOutNow());
            }
            finally { ClusterPlacer.FrontageTrace = null; }
        }

        [Explicit("probe: why nobody moves, year by year")]
        [Test]
        public void Probe_Why([Values(7, 4242, 11)] int seed, [Values(false, true)] bool on)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            var st = sim.Settlement;
            bool was = Settlement.TownhousesEnabled; Settlement.TownhousesEnabled = on;
            try
            {
                for (int m = 0; m < 130 * 12; m++)
                {
                    Month(sim);
                    if (sim.State.month % 12 != 0 || st.ChurchSquare() == null) continue;
                    var res = st.Residents();
                    string homes = string.Join(" ", res.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}:{kv.Value}"));
                    var crowded = new List<string>();
                    foreach (var n in sim.State.notables)
                    {
                        if (!n.alive || n.age < SimCore.AdultAge || st.HouseholdHead(n) != n) continue;
                        var h = st.HomeOf(n); if (h == null || res[h.id] < Settlement.FullAt) continue;
                        var par = sim.State.notables.Find(q => q.id == n.parentId);
                        var pa = n.partnerId >= 0 ? sim.State.notables.Find(q => q.id == n.partnerId) : null;
                        crowded.Add($"{n.name}({n.age:0}{(pa != null && pa.alive ? "+" + pa.name + "(" + pa.age.ToString("0") + ")" : "")}, parent {(par == null ? "-" : par.name + (par.alive ? "" : "+") + "@" + (par.alive ? st.HomeOf(par)?.id.ToString() : "dead"))})@{h.id}");
                    }
                    st.FindMover(out var head, out _, out _, out _, Settlement.FullAt);
                    TestContext.Progress.WriteLine($"seed {seed} {on} empty {st.EmptySquareHome()?.id} year {sim.State.month / 12}: homes {homes} | heads in crowded homes: {string.Join("; ", crowded)} | mover {head?.name}");
                }
            }
            finally { Settlement.TownhousesEnabled = was; }
        }

        [Explicit("probe: every frontage spot of a square house on the grown box (local u, v on the church square)")]
        [Test]
        public void Probe_Spots([Values(7)] int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            var st = sim.Settlement;
            var buf = new List<string>();
            bool shown = false;
            System.Func<float, float, string> uv = (x, z) =>
            {
                var cs = st.ChurchSquare(); if (cs == null) return "";
                float r = cs.yaw * (System.MathF.PI / 180f), co = System.MathF.Cos(r), sn = System.MathF.Sin(r);
                float dx = x - cs.x, dz = z - cs.z; return $"u {dx * co - dz * sn:0.00} v {dx * sn + dz * co:0.00}";
            };
            SquareFrontage.Dropped = (side, t, row, why) => buf.Add($"  drop side {side} t {t:0.00} row {row}: {why}");
            ClusterPlacer.FrontageEach = c =>
            {
                var eco = sim.State.eco;
                SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0.1f, cells);
                int trees = 0; foreach (int k in cells) if (eco != null && eco.cover != null && ((AquariumCiv.Sim.Eco.EcoCover)eco.cover[k] == AquariumCiv.Sim.Eco.EcoCover.Tree || (AquariumCiv.Sim.Eco.EcoCover)eco.cover[k] == AquariumCiv.Sim.Eco.EcoCover.Young)) trees++;
                buf.Add($"  spot sq {c.square} {uv(c.x, c.z)} yaw {c.yaw:0} score {c.score:0.00} trees {trees}: {c.reject ?? "ok"}");
            };
            ClusterPlacer.FrontageTrace = t =>
            {
                if (t.Contains("SquareHome"))
                {
                    if (!shown)
                    {
                        shown = true;
                        var cs = st.ChurchSquare();
                        TestContext.Progress.WriteLine($"church sq ({cs.x:0.00},{cs.z:0.00}) {cs.w:0.00}x{cs.d:0.00} yaw {cs.yaw:0}; green {uv(st.Map.greenX, st.Map.greenZ)}");
                        foreach (var l in st.Lots) if (!l.retired && System.Math.Abs(l.x - cs.x) < 1.6f && System.Math.Abs(l.z - cs.z) < 1.6f) TestContext.Progress.WriteLine($"  lot {l.id} {l.kind} {uv(l.x, l.z)} {l.w:0.00}x{l.d:0.00} yaw {l.yaw:0}");
                    }
                    foreach (var x in buf) TestContext.Progress.WriteLine(x);
                    TestContext.Progress.WriteLine(t);
                }
                buf.Clear();
            };
            try { for (int m = 0; m < 130 * 12; m++) Month(sim); }
            finally { SquareFrontage.Dropped = null; ClusterPlacer.FrontageEach = null; ClusterPlacer.FrontageTrace = null; }
            var gaps = new List<float>();
            foreach (var a in st.Lots)
            {
                if (a.retired || (a.kind != LotKind.Hut && a.kind != LotKind.Cottage)) continue;
                float best = 9f;
                foreach (var b in st.Lots) if (b != a && !b.retired && (b.kind == LotKind.Hut || b.kind == LotKind.Cottage)) best = System.Math.Min(best, SiteMap.RectGap(a.x, a.z, a.yaw, a.w, a.d, b.x, b.z, b.yaw, b.w, b.d));
                if (best < 9f) gaps.Add(best);
            }
            gaps.Sort();
            TestContext.Progress.WriteLine($"home gaps (nearest home): {string.Join(" ", gaps.Select(g => g.ToString("0.00")))}");
            foreach (var l in st.Lots) if (!l.retired && l.kind != LotKind.Farm && System.Math.Abs(l.x - st.ChurchSquare().x) < 1.6f && System.Math.Abs(l.z - st.ChurchSquare().z) < 1.6f) TestContext.Progress.WriteLine($"  end lot {l.id} {l.kind} {uv(l.x, l.z)} {l.w:0.00}x{l.d:0.00} yaw {l.yaw:0}");
        }

        [Explicit("probe")]
        [Test]
        public void Probe_Crowding([Values(7, 4242, 11)] int seed, [Values(false, true)] bool married)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = married };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            var st = sim.Settlement; long sq = -1, town = -1;
            for (int m = 0; m < 130 * 12; m++)
            {
                Month(sim);
                if (sq < 0 && st.ChurchSquare() != null) sq = sim.State.month;
                if (town < 0 && sim.State.era == Era.Town) town = sim.State.month;
                if (sim.State.month % 120 == 0 || sim.State.month == sq)
                {
                    var byLot = new Dictionary<int, int>();
                    int alive = 0, adults = 0, couples = 0, grownAtParents = 0;
                    foreach (var n in sim.State.notables)
                    {
                        if (!n.alive) continue; alive++;
                        if (n.age >= SimCore.AdultAge) adults++;
                        var h = st.HomeOf(n); if (h == null) continue;
                        byLot[h.id] = byLot.TryGetValue(h.id, out int k) ? k + 1 : 1;
                        if (n.partnerId >= 0) couples++;
                        var p = sim.State.notables.Find(q => q.id == n.parentId);
                        if (n.age >= SimCore.AdultAge && p != null && p.alive && st.HomeOf(p) == h) grownAtParents++;
                    }
                    TestContext.Progress.WriteLine($"seed {seed} m{married} year {sim.State.month / 12} {sim.State.era} pop {sim.State.population} notables {alive} adults {adults} homes {st.Homes().Count} occupied {byLot.Count} per home [{string.Join(",", byLot.Values.OrderByDescending(v => v))}] partnered {couples} grownAtParents {grownAtParents} churchSq {(sq < 0 ? -1 : sq / 12)} town {(town < 0 ? -1 : town / 12)}");
                }
            }
        }
    }
}
