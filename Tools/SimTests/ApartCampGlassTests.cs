using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#960 (feedback: in a town at year 95, part of the outsiders' camp stood past the back glass): every piece of a camp of
    /// the people who live apart (fire, shelter, woodpile, pile of logs, the cutter's logs, a shore family's hut and rack) and the gift
    /// tower keep <see cref="ApartSpots.PieceGlass"/> (the lots' glass margin) from the glass rim. The cause: once the town filled the box
    /// no spot had a full clearing, so the camp stayed on its home spot, 0.35 from the back glass, with its shelter and logs over the rim.</summary>
    public class ApartCampGlassTests
    {
        static readonly string[] Kinds = { ApartKind.WoodsCamp, ApartKind.MeadowCamp, ApartKind.PondCamp, ApartKind.ShoreHut };

        static void AssertInside(ApartSpots.CampLayout lay, string what)
        {
            foreach (var p in ApartSpots.Pieces(lay))
            {
                float gap = ApartSpots.GlassGap(lay, p);
                Assert.GreaterOrEqual(gap, ApartSpots.PieceGlass - 1e-4f, $"{what}: the {p.name} at ({p.x:0.00},{p.z:0.00}) is {gap:0.00} from the glass");
            }
        }

        /// <summary>Fast: a camp at any spot the placer may give (GlassMargin in from the glass, corners too), facing any way, fits inside.</summary>
        [Test]
        public void ALayoutAtTheMarginFitsInsideTheGlassFacingAnyWay()
        {
            float m = ApartSpots.GlassMargin;
            var spots = new List<(float x, float z)>();
            foreach (float x in new[] { -Terrain.HX + m, 0f, Terrain.HX - m })
                foreach (float z in new[] { Terrain.ZMin + m, Terrain.CZ, Terrain.ZMax - m })
                    spots.Add((x, z));
            int n = 0;
            foreach (var kind in Kinds)
                foreach (var (x, z) in spots)
                    for (int a = 0; a < 16; a++)
                    {
                        float r = a * (float)Math.PI / 8f;
                        var lay = ApartSpots.Layout(kind, x, z, (float)Math.Cos(r), (float)Math.Sin(r));
                        AssertInside(lay, $"{kind} at ({x:0.00},{z:0.00}) facing {a * 22.5f}");
                        n++;
                    }
            Assert.AreEqual(Kinds.Length * spots.Count * 16, n);
        }

        /// <summary>Fast: nowhere clear (every cell taken), the camp is still drawn GlassMargin in from the glass, not on its home spot by it.</summary>
        [Test]
        public void ACampWithNowhereClearIsPulledInFromTheGlass()
        {
            var sim = new SimCore(new SimConfig { settle = true }, SimCore.NewWorld(7, new SimConfig { settle = true }));
            var map = sim.Settlement.Map;
            Assume.That(map, Is.Not.Null);
            for (int c = 0; c < SiteMap.N; c++) map.flags[c] |= SiteMap.FRock; // a box of this test's own: every cell taken
            float hx = Terrain.HX - 0.35f, hz = Terrain.ZMax - 0.35f; // a home spot hard against the back corner (ApartSpot keeps only 3 cells)
            var at = ApartSpots.FreeSpot(map, hx, hz, out bool moved);
            Assert.IsTrue(moved, "pulled off its home spot");
            Assert.IsTrue(Terrain.InBox(at.x, at.z, ApartSpots.GlassMargin - 1e-4f), $"({at.x:0.00},{at.z:0.00}) keeps the glass margin");
        }

        /// <summary>Several seeds into the town era (30 years of it): the camps of every kind, as the view places them (#863 the others
        /// kept clear), and the gift tower, keep every piece inside the glass margin, every year.</summary>
        [Test, Category("Slow")]
        public void NoCampPieceCrossesTheGlassIntoTheTownEra()
        {
            int townChecks = 0, pushed = 0;
            foreach (int seed in new[] { 1, 5, 7, 9 })
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                long townAt = -1; bool made = false;
                for (int m = 0; m < 12 * 160; m++)
                {
                    sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady) { sim.AdvanceEra(); if (sim.State.era == Era.Town && townAt < 0) townAt = sim.State.month; }
                    if (!made && sim.State.month > 24 && sim.Settlement?.Map != null) { made = true; foreach (var k in Kinds) sim.DebugSettlersArrive(k); }
                    if (!made || sim.State.month % 12 != 0) continue;
                    var others = new List<(float x, float z)>();
                    foreach (var g in sim.State.apartGroups)
                    {
                        var at = sim.ApartCampSpot(g.x, g.z, g.kind, out bool moved, others);
                        others.Add(at);
                        string what = $"seed {seed} year {sim.State.month / 12} {sim.State.era} {g.kind} (home {g.x:0.00},{g.z:0.00})";
                        AssertInside(sim.ApartLayout(at.x, at.z, g.kind), what);
                        if (g.tower)
                            Assert.IsTrue(Terrain.InBox(g.towerX, g.towerZ, SimCore.TowerGlass - 1e-4f), $"{what}: the tower at ({g.towerX:0.00},{g.towerZ:0.00})");
                        if (sim.State.era == Era.Town) { townChecks++; if (moved) pushed++; }
                    }
                    if (townAt >= 0 && sim.State.month > townAt + 30 * 12) break;
                }
                Assert.GreaterOrEqual(townAt, 0, $"seed {seed} reaches the town era");
            }
            TestContext.Progress.WriteLine($"#960: {townChecks} town-era camp checks, {pushed} with the camp off its home spot");
            Assert.Greater(townChecks, 0);
            Assert.Greater(pushed, 0, "some camps were pushed off their home spots (the case the feedback hit)");
        }
    }
}
