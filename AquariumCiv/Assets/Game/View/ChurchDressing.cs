// #861 (docs/design/animation-specs.md B83.a, B83.b): the church day's things, code-built from the palette (no imported art): the garland
// over the door (a sagging rope of 8 leaf-green boxes with 5 flower dots in the season's colours; evergreen with red berries in winter), a
// bunting pole, a string of bunting from the tower to a pole (unrolled as far as the beat has walked it), the door lanterns, the door
// standing open, the windows lit full while people are inside. The church's own mesh is Pieces.Church (#923: four looks, PiecesChurch);
// every anchor here is the look's (Anchors, from Sim's ChurchLooks: the door, the garland's height, the face the bunting is
// tied to), so the dressing lines up on the log church's tower, the Norman tower and the stave churches' walkway and gable alike.
// CampLife.Church places and shows them.
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static class ChurchDressing
    {
        /// <summary>B83.a [est]: the garland's span across the door; the bunting poles' height.</summary>
        public const float GarlandSpan = 0.2f, PoleH = 0.34f;
        /// <summary>B83.b: the door swings this far open (degrees).</summary>
        public const float DoorOpenDeg = 80f;

        /// <summary>
        /// #923: one church look's anchors on a lot of <see cref="w"/> x <see cref="d"/>, in the church's own frame (origin the lot's middle on the
        /// ground, -z its front): the design's numbers (<see cref="ChurchLooks.Spec"/>) through the same fit as the mesh (<see cref="ChurchLooks.Fit"/>).
        /// </summary>
        public readonly struct Anchors
        {
            public readonly ChurchLook look;
            public readonly float w, d, k, sx;
            public Anchors(ChurchLook look, float w, float d)
            {
                this.look = look; this.w = w; this.d = d;
                ChurchLooks.Fit(w, d, out k, out sx);
            }
            ChurchLooks.Spec S => ChurchLooks.SpecOf(look);
            /// <summary>The door's size.</summary>
            public float DoorW => S.doorW * k * sx;
            public float DoorH => S.doorH * k;
            /// <summary>The door's face centre (the door stands on the ground).</summary>
            public Vector3 Door => new Vector3(0f, DoorH / 2f, S.doorY * k);
            /// <summary>The door leaf's hinge (its left edge, a little proud of the face).</summary>
            public Vector3 Hinge => Door + new Vector3(-DoorW / 2f, 0f, -0.009f);
            /// <summary>B83.a: the garland's ends' height and its sag (C: along the walkway skirt's edge).</summary>
            public float GarlandY => S.garlandZ * k;
            public float GarlandSag => S.garlandSag * k;
            /// <summary>B83.a: the face the bunting is tied to (the tower's front; C: the nave's front gable): its z, half width, highest tie.</summary>
            public float BuntFaceZ => S.buntY * k;
            public float BuntHalf => S.buntHalf * k * sx;
            public float BuntTop => S.buntTop * k;
            /// <summary>The highest point (the vane, the cross) and the visible bell.</summary>
            public Vector3 Top => new Vector3(0f, S.topZ * k, S.topY * k);
            public Vector3 Bell => new Vector3(S.bellX * k * sx, S.bellZ * k, S.bellY * k);
            /// <summary>The graves (lot frame, on the ground).</summary>
            public int GraveCount => S.graves.Length / 2;
            public Vector3 Grave(int i) => new Vector3(S.graves[2 * i] * k * sx, 0f, S.graves[2 * i + 1] * k);
        }

        /// <summary>#923: the anchors of the church a box with this lean draws in this era (the cheat's look over it).</summary>
        public static Anchors Of(HouseSet lean, AquariumCiv.Sim.Era era, float w, float d) => new Anchors(ChurchLooks.Of(lean, era), w, d);

        /// <summary>B83.a: the garland, in the church's frame (over the door).</summary>
        public static Mesh Garland(in Anchors an, bool winter)
        {
            var mb = new MeshBuilder(8611) { jitter = 0f };
            var door = an.Door;
            float z = door.z - 0.012f, gy = an.GarlandY, sag = an.GarlandSag;
            Vector3 P(float u) => new Vector3(Mathf.Lerp(-GarlandSpan / 2f, GarlandSpan / 2f, u), gy - sag * 4f * u * (1f - u), z);
            var rope = winter ? Palette.Pine : Palette.LeafB;
            for (int i = 0; i < 8; i++)
            {
                var a = P(i / 8f); var b = P((i + 1) / 8f);
                var mid = (a + b) * 0.5f; var dir = b - a;
                mb.Box(mid, new Vector3(dir.magnitude + 0.004f, 0.018f, 0.018f), i % 2 == 0 ? rope : (winter ? Palette.Moss : Palette.LeafA), Quaternion.FromToRotation(Vector3.right, dir));
            }
            for (int k = 0; k < 5; k++)
            {
                var at = P((k + 0.5f) / 5f) + new Vector3(0f, 0.004f, -0.01f);
                var col = winter ? Palette.Accents[0] : Palette.Flowers[k % Palette.Flowers.Length];
                mb.Ico(at, winter ? 0.007f : 0.009f, Vector3.one, col, 0.05f);
            }
            var m = mb.ToMesh("Church_Garland"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.a: the kid's bunch of flowers tucked in the garland's middle.</summary>
        public static Mesh Flowers()
        {
            var mb = new MeshBuilder(8612) { jitter = 0f };
            for (int k = 0; k < 4; k++) mb.Ico(new Vector3((k - 1.5f) * 0.008f, (k & 1) * 0.006f, 0f), 0.008f, Vector3.one, Palette.Flowers[(k + 1) % Palette.Flowers.Length], 0.05f);
            mb.Box(new Vector3(0f, -0.012f, 0f), new Vector3(0.006f, 0.02f, 0.006f), Palette.LeafB);
            var m = mb.ToMesh("Church_Flowers"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.a: a bunting pole (its foot at the origin), as the festival's (FestivalDressing).</summary>
        public static Mesh Pole()
        {
            var mb = new MeshBuilder(8613) { jitter = 0f };
            mb.Box(new Vector3(0f, PoleH * 0.5f, 0f), new Vector3(0.02f, PoleH, 0.02f), Palette.Timber);
            mb.Ico(new Vector3(0f, PoleH + 0.008f, 0f), 0.012f, Vector3.one, Palette.Accents[1], 0.05f);
            var m = mb.ToMesh("Church_Pole"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.a: the bunting strung from <paramref name="a"/> to <paramref name="b"/> (box space), unrolled to <paramref name="share"/> of it.</summary>
        public static Mesh Bunting(Vector3 a, Vector3 b, float share, int salt)
        {
            var mb = new MeshBuilder(8614 + salt) { jitter = 0f };
            Color[] cols = { Palette.Terracotta, Palette.FlameCoreA, Palette.Plaster, Palette.Flowers[3], Palette.Water };
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(3, Mathf.RoundToInt(len / 0.09f));
            Vector3 P(float u) => Vector3.Lerp(a, b, u) + Vector3.down * (0.08f * 4f * u * (1f - u));
            int shown = Mathf.Clamp(Mathf.FloorToInt(n * Mathf.Clamp01(share) + 1e-3f), 0, n);
            for (int k = 0; k < shown; k++)
            {
                float u0 = (k + 0.15f) / n, u1 = (k + 0.85f) / n, um = (k + 0.5f) / n;
                var p0 = P(u0); var p1 = P(u1); var tip = P(um) + Vector3.down * 0.05f;
                var col = cols[(k + salt) % cols.Length];
                mb.Tri(p0, p1, tip, col); mb.Tri(p1, p0, tip, col);
            }
            // the string itself, as far as it is unrolled
            for (int k = 0; k < shown; k++)
            {
                var p0 = P(k / (float)n); var p1 = P((k + 1) / (float)n);
                mb.Box((p0 + p1) * 0.5f, new Vector3((p1 - p0).magnitude, 0.003f, 0.003f), Palette.Canvas, Quaternion.FromToRotation(Vector3.right, p1 - p0));
            }
            var m = mb.ToMesh("Church_Bunting"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.a: a lantern by the door (Pieces.Lantern, lit), its foot at the origin.</summary>
        public static Mesh Lantern()
        {
            var mb = new MeshBuilder(8615) { jitter = 0f };
            Pieces.Lantern(mb, Vector3.zero, 0.5f);
            var m = mb.ToMesh("Church_Lantern"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.b: the dark doorway the open door shows, in the church's frame.</summary>
        public static Mesh Doorway(in Anchors a)
        {
            var mb = new MeshBuilder(8616) { jitter = 0f };
            mb.Box(a.Door + new Vector3(0f, 0f, -0.0015f), new Vector3(a.DoorW, a.DoorH, 0.012f), Palette.Frame);
            var m = mb.ToMesh("Church_Doorway"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.b: the door leaf, its hinge (the door's left edge) at the origin, closed along +x.</summary>
        public static Mesh DoorLeaf(in Anchors a)
        {
            var mb = new MeshBuilder(8617) { jitter = 0f };
            mb.Box(new Vector3(a.DoorW / 2f, 0f, 0f), new Vector3(a.DoorW, a.DoorH, 0.01f), Palette.Door);
            var m = mb.ToMesh("Church_DoorLeaf"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.b: the windows lit full (people inside), in the church's frame: #923, every #896 window face of the look's own mesh
        /// (its glass, its shutter holes), copied a hair out along its normal and glowing, so it fits any look.</summary>
        public static Mesh WindowsLit(in Anchors a)
        {
            var src = new MeshBuilder(8619);
            Pieces.DrawChurchLook(src, a.look, a.w, a.d, 8619);
            var mb = new MeshBuilder(8618) { jitter = 0f };
            mb.emission = 1f;
            LitWindowFaces(src, mb);
            mb.emission = 0f;
            src.Free();
            var m = mb.ToMesh("Church_WindowsLit"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>#923: copies <paramref name="src"/>'s #896 window faces (<see cref="MeshBuilder.DayDark"/>) into <paramref name="into"/> as glowing
        /// faces 2 mm out; returns how many.</summary>
        public static int LitWindowFaces(MeshBuilder src, MeshBuilder into)
        {
            int n = 0;
            for (int t = 0; t + 2 < src.tris.Count; t += 3)
            {
                int i0 = src.tris[t], i1 = src.tris[t + 1], i2 = src.tris[t + 2];
                if (src.uvs[i0].y != MeshBuilder.DayDark) continue;
                var off = src.normals[i0] * 0.002f;
                into.Tri(src.verts[i0] + off, src.verts[i1] + off, src.verts[i2] + off, Palette.FireCore);
                n++;
            }
            return n;
        }
    }
}
