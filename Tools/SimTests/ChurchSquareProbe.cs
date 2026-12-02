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
    }
}
