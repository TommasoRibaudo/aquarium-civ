using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #923: the four church looks (PiecesChurch) stay inside the church's lot on every size the box gives it (the new lot's corners, an old
    /// save's smaller lot); their windows are dark by day and lit at night (#896); every look shows its bell; the dressing's anchors
    /// (ChurchDressing.Anchors: the door, the garland, the bunting's tie, the top, the bell, the graves) are sane on every look. Only the
    /// Norman tower's door lantern may reach over the square in front, high and thin. The same sweep runs offline: <c>Tools/HouseBench church</c>.
    /// </summary>
    public class ChurchLookFitTests
    {
        const float Margin = 0.004f, LanternOver = 0.06f, LanternAbove = 0.12f, LanternWidth = 0.05f;

        static IEnumerable<(float w, float d)> Lots()
        {
            foreach (float w in new[] { Encyclopedia.ChurchLotW0, Encyclopedia.ChurchLotW1 })
                foreach (float d in new[] { Encyclopedia.ChurchLotD0, Encyclopedia.ChurchLotD1 })
                    yield return (w, d);
            foreach (float w in new[] { 0.42f, 0.46f }) // an old save's church keeps its lot
                foreach (float d in new[] { 0.70f, 0.76f })
                    yield return (w, d);
        }

        static IEnumerable<ChurchLook> Looks() => (ChurchLook[])System.Enum.GetValues(typeof(ChurchLook));

        static MeshBuilder Draw(ChurchLook look, float w, float d)
        {
            var mb = new MeshBuilder();
            Pieces.DrawChurchLook(mb, look, w, d, 11);
            return mb;
        }

        [Test]
        public void EveryLookStaysInsideItsLot()
        {
            var fails = new List<string>();
            foreach (var look in Looks())
                foreach (var (w, d) in Lots())
                {
                    var mb = Draw(look, w, d);
                    float worst = 0f, overLo = 99f, overHi = -99f; Vector3 at = default;
                    foreach (var v in mb.verts)
                    {
                        if (v.y < 0.001f) continue; // the footing under the ground
                        float side = Mathf.Max(-w / 2f - v.x, v.x - w / 2f), back = v.z - d / 2f, front = -d / 2f - v.z;
                        if (front > Margin && front <= LanternOver && v.y > LanternAbove) { overLo = Mathf.Min(overLo, v.x); overHi = Mathf.Max(overHi, v.x); front = 0f; }
                        float past = Mathf.Max(side, Mathf.Max(back, front));
                        if (past > worst) { worst = past; at = v; }
                    }
                    if (worst > Margin) fails.Add($"{look} on {w:0.00} x {d:0.00}: {worst:0.000} past the lot at {at}");
                    if (overHi - overLo > LanternWidth) fails.Add($"{look} on {w:0.00} x {d:0.00}: {overHi - overLo:0.000} wide over the square (only a lantern may)");
                    Assert.Less(mb.TriangleCount, 2400, $"{look}: the triangle budget");
                }
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#896: a window face (a lamp that is dark by day: <see cref="MeshBuilder.DayDark"/>).</summary>
        static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;

        [Test]
        public void EveryLooksWindowsAreDarkByDay_AndLitAtNight()
        {
            foreach (var look in Looks())
            {
                var mb = Draw(look, 0.52f, 0.76f);
                int windows = 0, front = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    if (!(mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) || mb.uvs[i].y > 0f) continue; // not a lamp, or a lantern's glow
                    Assert.IsTrue(IsWindow(mb, i), $"{look}: a window has no daytime glow");
                    Assert.Less(mb.colors[i].grayscale, 0.32f, $"{look}: dark by day at {mb.verts[i]}");
                    windows++;
                    if (mb.normals[i].z < -0.9f || mb.normals[i].x < -0.9f) front++;
                }
                Assert.GreaterOrEqual(windows, 12, $"{look}: windows are lamps");
                Assert.Greater(front, 0, $"{look}: a lit window shows from the front or the camera's side");
                // the dressing's "windows lit full" copies exactly these faces
                var lit = new MeshBuilder();
                Assert.Greater(ChurchDressing.LitWindowFaces(mb, lit), 3, $"{look}: the lit-full overlay has faces");
            }
        }

        /// <summary>Owner 2026-12-07: a visible bell in every look: bronze faces near the look's bell spot, above the roofs' eaves.</summary>
        [Test]
        public void EveryLookShowsItsBell()
        {
            var lb = MeshBuilder.Linear(Color.LerpUnclamped(Palette.Flowers[1], Palette.Bark, 0.45f));
            foreach (var look in Looks())
            {
                var mb = Draw(look, 0.52f, 0.76f);
                var a = new ChurchDressing.Anchors(look, 0.52f, 0.76f);
                int near = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    var c = mb.colors[i]; // linear, its brightness jittered per face: compare the hue
                    if (c.r < 1e-4f || Mathf.Abs(c.g / c.r - lb.g / lb.r) > 0.06f || Mathf.Abs(c.b / c.r - lb.b / lb.r) > 0.06f) continue;
                    if (Mathf.Abs(mb.verts[i].y - a.Bell.y) < 0.05f && new Vector2(mb.verts[i].x - a.Bell.x, mb.verts[i].z - a.Bell.z).magnitude < 0.12f) near++;
                }
                Assert.Greater(near, 8, $"{look}: the bell near {a.Bell}");
            }
        }

        [Test]
        public void EveryLooksAnchorsAreSane()
        {
            foreach (var look in Looks())
                foreach (var (w, d) in Lots())
                {
                    var a = new ChurchDressing.Anchors(look, w, d);
                    string at = $"{look} on {w:0.00} x {d:0.00}";
                    Assert.That(a.Door.z, Is.InRange(-d / 2f, 0f), at + ": the door in the lot's front half");
                    Assert.That(a.DoorW, Is.InRange(0.06f, 0.12f), at);
                    Assert.That(a.DoorH, Is.InRange(0.12f, 0.23f), at); // #935: the doors 13-15% taller (A town 0.19 in the design, ~0.2 on a lot)
                    Assert.AreEqual(a.DoorH / 2f, a.Door.y, 1e-5f, at + ": the door stands on the ground");
                    // #935: C's garland stays on the walkway skirt's edge (as signed off) while its door grew 0.13 → 0.15, so it sags to ~2/3 of the door
                    Assert.Greater(a.GarlandY - a.GarlandSag, a.DoorH * 0.62f, at + ": the garland hangs over the door (C: along the skirt, across the door's head)");
                    Assert.LessOrEqual(a.BuntFaceZ, a.Door.z + 0.1f, at + ": the bunting ties to the front");
                    Assert.Greater(a.BuntTop, 0.3f, at);
                    Assert.Greater(a.Top.y, a.BuntTop, at + ": the top over the bunting's highest tie");
                    Assert.That(a.Top.y, Is.InRange(0.6f, 1.1f), at + ": the town tower reaches about 0.9");
                    Assert.Greater(a.Bell.y, 0.28f, at + ": the bell high up");
                    Assert.That(a.GraveCount, Is.InRange(2, 4), at + ": 2-4 graves (owner)");
                    for (int i = 0; i < a.GraveCount; i++)
                    {
                        var g = a.Grave(i);
                        Assert.LessOrEqual(Mathf.Abs(g.x), w / 2f, at + $": grave {i}");
                        Assert.LessOrEqual(Mathf.Abs(g.z), d / 2f, at + $": grave {i}");
                    }
                    // the beats' door point (the sim door moved back) stands in front of the drawn door
                    float doorPoint = -(d / 2f + 0.07f - ChurchLooks.DoorBack(look, w, d));
                    Assert.Less(doorPoint, a.Door.z - 0.03f, at + ": the beats stand before the door");
                    Assert.Greater(doorPoint, a.Door.z - 0.2f, at + ": and near it");
                }
        }
    }
}
