using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1094 (owner 2026-12-22: "can't the road end in a normal way? a few tiles miss, and then the cut isn't completely linear"): where a
    /// paved road gives way to earth its last rows break up: whole stones, fewer toward the end, one side further than the other. An end on
    /// a square, another road, a wall or a channel stays straight.
    /// </summary>
    public static partial class PavedRoads
    {
        /// <summary>Straight: the cut across the road (as before; for the shots). Broken (the owner's mix of two looks, 2026-12-22): the edge steps
        /// back row by row, and past it a stone or two lies loose on the earth, apart and a little crooked.</summary>
        public enum EndLook { Straight, Broken }
        public static EndLook End = EndLook.Broken;

        /// <summary>The stepped rows, how many of them lie past the road's end (so it gets little shorter), and the loose stones beyond.</summary>
        const int StepRows = 3, RowsPast = 1, LooseMost = 2;

        /// <summary>One stone of a broken end: its corners (box x, z) and theirs in the road's stone grid.</summary>
        public struct EndStone { public Vector2 a, b, c, d, ga, gb, gc, gd; }

        public sealed partial class Ribbon
        {
            /// <summary>Where the unbroken paving starts and stops along the road: whole rows.</summary>
            public float BaseFrom => breakStart == 0 ? 0f : (breakStart - RowsPast) * Paving.StoneD;
            public float BaseTo => breakEnd == 0 ? Length : (Mathf.Floor(Length / Paving.StoneD + 0.02f) - breakEnd + RowsPast) * Paving.StoneD;

            /// <summary><see cref="At"/>, going straight on past the ends.</summary>
            public Vector2 Past(float along, float t)
            {
                if (along >= 0f && along <= Length) return At(along, t);
                float end = along < 0f ? 0f : Length, d = Mathf.Min(0.05f, Length);
                var dir = (At(end, 0f) - At(along < 0f ? d : Length - d, 0f)).normalized;
                return At(end, t) + dir * Mathf.Abs(along - end);
            }
        }

        /// <summary>How many rows of stones break up at this end (0: it stays straight), and how many loose stones have room beyond.</summary>
        static int BreakRows(Ribbon r, int end, List<Ribbon> all, Func<Vector2, bool> building, out int loose)
        {
            loose = 0;
            if (End == EndLook.Straight || !(end == 0 ? r.kerbStart : r.kerbEnd) || (end == 0 ? r.clipStart : r.clipEnd)) return 0;
            if (r.Length < 5f * Paving.StoneD) return 0;
            bool Free(float s)
            {
                var q = r.Past(end == 0 ? s : r.Length - s, 0f);
                if (building != null && building(q)) return false;             // it ends at a door
                foreach (var g in r.over) if (g.c.Edge(q) < r.hw) return false; // or beside a square
                foreach (var o in all) if (o != r && o.Near(q, r.hw) && o.Dist(q) < r.hw + o.hw) return false; // or by another road
                return true;
            }
            for (float s = -(RowsPast + 0.5f) * Paving.StoneD; s <= (StepRows - RowsPast + 1) * Paving.StoneD; s += 0.04f) if (!Free(s)) return 0;
            while (loose < LooseMost && Free(-(RowsPast + LooseAt(loose) + 0.5f) * Paving.StoneD) && Free(-(RowsPast + LooseAt(loose) + 1.2f) * Paving.StoneD)) loose++;
            return StepRows;
        }

        /// <summary>How far past the last stepped row a loose stone lies, in rows: a gap you see, then a wider one.</summary>
        static float LooseAt(int n) => n == 0 ? 0.55f : 2.1f;

        /// <summary>How far each of the road's three lanes of stones runs into the broken rows, as a share of them.</summary>
        static readonly float[][] Lanes =
        {
            new[] { 1f, 0.67f, 0.34f }, new[] { 0.34f, 0.67f, 1f }, new[] { 0.34f, 1f, 0.67f }, new[] { 0.67f, 1f, 0.34f }, new[] { 1f, 0.34f, 0.67f }, new[] { 0.67f, 0.34f, 1f },
        };

        /// <summary>The stones of a broken end (0 the start, 1 the end); the same every time for the same end.</summary>
        public static List<EndStone> EndStones(Ribbon r, int end)
        {
            var stones = new List<EndStone>();
            int rows = end == 0 ? r.breakStart : r.breakEnd;
            if (rows == 0) return stones;
            var tip = r.p[end == 0 ? 0 : r.p.Length - 1];
            var rng = new System.Random(Mathf.RoundToInt(tip.x * 500f) * 7919 + Mathf.RoundToInt(tip.y * 500f)); // where it lies: moves with nothing else
            float R() => (float)rng.NextDouble();
            var lane = Lanes[rng.Next(Lanes.Length)];
            int wide = Mathf.Max(2, Mathf.RoundToInt(2f * r.hw / Paving.StoneW));
            float sw = 2f * r.hw / wide;
            int inner = end == 0 ? rows - RowsPast - 1 : Mathf.RoundToInt(r.BaseTo / Paving.StoneD);
            // the whole stone at (u0..u1, v0..v1) of the grid, turned and shifted
            void Lay(float u0, float u1, float v0, float v1, float degrees, Vector2 shift)
            {
                var c = r.Past((v0 + v1) * 0.5f * Paving.StoneD, (u0 + u1) * 0.5f * sw - r.hw);
                float cs = Mathf.Cos(degrees * Mathf.Deg2Rad), sn = Mathf.Sin(degrees * Mathf.Deg2Rad);
                Vector2 P(float u, float v)
                {
                    var d = r.Past(v * Paving.StoneD, u * sw - r.hw) - c;
                    return c + shift + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
                }
                stones.Add(new EndStone { a = P(u0, v0), b = P(u1, v0), c = P(u1, v1), d = P(u0, v1), ga = new(u0, v0), gb = new(u1, v0), gc = new(u1, v1), gd = new(u0, v1) });
            }
            const float JW = 0.02f, JD = 0.025f; // less than the shader's joint: a line of grout stays on the stone's rim, so the gap is no black slit
            for (int k = 0; k < rows; k++) // outward from the whole paving
            {
                int row = end == 0 ? inner - k : inner + k;
                float off = 0.5f * (Mathf.Abs(row) % 2);
                for (int i = 0; i <= wide; i++)
                {
                    float g0 = Mathf.Max(0f, i - off), g1 = Mathf.Min(wide, i + 1 - off);
                    float turn = R() - 0.5f, dx = R() - 0.5f, dy = R() - 0.5f;
                    if (g1 - g0 < 0.1f) continue;
                    float mid = (g0 + g1) * 0.5f, across = Mathf.Clamp(mid / wide * 3f - 0.5f, 0f, 2f);
                    int l0 = Mathf.Min(1, (int)across);
                    if (k + 0.5f > Mathf.Lerp(lane[l0], lane[l0 + 1], across - l0) * rows + 0.05f) continue;
                    if (g1 - g0 < 0.75f && k > 0) continue; // a half stone out there reads as a chip
                    float shifted = 0.3f * k / rows;         // the further out, the more it has moved
                    float open = k == 0 ? 0f : 1f; // the first row has not moved: its stones touch, with the road's own joints
                    Lay(g0 + JW * open, g1 - JW * open, row + JD * open, row + 1 - JD * open, turn * 34f * shifted, new Vector2(dx, dy) * (0.03f * shifted));
                }
            }
            // the loose ones: the first off the longest lane's tip, the second to the other side of it
            int far = System.Array.IndexOf(lane, 1f), loose = end == 0 ? r.looseStart : r.looseEnd;
            for (int n = 0; n < loose; n++)
            {
                float turn = (R() < 0.5f ? -1f : 1f) * (9f + 12f * R()), side = R();
                float at = n == 0 ? far + (far == 0 ? 0.35f : far == 2 ? -0.35f : side < 0.5f ? -0.4f : 0.4f) : far == 0 ? 1.1f + 0.5f * side : far == 2 ? 0.4f + 0.5f * side : side < 0.5f ? 0.3f : 1.7f;
                float u = Mathf.Clamp((at + 0.5f) / 3f * wide, 0.62f, wide - 0.62f), v = rows + LooseAt(n) + 0.15f * R();
                v = end == 0 ? inner + 1 - v - 1f : inner + v;
                // the grid of a whole stone (the pattern repeats every two rows, half a stone aside), wherever it lies
                int before = stones.Count;
                Lay(u - 0.5f + JW, u + 0.5f - JW, v + JD, v + 1f - JD, turn, Vector2.zero);
                var st = stones[before]; float gr = 100f + 2f * n, gu = 3f * n;
                st.ga = new(gu + JW, gr + JD); st.gb = new(gu + 1f - JW, gr + JD); st.gc = new(gu + 1f - JW, gr + 1f - JD); st.gd = new(gu + JW, gr + 1f - JD);
                stones[before] = st;
            }
            return stones;
        }
    }
}
