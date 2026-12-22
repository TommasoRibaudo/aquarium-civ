using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>The town-era kit (#34): every town lot kind has a town piece within the vertex budget, the town's own
    /// looks differ from the village's, the square gets stalls, and paths can be cobbled (#90's hook).</summary>
    public class TownKitTests
    {
        static MeshBuilder Draw(PieceKind k, Era e, int seed = 3, int variant = 0, float w = 0.5f, float d = 0.45f)
        {
            var mb = new MeshBuilder();
            Pieces.Draw(mb, new PieceData { kind = k, era = e, w = w, d = d, seed = seed, variant = variant }, q => q);
            return mb;
        }

        /// <summary>#861 step 3 (decisions.md 2026-12-02, owner): in a grown town every road-tier run is drawn paved (a ribbon in the squares'
        /// stone), and nothing else is; the same roads outside the town era stay earth. The ribbons cover the roads, lie under the squares,
        /// and stay cheap (the time-lapse scrub's step budget).</summary>
        [Test]
        public void ATownsRoads_ArePavedRibbons_AndNoRoadOutsideTheTown()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(20261029, cfg));
            SimLayoutSource.Skip(sim, 200f, true);
            Assert.AreEqual(Era.Town, sim.State.era, "200 years in: a town");
            var L = new BoxLayout();
            SimLayout.Fill(L, sim);
            var roads = L.paths.Where(p => p.tier == PathTier.Road).ToList();
            Assert.Greater(roads.Count, 0, "a grown town has roads");
            Assert.IsTrue(L.townPaving, "the town paves");
            Assert.IsTrue(roads.All(p => p.paved), "every road-tier run is drawn paved");
            Assert.IsFalse(L.paths.Any(p => p.paved && p.tier != PathTier.Road), "trails and paths stay earth");

            var ribbons = PavedRoads.Ribbons(L.paths, L.pavings);
            Assert.Greater(ribbons.Count, 0);
            foreach (var p in roads)
                foreach (var q in p.points)
                    Assert.IsTrue(ribbons.Any(r => r.Dist(q) < r.hw), $"the road's point {q} lies on a ribbon (its bends rounded)");
            Assert.IsTrue(ribbons.All(r => r.lift < 0f), "the roads lie a hair under the squares (they meet the squares' stones, no doubled kerb)");
            float Ground(float x, float z) => 1f + 0.1f * x + 0.03f * Mathf.Sin(7f * z);
            var mb = new MeshBuilder();
            int tris = 0;
            float length = 0f;
            foreach (var r in ribbons) { tris += PavedRoads.Build(mb, r, Ground, Color.grey, Color.black, Color.white); length += r.Length; }
            Debug.Log($"[#861 step 3] town roads: {roads.Count} runs, {ribbons.Count} ribbons, {length:0.0} u, {tris} triangles");
            Assert.Less(tris, 160f * length + 200f, "cheap: about 13 triangles per 0.1 u of road");
            Assert.Less(tris, 9000, "a grown town's roads stay within a few thousand triangles");
            Assert.Greater(mb.lamps.Count(l => l.x > MeshBuilder.PaveFlag * 0.5f), 0, "the roads' stones are painted by the shader (stone-grid UVs)");

            // #861 tweak: clipped round the buildings' lots, with no stub left under one
            bool InLot(PieceData p, Vector2 q, float pad)
            {
                float a = p.yaw * Mathf.Deg2Rad;
                var d = q - p.Pos;
                return Mathf.Abs(Vector2.Dot(d, new Vector2(Mathf.Cos(a), -Mathf.Sin(a)))) < p.w * 0.5f - pad
                    && Mathf.Abs(Vector2.Dot(d, new Vector2(Mathf.Sin(a), Mathf.Cos(a)))) < p.d * 0.5f - pad;
            }
            var homes = L.pieces.Where(p => p.kind == PieceKind.Home).ToList();
            var clipped = PavedRoads.Ribbons(L.paths, L.pavings, null, q => homes.Any(p => InLot(p, q, 0.03f)));
            foreach (var r in clipped)
                foreach (var q in r.p)
                    Assert.IsFalse(homes.Any(p => InLot(p, q, 0.035f)), $"no paved road under a house ({q})");

            // the same town's roads, the settlement's era set back: earth, none paved
            sim.State.era = Era.Village;
            try
            {
                var V = new BoxLayout();
                SimLayout.Fill(V, sim);
                Assert.Greater(V.paths.Count(p => p.tier == PathTier.Road), 0, "the roads are still there");
                Assert.IsFalse(V.townPaving);
                Assert.IsFalse(V.paths.Any(p => p.paved), "no road is paved outside the town era");
                Assert.AreEqual(0, PavedRoads.Ribbons(V.paths, V.pavings).Count);
            }
            finally { sim.State.era = Era.Town; }
        }

        [Test]
        public void TheChurchSquaresPaving_LiesOnASlope_NeitherFloatingNorSunk_AndStaysCheap() // #861
        {
            var L = new BoxLayout();
            var c = L.RectClearing(new Vector2(0.4f, -0.3f), 0.55f, 0.45f, -28f, SimLayout.ChurchSquareCorner, ClearingKind.Cobble);
            Assert.AreEqual(1, L.pavings.Count, "a rounded-rectangle clearing is drawn as a paving");
            float Ground(float x, float z) => 1f + 0.25f * x - 0.15f * z + 0.02f * Mathf.Sin(9f * x);
            var mb = new MeshBuilder();
            Paving.Build(mb, c, Ground, Color.grey, Color.black, Color.white);
            var mesh = mb.ToMesh("Paving");
            Assert.Less(mesh.triangles.Length / 3, 700, "a few hundred triangles");
            foreach (var v in mesh.vertices)
            {
                float over = v.y - Ground(v.x, v.z);
                Assert.Greater(over, -0.03f, "never sunk further than its kerb");
                Assert.Less(over, Paving.Top + 0.003f, "never floats");
                Assert.Less(c.Edge(new Vector2(v.x, v.z)), 0.002f, "inside its outline");
            }
            // #861 tweak: the stones are painted by the shader from the faces' stone-grid UVs (MeshBuilder.TriPave), about 13 x 14 of them
            var grid = mb.lamps.Where(l => l.x > MeshBuilder.PaveFlag * 0.5f).ToList();
            Assert.Greater(grid.Count, 3 * 40, "the paved faces carry the stone grid");
            Assert.Greater(grid.Max(l => l.x) - grid.Min(l => l.x), 0.8f * 2f * 0.55f / Paving.StoneW, "the grid spans the square in stones");
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void EveryLotKind_HasATownPiece_WithinTheVertexBudget()
        {
            foreach (LotKind lk in System.Enum.GetValues(typeof(LotKind)))
            {
                if (lk == LotKind.Farm || lk == LotKind.Camp) continue; // a field; the camp's hearth is retired by the town
                var spec = Encyclopedia.Of(lk);
                var pk = SimLayout.PieceFor(lk);
                for (int seed = 1; seed < 40; seed += 7)
                {
                    var mb = Draw(pk, Era.Town, seed, 0, spec.wMax, spec.dMax);
                    Assert.Greater(mb.VertexCount, 0, $"{lk} → {pk}");
                    Assert.LessOrEqual(mb.VertexCount, Pieces.VertexBudgetOf(pk), $"{lk} → {pk} (seed {seed}): {mb.VertexCount} verts");
                }
            }
            foreach (PieceKind pk in System.Enum.GetValues(typeof(PieceKind)))
                Assert.LessOrEqual(Draw(pk, Era.Town).VertexCount, Pieces.VertexBudgetOf(pk), pk.ToString());
        }

        [Test]
        public void TownPieces_LookDifferent_FromTheVillages()
        {
            foreach (var k in new[] { PieceKind.Windmill, PieceKind.Market, PieceKind.Well, PieceKind.Workshop, PieceKind.Guildhall, PieceKind.Bakery,
                         PieceKind.Watermill, PieceKind.Stall, PieceKind.Lumbermill })
            {
                var town = Draw(k, Era.Town); var village = Draw(k, Era.Village);
                Assert.AreNotEqual(village.VertexCount, town.VertexCount, $"{k}: the town has its own piece");
            }
            // The tower mill is the tallest thing on its lot, taller than the village's post mill.
            Assert.Greater(Draw(PieceKind.Windmill, Era.Town).verts.Max(v => v.y), Draw(PieceKind.Windmill, Era.Village).verts.Max(v => v.y));
            Assert.Greater(Draw(PieceKind.Guildhall, Era.Town).verts.Max(v => v.y), 0.9f, "the guildhall's clock tower stands over the roofs");
        }

        [Test]
        public void Workshops_ShowThreeDifferentTrades()
        {
            var counts = Enumerable.Range(1, Pieces.TradeCount).Select(v => Draw(PieceKind.Workshop, Era.Town, 3, v).VertexCount).ToArray();
            Assert.AreEqual(Pieces.TradeCount, counts.Distinct().Count(), "weaver, tanner and cooper differ");
            var seen = Enumerable.Range(0, 60).Select(s => Pieces.TradeOf(new PieceData { seed = s * 101 + 7 })).Distinct().ToArray();
            Assert.AreEqual(2, seen.Length, "seeds spread the trades: the weaver and the cooper");
            Assert.IsFalse(seen.Contains(Pieces.Trade.Tanner), "#878: the town's tannery took the tanner's trade");
            Assert.AreEqual(Pieces.Trade.Cooper, Pieces.TradeOf(new PieceData { seed = 5, variant = 3 }));
        }

        [Test]
        public void TownWindowsAndLamps_LightAtNight()
        {
            foreach (var k in new[] { PieceKind.Windmill, PieceKind.Market, PieceKind.Guildhall, PieceKind.Bakery, PieceKind.Workshop, PieceKind.Watermill })
                Assert.IsTrue(Draw(k, Era.Town).lamps.Any(l => l.x > 0.5f && l.x < 1.5f), $"{k} has lamp windows");
        }

        /// <summary>#862 (B84.0): a town's stalls stand round its market plaza (3 to 5, counters facing in, the open side free), none on the
        /// green; a town whose hall found no room for a plaza keeps them on the green's square as before (#34).</summary>
        [Test]
        public void TownWithAMarket_HasStallsOnItsPlaza()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(20261029, cfg));
            SimLayoutSource.Skip(sim, 200f, true);
            Assert.AreEqual(Era.Town, sim.State.era, "200 years in: a town");
            Assert.IsTrue(sim.Settlement.Has(LotKind.Market), "with a market");
            var L = new BoxLayout();
            SimLayout.Fill(L, sim);
            var green = new Vector2(sim.Settlement.GreenX, sim.Settlement.GreenZ);
            var stalls = L.pieces.Where(p => p.kind == PieceKind.Stall).ToList();
            var plaza = sim.Settlement.Plaza();
            if (plaza == null)
            {
                Assert.That(stalls.Count, Is.InRange(1, SimLayout.TownStalls));
                foreach (var s in stalls) Assert.Less(Vector2.Distance(s.Pos, green), SiteMap.GreenR, "no plaza: on the square");
            }
            else
            {
                Assert.AreEqual(SimLayout.StallsFor(sim.State.population, plaza), stalls.Count, "the stalls the plaza holds (sign-off 2026-12-03: capped at what fits)");
                var c = new Vector2(plaza.x, plaza.z);
                plaza.Front(out float fx, out float fz);
                var open = new Vector2(fx, fz);
                foreach (var s in stalls)
                {
                    Assert.AreEqual(Era.Town, s.era);
                    Assert.Greater(Vector2.Distance(s.Pos, green), SiteMap.GreenR, "no stall on the green");
                    Assert.Less(Vector2.Distance(s.Pos, c), 0.5f * Mathf.Sqrt(plaza.w * plaza.w + plaza.d * plaza.d), "on the plaza");
                    var front = new Vector2(-Mathf.Sin(s.yaw * Mathf.Deg2Rad), -Mathf.Cos(s.yaw * Mathf.Deg2Rad));
                    Assert.Greater(Vector2.Dot(front, c - s.Pos), 0f, "the counter faces in");
                    Assert.Less(Vector2.Dot(s.Pos - c, open), plaza.d * 0.5f - 0.08f, "the open side is free of stalls");
                }
                // #861 step 3 (decisions.md 2026-12-02, owner): a town's plaza is paved all over, one slab over the lot, no earth floor
                Assert.IsTrue(L.clearings.Any(k => k.kind == ClearingKind.Cobble && Vector2.Distance(k.centre, c) < 0.01f
                    && Mathf.Abs(k.halfW - plaza.w * 0.5f) < 1e-3f && Mathf.Abs(k.halfD - plaza.d * 0.5f) < 1e-3f), "the plaza paved all over");
                Assert.IsFalse(L.clearings.Any(k => k.kind == ClearingKind.Dirt && Vector2.Distance(k.centre, c) < 0.01f), "no packed-earth floor in a town");
            }
            Assert.IsTrue(L.clearings.Any(c => c.kind == ClearingKind.Cobble), "the square is cobbled");

            // #90's hook: cobble every cell, and every path run comes out cobbled; cobble none, and none does.
            var all = new BoxLayout(); SimLayout.Fill(all, sim, null, c => true);
            Assert.IsTrue(all.paths.Count > 0 && all.paths.All(p => p.cobbled));
            // #861 step 1: in a town a road is cobbled where it meets a paved square, with no hook too; nothing else is
            Assert.IsFalse(L.paths.Any(p => p.cobbled && p.points.Count(q => !NearPaving(L, q)) > 1), "cobbled only where a road meets a square");
        }

        /// <summary>#1081 (owner, 2026-12-22): one surface for a whole way. Mostly road: paved from end to end; mostly not: earth from end to end;
        /// a way with no road in it keeps its tiers. The old rule (by wear) leaves a mixed way mixed.</summary>
        [Test]
        public void AWay_IsPavedFromEndToEnd_OrNotAtAll()
        {
            const float Road = 2.5f;
            List<Vector2> Line(int n) => Enumerable.Range(0, n).Select(i => new Vector2(i * 0.1f, 0f)).ToList();
            List<float> Tiers(params float[] t) => t.ToList();
            Assert.AreEqual(PavedRoads.WayPaving.Whole, PavedRoads.Ways, "the rule the game ships with");
            var mostly = Tiers(3f, 3f, 3f, 3f, 2f, 1f); PavedRoads.WholeWays(Line(6), mostly);
            Assert.IsTrue(mostly.All(x => x >= Road), "mostly road: paved all the way");
            var little = Tiers(3f, 2f, 2f, 1f, 1f, 1f); PavedRoads.WholeWays(Line(6), little);
            Assert.IsTrue(little.All(x => x < Road), "mostly not: earth all the way");
            var none = Tiers(2f, 1f, 2f); PavedRoads.WholeWays(Line(3), none);
            CollectionAssert.AreEqual(new[] { 2f, 1f, 2f }, none, "no road in it: as it was");
            // no way is half road: the one with the most road is paved whole, the others are earth
            var a = Tiers(3f, 2f, 2f, 1f, 1f, 1f); var b = Tiers(3f, 3f, 2f, 1f, 1f, 1f); var c = Tiers(2f, 2f, 1f);
            PavedRoads.WholeWays(new List<(List<Vector2>, List<float>)> { (Line(6), a), (Line(6), b), (Line(3), c) });
            Assert.IsTrue(b.All(x => x >= Road), "the main street is paved all the way");
            Assert.IsTrue(a.Concat(c).All(x => x < Road), "and only that one");
            // one that is: no main street needed
            var d = Tiers(3f, 3f, 3f, 3f); var e = Tiers(3f, 2f, 2f, 1f, 1f, 1f);
            PavedRoads.WholeWays(new List<(List<Vector2>, List<float>)> { (Line(6), e), (Line(4), d) });
            Assert.IsTrue(d.All(x => x >= Road)); Assert.IsTrue(e.All(x => x < Road));
            PavedRoads.Ways = PavedRoads.WayPaving.ByWear;
            try
            {
                var old = Tiers(3f, 3f, 3f, 3f, 2f, 1f); PavedRoads.WholeWays(Line(6), old);
                Assert.IsTrue(old.Any(x => x < Road), "by wear, the same way changes partway");
            }
            finally { PavedRoads.Ways = PavedRoads.WayPaving.Whole; }
        }

        /// <summary>#861 step 1: a path point the town cobbles because it meets a paved square (SimLayout.CobbleNearSquare, plus a run's end point).</summary>
        static bool NearPaving(BoxLayout L, Vector2 q) =>
            L.pavings.Any(pv => (pv.kind == ClearingKind.Cobble || pv.kind == ClearingKind.Dirt)
                && (q - pv.centre).magnitude < pv.radius + SimLayout.CobbleNearSquare + 0.1f && pv.Edge(q) < SimLayout.CobbleNearSquare + 0.1f);

        /// <summary>User 2026-10-30: cobbles only on the busiest path. Of the town's main-path curves one is chosen (the most
        /// worn), the cobbled runs follow only it, the other main paths stay earth, and the choice is sticky.</summary>
        [Test]
        public void OnlyTheBusiestMainPathIsCobbled()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(20261029, cfg));
            SimLayoutSource.Skip(sim, 200f, true);
            Assert.AreEqual(Era.Town, sim.State.era);
            var st = sim.Settlement;
            var curves = st.Paths();
            var tiers = st.Map.tier;
            var main = curves.Where(c => c.cells.Any(x => tiers[x] >= PathNet.PathTier)).ToList();
            Assert.Greater(main.Count, 1, "a town has more than one main path");
            var busy = SimLayout.BusiestPathCells(st.Map, curves, tiers);
            Assert.IsNotNull(busy);
            float Score(PathCurve c) => c.cells.Where(x => tiers[x] >= PathNet.PathTier).Sum(x => Mathf.Max(st.Map.wear[x], PathNet.TPath));
            int MainCells(PathCurve c) => c.cells.Count(x => tiers[x] >= PathNet.PathTier);
            var chosen = new System.Collections.Generic.List<PathCurve> { main.OrderByDescending(Score).First() };
            Assert.IsTrue(chosen[0].cells.Where(x => tiers[x] >= PathNet.PathTier).All(busy.Contains), "the most worn path is the one chosen");
            // every other main path of any length is (mostly) left out; a stub at a junction may sit inside its neighbours
            foreach (var c in main)
                if (c != chosen[0] && MainCells(c) > 6)
                    Assert.Less(c.cells.Count(x => tiers[x] >= PathNet.PathTier && busy.Contains(x)), MainCells(c) / 2, "another main path is not cobbled");

            var L = new BoxLayout();
            SimLayout.Fill(L, sim, null, SimLayout.BusiestCobbles(tiers, busy));
            var cob = L.paths.Where(p => p.cobbled).ToList();
            Assert.IsNotEmpty(cob, "the busiest path is cobbled");
            Assert.IsTrue(L.paths.Any(p => !p.cobbled && p.tier == PathTier.Path), "other main paths stay earth");
            Assert.IsTrue(L.clearings.Any(c => c.kind == ClearingKind.Cobble), "the square stays cobbled");
            int cobPts = cob.Sum(p => p.points.Length), offPts = cob.Sum(p => p.points.Count(q => !busy.Contains(SiteMap.CellAt(q.x, q.y)) && !NearPaving(L, q))); // #861 step 1: or where it meets a square
            Assert.Less(offPts, cobPts * 0.05f, "cobbled runs lie on the busiest path");

            // sticky: the last choice keeps its cobbles against a path only a little busier
            var other = main.First(c => c != chosen[0]);
            var keep = SimLayout.BusiestPathCells(st.Map, new System.Collections.Generic.List<PathCurve> { other, chosen[0] }, tiers, busy);
            if (Score(other) < Score(chosen[0]) * SimLayout.BusiestStickiness)
                Assert.IsTrue(chosen[0].cells.Where(x => tiers[x] >= PathNet.PathTier).All(keep.Contains), "the cobbles stay put");
        }

        [Test]
        public void CobbledPath_PaintsCobbles_PlainPathStaysSandy()
        {
            var go = new GameObject("TestBox");
            go.SetActive(false);
            try
            {
                var box = go.AddComponent<BoxView>();
                box.layout.Path(PathTier.Path, new Vector2(0.2f, 0.1f), new Vector2(1.0f, 0.1f));
                box.layout.CobbledPath(PathTier.Path, new Vector2(0.2f, 0.8f), new Vector2(1.0f, 0.8f));
                box.layout.Path(PathTier.Road, new Vector2(-1.6f, 0.8f), new Vector2(-0.8f, 0.8f));
                box.layout.autoNature = false;
                box.bakeAO = false;
                go.SetActive(true);
                var plain = box.GroundColor(0.6f, 0.1f, Land.G, out _);
                var cobbled = box.GroundColor(0.6f, 0.8f, Land.G, out _);
                var road = box.GroundColor(-1.2f, 0.8f, Land.G, out _);
                float Sat(Color c) => Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b);
                Assert.Less(Sat(cobbled), Sat(plain), "cobbles are grey stone, the path is sandy");
                Assert.AreEqual(Sat(road), Sat(cobbled), 0.08f, "a cobbled path looks like the road");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
