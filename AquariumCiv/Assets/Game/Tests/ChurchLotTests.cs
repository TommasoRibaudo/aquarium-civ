using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #923 (decisions.md 2026-12-07): the church's bigger lot and its look. A new church gets the bigger lot (about 0.52 x 0.76), or the
    /// old size where the bigger one finds no site (preset 101 seed 5); an old save's
    /// church keeps the lot it was placed on, through a save and a load; the church square still stands off the church's depth; the look
    /// follows the box's lean and era; the design fits every lot, old and new; the mourners' spot stands beside the graves, outside the lot,
    /// on ground the plan can reach.
    /// </summary>
    public class ChurchLotTests
    {
        static void Month(SimCore sim)
        {
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        static SimCore WithChurch(int seed, int preset)
        {
            var cfg = new SimConfig { terrainPreset = preset, settle = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            while (sim.Settlement.Church() == null && sim.State.month < 60 * 12L) Month(sim);
            return sim.Settlement.Church() == null ? null : sim;
        }

        [Test]
        public void TheLookFollowsTheLeanAndTheEra()
        {
            Assert.AreEqual(ChurchLook.AVillage, ChurchLooks.Of(HouseSet.A, Era.Village));
            Assert.AreEqual(ChurchLook.ATown, ChurchLooks.Of(HouseSet.A, Era.Town));
            Assert.AreEqual(ChurchLook.CVillage, ChurchLooks.Of(HouseSet.C, Era.Village));
            Assert.AreEqual(ChurchLook.CTown, ChurchLooks.Of(HouseSet.C, Era.Town));
            try
            {
                ChurchLooks.DebugOverride = (int)ChurchLook.CTown;
                Assert.AreEqual(ChurchLook.CTown, ChurchLooks.Of(HouseSet.A, Era.Village), "the cheat's look wins");
            }
            finally { ChurchLooks.DebugOverride = -1; }
        }

        static readonly (float w, float d)[] Lots =
        {
            (Encyclopedia.ChurchLotW0, Encyclopedia.ChurchLotD0), (Encyclopedia.ChurchLotW1, Encyclopedia.ChurchLotD1),
            (Encyclopedia.ChurchLotW0, Encyclopedia.ChurchLotD1), (Encyclopedia.ChurchLotW1, Encyclopedia.ChurchLotD0),
            (0.42f, 0.70f), (0.46f, 0.76f), (0.42f, 0.76f), (0.46f, 0.70f), // an old save's
        };

        [Test]
        public void EveryLookFitsEveryLot_AndItsSpotsStandOnIt()
        {
            foreach (ChurchLook look in System.Enum.GetValues(typeof(ChurchLook)))
                foreach (var (w, d) in Lots)
                {
                    ChurchLooks.Fit(w, d, out float k, out float sx);
                    string at = $"{look} on {w:0.00} x {d:0.00}";
                    Assert.LessOrEqual(ChurchLooks.DesignW * k * sx, w + 1e-4f, at + ": the design's width");
                    Assert.LessOrEqual(ChurchLooks.DesignD * k, d + 1e-4f, at + ": the design's depth");
                    Assert.That(sx, Is.InRange(1f, ChurchLooks.StretchMax), at);
                    var s = ChurchLooks.SpecOf(look);
                    Assert.That(-s.doorY * k, Is.InRange(0f, d / 2f), at + ": the door stands on the lot");
                    // the beats' door point (the lot's door, 0.07 out) moved back to the drawn door stays in front of it
                    float doorPoint = d / 2f + 0.07f - ChurchLooks.DoorBack(look, w, d);
                    Assert.Greater(doorPoint, -s.doorY * k + 0.03f, at + ": the beats stand in front of the door they see");
                    Assert.That(s.graves.Length / 2, Is.InRange(2, 4), "2-4 graves (owner)");
                    for (int i = 0; i < s.graves.Length; i += 2)
                    {
                        Assert.LessOrEqual(System.Math.Abs(s.graves[i] * k * sx), w / 2f - 0.01f, at + $": grave {i / 2} on the lot");
                        Assert.LessOrEqual(System.Math.Abs(s.graves[i + 1] * k), d / 2f - 0.01f, at + $": grave {i / 2} on the lot");
                    }
                    ChurchLooks.MournLocal(look, w, d, out float mx, out float mz);
                    ChurchLooks.GravesLocal(look, w, d, out float gx, out float gz);
                    bool outside = System.Math.Abs(mx) > w / 2f + 0.01f || System.Math.Abs(mz) > d / 2f + 0.01f;
                    Assert.IsTrue(outside, at + ": the mourners stand off the lot");
                    Assert.Less((float)System.Math.Sqrt((mx - gx) * (mx - gx) + (mz - gz) * (mz - gz)), 0.2f, at + ": beside the graves");
                }
        }

        [Category("Slow")]
        [Test]
        public void ANewChurchGetsTheBiggerLot_OrTheOldOneWhereItFindsNoSite_AndItsSquareStandsOffItsDepth()
        {
            int churches = 0, bigLots = 0;
            foreach (var (seed, preset) in new[] { (7, 0), (11, 1) })
            {
                var sim = WithChurch(seed, preset);
                if (sim == null) continue;
                churches++;
                var st = sim.Settlement;
                var church = st.Church();
                // the bigger lot, or (no site for it) the old lot's size
                bool big = church.w >= Encyclopedia.ChurchLotW0 - 1e-3f && church.w <= Encyclopedia.ChurchLotW1 + 1e-3f && church.d >= Encyclopedia.ChurchLotD0 - 1e-3f && church.d <= Encyclopedia.ChurchLotD1 + 1e-3f;
                bool old = church.w >= Encyclopedia.ChurchLotOldW0 - 1e-3f && church.w <= Encyclopedia.ChurchLotOldW1 + 1e-3f && church.d >= Encyclopedia.ChurchLotOldD0 - 1e-3f && church.d <= Encyclopedia.ChurchLotOldD1 + 1e-3f;
                Assert.IsTrue(big || old, $"seed {seed}: {church.w:0.00} x {church.d:0.00}");
                if (big) bigLots++;
                var sq = st.ChurchSquare();
                if (sq == null) continue;
                church.Front(out float fx, out float fz);
                float back = (sq.x - church.x) * fx + (sq.z - church.z) * fz - sq.d / 2f;
                Assert.AreEqual(church.d / 2f + Placer.ChurchSquareGap, back, 0.01f, $"seed {seed}: the square's back edge is the church's front");
                Assert.AreEqual(0, SettleChecks.Check(st, sim.State.buildings).overlaps, "no lot overlaps another");
                // the mourners' spot: off the church, on dry ground the box's paths reach
                var pos = new SettlePlacePositions(sim);
                Assert.IsTrue(pos.TryGetPosition(Place.Land(PlaceKind.Remembering, 1), out float mx, out float mz));
                Assert.Greater(SiteMap.RectGap(church.x, church.z, church.yaw, church.w, church.d, mx, mz, 0f, 0.001f, 0.001f), 0.02f, $"seed {seed}: off the church");
                int c = SiteMap.CellAt(mx, mz);
                Assert.IsFalse(st.Map.Water(c), $"seed {seed}: not in water");
                Assert.IsTrue(pos.TryGetPosition(Place.Land(PlaceKind.Remembering, 2), out float cx, out float cz));
                Assert.AreEqual(church.x, cx, 1e-4f); Assert.AreEqual(church.z, cz, 1e-4f);
            }
            Assert.Greater(churches, 0, "a run built its church");
            Assert.Greater(bigLots, 0, "a run's church got the bigger lot");
        }

        [Category("Slow")]
        [Test]
        public void AnOldSavesChurchKeepsItsLot()
        {
            var sim = WithChurch(7, 0);
            Assume.That(sim, Is.Not.Null);
            var church = sim.Settlement.Church();
            // a church placed before #923: the old lot's size (0.42-0.46 x 0.70-0.76) on the same spot
            church.w = 0.44f; church.d = 0.72f;
            float x = church.x, z = church.z, yaw = church.yaw;
            int id = church.id;
            var json = JsonUtility.ToJson(sim.State);
            var loaded = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(json));
            var again = loaded.Settlement.Church();
            Assert.IsNotNull(again);
            Assert.AreEqual(id, again.id);
            Assert.AreEqual(0.44f, again.w, 1e-5f, "the width it was placed with");
            Assert.AreEqual(0.72f, again.d, 1e-5f, "the depth it was placed with");
            Assert.AreEqual(x, again.x, 1e-5f); Assert.AreEqual(z, again.z, 1e-5f); Assert.AreEqual(yaw, again.yaw, 1e-5f);
            for (int m = 0; m < 24; m++) Month(loaded);
            again = loaded.Settlement.Church();
            Assert.AreEqual(0.44f, again.w, 1e-5f, "still, two years on");
            Assert.AreEqual(0.72f, again.d, 1e-5f, "still, two years on");
            Assert.AreEqual(1, loaded.Settlement.Lots.Count(l => l.kind == LotKind.Church && !l.retired), "no second church");
        }
    }
}
