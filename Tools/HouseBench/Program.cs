using System; using System.IO; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
static class Program
{
    static float S(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    static int Main(string[] a)
    {
        int rc = Run(a);
        // feedback#139: every gable end found its roof (an end left waiting is never drawn)
        if (AquariumCiv.View.Pieces.GableEndsWaiting != 0) { System.Console.WriteLine($"GABLE ENDS WITHOUT A ROOF: {AquariumCiv.View.Pieces.GableEndsWaiting}"); return 1; }
        return rc;
    }

    static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "fit") return Fit.Run();
        if (a.Length > 0 && a[0] == "headroom") return Headroom.Run(); // #935: the rooms the house pieces declare against the mesh
        if (a.Length > 0 && a[0] == "church") return Church.Run(a.Length > 1 ? a[1] : null); // #923: the church looks (fit, windows, anchors; PLYs)
        if (a.Length > 0 && a[0] == "windows") return Windows.Run(); // owner 2026-12-06: back windows, gable glints, dark by day
        if (a.Length > 0 && a[0] == "trades") return Trades.Run(a); // #925: the trade buildings' fit, windows, bounds and .tri files
        if (a.Length > 0 && a[0] == "mills") return Mills.Run(a.Length > 1 ? a[1] : null); // #924: the mill looks
        if (a.Length > 0 && a[0] == "smoketan") return SmokeTan.Run(a.Length > 1 ? a[1] : null); // #878: the smokehouse and the tannery
        if (a.Length > 0 && a[0] == "market") return Market.Run(a.Length > 1 ? a[1] : null); // #922: the market looks and stalls
        string outDir = a[0]; float hw = float.Parse(a[1], CultureInfo.InvariantCulture), hd = float.Parse(a[2], CultureInfo.InvariantCulture),
            tw = float.Parse(a[3], CultureInfo.InvariantCulture), td = float.Parse(a[4], CultureInfo.InvariantCulture);
        var items = new (string n, Era e, int look, bool tav)[] { ("wattle", Era.Village, 0, false), ("frame", Era.Village, 1, false), ("jetty", Era.Town, 0, false), ("stone", Era.Town, 1, false), ("tavern_v", Era.Village, 0, true), ("tavern_t", Era.Town, 0, true) };
        var set = Environment.GetEnvironmentVariable("HB_SET") == "C" ? HouseSet.C : HouseSet.A; // tester 2026-12-04: either set
        string name = set == HouseSet.C ? "setc" : "seta";
        foreach (bool night in new[] { false, true })
        {
            var all = new MeshBuilder(1);
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                var mb = new MeshBuilder(1);
                float w = it.tav ? tw : hw, d = it.tav ? td : hd;
                Pieces.DrawHouseLook(mb, set, it.e, it.look, it.tav, w, d, 11 + i); if (!it.tav && Pieces.HomeLookFace(new PieceData { kind = PieceKind.Home, era = it.e, houseLook = it.look, w = w, d = d }, out var hf)) Console.WriteLine($"   face: front {hf.frontZ:0.000} door x {hf.doorX:0.000} y {hf.doorY:0.000} top {hf.doorTop:0.000} window x {hf.windowX:0.000} y {hf.windowY:0.000}");
                if (!night)
                {
                    Vector3 lo = Vector3.one * 99, hi = -lo; int lamps = 0;
                    foreach (var v in mb.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                    foreach (var l in mb.lamps) if (l.x > 0.5f && l.x < 1.5f) lamps++;
                    // inward-facing check: normal vs direction from the bbox centre for big faces is unreliable; just count NaN normals
                    int bad = 0; foreach (var n in mb.normals) if (float.IsNaN(n.x)) bad++;
                    Console.WriteLine($"{it.n,-12} lot {w:0.00}x{d:0.00}  tris {mb.TriangleCount,5}  x [{lo.x:0.000},{hi.x:0.000}] y [{lo.y:0.000},{hi.y:0.000}] z [{lo.z:0.000},{hi.z:0.000}]  lampTris {lamps / 3} nan {bad}");
                }
                float off = (i - 2.5f) * 0.82f;
                int o = all.verts.Count;
                for (int v = 0; v < mb.verts.Count; v++)
                {
                    all.verts.Add(mb.verts[v] + new Vector3(off, 0, 0)); all.normals.Add(mb.normals[v]);
                    var c = mb.colors[v]; var l = mb.lamps[v];
                    if (night) { if (l.x > 0.5f && l.x < 1.5f) c = new Color(c.r * 4.5f, c.g * 0.78f * 4.5f, c.b * 0.45f * 4.5f); else c = new Color(c.r * 0.25f, c.g * 0.28f, c.b * 0.4f); }
                    all.colors.Add(c); all.lamps.Add(l);
                }
                foreach (int t in mb.tris) all.tris.Add(t + o);
            }
            // PLY in Blender space: (x, z, y); the mirror flips winding, so each triangle is written reversed
            using var f = new StreamWriter(Path.Combine(outDir, name + (night ? "-night.ply" : ".ply")));
            f.WriteLine("ply\nformat ascii 1.0\nelement vertex " + all.verts.Count + "\nproperty float x\nproperty float y\nproperty float z\nproperty uchar red\nproperty uchar green\nproperty uchar blue\nelement face " + all.tris.Count / 3 + "\nproperty list uchar int vertex_indices\nend_header");
            for (int v = 0; v < all.verts.Count; v++)
            {
                var p = all.verts[v]; var c = all.colors[v];
                int R(float x) => Mathf.Clamp(Mathf.RoundToInt(S(Mathf.Clamp01(x)) * 255f), 0, 255);
                f.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5}", p.x, p.z, p.y, R(c.r), R(c.g), R(c.b)));
            }
            for (int t = 0; t < all.tris.Count; t += 3) f.WriteLine($"3 {all.tris[t]} {all.tris[t + 2]} {all.tris[t + 1]}");
        }
        return 0;
    }
}
