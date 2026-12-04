// #861 (docs/design/animation-specs.md B83.a, B83.b): the church day's things, code-built from the palette (no imported art): the garland
// over the door (a sagging rope of 8 leaf-green boxes with 5 flower dots in the season's colours; evergreen with red berries in winter), a
// bunting pole, a string of bunting from the tower to a pole (unrolled as far as the beat has walked it), the door lanterns, the door
// standing open, the windows lit full while people are inside. The church's own mesh is Pieces.Church (its door on the tower's -z face);
// the numbers here follow it. CampLife.Church places and shows them.
using UnityEngine;

namespace AquariumCiv.View
{
    public static class ChurchDressing
    {
        /// <summary>Pieces.Church's tower: its centre's distance in from the lot's front edge, its half width, its height; the door's size and its
        /// centre's height, and how far the door's face stands out of the tower's middle.</summary>
        public const float TowerIn = 0.12f, TowerHalf = 0.1f, TowerH = 0.66f, DoorW = 0.08f, DoorH = 0.16f, DoorY = 0.1f, DoorFace = 0.106f;
        /// <summary>B83.a [est]: the garland's span across the door, its height at the ends, its sag; the bunting poles' height.</summary>
        public const float GarlandSpan = 0.2f, GarlandY = 0.2f, GarlandSag = 0.05f, PoleH = 0.34f;
        /// <summary>B83.b: the door swings this far open (degrees).</summary>
        public const float DoorOpenDeg = 80f;

        /// <summary>The door's face centre in the church's own frame (origin the lot's middle on the ground, -z its front).</summary>
        public static Vector3 DoorLocal(float d) => new Vector3(0f, DoorY, -d / 2f + TowerIn - DoorFace);

        /// <summary>B83.a: the garland, in the church's frame (over the door).</summary>
        public static Mesh Garland(float d, bool winter)
        {
            var mb = new MeshBuilder(8611) { jitter = 0f };
            var door = DoorLocal(d);
            float z = door.z - 0.012f;
            Vector3 P(float u) => new Vector3(Mathf.Lerp(-GarlandSpan / 2f, GarlandSpan / 2f, u), GarlandY - GarlandSag * 4f * u * (1f - u), z);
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
        public static Mesh Doorway(float d)
        {
            var mb = new MeshBuilder(8616) { jitter = 0f };
            var door = DoorLocal(d);
            mb.Box(door + new Vector3(0f, 0f, -0.0015f), new Vector3(DoorW, DoorH, 0.012f), Palette.Frame);
            var m = mb.ToMesh("Church_Doorway"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>B83.b: the door leaf, its hinge (the door's left edge) at the origin, closed along +x.</summary>
        public static Mesh DoorLeaf()
        {
            var mb = new MeshBuilder(8617) { jitter = 0f };
            mb.Box(new Vector3(DoorW / 2f, 0f, 0f), new Vector3(DoorW, DoorH, 0.01f), Palette.Door);
            var m = mb.ToMesh("Church_DoorLeaf"); m.hideFlags = HideFlags.DontSave;
            return m;
        }

        /// <summary>The door leaf's hinge in the church's frame.</summary>
        public static Vector3 HingeLocal(float d) => DoorLocal(d) + new Vector3(-DoorW / 2f, 0f, -0.009f);

        /// <summary>B83.b: the windows lit full (people inside), over Pieces.Church's own, in the church's frame.</summary>
        public static Mesh WindowsLit(float w, float d)
        {
            var mb = new MeshBuilder(8618) { jitter = 0f };
            float nw = w * 0.8f, nd = d * 0.72f;
            var nave = new Vector3(0f, 0f, d * 0.12f);
            mb.emission = 1f;
            for (int k = -1; k <= 1; k++)
                foreach (int s in new[] { -1, 1 })
                    mb.Box(nave + new Vector3(s * (nw / 2f + 0.008f), 0.26f, k * nd * 0.28f), new Vector3(0.012f, 0.1f, 0.047f), Palette.FireCore);
            mb.emission = 0f;
            var m = mb.ToMesh("Church_WindowsLit"); m.hideFlags = HideFlags.DontSave;
            return m;
        }
    }
}
