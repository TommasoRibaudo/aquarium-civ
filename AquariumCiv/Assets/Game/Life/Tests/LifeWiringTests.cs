using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Life.Tests
{
    /// <summary>The planner wired to the sim (#62): #28's trait colour (<see cref="TermLifeHints"/>) and #32's places, paths
    /// and homes (<see cref="SettlePlacePositions"/>). A grump lord's town is tidier and a singer's feasts more; trips walk
    /// Settle's routes at Settle's walking cost; every family starts its day at its own home; the sweepers head to the heap
    /// #60 names. The wired planner keeps every rule of the plain one (valid places, busy work hours, determinism, never
    /// touching the sim), falls back to abstract places with settling off, and stays cheap.</summary>
    public class LifeWiringTests
    {
        static SimCore NewSim(int seed, SimConfig cfg = null)
        {
            cfg ??= new SimConfig();
            return new SimCore(cfg, SimCore.NewWorld(seed, cfg));
        }

        static void Month(SimCore sim)
        {
            sim.Step();
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        static SimCore SimIn(Era era, int seed, SimConfig cfg = null)
        {
            var sim = NewSim(seed, cfg);
            for (int m = 0; m < 120 * 12 && sim.State.era < era; m++) Month(sim);
            Assert.AreEqual(era, sim.State.era, $"seed {seed} reaches {era}");
            for (int m = 0; m < 24; m++) sim.Step();
            return sim;
        }

        static bool HasScene(LifePlanner planner, PersonRef who, long day)
        {
            var segs = new List<PersonActivity>();
            planner.DaySchedule(who, day, segs);
            return segs.Any(a => a.source == ActivitySource.Scene);
        }

        // ------------------------------------------------------------------ #28: the trait colours the box

        [TestCase(7)]
        [TestCase(1234)]
        public void AGrumpLordsTownIsTidierAndASingersFeastsMore(int seed)
        {
            var sim = SimIn(Era.Town, seed);
            var lord = sim.HolderOf(SimCore.LeaderOf(sim.State.era));
            Assume.That(lord, Is.Not.Null, "the town has a lord");
            // Only the lord colours the box: every other office gets a trait with no tidiness and no feasts.
            foreach (var seat in sim.State.roles)
            {
                var h = seat.holderId >= 0 ? sim.State.notables.FirstOrDefault(n => n.id == seat.holderId) : null;
                if (h != null && h != lord) h.trait = "the clever";
            }
            long day0 = sim.State.month;
            const int Days = 60;

            (int tidy, int feastDays, int sweepers) Count(string trait)
            {
                lord.trait = trait;
                var planner = LifePlanner.Wired(sim);
                var segs = new List<PersonActivity>();
                int tidy = 0, feastDays = 0;
                for (long d = day0; d < day0 + Days; d++)
                {
                    bool feast = false;
                    foreach (var who in planner.People)
                    {
                        planner.DaySchedule(who, d, segs);
                        foreach (var a in segs)
                        {
                            if (a.kind == ActivityKind.Sweep) tidy++;
                            if (a.kind == ActivityKind.Eat && a.source == ActivitySource.RoleBeat) feast = true;
                        }
                    }
                    if (feast) feastDays++;
                }
                int sweepers = planner.People.Count(p => planner.JobOf(p) == JobType.Sweeper);
                return (tidy, feastDays, sweepers);
            }

            var grump = Count("the grump");
            var singer = Count("the singer");
            TestContext.WriteLine($"seed {seed}, {Days} view days: grump lord {grump.tidy} sweeping blocks, {grump.feastDays} feast days; " +
                                  $"singer lord {singer.tidy} sweeping blocks, {singer.feastDays} feast days ({grump.sweepers} sweepers)");
            Assert.Greater(grump.sweepers, 0, "the town has sweepers");
            Assert.Greater(grump.tidy, singer.tidy, "a grump lord's town plans more tidy blocks");
            Assert.Greater(singer.feastDays, grump.feastDays, "a singer lord's town plans more feasts");
            Assert.AreEqual(0, grump.feastDays, "the grump calls no feasts");
            Assert.That(singer.feastDays, Is.InRange(Days / 8, Days / 2), "the singer feasts some evenings, not every one");

            // The flavour off: no colour at all.
            sim.TermFlavourOn = false;
            var off = Count("the singer");
            Assert.AreEqual(0, off.feastDays, "no term flavour, no feasts");
            sim.TermFlavourOn = true;
        }

        [Test]
        public void TermHintsFollowTheTermFlavour()
        {
            var sim = SimIn(Era.Village, 7);
            var leader = sim.HolderOf(SimCore.LeaderOf(sim.State.era));
            Assume.That(leader, Is.Not.Null);
            var hints = new TermLifeHints(sim);
            string role = SimCore.LeaderOf(sim.State.era);
            leader.trait = "the lazy";
            Assert.Greater(hints.Person(leader, role).napChance, 0.5f, "the lazy holder naps");
            leader.trait = "the singer";
            Assert.Greater(hints.Person(leader, role).singChance, 0.5f, "the singer holder sings");
            Assert.Greater(hints.Office(leader, role).feastChance, 0f);
            leader.trait = "the grump";
            var box = hints.Office(leader, role);
            Assert.Greater(box.homeEarlyHours, 0.5f, "the grump sends people home early");
            Assert.AreEqual(2, box.sweeperExtraBlocks);
            Assert.AreEqual(0f, box.feastChance);
            var other = sim.State.notables.First(n => n.alive && n != leader);
            other.trait = "the stubborn"; // nothing that shows in a day of their own
            Assert.AreEqual(default(PersonHints), hints.Person(other, null), "no colour in the trait, no colour in the day");
            other.trait = leader.trait = "the lazy";
            Assert.That(hints.Person(other, null).napChance, Is.GreaterThan(0f).And.LessThan(hints.Person(leader, role).napChance),
                "without a role their own trait shows too, more weakly (#64)");
        }

        // ------------------------------------------------------------------ #32: places, routes and homes

        [TestCase(Era.Village, 7)]
        [TestCase(Era.Town, 1234)]
        public void TripsFollowSettleRoutes(Era era, int seed)
        {
            var sim = SimIn(era, seed);
            var settle = sim.Settlement;
            var planner = LifePlanner.Wired(sim);
            var pos = (SettlePlacePositions)planner.Positions;
            long day = sim.State.month;
            while (planner.IsRestDay(day)) day++;
            var trips = new List<Trip>();
            var route = new List<Waypoint>();
            var cells = new List<int>();
            var segs = new List<PersonActivity>();
            int checkedTrips = 0, timed = 0, bent = 0;
            foreach (var who in planner.People.Where(p => planner.StageOf(p) == LifeStage.Adult))
            {
                planner.UpcomingTrips(who, new ViewTime(day, 0f), trips, 12);
                bool morningWalk = !HasScene(planner, who, day);
                foreach (var tr in trips)
                {
                    Assert.IsTrue(planner.RouteOf(tr, route), $"{who}: a route from {tr.from} to {tr.to}");
                    int a = pos.WalkCell(tr.from), b = pos.WalkCell(tr.to);
                    Assert.AreEqual(a, SiteMap.CellAt(route[0].x, route[0].z), "the route starts at the door it leaves from");
                    Assert.AreEqual(b, SiteMap.CellAt(route[route.Count - 1].x, route[route.Count - 1].z), "and ends at the one it goes to");
                    // Exactly Settle's route, along walkable cells, step by step, at Settle's walking cost.
                    Assert.IsTrue(settle.Route(route[0].x, route[0].z, route[route.Count - 1].x, route[route.Count - 1].z, cells));
                    Assert.AreEqual(cells.Count, route.Count, "the planner's route is Settle's route");
                    int cost = 0;
                    for (int i = 0; i < route.Count; i++)
                    {
                        int c = SiteMap.CellAt(route[i].x, route[i].z);
                        Assert.AreEqual(cells[i], c);
                        Assert.Greater(settle.WalkCost(c), 0, $"{who}: the route crosses a lot or the pond at {route[i]}");
                        if (i == 0) continue;
                        int p = SiteMap.CellAt(route[i - 1].x, route[i - 1].z);
                        int di = Math.Abs(SiteMap.I(c) - SiteMap.I(p)), dj = Math.Abs(SiteMap.J(c) - SiteMap.J(p));
                        Assert.IsTrue(di <= 1 && dj <= 1 && di + dj > 0, "each step goes to a neighbouring cell");
                        int step = settle.WalkCost(c);
                        cost += di + dj == 2 ? step * 14 / 10 : step;
                    }
                    Assert.IsTrue(planner.Positions.TryWalkLength(tr.from, tr.to, out float len));
                    Assert.AreEqual(cost * SettlePlacePositions.LengthPerCost, len, 1e-3f, "the walk's length is the route's walking cost");
                    float straight = (float)Math.Sqrt((route[0].x - route[route.Count - 1].x) * (route[0].x - route[route.Count - 1].x) +
                                                      (route[0].z - route[route.Count - 1].z) * (route[0].z - route[route.Count - 1].z));
                    if (route.Count > 2 && (route.Count - 1) * SiteMap.Cell > straight * 1.15f) bent++;
                    // The morning walk to work lasts as long as the route takes (unless a role beat or a scene cuts in).
                    // #405: the cook's walk to work goes by the well first and can end before WorkStart, so every morning walk to work counts.
                    if (tr.type == TripType.HomeToWork && morningWalk && tr.start < LifeClock.Midday)
                    {
                        morningWalk = false;
                        planner.DaySchedule(who, day, segs);
                        int at = segs.FindIndex(x => Math.Abs(x.start - tr.start) < 1e-4f && x.kind == tr.kind);
                        bool arrives = at >= 0 && at + 1 < segs.Count && segs[at + 1].source == ActivitySource.Schedule && segs[at + 1].from == tr.to;
                        if (arrives)
                        {
                            // Timed by the length of the line the view walks (spot, the route's cells, spot), not by its cost:
                            // cost and length differ both ways (worn paths are cheaper, rough ground dearer), and a cost-timed
                            // walk along a road ran 3-4x too fast on screen (#30).
                            Assert.IsTrue(planner.Positions.TryGetPosition(tr.from, out float fx, out float fz));
                            Assert.IsTrue(planner.Positions.TryGetPosition(tr.to, out float tx, out float tz));
                            float walked = 0f, px = fx, pz = fz;
                            foreach (var w in route.Concat(new[] { new Waypoint(tx, tz) }))
                            {
                                walked += (float)Math.Sqrt((w.x - px) * (w.x - px) + (w.z - pz) * (w.z - pz));
                                px = w.x; pz = w.z;
                            }
                            float hours = Math.Max(LifePlanner.MinWalk, Math.Min(LifePlanner.MaxWalk, walked / LifePlanner.WalkSpeed));
                            if (walked / LifePlanner.WalkSpeed <= LifePlanner.MaxWalk)
                                Assert.AreEqual(hours, tr.end - tr.start, 1e-3f, $"{who}: the walk to work takes the route's time");
                            else
                            {
                                // A route longer than MaxWalk is already walked faster than the pace; one that sets off before WorkStart, in the
                                // quicker dawn hours, is set off a little earlier so it never reads as a rush (PaceNightWalks, #206). So: at
                                // least the cap, never longer than the route at the walking pace (#862: seed 1234's plaza moved a home to 6.5 u).
                                Assert.GreaterOrEqual(tr.end - tr.start, hours - 1e-3f, $"{who}: a long walk to work takes at least the cap");
                                // #1011: on screen, in real seconds: the dawn's view hours are shorter (#1008), so a long walk set off at dawn at
                                // the walking pace spans more view hours than the route at the day's pace (a crowd household far out, seed 1234)
                                Assert.LessOrEqual(LifeClock.RealSecondsBetween(tr.start, tr.end), walked / LifePlanner.RealWalkSpeed * 1.02f + 0.05f, $"{who}: and never longer than the route at the walking pace");
                            }
                            timed++;
                        }
                    }
                    checkedTrips++;
                }
            }
            TestContext.WriteLine($"{era} seed {seed}: {checkedTrips} trips on Settle routes, {timed} morning walks timed by the route, {bent} bend round lots or water");
            Assert.Greater(checkedTrips, 20);
            Assert.Greater(timed, 3);
        }

        /// <summary>#30: the sim's month ticks in the middle of a view day (a month and a view day are both ~5 real
        /// minutes, out of step). The view keeps the day it is on until midnight (<see cref="LifeClock.NextViewDay"/>), so
        /// across the tick the plan for that day must stay put: the same people where they were, but for what the month
        /// really changed (a heap swept away, a birth, a new holder), which the view walks them over to.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(Era.Village, 7)]
        [TestCase(Era.Town, 1234)]
        [TestCase(Era.Town, 3)]
        public void AMonthTick_KeepsTheViewDaysPlan(Era era, int seed)
        {
            var sim = SimIn(era, seed);
            var planner = LifePlanner.Wired(sim);
            int checkedPeople = 0, moved = 0, switched = 0;
            var log = new List<string>();
            for (int tick = 0; tick < 6; tick++)
            {
                long day = sim.State.month;
                float hour = 5.5f + tick * 2.7f; // the month ticks at any hour
                var at = new ViewTime(day, hour);
                var before = new Dictionary<int, (float x, float z, string what)>();
                foreach (var who in planner.People)
                    if (planner.PositionAt(who, at, out float x, out float z)) before[who.Key] = (x, z, Describe(planner, who, at));
                sim.Step();
                foreach (var who in planner.People)
                {
                    if (!before.TryGetValue(who.Key, out var b) || !planner.PositionAt(who, at, out float x, out float z)) continue;
                    checkedPeople++;
                    // What the view used to do: switch to the new month's day there and then.
                    if (planner.PositionAt(who, new ViewTime(sim.State.month, hour), out float sx, out float sz) &&
                        (sx - b.x) * (sx - b.x) + (sz - b.z) * (sz - b.z) > 0.09f) switched++;
                    float dist = (float)Math.Sqrt((x - b.x) * (x - b.x) + (z - b.z) * (z - b.z));
                    if (dist <= 0.3f) continue;
                    moved++;
                    if (log.Count < 12) log.Add($"{at} {who} moved {dist:0.00}: {b.what} -> {Describe(planner, who, at)}");
                }
            }
            TestContext.WriteLine($"{era} seed {seed}: {moved}/{checkedPeople} people moved > 0.3 u across a month tick ({switched} had the view switched day)\n  " + string.Join("\n  ", log));
            Assert.Greater(checkedPeople, 60);
            Assert.Greater(switched, checkedPeople / 6, "switching the day at the tick moves many (the #30 jump this guards against)");
            Assert.LessOrEqual(moved, checkedPeople / 10, "most of the day's plan stays where it was across a month tick:\n  " + string.Join("\n  ", log));
        }

        static string Describe(LifePlanner planner, PersonRef who, ViewTime at)
        {
            var a = planner.Plan(who, at);
            return $"{a.kind} {a.from}->{a.place}";
        }

        [Test]
        public void NextViewDay_TurnsAtMidnight_OrWhenTheSimJumpsAhead()
        {
            Assert.AreEqual(40, LifeClock.NextViewDay(40, 0, 41), "the month ticked mid-day: the view keeps its day");
            Assert.AreEqual(41, LifeClock.NextViewDay(40, 1, 41), "midnight: the new month's day");
            Assert.AreEqual(42, LifeClock.NextViewDay(41, 1, 41), "#1008: the view clock ran faster than the sim: the next day, never the same one again");
            Assert.AreEqual(45, LifeClock.NextViewDay(40, 0, 45), "a catch-up or a skip: straight to the sim's month");
            Assert.AreEqual(40, LifeClock.NextViewDay(40, 0, 3), "#1008: never back (another box opens afresh in PeopleView)");
        }

        [Test]
        public void RealSecondsBetween_FollowsThePhases()
        {
            Assert.AreEqual(80f, LifeClock.RealSecondsBetween(LifeClock.WorkStart, LifeClock.Midday), 1e-3f, "morning work is 80 s");
            Assert.AreEqual(LifeClock.RealSecondsPerDay, LifeClock.RealSecondsBetween(0f, 24f), 1e-3f, "the whole day");
            Assert.AreEqual(50f / 3f + 5f, LifeClock.RealSecondsBetween(19f, 21f), 1e-3f, "an evening hour, then a night hour");
            Assert.AreEqual(0f, LifeClock.RealSecondsBetween(9f, 9f));
        }

        /// <summary>#30: a walk is never shown much faster than the walking pace, also after nightfall, when view hours run
        /// ~3x faster: night walks set off earlier instead of rushing.</summary>
        [TestCase(Era.Village, 7)]
        [TestCase(Era.Town, 1234)]
        public void NoWalkRushes_EvenAfterNightfall(Era era, int seed)
        {
            var sim = SimIn(era, seed);
            var planner = LifePlanner.Wired(sim);
            var r = new RushTally($"{era} seed {seed}");
            for (long d = sim.State.month; d < sim.State.month + 3; d++) r.Day(planner, d);
            TestContext.WriteLine(r.Summary());
            Assert.Greater(r.walks, 20);
            // ≤ 2x: the longest walks across the box are capped at LifePlanner.MaxWalk (a brisk walk); a rush was 3-7x.
            Assert.LessOrEqual(r.worst, 2f, r.Summary());
        }

        /// <summary>#109: the same check over many towns and days. Floats differ a little between .NET and Unity's Mono
        /// (docs/tooling.md), so a single pinned seed walks a different day in each; this sweeps camp, village and town for
        /// several seeds, a week each (a rest day), every kind of weather, a few months apart.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NoWalkRushes_AcrossSeedsErasAndWeather() => RushSweep(Enumerable.Range(1, 6).Concat(new[] { 7, 1234 }), 2, 2f);

        /// <summary>The heavy sweep: 200 seeds, four rounds (about a minute under .NET). Run on demand; prints the worst walks.
        /// #206: its limit is 2.05, not 2: what is left over 2x is one walk in 2.1 million, 2.03x, a baker's dawn water carried right after the bell's
        /// walk, with 0.01 h before the walk to work: no stay on either side to take time from. A walk 0.01 h longer counts as capped and is not judged at all.</summary>
        [Test, Explicit("#109: the heavy walk-rush sweep, run on demand"), Category("OnDemand")]
        public void NoWalkRushes_HeavySweep() => RushSweep(Enumerable.Range(1, 200).Concat(new[] { 1234 }), 4, 2.05f);

        /// <summary>#92: the walks to and from the glass and the relics (the people at the glass by belief stage and half)
        /// keep the pace too. Every stage and half is forced (with its relic), over several seeds, a week each and every
        /// weather; the glass walks are counted so the sweep can't pass by having none.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NoWalkRushes_AtTheGlass_EveryStageAndHalf()
        {
            var all = new RushTally("glass");
            foreach (int seed in Enumerable.Range(1, 6).Concat(new[] { 7, 1234 }))
            {
                var sim = NewSim(seed);
                foreach (var era in new[] { Era.Camp, Era.Village, Era.Town })
                {
                    for (int m = 0; m < 120 * 12 && sim.State.era < era; m++) Month(sim);
                    if (sim.State.era != era) continue;
                    for (int m = 0; m < 24; m++) sim.Step();
                    if (era == Era.Town && sim.Scholars.Count == 0)
                    {
                        var n = sim.State.notables.Where(x => x.alive && x.age >= SimCore.AdultAge && x.age < 55f).OrderBy(x => x.id).FirstOrDefault();
                        if (n != null) n.trait = "the clever";
                    }
                    int stage = (int)era + 1;
                    foreach (bool later in new[] { false, true })
                    {
                        if (later) sim.DebugGiveRelic(SimCore.GlassRelic.OfStage(stage));
                        sim.DebugSetBelief(stage, later);
                        var planner = LifePlanner.Wired(sim);
                        all.tag = $"{era} seed {seed} {(later ? "later" : "early")}";
                        long d0 = sim.State.month;
                        for (long d = d0; d < d0 + 7; d++) all.Day(planner, d);
                        for (int w = 0; w < SweepWeathers.Length; w++)
                        {
                            planner.ForcedWeather = SweepWeathers[w];
                            all.tag = $"{era} seed {seed} {(later ? "later" : "early")} {SweepWeathers[w]}";
                            all.Day(planner, d0 + 7 + w);
                        }
                    }
                }
            }
            TestContext.WriteLine($"{all.glassWalks} walks to or from the glass or a relic; " + all.Summary());
            Assert.Greater(all.glassWalks, 200, "the sweep walks to the glass");
            Assert.LessOrEqual(all.worst, 2f, all.Summary());
        }

        static readonly Weather[] SweepWeathers = { Weather.Storm, Weather.Snow, Weather.Rainbow, Weather.KeeperRain, Weather.Fog };

        static void RushSweep(IEnumerable<int> seeds, int rounds, float limit)
        {
            var all = new RushTally("sweep");
            foreach (int seed in seeds)
            {
                var sim = NewSim(seed);
                foreach (var era in new[] { Era.Camp, Era.Village, Era.Town })
                {
                    for (int m = 0; m < 120 * 12 && sim.State.era < era; m++) Month(sim);
                    if (sim.State.era != era) continue;
                    for (int round = 0; round < rounds; round++)
                    {
                        for (int m = 0; m < (round == 0 ? 24 : 5); m++) sim.Step();
                        var planner = LifePlanner.Wired(sim);
                        all.tag = $"{era} seed {seed} round {round}";
                        long d0 = sim.State.month;
                        for (long d = d0; d < d0 + 7; d++) all.Day(planner, d);
                        for (int w = 0; w < SweepWeathers.Length; w++)
                        {
                            planner.ForcedWeather = SweepWeathers[w];
                            all.tag = $"{era} seed {seed} round {round} {SweepWeathers[w]}";
                            all.Day(planner, d0 + 7 + w);
                        }
                    }
                }
            }
            TestContext.WriteLine(all.Summary());
            Assert.Greater(all.walks, 1000);
            Assert.LessOrEqual(all.worst, limit, all.Summary());
        }

        /// <summary>Every plain-schedule walk's on-screen pace against <see cref="LifePlanner.RealWalkSpeed"/>; keeps the worst.</summary>
        sealed class RushTally
        {
            public string tag;
            public int walks, capped, night, over15, over2, glassWalks;
            public float worst;
            public int topN = 12;
            readonly Dictionary<string, (float pace, string what)> top = new Dictionary<string, (float, string)>();
            readonly List<PersonActivity> day = new List<PersonActivity>();
            readonly List<Waypoint> route = new List<Waypoint>();
            public RushTally(string tag) { this.tag = tag; }

            public void Day(LifePlanner planner, long d)
            {
                foreach (var who in planner.People)
                {
                    planner.DaySchedule(who, d, day);
                    foreach (var a in day)
                    {
                        if (!a.moving || a.from == a.place || a.source != ActivitySource.Schedule) continue;
                        if (!planner.Positions.TryGetPosition(a.from, out float fx, out float fz) || !planner.Positions.TryGetPosition(a.place, out float tx, out float tz)) continue;
                        planner.RouteOf(a.from, a.place, route);
                        float len = 0f, px = fx, pz = fz;
                        foreach (var w in route.Concat(new[] { new Waypoint(tx, tz) })) { len += (float)Math.Sqrt((w.x - px) * (w.x - px) + (w.z - pz) * (w.z - pz)); px = w.x; pz = w.z; }
                        if (len < 0.2f) continue;
                        if (a.place.kind is PlaceKind.Glass or PlaceKind.Relic || a.from.kind is PlaceKind.Glass or PlaceKind.Relic) glassWalks++;
                        // A walk at LifePlanner.MaxWalk is the longest the planner gives any walk (a cross-box trip): brisk by
                        // design, not a rush; counted, not judged.
                        if (a.end - a.start >= LifePlanner.MaxWalk - 1e-3f) { capped++; continue; }
                        float secs = LifeClock.RealSecondsBetween(a.start, a.end);
                        float pace = len / Math.Max(1e-3f, secs) / LifePlanner.RealWalkSpeed;
                        walks++;
                        if (LifeClock.PhaseOf(a.start) == DayPhase.Night || LifeClock.PhaseOf(a.end - 1e-3f) == DayPhase.Night) night++;
                        if (pace > 1.5f) over15++;
                        if (pace > 2f) over2++;
                        if (pace > worst) worst = pace;
                        if (pace <= 1.5f) continue;
                        // One line per person and walk: the same walk recurs across rounds and weathers.
                        string key = $"{tag.Split(' ')[0]} {tag.Split(' ')[2]} {who} {a.kind} {a.from}->{a.place}";
                        if (top.TryGetValue(key, out var had) && had.pace >= pace) continue;
                        top[key] = (pace, $"{pace:0.00}x {tag} {who} ({planner.StageOf(who)} {planner.JobOf(who)}) day {d} {planner.WeatherOn(d)}{(planner.IsRestDay(d) ? " rest" : "")}: " +
                                          $"{a.kind} {a.from}->{a.place} {a.start:0.00}-{a.end:0.00} len {len:0.00}\n    " +
                                          string.Join("\n    ", day.Select(x => $"{x.start:0.00}-{x.end:0.00} {x.kind} {x.from}->{x.place} {x.source}{(x.moving ? " moving" : "")}")));
                    }
                }
            }

            public string Summary() =>
                $"{walks} walks ({capped} at MaxWalk), {night} touch the night, {over15} over 1.5x, {over2} over 2x; fastest {worst:0.00}x the pace" +
                (top.Count == 0 ? "" : ":\n  " + string.Join("\n  ", top.Values.OrderByDescending(t => t.pace).Take(topN).Select(t => t.what)));
        }

        [TestCase(Era.Village, 7)]
        [TestCase(Era.Town, 1234)]
        [TestCase(Era.Town, 1)]
        public void EveryFamilyPlansFromItsOwnHome(Era era, int seed)
        {
            var sim = SimIn(era, seed);
            var settle = sim.Settlement;
            var planner = LifePlanner.Wired(sim);
            long day = sim.State.month;
            while (planner.IsRestDay(day)) day++;
            var segs = new List<PersonActivity>();
            var trips = new List<Trip>();
            var homeOf = new Dictionary<int, Place>();
            var placedHomes = new HashSet<int>(settle.Homes().Select(l => l.buildingId));
            foreach (var n in sim.State.notables.Where(n => n.alive))
            {
                var who = PersonRef.Notable(n.id);
                var lot = settle.HomeOf(n);
                Assert.IsNotNull(lot, $"{n.FullName} has a home in the {era}");
                planner.DaySchedule(who, day, segs);
                var home = segs[0].place;
                Assert.AreEqual(PlaceKind.Home, home.kind, $"{n.FullName} wakes at home");
                Assert.AreEqual(lot.buildingId, home.buildingId, $"{n.FullName} sleeps in Settle's home for them");
                Assert.AreEqual(home, segs[segs.Count - 1].place, $"{n.FullName} goes back to the same home at night");
                var head = settle.HouseholdHead(n);
                Assert.IsTrue(settle.HomesOf(head.family).Any(l => l.buildingId == home.buildingId), $"{n.FullName}'s home is round the family's yard");
                if (planner.StageOf(who) == LifeStage.Adult && !HasScene(planner, who, day) && planner.UpcomingTrips(who, new ViewTime(day, 0f), trips, 1) > 0)
                    Assert.AreEqual(home, trips[0].from, $"{n.FullName}'s first walk of the day starts at home");
                homeOf[n.id] = home;
            }
            int couples = 0, children = 0;
            foreach (var n in sim.State.notables.Where(n => n.alive))
            {
                var partner = sim.State.notables.FirstOrDefault(q => q.id == n.partnerId && q.alive);
                if (partner != null && n.id < partner.id && partner.partnerId == n.id)
                {
                    Assert.AreEqual(homeOf[n.id], homeOf[partner.id], $"partners {n.FullName} and {partner.FullName} share a home");
                    couples++;
                }
                var parent = sim.State.notables.FirstOrDefault(q => q.id == n.parentId && q.alive);
                if (parent != null && n.age < SimCore.AdultAge)
                {
                    Assert.AreEqual(homeOf[settle.HouseholdHead(parent).id], homeOf[n.id], $"{n.FullName} lives with a parent");
                    children++;
                }
            }
            int distinct = homeOf.Values.Select(h => h.buildingId).Distinct().Count();
            // Families round different yards never share a home.
            var alive = sim.State.notables.Where(n => n.alive).ToList();
            foreach (var x in alive)
                foreach (var y in alive)
                {
                    int yx = settle.YardOfFamily(settle.HouseholdHead(x).family), yy = settle.YardOfFamily(settle.HouseholdHead(y).family);
                    if (x.id < y.id && yx != yy && yx > 0 && yy > 0)
                        Assert.AreNotEqual(homeOf[x.id].buildingId, homeOf[y.id].buildingId, $"{x.FullName} and {y.FullName} live round different yards");
                }
            // The crowd lives in Settle's homes too.
            foreach (var who in planner.People.Where(p => p.IsCrowd))
            {
                planner.DaySchedule(who, day, segs);
                Assert.IsTrue(placedHomes.Contains(segs[0].place.buildingId), $"{who} sleeps in a placed home");
            }
            TestContext.WriteLine($"{era} seed {seed}: {homeOf.Count} notables in {distinct} homes ({placedHomes.Count} placed, {settle.Yards.Count(y => y.count > 0)} yards), " +
                                  $"{couples} couples together, {children} children with a parent");
        }

        /// <summary>#313: the trash heaps are gone; the town sweepers still show (every one the sim counts) and sweep the streets.</summary>
        [TestCase(7)]
        [TestCase(1234)]
        public void SweepersShowAndSweepTheStreets(int seed)
        {
            var sim = SimIn(Era.Town, seed);
            if (sim.State.era != Era.Town) Assert.Inconclusive("left the town");
            Assume.That(sim.Sweepers, Is.GreaterThan(0));
            var planner = LifePlanner.Wired(sim);
            var sweepers = planner.People.Where(p => planner.JobOf(p) == JobType.Sweeper && planner.StageOf(p) != LifeStage.Kid).ToList();
            // Every sim sweeper shows: the notables with the broom and the crowd's (CrowdSlots fills theirs first, #109).
            Assert.AreEqual(sim.Sweepers, sweepers.Count, "the planner shows every sweeper the sim counts");
            var segs = new List<PersonActivity>();
            int sweeping = 0;
            foreach (var who in sweepers)
                for (long d = sim.State.month; d < sim.State.month + 12; d++)
                {
                    if (planner.IsRestDay(d) || planner.WeatherOn(d) == Weather.Storm || HasScene(planner, who, d)) continue;
                    planner.DaySchedule(who, d, segs);
                    if (segs.Any(a => a.kind == ActivityKind.Sweep || a.kind == ActivityKind.Trim)) { sweeping++; break; }
                }
            TestContext.WriteLine($"seed {seed}: {sweepers.Count} sweepers planned, {sweeping} seen sweeping or trimming");
            Assert.Greater(sweeping, 0);
        }

        // ------------------------------------------------------------------ the plain planner's rules still hold

        static void AssertValid(LifePlanner planner, List<PersonActivity> acts, ViewTime t, string when)
        {
            foreach (var a in acts)
            {
                Assert.AreNotEqual(ActivityKind.None, a.kind, $"{when}: {a.who} has no activity");
                Assert.IsTrue(planner.IsValidPlace(a.place), $"{when}: {a.who} {a.kind} at a missing place {a.place}");
                Assert.IsTrue(planner.IsValidPlace(a.from), $"{when}: {a.who} {a.kind} from a missing place {a.from}");
                Assert.IsTrue(a.start <= t.hour + 1e-4f && t.hour < a.end + 1e-4f, $"{when}: {a.who} {a.kind} [{a.start},{a.end}) doesn't cover {t.hour}");
                if (a.moving) Assert.AreNotEqual(a.from, a.place, $"{when}: {a.who} walks nowhere");
            }
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(1, true)]
        [TestCase(7, false)]
        public void TheWiredPlannerGivesEveryoneAValidActivity(int seed, bool settle)
        {
            var cfg = new SimConfig { settle = settle };
            var sim = NewSim(seed, cfg);
            var planner = LifePlanner.Wired(sim);
            Assert.AreEqual(settle, planner.Positions is SettlePlacePositions, "settling off: abstract places");
            var acts = new List<PersonActivity>();
            var route = new List<Waypoint>();
            int checks = 0, routed = 0, moves = 0;
            var eras = new HashSet<Era>();
            for (int m = 0; m < 120 * 12; m++)
            {
                Month(sim);
                long day = sim.State.month;
                eras.Add(sim.State.era);
                bool full = m % 12 == 3;
                for (float h = full ? 0f : (m * 5) % 24 + 0.3f; h < 24f; h += full ? 0.5f : 7.7f)
                {
                    var t = new ViewTime(day, h);
                    planner.PlanAll(t, acts);
                    int alive = sim.State.notables.Count(n => n.alive);
                    Assert.AreEqual(alive + Math.Max(0, sim.State.population - alive), acts.Count, $"month {day}: everyone is planned");
                    AssertValid(planner, acts, t, $"seed {seed} settle {settle} month {day} {h:0.0}h ({sim.State.era})");
                    checks += acts.Count;
                    if (!full) continue;
                    foreach (var a in acts)
                    {
                        if (!a.moving) continue;
                        moves++;
                        if (planner.RouteOf(a.from, a.place, route)) routed++;
                    }
                }
            }
            Assert.AreEqual(0, planner.FallbackCount, "no planned place went missing");
            Assert.IsTrue(eras.Contains(Era.Town), "the run reaches the town");
            TestContext.WriteLine($"seed {seed} settle {settle}: {checks} person-hours checked over 120 years; {routed} of {moves} moves on a Settle route");
            if (settle) Assert.AreEqual(moves, routed, "every move has a route");
            else Assert.AreEqual(0, routed, "no routes without settling");
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(Era.Village, 7)]
        [TestCase(Era.Town, 7)]
        [TestCase(Era.Town, 1234)]
        public void WiredWorkHoursSeeTheWorkDone(Era era, int seed)
        {
            var sim = SimIn(era, seed);
            var planner = LifePlanner.Wired(sim);
            var acts = new List<PersonActivity>();
            int adults = 0, busy = 0, walking = 0;
            for (int d = 0; d < 36; d++)
            {
                sim.Step();
                long day = sim.State.month;
                if (planner.IsRestDay(day)) continue;
                var w = planner.WeatherOn(day);
                if (w == Weather.Storm || w == Weather.Rainbow) continue;
                for (float h = 7.1f; h < 17f; h += 0.4f)
                {
                    if (!LifeClock.IsWorkHour(h, planner.SeasonOn(day))) continue;
                    if (h < 8f || (h >= 11.5f && h < 13.8f)) continue; // #197: shifts are staggered, so the edges (7-8 starts, the lunch window) are not a whole box at work
                    planner.PlanAll(new ViewTime(day, h), acts);
                    foreach (var a in acts)
                    {
                        if (planner.StageOf(a.who) != LifeStage.Adult || a.source == ActivitySource.Scene) continue;
                        adults++;
                        if (a.IsBusy) busy++;
                        if (a.kind == ActivityKind.Walk) walking++;
                    }
                }
            }
            float share = busy / (float)adults, walk = walking / (float)adults;
            TestContext.WriteLine($"{era} seed {seed} (wired): busy {share:P1}, walking empty-handed {walk:P1} of {adults} adult-samples");
            // #989: no busy floor (it duplicated LifePlannerTests' and pushed "everyone always at work"): the work gets done, not everyone wanders.
            Assert.Greater(share, 0.25f, "the routine work gets done");
            Assert.Less(walk, 0.5f, "not everyone wandering about");
        }

        static string Dump(LifePlanner planner, IEnumerable<ViewTime> times)
        {
            var sb = new StringBuilder();
            var acts = new List<PersonActivity>();
            foreach (var t in times)
            {
                planner.PlanAll(t, acts);
                foreach (var a in acts)
                    sb.Append(a.who.Key).Append(':').Append(a.kind).Append('@').Append(a.place).Append('<').Append(a.from)
                      .Append('/').Append(a.start.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(';');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        [Test]
        public void TheWiredPlanIsDeterministicAndNeverTouchesTheSim()
        {
            var a = SimIn(Era.Town, 7);
            var b = SimIn(Era.Town, 7);
            long day = a.State.month;
            var times = Enumerable.Range(0, 48).Select(i => new ViewTime(day, i * 0.5f)).ToList();
            string before = JsonUtility.ToJson(a.State);
            var pa = LifePlanner.Wired(a);
            string first = Dump(pa, times);
            var route = new List<Waypoint>();
            var trips = new List<Trip>();
            foreach (var who in pa.People)
            {
                pa.UpcomingTrips(who, new ViewTime(day, 0f), trips, 6);
                foreach (var t in trips) pa.RouteOf(t, route);
            }
            Assert.AreEqual(before, JsonUtility.ToJson(a.State), "planning and routing changed the sim");
            Assert.AreEqual(first, Dump(LifePlanner.Wired(b), times), "same seed, same wired plan");
            var backwards = times.AsEnumerable().Reverse().ToList();
            var c = LifePlanner.Wired(a);
            var lines = Dump(c, backwards).Split('\n').Reverse().Skip(1);
            Assert.AreEqual(first, string.Join("\n", lines) + "\n", "the wired plan doesn't depend on query order");
            // Both sims still live alike after one was planned and routed.
            for (int m = 0; m < 24; m++) { Month(a); Month(b); }
            Assert.AreEqual(JsonUtility.ToJson(b.State), JsonUtility.ToJson(a.State), "a planned box lives exactly like one nobody planned");
        }

        [Test]
        public void TheWiredPlannerIsCheap()
        {
            var sim = NewSim(7);
            for (int m = 0; m < 100 * 12; m++) Month(sim);
            var planner = LifePlanner.Wired(sim);
            var pos = (SettlePlacePositions)planner.Positions;
            var acts = new List<PersonActivity>();
            for (float h = 0; h < 24f; h += 1f) planner.PlanAll(new ViewTime(sim.State.month, h), acts); // JIT
            var sw = new Stopwatch();
            var one = new Stopwatch();
            int steps = 0, people = 0, fields = 0;
            double worst = 0;
            for (int d = 0; d < 20; d++)
            {
                sim.Step(); // a new month: new snapshot, homes and flow fields; the sim's month is not the planner's cost
                long day = sim.State.month;
                sw.Start();
                for (float h = 0f; h < 24f; h += 0.25f)
                {
                    one.Restart();
                    var t = new ViewTime(day, h);
                    planner.PlanAll(t, acts);
                    foreach (var a in acts) planner.PositionAt(a.who, t, out _, out _); // #64: where everyone is
                    one.Stop();
                    worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
                    steps++;
                }
                sw.Stop();
                people = acts.Count;
                fields += pos.FieldsBuilt;
            }
            double ms = sw.Elapsed.TotalMilliseconds / steps;
            TestContext.WriteLine($"[LifeWiring] Planning and placing the whole wired town box ({people} people): {ms:0.000} ms per view-time step on average, " +
                                  $"worst {worst:0.000} ms (a new month's first step: snapshot, homes, {fields / 20.0:0.0} flow fields); {steps} steps, " +
#if UNITY_2017_1_OR_NEWER
                "Unity Mono)");
            Assert.Less(ms, 2.0, "Mono is slower than .NET; the budget is measured in .NET (Tools/SimTests)");
#else
                ".NET)");
            Assert.Less(ms, 0.5, "<= 0.5 ms per whole-box plan in .NET");
#endif
        }
    }
}
