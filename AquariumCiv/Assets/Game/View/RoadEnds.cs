using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1080 a way that comes to a town's square runs on until it lies under the paving as drawn. The plan counts every open cell of the
    /// grown centre as square and draws no way there (<see cref="PathCurves"/>), but the slab's smoothed edge lies further in, so roads
    /// stopped short of it with grass between. The end goes in deep enough that the way's whole width is under the slab (never corner to
    /// corner), and never through a building. Pure and drawn only: the sim's curves are left as they are.
    /// </summary>
    public static class RoadEnds
    {
        /// <summary>Off only for the before pictures (CentreShots).</summary>
        public static bool On = true;

        /// <summary>How far an end may run on to find the paving (the widest gap measured was 0.52), how deep it goes in past the edge, and
        /// the spacing of the points added (box units).</summary>
        public const float MaxReach = 0.8f, Depth = 0.03f, Step = 0.03f, Near = 0.26f;
        const int Turns = 48;

        /// <summary>Does this cell touch a square or the green in the plan (the way was cut off there)?</summary>
        public static bool AtSquare(SiteMap map, int cell)
        {
            int ci = SiteMap.I(cell), cj = SiteMap.J(cell);
            for (int j = cj - 1; j <= cj + 1; j++)
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    if (i < 0 || j < 0 || i >= SiteMap.NX || j >= SiteMap.NZ) continue;
                    int c = SiteMap.Index(i, j);
                    if (map.Square(c) || map.Green(c)) return true;
                }
            return false;
        }

        /// <summary>Should a way that ends at <paramref name="p"/> in this cell meet the paving: the plan cut it off at a square, or it stops
        /// within a road's width of a slab (a strip of grass between them)?</summary>
        public static bool ShouldMeet(SiteMap map, int cell, IList<ClearingData> pavings, Vector2 p) => AtSquare(map, cell) || Edge(pavings, p) < Near;

        /// <summary>Signed distance to the paving as drawn (negative under a slab).</summary>
        public static float Edge(IList<ClearingData> pavings, Vector2 p)
        {
            float d = float.MaxValue;
            foreach (var pv in pavings) if (!pv.merged) d = Mathf.Min(d, pv.Edge(p));
            return d;
        }

        /// <summary>Is a way that ends at <paramref name="p"/>, coming along <paramref name="dir"/>, under the paving over its whole width?</summary>
        public static bool Covered(IList<ClearingData> pavings, Vector2 p, Vector2 dir, float halfWidth)
        {
            var side = new Vector2(-dir.y, dir.x) * halfWidth;
            return Edge(pavings, p) < 0f && Edge(pavings, p + side) < 0f && Edge(pavings, p - side) < 0f;
        }

        /// <summary>Where the end <paramref name="p"/> of a way coming along <paramref name="dir"/> should run on to; false when it is under
        /// the paving already or no slab is in reach clear of the buildings. The nearest spot wins, a straighter one at little more.</summary>
        public static bool Target(IList<ClearingData> pavings, Func<Vector2, bool> building, Vector2 p, Vector2 dir, float halfWidth, out Vector2 to)
        {
            to = p;
            if (pavings.Count == 0 || Covered(pavings, p, dir, halfWidth)) return false;
            float best = float.MaxValue, centreBest = float.MaxValue; var centre = p;
            bool needCentre = Edge(pavings, p) > -Depth;
            for (float r = 0.02f; r <= MaxReach && r < best; r += 0.02f)
                for (int k = 0; k < Turns; k++)
                {
                    float a = k * 2f * Mathf.PI / Turns;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float straight = Vector2.Dot(d, dir);
                    if (straight < -0.2f) continue; // never back along itself
                    var q = p + d * r;
                    if (Edge(pavings, q) > -Depth) continue;
                    float cost = r + 0.08f * (1f - straight);
                    bool whole = Covered(pavings, q, d, halfWidth);
                    if (cost >= (whole ? best : centreBest)) continue;
                    if (Crosses(building, p, q)) continue;
                    if (whole) { best = cost; to = q; }
                    else { centreBest = cost; centre = q; }
                }
            if (best < float.MaxValue) return true;
            if (!needCentre || centreBest == float.MaxValue) return false;
            to = centre; // a slab too narrow there for the whole width: at least the middle of the way meets it
            return true;
        }

        static bool Crosses(Func<Vector2, bool> building, Vector2 a, Vector2 b)
        {
            if (building == null) return false;
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.02f));
            for (int i = 1; i <= n; i++) if (building(Vector2.Lerp(a, b, i / (float)n))) return true;
            return false;
        }

        /// <summary>Runs one end of a way (its points and tiers) on to the paving. True if points were added.</summary>
        public static bool RunOn(List<Vector2> pts, List<float> tier, bool atStart, float halfWidth, IList<ClearingData> pavings, Func<Vector2, bool> building)
        {
            int n = pts.Count;
            if (n < 2) return false;
            int e = atStart ? 0 : n - 1, back = atStart ? Mathf.Min(3, n - 1) : Mathf.Max(0, n - 4); // the way's direction over its last few points
            var p = pts[e];
            var dir = (p - pts[back]).normalized;
            if (!Target(pavings, building, p, dir, halfWidth, out var to)) return false;
            int parts = Mathf.Max(1, Mathf.CeilToInt((to - p).magnitude / Step));
            float t = tier[e];
            for (int k = 1; k <= parts; k++)
            {
                var q = Vector2.Lerp(p, to, k / (float)parts);
                if (atStart) { pts.Insert(0, q); tier.Insert(0, t); }
                else { pts.Add(q); tier.Add(t); }
            }
            return true;
        }
    }
}
