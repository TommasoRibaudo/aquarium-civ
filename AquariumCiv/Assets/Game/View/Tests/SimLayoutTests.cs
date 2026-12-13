using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View.Demo;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>The sim-to-view mapping (#33) and the box's chunked refresh (EditMode).</summary>
    public class SimLayoutTests
    {
        static SimCore Grow(int seed, float years)
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            SimLayoutSource.Skip(sim, years, true);
            return sim;
        }

        static BoxLayout Fill(SimCore sim, System.Func<Lot, Era> eraOf = null)
        {
            var L = new BoxLayout();
            SimLayout.Fill(L, sim, eraOf);
            return L;
        }

        /// <summary>#89: the moment's look before the cheer. A camp drawn with the village green (eraOf(null) = village)
        /// has no fire and a well where the sim's first well will go; until the sim builds it, the village keeps that well.</summary>
        [Test]
        public void MomentLook_GreenTurnsAndTheWellStandsWhereTheFirstWellWillGo()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(5, cfg));
            SimLayoutSource.Skip(sim, 12f, false);
            Assert.AreEqual(Era.Camp, sim.State.era);
            var camp = Fill(sim);
            Assert.IsTrue(camp.pieces.Any(p => p.kind == PieceKind.Fire), "the camp has its fire");
            Assert.IsFalse(camp.pieces.Any(p => p.kind == PieceKind.Well));

            var st = sim.Settlement;
            var green = Fill(sim, l => l == null ? Era.Village : Era.Camp);
            Assert.IsFalse(green.pieces.Any(p => p.kind == PieceKind.Fire), "#979 (reverses #588): no fire on the village green");
            var well = green.pieces.Single(p => p.kind == PieceKind.Well);
            Assert.AreEqual(st.GreenX + SimLayout.FirstWellDX, well.x, 1e-4f);
            Assert.AreEqual(st.GreenZ + SimLayout.FirstWellDZ, well.z, 1e-4f);
            // lots keep the camp look until the wave reaches them, then the village look on the same spot
            var all = Fill(sim, l => Era.Village);
            foreach (var l in st.Standing())
            {
                if (l.kind == LotKind.Camp) continue;
                var before = Fill(sim, x => Era.Camp).pieces.Where(p => p.seed == SimLayout.SeedOf(l)).ToList();
                var after = all.pieces.Where(p => p.seed == SimLayout.SeedOf(l)).ToList();
                // #894 (#893): a home keeps its own look era (the wave never moves it; its look changes when its turn comes)
                var want = l.lookMonth >= 0 && l.lookEra < Era.Village ? l.lookEra : Era.Village;
                foreach (var p in after) { Assert.AreEqual(l.x, p.x, 1e-4f, "lots never move"); Assert.AreEqual(p.kind == PieceKind.Home ? want : Era.Village, p.era, $"lot {l.id} ({l.kind})"); }
                foreach (var p in before) Assert.AreEqual(Era.Camp, p.era);
            }
        }

        [Test]
        public void EveryStandingLot_HasItsPieceOrField_OnTheLot()
        {
            var sim = Grow(11, 60f);
            var L = Fill(sim);
            var st = sim.Settlement;
            var era = sim.State.era;
            Assert.AreNotEqual(Era.Camp, era, "60 years in: past the camp");
            foreach (var l in st.Standing())
            {
                if (l.kind == LotKind.Camp) continue;
                int seed = SimLayout.SeedOf(l);
                if (l.kind == LotKind.Farm)
                {
                    Assert.IsTrue(L.fields.Any(f => f.seed == seed && f.crop != CropKind.Gathering && f.fence), $"farm lot {l.id} is a fenced field in the village");
                    continue;
                }
                if (l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare)
                {
                    // #862 / #861: open lots are paving, not a piece (the plaza is paved only in a town: SimLayout's Plaza case)
                    if (l.kind == LotKind.ChurchSquare || era == Era.Town)
                        Assert.IsTrue(L.clearings.Any(c => c.kind == ClearingKind.Cobble && (c.centre - new Vector2(l.x, l.z)).magnitude < Mathf.Max(l.w, l.d)),
                            $"open lot {l.id} ({l.kind}) is paved on the lot");
                    if (l.kind == LotKind.ChurchSquare) // #861: one paved rounded rectangle square to the church, not a grid of round patches
                    {
                        var sq = L.clearings.Where(c => c.Rect && (c.centre - new Vector2(l.x, l.z)).magnitude < 1e-4f).ToList();
                        Assert.AreEqual(1, sq.Count, $"church square {l.id} is one paved shape");
                        Assert.AreEqual(ClearingKind.Cobble, sq[0].kind);
                        Assert.AreEqual(l.w * 0.5f, sq[0].halfW, 1e-5f); Assert.AreEqual(l.d * 0.5f, sq[0].halfD, 1e-5f); Assert.AreEqual(l.yaw, sq[0].yaw, 1e-5f);
                        Assert.Less(sq[0].Edge(new Vector2(l.x, l.z)), 0f, "its middle is paved");
                        Assert.IsTrue(L.pavings.Contains(sq[0]), "drawn as its own paving slab");
                    }
                    continue;
                }
                var p = L.pieces.FirstOrDefault(q => q.seed == seed);
                Assert.IsNotNull(p, $"lot {l.id} ({l.kind}) has a piece");
                Assert.AreEqual(l.x, p.x, 1e-5f); Assert.AreEqual(l.z, p.z, 1e-5f); Assert.AreEqual(l.yaw, p.yaw, 1e-5f);
                // #894 (#893): a home is drawn in its own look era, which can be behind the box's after an era change
                var want = p.kind == PieceKind.Home && l.lookMonth >= 0 && l.lookEra < era ? l.lookEra : era;
                Assert.AreEqual(want, p.era, $"lot {l.id} ({l.kind})");
                if (p.kind == PieceKind.Home && l.lookMonth >= 0) { Assert.AreEqual(l.houseSet, p.houseSet); if (l.lookEra == p.era) Assert.AreEqual(l.look, p.houseLook); }
            }
            Assert.AreEqual(era == Era.Village ? 1 : 0, L.pieces.Count(p => p.kind == PieceKind.Fire), "#588: the village keeps the fire as a stone pit, a town does not");
            Assert.IsTrue(L.clearings.Any(c => c.kind == ClearingKind.Green || (era == Era.Town && c.kind == ClearingKind.Cobble)), "a green (a square in a town with a market)");
        }

        [Test]
        public void Camp_HasTheFire_Tents_AndGatheringGrounds()
        {
            var sim = Grow(3, 4f);
            Assert.AreEqual(Era.Camp, sim.State.era);
            sim.DebugBuild(BuildingType.Farm);
            sim.DebugBuild(BuildingType.Lumbermill);
            var L = Fill(sim);
            Assert.AreEqual(1, L.pieces.Count(p => p.kind == PieceKind.Fire));
            Assert.IsTrue(L.pieces.Where(p => p.kind == PieceKind.Home).All(p => p.era == Era.Camp));
            Assert.IsTrue(L.pieces.Any(p => p.kind == PieceKind.Gathering), "a camp farm is gathering grounds");
            Assert.IsTrue(L.fields.All(f => f.crop == CropKind.Gathering && !f.fence));
            Assert.IsTrue(L.pieces.Any(p => p.kind == PieceKind.Lumbermill && p.era == Era.Camp), "the camp's mill (drawn as a woodpile)");
        }

        [Test]
        public void Trees_ComeFromTheForest_AndStayOffLotsAndPaths()
        {
            var sim = Grow(7, 40f);
            var L = Fill(sim);
            var map = sim.Settlement.Map;
            Assert.IsFalse(L.autoTrees, "the forest layer gives the trees");
            Assert.Greater(L.trees.Count, 20);
            foreach (var t in L.trees)
            {
                int c = SiteMap.CellAt(t.pos.x, t.pos.y);
                Assert.AreEqual(0, map.lot[c], $"tree at {t.pos} on a lot");
                Assert.Less(map.tier[c], PathNet.Trail, $"tree at {t.pos} on a path");
                Assert.IsFalse(map.Water(c));
            }
        }

        [Test]
        public void Paths_FollowTheCurves_ByTier_AndPeople_FollowThePopulation()
        {
            var sim = Grow(7, 110f);
            for (int i = 0; i < 4 && sim.State.era != Era.Town; i++) SimLayoutSource.Skip(sim, 10f, true);
            while (sim.State.era != Era.Town) sim.ForceNextEra();
            SimLayoutSource.Skip(sim, 3f, true); // a wear pass in the town era lays roads
            var L = Fill(sim);
            int samples = sim.Settlement.Paths().Where(c => c.Count >= 2).Sum(c => c.Count);
            Assert.Greater(L.paths.Count, 0);
            Assert.GreaterOrEqual(L.paths.Sum(p => p.points.Length), samples, "every curve sample is in a run");
            Assert.IsTrue(L.paths.Any(p => p.tier == PathTier.Road), "a town has roads");
            Assert.AreEqual(Mathf.Clamp(sim.State.population, 3, SimLayout.MaxPeople), L.villagers.Count);
            Assert.AreEqual(L.villagers.Count, L.villagers.Select(v => v.seed).Distinct().Count(), "stable, unique doll seeds");
        }

        [Test]
        public void Fill_IsDeterministic_AndTheWaveDrawsTheOldEra()
        {
            var sim = Grow(5, 60f);
            var a = Fill(sim); var b = Fill(sim);
            Assert.AreEqual(a.pieces.Count, b.pieces.Count);
            for (int i = 0; i < a.pieces.Count; i++)
            {
                Assert.AreEqual(a.pieces[i].seed, b.pieces[i].seed);
                Assert.AreEqual(a.pieces[i].x, b.pieces[i].x);
            }
            var old = Fill(sim, _ => Era.Camp);
            Assert.IsTrue(old.pieces.Any(p => p.kind == PieceKind.Fire), "before the wave reaches the green, the fire burns");
            Assert.IsTrue(old.pieces.Where(p => p.kind == PieceKind.Home).All(p => p.era == Era.Camp));
        }

        /// <summary>#89 + the sim's first well (user 2026-10-30): the well the moment stood before the cheer and the one the sim
        /// builds at the era change are the same on screen: one well, same spot, angle, size and era.</summary>
        [Test]
        public void TheSimsFirstWellTakesOverFromTheMomentsWellUnseen()
        {
            var sim = Grow(20261029, 12f);
            Assert.AreEqual(Era.Camp, sim.State.era);
            var before = Fill(sim, l => Era.Village).pieces.Where(p => p.kind == PieceKind.Well).ToList();
            Assert.AreEqual(1, before.Count, "the moment's well");
            Assert.IsTrue(sim.ForceNextEra());
            Assert.IsTrue(sim.Settlement.Lots.Any(l => l.kind == LotKind.Well && l.open), "the sim built it");
            var after = Fill(sim).pieces.Where(p => p.kind == PieceKind.Well).ToList();
            Assert.AreEqual(1, after.Count, "one well, the stand-in is gone");
            Assert.AreEqual(before[0].x, after[0].x, 1e-4f); Assert.AreEqual(before[0].z, after[0].z, 1e-4f);
            Assert.AreEqual(before[0].yaw, after[0].yaw, 1e-4f, "same angle");
            Assert.AreEqual(before[0].w, after[0].w, 1e-4f); Assert.AreEqual(before[0].d, after[0].d, 1e-4f);
            Assert.AreEqual(before[0].era, after[0].era);
        }

        [Test]
        public void Refresh_RebuildsOnlyTheChunkThatChanged_AndKeepsThePeople()
        {
            var go = new GameObject("TestBox");
            go.SetActive(false);
            try
            {
                var box = go.AddComponent<BoxView>();
                box.logRebuilds = false;
                go.AddComponent<TemporaryDemoLayout>().FillLayout(box.layout);
                Object.DestroyImmediate(go.GetComponent<TemporaryDemoLayout>()); // keep this layout (no refill on Refresh)
                go.SetActive(true);
                var before = box.Dolls.ToArray();

                box.Refresh();
                Assert.AreEqual(0, box.lastChunks.Count, "nothing changed");

                box.layout.House(2.2f, 1.5f, 180f, 0.5f, 0.45f, Era.Village, seed: 999); // the back-right quarter
                box.Refresh();
                CollectionAssert.AreEqual(new[] { BoxView.ChunkOf(2.2f, 1.5f) }, box.lastChunks);
                Assert.AreEqual(3, BoxView.ChunkOf(2.2f, 1.5f));
                CollectionAssert.AreEqual(before, box.Dolls.ToArray(), "the same dolls, not new ones");

                box.layout.villagers[0].pos += new Vector2(0.05f, 0f);
                box.Refresh();
                Assert.AreEqual(0, box.lastChunks.Count, "people move without a chunk rebuild");
                Assert.AreSame(before[0], box.Dolls[0]);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
