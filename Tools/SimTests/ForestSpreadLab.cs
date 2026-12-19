using System;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.Tests
{
    /// <summary>#1056: trees, wood and the village gate with and without the birds' spread; the Active Keeper plants each pouch seed by the Keeper's tree.
    /// Explicit: dotnet test Tools/SimTests --filter ForestSpreadLab</summary>
    [Explicit("lab, #1056")]
    public class ForestSpreadLab
    {
        /// <summary>Grown trees more than 1 u (10 cells) from the Keeper's tree.</summary>
        static int Far(SimCore sim)
        {
            var e = sim.State.eco; if (e.treeCell < 0) return 0; int n = 0;
            for (int c = 0; c < e.cover.Length; c++)
                if (e.cover[c] == (byte)EcoCover.Tree && Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), SiteMap.CXc(e.treeCell), SiteMap.CZc(e.treeCell)) > 1f) n++;
            return n;
        }

        static void Dump(SimCore sim, string tag)
        {
            string dir = System.Environment.GetEnvironmentVariable("FOREST_DUMP"); // set it to get the year-45 grids (cover letters, a = bare)
            if (string.IsNullOrEmpty(dir)) return;
            var e = sim.State.eco; var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{SiteMap.NX} {SiteMap.NZ} {e.treeCell}");
            for (int c = 0; c < e.cover.Length; c++) sb.Append((char)('a' + e.cover[c]));
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, tag + ".txt"), sb.ToString());
        }

        [Test]
        public void TreesWithAndWithoutBirds()
        {
            foreach (var (name, reach) in new[] { ("reach 8", 8), ("reach 2", 2) })
            foreach (int seed in PacingLab.Seeds)
            {
                var t = new EcoTuning();
                t.seedReach = reach; t.wildSeedChance = reach < 8 ? 0f : 0.04f;
                string line = ""; int planted = 0; int[] at = { 15, 25, 35, 45, 60 }; int ai = 0;
                var r = PacingLab.Run(Habit.Active, seed, t, 60, false, sim =>
                {
                    var e = sim.State.eco;
                    while (sim.SeedsInPouch > 0 && e.treeCell >= 0)
                    {
                        float a = planted * 2.4f, rr = 0.15f + 0.04f * planted;
                        if (!sim.PlantTree(SiteMap.CXc(e.treeCell) + MathF.Cos(a) * rr, SiteMap.CZc(e.treeCell) + MathF.Sin(a) * rr)) break;
                        planted++;
                    }
                    if (sim.State.month == 45 * 12) Dump(sim, $"{name.Replace(" ", "")}-{seed}");
                    if (ai < at.Length && sim.State.month == at[ai] * 12) { line += $" y{at[ai]}:{e.cTrees}/{sim.EcoWoodTrees}/{Far(sim)}"; ai++; }
                });
                TestContext.Progress.WriteLine($"{name,-8} seed {seed,2}: village y{PacingResult.F(r.village)} planted {planted,2} | trees/wood{line}");
            }
        }
    }
}
