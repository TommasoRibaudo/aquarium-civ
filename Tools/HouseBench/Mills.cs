using System; using System.IO; using System.Collections.Generic; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench mills [outDir]` (#924): the mill looks (View/PiecesMills.cs) offline. Per look: triangles with and without the sails,
/// how far the mill reaches past its lot (the windmill's 0.36 square, the watermill's four Encyclopedia corners; the sails in the air don't
/// count), the windows (dark by day: no glow, a dark day colour), that the sails drawn in sit where WindView hangs its own mesh (the hub,
/// the base angle), the smock's stage under the sails' tips, and the watermill drawing's bounds at scale 1 (PiecesMills' WmX0..WmY1).
/// With an outDir: mills-A.ply, mills-C.ply (post mill at x -1.575, smock at 0.525: research 37's lineup positions 1 and 3; seed 0, so the sails rest at the renders' angle), the
/// watermills (water.ply: A at -0.55, C at 0.55, town; village behind), and -night.ply twins.</summary>
static class Mills
{
    const float Lot = 0.36f, Margin = 0.004f;
    static float Grey(Color c) => 0.299f * S(c.r) + 0.587f * S(c.g) + 0.114f * S(c.b);
    static float S(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    static MeshBuilder Mill(bool town, HouseSet set, bool sails, int seed = 11) { var mb = new MeshBuilder(1); Pieces.DrawMill(mb, town, set, seed, sails); return mb; }
    static MeshBuilder Water(bool town, HouseSet set, float w, float d) { var mb = new MeshBuilder(1); Pieces.DrawWatermill(mb, town, set, w, d, 11); return mb; }

    static float Past(MeshBuilder mb, float w, float d, out Vector3 at)
    {
        float worst = -1f; at = default;
        foreach (var v in mb.verts)
        {
            if (v.y < 0.001f) continue;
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
            if (Grey(mb.colors[i]) >= 0.32f) { fails.Add($"{what}: a window is pale by day at {mb.verts[i]}"); return n; }
        }
        if (n == 0) fails.Add($"{what}: no window lights at night");
        return n / 3;
    }

    /// <summary>The sails drawn in (the shelf's whole mill) are WindView's mesh at its first pose: turned by the base angle about z, at the hub.</summary>
    static float HubError(bool town, HouseSet set, int seed)
    {
        var whole = Mill(town, set, true, seed);
        var bare = Mill(town, set, false, seed);
        var sails = new MeshBuilder(7) { jitter = 0f }; Pieces.MillSails(sails, town, set);
        if (whole.verts.Count - bare.verts.Count != sails.verts.Count) return 99f;
        var hub = town ? Pieces.TowerHub : Pieces.WindmillHub;
        float a = seed * 37f * 0.13f * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        float worst = 0f;
        foreach (var v in sails.verts)
        {
            var p = hub + new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, v.z); // Quaternion.Euler(0, 0, base) * v
            float best = 9f;
            foreach (var q in whole.verts) { float dd = (q - p).sqrMagnitude; if (dd < best) best = dd; }
            worst = Mathf.Max(worst, Mathf.Sqrt(best));
        }
        return worst;
    }

    /// <summary>#930 (B89): the turning part (the post mill's body, ladder and tail pole; the smock's cap) on a mesh of its own and the part
    /// that stays (the trestle; the smock, its stage and winch) make the whole mill between them; turned about the post to any yaw, how far
    /// the turning part reaches past the lot's square (the post mill's tail pole and ladder foot sweep a circle of r ~0.2 about the post: past
    /// the lot's sides by ~0.02, never past its corners' circle, 0.255, so never onto a neighbouring lot's corner).</summary>
    static void Turned(bool town, HouseSet set, string what, List<string> fails)
    {
        var bare = Mill(town, set, false);
        var bas = new MeshBuilder(1); Pieces.DrawMill(bas, town, set, 11, false, Pieces.MillPart.Base);
        var body = new MeshBuilder(1); Pieces.DrawMill(body, town, set, 11, false, Pieces.MillPart.Body);
        var bodyS = new MeshBuilder(1); Pieces.DrawMill(bodyS, town, set, 11, true, Pieces.MillPart.Body);
        if (bas.VertexCount + body.VertexCount != bare.VertexCount) fails.Add($"{what}: base {bas.VertexCount} + body {body.VertexCount} verts != the whole mill's {bare.VertexCount}");
        if (bodyS.VertexCount - body.VertexCount != new Func<int>(() => { var s = new MeshBuilder(7); Pieces.MillSails(s, town, set); return s.VertexCount; })()) fails.Add($"{what}: the body's sails are not MillSails'");
        float worstPast = -1f, worstLow = -1f, worstR = 0f, atYaw = 0f;
        for (int yaw = 0; yaw < 360; yaw += 5)
        {
            float c = Mathf.Cos(yaw * Mathf.Deg2Rad), s = Mathf.Sin(yaw * Mathf.Deg2Rad); // Quaternion.Euler(0, yaw, 0) (no Unity runtime here)
            foreach (var v0 in body.verts)
            {
                if (v0.y < 0.001f) continue;
                var v = new Vector3(v0.x * c + v0.z * s, v0.y, -v0.x * s + v0.z * c);
                float p = Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) - Lot / 2f;
                if (p > worstPast) { worstPast = p; atYaw = yaw; }
                if (v.y < 0.2f) worstLow = Mathf.Max(worstLow, p);
                worstR = Mathf.Max(worstR, new Vector2(v.x, v.z).magnitude);
            }
        }
        Console.WriteLine($"    turning part ({(town ? "the cap" : "the body")}): verts {body.VertexCount} (+ base {bas.VertexCount} = {bare.VertexCount}); at any yaw past the lot's side {F(worstPast)} (yaw {atYaw}), its low parts (under 0.2: the pole, the ladder foot) {F(worstLow)}; reach from the post {F(worstR)} (the lot's corners 0.255)");
        if (worstR > 0.255f) fails.Add($"{what}: the turning part reaches {F(worstR)} from the post, past the lot's corners");
    }

    public static int Run(string outDir)
    {
        var fails = new List<string>();
        Console.WriteLine("windmills (lot 0.36 x 0.36):");
        foreach (bool town in new[] { false, true })
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
            {
                string what = $"{(town ? "smock" : "post ")} {set}";
                var whole = Mill(town, set, true); var bare = Mill(town, set, false);
                var sails = new MeshBuilder(7); Pieces.MillSails(sails, town, set);
                Vector3 lo = Vector3.one * 99, hi = -lo; foreach (var v in bare.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                float past = Past(bare, Lot, Lot, out var at);
                int wins = Windows(bare, fails, what);
                float hubErr = 0f; foreach (int seed in new[] { 0, 3, 11, 977 }) hubErr = Mathf.Max(hubErr, HubError(town, set, seed));
                float tipLow = 9f; var hub = town ? Pieces.TowerHub : Pieces.WindmillHub;
                foreach (var v in sails.verts) tipLow = Mathf.Min(tipLow, hub.y - Mathf.Sqrt(v.x * v.x + v.y * v.y));
                Console.WriteLine($"  {what}: tris {whole.TriangleCount} (without sails {bare.TriangleCount}, sails {sails.TriangleCount}), verts {whole.VertexCount}; x [{F(lo.x)},{F(hi.x)}] y [{F(lo.y)},{F(hi.y)}] z [{F(lo.z)},{F(hi.z)}]; past the lot {F(past)} at {at}; windows {wins}; hub error {hubErr:0.00000}; lowest sail tip {F(tipLow)}");
                if (past > Margin) fails.Add($"{what}: {F(past)} past the lot at {at}");
                if (hubErr > 1e-4f) fails.Add($"{what}: the drawn-in sails are {hubErr} off WindView's");
                if (town && tipLow <= Pieces.SmockStageY + 0.014f + 0.01f) fails.Add($"{what}: the sails' tips ({F(tipLow)}) come down to the stage ({Pieces.SmockStageY})");
                if (whole.VertexCount > 4500) fails.Add($"{what}: {whole.VertexCount} vertices, over the town piece budget 4500");
                Turned(town, set, what, fails);
            }
        Console.WriteLine("watermills (Encyclopedia corners 0.44-0.48 x 0.38-0.42):");
        foreach (bool town in new[] { false, true })
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
            {
                string what = $"watermill {(town ? "town" : "village")} {set}";
                var one = Water(town, set, 9f, 9f); // scale 1: the drawing's bounds
                Vector3 lo = Vector3.one * 99, hi = -lo; foreach (var v in one.verts) { if (v.y < 0.001f) continue; lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                float worst = -1f;
                foreach (float w in new[] { 0.44f, 0.48f }) foreach (float d in new[] { 0.38f, 0.42f })
                { float p = Past(Water(town, set, w, d), w, d, out var at); if (p > worst) worst = p; if (p > Margin) fails.Add($"{what} on {w}x{d}: {F(p)} past at {at}"); }
                int wins = Windows(one, fails, what);
                Console.WriteLine($"  {what}: tris {one.TriangleCount}, verts {one.VertexCount}; at scale 1 x [{F(lo.x)},{F(hi.x)}] z [{F(lo.z)},{F(hi.z)}] (measured from the lot's middle: shift included); worst past {F(worst)}; windows {wins}");
                if (one.VertexCount > 4500) fails.Add($"{what}: {one.VertexCount} vertices, over 4500");
            }
        foreach (var f in fails) Console.WriteLine("FAIL " + f);
        Console.WriteLine(fails.Count == 0 ? "all good" : $"{fails.Count} problems");
        if (outDir != null)
        {
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
                Ply(Path.Combine(outDir, "mills-" + set), new (Action<MeshBuilder>, float, float)[] { (mb => Pieces.DrawMill(mb, false, set, 0, true), -1.575f, 0f), (mb => Pieces.DrawMill(mb, true, set, 0, true), 0.525f, 0f) });
            Ply(Path.Combine(outDir, "water"), new (Action<MeshBuilder>, float, float)[] {
                (mb => Pieces.DrawWatermill(mb, true, HouseSet.A, 0.46f, 0.4f, 11), -0.55f, 0f), (mb => Pieces.DrawWatermill(mb, true, HouseSet.C, 0.46f, 0.4f, 11), 0.55f, 0f),
                (mb => Pieces.DrawWatermill(mb, false, HouseSet.A, 0.46f, 0.4f, 11), -0.55f, 0.8f), (mb => Pieces.DrawWatermill(mb, false, HouseSet.C, 0.46f, 0.4f, 11), 0.55f, 0.8f) });
        }
        return fails.Count == 0 ? 0 : 1;
    }

    /// <summary>A PLY in Blender space ((x, z, y), each triangle reversed), and its night twin (lamps warm, the rest dark), as Program does.</summary>
    static void Ply(string stem, (Action<MeshBuilder> draw, float x, float z)[] items)
    {
        foreach (bool night in new[] { false, true })
        {
            var all = new MeshBuilder(1);
            foreach (var (draw, x, z) in items)
            {
                var mb = new MeshBuilder(1); draw(mb);
                int o = all.verts.Count;
                for (int v = 0; v < mb.verts.Count; v++)
                {
                    all.verts.Add(mb.verts[v] + new Vector3(x, 0, z));
                    var c = mb.colors[v]; var l = mb.lamps[v];
                    if (night) { if (l.x > 0.5f && l.x < 1.5f) c = new Color(1f, 0.78f, 0.45f); else c = new Color(c.r * 0.25f, c.g * 0.28f, c.b * 0.4f); }
                    all.colors.Add(c);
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
