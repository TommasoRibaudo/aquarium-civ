using System.Linq;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#441 (animation-specs B21): the howl's timeline and its one evening in three, the eyes' points (never inside the tent ring),
    /// the back-off and the knock's bolt (always allowed by the hard rules), the white wolf's high ground and its staged plan.</summary>
    public class WolfNightTests
    {
        static SimCore PackSim(int seed = 7)
        {
            var cfg = new SimConfig { ecology = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Thicket), 0);
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Rabbits), 0);
            sim.DebugAddHides(8);
            Assert.IsTrue(sim.DebugOpenCampGate());
            Assert.GreaterOrEqual(sim.DebugPlaceWolves(), 0, "a far wood and a den");
            return sim;
        }

        /// <summary>polish-p9 Pass 2 (#441): the clip's thrower stood 1.01 u off, by a tent under the front glass rim, and the stick flew in
        /// from off screen. One in view is picked before one under the rim, and they throw from 0.35 u off the fire, in view, clear of others.</summary>
        [Test]
        public void TheStick_ThrowerInView_WalksUpTo0_35FromTheFire()
        {
            float fx = 0.2f, fz = -1.0f;
            var who = new List<float> { 0.3f, Terrain.ZMin + 0.2f, /* under the front rim, 1.0 u off */ 1.4f, -0.3f /* in view, 1.39 u off */, 3.5f, 0f /* out of reach */ };
            Assert.IsFalse(WolfNight.InView(0.3f, Terrain.ZMin + 0.2f));
            Assert.AreEqual(1, WolfNight.PickThrower(fx, fz, who), "the one in view, though farther");
            Assert.AreEqual(0, WolfNight.PickThrower(fx, fz, new List<float> { 0.3f, Terrain.ZMin + 0.2f }), "under the rim when nobody else is up");
            Assert.AreEqual(-1, WolfNight.PickThrower(fx, fz, new List<float> { 3.5f, 0f }));
            // the spot: 0.35 u off the fire, on the thrower's side, in view, 0.15 u clear of someone sitting there
            var others = new List<float> { fx + 0.35f * 0.85f, fz + 0.35f * 0.53f };
            WolfNight.ThrowSpot(fx, fz, 1.4f, -0.3f, others, out float sx, out float sz);
            Assert.AreEqual(WolfNight.ThrowStand, Terrain.Dist(sx, sz, fx, fz), 1e-4f);
            Assert.IsTrue(WolfNight.InView(sx, sz));
            Assert.IsFalse(WolfRules.NearPerson(sx, sz, others, 0.15f));
            Assert.Greater(sx, fx, "on the side they come from");
            // a fire near the front glass: the spot is never under the rim
            WolfNight.ThrowSpot(0f, Terrain.ZMin + 0.75f, 0f, Terrain.ZMin + 0.2f, new List<float>(), out sx, out sz);
            Assert.IsTrue(WolfNight.InView(sx, sz), $"({sx:0.00}, {sz:0.00}) in view");
        }

        [Test]
        public void TheKidHowlsBack_SomeEvenings()
        {
            int n = 0;
            for (long d = 0; d < 600; d++) if (WolfNight.KidEvening(1234, d)) n++;
            TestContext.WriteLine($"the kid howls back on {n} of 600 evenings");
            Assert.That(n / 600f, Is.InRange(0.05f, 0.7f), "#989: some evenings, not every one (about one in three by design, logged)");
        }

        [Test]
        public void TheOthersJoin_0p4To1sApart()
        {
            Assert.AreEqual(0f, WolfNight.JoinDelay(99, 0));
            for (int id = 1; id < 6; id++)
            {
                float gap = WolfNight.JoinDelay(99, id) - WolfNight.JoinDelay(99, id - 1);
                Assert.That(gap, Is.InRange(WolfNight.JoinMin, WolfNight.JoinMax), $"wolf {id}");
            }
        }

        [Test]
        public void TheKidsBeat_InTheSpecsOrder()
        {
            Assert.AreEqual(2f, WolfNight.KidHowl, 1e-4f, "the howl back, 2 s");
            Assert.AreEqual(0.5f, WolfNight.PullDown, 1e-4f, "pulled down, 0.5 s");
            Assert.AreEqual(1f, WolfNight.AnswerAt - (WolfNight.PullAt + WolfNight.PullDown), 1e-4f, "1 s later the wolves answer");
            Assert.Less(WolfNight.KidHowlAt, WolfNight.PullAt);
            Assert.Less(WolfNight.AnswerAt, WolfNight.GrinAt);
            Assert.GreaterOrEqual(WolfNight.HushSeconds, 4f, "the chatter off 4 s");
        }

        /// <summary>B21.b's test: no eye point inside the tent ring, over many nights, at both ends of boldness, with the cheat's spots too.</summary>
        [Test]
        public void NoEyePoint_InsideTheTentRing()
        {
            var sim = PackSim();
            int watched = 0;
            foreach (float bold in new[] { 0f, 0.5f, 1f })
            {
                sim.State.eco.wolfBold = bold;
                var field = new WolfPack.Field();
                var e = sim.State.eco;
                field.Refresh(e.cover, e.seed, e.wolfDen, e.wolves, e.wolfPups, bold, 1f, sim.WolfGroundNow());
                var g = field.Ground;
                float denX = SiteMap.CXc(field.Den), denZ = SiteMap.CZc(field.Den);
                for (long day = 0; day < 120; day++)
                    foreach (float hour in new[] { 21f, 23.5f, 2f, 4.5f })
                        for (int id = 0; id < field.Count; id++)
                        {
                            var p = field.Sample(id, day * 300.0, day, hour, null);
                            if (p.act != WolfAct.Watch) continue;
                            watched++;
                            AssertEyes(g, p.x, p.z, p.yaw, $"bold {bold} day {day} {hour} h wolf {id}");
                        }
                for (long day = 0; day < 60; day++)
                    for (int k = 0; k < 2; k++)
                    {   // the cheat's watchers ("Eyes now"): the night's eyes spot, facing the fire
                        WolfPack.EyesSpot(g, field.Seed, day, k, denX, denZ, bold, out float x, out float z);
                        AssertEyes(g, x, z, System.MathF.Atan2(g.fireX - x, g.fireZ - z), $"forced bold {bold} day {day} k {k}");
                    }
            }
            Assert.Greater(watched, 20, "some nights the eyes show");
        }

        static void AssertEyes(WolfGround g, float x, float z, float yaw, string what)
        {
            WolfNight.EyePoints(x, z, yaw, out float lx, out float lz, out float rx, out float rz);
            Assert.IsFalse(WolfRules.InTentRing(lx, lz, g.ring), "left eye in the tent ring: " + what);
            Assert.IsFalse(WolfRules.InTentRing(rx, rz, g.ring), "right eye in the tent ring: " + what);
            Assert.IsFalse(WolfRules.InTentRing(x, z, g.ring), "the watcher in the tent ring: " + what);
            Assert.AreEqual(WolfNight.EyeGap, Terrain.Dist(lx, lz, rx, rz), 1e-4f, "the dot pair's gap");
        }

        [Test]
        public void TheEyesBackOff_0p3uAway_AndTheRulesHold()
        {
            var sim = PackSim();
            var g = sim.WolfGroundNow();
            float denX = SiteMap.CXc(sim.WolfDen), denZ = SiteMap.CZc(sim.WolfDen);
            int ok = 0;
            for (long day = 0; day < 40; day++)
            {
                WolfPack.EyesSpot(g, sim.State.eco.seed, day, (int)(day & 1), denX, denZ, 1f, out float x, out float z);
                if (!WolfNight.BackOffSpot(g, x, z, null, out float bx, out float bz)) continue;
                ok++;
                Assert.IsTrue(WolfRules.Allowed(bx, bz, g, null, WolfRules.FirelightEdge));
                Assert.AreEqual(WolfNight.BackOff, Terrain.Dist(x, z, bx, bz), 1e-3f);
                Assert.Greater(Terrain.Dist(bx, bz, g.fireX, g.fireZ), Terrain.Dist(x, z, g.fireX, g.fireZ), "away from the fire");
            }
            Assert.Greater(ok, 20);
        }

        /// <summary>B21.c (P3): every wolf within 2 u of the tap answers (the reach), none beyond; each bolt ends on an allowed point farther from the glass.</summary>
        [Test]
        public void TheKnock_ReachesWithin2u_AndTheBoltKeepsTheRules()
        {
            Assert.IsTrue(WolfNight.KnockReaches(0f, 0f, 1.99f, 0f));
            Assert.IsTrue(WolfNight.KnockReaches(0f, 0f, 1.2f, 1.5f));
            Assert.IsFalse(WolfNight.KnockReaches(0f, 0f, 2.01f, 0f));
            var sim = PackSim();
            var g = sim.WolfGroundNow();
            var field = new WolfPack.Field();
            sim.EcoWolfRefresh(field);
            float denX = SiteMap.CXc(sim.WolfDen), denZ = SiteMap.CZc(sim.WolfDen);
            var people = new List<float> { g.fireX + 0.3f, g.fireZ, g.fireX - 0.3f, g.fireZ + 0.2f };
            int bolts = 0;
            for (long day = 0; day < 30; day++)
                for (int id = 0; id < field.Count; id++)
                {
                    var p = field.Sample(id, day * 300.0 + 40.0, day, 10f, people);
                    if (!p.visible) continue;
                    float glassX = p.x, glassZ = Terrain.ZMin; // knocked on the front glass, straight in front of it
                    if (!WolfNight.BoltSpot(g, p.x, p.z, glassX, glassZ, denX, denZ, people, out float bx, out float bz)) continue;
                    bolts++;
                    Assert.IsTrue(WolfRules.Allowed(bx, bz, g, people, WolfRules.FirelightEdge), $"day {day} wolf {id}");
                }
            Assert.Greater(bolts, 10);
        }

        [Test]
        public void TheWhiteWolf_StandsOnTheHighestGround_AtTheWoodsEdge()
        {
            var sim = PackSim();
            Assert.IsTrue(sim.WhiteWolfSpot(out float x, out float z), "a high spot by the den");
            var g = sim.WolfGroundNow();
            Assert.IsTrue(WolfRules.Allowed(x, z, g, null, WolfRules.FirelightEdge + 0.3f), "outside the tent ring, past the firelight");
            float denX = SiteMap.CXc(sim.WolfDen), denZ = SiteMap.CZc(sim.WolfDen);
            Assert.LessOrEqual(Terrain.Dist(x, z, denX, denZ), WolfNight.RidgeReach + 1e-3f, "by the den");
            // the highest of the candidates: no other wood's-edge cell in reach is higher
            var map = sim.Settlement.Map; var cover = sim.State.eco.cover;
            int cell = SiteMap.CellAt(x, z);
            Assert.AreEqual(x, SiteMap.CXc(cell), 1e-3f); Assert.AreEqual(z, SiteMap.CZc(cell), 1e-3f);
            var nb = new int[8];
            for (int c = 0; c < cover.Length; c++)
            {
                var cv = (EcoCover)cover[c];
                if (cv == EcoCover.Water || cv == EcoCover.Tree) continue;
                float cx = SiteMap.CXc(c), cz = SiteMap.CZc(c);
                if (Terrain.Dist(cx, cz, denX, denZ) > WolfNight.RidgeReach || !WolfRules.Allowed(cx, cz, g, null, WolfRules.FirelightEdge + 0.3f)) continue;
                int n = EcoLand.Neighbours8(c, nb); bool edge = false;
                for (int k = 0; k < n; k++) if ((EcoCover)cover[nb[k]] == EcoCover.Tree) edge = true;
                if (edge) Assert.LessOrEqual(map.height[c], map.height[cell] + 1e-4f, $"cell {c} is higher");
            }
        }

        static MomentStagePlan WhitePlan(bool ridge = true)
        {
            var cast = new MomentCast();
            cast.officiant = MomentPerson.Of(1, false, 0.1f, 0.1f, 2f); cast.hasOfficiant = true;
            for (int i = 0; i < 4; i++) cast.grown.Add(MomentPerson.Of(10 + i, false, -0.3f + 0.2f * i, -0.2f, 3f + i));
            for (int i = 0; i < 3; i++) cast.kids.Add(MomentPerson.Of(20 + i, true, 0.2f * i, 0.3f, 2.5f));
            var geo = new MomentGeometry { fireX = 0f, fireZ = 0f, glassX = 0f, glassZ = -1.2f, nx = 0f, nz = -1f, halfX = 3f, halfZ = 1.8f, centreZ = 0f };
            if (ridge) { geo.hasRidge = true; geo.ridgeX = 1.2f; geo.ridgeZ = 1.1f; }
            return MomentStagePlan.Build(MomentKind.WhiteWolf, cast, geo, 4411);
        }

        [Test]
        public void TheWhiteWolfScene_EveryoneComesOutAndLooks_AKidOnABack()
        {
            var plan = WhitePlan();
            Assert.IsNotNull(plan, MomentStagePlan.LastWhyNot);
            Assert.That(plan.members.Count, Is.InRange(2, 8), "#989: people come out to look (was exactly everyone, 8)");
            Assert.Greater(plan.liftKid, 0, "a kid is lifted");
            Assert.Greater(plan.liftCarrier, 0, "onto a grown-up's back");
            Assert.GreaterOrEqual(plan.whiteHowlAt, WolfNight.StandFirst);
            Assert.AreEqual(plan.whiteHowlAt + WolfNight.WhiteHowl + WolfNight.LeaveAfter, plan.whiteGoAt, 1e-4f);
            Assert.AreEqual(plan.whiteHowlAt + WolfNight.LiftAfter, plan.liftAt, 1e-4f);
            foreach (var m in plan.members)
            {
                Assert.LessOrEqual(m.steps[0].t1, plan.whiteHowlAt + 1e-4f, $"{m.key} is out before the howl");
                var last = m.steps[m.steps.Count - 1];
                Assert.IsTrue(last.endBeat, $"{m.key} ends on the still end beat");
                Assert.IsTrue(last.hasFace);
                Assert.AreEqual(1.2f, last.faceX, 1e-4f); Assert.AreEqual(1.1f, last.faceZ, 1e-4f);
                Assert.Greater(Terrain.Dist(last.x1, last.z1, 1.2f, 1.1f), WolfRules.PersonGap + 0.4f, $"{m.key} keeps well off the white wolf");
                Assert.AreEqual(plan.Duration, m.ReleaseAt, 1e-4f, "they all stand on to the end");
            }
            var kid = plan.Member(plan.liftKid);
            bool rides = false;
            foreach (var s in kid.steps) if (s.beat == StageBeat.PiggyRide) { rides = true; Assert.AreEqual(WolfNight.LiftSeconds, s.Length, 1e-4f, "the lift, 0.6 s"); break; }
            Assert.IsTrue(rides);
            var carrier = plan.Member(plan.liftCarrier);
            Assert.IsTrue(carrier.steps.Exists(s => s.beat == StageBeat.PiggyLift));
        }

        /// <summary>Sign-off shots 2026-12-02 (village, seed 4242): the watchers' straight rows ran through a house beside the green's fire,
        /// and a near ridge put the rows in the fire, where the view's push-out stacked them on one point. Every spot is now off the
        /// buildings, out of the fire's ring and a row's gap from the others, with a house across the rows and the ridge close.</summary>
        [Test]
        public void TheWhiteWolfScene_RowsKeepOffHousesAndTheFire_AndApart()
        {
            var cast = new MomentCast();
            for (int i = 0; i < 9; i++) cast.grown.Add(MomentPerson.Of(10 + i, false, -0.3f + 0.1f * i, -0.2f, 2f));
            for (int i = 0; i < 6; i++) cast.kids.Add(MomentPerson.Of(30 + i, true, 0.1f * i, 0.3f, 2f));
            var geo = new MomentGeometry { fireX = 0f, fireZ = 0f, glassX = 0f, glassZ = -1.2f, nx = 0f, nz = -1f, halfX = 3f, halfZ = 1.8f, centreZ = 0f };
            geo.hasRidge = true; geo.ridgeX = 0f; geo.ridgeZ = 0.6f; // close: the rows' middle would be 0.21 from the fire
            geo.blocked = (x, z) => x > 0.25f && x < 0.75f && z > -0.1f && z < 0.6f; // a house just right of the fire, across the rows
            var plan = MomentStagePlan.Build(MomentKind.WhiteWolf, cast, geo, 4411);
            Assert.IsNotNull(plan, MomentStagePlan.LastWhyNot);
            Assert.GreaterOrEqual(plan.members.Count, 8, "most still come out");
            var ends = new List<(int key, float x, float z)>();
            foreach (var m in plan.members)
            {
                if (m.key == plan.liftKid) continue; // on a back
                var last = m.steps[m.steps.Count - 1];
                Assert.IsFalse(geo.blocked(last.x1, last.z1), $"{m.key} stands inside the house at ({last.x1:0.00},{last.z1:0.00})");
                Assert.GreaterOrEqual(Terrain.Dist(last.x1, last.z1, 0f, 0f), 0.3f, $"{m.key} stands in the fire");
                ends.Add((m.key, last.x1, last.z1));
            }
            for (int i = 0; i < ends.Count; i++)
                for (int j = i + 1; j < ends.Count; j++)
                    Assert.GreaterOrEqual(Terrain.Dist(ends[i].x, ends[i].z, ends[j].x, ends[j].z), 0.1f, $"{ends[i].key} and {ends[j].key} on one spot");
        }

        /// <summary>polish-p9 Pass 2 (village, seed 4242): a doll 0.27 u from the fire's middle and 13-21 dolls within 0.6 u of it. With a
        /// full crowd (16) the rows are at most 6 wide, farther out and fanned: every spot 0.42 u off the fire (past the view's push-out ring),
        /// few near it, all well off the white wolf.</summary>
        [Test]
        public void TheWhiteWolfScene_AFullCrowd_SpreadsInRows_OffTheFire()
        {
            var cast = new MomentCast();
            cast.officiant = MomentPerson.Of(1, false, 0.1f, 0.1f, 2f); cast.hasOfficiant = true;
            for (int i = 0; i < 9; i++) cast.grown.Add(MomentPerson.Of(10 + i, false, -0.4f + 0.1f * i, -0.3f, 2f));
            for (int i = 0; i < 6; i++) cast.kids.Add(MomentPerson.Of(30 + i, true, -0.3f + 0.1f * i, 0.3f, 2f));
            var geo = new MomentGeometry { fireX = 0f, fireZ = 0f, glassX = 0f, glassZ = -1.2f, nx = 0f, nz = -1f, halfX = 3f, halfZ = 1.8f, centreZ = 0f };
            geo.hasRidge = true; geo.ridgeX = 1.2f; geo.ridgeZ = 1.1f;
            var plan = MomentStagePlan.Build(MomentKind.WhiteWolf, cast, geo, 4411);
            Assert.IsNotNull(plan, MomentStagePlan.LastWhyNot);
            Assert.GreaterOrEqual(plan.members.Count, 14, "nearly everyone still comes out");
            int near = 0;
            var ends = new List<(int key, float x, float z)>();
            foreach (var m in plan.members)
            {
                var last = m.steps[m.steps.Count - 1];
                float d = Terrain.Dist(last.x1, last.z1, 0f, 0f);
                Assert.GreaterOrEqual(d, m.key == plan.liftKid ? MomentStagePlan.FireClear : MomentStagePlan.WatchFireClear - 1e-4f, $"{m.key} at {d:0.00} u from the fire");
                Assert.GreaterOrEqual(Terrain.Dist(last.x1, last.z1, 1.2f, 1.1f), MomentStagePlan.WatchWolfClear - 1e-4f, $"{m.key} near the white wolf");
                if (d < 0.6f) near++;
                if (m.key != plan.liftKid) ends.Add((m.key, last.x1, last.z1));
            }
            Assert.LessOrEqual(near, 5, "the crowd is not packed round the fire (the clip: 13-21 within 0.6 u)");
            for (int i = 0; i < ends.Count; i++)
                for (int j = i + 1; j < ends.Count; j++)
                    Assert.GreaterOrEqual(Terrain.Dist(ends[i].x, ends[i].z, ends[j].x, ends[j].z), 0.13f, $"{ends[i].key} and {ends[j].key} too close");
        }

        /// <summary>polish-p9 Pass 5 (live Pass 4: the watchers one dense block above the fire): with a full crowd every two spots are at least
        /// <see cref="MomentStagePlan.WatchMinGap"/> apart at the howl (the lift's kid beside its grown-up too), the rows bent round the wolf
        /// (a row's people about as far from it as each other), everyone facing it.</summary>
        [Test]
        public void TheWhiteWolfScene_TheWatchersFanOutRoundTheWolf_Spaced()
        {
            var cast = new MomentCast();
            cast.officiant = MomentPerson.Of(1, false, 0.1f, 0.1f, 2f); cast.hasOfficiant = true;
            for (int i = 0; i < 9; i++) cast.grown.Add(MomentPerson.Of(10 + i, false, -0.4f + 0.1f * i, -0.3f, 2f));
            for (int i = 0; i < 6; i++) cast.kids.Add(MomentPerson.Of(30 + i, true, -0.3f + 0.1f * i, 0.3f, 2f));
            var geo = new MomentGeometry { fireX = -0.45f, fireZ = 0.05f, glassX = 0f, glassZ = -1.2f, nx = 0f, nz = -1f, halfX = 3f, halfZ = 1.8f, centreZ = 0f };
            geo.hasRidge = true; geo.ridgeX = 1.4f; geo.ridgeZ = 1.3f;
            var plan = MomentStagePlan.Build(MomentKind.WhiteWolf, cast, geo, 4411);
            Assert.IsNotNull(plan, MomentStagePlan.LastWhyNot);
            Assert.GreaterOrEqual(plan.members.Count, 14);
            float tHowl = plan.whiteHowlAt + 0.1f;
            var at = new List<(int key, float x, float z)>();
            foreach (var m in plan.members)
            {
                MomentStep st = m.steps[0];
                foreach (var s in m.steps) if (s.t0 <= tHowl && tHowl < s.t1) st = s;
                at.Add((m.key, st.x1, st.z1));
                var last = m.steps[m.steps.Count - 1];
                Assert.IsTrue(last.hasFace); Assert.AreEqual(geo.ridgeX, last.faceX, 1e-4f); Assert.AreEqual(geo.ridgeZ, last.faceZ, 1e-4f);
            }
            for (int i = 0; i < at.Count; i++)
                for (int j = i + 1; j < at.Count; j++)
                    Assert.GreaterOrEqual(Terrain.Dist(at[i].x, at[i].z, at[j].x, at[j].z), MomentStagePlan.WatchMinGap - 1e-3f, $"{at[i].key} and {at[j].key} at the howl");
            // the first row (the nearest the fire) is an arc round the wolf: its people all about the same way from it
            var grownEnds = new List<float>();
            foreach (var m in plan.members) if (!m.kid && m.key != plan.liftCarrier) { var l = m.steps[m.steps.Count - 1]; grownEnds.Add(Terrain.Dist(l.x1, l.z1, geo.ridgeX, geo.ridgeZ)); }
            grownEnds.Sort();
            int same = grownEnds.Count(d => System.Math.Abs(d - grownEnds[grownEnds.Count - 1]) < 0.02f);
            Assert.GreaterOrEqual(same, 3, "the back row bends round the wolf (a straight row's ends lie farther from it than its middle)");
        }

        [Test]
        public void TheWhiteWolfScene_NeedsItsHighGround()
        {
            Assert.IsNull(WhitePlan(false));
            StringAssert.Contains("high ground", MomentStagePlan.LastWhyNot);
        }
    }
}
