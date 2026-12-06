using System; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench windows` (owner 2026-12-06): the offline twin of HouseLookFitTests' window checks: every look of both sets has a
/// window on its back wall, set C's village homes a lit vent high in both gable ends, and every window is dark by day (set A's horn pane
/// excepted). Prints the counts and the triangles each look costs.</summary>
static class Windows
{
    static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;
    public static int Run()
    {
        int bad = 0;
        static float Lin(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f); // Color.linear is an engine call
        var hp = Pieces.HornPane; var horn = new Color(Lin(hp.r), Lin(hp.g), Lin(hp.b));
        foreach (var set in new[] { HouseSet.A, HouseSet.C })
            foreach (var it in Fit.Looks)
                foreach (var (w, d) in it.tav ? new[] { (0.48f, 0.40f), (0.52f, 0.44f) } : new[] { (0.41f, 0.46f), (0.31f, 0.36f) })
                {
                    var mb = new MeshBuilder(1);
                    Pieces.DrawHouseLook(mb, set, it.e, it.look, it.tav, w, d, 11);
                    int back = 0, light = 0; float frontTop = 0f; int[] glint = new int[2];
                    for (int i = 0; i < mb.verts.Count; i++)
                    {
                        if (!IsWindow(mb, i)) continue;
                        var v = mb.verts[i]; var n = mb.normals[i]; var c = mb.colors[i];
                        if (n.z > 0.9f && v.z > d * 0.25f) back++;
                        if (v.z < -d * 0.25f && n.z < -0.9f) frontTop = Mathf.Max(frontTop, v.y);
                        bool hornPane = Mathf.Abs(c.g / c.r - horn.g / horn.r) < 0.05f && Mathf.Abs(c.b / c.r - horn.b / horn.r) < 0.05f && c.r > horn.r * 0.85f;
                        if (!hornPane && 0.299f * c.r + 0.587f * c.g + 0.114f * c.b >= 0.32f) light++;
                    }
                    for (int i = 0; i < mb.verts.Count; i++)
                        if (IsWindow(mb, i))
                            for (int s = 0; s < 2; s++) { float side = s * 2 - 1; if (mb.normals[i].x * side > 0.9f && mb.verts[i].x * side > 0.1f && mb.verts[i].y > frontTop + 0.03f) glint[s]++; }
                    bool needGlint = set == HouseSet.C && it.e == Era.Village && !it.tav;
                    bool ok = back >= 4 && light == 0 && (!needGlint || (glint[0] >= 4 && glint[1] >= 4));
                    if (!ok) bad++;
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1,-5} {2:0.00}x{3:0.00}  tris {4,5}  back {5,3}  light-by-day {6}  gable glint L {7} R {8}{9}",
                        set, it.n, w, d, mb.TriangleCount, back, light, glint[0], glint[1], ok ? "" : "   <-- FAIL"));
                }
        Console.WriteLine(bad == 0 ? "all looks pass" : bad + " fail");
        return bad == 0 ? 0 : 1;
    }
}
