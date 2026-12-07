using System; using System.IO; using System.Collections.Generic; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench trades` (#925): the trade buildings (View/PiecesTrades.cs) offline. The town workshops' yards are PiecesTown's (not
/// compiled here): only their houses are checked. The EditMode twin is View/Tests/TradeLookTests.
///   trades fit       every design on the corners of its kind's lot range (Encyclopedia): how far it reaches past the lot (rule: 0.004)
///   trades windows   every design: a back window, every window dark by day (set A's horn pane excepted)
///   trades measure   each fitted design's bounds in houses.py's space (for PiecesTrades.SizeOf)
///   trades tri DIR   each design as a .tri file (Blender axes; the civic bench's format) for F:/GameDev-media/building-looks/trades/port.py,
///                    plus counts.csv
/// </summary>
static class Trades
{
    public static readonly (string n, PieceKind k, Era e, HouseSet s, int opt, Pieces.Trade t)[] All =
    {
        ("shopA1", PieceKind.Shop, Era.Town, HouseSet.A, 0, 0), ("shopA2", PieceKind.Shop, Era.Town, HouseSet.A, 1, 0),
        ("shopC1", PieceKind.Shop, Era.Town, HouseSet.C, 0, 0), ("shopC2", PieceKind.Shop, Era.Town, HouseSet.C, 1, 0),
        ("bakeryA1", PieceKind.Bakery, Era.Town, HouseSet.A, 0, 0), ("bakeryA2", PieceKind.Bakery, Era.Town, HouseSet.A, 1, 0),
        ("bakeryC1", PieceKind.Bakery, Era.Town, HouseSet.C, 0, 0), ("bakeryC2", PieceKind.Bakery, Era.Town, HouseSet.C, 1, 0),
        ("guildhall", PieceKind.Guildhall, Era.Town, HouseSet.A, 0, 0),
        ("smithy-vil", PieceKind.Smithy, Era.Village, HouseSet.A, 0, 0), ("smithy-town", PieceKind.Smithy, Era.Town, HouseSet.A, 0, 0),
        ("weaverA", PieceKind.Workshop, Era.Town, HouseSet.A, 0, Pieces.Trade.Weaver), ("tannerA", PieceKind.Workshop, Era.Town, HouseSet.A, 0, Pieces.Trade.Tanner),
        ("cooperA", PieceKind.Workshop, Era.Town, HouseSet.A, 0, Pieces.Trade.Cooper), ("weaverC", PieceKind.Workshop, Era.Town, HouseSet.C, 0, Pieces.Trade.Weaver),
        ("tannerC", PieceKind.Workshop, Era.Town, HouseSet.C, 0, Pieces.Trade.Tanner), ("cooperC", PieceKind.Workshop, Era.Town, HouseSet.C, 0, Pieces.Trade.Cooper),
        ("vshopA", PieceKind.Shop, Era.Village, HouseSet.A, 0, 0), ("vshopC", PieceKind.Shop, Era.Village, HouseSet.C, 0, 0),
        ("vbakeryA", PieceKind.Bakery, Era.Village, HouseSet.A, 0, 0), ("vbakeryC", PieceKind.Bakery, Era.Village, HouseSet.C, 0, 0),
        ("vworkshopA", PieceKind.Workshop, Era.Village, HouseSet.A, 0, 0), ("vworkshopC", PieceKind.Workshop, Era.Village, HouseSet.C, 0, 0),
        ("vguildA", PieceKind.Guildhall, Era.Village, HouseSet.A, 0, 0), ("vguildC", PieceKind.Guildhall, Era.Village, HouseSet.C, 0, 0),
    };

    /// <summary>Encyclopedia's lot ranges (w min, w max, d min, d max) per kind (keep in step with Sim/Settle/Encyclopedia.cs).</summary>
    public static (float w0, float w1, float d0, float d1) Range(PieceKind k) => k switch
    {
        PieceKind.Shop => (0.36f, 0.4f, 0.34f, 0.38f),
        PieceKind.Bakery => (0.44f, 0.48f, 0.4f, 0.44f),
        PieceKind.Guildhall => (0.5f, 0.54f, 0.44f, 0.5f),
        _ => (0.4f, 0.44f, 0.38f, 0.42f), // smithy, workshop
    };

    /// <summary>The research's lot for each kind (the renders' size).</summary>
    public static (float w, float d) Lot(PieceKind k) => k switch
    {
        PieceKind.Shop => (0.38f, 0.36f), PieceKind.Bakery => (0.46f, 0.42f), PieceKind.Guildhall => (0.52f, 0.47f), _ => (0.42f, 0.40f),
    };

    static MeshBuilder Draw((string n, PieceKind k, Era e, HouseSet s, int opt, Pieces.Trade t) it, float w, float d, int seed = 11)
    {
        var mb = new MeshBuilder(1);
        Pieces.DrawTradeLook(mb, it.k, it.e, it.s, it.opt, w, d, seed, it.t);
        return mb;
    }

    public static int Run(string[] a)
    {
        string mode = a.Length > 1 ? a[1] : "fit";
        return mode switch { "windows" => WindowsRun(), "measure" => Measure(), "tri" => Tri(a[2]), "faces" => Faces(), "where" => Where(a[2], float.Parse(a[3], CultureInfo.InvariantCulture), float.Parse(a[4], CultureInfo.InvariantCulture)), _ => FitRun() };
    }

    static int FitRun()
    {
        int bad = 0;
        foreach (var it in All)
        {
            var r = Range(it.k);
            foreach (float w in new[] { r.w0, r.w1 })
                foreach (float d in new[] { r.d0, r.d1 })
                {
                    var mb = Draw(it, w, d);
                    float worst = 0f; Vector3 at = default;
                    foreach (var v in mb.verts)
                    {
                        if (v.y < 0.001f) continue;
                        float front = -d / 2f - v.z;
                        if (it.k == PieceKind.Guildhall && v.y > Pieces.SpireAbove && front <= Pieces.SpireOverStreet) front = 0f; // the spire's eave
                        float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(front, v.z - d / 2f));
                        if (past > worst) { worst = past; at = v; }
                    }
                    bool ok = worst <= 0.004f;
                    if (!ok) bad++;
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-12} lot {1:0.00}x{2:0.00}  tris {3,5}  past {4:0.000} at ({5:0.000}, {6:0.000}, {7:0.000}){8}",
                        it.n, w, d, mb.TriangleCount, worst, at.x, at.y, at.z, ok ? "" : "   <-- OUT"));
                }
        }
        Console.WriteLine(bad == 0 ? "all inside their lots" : bad + " OUT");
        return bad == 0 ? 0 : 1;
    }

    static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;

    static int WindowsRun()
    {
        int bad = 0;
        static float Lin(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        var hp = Pieces.HornPane; var horn = new Color(Lin(hp.r), Lin(hp.g), Lin(hp.b));
        foreach (var it in All)
        {
            var (w, d) = Lot(it.k);
            var mb = Draw(it, w, d);
            int back = 0, light = 0, wins = 0;
            for (int i = 0; i < mb.verts.Count; i++)
            {
                if (!IsWindow(mb, i)) continue;
                wins++;
                var v = mb.verts[i]; var n = mb.normals[i]; var c = mb.colors[i];
                if (n.z > 0.9f && v.z > -0.02f) back++;
                bool hornPane = Mathf.Abs(c.g / c.r - horn.g / horn.r) < 0.05f && Mathf.Abs(c.b / c.r - horn.b / horn.r) < 0.05f && c.r > horn.r * 0.85f;
                if (!hornPane && 0.299f * c.r + 0.587f * c.g + 0.114f * c.b >= 0.32f) light++;
            }
            bool ok = back >= 4 && light == 0 && wins >= 12;
            if (!ok) bad++;
            Console.WriteLine($"{it.n,-12} tris {mb.TriangleCount,5}  verts {mb.verts.Count,5}  window verts {wins,4}  back {back,3}  light-by-day {light}{(ok ? "" : "   <-- FAIL")}");
        }
        Console.WriteLine(bad == 0 ? "all pass" : bad + " fail");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>Each fitted design drawn on a huge lot (k = the cap), its bounds mapped back to houses.py's space.</summary>
    static int Measure()
    {
        foreach (var it in All)
        {
            var mb = Draw(it, 9f, 9f);
            Vector3 lo = Vector3.one * 99, hi = -lo;
            foreach (var v in mb.verts) { if (v.y < 0.001f) continue; lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            float k = Pieces.HouseKCap;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-12} lot-space x [{1:0.000}, {2:0.000}] z [{3:0.000}, {4:0.000}]  /k: w {5:0.000} d {6:0.000}  top {7:0.000}",
                it.n, lo.x, hi.x, lo.z, hi.z, (hi.x - lo.x) / k, (hi.z - lo.z) / k, hi.y));
        }
        return 0;
    }

    /// <summary>`trades where NAME W D`: the parts past the lot, by colour (to find what sticks out).</summary>
    static int Where(string name, float w, float d)
    {
        foreach (var it in All)
        {
            if (it.n != name) continue;
            var mb = Draw(it, w, d);
            var seen = new Dictionary<string, (int n, Vector3 lo, Vector3 hi)>();
            for (int i = 0; i < mb.verts.Count; i++)
            {
                var v = mb.verts[i]; if (v.y < 0.001f) continue;
                float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(-d / 2f - v.z, v.z - d / 2f));
                if (past <= 0.004f) continue;
                var c = mb.colors[i]; string key = $"{c.r:0.00},{c.g:0.00},{c.b:0.00}";
                if (!seen.TryGetValue(key, out var e)) e = (0, v, v);
                seen[key] = (e.n + 1, Vector3.Min(e.lo, v), Vector3.Max(e.hi, v));
            }
            foreach (var kv in seen) Console.WriteLine($"col {kv.Key}  n {kv.Value.n}  lo {kv.Value.lo}  hi {kv.Value.hi}");
        }
        return 0;
    }

    /// <summary>`trades faces`: each look's door, counter and bench (lot units, at the render lot) for the B90 spec.</summary>
    static int Faces()
    {
        foreach (var it in All)
        {
            var (w, d) = Lot(it.k);
            if (!Pieces.TradeLookFace(it.k, it.e, it.s, it.opt, w, d, out var f)) continue;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-12} lot {1:0.00}x{2:0.00} door ({3:0.000}, {4:0.000}) front {5:0.000}{6}{7}", it.n, w, d, f.door.x, f.door.y, f.frontZ,
                f.hasCounter ? string.Format(CultureInfo.InvariantCulture, "  counter ({0:0.000}, {1:0.000}) top {2:0.000} long {3:0.000}", f.counter.x, f.counter.y, f.counterY, f.counterLen) : "",
                f.hasBench ? string.Format(CultureInfo.InvariantCulture, "  bench ({0:0.000}, {1:0.000})", f.bench.x, f.bench.y) : ""));
        }
        return 0;
    }

    static int Tri(string dir)
    {
        Directory.CreateDirectory(dir);
        var counts = new List<string>();
        foreach (bool lit in new[] { false })
            foreach (var it in All)
            {
                var (w, d) = Lot(it.k);
                var mb = Draw(it, w, d, 3);
                using (var f = new StreamWriter(Path.Combine(dir, "port-" + it.n + ".tri")))
                {
                    var ci = CultureInfo.InvariantCulture;
                    for (int t = 0; t < mb.tris.Count; t += 3)
                    {
                        int x = mb.tris[t], y = mb.tris[t + 2], z = mb.tris[t + 1];
                        var col = mb.colors[x]; var uv = mb.uvs[x]; var lp = mb.lamps[x];
                        int glow = uv.y < -0.5f ? 1 : uv.y > 0.05f ? 2 : (lp.x > 0.5f && lp.x < 1.5f) ? 1 : 0;
                        if (glow == 2 && uv.y < 0.5f) glow = 1; // a lantern (emission 0.3, a lamp) lights at night like a window
                        string P(int i) => string.Format(ci, "{0:0.#####} {1:0.#####} {2:0.#####}", mb.verts[i].x, mb.verts[i].z, mb.verts[i].y);
                        f.WriteLine(string.Format(ci, "{0} {1} {2} {3:0.####} {4:0.####} {5:0.####} {6}", P(x), P(y), P(z), col.r, col.g, col.b, glow));
                    }
                }
                counts.Add($"port-{it.n},{mb.TriangleCount}");
                Console.WriteLine($"port-{it.n}: {mb.TriangleCount} tris");
            }
        File.WriteAllLines(Path.Combine(dir, "counts.csv"), counts);
        return 0;
    }
}
