using System; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench fit` (#919): every look of both sets on the lot sizes SimLayout gives a home or a tavern (Encyclopedia's hut and
/// cottage ranges, whole or SimLayout.SmallHomeW x SmallHomeD; the tavern's); prints how far the mesh reaches past the piece's footprint
/// (w x d, centred) on each side. The rule of View/Tests/HouseLookFitTests: nothing past by more than 0.004, except a tavern's sign or ale
/// stake over the street in front (up to 0.075, above 0.15; tester 2026-12-04: what passes by more than 0.01 is at most 0.05 across). FIT_WHO=1 also lists what reaches past, by colour.</summary>
static class Fit
{
    public static readonly (string n, Era e, int look, bool tav)[] Looks =
        { ("v0", Era.Village, 0, false), ("v1", Era.Village, 1, false), ("t0", Era.Town, 0, false), ("t1", Era.Town, 1, false), ("tavV", Era.Village, 0, true), ("tavT", Era.Town, 0, true) };
    public static (float w, float d)[] Lots(bool tav) => tav
        ? new[] { (0.48f, 0.40f), (0.52f, 0.44f), (0.48f, 0.44f), (0.52f, 0.40f) }
        : new[] { (0.38f, 0.42f), (0.44f, 0.50f), (0.38f, 0.50f), (0.44f, 0.42f),                  // a hut, big
                  (0.38f * 0.82f, 0.42f * 0.85f), (0.44f * 0.82f, 0.50f * 0.85f),                // a hut, small
                  (0.34f * 0.82f, 0.34f * 0.85f), (0.38f * 0.82f, 0.38f * 0.85f), (0.34f * 0.82f, 0.38f * 0.85f) }; // a cottage (always small)
    /// <summary>FIT_WHO=1: which parts (by colour and height) reach past the lot, per look, on the first lot size.</summary>
    static void Who()
    {
        foreach (var set in new[] { HouseSet.A, HouseSet.C })
            foreach (var it in Looks)
            {
                var (w, d) = Lots(it.tav)[1];
                var mb = new MeshBuilder(1);
                Pieces.DrawHouseLook(mb, set, it.e, it.look, it.tav, w, d, 11);
                var seen = new System.Collections.Generic.Dictionary<string, (float past, Vector3 at)>();
                for (int i = 0; i < mb.verts.Count; i++)
                {
                    var v = mb.verts[i]; if (v.y < 0.001f) continue;
                    float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(-d / 2f - v.z, v.z - d / 2f));
                    if (past <= 0.002f) continue;
                    var c = mb.colors[i]; string key = $"{(int)(c.r * 10)}{(int)(c.g * 10)}{(int)(c.b * 10)}";
                    if (!seen.TryGetValue(key, out var o) || past > o.past) seen[key] = (past, v);
                }
                foreach (var kv in seen) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0} {1,-5} colour {2} past {3:0.000} at ({4:0.000}, {5:0.000}, {6:0.000})", set, it.n, kv.Key, kv.Value.past, kv.Value.at.x, kv.Value.at.y, kv.Value.at.z));
            }
    }
    public static int Run()
    {
        float worst = 0f;
        foreach (var set in new[] { HouseSet.A, HouseSet.C })
            foreach (var it in Looks)
                foreach (var (w, d) in Lots(it.tav))
                {
                    var mb = new MeshBuilder(1);
                    Pieces.DrawHouseLook(mb, set, it.e, it.look, it.tav, w, d, 11);
                    Vector3 lo = Vector3.one * 99, hi = -lo;
                    float sx0 = 99f, sx1 = -99f, sy = 99f, sp = 0f; // tester 2026-12-04: what passes the front: its x span, lowest point, reach
                    foreach (var v in mb.verts)
                    {
                        if (v.y < 0.001f) continue; // the footing under the ground doesn't count
                        float past = -d / 2f - v.z;
                        if (past > 0.01f) { sx0 = Mathf.Min(sx0, v.x); sx1 = Mathf.Max(sx1, v.x); sy = Mathf.Min(sy, v.y); sp = Mathf.Max(sp, past); }
                        if (it.tav && v.y > 0.15f && past <= 0.075f && past > 0f) continue; // the sign over the street
                        lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v);
                    }
                    if (sp > 0f) Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "      past the front: x {0:0.000}..{1:0.000} (span {2:0.000}), lowest y {3:0.000}, reach {4:0.000}", sx0, sx1, sx1 - sx0, sy, sp) + (sx1 - sx0 > 0.05f || sy <= 0.15f ? "   <-- OUT (only a high, thin sign may)" : ""));
                    if (sp > 0f && (sx1 - sx0 > 0.05f || sy <= 0.15f)) worst = Mathf.Max(worst, 1f);
                    float l = -w / 2f - lo.x, r = hi.x - w / 2f, f = -d / 2f - lo.z, b = hi.z - d / 2f;
                    float m = Mathf.Max(Mathf.Max(l, r), Mathf.Max(f, b)); worst = Mathf.Max(worst, m);
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1,-5} lot {2:0.000}x{3:0.000}  past: L {4,7:0.000} R {5,7:0.000} F {6,7:0.000} B {7,7:0.000}{8}",
                        set, it.n, w, d, l, r, f, b, m > 0.004f ? "   <-- OUT" : ""));
                }
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "worst {0:0.000}", worst));
        if (Environment.GetEnvironmentVariable("FIT_WHO") == "1") Who();
        return 0;
    }
}
