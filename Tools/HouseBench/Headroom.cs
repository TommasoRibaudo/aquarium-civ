using System; using System.Collections.Generic; using System.Globalization; using UnityEngine; using AquariumCiv.View; using AquariumCiv.Sim; using AquariumCiv.Sim.Settle;
/// <summary>`HouseBench headroom` (#935): the room the house pieces declare for the shared fit-under rule (Pieces.HouseSpotsOf: a door's top and
/// the eave over its step, the mead hall's porch roof, the inn's gallery door) against the built mesh, on every tavern and home lot size. The
/// mesh is measured as the #935 bench did (F:/GameDev-media/scale-935/mix/tools/Mix935.cs): the lowest surface over a head's disc in front
/// of the door or under the porch. A declared room may be lower than the mesh's (the rule then draws the doll a little smaller) but never so
/// much higher that the doll drawn from it (at least 85%, PegDoll.SizeToFit) would be bigger than the mesh's room allows by more than 2% of
/// its size; then it fails (exit 1). Prints every spot: the room declared, measured and the size drawn (close zoom / far zoom 1.2).</summary>
static class Headroom
{
    const float Top = 0.23f, HeadRoom = 0.008f, Floor = 0.85f, Far = 1.2f, HeadR = 0.043f;
    static float Size(float room, float zoom) => room <= 0f ? 1f : Mathf.Clamp((room - HeadRoom) / (Top * zoom), Floor, 1f);
    static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    /// <summary>The lowest surface above <paramref name="y0"/> over a disc of radius r round (x, z) (9: open sky).</summary>
    static float Ceil(MeshBuilder mb, float x, float z, float y0, float r)
    {
        var pts = new List<Vector2> { new(x, z) };
        for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; pts.Add(new Vector2(x + r * Mathf.Cos(a), z + r * Mathf.Sin(a))); pts.Add(new Vector2(x + 0.5f * r * Mathf.Cos(a), z + 0.5f * r * Mathf.Sin(a))); }
        float best = 9f;
        for (int t = 0; t < mb.tris.Count; t += 3)
        {
            Vector3 a = mb.verts[mb.tris[t]], b = mb.verts[mb.tris[t + 1]], c = mb.verts[mb.tris[t + 2]];
            if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < x - r || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > x + r) continue;
            if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < z - r || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > z + r) continue;
            if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= y0) continue;
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) continue;
            foreach (var p in pts)
            {
                float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.y - c.z)) / d, l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.y - c.z)) / d, l3 = 1f - l1 - l2;
                if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y > y0 && y < best) best = y;
            }
        }
        return best;
    }

    public static int Run()
    {
        int bad = 0, spots = 0;
        void Check(string where, float declared, float measured)
        {
            spots++;
            float sd = Size(declared, 1f), sm = Size(measured, 1f), fd = Size(declared, Far), fm = Size(measured, Far);
            bool over = sd > sm + 0.02f || fd > fm + 0.02f;
            if (over) bad++;
            Console.WriteLine($"{(over ? "TOO BIG " : "        ")}{where,-46} room declared {F(declared)} measured {F(measured)}  drawn {Mathf.RoundToInt(sd * 100)}% / far {Mathf.RoundToInt(fd * 100)}%  (mesh allows {Mathf.RoundToInt(sm * 100)}% / {Mathf.RoundToInt(fm * 100)}%)");
        }
        foreach (var set in new[] { HouseSet.A, HouseSet.C })
            foreach (var it in Fit.Looks)
                foreach (var (w, d) in Fit.Lots(it.tav))
                {
                    var p = new PieceData { kind = it.tav ? PieceKind.Tavern : PieceKind.Home, era = it.e, houseSet = set, houseLook = it.tav ? 0 : it.look, w = w, d = d, seed = 13 };
                    if (!Pieces.HouseSpotsOf(p, out var s) || s.doorTop <= 0f) continue;
                    var mb = new MeshBuilder(1);
                    Pieces.DrawHouseLook(mb, set, it.e, it.tav ? 0 : it.look, it.tav, w, d, 13);
                    string name = $"{set} {it.n,-5} {w:0.00}x{d:0.00} {s.kind}";
                    // the door: a grown-up's head just before it reaches the wall (its disc in front of the face), the door's top capping it
                    float r = HeadR * 0.85f, door = Mathf.Min(s.doorTop, Ceil(mb, s.doorX, s.frontZ - r - 0.014f, 0.09f, r));
                    float declared = s.eaveLow > 0f ? Mathf.Min(s.doorTop, s.eaveLow) : s.doorTop;
                    Check(name + " door", declared, door);
                    if (s.porch)
                        for (float o = 0.02f; o <= s.porchOut - 0.01f; o += 0.02f)
                        {
                            float under = Mathf.Lerp(s.porchWall, s.porchEdge, Mathf.Clamp01(o / s.porchOut));
                            if (o <= 0.08f) under = Mathf.Min(under, declared); // the door's roof reaches this far out too (CampRoof.Door: its step and lead)
                            Check(name + $" porch {o:0.00} out", under, Ceil(mb, s.doorX + 0.03f, s.frontZ - o, 0.09f, 0.02f));
                        }
                    if (s.gallery)
                    {
                        float gr = HeadR * 0.85f;
                        float g = Ceil(mb, s.galleryDoorX, s.frontZ - gr - 0.012f, s.galleryFloor + 0.05f, gr) - s.galleryFloor;
                        Check(name + " gallery door", s.galleryRoom, Mathf.Min(g, s.galleryRoom + 0.03f));
                        float rail = Ceil(mb, s.galleryDoorX + 0.1f, s.railZ + 0.03f, s.galleryFloor + 0.05f, 0.02f) - s.galleryFloor;
                        Console.WriteLine($"        {name + " gallery rail",-46} open over the leaners: {(rail > 1f ? "yes" : "NO (" + F(rail) + ")")}; drawn {Mathf.RoundToInt(Size(s.galleryRoom, 1f) * 100)}% as under the gallery door (#935: they read against the upper storey)");
                        if (rail < 1f) bad++;
                    }
                }
        Console.WriteLine(bad == 0 ? $"headroom: all {spots} spots fit (no declared room draws a doll bigger than its mesh allows)" : $"headroom: {bad} problem(s) in {spots} spots");
        return bad == 0 ? 0 : 1;
    }
}
