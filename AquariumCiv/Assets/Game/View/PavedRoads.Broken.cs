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
        /// <summary>Straight: the cut across the road (as before). Stepped: the edge steps along the stones. Scattered: a longer end with
        /// gaps in it, its last stones out of line.</summary>
        public enum EndLook { Straight, Stepped, Scattered }
        public static EndLook End = EndLook.Stepped;

        /// <summary>This many of a broken end's rows lie past the road's end, on the earth it goes on as (the road does not get much shorter).</summary>
        static int RowsPast => End == EndLook.Scattered ? 2 : 1;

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

        /// <summary>How many rows of stones break up at this end (0: it stays straight).</summary>
        static int BreakRows(Ribbon r, int end, List<Ribbon> all, Func<Vector2, bool> building)
        {
            if (End == EndLook.Straight || !(end == 0 ? r.kerbStart : r.kerbEnd) || (end == 0 ? r.clipStart : r.clipEnd)) return 0;
            int rows = End == EndLook.Scattered ? 4 : 3;
            if (r.Length < 5f * Paving.StoneD) return 0;
            float len = (rows - RowsPast + 1) * Paving.StoneD;
            for (float s = -(RowsPast + 0.5f) * Paving.StoneD; s <= len; s += 0.04f)
            {
                var q = r.Past(end == 0 ? s : r.Length - s, 0f);
                if (building != null && building(q)) return 0;               // it ends at a door
                foreach (var g in r.over) if (g.c.Edge(q) < r.hw) return 0;   // or beside a square
                foreach (var o in all) if (o != r && o.Near(q, r.hw) && o.Dist(q) < r.hw + o.hw) return 0; // or by another road
            }
            return rows;
        }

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
            bool scattered = End == EndLook.Scattered;
            for (int k = 0; k < rows; k++) // outward from the whole paving
            {
                int row = end == 0 ? inner - k : inner + k;
                float off = 0.5f * (Mathf.Abs(row) % 2);
                for (int i = 0; i <= wide; i++)
                {
                    float g0 = Mathf.Max(0f, i - off), g1 = Mathf.Min(wide, i + 1 - off);
                    float skip = R(), turn = R() - 0.5f, dx = R() - 0.5f, dy = R() - 0.5f;
                    if (g1 - g0 < 0.1f) continue;
                    float mid = (g0 + g1) * 0.5f, across = Mathf.Clamp(mid / wide * 3f - 0.5f, 0f, 2f);
                    int l0 = Mathf.Min(1, (int)across);
                    float reach = Mathf.Lerp(lane[l0], lane[l0 + 1], across - l0) * rows;
                    if (k + 0.5f > reach + 0.05f) continue;
                    if (g1 - g0 < 0.75f && k > 0) continue;                    // a half stone out there reads as a chip
                    if (scattered && k > 0 && skip < 0.22f) continue;
                    float loose = scattered ? k / (float)rows : 0.35f * k / rows; // the further out, the more it has shifted
                    const float JW = 0.045f, JD = 0.06f;                          // the shader's joints: the stone alone, no grout round it
                    float u0 = g0 + JW, u1 = g1 - JW, v0 = row + JD, v1 = row + 1 - JD;
                    var c = r.Past((v0 + v1) * 0.5f * Paving.StoneD, (u0 + u1) * 0.5f * sw - r.hw);
                    float ang = turn * 34f * loose * Mathf.Deg2Rad, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    var shift = new Vector2(dx, dy) * (0.035f * loose);
                    Vector2 P(float u, float v)
                    {
                        var d = r.Past(v * Paving.StoneD, u * sw - r.hw) - c;
                        return c + shift + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
                    }
                    stones.Add(new EndStone { a = P(u0, v0), b = P(u1, v0), c = P(u1, v1), d = P(u0, v1), ga = new(u0, v0), gb = new(u1, v0), gc = new(u1, v1), gd = new(u0, v1) });
                }
            }
            return stones;
        }
    }
}
