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

        /// <summary>#919: the first well stands at a fixed spot off the green without claiming cells, often after the first homes, and a home
        /// lot used to reach right up to it (its roof, 0.3 u across, ran into the house's; on seed 21 the ring stood inside a house). The
        /// placers now keep that spot clear (Settlement.OnFirstWellSpot, SettleTests.NoLotIsLaidOnTheFirstWellsSpot), so no new game draws a
        /// well without its roof: <see cref="SimLayout.WellUnroofed"/> is only the fallback for an old save whose lot already stands there
        /// (lots never move). Thirty seeds, at the end of the village and three years into the town.</summary>
        [Test]
        [Category("Slow")]
        public void NoNewGameDrawsAWellWithoutItsRoof()
        {
            int wells = 0, looks = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                long townAt = -1;
                for (int m = 0; m < 12 * 110; m++)
                {
                    sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady)
                    {
                        if (sim.State.era == Era.Village) { wells += Check(sim, seed, "village"); looks++; }
                        sim.AdvanceEra();
                        if (sim.State.era == Era.Town) townAt = sim.State.month;
                    }
                    if (townAt >= 0 && sim.State.month >= townAt + 36) { wells += Check(sim, seed, "town"); looks++; break; }
                }
            }
            Debug.Log($"[919] {wells} wells in {looks} looks, every one roofed");
            Assert.Greater(looks, 30, "most seeds grow a village and a town");
            Assert.GreaterOrEqual(wells, looks, "every look has at least its first well");
        }

        static int Check(SimCore sim, int seed, string when)
        {
            var L = new BoxLayout();
            SimLayout.Fill(L, sim);
            int wells = 0;
            foreach (var p in L.pieces)
            {
                if (p.kind != PieceKind.Well) continue;
                wells++;
                Assert.AreNotEqual(SimLayout.WellUnroofed, p.variant, $"seed {seed} {when}: a well at ({p.x:0.00},{p.z:0.00}) drawn without its roof");
                foreach (var l in sim.Settlement.Lots)
                    if (!l.retired && Encyclopedia.IsHome(l.kind))
                        Assert.GreaterOrEqual(SiteMap.RectGap(p.x, p.z, p.yaw, SimLayout.WellRoofSpan, SimLayout.WellRoofSpan, l.x, l.z, l.yaw, l.w, l.d), 0.01f,
                            $"seed {seed} {when}: the well's roof over home lot {l.id}");
            }
            return wells;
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
