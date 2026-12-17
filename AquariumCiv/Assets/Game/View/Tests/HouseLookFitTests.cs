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
        /// <summary>Tester 2026-12-04: what reaches past the front by more than <see cref="SignThin"/> (a roof eave's jitter is less) must be a
        /// thin sign or bracket: all of it within <see cref="SignWidth"/> across (set A's town sign is 0.014 wide, the ale stakes 0.03).</summary>
        const float SignThin = 0.01f, SignWidth = 0.05f;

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
                            float signLo = 99f, signHi = -99f;
                            foreach (var v in mb.verts)
                            {
                                if (v.y < 0.001f) continue; // the footing under the ground (it shows only on a slope)
                                float side = Mathf.Max(-w / 2f - v.x, v.x - w / 2f), back = v.z - d / 2f, front = -d / 2f - v.z;
                                if (tavern && v.y > SignAbove && front <= SignOverStreet)
                                {
                                    if (front > SignThin) { signLo = Mathf.Min(signLo, v.x); signHi = Mathf.Max(signHi, v.x); }
                                    front = 0f;
                                }
                                float past = Mathf.Max(side, Mathf.Max(back, front));
                                if (past > worst) { worst = past; at = v; }
                            }
                            string what = $"set {set} {era} {(tavern ? "tavern" : "look " + look)} on {w:0.000} x {d:0.000}";
                            if (worst > Margin) fails.Add($"{what}: {worst:0.000} u past the lot at {at}");
                            // tester 2026-12-04: over the street only a high, thin sign or bracket (no steps, bench, barrels, posts or lanterns)
                            if (signHi - signLo > SignWidth) fails.Add($"{what}: {signHi - signLo:0.000} u across reaches over the street (x {signLo:0.000} to {signHi:0.000}): only a thin sign may");
                        }
                    }
            Assert.Greater(drawn, 100);
            Assert.IsEmpty(fails, string.Join("\n", fails));
            // and the sign never reaches a neighbour: no other building's lot comes nearer a lot than Placer.Gap (a square, the only
            // nearer neighbour, is paving)
            Assert.Less(SignOverStreet, Placer.Gap, "a sign over the street stops short of the next lot");
        }

        static IEnumerable<(HouseSet set, Era era, int look, bool tavern)> EveryLook()
        {
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
                foreach (var era in new[] { Era.Village, Era.Town })
                    for (int look = 0; look <= 2; look++) yield return (set, era, look == 2 ? 0 : look, look == 2);
        }

        /// <summary>#896: a window face (a lamp that is dark by day: <see cref="MeshBuilder.DayDark"/>).</summary>
        static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;

        /// <summary>Owner 2026-12-06: every look of both sets (village and town, first and second look, taverns) has one small window on
        /// its back wall (the back faces away from the door, the lot's +z), dark by day and lit at night like the fronts.</summary>
        [Test]
        public void EveryLookHasAWindowOnItsBackWall()
        {
            var fails = new List<string>();
            foreach (var (set, era, look, tavern) in EveryLook())
                foreach (var (w, d) in tavern ? new[] { (0.48f, 0.40f), (0.52f, 0.44f) } : new[] { (0.41f, 0.46f), (0.31f, 0.36f) })
                {
                    var mb = new MeshBuilder();
                    Pieces.DrawHouseLook(mb, set, era, look, tavern, w, d, 11);
                    int back = 0;
                    for (int i = 0; i < mb.VertexCount; i++)
                        if (IsWindow(mb, i) && mb.normals[i].z > 0.9f && mb.verts[i].z > d * 0.25f) back++;
                    if (back < 4) fails.Add($"set {set} {era} {(tavern ? "tavern" : "look " + look)} on {w:0.00} x {d:0.00}: no window on the back wall");
                }
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>Owner 2026-12-11 (feedback#141): only real windows light up at night. No look of either set has a lit vent, louvre or
        /// smoke hole on its roof or high in a gable end: nothing lit on a gable end in the top 35 % of the house, and nothing lit at all
        /// on the ridge line in its top 15 %. A dormer's window on the front slope is a real window.</summary>
        /// <summary>#1028 (feedback#139): every gable end finds its roof and is drawn up its underside. An end left waiting is never drawn
        /// (a hole); before the fix a plain triangle left the roof lift open, a slit you saw through. HouseBench draws the other buildings.</summary>
        [Test]
        public void EveryGableEndMeetsItsRoof()
        {
            int before = Pieces.GableEndsWaiting;
            foreach (var (set, era, look, tavern) in EveryLook())
                Pieces.DrawHouseLook(new MeshBuilder(), set, era, look, tavern, 0.45f, 0.44f, 11);
            Assert.AreEqual(before, Pieces.GableEndsWaiting, "gable ends drawn with no roof to meet");
        }

        [Test]
        public void NoLookHasALightOnItsRoof()
        {
            var fails = new List<string>();
            foreach (var (set, era, look, tavern) in EveryLook())
            {
                var mb = new MeshBuilder();
                Pieces.DrawHouseLook(mb, set, era, look, tavern, 0.45f, 0.44f, 11);
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < mb.VertexCount; i++) { lo = Mathf.Min(lo, mb.verts[i].y); hi = Mathf.Max(hi, mb.verts[i].y); }
                float h = hi - lo;
                int bad = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    if (!IsWindow(mb, i)) continue;
                    float t = (mb.verts[i].y - lo) / h;
                    bool onAGableEnd = Mathf.Abs(mb.normals[i].x) > 0.9f && Mathf.Abs(mb.verts[i].x) > 0.12f; // not a dormer pane's edge
                    bool onTheRidge = t > 0.85f && Mathf.Abs(mb.verts[i].z) < 0.06f; // the ridge runs along x over z = 0 (a dormer sits forward)
                    if (onTheRidge || (t > 0.65f && onAGableEnd)) bad++;
                }
                if (bad > 0) fails.Add($"set {set} {era} {(tavern ? "tavern" : "look " + look)}: {bad} lit vertices on the roof or high in a gable");
            }
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#896 (decisions 2026-12-04, "dark by day, lit at night") for every look of both sets, the back windows and gable vents
        /// included: a window face has no daytime glow and a dark day colour (set A's horn pane is the one pale pane, as approved).</summary>
        [Test]
        public void EveryLooksWindowsAreDarkByDay()
        {
            var horn = Pieces.HornPane.linear;
            foreach (var (set, era, look, tavern) in EveryLook())
            {
                var mb = new MeshBuilder();
                Pieces.DrawHouseLook(mb, set, era, look, tavern, 0.45f, 0.44f, 11);
                int windows = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    if (!(mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) || mb.uvs[i].y > 0f) continue; // not a lamp, or a lantern's glow
                    windows++;
                    Assert.AreEqual(MeshBuilder.DayDark, mb.uvs[i].y, 1e-5f, $"set {set} {era} look {look} tavern {tavern}: a window has no daytime glow");
                    var c = mb.colors[i];
                    if (Mathf.Abs(c.g / c.r - horn.g / horn.r) < 0.05f && Mathf.Abs(c.b / c.r - horn.b / horn.r) < 0.05f && c.r > horn.r * 0.85f) continue;
                    Assert.Less(c.grayscale, 0.32f, $"set {set} {era} look {look} tavern {tavern}: dark by day at {mb.verts[i]}");
                }
                Assert.Greater(windows, 0, $"set {set} {era} look {look} tavern {tavern}: windows are lamps");
            }
        }

        /// <summary>Tester 2026-12-04 (seed 6567): a town stall stood in a home's roof. The stall's stock behind its counter reached 0.245 u back,
        /// 0.135 past the counter's footprint (<see cref="SimLayout.StallW"/> x <see cref="SimLayout.StallD"/>, the room the plaza plans with),
        /// out of the plaza and into the house beside it. Its whole stall stays inside the footprint now (the level crates StallProps sets out
        /// in front reach <see cref="SimLayout.StallFrontReach"/>, into the plaza). #922: for all four designs, the goods at the fullest.</summary>
        [Test]
        public void AMarketStallStaysInsideItsFootprint()
        {
            foreach (StallDesign design in System.Enum.GetValues(typeof(StallDesign)))
            {
                var mb = new MeshBuilder();
                Pieces.DrawStall(mb, design, 22167);
                Pieces.StallGoods(mb, 3, 3, 3);
                foreach (var v in mb.verts)
                {
                    Assert.LessOrEqual(Mathf.Abs(v.x), SimLayout.StallW / 2f + Margin, $"{design}: the stall's side at {v}");
                    Assert.LessOrEqual(v.z, SimLayout.StallD / 2f + Margin, $"{design}: the stall's back at {v}");
                    Assert.GreaterOrEqual(v.z, -SimLayout.StallFrontReach - Margin, $"{design}: the stall's front at {v}");
                }
            }
        }

        /// <summary>Tester 2026-12-04: no town stall (the plaza's, or the green rim's when no plaza fits) stands in a lot, and no tavern's
        /// sign reaches over another lot: thirty seeds, every third year of the town's first 25.</summary>
        [Test]
        [Category("Slow")]
        public void NoStallStandsInAHouseAndNoSignOverANeighbour()
        {
            int stalls = 0, looks = 0, signs = 0;
            float depth = SimLayout.StallD / 2f + SimLayout.StallFrontReach, mid = (SimLayout.StallD / 2f - SimLayout.StallFrontReach) / 2f;
            for (int seed = 1; seed <= 30; seed++)
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                long townAt = -1;
                for (int m = 0; m < 12 * 140; m++)
                {
                    sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady) { sim.AdvanceEra(); if (sim.State.era == Era.Town) townAt = sim.State.month; }
                    if (townAt < 0 || (sim.State.month - townAt) % 36 != 0) continue;
                    if (sim.State.month > townAt + 25 * 12) break;
                    var L = new BoxLayout();
                    SimLayout.Fill(L, sim);
                    looks++;
                    var lots = sim.Settlement.Lots;
                    foreach (var p in L.pieces)
                    {
                        if (p.kind != PieceKind.Stall || p.era < Era.Town) continue;
                        stalls++;
                        float r = p.yaw * Mathf.Deg2Rad, cx = p.x + mid * Mathf.Sin(r), cz = p.z + mid * Mathf.Cos(r);
                        foreach (var l in lots)
                            if (!l.retired && !l.open && l.kind != LotKind.Plaza && l.kind != LotKind.ChurchSquare)
                                Assert.GreaterOrEqual(SiteMap.RectGap(cx, cz, p.yaw, SimLayout.StallW, depth, l.x, l.z, l.yaw, l.w, l.d), 0f,
                                    $"seed {seed} town year {(sim.State.month - townAt) / 12}: the stall at ({p.x:0.00},{p.z:0.00}) in {l.kind} lot {l.id}");
                    }
                    foreach (var tv in lots)
                    {
                        if (tv.retired || tv.kind != LotKind.Tavern) continue;
                        signs++;
                        tv.Front(out float fx, out float fz);
                        float sx = tv.x + fx * (tv.d / 2f + SignOverStreet / 2f), sz = tv.z + fz * (tv.d / 2f + SignOverStreet / 2f);
                        foreach (var l in lots)
                            if (l != tv && !l.retired && !l.open && l.kind != LotKind.Plaza && l.kind != LotKind.ChurchSquare)
                                Assert.GreaterOrEqual(SiteMap.RectGap(sx, sz, tv.yaw, 0.1f, SignOverStreet, l.x, l.z, l.yaw, l.w, l.d), 0f,
                                    $"seed {seed}: tavern {tv.id}'s sign over {l.kind} lot {l.id}");
                    }
                }
            }
            Debug.Log($"[tester 12-04] {stalls} stalls and {signs} tavern signs in {looks} town layouts, none in a lot");
            Assert.Greater(looks, 100, "most seeds grow a town");
            Assert.Greater(stalls, 100, "towns have stalls");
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
