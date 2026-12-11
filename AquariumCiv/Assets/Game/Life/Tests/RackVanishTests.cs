using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>
    /// #961 (feedback #130, a winter camp in year 28): people were seen setting up a rack right of the fire and it vanished as the beat ended.
    /// The rack move (#700, B27) started for any rack a path covered, but the rack views draw a rack only while the camp has one (fish to fish
    /// or fish in the chain, a hide brought in, or a rack that once stood): the beat drew a rack the camp had not got. Now the planner and the
    /// views share one rule (<see cref="LifePlanner.RackStands"/>): a rack that does not stand moves off the path unseen, and a rack people set
    /// up is noted as standing, so it stays.
    /// </summary>
    public class RackVanishTests
    {
        static SimCore Eco(int seed = 5)
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            if (sim.State.newStart != null) sim.State.newStart.setDown = true; // a settled camp (year 28): the founders' stock is long set down
            Assert.IsTrue(sim.StockSetDown);
            return sim;
        }

        /// <summary>The cheat's path (SimDebugPanel.DoPathOverRack): path tier on every cell under the rack.</summary>
        static void PathOver(SimCore sim, float fx, float fz, RackKind kind)
        {
            var map = sim.Settlement.Map;
            bool hide = kind == RackKind.Hide;
            float a = hide ? RackSites.Hide(sim, fx, fz) : RackSites.Fish(sim, fx, fz);
            float dist = hide ? LifePlanner.HideFrameDistance : FishRackSpot.Distance, hl = 0.3f, hd = hide ? 0.22f : 0.14f;
            float ux = (float)System.Math.Cos(a), uz = (float)System.Math.Sin(a), cx = fx + ux * dist, cz = fz + uz * dist;
            for (float along = -hl; along <= hl; along += 0.03f)
                for (float across = -hd; across <= hd; across += 0.03f)
                {
                    int c = SiteMap.CellAt(cx + ux * across - uz * along, cz + uz * across + ux * along);
                    if (c >= 0 && map.tier[c] < PathNet.PathTier) map.tier[c] = PathNet.PathTier;
                }
        }

        static float Angle(SimCore sim, float fx, float fz, RackKind kind) => kind == RackKind.Hide ? RackSites.Hide(sim, fx, fz) : RackSites.Fish(sim, fx, fz);

        static bool OnPath(SimCore sim, float fx, float fz, RackKind kind, float a)
            => kind == RackKind.Hide
                ? CampSpots.RackOnPath(fx, fz, a, LifePlanner.HideFrameDistance, CampSpots.RackHalfDepth, CampSpots.RackHalfLength + 0.035f, RackSites.PathTest(sim))
                : CampSpots.RackOnPath(fx, fz, a, FishRackSpot.Distance, FishRackSpot.HalfDepth, FishRackSpot.HalfLength, RackSites.PathTest(sim));

        [TestCase(RackKind.Fish)]
        [TestCase(RackKind.Hide)]
        public void ARackTheCampHasNotGot_IsNeverTakenDownAndSetUp_ItsSpotMovesUnseen(RackKind kind)
        {
            var sim = Eco();
            Assert.IsFalse(sim.FishingOpen, "no fish placed (the reported camp's fish rack never stood)");
            sim.State.eco.hidesTotal = 0; sim.State.eco.hidesDrying = 0; // and no hide ever came in
            var planner = LifePlanner.Wired(sim);
            var now = new ViewTime(3, 10f);
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            planner.ResolveRackMove(now); // the view's per-frame hook: the beats are on
            Assert.IsTrue(planner.HideFrame(out _, out _, out _, out _), "the hide rack has a spot");
            Assert.IsFalse(planner.RackStands(kind, now), kind + ": the camp has no such rack (its view draws nothing)");
            float before = Angle(sim, fx, fz, kind);
            PathOver(sim, fx, fz, kind);
            Assert.IsTrue(OnPath(sim, fx, fz, kind, before));

            Assert.IsFalse(planner.DebugRackMoveNow(now), "the cheat starts no beat for it");
            StringAssert.Contains("#961", planner.RackMoveWhy);
            for (int i = 0; i < 4; i++) planner.ResolveRackMove(now.AddHours(i * 0.1f));

            Assert.AreEqual(0, planner.RackMovesStarted, "nobody sets up a rack that then is not there");
            Assert.IsFalse(planner.RackMoveRunning);
            Assert.GreaterOrEqual(planner.RackMovesUnseen, 1);
            float after = Angle(sim, fx, fz, kind);
            Assert.Greater(System.Math.Abs(after - before), 1e-3f, "its spot moved");
            Assert.IsFalse(OnPath(sim, fx, fz, kind, after), "off the path");
            Assert.IsFalse(RackSites.Pending(sim, kind, out _, out _), "nothing waits to move");
            Assert.IsFalse(planner.RackStands(kind, now), "and it still does not stand");
        }

        [Test]
        public void ARackPeopleSetUp_StandsAfterTheBeat_EvenWithNoFishToFish()
        {
            var sim = FishChainTests.FishingCamp();
            var planner = LifePlanner.Wired(sim);
            var now = new ViewTime(3, 10f);
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            planner.ResolveRackMove(now);
            Assert.IsTrue(planner.RackStands(RackKind.Fish, now), "fish to fish: the rack stands");
            Assert.Less(sim.ThingSince(LifePlanner.RackThing(RackKind.Fish)), 0, "nothing has drawn it yet (no view here)");
            float before = Angle(sim, fx, fz, RackKind.Fish);
            PathOver(sim, fx, fz, RackKind.Fish);

            Assert.IsTrue(planner.DebugRackMoveNow(now), "a standing rack on a path: the cheat sends two people");
            bool ran = false;
            var t = now;
            for (int i = 0; i < 2000; i++)
            {
                bool on = planner.ResolveRackMove(t);
                ran |= on;
                if (ran && !planner.RackMoveRunning) break;
                t = t.AddHours(0.02f);
            }
            Assert.IsTrue(ran, "the beat ran: " + planner.RackMoveWhy);
            Assert.IsFalse(planner.RackMoveRunning, "and ended by " + t);
            Assert.AreEqual(1, planner.RackMovesStarted);

            float after = Angle(sim, fx, fz, RackKind.Fish);
            Assert.Greater(System.Math.Abs(after - before), 1e-3f, "the rack stands at its new spot");
            Assert.IsFalse(OnPath(sim, fx, fz, RackKind.Fish, after));
            Assert.GreaterOrEqual(sim.ThingSince(LifePlanner.RackThing(RackKind.Fish)), 0, "the rack people set up is noted as standing");
            Assert.IsTrue(planner.TryGetFishRack(t, out var look), "the rack is there after the beat");
            Assert.AreEqual(fx + (float)System.Math.Cos(after) * FishRackSpot.Distance, look.x, 1e-3f, "drawn where it was set up");
            Assert.AreEqual(fz + (float)System.Math.Sin(after) * FishRackSpot.Distance, look.z, 1e-3f);
            Assert.IsTrue(planner.RackStands(RackKind.Fish, t), "and stands");
        }

        [Test]
        public void TheViewsRule_ARackThatStoodOnceStandsForGood()
        {
            var sim = Eco();
            sim.State.eco.hidesTotal = 0; sim.State.eco.hidesDrying = 0;
            var planner = LifePlanner.Wired(sim);
            var now = new ViewTime(3, 10f);
            Assert.IsFalse(planner.RackStands(RackKind.Fish, now));
            Assert.IsFalse(planner.RackStands(RackKind.Hide, now));
            sim.NoteThing(LifePlanner.RackThing(RackKind.Fish));
            sim.NoteThing(LifePlanner.RackThing(RackKind.Hide));
            Assert.IsTrue(planner.RackStands(RackKind.Fish, now), "winter, no water, no fish: a fish rack that stood stays");
            Assert.IsTrue(planner.RackStands(RackKind.Hide, now), "no hides: a hide rack that stood stays");
        }
        [Test]
        public void AfterAnUnseenMove_APathOverTheRackAtItsNewSpot_IsSeen_AndPeopleMoveIt()
        {
            var sim = Eco();
            sim.State.eco.hidesTotal = 0; sim.State.eco.hidesDrying = 0;
            var planner = LifePlanner.Wired(sim);
            var now = new ViewTime(3, 10f);
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            planner.ResolveRackMove(now);
            var clean = (byte[])sim.Settlement.Map.tier.Clone();
            PathOver(sim, fx, fz, RackKind.Hide);
            Assert.IsFalse(planner.DebugRackMoveNow(now));
            StringAssert.Contains("#961", planner.RackMoveWhy);
            planner.ResolveRackMove(now);
            Assert.GreaterOrEqual(planner.RackMovesUnseen, 1, "moved unseen (the fish rack may follow it)");
            float a1 = Angle(sim, fx, fz, RackKind.Hide);
            Assert.IsFalse(OnPath(sim, fx, fz, RackKind.Hide, a1));

            sim.State.eco.hidesTotal = 1; // a hide came in: the rack stands
            Assert.IsTrue(planner.RackStands(RackKind.Hide, now));
            PathOver(sim, fx, fz, RackKind.Hide);
            Assert.IsTrue(OnPath(sim, fx, fz, RackKind.Hide, a1), "the new path covers the rack");
            // the cheat's two path patches (0.6 x 0.44 each) close the ring round the fire: no free spot, the rack stays and the cheat says so
            Assert.IsFalse(planner.DebugRackMoveNow(now));
            StringAssert.Contains("no free spot", planner.RackMoveWhy, "a fresh reason, not the stale #961 one");
            Assert.IsFalse(planner.RackMoveRunning);

            // the first path grows back: a spot is free again, the memo sees it on a later look and two people move the rack
            var tier = sim.Settlement.Map.tier;
            PathOverAt(sim, fx, fz, a1, tier, clean); // only the second patch stays
            bool pending = false;
            for (int i = 0; i < 80 && !pending; i++) { Angle(sim, fx, fz, RackKind.Hide); pending = RackSites.Pending(sim, RackKind.Hide, out _, out _); }
            Assert.IsTrue(pending, "the memo sees the path over the standing rack (it asks again after 60 looks)");
            Assert.IsTrue(planner.DebugRackMoveNow(now), "the cheat sends two people: " + planner.RackMoveWhy);
            planner.ResolveRackMove(now);
            Assert.IsTrue(planner.RackMoveRunning, "the beat runs: " + planner.RackMoveWhy);
        }

        /// <summary>Puts the map back to <paramref name="clean"/> everywhere except the patch under a hide rack at angle <paramref name="a"/>.</summary>
        static void PathOverAt(SimCore sim, float fx, float fz, float a, byte[] tier, byte[] clean)
        {
            var keep = new System.Collections.Generic.HashSet<int>();
            float ux = (float)System.Math.Cos(a), uz = (float)System.Math.Sin(a), cx = fx + ux * LifePlanner.HideFrameDistance, cz = fz + uz * LifePlanner.HideFrameDistance;
            for (float along = -0.3f; along <= 0.3f; along += 0.03f)
                for (float across = -0.22f; across <= 0.22f; across += 0.03f)
                {
                    int c = SiteMap.CellAt(cx + ux * across - uz * along, cz + uz * across + ux * along);
                    if (c >= 0) keep.Add(c);
                }
            for (int c = 0; c < tier.Length; c++) if (!keep.Contains(c)) tier[c] = clean[c];
        }
    }
}
