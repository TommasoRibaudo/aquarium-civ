using System; using System.Collections.Generic; using System.Globalization; using System.IO; using UnityEngine; using AquariumCiv.View;
/// <summary>`HouseBench market [outDir]` (#922): the market looks and the four stalls offline. Prints triangles, vertices and bounds; checks
/// (the offline twin of View/Tests/MarketLookTests): every look inside the smallest and largest market lot, every stall (with its goods
/// at the fullest) inside its footprint and the crates' reach, the stallholder's and shopper's spots and the crawl under the counter
/// free, every window dark by day. With an outDir it writes PLYs in Blender space for render_market.py: market-village(-night).ply
/// (AV1 CV1), market-town(-night).ply (AT1 AT2 CT1 CT2), market-stalls(-night).ply (AS1 AS2 CS1 CS2; by day with goods at level 2).</summary>
static class Market
{
    public static readonly MarketLook[] Lots = { MarketLook.AV1, MarketLook.CV1, MarketLook.AT1, MarketLook.AT2, MarketLook.CT1, MarketLook.CT2 };
    public static readonly StallDesign[] Stalls = { StallDesign.AS1, StallDesign.AS2, StallDesign.CS1, StallDesign.CS2 };
    const float Margin = 0.004f, StallW = 0.3f, StallD = 0.22f, FrontReach = 0.175f;
    /// <summary>A doll's reach round its spot (about 0.045 across, research 35 §5; a little more) and its height.</summary>
    const float DollR = 0.025f, DollH = 0.213f; // CampFrame.DollHeight

    static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;
    static float S(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;

    /// <summary>Does any triangle reach into the upright cylinder at (x, z), radius r, between y0 and y1? (sampled over each face)</summary>
    public static string Hits(MeshBuilder mb, float x, float z, float r, float y0, float y1)
    {
        for (int t = 0; t < mb.tris.Count; t += 3)
        {
            Vector3 a = mb.verts[mb.tris[t]], b = mb.verts[mb.tris[t + 1]], c = mb.verts[mb.tris[t + 2]];
            for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 8 - i; j++)
                {
                    var p = a + (b - a) * (i / 8f) + (c - a) * (j / 8f);
                    if (p.y < y0 || p.y > y1) continue;
                    if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r * r) return $"({p.x:0.000},{p.y:0.000},{p.z:0.000})";
                }
        }
        return null;
    }

    /// <summary>Does any triangle reach into the box lo..hi? (sampled)</summary>
    public static string HitsBox(MeshBuilder mb, Vector3 lo, Vector3 hi)
    {
        for (int t = 0; t < mb.tris.Count; t += 3)
        {
            Vector3 a = mb.verts[mb.tris[t]], b = mb.verts[mb.tris[t + 1]], c = mb.verts[mb.tris[t + 2]];
            for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 8 - i; j++)
                {
                    var p = a + (b - a) * (i / 8f) + (c - a) * (j / 8f);
                    if (p.x > lo.x && p.x < hi.x && p.y > lo.y && p.y < hi.y && p.z > lo.z && p.z < hi.z) return $"({p.x:0.000},{p.y:0.000},{p.z:0.000})";
                }
        }
        return null;
    }

    static int Dark(MeshBuilder mb, out int windows)
    {
        windows = 0; int light = 0;
        for (int i = 0; i < mb.verts.Count; i++)
        {
            if (!IsWindow(mb, i)) continue;
            windows++;
            var c = mb.colors[i]; // linear: back to sRGB for the grey test (Color.grayscale is an engine call)
            if (0.299f * S(c.r) + 0.587f * S(c.g) + 0.114f * S(c.b) >= 0.32f) light++;
        }
        return light;
    }

    public static int Run(string outDir)
    {
        int bad = 0;
        foreach (var look in Lots)
            foreach (var (w, d) in new[] { (0.54f, 0.40f), (0.58f, 0.44f), (0.54f, 0.44f), (0.58f, 0.40f) })
            {
                var mb = new MeshBuilder(1);
                Pieces.DrawMarketLook(mb, look, w, d, 11);
                Vector3 lo = Vector3.one * 99, hi = -lo;
                foreach (var v in mb.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                float past = Mathf.Max(Mathf.Max(-w / 2f - lo.x, hi.x - w / 2f), Mathf.Max(-d / 2f - lo.z, hi.z - d / 2f));
                int light = Dark(mb, out int win);
                bool ok = past <= Margin && light == 0 && (win > 0 || look == MarketLook.AV1);
                if (!ok) bad++;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} lot {1:0.00}x{2:0.00}  tris {3,5}  verts {4,5}  x [{5:0.000},{6:0.000}] y [0,{7:0.000}] z [{8:0.000},{9:0.000}]  past {10:0.000}  window verts {11} light-by-day {12}{13}",
                    look, w, d, mb.TriangleCount, mb.VertexCount, lo.x, hi.x, hi.y, lo.z, hi.z, past, win, light, ok ? "" : "   <-- FAIL"));
            }
        foreach (var s in Stalls)
        {
            var mb = new MeshBuilder(1);
            Pieces.DrawStall(mb, s, 22167);
            int bare = mb.TriangleCount;
            float top = 0f; foreach (var v in mb.verts) if (Mathf.Abs(v.x) < 0.14f && Mathf.Abs(v.z) < 0.07f && v.y < 0.12f) top = Mathf.Max(top, v.y);
            var seller = Hits(mb, 0f, Pieces.StallSellerZ, DollR, 0.005f, DollH);
            Pieces.StallGoods(mb, 3, 3, 3);
            var shopper = Hits(mb, 0f, Pieces.StallShopperZ, DollR, 0.005f, DollH);
            var shopper2 = Hits(mb, 0.07f, Pieces.StallShopperZ - 0.06f, DollR, 0.005f, DollH); // PeopleView's second row, a step aside
            var crawl = HitsBox(mb, new Vector3(-0.2f, 0.01f, -0.03f), new Vector3(0.2f, 0.075f, 0.03f)); // B54.s: end to end under the counter
            Vector3 lo = Vector3.one * 99, hi = -lo;
            foreach (var v in mb.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            bool inside = -lo.x <= StallW / 2f + Margin && hi.x <= StallW / 2f + Margin && hi.z <= StallD / 2f + Margin && -lo.z <= FrontReach + Margin;
            bool ok = inside && seller == null && shopper == null && shopper2 == null && crawl == null;
            if (!ok) bad++;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}  tris {1,4} (goods full +{2})  x [{3:0.000},{4:0.000}] y [0,{5:0.000}] z [{6:0.000},{7:0.000}]  counter top {8:0.000}  seller {9} shopper {10} shopper2 {11} crawl {12}{13}",
                s, bare, mb.TriangleCount - bare, lo.x, hi.x, hi.y, lo.z, hi.z, top, seller ?? "free", shopper ?? "free", shopper2 ?? "free", crawl ?? "open", ok ? "" : "   <-- FAIL"));
        }
        Console.WriteLine(bad == 0 ? "all market looks pass" : bad + " fail");
        if (outDir != null)
        {
            Ply(outDir, "market-village", new[] { 0, 1 }, null);
            Ply(outDir, "market-town", new[] { 2, 3, 4, 5 }, null);
            Ply(outDir, "market-stalls", null, Stalls);
        }
        return bad == 0 ? 0 : 1;
    }

    /// <summary>Writes a lineup like market.py's (0.72 apart for lots, 0.42 for stalls), by day and by night, in Blender space.</summary>
    static void Ply(string outDir, string name, int[] lots, StallDesign[] stalls)
    {
        int n = lots != null ? lots.Length : stalls.Length;
        float sp = lots != null ? 0.72f : 0.42f;
        foreach (bool night in new[] { false, true })
        {
            var all = new MeshBuilder(1);
            for (int i = 0; i < n; i++)
            {
                var mb = new MeshBuilder(1);
                if (lots != null) Pieces.DrawMarketLook(mb, Lots[lots[i]], 0.54f, 0.40f, 11 + i);
                else { Pieces.DrawStall(mb, stalls[i], 11 + i * 3); if (!night) Pieces.StallGoods(mb, 2, 2, 0); }
                float off = (i - (n - 1) / 2f) * sp;
                int o = all.verts.Count;
                for (int v = 0; v < mb.verts.Count; v++)
                {
                    all.verts.Add(mb.verts[v] + new Vector3(off, 0, 0)); all.normals.Add(mb.normals[v]);
                    var c = mb.colors[v]; var l = mb.lamps[v];
                    if (night) { if (l.x > 0.5f && l.x < 1.5f) c = new Color(1f, 0.85f, 0.54f) * 3.2f; else c = new Color(c.r * 0.25f, c.g * 0.28f, c.b * 0.4f); }
                    all.colors.Add(c); all.lamps.Add(l);
                }
                foreach (int t in mb.tris) all.tris.Add(t + o);
            }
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
    }
}
