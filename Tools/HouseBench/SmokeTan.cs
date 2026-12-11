using System; using System.IO; using System.Collections.Generic; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim.Settle; using AquariumCiv.Life;
/// <summary>`HouseBench smoketan [outDir]` (#878): the town's smokehouse B and tannery B (View/PiecesSmokeTan.cs) offline, in sets A and C: triangles
/// and vertices (the trade buildings' 5500, Pieces.TownTradeVertexBudget), bounds, how far each reaches past its lot on every corner of the lot sizes Encyclopedia gives it
/// (0.44-0.48 x 0.38-0.42), the windows (dark by day, lit at night), and the B91.11 spots (Life/SmokeTanSpots) inside the lot. With an outDir:
/// smoke.ply / tan.ply laid out as smoketan.py's "front" scene (set A at x -0.39, set C at +0.39, each turned 30 degrees, on the design lot
/// 0.46 x 0.40), and -night twins, for render-smoketan.py beside the approved renders.</summary>
static class SmokeTan
{
    const float Margin = 0.004f;
    static float S(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    static MeshBuilder Draw(Pieces.SmokeTanLook look, HouseSet set, float w, float d) { var mb = new MeshBuilder(1); Pieces.DrawSmokeTan(mb, look, set, w, d, 11); return mb; }

    static float Past(MeshBuilder mb, float w, float d, out Vector3 at)
    {
        float worst = -1f; at = default;
        foreach (var v in mb.verts)
        {
            float p = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(-d / 2f - v.z, v.z - d / 2f));
            if (p > worst) { worst = p; at = v; }
        }
        return worst;
    }

    static int Windows(MeshBuilder mb, List<string> fails, string what)
    {
        int n = 0;
        for (int i = 0; i < mb.verts.Count; i++)
        {
            if (!(mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) || mb.uvs[i].y > 0f) continue;
            n++;
            if (Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) > 1e-5f) { fails.Add($"{what}: a window glows by day"); return n; }
            var c = mb.colors[i];
            if (0.299f * S(c.r) + 0.587f * S(c.g) + 0.114f * S(c.b) >= 0.32f) { fails.Add($"{what}: a window is pale by day at {mb.verts[i]}"); return n; }
        }
        if (n == 0) fails.Add($"{what}: no window lights at night");
        return n / 3;
    }

    public static int Run(string outDir)
    {
        var fails = new List<string>();
        foreach (var look in new[] { Pieces.SmokeTanLook.Smokehouse, Pieces.SmokeTanLook.Tannery })
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
            {
                string what = $"{look} {set}";
                var one = Draw(look, set, SmokeTanSpots.DesignW, SmokeTanSpots.DesignD);
                Vector3 lo = Vector3.one * 99, hi = -lo; foreach (var v in one.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                float worst = -1f;
                foreach (float w in new[] { 0.44f, 0.46f, 0.48f }) foreach (float d in new[] { 0.38f, 0.40f, 0.42f })
                { float p = Past(Draw(look, set, w, d), w, d, out var at); worst = Mathf.Max(worst, p); if (p > Margin) fails.Add($"{what} on {w}x{d}: {F(p)} past at {at}"); }
                int wins = Windows(one, fails, what);
                int lamps = 0; for (int i = 0; i < one.verts.Count; i++) if (one.lamps[i].x > 0.5f && one.lamps[i].x < 1.5f) lamps++;
                Console.WriteLine($"  {what}: tris {one.TriangleCount}, verts {one.VertexCount}; x [{F(lo.x)},{F(hi.x)}] y [{F(lo.y)},{F(hi.y)}] z [{F(lo.z)},{F(hi.z)}]; worst past {F(worst)}; window tris {wins}, lamp verts {lamps}");
                if (one.VertexCount > 5500) fails.Add($"{what}: {one.VertexCount} vertices, over the trade buildings' budget 5500 (Pieces.TownTradeVertexBudget)");
            }
        foreach (SmokeTanSpots.Smoke s in Enum.GetValues(typeof(SmokeTanSpots.Smoke))) Spot("smokehouse " + s, SmokeTanSpots.Of(s), fails);
        foreach (SmokeTanSpots.Tan s in Enum.GetValues(typeof(SmokeTanSpots.Tan))) Spot("tannery " + s, SmokeTanSpots.Of(s), fails);
        foreach (var f in fails) Console.WriteLine("FAIL " + f);
        Console.WriteLine(fails.Count == 0 ? "all good" : $"{fails.Count} problems");
        if (outDir != null)
        {
            Ply(Path.Combine(outDir, "smoke"), Pieces.SmokeTanLook.Smokehouse);
            Ply(Path.Combine(outDir, "tan"), Pieces.SmokeTanLook.Tannery);
        }
        return fails.Count == 0 ? 0 : 1;
    }

    static void Spot(string what, SmokeTanSpots.Spot s, List<string> fails)
    {
        float hw = SmokeTanSpots.DesignW / 2f, hd = SmokeTanSpots.DesignD / 2f;
        if (Mathf.Abs(s.x) > hw || Mathf.Abs(s.z) > hd) fails.Add($"{what}: stands at ({F(s.x)}, {F(s.z)}), off the lot");
    }

    /// <summary>smoketan.py's front scene: set A at x -0.39, set C at +0.39 (Blender x), each turned rotm(z=30) about its middle; a PLY in
    /// Blender space ((x, z, y), each triangle reversed) and its night twin (lamps warm, embers bright, the rest dark).</summary>
    static void Ply(string stem, Pieces.SmokeTanLook look)
    {
        foreach (bool night in new[] { false, true })
        {
            var all = new MeshBuilder(1);
            for (int i = 0; i < 2; i++)
            {
                var mb = Draw(look, i == 0 ? HouseSet.A : HouseSet.C, SmokeTanSpots.DesignW, SmokeTanSpots.DesignD);
                float ox = (i - 0.5f) * 0.78f, a = 30f * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                int o = all.verts.Count;
                for (int v = 0; v < mb.verts.Count; v++)
                {
                    var p = mb.verts[v]; // game (x, y up, z back): Blender's rotm(z=30) turns (x, z) as (x, y)
                    all.verts.Add(new Vector3(p.x * c - p.z * s + ox, p.y, p.x * s + p.z * c));
                    var col = mb.colors[v]; var l = mb.lamps[v]; float glow = mb.uvs[v].y;
                    if (night) { if (l.x > 0.5f && l.x < 1.5f) col = new Color(1f, 0.78f, 0.45f); else if (glow > 0.5f) col = new Color(1f, 0.6f, 0.3f); else col = new Color(col.r * 0.25f, col.g * 0.28f, col.b * 0.4f); }
                    all.colors.Add(col);
                }
                foreach (int t in mb.tris) all.tris.Add(t + o);
            }
            using var f = new StreamWriter(stem + (night ? "-night.ply" : ".ply"));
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
}
