using System;
using System.Globalization;
using System.IO;
using System.Text;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#861 probe: grows a town until its church and square stand and dumps the lots, the green and the path curves as JSON
    /// (env CHURCH_PROBE_OUT, default Temp/square-look/town.json) for the offline top-down / 3/4 renders of the square's look.</summary>
    [Explicit("probe, #861 square look")]
    public class ChurchSquareProbe
    {
        [TestCase(7)]
        public void DumpTownWithChurch(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int guard = 0; guard < 12 * 140 && sim.State.era != Era.Town; guard++)
            {
                sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady) sim.AdvanceEra();
            }
            while (sim.Settlement.ChurchSquare() == null && sim.State.month < 90 * 12L) { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; }
            for (int m = 0; m < 12; m++) { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; }
            var st = sim.Settlement;
            Assume.That(st.ChurchSquare(), Is.Not.Null, "a church square");
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.####", ci);
            var sb = new StringBuilder("{\"seed\":" + seed + ",\"green\":[" + F(st.GreenX) + "," + F(st.GreenZ) + "],\"lots\":[");
            bool first = true;
            foreach (var l in st.Standing())
            {
                if (!first) sb.Append(','); first = false;
                sb.Append($"{{\"kind\":\"{l.kind}\",\"x\":{F(l.x)},\"z\":{F(l.z)},\"w\":{F(l.w)},\"d\":{F(l.d)},\"yaw\":{F(l.yaw)},\"doorX\":{F(l.doorX)},\"doorZ\":{F(l.doorZ)},\"open\":{(l.open ? "true" : "false")}}}");
            }
            sb.Append("],\"paths\":[");
            first = true;
            foreach (var c in st.Paths())
            {
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"tier\":" + c.maxTier + ",\"pts\":[");
                for (int i = 0; i < c.Count; i++) sb.Append((i > 0 ? "," : "") + "[" + F(c.x[i]) + "," + F(c.z[i]) + "," + F(c.tier[i]) + "]");
                sb.Append("]}");
            }
            sb.Append("]}");
            string outPath = Environment.GetEnvironmentVariable("CHURCH_PROBE_OUT") ?? "town.json";
            File.WriteAllText(outPath, sb.ToString());
            TestContext.Progress.WriteLine("wrote " + outPath + " month " + sim.State.month);
        }

        /// <summary>#861 step 1 probe: a grown town with its church square and its plaza (env SQUARE_PROBE_DIR, SQUARE_PROBE_TAG): lots, green,
        /// path curves, the grown square's cells, the statue and the population, for Temp/square-look/render.py's before/after renders.</summary>
        [TestCase(7), TestCase(11), TestCase(1), TestCase(3), TestCase(9), TestCase(13), TestCase(15), TestCase(17), TestCase(19), TestCase(21), TestCase(23), TestCase(25)]
        public void DumpSquaresTown(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            void Step() { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
            for (int guard = 0; guard < 12 * 140 && sim.State.era != Era.Town; guard++) Step();
            var st = sim.Settlement;
            while ((st.ChurchSquare() == null || st.Plaza() == null || sim.State.population < TownSquare.GrownAt) && sim.State.month < 110 * 12L) Step();
            int extra = int.Parse(Environment.GetEnvironmentVariable("SQUARE_PROBE_EXTRA_YEARS") ?? "0"); // #861 step 3: a grown town's roads
            for (int m = 0; m < 24 + extra * 12; m++) Step();
            Assume.That(st.ChurchSquare() != null && st.Plaza() != null && sim.State.era == Era.Town, "a town with a church square and a plaza");
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.####", ci);
            (float x, float z)? statue = null;
            if (sim.State.statueFor >= 0 && sim.FindStatueSite(out float sx, out float sz, out _)) statue = (sx, sz);
            var sb = new StringBuilder("{\"seed\":" + seed + ",\"month\":" + sim.State.month + ",\"population\":" + sim.State.population + ",\"green\":[" + F(st.GreenX) + "," + F(st.GreenZ) + "]");
            sb.Append(",\"statue\":" + (statue.HasValue ? "[" + F(statue.Value.x) + "," + F(statue.Value.z) + "]" : "null"));
            var cells = new System.Collections.Generic.List<int>();
            TownSquare.GrownCells(st, sim.State.population, statue, cells);
            sb.Append(",\"grown\":[" + string.Join(",", cells) + "]");
            sb.Append(SquareOutlineJson(st, sim.State.population, statue, F));
            int t1 = 0, t2 = 0, t3 = 0, laid = 0;
            for (int c = 0; c < SiteMap.N; c++) { byte tt = st.Map.tier[c]; if (tt == 1) t1++; else if (tt == 2) t2++; else if (tt == 3) t3++; if (st.Map.Laid(c)) laid++; }
            sb.Append($",\"tiers\":[{t1},{t2},{t3},{laid}]");
            sb.Append(",\"lots\":[");
            bool first = true;
            foreach (var l in st.Standing())
            {
                if (!first) sb.Append(','); first = false;
                sb.Append($"{{\"kind\":\"{l.kind}\",\"x\":{F(l.x)},\"z\":{F(l.z)},\"w\":{F(l.w)},\"d\":{F(l.d)},\"yaw\":{F(l.yaw)},\"doorX\":{F(l.doorX)},\"doorZ\":{F(l.doorZ)},\"open\":{(l.open ? "true" : "false")}}}");
            }
            sb.Append("],\"paths\":[");
            first = true;
            foreach (var c in st.Paths())
            {
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"tier\":" + c.maxTier + ",\"pts\":[");
                for (int i = 0; i < c.Count; i++) sb.Append((i > 0 ? "," : "") + "[" + F(c.x[i]) + "," + F(c.z[i]) + "," + F(c.tier[i]) + "]");
                sb.Append("]}");
            }
            sb.Append("]");
            sb.Append(",\"centres\":["); // #861 step 2b: the town centres (nearby squares and the free ground between them as one paving)
            first = true;
            foreach (var ce in st.Centres)
            {
                if (!first) sb.Append(','); first = false;
                sb.Append($"{{\"squares\":[{string.Join(",", ce.squares)}],\"x0\":{F(ce.x0)},\"z0\":{F(ce.z0)},\"step\":{F(SquareCentre.Step)},\"nx\":{ce.nx},\"nz\":{ce.nz},\"free\":{F(ce.freeArea)},");
                sb.Append($"\"edge\":[{string.Join(",", Array.ConvertAll(ce.edge, v => F(v)))}],\"cells\":[{string.Join(",", ce.cells)}]}}");
            }
            sb.Append("]}");
            string dir = Environment.GetEnvironmentVariable("SQUARE_PROBE_DIR") ?? ".";
            string outPath = Path.Combine(dir, (Environment.GetEnvironmentVariable("SQUARE_PROBE_TAG") ?? "now") + "-" + seed + ".json");
            File.WriteAllText(outPath, sb.ToString());
            TestContext.Progress.WriteLine("wrote " + outPath + " month " + sim.State.month + " pop " + sim.State.population);
            var why = new StringBuilder();
            SquareCentres.Compute(st, sim.State.era, sim.State.population, new System.Collections.Generic.List<SquareCentre>(), why);
            TestContext.Progress.WriteLine("seed " + seed + " centres:\n" + why);
        }

        static string SquareOutlineJson(Settlement st, int population, (float x, float z)? statue, Func<float, string> F)
        {
            var r = TownSquare.Outline(st, population);
            var sb = new StringBuilder(",\"outline\":[");
            for (int k = 0; k < r.Length; k++) sb.Append((k > 0 ? "," : "") + F(r[k]));
            sb.Append("],\"square\":[");
            bool first = true;
            for (int c = 0; c < SiteMap.N; c++) if (st.Map.square[c]) { sb.Append((first ? "" : ",") + c); first = false; }
            return sb.Append(']').ToString();
        }
    }
}
