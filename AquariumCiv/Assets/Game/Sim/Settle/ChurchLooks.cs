using System;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>#923 (decisions.md 2026-12-07, research 36): which church a box draws. It follows the box's lean (the founders' house set),
    /// with a village look and a town look: A = the log church, then the Norman stone church; C = the small stave church, then the tiered
    /// stave church.</summary>
    public enum ChurchLook { AVillage, ATown, CVillage, CTown }

    /// <summary>
    /// #923: the church looks' spots, shared by the view (the mesh, <c>ChurchDressing</c>'s door, garland and bunting anchors) and the life
    /// plan (the graves, where funerals and the remembering go). Numbers are the Blender builders' (<c>F:/GameDev-media/building-looks/church/church.py</c>):
    /// the design's own space (x right, y back: the front, with the door, at -y; z up) on its 0.44 x 0.73 lot. A real lot draws the design
    /// scaled by <see cref="Fit"/>: one scale <c>k</c> from the lot (the smaller of width and depth over the design's), then a stretch along
    /// x only (at most <see cref="StretchMax"/>) so the bigger lot (#923: about 0.52 x 0.76) gets a wider church, not only a taller one. An
    /// old save keeps its lot (0.42-0.46 x 0.70-0.76) and draws the same design a little smaller. Pure C# (no engine), no dice.
    /// </summary>
    public static class ChurchLooks
    {
        public const int Count = 4;

        /// <summary>The debug panel's "Church look" cheat (0..3 = <see cref="ChurchLook"/>; -1 = the box's own). View-only state, never saved.</summary>
        public static int DebugOverride = -1;

        /// <summary>The design's lot (church.py's LW, LD) and how much wider than tall the fit may stretch it (#923 [est]).</summary>
        public const float DesignW = 0.44f, DesignD = 0.73f, StretchMax = 1.12f;

        /// <summary>Today's door face in from the lot's front edge (the old church's tower door): the beats' door point keeps its distance to the
        /// drawn door from here (<see cref="DoorBack"/>).</summary>
        public const float OldDoorIn = 0.014f;

        /// <summary>The look a box with this lean draws in this era (a camp has no church: the village look).</summary>
        public static ChurchLook Of(HouseSet lean, Era era)
        {
            if (DebugOverride >= 0 && DebugOverride < Count) return (ChurchLook)DebugOverride;
            bool town = era == Era.Town;
            return lean == HouseSet.C ? (town ? ChurchLook.CTown : ChurchLook.CVillage) : (town ? ChurchLook.ATown : ChurchLook.AVillage);
        }

        public static bool IsTown(ChurchLook l) => l == ChurchLook.ATown || l == ChurchLook.CTown;
        public static HouseSet SetOf(ChurchLook l) => l == ChurchLook.CVillage || l == ChurchLook.CTown ? HouseSet.C : HouseSet.A;

        /// <summary>One look's spots, in the design's space (see the class).</summary>
        public sealed class Spec
        {
            /// <summary>The door's outer face (y), its width and height (it stands on the ground, x 0). #935 (owner 2026-12-08, the mix): the
            /// doors 13-15% taller (A village 0.15 → 0.17, A town 0.165 → 0.19, C 0.13 → 0.15), the A garlands up with them.</summary>
            public float doorY, doorW, doorH;
            /// <summary>B83.a: the garland's ends' height over the door and its sag (C: along the walkway skirt's edge, research 36 §7).</summary>
            public float garlandZ, garlandSag;
            /// <summary>B83.a: the face the bunting is tied to (the tower's front; C: the nave's front gable), its half width and the highest tie.</summary>
            public float buntY, buntHalf, buntTop;
            /// <summary>The highest point on the axis (the vane, the cross on the spire or turret).</summary>
            public float topY, topZ;
            /// <summary>The visible bell (#923, owner: a bell in every look) on the axis or its first bell's x.</summary>
            public float bellX, bellY, bellZ;
            /// <summary>The graves (2-4, owner 2026-12-07): x, y pairs on the ground.</summary>
            public float[] graves;
            /// <summary>Where the mourners gather: by the camera-side graves (the funerals, the remembering day).</summary>
            public float mournX, mournY;
        }

        static readonly Spec[] Specs =
        {
            // A village: the log church (church.py a2_village; tower ts 0.13 at y -0.163, its door on the tower's front, its bells in the side openings)
            new Spec { doorY = -0.236f, doorW = 0.075f, doorH = 0.17f, garlandZ = 0.21f, garlandSag = 0.04f, buntY = -0.228f, buntHalf = 0.065f, buntTop = 0.36f,
                topY = -0.163f, topZ = 0.67f, bellX = -0.065f, bellY = -0.163f, bellZ = 0.3f,
                graves = new[] { -0.16f, -0.31f, -0.16f, -0.21f, 0.16f, -0.28f }, mournX = -0.16f, mournY = -0.26f },
            // A town: the Norman stone church (a1_town; the tower raised to 0.68 so the vane reaches ~0.9, owner 2026-12-07; bells in the front belfry pair)
            new Spec { doorY = -0.351f, doorW = 0.085f, doorH = 0.19f, garlandZ = 0.23f, garlandSag = 0.04f, buntY = -0.345f, buntHalf = 0.085f, buntTop = 0.68f,
                topY = -0.26f, topZ = 0.9f, bellX = -0.032f, bellY = -0.345f, bellZ = 0.6f,
                graves = new[] { -0.195f, -0.11f, -0.195f, -0.01f, -0.195f, 0.09f, 0.195f, -0.06f }, mournX = -0.195f, mournY = -0.01f },
            // C village: the small stave church (c1_village; the door in the walkway's front, the bell in the ridge turret mid-roof, lifted onto the ridge: the roof lift buried it)
            new Spec { doorY = -0.198f, doorW = 0.075f, doorH = 0.15f, garlandZ = 0.12f, garlandSag = 0.02f, buntY = -0.15f, buntHalf = 0.05f, buntTop = 0.42f,
                topY = 0f, topZ = 0.9f, bellX = 0f, bellY = 0f, bellZ = 0.675f,
                graves = new[] { -0.17f, -0.3f, 0.17f, -0.3f, -0.17f, -0.22f }, mournX = -0.17f, mournY = -0.26f },
            // C town: the tiered stave church (c1_town; the bell in the ridge tower's front opening)
            new Spec { doorY = -0.258f, doorW = 0.075f, doorH = 0.15f, garlandZ = 0.12f, garlandSag = 0.02f, buntY = -0.17f, buntHalf = 0.05f, buntTop = 0.5f,
                topY = -0.02f, topZ = 0.97f, bellX = 0f, bellY = -0.051f, bellZ = 0.716f,
                graves = new[] { -0.19f, -0.3f, 0.19f, -0.3f, -0.2f, 0.28f }, mournX = -0.19f, mournY = -0.3f },
        };

        public static Spec SpecOf(ChurchLook l) => Specs[Math.Max(0, Math.Min(Count - 1, (int)l))];

        /// <summary>The design-to-lot scale for a lot of <paramref name="w"/> x <paramref name="d"/>: <paramref name="k"/> on every axis, then
        /// <paramref name="sx"/> more along x (1..<see cref="StretchMax"/>).</summary>
        public static void Fit(float w, float d, out float k, out float sx)
        {
            if (w <= 0f) w = DesignW;
            if (d <= 0f) d = DesignD;
            k = Math.Min(w / DesignW, d / DesignD);
            sx = Math.Max(1f, Math.Min(StretchMax, w / (DesignW * k)));
        }

        /// <summary>How far the drawn door face stands behind today's (<see cref="OldDoorIn"/> in from the lot's front): the beats' door point
        /// (the lot's door, 0.07 u out) moves back by this much so the people stand at the door they see. Negative: in front.</summary>
        public static float DoorBack(ChurchLook l, float w, float d)
        {
            Fit(w, d, out float k, out _);
            return (d / 2f - OldDoorIn) - (-SpecOf(l).doorY * k);
        }

        /// <summary>#923 [est]: the mourners' spot stands this far outside the lot's edge nearest the graves (on walkable ground; the view
        /// fans them out from there, facing the graves).</summary>
        public const float MournOut = 0.05f;

        /// <summary>The graves the mourners face, in the lot's own frame: <paramref name="lx"/> to the right, <paramref name="lz"/> back from
        /// the middle (the front is -z).</summary>
        public static void GravesLocal(ChurchLook l, float w, float d, out float lx, out float lz)
        {
            Fit(w, d, out float k, out float sx);
            var s = SpecOf(l);
            lx = s.mournX * k * sx; lz = s.mournY * k;
        }

        /// <summary>The mourners' spot (funerals, the remembering day) in the lot's frame: the graves' spot pushed out over the lot's nearer
        /// edge (the side or the front) to <see cref="MournOut"/> past it, so the plan walks them to open ground beside the graves.</summary>
        public static void MournLocal(ChurchLook l, float w, float d, out float lx, out float lz)
        {
            GravesLocal(l, w, d, out lx, out lz);
            float toSide = w / 2f - Math.Abs(lx), toEnd = d / 2f - Math.Abs(lz);
            if (toSide <= toEnd) lx = Math.Sign(lx == 0f ? -1f : lx) * (w / 2f + MournOut);
            else lz = Math.Sign(lz == 0f ? -1f : lz) * (d / 2f + MournOut);
        }

        /// <summary>A lot-frame point (x right, z back) on the ground of the box (the lot turned by its yaw, as the view draws it).</summary>
        public static void ToBox(Lot lot, float lx, float lz, out float x, out float z)
        {
            float r = lot.yaw * (MathF.PI / 180f), c = MathF.Cos(r), s = MathF.Sin(r);
            x = lot.x + lx * c + lz * s;
            z = lot.z - lx * s + lz * c;
        }
    }
}
