using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #1056 (owner, 2026-12-19): the forest thickens where the Keeper planted. A grown tree's seeds fall beside it; no bird carries
    /// one across the box and no stray seed lands from outside. The village pace with it is PacingLabTests in Tools/SimTests.
    /// </summary>
    public class EcoForestSpreadTests
    {
        /// <summary>A box of damp grass with one grown tree on the left; <paramref name="years"/> of seasons stepped. Returns the model,
        /// its state and the tree's cell.</summary>
        static (EcoModel m, EcoState st, int tree) OneTree(int seed, int years)
        {
            var cfg = new SimConfig { ecology = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            var st = sim.State.eco; var land = sim.EcoGround;
            var m = new EcoModel(st, land, sim.Config.eco);
            for (int c = 0; c < EcoLand.N; c++) if ((EcoCover)st.cover[c] != EcoCover.Water) st.cover[c] = (byte)EcoCover.Grass;
            var good = new List<int>();
            for (int c = 0; c < EcoLand.N; c++)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                if (i < 10 || i >= SiteMap.NX - 10 || j < 10 || j >= SiteMap.NZ - 10) continue;
                if (land.InBasin(c) || land.yard[c] || land.slope[c] > 0.2f) continue;
                good.Add(c);
            }
            int tree = good.OrderBy(c => SiteMap.I(c)).First();
            st.cover[tree] = (byte)EcoCover.Tree;
            st.campGateMonth = 0; // the camp has started: the old stray seed fell only after it
            st.birds = 12f;
            m.Count();
            for (int s = 0; s < years * 4; s++)
            {
                for (int c = 0; c < EcoLand.N; c++) if ((EcoCover)st.cover[c] != EcoCover.Water) st.moisture[c] = 0.4f;
                m.Step((s + 1) % 4, s * 3);
            }
            return (m, st, tree);
        }

        static float Dist(int a, int b) => Terrain.Dist(SiteMap.CXc(a), SiteMap.CZc(a), SiteMap.CXc(b), SiteMap.CZc(b));

        [Test]
        public void TheWoodThickensAroundItsTree_AndNothingSproutsAcrossTheBox()
        {
            foreach (int seed in new[] { 7, 21, 42 })
            {
                var (_, st, tree) = OneTree(seed, 8);
                int near = 0; float farthest = 0f;
                for (int c = 0; c < EcoLand.N; c++)
                {
                    var cv = (EcoCover)st.cover[c];
                    if (c == tree || (cv != EcoCover.Seedling && cv != EcoCover.Young && cv != EcoCover.Tree)) continue;
                    float d = Dist(c, tree);
                    if (d <= 0.3f) near++;
                    if (d > farthest) farthest = d;
                }
                Assert.GreaterOrEqual(near, 3, $"seed {seed}: the tree's own seeds take beside it");
                Assert.Less(farthest, 1.2f, $"seed {seed}: a sapling or tree {farthest:0.00} u from the only tree in the box (seeds fall beside their tree)");
            }
        }
    }
}
