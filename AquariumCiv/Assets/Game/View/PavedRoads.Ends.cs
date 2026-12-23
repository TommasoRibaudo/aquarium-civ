using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1080 (owner 2026-12-21: "the roads curve by an angle and then stop immediately; there needs to be a minimum length"): a paved road's
    /// last straight is at least <see cref="MinRun"/> long. Where a road bends and stops sooner, its paving ends before the bend and the rest
    /// goes on as an earth path (to the door it led to: no gap), and a paved piece shorter than that in all is an earth path whole.
    /// </summary>
    public static partial class PavedRoads
    {
        /// <summary>The shortest straight a paved road may end with, and the shortest paved piece: about 1.3 road widths (box units). At 0.5 twelve of
        /// thirty towns lost all their paved roads; at 0.26 a third of the hooks stayed (roads probe, 2026-12-21).</summary>
        public const float MinRun = 0.35f;
        /// <summary>A bend: more than this turn (degrees) within <see cref="BendSpan"/>; a gentler curve may run to the end.</summary>
        const float BendTurn = 25f, BendSpan = 0.3f, Fine = 0.02f;

        /// <summary>Off only for the before pictures (CentreShots).</summary>
        public static bool MinEnds = true;

        /// <summary>Turns the paved ends that are too short into earth path, in place. <paramref name="building"/>: where a road is clipped (it
        /// ends, to the eye, at the wall).</summary>
        public static void TrimEnds(List<PathData> paths, IList<ClearingData> pavings, Func<Vector2, bool> building)
        {
            OnePerRoad(paths);
            for (int pass = 0; pass < 8; pass++) // a cut can bare another short end
            {
                var lines = new List<List<Vector2>>();
                foreach (var path in paths)
                    if (path.paved && path.points != null && path.points.Length >= 2) lines.Add(new List<Vector2>(path.points));
                if (lines.Count == 0) return;
                Join(lines);
                var earth = new HashSet<(Vector2, Vector2)>();
                if (Sliver(lines, earth)) { ToEarth(paths, earth); continue; }
                for (int i = 0; i < lines.Count; i++)
                {
                    if (TrimEnd(lines, i, pavings, building, earth)) continue;
                    lines[i].Reverse();
                    TrimEnd(lines, i, pavings, building, earth);
                }
                if (earth.Count == 0 && !Loose(lines, pavings, earth)) return;
                ToEarth(paths, earth);
            }
        }

        /// <summary>Where several of the sim's ways share a road each brings its own run over it: one keeps the paving, the others are earth
        /// under it (ribbons laid on each other crumpled the stones, and each looked like a road joining the next).</summary>
        static void OnePerRoad(List<PathData> paths)
        {
            var kept = new List<(Vector2 a, Vector2 b)>();
            var doubles = new List<(PathData, HashSet<(Vector2, Vector2)>)>();
            var earth = new HashSet<(Vector2, Vector2)>();
            foreach (var path in paths)
            {
                if (!path.paved || path.points == null) continue;
                int before = kept.Count;
                for (int i = 0; i + 1 < path.points.Length; i++)
                {
                    Vector2 a = path.points[i], b = path.points[i + 1], mid = (a + b) * 0.5f;
                    bool twice = false;
                    for (int k = 0; k < before && !twice; k++)
                    {
                        var ab = kept[k].b - kept[k].a;
                        if (ab.sqrMagnitude < 1e-10f || (mid - kept[k].a).sqrMagnitude > 1f) continue;
                        float t = Vector2.Dot(mid - kept[k].a, ab) / ab.sqrMagnitude; // beside it, not past its end
                        twice = t >= 0f && t <= 1f && (kept[k].a + ab * t - mid).magnitude < 0.015f && Mathf.Abs(Vector2.Dot((b - a).normalized, ab.normalized)) > 0.95f;
                    }
                    if (!twice) { kept.Add((a, b)); continue; }
                    earth.Add((a, b));
                }
                if (earth.Count > 0) { doubles.Add((path, earth)); earth = new HashSet<(Vector2, Vector2)>(); }
            }
            foreach (var (path, marks) in doubles) ToEarth(paths, marks, path);
        }

        /// <summary>The shortest road that lies on another one all along (under half a width from it, or under a square): a frayed end, not a road.</summary>
        static bool Sliver(List<List<Vector2>> lines, HashSet<(Vector2, Vector2)> earth)
        {
            int at = -1; float shortest = float.MaxValue;
            for (int i = 0; i < lines.Count; i++)
            {
                float l = 0f; bool on = false;
                for (int k = 0; k + 1 < lines[i].Count; k++) l += (lines[i][k + 1] - lines[i][k]).magnitude;
                if (l >= shortest) continue;
                for (int o = 0; o < lines.Count && !on; o++) on = o != i && lines[i].TrueForAll(q => DistTo(lines[o], q) < HalfWidth);
                if (on) { shortest = l; at = i; }
            }
            return at >= 0 && AllEarth(lines[at], earth);
        }

        /// <summary>[est] A lone paved piece shorter than this is a slab somebody left there; longer, it reads as a street.</summary>
        public const float LoneRun = 1f;

        /// <summary>Short paved pieces that touch no square and no other paved road (what an end's cut left over): the way goes on as earth there.</summary>
        static bool Loose(List<List<Vector2>> lines, IList<ClearingData> pavings, HashSet<(Vector2, Vector2)> earth)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                float l = 0f;
                for (int k = 0; k + 1 < lines[i].Count; k++) l += (lines[i][k + 1] - lines[i][k]).magnitude;
                if (l >= LoneRun || lines[i].Exists(q => RoadEnds.Edge(pavings, q) < HalfWidth)) continue;
                bool meets = false;
                for (int o = 0; o < lines.Count && !meets; o++)
                    meets = o != i && (lines[i].Exists(q => DistTo(lines[o], q) < 2f * HalfWidth) || lines[o].Exists(q => DistTo(lines[i], q) < 2f * HalfWidth));
                if (!meets) AllEarth(lines[i], earth);
            }
            return earth.Count > 0;
        }

        /// <summary>The start of line <paramref name="index"/>: true (and its segments added to <paramref name="earth"/>) if it stops too soon.</summary>
        static bool TrimEnd(List<List<Vector2>> lines, int index, IList<ClearingData> pavings, Func<Vector2, bool> building, HashSet<(Vector2, Vector2)> earth)
        {
            var raw = lines[index];
            var drawn = Even(Round(Simplify(raw, 0.008f)));
            int from = 0; // the end the eye sees: outside the building it runs into
            while (building != null && from < drawn.Count && building(drawn[from])) from++;
            if (drawn.Count - from < 4) return AllEarth(raw, earth);
            if (RoadEnds.Edge(pavings, drawn[from]) < HalfWidth || OnAnother(lines, index, drawn[from])) return false; // it meets a square or a road

            float seen = 0f;
            for (int i = from; i < drawn.Count; i++)
                if (RoadEnds.Edge(pavings, drawn[i]) >= 0f && (building == null || !building(drawn[i]))) seen += Fine;
            if (seen < MinRun) return !Joined(lines, index, drawn, from, drawn.Count - 1) && AllEarth(raw, earth);

            int bend = BendAfter(drawn, from);
            if (bend < 0) return false;
            if (Joined(lines, index, drawn, from, bend)) return false; // another road ends on the piece: it stays
            for (int i = from; i <= bend; i++) if (RoadEnds.Edge(pavings, drawn[i]) < HalfWidth) return false; // its side meets a square: it stays
            var at = drawn[bend];
            int cut = 0; float best = float.MaxValue;
            for (int i = 0; i < raw.Count; i++)
            {
                float d = (raw[i] - at).sqrMagnitude;
                if (d < best) { best = d; cut = i; }
            }
            if (cut == 0) return false;
            for (int i = 0; i < cut; i++) earth.Add((raw[i], raw[i + 1]));
            return true;
        }

        /// <summary>Where the bend a line starts with too soon is over (an index into <paramref name="p"/>), or -1: its first straight is long
        /// enough, or it only curves gently.</summary>
        static int BendAfter(List<Vector2> p, int from)
        {
            const int H = 3;
            float Turn(int a, int b) => Vector2.Angle(p[a + H] - p[a], p[b + H] - p[b]);
            int last = p.Count - 1 - H, span = Mathf.RoundToInt(BendSpan / Fine), run = Mathf.RoundToInt(MinRun / Fine);
            int s = from;
            while (s <= last && Turn(from, s) <= 12f) s++;
            if (s > last || s - from >= run) return -1;
            int sharp = -1;
            for (int i = from; i <= Mathf.Min(last, from + run) && sharp < 0; i++)
                for (int k = i + 1; k <= Mathf.Min(last, i + span); k++)
                    if (Turn(i, k) > BendTurn) { sharp = k; break; }
            if (sharp < 0) return -1;
            int still = Mathf.RoundToInt(0.12f / Fine), e = sharp; // on to where it runs straight again
            while (e + still <= last && Turn(e, e + still) > 6f) e++;
            return e + still > last ? p.Count - 1 : e;
        }

        /// <summary>#1081: where a road's paving gives way to earth. Whole (the owner's pick, 2026-12-22): a way is paved from end to end, or not
        /// at all (paved when at least half of it is a road). ByWear: wherever the way is worn less (as before). Long: paved stretches stay, but an
        /// earth gap shorter than <see cref="ShortGap"/> between paved parts, or left over at a way's end, is paved too.</summary>
        public enum WayPaving { ByWear, Whole, Long }
        public static WayPaving Ways = WayPaving.Whole;
        /// <summary>[est] box units.</summary>
        public const float ShortGap = 0.6f;

        /// <summary>#1081: with <see cref="WayPaving.Whole"/>, a town where no way is half road still paves the one with the most road (its main
        /// street): without it such a town lost all its stone. Off only for the before measurement.</summary>
        public static bool MainStreet = true;

        /// <summary>#1081: sets the tiers of a town's ways by <see cref="Ways"/>.</summary>
        public static void WholeWays(List<(List<Vector2> way, List<float> tier)> all)
        {
            int main = -1; float most = 0f; bool any = false;
            if (Ways == WayPaving.Whole && MainStreet)
                for (int i = 0; i < all.Count; i++)
                {
                    RoadShare(all[i].way, all[i].tier, out float len, out float road);
                    any |= road > 0f && road * 2f >= len;
                    if (road > most) { most = road; main = i; }
                }
            for (int i = 0; i < all.Count; i++) WholeWays(all[i].way, all[i].tier, !any && i == main);
        }

        static void RoadShare(List<Vector2> way, List<float> tier, out float len, out float road)
        {
            len = road = 0f;
            for (int i = 0; i + 1 < way.Count; i++) { float d = (way[i + 1] - way[i]).magnitude; len += d; if (tier[i] >= RoadTier) road += d; }
        }
        const float RoadTier = 2.5f;

        /// <summary>#1081: sets one way's tiers by <see cref="Ways"/>; <paramref name="main"/>: paved whatever its share of road.</summary>
        public static void WholeWays(List<Vector2> way, List<float> tier, bool main = false)
        {
            if (Ways == WayPaving.ByWear || way.Count < 2) return;
            const float Road = RoadTier, Earth = 2.4f;
            RoadShare(way, tier, out float all, out float road);
            if (road <= 0f) return;
            if (Ways == WayPaving.Whole)
            {
                bool pave = main || road * 2f >= all;
                for (int i = 0; i < tier.Count; i++) tier[i] = pave ? 3f : Mathf.Min(tier[i], Earth);
                return;
            }
            for (int i = 0; i < tier.Count;)
            {
                if (tier[i] >= Road) { i++; continue; }
                int e = i; float len = 0f;
                while (e + 1 < tier.Count && tier[e + 1] < Road) { len += (way[e + 1] - way[e]).magnitude; e++; }
                if (len < ShortGap) for (int k = i; k <= e; k++) tier[k] = 3f;
                i = e + 1;
            }
        }

        static bool AllEarth(List<Vector2> raw, HashSet<(Vector2, Vector2)> earth)
        {
            for (int i = 0; i + 1 < raw.Count; i++) earth.Add((raw[i], raw[i + 1]));
            return true;
        }

        static float DistTo(List<Vector2> line, Vector2 q)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                var ab = line[i + 1] - line[i];
                float t = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(q - line[i], ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (q - line[i] - ab * t).magnitude);
            }
            return best;
        }

        static bool OnAnother(List<List<Vector2>> lines, int index, Vector2 q)
        {
            for (int o = 0; o < lines.Count; o++) if (o != index && DistTo(lines[o], q) < HalfWidth) return true;
            return false;
        }

        /// <summary>Does another road end on this stretch?</summary>
        static bool Joined(List<List<Vector2>> lines, int index, List<Vector2> p, int from, int to)
        {
            for (int o = 0; o < lines.Count; o++)
            {
                if (o == index) continue;
                for (int i = from; i <= to; i++)
                    if ((lines[o][0] - p[i]).magnitude < HalfWidth || (lines[o][lines[o].Count - 1] - p[i]).magnitude < HalfWidth) return true;
            }
            return false;
        }

        static List<Vector2> Even(List<Vector2> line)
        {
            var r = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                int parts = Mathf.Max(1, Mathf.RoundToInt((line[i] - line[i - 1]).magnitude / Fine));
                for (int k = 1; k <= parts; k++) r.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)parts));
            }
            return r;
        }

        /// <summary>Splits the paved runs so the marked segments are earth path (every point stays in a run).</summary>
        static void ToEarth(List<PathData> paths, HashSet<(Vector2, Vector2)> earth, PathData only = null)
        {
            for (int n = paths.Count - 1; n >= 0; n--)
            {
                var path = paths[n];
                if (!path.paved || path.points == null || path.points.Length < 2 || (only != null && path != only)) continue;
                var p = path.points;
                bool Marked(int i) => earth.Contains((p[i], p[i + 1])) || earth.Contains((p[i + 1], p[i]));
                var runs = new List<PathData>(); bool any = false;
                for (int i = 0; i + 1 < p.Length;)
                {
                    bool m = Marked(i); int e = i + 1;
                    while (e + 1 < p.Length && Marked(e) == m) e++;
                    var pts = new Vector2[e - i + 1];
                    Array.Copy(p, i, pts, 0, pts.Length);
                    runs.Add(new PathData { points = pts, tier = m ? PathTier.Path : path.tier, cobbled = !m && path.cobbled, paved = !m });
                    any |= m; i = e;
                }
                if (!any) continue;
                paths.RemoveAt(n);
                paths.InsertRange(n, runs);
            }
        }
    }
}
