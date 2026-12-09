using System; using System.IO; using System.Globalization; using System.Collections.Generic; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench church [outDir]` (#923): the four church looks (View/PiecesChurch.cs) on every church lot size: the new lot's corners
/// (Encyclopedia 0.50-0.54 x 0.74-0.78), an old save's (0.42-0.46 x 0.70-0.76) and the design's own (0.44 x 0.73). Prints triangles, the
/// bounds, how far anything reaches past the lot (only the Norman tower's door lantern may, over the square, high and thin), the lamp faces
/// (#896 windows) and the anchors (door, bunting tie, top, bell, graves) per look. With an outDir it writes church.ply / church-night.ply:
/// the four looks on the 0.52 x 0.76 lot, village then town, A then C, 0.8 u apart (render.py's views churchrow, church0..3).</summary>
static class Church
{
    static readonly (float w, float d)[] Lots = { (0.52f, 0.76f), (0.50f, 0.74f), (0.54f, 0.78f), (0.50f, 0.78f), (0.54f, 0.74f), (0.42f, 0.70f), (0.46f, 0.76f), (0.44f, 0.73f) };
    /// <summary>The fit rule (View/Tests/ChurchLookFitTests): a jittered vertex; the lantern over the square: this far, above this, this thin.</summary>
    const float Margin = 0.004f, LanternOver = 0.06f, LanternAbove = 0.12f, LanternWidth = 0.05f;

    public static int Run(string outDir)
    {
        int bad = 0;
        foreach (ChurchLook look in Enum.GetValues(typeof(ChurchLook)))
        {
            foreach (var (w, d) in Lots)
            {
                var mb = new MeshBuilder(1);
                Pieces.DrawChurchLook(mb, look, w, d, 11);
                Vector3 lo = Vector3.one * 99, hi = -lo; float worst = 0f; Vector3 at = default; float overLo = 99f, overHi = -99f;
                foreach (var v in mb.verts)
                {
                    lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v);
                    if (v.y < 0.001f) continue;
                    float side = Mathf.Max(-w / 2f - v.x, v.x - w / 2f), back = v.z - d / 2f, front = -d / 2f - v.z;
                    if (front > Margin && front <= LanternOver && v.y > LanternAbove) { overLo = Mathf.Min(overLo, v.x); overHi = Mathf.Max(overHi, v.x); front = 0f; }
                    float past = Mathf.Max(side, Mathf.Max(back, front));
                    if (past > worst) { worst = past; at = v; }
                }
                int lampTris = 0, dayLit = 0;
                for (int t = 0; t < mb.tris.Count; t += 3)
                {
                    int i = mb.tris[t];
                    if (mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) lampTris++;
                    if (mb.uvs[i].y == MeshBuilder.DayDark && Lum(mb.colors[i]) > 0.25f) dayLit++; // a window that isn't dark by day
                }
                int nan = 0; foreach (var n in mb.normals) if (float.IsNaN(n.x)) nan++;
                // the visible bell (ChurchLookFitTests.EveryLookShowsItsBell): bronze-hued vertices near the look's bell spot
                var lb = MeshBuilder.Linear(Color.LerpUnclamped(Palette.Flowers[1], Palette.Bark, 0.45f));
                var sp = ChurchLooks.SpecOf(look); ChurchLooks.Fit(w, d, out float bk, out float bsx);
                var bell = new Vector3(sp.bellX * bk * bsx, sp.bellZ * bk, sp.bellY * bk); int bellV = 0;
                for (int i = 0; i < mb.verts.Count; i++)
                {
                    var c = mb.colors[i];
                    if (c.r < 1e-4f || Mathf.Abs(c.g / c.r - lb.g / lb.r) > 0.06f || Mathf.Abs(c.b / c.r - lb.b / lb.r) > 0.06f) continue;
                    if (Mathf.Abs(mb.verts[i].y - bell.y) < 0.05f && new Vector2(mb.verts[i].x - bell.x, mb.verts[i].z - bell.z).magnitude < 0.12f) bellV++;
                }
                string fail = worst > Margin ? $"  PAST {worst:0.000} at ({at.x:0.000},{at.y:0.000},{at.z:0.000})" : "";
                if (overHi - overLo > LanternWidth) fail += $"  OVER-WIDE {overHi - overLo:0.000}";
                if (dayLit > 0) fail += $"  DAY-LIT {dayLit}";
                if (nan > 0) fail += $"  NaN {nan}";
                if (bellV <= 8) fail += $"  NO-BELL {bellV}";
                if (fail.Length > 0) bad++;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-9} lot {1:0.00}x{2:0.00}  tris {3,5}  x [{4:0.000},{5:0.000}] y [{6:0.000},{7:0.000}] z [{8:0.000},{9:0.000}]  lampTris {10}{11}",
                    look, w, d, mb.TriangleCount, lo.x, hi.x, lo.y, hi.y, lo.z, hi.z, lampTris, fail));
            }
            var s = ChurchLooks.SpecOf(look);
            ChurchLooks.Fit(0.52f, 0.76f, out float k, out float sx);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   anchors on 0.52x0.76 (k {0:0.000}, sx {1:0.000}): door face z {2:0.000} w {3:0.000} h {4:0.000} back {5:0.000}; garland y {6:0.000}; bunting face z {7:0.000} half {8:0.000} top {9:0.000}; top y {10:0.000}; bell ({11:0.000},{12:0.000},{13:0.000}); graves {14}",
                k, sx, s.doorY * k, s.doorW * k * sx, s.doorH * k, ChurchLooks.DoorBack(look, 0.52f, 0.76f), s.garlandZ * k, s.buntY * k, s.buntHalf * k * sx, s.buntTop * k, s.topZ * k, s.bellX * k * sx, s.bellZ * k, s.bellY * k, s.graves.Length / 2));
        }
        if (outDir != null) WritePly(outDir);
        Console.WriteLine(bad == 0 ? "church: every look fits every lot" : $"church: {bad} failing");
        return bad == 0 ? 0 : 1;
    }

    static float Lum(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
    static float S(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;

    static void WritePly(string outDir)
    {
        var order = new[] { ChurchLook.AVillage, ChurchLook.ATown, ChurchLook.CVillage, ChurchLook.CTown };
        foreach (bool night in new[] { false, true })
        {
            var all = new MeshBuilder(1);
            for (int i = 0; i < order.Length; i++)
            {
                var mb = new MeshBuilder(1);
                Pieces.DrawChurchLook(mb, order[i], 0.52f, 0.76f, 11 + i);
                // the lot's outline, faint, on the ground (as church.py's renders)
                float off = (i - 1.5f) * 0.8f;
                int o = all.verts.Count;
                for (int v = 0; v < mb.verts.Count; v++)
                {
                    all.verts.Add(mb.verts[v] + new Vector3(off, 0, 0)); all.normals.Add(mb.normals[v]);
                    var c = mb.colors[v]; var l = mb.lamps[v];
                    if (night) { if (l.x > 0.5f && l.x < 1.5f) c = mb.uvs[v].y == MeshBuilder.DayDark ? new Color(1f, 0.85f, 0.54f) * 1.1f : new Color(c.r * 4.5f, c.g * 0.78f * 4.5f, c.b * 0.45f * 4.5f); else c = new Color(c.r * 0.25f, c.g * 0.28f, c.b * 0.4f); }
                    all.colors.Add(c); all.lamps.Add(l); all.uvs.Add(mb.uvs[v]);
                }
                foreach (int t in mb.tris) all.tris.Add(t + o);
                Outline(all, off, 0.52f, 0.76f);
            }
            using var f = new StreamWriter(Path.Combine(outDir, night ? "church-night.ply" : "church.ply"));
            f.WriteLine("ply\nformat ascii 1.0\nelement vertex " + all.verts.Count + "\nproperty float x\nproperty float y\nproperty float z\nproperty uchar red\nproperty uchar green\nproperty uchar blue\nelement face " + all.tris.Count / 3 + "\nproperty list uchar int vertex_indices\nend_header");
            for (int v = 0; v < all.verts.Count; v++)
            {
                var p = all.verts[v]; var c = all.colors[v];
                int R(float x) => Mathf.Clamp(Mathf.RoundToInt(S(Mathf.Clamp01(x)) * 255f), 0, 255);
                f.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5}", p.x, p.z, p.y, R(c.r), R(c.g), R(c.b)));
            }
            for (int t = 0; t < all.tris.Count; t += 3) f.WriteLine($"3 {all.tris[t]} {all.tris[t + 2]} {all.tris[t + 1]}");
        }
    }

    /// <summary>The lot's outline as thin flat strips on the ground (wound up).</summary>
    static void Outline(MeshBuilder all, float off, float w, float d)
    {
        var col = MeshBuilder.Linear(new Color(0.62f, 0.66f, 0.42f));
        void Strip(Vector3 a, Vector3 b)
        {
            var dir = (b - a).normalized; var n = new Vector3(-dir.z, 0, dir.x) * 0.004f; var y = new Vector3(0, 0.002f, 0);
            Vector3 p0 = a - n + y, p1 = a + n + y, p2 = b + n + y, p3 = b - n + y;
            int i = all.verts.Count;
            foreach (var p in new[] { p0, p1, p2, p3 }) { all.verts.Add(p + new Vector3(off, 0, 0)); all.normals.Add(Vector3.up); all.colors.Add(col); all.lamps.Add(Vector2.zero); all.uvs.Add(Vector2.zero); }
            all.tris.Add(i); all.tris.Add(i + 1); all.tris.Add(i + 2); all.tris.Add(i); all.tris.Add(i + 2); all.tris.Add(i + 3);
            all.tris.Add(i); all.tris.Add(i + 2); all.tris.Add(i + 1); all.tris.Add(i); all.tris.Add(i + 3); all.tris.Add(i + 2);
        }
        float hw = w / 2f, hd = d / 2f;
        Strip(new Vector3(-hw, 0, -hd), new Vector3(hw, 0, -hd)); Strip(new Vector3(hw, 0, -hd), new Vector3(hw, 0, hd));
        Strip(new Vector3(hw, 0, hd), new Vector3(-hw, 0, hd)); Strip(new Vector3(-hw, 0, hd), new Vector3(-hw, 0, -hd));
    }
}
