using System;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #861 (B83.0): a paved square as its own thin slab over the ground (the church square): a rounded-rectangle outline square to its lot,
    /// a grout-coloured base that follows the terrain (every vertex sampled, lifted <see cref="BaseLift"/>), a short kerb skirt down into the
    /// ground so it never floats on a slope, and staggered stones a few millimetres proud of the grout. About 400 triangles, built into the
    /// ground chunk like a bridge. The <see cref="ClearingData"/> under it only keeps grass, props and paths off.
    /// </summary>
    public static class Paving
    {
        /// <summary>The grout's and the stones' height over the ground; people stand on <see cref="Top"/>.</summary>
        public const float BaseLift = 0.01f, Top = 0.015f;
        const float Skirt = 0.025f, StoneD = 0.075f, StoneW = 0.1f, Gap = 0.009f, CornerSegs = 5, Rings = 5;

        public static void Build(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color grout, Color light)
        {
            if (!c.Rect) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            float r = c.yaw * Mathf.Deg2Rad;
            Vector2 a = new(Mathf.Cos(r), -Mathf.Sin(r)), f = new(-Mathf.Sin(r), -Mathf.Cos(r));
            Vector3 W(float u, float v, float lift)
            {
                float x = c.centre.x + a.x * u + f.x * v, z = c.centre.y + a.y * u + f.y * v;
                return new Vector3(x, ground(x, z) + lift, z);
            }
            var down = Vector3.down * 10f;

            // the outline, counter-clockwise in (u, v)
            float hw = c.halfW, hd = c.halfD, k = c.corner;
            var outline = new System.Collections.Generic.List<Vector2>();
            Vector2[] centres = { new(hw - k, hd - k), new(-hw + k, hd - k), new(-hw + k, -hd + k), new(hw - k, -hd + k) };
            for (int q = 0; q < 4; q++)
                for (int s = 0; s <= CornerSegs; s++)
                {
                    float t = (q + s / (float)CornerSegs) * Mathf.PI * 0.5f;
                    outline.Add(centres[q] + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * k);
                }
            int n = outline.Count;

            // the base: rings of the outline scaled in, each vertex on the ground
            Vector3 centre = W(0f, 0f, BaseLift);
            for (int i = 0; i < n; i++)
            {
                Vector2 o0 = outline[i], o1 = outline[(i + 1) % n];
                Vector3 In(Vector2 o, int ring) { float s = ring / (float)Rings; return W(o.x * s, o.y * s, BaseLift); }
                mb.TriOut(centre, In(o0, 1), In(o1, 1), centre + down, grout);
                for (int ring = 1; ring < Rings; ring++)
                    mb.QuadOut(In(o0, ring), In(o0, ring + 1), In(o1, ring + 1), In(o1, ring), centre + down, grout);
                // the kerb: straight down into the ground from the edge
                Vector3 e0 = W(o0.x, o0.y, BaseLift), e1 = W(o1.x, o1.y, BaseLift);
                var mid = (e0 + e1) * 0.5f; var inward = centre - mid; inward.y = 0f;
                mb.QuadOut(e0, e1, e1 + Vector3.down * Skirt, e0 + Vector3.down * Skirt, mid + inward.normalized * 0.05f, grout);
            }

            // the stones: rows across the square, every other row offset half a stone; only whole stones inside the outline
            int rows = Mathf.FloorToInt(2f * hd / StoneD);
            float v0 = -rows * StoneD * 0.5f;
            for (int j = 0; j < rows; j++)
            {
                float va = v0 + j * StoneD + Gap * 0.5f, vb = v0 + (j + 1) * StoneD - Gap * 0.5f;
                float off = (j & 1) == 0 ? 0f : StoneW * 0.5f;
                for (float u = -hw - StoneW + off; u < hw; u += StoneW)
                {
                    float ua = u + Gap * 0.5f, ub = u + StoneW - Gap * 0.5f;
                    if (!Inside(c, ua, va) || !Inside(c, ub, va) || !Inside(c, ub, vb) || !Inside(c, ua, vb)) continue;
                    float h = Land.Hash3(Mathf.RoundToInt(u * 100f), j, 861);
                    var col = Color.Lerp(stone, light, h * 0.55f);
                    Vector3 p0 = W(ua, va, Top), p1 = W(ub, va, Top), p2 = W(ub, vb, Top), p3 = W(ua, vb, Top);
                    mb.QuadOut(p0, p1, p2, p3, (p0 + p2) * 0.5f + down, col);
                }
            }
            mb.M = keep;
        }

        /// <summary>A point in the paving's own frame (u across, v toward the front) is a stone's gap or more inside the outline.</summary>
        static bool Inside(ClearingData c, float u, float v)
        {
            float k = c.corner, m = Gap;
            float qx = Mathf.Abs(u) - (c.halfW - k), qz = Mathf.Abs(v) - (c.halfD - k);
            float sd = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qz, 0f) * Mathf.Max(qz, 0f)) + Mathf.Min(Mathf.Max(qx, qz), 0f) - k;
            return sd < -m;
        }
    }
}
