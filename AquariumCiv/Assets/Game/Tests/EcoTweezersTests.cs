using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#311: what the tweezers take (weeds round the tree) and the forest edge's saplings. #730: the saplings are the landscaping
    /// tool's now (EcoLandscapePluck; PluckToolTests has the rest of it); the tweezers keep the weeds. #685: the creeping vine (#314) is
    /// folded into the edge (VineFoldTests). Pure sim.</summary>
    public class EcoTweezersTests
    {
        static SimCore World(int seed = 7)
        {
            var cfg = new SimConfig { ecology = true };
            return new SimCore(cfg, SimCore.NewWorld(seed, cfg));
        }

        /// <summary>A free cell well away from the yard and the hollows, with room for neighbours.</summary>
        static int OpenCell(SimCore sim)
        {
            var land = sim.EcoGround;
            for (int j = 8; j < SiteMap.NZ - 8; j++)
                for (int i = 8; i < SiteMap.NX - 8; i++)
                {
                    int c = SiteMap.Index(i, j);
                    bool ok = true;
                    for (int dj = -3; dj <= 3 && ok; dj++)
                        for (int di = -3; di <= 3; di++)
                        {
                            int n = SiteMap.Index(i + di, j + dj);
                            if (land.InBasin(n) || land.yard[n]) { ok = false; break; }
                        }
                    if (ok) return c;
                }
            Assert.Fail("no open cell");
            return -1;
        }

        static void Set(SimCore sim, int c, EcoCover cv) => sim.State.eco.cover[c] = (byte)cv;
        static float X(int c) => SiteMap.CXc(c);
        static float Z(int c) => SiteMap.CZc(c);

        [Test]
        public void PluckSapling_TakesAWildSeedlingAndLeavesMeadow()
        {
            var sim = World();
            int c = OpenCell(sim);
            Set(sim, c, EcoCover.Seedling);
            sim.State.eco.moisture[c] = 0.5f;
            Assert.IsTrue(sim.EcoCanLandscape(c));
            Assert.AreEqual(c, sim.EcoLandscapePluck(X(c), Z(c), 0.15f));
            Assert.AreEqual((byte)EcoCover.Grass, sim.State.eco.cover[c]);
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(c), Z(c), 0.15f), "nothing left to pluck");
        }

        [Test]
        public void PluckSapling_TakesAYoungWildTreeToo_AndBareGroundStaysBare()
        {
            var sim = World();
            int c = OpenCell(sim);
            Set(sim, c, EcoCover.Young);
            sim.State.eco.moisture[c] = 0f;
            Assert.AreEqual(c, sim.EcoLandscapePluck(X(c), Z(c), 0.15f));
            Assert.AreEqual((byte)EcoCover.Bare, sim.State.eco.cover[c]);
        }

        [Test]
        public void PluckSapling_NeverTheKeepersTree()
        {
            var sim = World();
            int c = OpenCell(sim);
            sim.State.eco.treeCell = c;
            Set(sim, c, EcoCover.Seedling);
            Assert.IsFalse(sim.EcoCanLandscape(c));
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(c), Z(c), 0.3f));
            Set(sim, c, EcoCover.Young);
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(c), Z(c), 0.3f));
            Assert.AreEqual((byte)EcoCover.Young, sim.State.eco.cover[c], "still standing");
        }

        [Test]
        public void PluckSapling_NeverAGrownTree_NeverTheHeartOfAWood()
        {
            var sim = World();
            sim.Config.eco.landscapePluckGrown = false; // the sapling rules; grown trees come out by default since K6 (PluckToolTests)
            int c = OpenCell(sim);
            int i = SiteMap.I(c), j = SiteMap.J(c);
            Set(sim, c, EcoCover.Tree);
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(c), Z(c), 0.15f), "a grown tree stays with the flag off");
            // a sapling at the wood's edge (two grown trees by it) comes out; inside the wood (three) it stays
            int s = SiteMap.Index(i + 2, j);
            Set(sim, s, EcoCover.Young);
            Set(sim, SiteMap.Index(i + 3, j), EcoCover.Tree);
            Set(sim, SiteMap.Index(i + 1, j), EcoCover.Tree);
            Assert.IsTrue(sim.EcoCanLandscape(s), "two grown neighbours: the forest's edge");
            Set(sim, SiteMap.Index(i + 2, j + 1), EcoCover.Tree);
            Assert.IsFalse(sim.EcoCanLandscape(s), "three grown neighbours: the heart");
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(s), Z(s), 0.15f));
            Assert.AreEqual((byte)EcoCover.Young, sim.State.eco.cover[s]);
        }

        [Test]
        public void PluckSapling_OnlyWithinReach_AndTheNearestFirst()
        {
            var sim = World();
            int c = OpenCell(sim);
            int far = SiteMap.Index(SiteMap.I(c) + 3, SiteMap.J(c));
            Set(sim, c, EcoCover.Seedling); Set(sim, far, EcoCover.Seedling);
            Assert.AreEqual(-1, sim.EcoLandscapePluck(X(c), Z(c) + 0.5f, 0.1f), "out of reach");
            Assert.AreEqual(far, sim.EcoLandscapePluck(X(far) - 0.02f, Z(far), 0.2f), "the one nearest the finger");
        }

        [Test]
        public void CreepEdge_PlacesPluckableSeedlings_AndThePluckClearsThem()
        {
            var sim = World();
            sim.DebugTreeStage(1); // a Keeper's tree to creep from
            int n = sim.DebugCreepForestEdge(6);
            Assert.Greater(n, 0);
            var e = sim.State.eco;
            var cells = Enumerable.Range(0, EcoLand.N).Where(c => e.cover[c] == (byte)EcoCover.Seedling && c != e.treeCell).ToList();
            Assert.AreEqual(n, cells.Count(c => sim.EcoCanLandscape(c)));
            foreach (var c in cells.ToList()) Assert.AreEqual(c, sim.EcoLandscapePluck(X(c), Z(c), 0.05f));
            Assert.AreEqual(0, Enumerable.Range(0, EcoLand.N).Count(c => e.cover[c] == (byte)EcoCover.Seedling && c != e.treeCell));
        }

        [Test]
        public void TreeWeeds_ShowAsThreeTufts_EachPluckTakesOne()
        {
            var sim = World();
            Assert.IsFalse(sim.DebugGrowTreeWeeds(), "no tree, no weeds round it");
            sim.DebugTreeStage(1);
            Assert.AreEqual(0, sim.EcoTreeWeedPieces);
            Assert.IsTrue(sim.DebugGrowTreeWeeds());
            Assert.AreEqual(3, sim.EcoTreeWeedPieces);
            for (int k = 2; k >= 0; k--) { Assert.IsTrue(sim.EcoPluckTreeWeed()); Assert.AreEqual(k, sim.EcoTreeWeedPieces); }
            Assert.IsFalse(sim.EcoPluckTreeWeed());
            Assert.AreEqual(0f, sim.EcoTree.weeds, 1e-4f);
        }
    }
}
