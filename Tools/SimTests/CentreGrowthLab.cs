using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#1057: grows boxes from camp to town and writes the centre's layout at each stage (lots, squares, paving, stalls, the church's
    /// forecourt, the green) as JSON for Tools/centre-plan.py to draw. Explicit: CENTRE_DUMP=dir dotnet test Tools/SimTests --filter CentreGrowthLab</summary>
    [Explicit("lab, #1057")]
    public class CentreGrowthLab
    {
        static readonly int[] Seeds = { 7, 11, 4242, 21, 42 };

        [Test]
        public void GrowAndDump()
        {
            string root = Environment.GetEnvironmentVariable("CENTRE_DUMP");
            Assert.IsFalse(string.IsNullOrEmpty(root), "set CENTRE_DUMP");
            foreach (bool growing in new[] { false, true })
            {
            Placer.GrowingCentre = growing;
            string dir = Path.Combine(root, growing ? "after" : "before");
            Directory.CreateDirectory(dir);
            try
            {
            foreach (int seed in Seeds)
            {
                var churchLog = new List<string>();
                Placer.DebugChurch = msg => { if (churchLog.Count < 40 && !msg.StartsWith("plaza refused") && (churchLog.Count == 0 || churchLog[churchLog.Count - 1] != (msg.Length > 160 ? msg.Substring(0, 160) : msg))) churchLog.Add(msg.Length > 160 ? msg.Substring(0, 160) : msg); };
                var cfg = new SimConfig { ecology = true, settle = true, moments = true };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                sim.DebugPlaceNearCamp(LifeSpecies.Thicket); sim.DebugPlaceNearCamp(LifeSpecies.Rabbits);
                int shot = 0; long villageAt = -1, townAt = -1;
                void Dump(string stage) { File.WriteAllText(Path.Combine(dir, $"{seed}-{shot++}.json"), Json(sim, seed, stage, townAt < 0 ? 0f : (sim.State.month - townAt) / 12f)); }
                for (int m = 0; m < 160 * 12; m++)
                {
                    Plant(sim);
                    if (sim.State.era >= Era.Village) { sim.State.wood = Math.Max(sim.State.wood, 600f); sim.State.food = Math.Max(sim.State.food, 300f); } // a thriving box (as StageVillage), so the buildings come
                    sim.Step();
                    var era = sim.State.era;
                    if (era == Era.Camp && (m == 20 * 12 || m == 35 * 12)) Dump($"camp, year {m / 12}");
                    if (sim.State.eraReady) sim.AdvanceEra();
                    if (era == Era.Camp && sim.State.era == Era.Camp && m > 40 * 12) sim.ForceNextEra();
                    if (villageAt < 0 && sim.State.era == Era.Village) { villageAt = m; Dump("village, first year"); }
                    if (villageAt >= 0 && sim.State.era == Era.Village)
                    {
                        if (m == villageAt + 10 * 12) Dump("village, 10 years");
                        if (m == villageAt + 25 * 12) Dump("village, 25 years");
                        if (m > villageAt + 45 * 12) sim.ForceNextEra();
                    }
                    if (townAt < 0 && sim.State.era == Era.Town) { townAt = m; Dump("town, first year"); }
                    if (townAt >= 0)
                    {
                        if (m == townAt + 10 * 12) Dump("town, 10 years");
                        if (m == townAt + 30 * 12) { Dump("town, 30 years"); break; }
                    }
                }
                Placer.DebugChurch = null;
                var ch = sim.Settlement.Church();
                TestContext.Progress.WriteLine($"{(growing ? "after " : "before")} seed {seed}: church {(ch == null ? "none" : $"at ({ch.x:0.00},{ch.z:0.00}) built y{ch.foundedMonth / 12f:0}")}, kept ground {(sim.Settlement.State.churchGround)}, church buildings {sim.State.buildings.Count(b => b.type == BuildingType.Church)}; log: {string.Join(" | ", churchLog)}");
                TestContext.Progress.WriteLine($"{(growing ? "after " : "before")} seed {seed}: {shot} stages, village at y{villageAt / 12f:0.0}, town at y{townAt / 12f:0.0}, pop {sim.State.population}");
            }
            }
            finally { Placer.GrowingCentre = false; }
            }
        }

        /// <summary>The player's planting (#1056): the Keeper's tree near the camp, then every earned seed round it.</summary>
        static void Plant(SimCore sim)
        {
            var e = sim.State.eco; var land = sim.EcoGround;
            for (int k = 0; e.treeCell < 0 && sim.CanPlantTree && k < 12; k++)
            {
                float a = k / 12f * 6.2832f;
                if (sim.PlantTree(land.campX + 0.9f * MathF.Cos(a), land.campZ + 0.9f * MathF.Sin(a))) break;
            }
            for (int k = 0; e.treeCell >= 0 && sim.SeedsInPouch > 0 && k < 8; k++)
            {
                int n = e.seedSteps - sim.SeedsInPouch; float a = n * 2.4f, r = 0.2f + 0.03f * n;
                if (!sim.PlantTree(SiteMap.CXc(e.treeCell) + r * MathF.Cos(a), SiteMap.CZc(e.treeCell) + r * MathF.Sin(a))) break;
            }
        }

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static string Json(SimCore sim, int seed, string stage, float townYears)
        {
            var st = sim.Settlement; var map = st.Map; var sb = new StringBuilder();
            sb.Append("{\"seed\":").Append(seed).Append(",\"stage\":\"").Append(stage).Append("\",\"year\":").Append(F(sim.State.month / 12f))
              .Append(",\"era\":\"").Append(sim.State.era).Append("\",\"pop\":").Append(sim.State.population)
              .Append(",\"nx\":").Append(SiteMap.NX).Append(",\"nz\":").Append(SiteMap.NZ).Append(",\"cell\":").Append(F(SiteMap.Cell))
              .Append(",\"x0\":").Append(F(SiteMap.CXc(0))).Append(",\"z0\":").Append(F(SiteMap.CZc(0)))
              .Append(",\"green\":[").Append(F(map.greenX)).Append(',').Append(F(map.greenZ)).Append(',').Append(F(SiteMap.GreenR)).Append(']')
              .Append(",\"townR\":").Append(F(sim.State.era == Era.Town ? TownSquare.Radius(sim.State.population) : 0f));
            // cells: w water, s a square's lot, c the joined centre's paving, t a stall, f a field/pasture/orchard lot, b another lot, . open
            var kinds = st.Lots.ToDictionary(l => l.id, l => l.kind);
            var cells = new StringBuilder();
            for (int c = 0; c < SiteMap.N; c++)
            {
                int lot = map.st.lot[c];
                char ch = map.Water(c) ? 'w' : map.stalls[c] ? 't' : map.square[c] ? 's' : map.centreCell[c] && lot == 0 ? 'c'
                    : lot != 0 && kinds.TryGetValue(lot, out var k) && (k == LotKind.Farm || k == LotKind.Pasture || k == LotKind.Orchard) ? 'f'
                    : lot != 0 ? 'b' : '.';
                cells.Append(ch);
            }
            sb.Append(",\"cells\":\"").Append(cells).Append('"');
            var hs = new StringBuilder();
            for (int c = 0; c < SiteMap.N; c++) { if (c > 0) hs.Append(','); hs.Append(F(map.height[c])); }
            sb.Append(",\"height\":[").Append(hs).Append(']');
            sb.Append(",\"lots\":[");
            bool first = true;
            foreach (var l in st.Lots)
            {
                if (l.retired) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"kind\":\"").Append(l.kind).Append("\",\"x\":").Append(F(l.x)).Append(",\"z\":").Append(F(l.z)).Append(",\"yaw\":").Append(F(l.yaw))
                  .Append(",\"w\":").Append(F(l.w)).Append(",\"d\":").Append(F(l.d)).Append(",\"open\":").Append(l.open ? "true" : "false").Append('}');
            }
            sb.Append(']');
            // #1057: the growing centre (drawn for both rules, so before and after compare on the same terms)
            var g = GrowingGreen.Compute(st, sim.State.era, sim.State.population, townYears);
            var gs = new StringBuilder();
            for (int c = 0; c < SiteMap.N; c++) gs.Append(g.paved[c] ? 'p' : g.open[c] ? 'o' : '.');
            sb.Append(",\"grow\":\"").Append(gs).Append("\",\"middle\":[").Append(F(g.middleX)).Append(',').Append(F(g.middleZ)).Append(',').Append(F(g.middleR)).Append(']')
              .Append(",\"reach\":").Append(F(g.reach)).Append(",\"growing\":").Append(Placer.GrowingCentre ? "true" : "false");
            var fc = st.ChurchForecourt;
            if (fc != null) sb.Append(",\"forecourt\":{\"x\":").Append(F(fc.x)).Append(",\"z\":").Append(F(fc.z)).Append(",\"yaw\":").Append(F(fc.yaw)).Append(",\"w\":").Append(F(fc.w)).Append(",\"d\":").Append(F(fc.d)).Append('}');
            var plaza = st.Lots.FirstOrDefault(l => l.kind == LotKind.Plaza && !l.retired);
            if (plaza != null)
            {
                sb.Append(",\"stallSpots\":[");
                var spots = st.PlazaStallSpots(plaza, st.PlazaStallCount(plaza));
                for (int i = 0; i < spots.Count; i++) { if (i > 0) sb.Append(','); sb.Append('[').Append(F(spots[i].x)).Append(',').Append(F(spots[i].z)).Append(']'); }
                sb.Append(']');
            }
            sb.Append('}');
            return sb.ToString();
        }
    }
}
