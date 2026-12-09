using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Tests
{
    /// <summary>#685 (research 33, option A): the creeping vine (#314) is folded into the forest's edge. The mess is the glass and the
    /// weeds again, and a box saved with a vine loads cleanly (JsonUtility drops the unknown "vine" key). Pure sim.</summary>
    public class VineFoldTests
    {
        static SimCore World(int seed = 7, bool settle = false)
        {
            var cfg = settle ? new SimConfig { ecology = true, settle = true, buildingSlots = 20 } : new SimConfig { ecology = true };
            return new SimCore(cfg, SimCore.NewWorld(seed, cfg));
        }

        [Test]
        public void MessLevel_IsTheGlassTwoThirds_AndTheWeedsOneThird()
        {
            var sim = World();
            Assert.IsTrue(sim.EcologyOn);
            foreach (float g in new[] { 0f, 0.3f, 1f })
                foreach (float o in new[] { 0f, 0.5f, 1f })
                {
                    sim.State.grime = g; sim.State.overgrowth = o;
                    Assert.AreEqual(g * 2f / 3f + o / 3f, sim.MessLevel, 1e-5f, $"grime {g} weeds {o}");
                }
        }

        [Test]
        public void AnOldSaveWithAVine_Loads_AndPlaysOn()
        {
            var sim = World(7, settle: true);
            for (int m = 0; m < 12; m++) sim.Step();
            string json = JsonUtility.ToJson(sim.State);
            const string Eco = "\"eco\":{";
            int at = json.IndexOf(Eco, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, "the save has the land");
            string old = json.Insert(at + Eco.Length, "\"vine\":[120,121,122,187],");
            StringAssert.Contains("\"vine\":[", old);

            var back = JsonUtility.FromJson<SimState>(old);
            Assert.IsNotNull(back?.eco, "the old save loads");
            Assert.AreEqual(json, JsonUtility.ToJson(back), "the vine is dropped; everything else is as saved");
            StringAssert.DoesNotContain("\"vine\"", JsonUtility.ToJson(back));

            var again = new SimCore(sim.Config, back);
            long month0 = again.State.month;
            for (int m = 0; m < 12; m++) again.Step();
            Assert.AreEqual(month0 + 12L, again.State.month, "a year on from the old save");
            Assert.That(again.MessLevel, Is.InRange(0f, 1f));
        }
    }
}
