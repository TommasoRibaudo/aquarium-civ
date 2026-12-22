using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#1080: a town's ways meet the paving of its squares as drawn (they stopped short of it with grass between).</summary>
    public class RoadEndsTests
    {
        static List<ClearingData> Slab() => new() { new BoxLayout().RectClearing(Vector2.zero, 0.5f, 0.5f, 0f, 0.05f, ClearingKind.Cobble) };

        [Test]
        public void AnEndShortOfTheSlab_RunsOn_UntilItsWholeWidthIsUnderIt()
        {
            var pts = new List<Vector2> { new(1.4f, 0.1f), new(1.2f, 0.1f), new(1.0f, 0.1f) };
            var tier = new List<float> { 3f, 3f, 3f };
            Assert.IsTrue(RoadEnds.RunOn(pts, tier, false, 0.13f, Slab(), null));
            Assert.AreEqual(pts.Count, tier.Count);
            Assert.IsTrue(RoadEnds.Covered(Slab(), pts[^1], Vector2.left, 0.13f), "the whole width is under the slab at " + pts[^1]);
            Assert.AreEqual(new Vector2(1.4f, 0.1f), pts[0], "the other end stays");
            Assert.IsFalse(RoadEnds.RunOn(pts, tier, false, 0.13f, Slab(), null), "an end under the paving stays as it is");
        }

        [Test]
        public void AnEnd_NeverRunsThroughABuilding_AndStaysWhenNothingIsInReach()
        {
            System.Func<Vector2, bool> wall = q => q.x > 0.7f && q.x < 0.8f; // a wall all along the way
            var pts = new List<Vector2> { new(1.2f, 0f), new(1.0f, 0f) }; var tier = new List<float> { 3f, 3f };
            Assert.IsFalse(RoadEnds.RunOn(pts, tier, false, 0.13f, Slab(), wall));
            pts = new List<Vector2> { new(2.2f, 0f), new(2.0f, 0f) };
            Assert.IsFalse(RoadEnds.RunOn(pts, tier, false, 0.13f, Slab(), null), "too far");
            Assert.AreEqual(2, pts.Count);
        }

        static PathData Paved(params Vector2[] p) => new() { points = p, tier = PathTier.Road, paved = true };
        static float Length(IEnumerable<PathData> runs) => runs.Sum(r => { float l = 0f; for (int i = 0; i + 1 < r.points.Length; i++) l += (r.points[i + 1] - r.points[i]).magnitude; return l; });

        /// <summary>Owner 2026-12-21: a paved road may not bend and stop at once.</summary>
        [Test]
        public void PavingThatBendsAndStops_EndsBeforeTheBend_AndGoesOnAsEarth()
        {
            var hook = new List<PathData> { Paved(new(0.4f, 0f), new(0.8f, 0f), new(1.2f, 0f), new(1.6f, 0f), new(1.6f, 0.15f)) };
            float all = Length(hook);
            PavedRoads.TrimEnds(hook, Slab(), null);
            Assert.AreEqual(all, Length(hook), 1e-3f, "nothing is lost: the rest is earth path");
            var paved = hook.Where(p => p.paved).ToList(); var earth = hook.Where(p => !p.paved).ToList();
            Assert.AreEqual(1, paved.Count); Assert.AreEqual(1, earth.Count);
            Assert.IsTrue(paved[0].points.All(q => q.y == 0f), "the paving is straight to its end");
            Assert.AreEqual(PathTier.Path, earth[0].tier);
            Assert.IsTrue(earth[0].points.Contains(new Vector2(1.6f, 0.15f)), "the way still gets where it went");
        }

        [Test]
        public void LongLegs_StraightRoads_AndRoadsOthersEndOn_StayPaved_AndAStubDoesNot()
        {
            var leg = new List<PathData> { Paved(new(0.4f, 0f), new(1.2f, 0f), new(1.2f, 0.5f), new(1.2f, 0.9f)) };
            PavedRoads.TrimEnds(leg, Slab(), null);
            Assert.IsTrue(leg.All(p => p.paved), "a long leg after a bend");
            var straight = new List<PathData> { Paved(new(0.4f, 0f), new(1.2f, 0f)) };
            PavedRoads.TrimEnds(straight, Slab(), null);
            Assert.IsTrue(straight.All(p => p.paved), "a straight road");
            var stub = new List<PathData> { Paved(new(2f, 2f), new(2.2f, 2f)) };
            PavedRoads.TrimEnds(stub, Slab(), null);
            Assert.IsFalse(stub.Any(p => p.paved), "a loose stub");
        }

        /// <summary>Tester 2026-12-22 (town 11): a half-unit slab lay in an earth way, touching nothing.</summary>
        [Test]
        public void AShortPieceThatTouchesNothing_IsEarth_AStreetOrAJoinedPieceStays()
        {
            var slab = new List<PathData> { Paved(new(2f, 2f), new(2.25f, 2f), new(2.51f, 2f)) };
            PavedRoads.TrimEnds(slab, Slab(), null);
            Assert.IsFalse(slab.Any(p => p.paved), "a lone slab");
            Assert.AreEqual(0.51f, Length(slab), 1e-3f, "the way is still there, as earth");
            var street = new List<PathData> { Paved(new(2f, 2f), new(2.6f, 2f), new(3.2f, 2f)) };
            PavedRoads.TrimEnds(street, Slab(), null);
            Assert.IsTrue(street.All(p => p.paved), "a street of its own");
            var joined = new List<PathData> { Paved(new(2f, 2f), new(2.6f, 2f), new(3.2f, 2f)), Paved(new(2.6f, 2f), new(2.6f, 2.3f), new(2.6f, 2.6f)) };
            PavedRoads.TrimEnds(joined, Slab(), null);
            Assert.IsTrue(joined.All(p => p.paved), "a short road off a street");
        }

        /// <summary>#1094: a road that stops on earth ends in single stones, fewer toward the end, all within the road; an end on another road
        /// or at a building's wall stays straight.</summary>
        [Test]
        public void AnEndOnEarth_BreaksUp_AnEndOnARoadOrAWall_StaysStraight()
        {
            PathData Road(params Vector2[] p) => new PathData { points = p, tier = PathTier.Road, paved = true };
            var keep = PavedRoads.End;
            try
            {
                PavedRoads.End = PavedRoads.EndLook.Broken;
                for (int seed = 0; seed < 12; seed++) // the breaks differ by where the end lies
                {
                    float z = seed * 0.13f;
                    var paths = new List<PathData> { Road(new Vector2(-1.5f, z), new Vector2(1.5f, z)), Road(new Vector2(0f, z), new Vector2(0f, z + 1.4f)) };
                    var all = PavedRoads.Ribbons(paths, new List<ClearingData>(), null, q => q.x > 1.3f);
                    var main = all.Find(r => r.Length > 2f); var side = all.Find(r => r != main);
                    Assert.AreEqual(2, all.Count);
                    bool startOpen = main.p[0].x < 0f;
                    Assert.Greater(startOpen ? main.breakStart : main.breakEnd, 0, "the far end lies on earth: it breaks up");
                    Assert.AreEqual(0, startOpen ? main.breakEnd : main.breakStart, "the end at the wall stays straight");
                    Assert.AreEqual(1, (side.breakStart > 0 ? 1 : 0) + (side.breakEnd > 0 ? 1 : 0), "the side road breaks up at its open end only");
                    int end = startOpen ? 0 : 1;
                    var stones = PavedRoads.EndStones(main, end);
                    Assert.AreEqual(2, end == 0 ? main.looseStart : main.looseEnd, "room for both loose stones");
                    foreach (var l in stones.Skip(stones.Count - 2)) // they touch no other stone
                    {
                        var c = (l.a + l.c) * 0.5f;
                        foreach (var o in stones) if (!o.Equals(l)) Assert.Greater(((o.a + o.c) * 0.5f - c).magnitude, Paving.StoneD * 1.1f, "a loose stone lies apart");
                    }
                    stones.RemoveRange(stones.Count - 2, 2);
                    Assert.Greater(stones.Count, 2);
                    var rows = new SortedDictionary<int, int>();
                    foreach (var st in stones)
                    {
                        foreach (var q in new[] { st.a, st.b, st.c, st.d }) Assert.Less(Mathf.Abs(q.y - z), main.hw + 0.02f, "inside the road's width");
                        float along = (st.ga.y + st.gc.y) * 0.5f * Paving.StoneD, fromTip = end == 0 ? along : main.Length - along;
                        int row = Mathf.FloorToInt(fromTip / Paving.StoneD);
                        rows.TryGetValue(row, out int n); rows[row] = n + 1;
                    }
                    int first = 0, last = 0; foreach (var kv in rows) { if (last == 0) last = kv.Value; first = kv.Value; }
                    Assert.GreaterOrEqual(first, last, "fewer stones toward the end");
                    Assert.Less(last, 3, "the last row is not whole: no straight cut");
                    CollectionAssert.AreEqual(stones, PavedRoads.EndStones(main, end).Take(stones.Count).ToList(), "the same every time");
                }
            }
            finally { PavedRoads.End = keep; }
        }

        /// <summary>Three ways sharing one road (town 1): one paving, not three on top of each other, and the hook they fan out into is earth.</summary>
        [Test]
        public void WaysThatShareARoad_AreLaidOnce()
        {
            PathData Way(params Vector2[] tail) => Paved(new Vector2[] { new(0.4f, 0f), new(0.7f, 0f), new(1f, 0f), new(1.3f, 0f), new(1.6f, 0f) }.Concat(tail).ToArray());
            var runs = new List<PathData> { Way(new Vector2(1.7f, 0.1f)), Way(new Vector2(1.68f, 0.12f)), Way(new Vector2(1.65f, 0.13f)) };
            float all = Length(runs);
            PavedRoads.TrimEnds(runs, Slab(), null);
            Assert.AreEqual(all, Length(runs), 1e-3f, "every way still gets where it went");
            Assert.AreEqual(1.2f, Length(runs.Where(r => r.paved)), 1e-3f, "one paving along the shared road, none in the fan");
        }

        /// <summary>Do the drawn runs go straight on from this old end until under a slab? (Near a square a way is cut into a run per surface,
        /// so its last stretch may be a run of its own that starts where the other stops.)</summary>
        static bool RunsStraightOn(BoxLayout L, Vector2 end)
        {
            bool Same(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-6f;
            IEnumerable<Vector2> Next(Vector2 p)
            {
                foreach (var run in L.paths)
                    for (int i = 0; i < run.points.Length; i++)
                    {
                        if (!Same(run.points[i], p)) continue;
                        if (i > 0) yield return run.points[i - 1];
                        if (i + 1 < run.points.Length) yield return run.points[i + 1];
                    }
            }
            foreach (var first in Next(end).ToList())
            {
                if (Same(first, end)) continue;
                var dir = (first - end).normalized; var at = first;
                for (int step = 0; step < 60; step++)
                {
                    if (RoadEnds.Edge(L.pavings, at) < 0f) return true;
                    var on = Next(at).Where(q => Vector2.Dot(q - at, dir) > 1e-3f && Vector2.Dot((q - at).normalized, dir) > 0.999f).ToList();
                    if (on.Count == 0) break;
                    at = on[0];
                }
            }
            return false;
        }

        /// <summary>The towns whose ways stopped short most (roads probe, seeds 26, 2, 19, 9), as the game fills them.</summary>
        [Test]
        public void EveryWayToASquare_MeetsItsPavingAsDrawn([Values(1, 2, 5, 9, 14, 19, 26)] int seed)
        {
            var cfg = new SimConfig { ecology = true, settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            SimLayoutSource.GrowFedTown(sim);
            var L = new BoxLayout();
            SimLayout.Fill(L, sim, null);
            Assert.IsNotEmpty(L.pavings, "a town has a paved square");
            var before = new BoxLayout(); // the same town with the rule off: what the check must catch
            RoadEnds.On = false;
            try { SimLayout.Fill(before, sim, null); } finally { RoadEnds.On = true; }
            var walls = BoxView.UnderBuilding(L);
            var map = sim.Settlement.Map;
            int met = 0, ranOn = 0, unchanged = 0; var bad = new List<string>();
            foreach (var c in sim.Settlement.Paths())
            {
                if (c.Count < 2) continue;
                foreach (bool start in new[] { true, false })
                {
                    if (!RoadEnds.AtSquare(map, c.cells[start ? 0 : c.cells.Count - 1])) continue;
                    met++;
                    int e = start ? 0 : c.Count - 1;
                    var was = new Vector2(c.x[e], c.z[e]);
                    if (RoadEnds.Edge(L.pavings, was) < 0f) continue; // it met the paving already
                    ranOn++;
                    bool ok = RunsStraightOn(L, was);
                    if (RunsStraightOn(before, was)) unchanged++;
                    if (!ok) bad.Add($"({was.x:0.00}, {was.y:0.00}) {RoadEnds.Edge(L.pavings, was):0.00} short, in a building {walls != null && walls(was)}");
                }
            }
            Debug.Log($"[1080] seed {seed}: {met} way ends at a square, {ranOn} ran on to the paving, {bad.Count} short");
            Assert.Greater(met, 0, "ways come to the squares");
            Assert.Greater(ranOn, 0, "this town was picked for a way that stopped short: pick another seed if the plan changed");
            Assert.IsEmpty(bad, "ways short of the paving");
            Assert.AreEqual(0, unchanged, "with the rule off these ways stop short (else this test sees nothing)");
        }
    }
}
