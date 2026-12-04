using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #919: the house looks (#894 set A, #895 set C) stay inside the footprint SimLayout gives them, for every lot size the layout
    /// produces: a home on a hut, square-home or cottage lot (whole, or <see cref="SimLayout.SmallHomeW"/> x <see cref="SimLayout.SmallHomeD"/>
    /// of it), a tavern on a tavern lot. A piece past its lot runs into the neighbour's (set A's woodpile, hurdle, lean-to and barrel stood
    /// up to 0.056 u past the side). Only the taverns' hanging sign and ale stake may reach over the street in front, above head height.
    /// The same sweep runs offline: <c>Tools/HouseBench</c> <c>fit</c>.
    /// </summary>
    public class HouseLookFitTests
    {
        /// <summary>A chimney stone's wobble, a jittered vertex.</summary>
        const float Margin = 0.004f;
        /// <summary>A tavern's sign or ale stake over the street: this far past the front, only above <see cref="SignAbove"/>.</summary>
        const float SignOverStreet = 0.075f, SignAbove = 0.15f;

        static IEnumerable<(float w, float d)> Corners(LotKind k, float fw, float fd)
        {
            var s = Encyclopedia.Of(k);
            foreach (float w in new[] { s.wMin, s.wMax })
                foreach (float d in new[] { s.dMin, s.dMax })
                    yield return (w * fw, d * fd);
        }

        static IEnumerable<(float w, float d)> HomeLots()
        {
            foreach (var k in new[] { LotKind.Hut, LotKind.Cottage, LotKind.SquareHome })
            {
                foreach (var c in Corners(k, 1f, 1f)) yield return c;
                foreach (var c in Corners(k, SimLayout.SmallHomeW, SimLayout.SmallHomeD)) yield return c;
            }
        }

        [Test]
        public void EveryHouseLookStaysInsideItsLot()
        {
            var fails = new List<string>();
            int drawn = 0;
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
                foreach (var era in new[] { Era.Village, Era.Town })
                    for (int look = 0; look <= 2; look++)
                    {
                        bool tavern = look == 2;
                        foreach (var (w, d) in tavern ? Corners(LotKind.Tavern, 1f, 1f) : HomeLots())
                        {
                            var mb = new MeshBuilder();
                            Pieces.DrawHouseLook(mb, set, era, tavern ? 0 : look, tavern, w, d, 11);
                            drawn++;
                            float worst = 0f; Vector3 at = default;
                            foreach (var v in mb.verts)
                            {
                                if (v.y < 0.001f) continue; // the footing under the ground (it shows only on a slope)
                                float side = Mathf.Max(-w / 2f - v.x, v.x - w / 2f), back = v.z - d / 2f, front = -d / 2f - v.z;
                                if (tavern && v.y > SignAbove && front <= SignOverStreet) front = 0f;
                                float past = Mathf.Max(side, Mathf.Max(back, front));
                                if (past > worst) { worst = past; at = v; }
                            }
                            if (worst > Margin)
                                fails.Add($"set {set} {era} {(tavern ? "tavern" : "look " + look)} on {w:0.000} x {d:0.000}: {worst:0.000} u past the lot at {at}");
                        }
                    }
            Assert.Greater(drawn, 100);
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#919: the first well stands at a fixed spot off the green without claiming cells, often after the first homes, so a home
        /// lot can reach right up to it. Its roof (0.3 u across, 0.37 high) ran into the house's: where a home lot comes under it, the well
        /// is drawn without its roof. In a grown village every roofed well keeps its roof clear of every home lot.</summary>
        [Test]
        public void AWellByAHome_IsDrawnWithoutItsRoof()
        {
            int unroofed = 0, wells = 0;
            foreach (int seed in new[] { 3, 7, 12, 13, 21 })
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                for (int m = 0; m < 12 * 60; m++) // a whole village: up to the town's moment, not past it
                {
                    sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady) { if (sim.State.era == Era.Camp) sim.AdvanceEra(); else break; }
                }
                if (sim.State.era != Era.Village) continue;
                var L = new BoxLayout();
                SimLayout.Fill(L, sim);
                foreach (var p in L.pieces)
                {
                    if (p.kind != PieceKind.Well) continue;
                    wells++;
                    if (p.variant == SimLayout.WellUnroofed) { unroofed++; continue; }
                    foreach (var l in sim.Settlement.Lots)
                        if (!l.retired && Encyclopedia.IsHome(l.kind))
                            Assert.GreaterOrEqual(SiteMap.RectGap(p.x, p.z, p.yaw, SimLayout.WellRoofSpan, SimLayout.WellRoofSpan, l.x, l.z, l.yaw, l.w, l.d), 0.01f,
                                $"seed {seed}: a roofed well over home lot {l.id}");
                }
            }
            Debug.Log($"[919] {wells} village wells, {unroofed} drawn without their roof");
            Assert.Greater(wells, 2, "most seeds grow a village with its well");
        }

        /// <summary>#919: the town workshop's house (Pieces.House on 0.48 of a workshop lot, two storeys, about 0.2 u wide) had a roof half as
        /// wide again as its walls (0.065 u eaves past each gable and a 0.025 u jetty, sized for a home). The roof now keeps a normal eave.</summary>
        [Test]
        public void ANarrowHouseKeepsANormalEave()
        {
            foreach (float w in new[] { 0.19f, 0.21f, 0.28f })
            {
                var mb = new MeshBuilder();
                Pieces.House(mb, Vector3.zero, w, 0.28f, 0.2f, 0.2f, Palette.Plaster, Palette.Terracotta, false, true, 2, 0.3f);
                float lo = 99f, hi = -99f;
                foreach (var v in mb.verts) { lo = Mathf.Min(lo, v.x); hi = Mathf.Max(hi, v.x); }
                Assert.LessOrEqual(hi - lo, w * 1.45f, $"a {w:0.00} u house: its roof {hi - lo:0.000} u across");
            }
            var home = new MeshBuilder(); // a home-sized house keeps its 0.065 u eaves
            Pieces.House(home, Vector3.zero, 0.56f, 0.3f, 0.2f, 0.2f, Palette.Plaster, Palette.Terracotta, false, true, 1, 0.3f);
            float l = 99f, h = -99f;
            foreach (var v in home.verts) { l = Mathf.Min(l, v.x); h = Mathf.Max(h, v.x); }
            Assert.AreEqual(0.56f + 2f * 0.065f, h - l, 0.002f);
        }
    }
}
