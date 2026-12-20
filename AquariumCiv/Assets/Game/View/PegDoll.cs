using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The peg-doll villager's meshes (style kit, life-in-the-box §9): body + head as one mesh (tapered tunic, belt,
    /// round head, hair or a straw hat, and an optional bright accent: a headband for camp people, a sash for a role),
    /// one stub-arm mesh used for both arms, and code-built props at 1.5–2× real size so they read at full-box zoom.
    /// No faces, no rigs: every move is a transform of these parts. Adults are ~0.22 u tall; kids are 0.68×.
    /// </summary>
    public static partial class PegDoll
    {
        /// <summary>#267: the brown, murky water of a bucket scooped while the pond is dry.</summary>
        static readonly Color MuddyWater = new Color(0.42f, 0.30f, 0.17f);

        /// <summary>#358: the ball prop's radius as built (a held ball is drawn at the prop scale; the play group's flying ball scales to r 0.035).</summary>
        public const float BallMeshR = 0.04f;

        public struct Look
        {
            public Color tunic, skin, hair;
            public int hairStyle;
            public bool camp;
            /// <summary>Alpha 0 = no accent.</summary>
            public Color accent;
            /// <summary>A role holder (notable-roles §6): a wide sash and a headband in the role's colour, in every era, so
            /// the chief or the miller can be spotted at the default zoom.</summary>
            public bool role;
            /// <summary>#1069: the office's own look (office-looks.md); None for a plain role sash or no role. Kids never hold one.</summary>
            public Office office;
        }

        /// <summary>Picks a doll's colours from a seed (stable across rebuilds). Camp people wear hide tones and always
        /// get a bright headband (spike polish note); others get one only when <paramref name="accent"/> ≥ 0.</summary>
        public static Look PickLook(int seed, bool camp, bool kid, int accent)
        {
            var rng = new System.Random(seed * 7919 + 13);
            T Pick<T>(T[] a) => a[rng.Next(a.Length)];
            var look = new Look
            {
                tunic = Pick(Palette.Tunics),
                skin = Pick(Palette.Skins),
                hair = Pick(Palette.Hair),
                hairStyle = rng.Next(4),
                camp = camp,
            };
            if ((kid || camp) && look.hairStyle == 3) look.hairStyle = 0; // straw hats are for village fieldwork; a hat would hide the camp headband
            if (camp) look.tunic = Color.Lerp(look.tunic, Palette.Hide, 0.4f);
            int a = accent >= 0 ? accent : camp ? rng.Next(Palette.Accents.Length) : -1;
            look.accent = a >= 0 ? Palette.Accents[a % Palette.Accents.Length] : Color.clear;
            return look;
        }

        /// <summary>Body + head (+ hair/hat + accent) at scale <paramref name="s"/>, feet at the origin, facing local -z.</summary>
        public static void Body(MeshBuilder mb, Look look, float s)
        {
            var tunic = look.tunic;
            float bodyH = BodyH * s;
            if (look.office == Office.Priest)
                mb.Prism(Vector3.zero, 0.066f * s, 0.040f * s, bodyH, 10, tunic, topCol: tunic); // #1069: a robe to the ground, no belt
            else
            {
                mb.Prism(Vector3.zero, 0.055f * s, 0.038f * s, bodyH, 8, tunic, topCol: tunic);
                mb.Prism(new Vector3(0, bodyH * 0.42f, 0), 0.049f * s, 0.046f * s, 0.012f * s, 8, Color.Lerp(tunic, Palette.Door, 0.6f)); // belt
            }
            bool hasAccent = look.accent.a > 0.5f;
            if (hasAccent && (!look.camp || look.role))
            {
                // A sash over one shoulder: a band tilted 28 degrees that hugs the tunic (nothing sticks out > 0.004 u). A role
                // holder's is twice as wide, the one thing on them that reads as "someone" at full-box zoom.
                Band(mb, s, BodyH * 0.62f * s, 0.046f * s * Mathf.Sin(28f * Mathf.Deg2Rad), (look.role ? 0.014f : 0.007f) * s, 0f, Mathf.PI * 2f, 10, look.accent, 0.003f);
            }
            if (look.office != Office.None) OfficeBody(mb, look, s);
            float headY = HeadY * s;
            mb.Ico(new Vector3(0, headY, 0), HeadR * s, Vector3.one, look.skin, 0.06f);
            if (look.office != Office.None && OfficeHidesHair(look.office))
            {
                OfficeHead(mb, look, s, headY); // #1069: the office's hat over the hair
            }
            else if (look.hairStyle == 3)
            {
                mb.Prism(new Vector3(0, headY + 0.022f * s, 0), 0.075f * s, 0.075f * s, 0.008f * s, 10, Palette.Straw);
                mb.Prism(new Vector3(0, headY + 0.03f * s, 0), 0.036f * s, 0.028f * s, 0.03f * s, 8, Palette.Straw);
                if (hasAccent) mb.Prism(new Vector3(0, headY + 0.03f * s, 0), 0.037f * s, 0.035f * s, 0.01f * s, 8, look.accent, capTop: false);
            }
            else
            {
                var cap = look.hairStyle == 2 && look.camp ? Palette.Hide : look.hair;
                mb.Ico(new Vector3(0, headY + 0.012f * s, 0.008f * s), 0.047f * s, new Vector3(1f, 0.8f, 1f), cap, 0.05f);
                if (look.hairStyle == 1) mb.Ico(new Vector3(0, headY + 0.02f * s, 0.045f * s), 0.02f * s, Vector3.one, cap, 0.05f);
                if (hasAccent && look.role && !look.camp && look.office == Office.None)
                {
                    // The role's headband (camp people already wear one, below).
                    mb.Prism(new Vector3(0, headY - 0.002f * s, 0.004f * s), 0.0505f * s, 0.049f * s, 0.022f * s, 9, look.accent, capTop: false);
                }
                if (hasAccent && look.camp)
                {
                    // A collar band in the same colour: with the headband it gives the accent enough pixels to show as a
                    // dot of colour at full-box zoom, even on the trodden dirt round the fire (tester #31).
                    mb.Prism(new Vector3(0, BodyH * 0.8f * s, 0), 0.0445f * s, 0.040f * s, 0.024f * s, 8, look.accent);
                    // Headband: a bright ring round the brow, wide enough to read as a dot of colour at full zoom.
                    mb.Prism(new Vector3(0, headY - 0.002f * s, 0.004f * s), 0.0505f * s, 0.049f * s, 0.022f * s, 9, look.accent, capTop: false);
                }
                if (look.office != Office.None) OfficeHead(mb, look, s, headY); // #1069: over the hair (the chief's feathers, the lord's circlet, the guildmaster's hat)
            }
        }

        /// <summary>The tunic's (circumscribed) radius at height <paramref name="y"/> (already scaled by the doll's scale).</summary>
        public static float TunicRadius(float y, float s) => (0.055f - 0.017f * Mathf.Clamp01(y / (BodyH * s))) * s;

        /// <summary>
        /// A thin band that follows the tunic's taper, <paramref name="standoff"/> proud of it: centre height
        /// <paramref name="yc"/> + <paramref name="amp"/>Â·cos(angle) (a tilted ring when it runs all the way round),
        /// <paramref name="halfH"/> half its width, over the angles a0..a1 (x = cos, z = sin; the front is 3Ï/2).
        /// </summary>
        public static void Band(MeshBuilder mb, float s, float yc, float amp, float halfH, float a0, float a1, int segs, Color col, float standoff)
        {
            Vector3 P(float a, float dy)
            {
                float y = yc + amp * Mathf.Cos(a) + dy;
                float r = TunicRadius(y, s) + standoff * s;
                return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < segs; i++)
            {
                float t0 = Mathf.Lerp(a0, a1, i / (float)segs), t1 = Mathf.Lerp(a0, a1, (i + 1) / (float)segs);
                mb.Quad(P(t0, -halfH), P(t0, halfH), P(t1, halfH), P(t1, -halfH), col);
            }
        }

        /// <summary>The thin strap across the chest of someone carrying a back bundle (a body part, so it hugs the tunic at any scale).</summary>
        public static void ChestStrap(MeshBuilder mb, float s)
        {
            Band(mb, s, BodyH * 0.72f * s, -0.032f * s, 0.0045f * s, Mathf.PI * 1.17f, Mathf.PI * 1.83f, 6, Palette.Timber, 0.0025f);
        }

        /// <summary>One stub arm: pivot (shoulder) at the origin, hanging down -y, sleeve in the tunic colour, skin hand.</summary>
        public static void Arm(MeshBuilder mb, Look look, float s)
        {
            mb.Prism(Vector3.zero, 0.014f * s, 0.012f * s, ArmLen * s, 5, Sleeve(look), Quaternion.Euler(0, 0, 180f), true, true, look.skin);
        }

        // ---------------- props ----------------
        static readonly Dictionary<PropKind, Mesh> propCache = new();

        static Mesh babyMesh;

        /// <summary>#192: the colour of a baby's wrap and straps. Not a tunic's colour, not a stone's or a leaf's: it has to read at phone size on any carrier (tester run 6: pale pink didn't).</summary>
        public static Color BabyWrap => Palette.Accents[4];

        /// <summary>#192: a swaddled baby, shared by every carrier: a wrapped body and a skin-toned head, the middle at the origin, half a doll tall, far too big for a baby so it reads at default zoom.</summary>
        public static Mesh BabyMesh()
        {
            if (babyMesh != null) return babyMesh;
            var mb = new MeshBuilder(192) { jitter = 0.01f };
            var wrap = BabyWrap;
            mb.Prism(new Vector3(0f, -0.056f, 0f), 0.034f, 0.044f, 0.086f, 7, wrap, null, true, true, wrap);
            mb.Ico(new Vector3(0f, 0.052f, 0f), 0.036f, Vector3.one, Palette.Skins[1], 0.05f);
            babyMesh = mb.ToMesh("DollBaby");
            babyMesh.hideFlags = HideFlags.DontSave;
            return babyMesh;
        }

        /// <summary>#192: two wide straps crossed over the chest of someone with a baby on their back, in the wrap's colour: what tells the back from the arms when the carrier faces you.</summary>
        public static void BabyStraps(MeshBuilder mb, float s)
        {
            Band(mb, s, BodyH * 0.66f * s, 0.03f * s, 0.008f * s, 0f, Mathf.PI * 2f, 10, BabyWrap, 0.0035f);
            Band(mb, s, BodyH * 0.66f * s, -0.03f * s, 0.008f * s, 0f, Mathf.PI * 2f, 10, BabyWrap, 0.0035f);
        }

        /// <summary>Look-fix: the caught rabbit's build scale, and its scruff (where a hand holds it up) in the prop's frame.</summary>
        public const float RabbitPropScale = 0.64f;
        public static readonly Vector3 RabbitScruff = new Vector3(0f, -0.004f, 0.078f) * RabbitPropScale;

        /// <summary>Look-fix: a rabbit held in the hand hangs from its scruff, head up, whatever the arm does (turned with the doll only):
        /// the prop's +z (its head) up, its ears and belly toward where the doll faces.</summary>
        public static readonly Quaternion RabbitHang = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-90f, 0f, 0f);

        /// <summary>A shared prop mesh (palette colours only), built once. The grip is at the origin.</summary>
        public static Mesh PropMesh(PropKind kind)
        {
            if (kind == PropKind.None) return null;
            if (propCache.TryGetValue(kind, out var m) && m != null) return m;
            var mb = new MeshBuilder(31 + (int)kind) { jitter = 0.02f };
            BuildProp(mb, kind);
            m = mb.ToMesh("Prop_" + kind);
            m.hideFlags = HideFlags.DontSave;
            propCache[kind] = m;
            return m;
        }

        /// <summary>Prop geometry at 1.5–2× real size (life-in-the-box §5), grip at the origin, pointing local +y / -z.</summary>
        public static void BuildProp(MeshBuilder mb, PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Axe:
                {
                    // Handle 0.2 × 0.018; head 0.06 tall × 0.07 long: an Iron poll round the handle and a pale steel wedge
                    // whose edge points forward (-z), so the head reads from the side as a bright triangle.
                    mb.Box(new Vector3(0, 0.05f, 0), new Vector3(0.018f, 0.2f, 0.018f), Palette.WoodLight);
                    const float yc = 0.115f, z0 = -0.014f, z1 = -0.056f;
                    mb.Box(new Vector3(0, yc, 0), new Vector3(0.026f, 0.06f, 0.028f), Palette.Iron);
                    Vector3 A = new(-0.012f, yc + 0.03f, z0), B = new(0.012f, yc + 0.03f, z0), C = new(0.012f, yc - 0.03f, z0), D = new(-0.012f, yc - 0.03f, z0);
                    Vector3 E = new(0, yc + 0.036f, z1), F = new(0, yc - 0.036f, z1), inside = new(0, yc, (z0 + z1) * 0.5f);
                    mb.QuadOut(B, E, F, C, inside, Palette.RockLight);
                    mb.QuadOut(A, D, F, E, inside, Palette.RockLight);
                    mb.TriOut(A, B, E, inside, Palette.RockLight);
                    mb.TriOut(D, C, F, inside, Palette.RockLight);
                    break;
                }
                case PropKind.Hoe:
                {
                    // Handle 0.24 × 0.016; blade 0.055 wide × 0.05 deep, angled 70 degrees to the handle (down and forward),
                    // an Iron neck and a pale steel edge.
                    mb.Box(new Vector3(0, 0.07f, 0), new Vector3(0.016f, 0.24f, 0.016f), Palette.WoodLight);
                    var top = new Vector3(0, 0.185f, 0);
                    var d = new Vector3(0, -Mathf.Cos(70f * Mathf.Deg2Rad), -Mathf.Sin(70f * Mathf.Deg2Rad));
                    var q = Quaternion.LookRotation(d, Vector3.up);
                    mb.Box(top + d * 0.015f, new Vector3(0.034f, 0.008f, 0.03f), Palette.Iron, q, true);
                    mb.Box(top + d * 0.041f, new Vector3(0.055f, 0.008f, 0.022f), Palette.RockLight, q, true);
                    break;
                }
                case PropKind.Spear:
                    mb.Box(new Vector3(0, 0.06f, 0), new Vector3(0.008f, 0.22f, 0.008f), Palette.WoodLight);
                    mb.Prism(new Vector3(0, 0.17f, 0), 0.012f, 0f, 0.035f, 4, Palette.RockLight);
                    break;
                case PropKind.Rabbit:
                {
                    // #283: a caught rabbit slung across the shoulders (the shoulder slot turns local z across the body): fur body,
                    // head and hanging ears at +z, white tail and haunch at -z, dangling feet. Drawn big so it reads at phone size.
                    // Look-fix (visit loop): a box rabbit's size (about 1.1x RabbitDoll), not 1.45x (it was longer than the hunter), and a
                    // less pale belly, so the catch reads as the same animal that grazed, not a towering white thing.
                    var fur = new Color(0.62f, 0.45f, 0.29f); var belly = Color.Lerp(fur, Color.white, 0.3f);
                    var dark = new Color(0.20f, 0.14f, 0.12f); var white = new Color(0.98f, 0.97f, 0.94f);
                    mb.M = Matrix4x4.Scale(Vector3.one * RabbitPropScale); // 0.14 u nose to tail, the grazing rabbit's ~0.12
                    mb.Ico(new Vector3(0f, -0.010f, -0.020f), 0.044f, new Vector3(0.85f, 0.85f, 1.35f), fur, 0.05f, belly);
                    mb.Ico(new Vector3(0f, -0.016f, 0.050f), 0.030f, new Vector3(0.9f, 0.9f, 1.2f), fur, 0.05f, belly);
                    mb.Ico(new Vector3(0f, -0.030f, 0.098f), 0.024f, new Vector3(0.85f, 0.9f, 1.2f), fur, 0.05f, belly);       // head, hanging
                    mb.Ico(new Vector3(0.012f, -0.062f, 0.088f), 0.010f, new Vector3(0.4f, 2.2f, 0.5f), dark, 0.03f);         // ears hang down
                    mb.Ico(new Vector3(-0.012f, -0.062f, 0.088f), 0.010f, new Vector3(0.4f, 2.2f, 0.5f), dark, 0.03f);
                    mb.Ico(new Vector3(0f, -0.004f, -0.082f), 0.019f, Vector3.one, white, 0.05f);                             // the white tail
                    mb.Ico(new Vector3(0.020f, -0.050f, -0.050f), 0.011f, new Vector3(0.7f, 1.8f, 0.9f), belly, 0.04f);       // feet hang
                    mb.Ico(new Vector3(-0.020f, -0.050f, -0.050f), 0.011f, new Vector3(0.7f, 1.8f, 0.9f), belly, 0.04f);
                    mb.M = Matrix4x4.identity;
                    break;
                }
                case PropKind.Basket:
                    mb.Prism(new Vector3(0, -0.01f, 0), 0.032f, 0.042f, 0.04f, 8, Palette.Thatch, topCol: Palette.Ember);
                    break;
                case PropKind.FishBasket: // #543
                    FishRackPieces.FishBasket(mb);
                    break;
                case PropKind.Bowl: // #365 B9: a small clay bowl of stew (0.03 tall, 0.07 across), carried in the left hand
                    // the user's review of #692 part 1 (B30.b): full, the stew's deep red-brown with bits in it, so a filled bowl reads
                    mb.Prism(new Vector3(0, -0.012f, 0), 0.018f, 0.036f, 0.03f, 8, Palette.Terracotta, topCol: new Color(0.50f, 0.17f, 0.10f));
                    mb.Ico(new Vector3(0.010f, 0.019f, 0.004f), 0.007f, new Vector3(1f, 0.6f, 1f), new Color(0.95f, 0.55f, 0.15f), 0.1f);
                    mb.Ico(new Vector3(-0.009f, 0.019f, -0.006f), 0.006f, new Vector3(1f, 0.6f, 1f), new Color(0.45f, 0.62f, 0.22f), 0.1f);
                    mb.Ico(new Vector3(-0.002f, 0.020f, 0.011f), 0.006f, new Vector3(1f, 0.6f, 1f), new Color(0.72f, 0.40f, 0.26f), 0.1f);
                    break;
                case PropKind.Mug: // B86: an ale mug held by its handle (the grip): a wooden tankard 0.026 across, 0.034 tall, an iron band, a cream head
                    mb.Prism(new Vector3(0f, -0.016f, -0.016f), 0.0125f, 0.0135f, 0.034f, 8, Palette.WoodLight, topCol: new Color(0.95f, 0.9f, 0.74f));
                    mb.Prism(new Vector3(0f, -0.006f, -0.016f), 0.0143f, 0.0143f, 0.005f, 8, Palette.Iron);
                    mb.Box(new Vector3(0f, 0.001f, -0.002f), new Vector3(0.005f, 0.022f, 0.006f), Palette.Timber); // the handle in the hand
                    break;
                case PropKind.BowlEmpty: // the user's review of #692 part 1: the same bowl, empty (the dark clay inside)
                    mb.Prism(new Vector3(0, -0.012f, 0), 0.018f, 0.036f, 0.03f, 8, Palette.Terracotta, topCol: new Color(0.33f, 0.19f, 0.11f));
                    break;
                case PropKind.Sheaf:
                {
                    // Lies crosswise on the head: two cones (0.075 each, 0.15 in all) joined at a tied waist, tilted 8 degrees.
                    // Stalk end in Straw, ear end in darker Wheat (#B8913F); the Bark tie band is 0.012 wide.
                    var ear = new Color(0.722f, 0.569f, 0.247f);
                    var ax = Quaternion.Euler(0, 0, 8f);
                    var lift = new Vector3(0, 0.02f, 0);
                    var toEar = ax * Quaternion.Euler(0, 0, -90f);   // local up -> +x (the ear end)
                    var toStalk = ax * Quaternion.Euler(0, 0, 90f);  // local up -> -x (the stalk end)
                    mb.Prism(lift, 0.012f, 0.03f, 0.075f, 6, ear, toEar, true, false, ear);
                    mb.Prism(lift, 0.012f, 0.025f, 0.075f, 6, Palette.Straw, toStalk, true, false, Palette.Straw);
                    mb.Prism(lift - (ax * Vector3.right) * 0.006f, 0.016f, 0.016f, 0.012f, 6, Palette.Bark, toEar, false);
                    break;
                }
                case PropKind.Log:
                    Pieces.Log(mb, Vector3.zero, 0.02f, 0.14f, 90f, Palette.Bark);
                    break;
                case PropKind.Bundle: Bedroll(mb); break; // 2026-11-14 (the user: "the bedroll assets look weird"): a real rolled bedroll, not a box
                case PropKind.Pot:
                {
                    // 0.075 tall: a straw head-ring (r 0.03, h 0.008), a narrow foot, a wide belly (r 0.04) with a plaster
                    // stripe, a narrow neck and a flared lip.
                    var clay = Palette.Terracotta;
                    mb.Prism(new Vector3(0, -0.004f, 0), 0.03f, 0.03f, 0.008f, 8, Palette.Straw);
                    mb.Prism(new Vector3(0, 0.003f, 0), 0.017f, 0.04f, 0.026f, 8, clay, capTop: false);
                    mb.Prism(new Vector3(0, 0.029f, 0), 0.04f, 0.019f, 0.027f, 8, clay, capTop: false);
                    mb.Prism(new Vector3(0, 0.022f, 0), 0.0353f, 0.0415f, 0.007f, 8, Palette.Plaster, capTop: false);
                    mb.Prism(new Vector3(0, 0.029f, 0), 0.0415f, 0.0361f, 0.007f, 8, Palette.Plaster, capTop: false);
                    mb.Prism(new Vector3(0, 0.054f, 0), 0.019f, 0.0165f, 0.012f, 8, Color.Lerp(clay, Palette.Door, 0.25f), capTop: false);
                    mb.Prism(new Vector3(0, 0.066f, 0), 0.0165f, 0.029f, 0.009f, 8, clay, topCol: Palette.Door);
                    break;
                }
                case PropKind.Fish:
                    mb.Box(new Vector3(0, 0.035f, 0), new Vector3(0.006f, 0.1f, 0.006f), Palette.WoodLight);
                    mb.Ico(new Vector3(0, 0.0f, -0.012f), 0.016f, new Vector3(0.5f, 1.8f, 0.9f), Palette.Water, 0.05f);
                    break;
                case PropKind.Rod:
                    // A long pole (0.32) with a dark line hanging from the tip and a pale float: the fisher's outline.
                    mb.Box(new Vector3(0, 0.13f, 0), new Vector3(0.007f, 0.32f, 0.007f), Palette.WoodLight);
                    mb.Box(new Vector3(0, 0.24f, -0.004f), new Vector3(0.002f, 0.1f, 0.002f), Palette.Iron);
                    mb.Ico(new Vector3(0, 0.19f, -0.004f), 0.008f, Vector3.one, Palette.Plaster, 0.05f);
                    break;
                case PropKind.Hammer:
                    // Handle 0.13; an Iron head 0.055 × 0.03 across the top, so the stroke reads as a hammer.
                    mb.Box(new Vector3(0, 0.035f, 0), new Vector3(0.014f, 0.13f, 0.014f), Palette.WoodLight);
                    mb.Box(new Vector3(0, 0.1f, -0.008f), new Vector3(0.03f, 0.03f, 0.058f), Palette.Iron);
                    break;
                case PropKind.Broom:
                    // Handle up from the hand, a straw head down at the feet (the doll's hand hangs ~0.05 above the ground).
                    mb.Box(new Vector3(0, 0.05f, 0), new Vector3(0.012f, 0.2f, 0.012f), Palette.WoodLight);
                    mb.Prism(new Vector3(0, -0.075f, 0), 0.03f, 0.012f, 0.03f, 6, Palette.Straw, topCol: Palette.Thatch);
                    break;
                case PropKind.Sack:
                    // A plump canvas sack (0.08 tall) with a tied neck.
                    mb.Ico(new Vector3(0, 0.0f, 0), 0.042f, new Vector3(1f, 1.1f, 0.85f), Color.Lerp(Palette.Canvas, Palette.Hide, 0.35f), 0.08f);
                    mb.Prism(new Vector3(0, 0.04f, 0), 0.012f, 0.016f, 0.016f, 6, Palette.Timber);
                    break;
                case PropKind.Bow:
                {
                    // #426 (B13): a 0.16 u bark-coloured arc held at its middle, the limbs curving back, a pale string between the tips.
                    const float R = 0.1f, A = 52f;
                    int segs = 7;
                    for (int k = 0; k < segs; k++)
                    {
                        float a0 = Mathf.Lerp(-A, A, k / (float)segs) * Mathf.Deg2Rad, a1 = Mathf.Lerp(-A, A, (k + 1) / (float)segs) * Mathf.Deg2Rad;
                        var p0 = new Vector3(Mathf.Cos(a0) * R - R, Mathf.Sin(a0) * R + 0.06f, 0f);
                        var p1 = new Vector3(Mathf.Cos(a1) * R - R, Mathf.Sin(a1) * R + 0.06f, 0f);
                        var mid = (p0 + p1) * 0.5f; var d = p1 - p0;
                        float thick = Mathf.Lerp(0.011f, 0.007f, Mathf.Abs(k - (segs - 1) * 0.5f) / (segs * 0.5f));
                        mb.Box(mid, new Vector3(thick, d.magnitude + 0.003f, thick), Palette.Bark, Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg));
                    }
                    float sx = Mathf.Cos(A * Mathf.Deg2Rad) * R - R, sy = Mathf.Sin(A * Mathf.Deg2Rad) * R;
                    mb.Box(new Vector3(sx, 0.06f, 0f), new Vector3(0.003f, sy * 2f, 0.003f), Palette.Plaster);
                    mb.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.015f, 0.025f, 0.015f), Palette.WoodLight); // the grip
                    break;
                }
                case PropKind.BowFletched: // #428 (B15.b): the bow, and three arrows held at its grip, their fletch white (the feathers' upgrade)
                    BuildProp(mb, PropKind.Bow);
                    for (int k = 0; k < 3; k++)
                    {
                        float off = (k - 1) * 0.006f;
                        mb.Box(new Vector3(0.012f, 0.06f + off, 0.004f * k), new Vector3(0.004f, 0.15f, 0.004f), Palette.WoodLight);
                        mb.Box(new Vector3(0.012f, 0.0f + off, 0.004f * k), new Vector3(0.016f, 0.03f, 0.003f), new Color(0.98f, 0.97f, 0.93f)); // the white tips
                    }
                    break;
                case PropKind.Egg: // #428 (B15.a): a duck's egg, 0.025 u, white, held up by the fingers (drawn x 1.4 to read)
                    mb.Ico(new Vector3(0f, 0.012f, 0f), 0.0125f * 1.4f, new Vector3(0.85f, 1.1f, 0.85f), new Color(0.97f, 0.96f, 0.90f), 0.05f);
                    break;
                case PropKind.Pole:
                    // #426 (B13.b): the carrying pole, 0.35 u, held near its end
                    mb.Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.012f, 0.35f, 0.012f), Palette.WoodLight);
                    break;
                case PropKind.Twig:
                    // #359 (batch 2): the kids' duel stick: a short twig (0.17, the staff is 0.24) with a side nub, so it reads as a found stick, not a staff.
                    mb.Box(new Vector3(0, 0.045f, 0), new Vector3(0.012f, 0.17f, 0.012f), Palette.Bark);
                    mb.Box(new Vector3(0.012f, 0.06f, 0), new Vector3(0.022f, 0.008f, 0.008f), Palette.Bark);
                    break;
                case PropKind.Tinder: Tinder(mb); break;
                case PropKind.Scraper: Scraper(mb); break;
                case PropKind.Pelt: Pelt(mb); break;
                case PropKind.MeatPiece: // #692 (B29.d): a torn piece of roast, rich brown, a lighter torn face
                    mb.Ico(new Vector3(0f, 0.012f, 0f), 0.016f, new Vector3(1.2f, 0.8f, 1f), new Color(0.42f, 0.22f, 0.12f), 0.3f);
                    mb.Ico(new Vector3(0.008f, 0.016f, -0.004f), 0.008f, new Vector3(1f, 0.7f, 1f), new Color(0.72f, 0.46f, 0.32f), 0.2f);
                    break;
                case PropKind.Feather: // #692 (B31.a): one feather, 0.06 u (x 1.5): a quill and a vane, held up by its quill
                    // the user's review: bigger (0.13 u), with a dark spine, so it reads held up
                    mb.Box(new Vector3(0f, 0.065f, 0f), new Vector3(0.005f, 0.13f, 0.007f), Palette.Timber);
                    mb.Ico(new Vector3(0f, 0.09f, 0f), 0.03f, new Vector3(0.6f, 1.7f, 0.2f), new Color(0.97f, 0.96f, 0.92f), 0.15f);
                    break;
                case PropKind.Branch: Branch(mb); break;
                case PropKind.FoodBasket: FoodBasket(mb); break;
                case PropKind.StickBundle: StickBundle(mb); break;
                case PropKind.Stick:
                    // A plain staff or stirring paddle (0.24), flat at the low end.
                    mb.Box(new Vector3(0, 0.06f, 0), new Vector3(0.011f, 0.24f, 0.011f), Palette.Bark);
                    mb.Box(new Vector3(0, -0.06f, 0), new Vector3(0.026f, 0.04f, 0.008f), Palette.WoodLight);
                    break;
                case PropKind.Bucket:
                case PropKind.BucketMuddy:
                case PropKind.BucketEmpty:
                    // A wooden bucket (0.05 tall) with an Iron hoop and a handle the hand holds; water in it only once it's been drawn (#152).
                    mb.Prism(new Vector3(0, -0.06f, 0), 0.026f, 0.032f, 0.05f, 8, Palette.WoodLight, topCol: kind == PropKind.Bucket ? Palette.Water : kind == PropKind.BucketMuddy ? MuddyWater : Palette.Door);
                    mb.Prism(new Vector3(0, -0.04f, 0), 0.031f, 0.032f, 0.008f, 8, Palette.Iron, capTop: false);
                    mb.Box(new Vector3(0, -0.005f, 0), new Vector3(0.06f, 0.006f, 0.006f), Palette.Iron);
                    break;
                case PropKind.SpoutBucket:
                case PropKind.SpoutBucketEmpty:
                    // #722 (2.1, B80.c): the same bucket, and a spout bent onto its rim, crooked (it points off to the left of the pour)
                    mb.Prism(new Vector3(0, -0.06f, 0), 0.026f, 0.032f, 0.05f, 8, Palette.WoodLight, topCol: kind == PropKind.SpoutBucket ? Palette.Water : Palette.Door);
                    mb.Prism(new Vector3(0, -0.04f, 0), 0.031f, 0.032f, 0.008f, 8, Palette.Iron, capTop: false);
                    mb.Box(new Vector3(0, -0.005f, 0), new Vector3(0.06f, 0.006f, 0.006f), Palette.Iron);
                    mb.Box(new Vector3(-0.012f, -0.013f, 0.036f), new Vector3(0.008f, 0.007f, 0.026f), Palette.Iron, Quaternion.Euler(-25f, -35f, 0f)); // the spout, bent
                    break;
                case PropKind.FounderStatue: Statue(mb, Vector3.zero, 1f, null); break; // #776 (B81)
                case PropKind.Block:
                    mb.Box(Vector3.zero, new Vector3(0.075f, 0.05f, 0.055f), Palette.Stone);
                    break;
                case PropKind.Barrel:
                {
                    // Lying on its side (axis x), 0.07 long, radius 0.036, two Iron hoops; the bottom touches the origin.
                    var side = Quaternion.Euler(0, 0, 90f);
                    mb.Prism(new Vector3(0.035f, 0.036f, 0), 0.032f, 0.032f, 0.07f, 8, Palette.Timber, side, true, true, Palette.WoodLight);
                    mb.Prism(new Vector3(0.024f, 0.036f, 0), 0.034f, 0.034f, 0.008f, 8, Palette.Iron, side, false, false);
                    mb.Prism(new Vector3(-0.016f, 0.036f, 0), 0.034f, 0.034f, 0.008f, 8, Palette.Iron, side, false, false);
                    break;
                }
                case PropKind.Ball:
                    // #358: the kids' ball, oversized (bigger than a kid's head) so it reads in flight: bright red, a yellow cap
                    // so it shows it spins and rolls.
                    mb.Ico(Vector3.zero, BallMeshR, Vector3.one, Palette.Accents[0], 0.04f, Palette.Accents[1]);
                    break;
                // ---------------- #92: the relics ----------------
                case PropKind.Crumb:
                    // A chunk of sky bread hugged in both arms: a pale golden lump with a darker crust.
                    mb.Ico(new Vector3(0, 0.0f, 0), 0.038f, new Vector3(1.2f, 0.9f, 1f), Palette.Wheat, 0.18f, Palette.Thatch);
                    break;
                case PropKind.Mask:
                {
                    // Worn on the face (the head slot sits on top of the head: the disc hangs in front of the face). A round
                    // bark mask: one half a pale smile, the other half bare bark (the other side was still drying).
                    float y = -(HeadR + 0.008f), z = -(HeadR + 0.006f);
                    var face = Quaternion.Euler(90f, 0f, 0f);
                    mb.Prism(new Vector3(0, y, z), HeadR * 1.15f, HeadR * 1.15f, 0.006f, 10, Palette.Plaster, face, true, true, Palette.Plaster);
                    mb.Box(new Vector3(HeadR * 0.45f, y, z - 0.004f), new Vector3(HeadR * 0.9f, HeadR * 2f, 0.004f), Palette.Bark);
                    mb.Box(new Vector3(-HeadR * 0.4f, y - HeadR * 0.35f, z - 0.005f), new Vector3(HeadR * 0.7f, HeadR * 0.12f, 0.004f), Palette.Ember);
                    mb.Box(new Vector3(-HeadR * 0.45f, y + HeadR * 0.25f, z - 0.005f), new Vector3(HeadR * 0.22f, HeadR * 0.22f, 0.004f), Palette.Iron);
                    break;
                }
                case PropKind.Doll:
                    // The Keeper Doll carried to its post: a little peg figure with enormous hands and one open eye.
                    KeeperDoll(mb, Vector3.zero, 0.55f);
                    break;
                case PropKind.Sandal:
                    // A single left sandal held up: a flat sole and two straps.
                    mb.Box(new Vector3(0, 0.02f, 0), new Vector3(0.024f, 0.06f, 0.008f), Palette.Hide);
                    mb.Box(new Vector3(0, 0.035f, -0.006f), new Vector3(0.028f, 0.006f, 0.006f), Palette.Timber);
                    mb.Box(new Vector3(0, 0.015f, -0.006f), new Vector3(0.028f, 0.006f, 0.006f), Palette.Timber);
                    break;
                case PropKind.Tripod:
                    // Folded legs on the shoulder, the brass tube tied on.
                    mb.Box(Vector3.zero, new Vector3(0.012f, 0.012f, 0.16f), Palette.WoodLight);
                    mb.Box(new Vector3(0.012f, 0, 0), new Vector3(0.012f, 0.012f, 0.16f), Palette.WoodLight);
                    mb.Prism(new Vector3(0, 0.014f, -0.06f), 0.012f, 0.012f, 0.1f, 8, Brass, Quaternion.Euler(90f, 0, 0));
                    break;
                case PropKind.Lens:
                    // The brass tube held up to the eye.
                    mb.Prism(new Vector3(0, 0.02f, 0), 0.012f, 0.015f, 0.09f, 8, Brass, Quaternion.Euler(-60f, 0, 0), true, true, Palette.GlassEdge);
                    break;
                case PropKind.Slate:
                    // A dark slate in a wooden frame, a chalk mark on it.
                    mb.Box(Vector3.zero, new Vector3(0.06f, 0.045f, 0.008f), Palette.Timber);
                    mb.Box(new Vector3(0, 0, -0.002f), new Vector3(0.05f, 0.035f, 0.006f), Palette.Slate);
                    mb.Box(new Vector3(-0.01f, 0.004f, -0.0055f), new Vector3(0.02f, 0.003f, 0.001f), Palette.Plaster);
                    break;
                case PropKind.ChiefStaff: case PropKind.HeadmanStaff: case PropKind.PriestStaff: case PropKind.Scales: case PropKind.Mallet:
                    BuildOfficeProp(mb, kind); // #1069
                    break;
                case PropKind.MeasuringRod:
                    // A long rod with painted bands every hand (0.34): the scholar measuring the glass.
                    mb.Box(new Vector3(0, 0.12f, 0), new Vector3(0.009f, 0.34f, 0.009f), Palette.Plaster);
                    for (int i = 0; i < 4; i++) mb.Box(new Vector3(0, -0.01f + i * 0.08f, 0), new Vector3(0.011f, 0.03f, 0.011f), Palette.Ember);
                    break;
                case PropKind.Lantern:
                    mb.Box(new Vector3(0, 0.0f, 0), new Vector3(0.006f, 0.03f, 0.006f), Palette.Iron);
                    mb.emission = 0.2f; mb.lamp = 0.05f;
                    mb.Box(new Vector3(0, -0.035f, 0), new Vector3(0.032f, 0.04f, 0.032f), Palette.Lamp);
                    mb.emission = 0f; mb.lamp = -1f;
                    mb.Box(new Vector3(0, -0.012f, 0), new Vector3(0.038f, 0.008f, 0.038f), Palette.Iron);
                    break;
            }
        }

        /// <summary>Polished brass for the Lens (#92).</summary>
        public static readonly Color Brass = new(0.80f, 0.62f, 0.28f);

        /// <summary>
        /// The Keeper Doll (relics-and-glass-voice 1.3): a peg figure with a big round head, one huge open eye, and enormous
        /// hands, one raised, dressed by people who've only ever guessed at the Keeper (#185): a worn beige suit, painted on the peg,
        /// lapels, a shirt front and a mismatched patch, and a watch far too big on the raised wrist. Feet at <paramref name="at"/>,
        /// facing -z. <paramref name="s"/> = 1 is a doll about as tall as a person (the one on the post); the carried one is smaller.
        /// </summary>
        public static void KeeperDoll(MeshBuilder mb, Vector3 at, float s)
        {
            var suit = SuitBeige;
            var worn = Color.Lerp(suit, Palette.Door, 0.28f);
            mb.Prism(at, 0.03f * s, 0.027f * s, 0.04f * s, 6, worn, topCol: worn); // the trousers
            mb.Box(at + new Vector3(0, 0.018f * s, -0.029f * s), new Vector3(0.003f * s, 0.036f * s, 0.003f * s), Palette.Door); // where they part
            mb.Prism(at + new Vector3(0, 0.038f * s, 0), 0.0305f * s, 0.022f * s, 0.052f * s, 6, suit, topCol: suit); // the jacket
            mb.Box(at + new Vector3(0, 0.072f * s, -0.024f * s), new Vector3(0.012f * s, 0.03f * s, 0.003f * s), Palette.Plaster); // the shirt front
            foreach (int side in new[] { -1, 1 })
                mb.Box(at + new Vector3(side * 0.011f * s, 0.07f * s, -0.0265f * s), new Vector3(0.009f * s, 0.038f * s, 0.003f * s), worn, Quaternion.Euler(0f, 0f, side * 16f)); // a lapel
            foreach (float y in new[] { 0.046f, 0.058f })
                mb.Box(at + new Vector3(0, y * s, -0.029f * s), new Vector3(0.005f * s, 0.005f * s, 0.003f * s), Palette.Door); // the buttons
            mb.Box(at + new Vector3(0.021f * s, 0.052f * s, -0.019f * s), new Vector3(0.016f * s, 0.014f * s, 0.003f * s), Palette.Hide, Quaternion.Euler(0f, -35f, 0f)); // a patch: someone mended it
            mb.Ico(at + new Vector3(0, 0.118f * s, 0), 0.034f * s, Vector3.one, Palette.Plaster, 0.06f);
            mb.Ico(at + new Vector3(0, 0.122f * s, -0.03f * s), 0.013f * s, new Vector3(1f, 1f, 0.5f), Palette.Plaster, 0.02f); // the eye: always open
            mb.Ico(at + new Vector3(0, 0.122f * s, -0.036f * s), 0.007f * s, new Vector3(1f, 1f, 0.5f), Palette.Iron, 0.02f);
            mb.Box(at + new Vector3(0.04f * s, 0.11f * s, 0), new Vector3(0.012f * s, 0.07f * s, 0.012f * s), suit); // the raised arm, in its sleeve
            mb.Box(at + new Vector3(-0.036f * s, 0.06f * s, 0), new Vector3(0.011f * s, 0.05f * s, 0.011f * s), suit); // the other sleeve
            mb.Box(at + new Vector3(0.0415f * s, 0.132f * s, 0), new Vector3(0.016f * s, 0.011f * s, 0.016f * s), Palette.Door); // the strap
            mb.Prism(at + new Vector3(0.0415f * s, 0.1325f * s, -0.008f * s), 0.0125f * s, 0.0125f * s, 0.004f * s, 9, Brass, Quaternion.Euler(-90f, 0, 0), true, true, Palette.Plaster); // the watch: enormous too
            mb.Box(at + new Vector3(0.0415f * s, 0.136f * s, -0.0125f * s), new Vector3(0.003f * s, 0.008f * s, 0.002f * s), Palette.Door); // its hands
            mb.Box(at + new Vector3(0.0445f * s, 0.1325f * s, -0.0125f * s), new Vector3(0.007f * s, 0.003f * s, 0.002f * s), Palette.Door);
            mb.Ico(at + new Vector3(0.045f * s, 0.16f * s, 0), 0.028f * s, new Vector3(1f, 1.2f, 0.5f), Palette.Skins[0], 0.08f); // hands: enormous
            mb.Ico(at + new Vector3(-0.045f * s, 0.035f * s, 0), 0.026f * s, new Vector3(1f, 1.2f, 0.5f), Palette.Skins[0], 0.08f);
        }

        /// <summary>#185: the suit: a sun-faded beige. Not a stone's or a tunic's colour.</summary>
        public static readonly Color SuitBeige = new(0.78f, 0.69f, 0.52f);

        /// <summary>#656/#677: dry grass, pale and a little grey-green, for the tinder and the grass fire's heap.</summary>
        public static readonly Color DryGrass = new(0.80f, 0.72f, 0.46f), DryGrassDark = new(0.62f, 0.58f, 0.36f);

        /// <summary>#656/#677: an armful of dry grass and thin twigs (hugged, Arms slot): a loose pale heap with a few dark twig ends
        /// sticking out both sides, so it reads as grass and twigs, never a log.</summary>
        /// <summary>The rolled bedroll carried across the back (2026-11-14, after references of camp bedrolls: a blanket rolled tight and
        /// carried crosswise, the rolled layers showing as rings at both ends, two leather straps round it, a woven band of colour):
        /// a lying roll 0.1 long and 0.05 thick, along the shoulders (local x), riding a little high on the back.</summary>
        /// <summary>The bedroll's warm brown wool and its pale fur lining (2026-11-14: the first, canvas-pale one read as paper on the ground).</summary>
        public static readonly Color BedrollWool = new Color(0.56f, 0.34f, 0.24f), BedrollFur = new Color(0.86f, 0.79f, 0.66f);

        public static void Bedroll(MeshBuilder mb)
        {
            const float L = 0.1f, R = 0.025f, Y = 0.006f;
            var lie = Quaternion.Euler(0f, 0f, -90f); // a prism's up along +x
            var blanket = BedrollWool;
            var layer = BedrollFur;
            var deep = Color.Lerp(blanket, Palette.Bark, 0.45f);
            mb.Prism(new Vector3(-L * 0.5f, Y, 0f), R, R, L, 10, blanket, lie, capTop: false, capBottom: false);
            // the ends: the rolled layers as rings, each a hair proud of the last, so the roll reads as rolled from any side
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * L * 0.5f;
                (float r, Color c)[] rings = { (R, blanket), (R * 0.8f, layer), (R * 0.6f, deep), (R * 0.4f, layer), (R * 0.2f, deep) };
                for (int i = 0; i < rings.Length; i++)
                {
                    float x0 = x + s * i * 0.0012f - (s < 0 ? 0.0012f : 0f);
                    mb.Prism(new Vector3(x0, Y, 0f), rings[i].r, rings[i].r, 0.0012f, 10, rings[i].c, lie, capTop: true, capBottom: true);
                }
            }
            // a woven band of colour off the middle, and the two leather straps, a little proud of the roll
            mb.Prism(new Vector3(-0.012f, Y, 0f), R + 0.0008f, R + 0.0008f, 0.01f, 10, Color.Lerp(Palette.Accents[0], blanket, 0.35f), lie, capTop: false, capBottom: false);
            foreach (float sx in new[] { -0.032f, 0.026f })
            {
                mb.Prism(new Vector3(sx, Y, 0f), R + 0.003f, R + 0.003f, 0.007f, 10, Palette.Timber, lie, capTop: true, capBottom: true);
                mb.Box(new Vector3(sx + 0.0035f, Y + R + 0.004f, 0f), new Vector3(0.009f, 0.004f, 0.012f), Palette.RockLight); // the buckle on top
            }
        }

        /// <summary>Sign-off 2026-11-14: a mended bedroll laid out by the fire (CampBedrolls): the blanket spread flat, 0.2 long (a
        /// doll lies on it), a paler fur lining showing at the edges, the woven band across its foot and the rolled pillow end away from
        /// the fire (local -z; +z points at the fire).</summary>
        public static void LaidBedroll(MeshBuilder mb)
        {
            var blanket = BedrollWool;
            var fur = BedrollFur;
            mb.Box(new Vector3(0f, 0.003f, 0.005f), new Vector3(0.1f, 0.006f, 0.2f), fur);
            mb.Box(new Vector3(0f, 0.007f, 0.008f), new Vector3(0.088f, 0.005f, 0.186f), blanket);
            mb.Box(new Vector3(0f, 0.0105f, 0.07f), new Vector3(0.089f, 0.002f, 0.016f), Color.Lerp(Palette.Accents[0], blanket, 0.35f)); // the band at the foot
            mb.Box(new Vector3(0.02f, 0.0105f, 0.02f), new Vector3(0.04f, 0.002f, 0.06f), Color.Lerp(blanket, Palette.Plaster, 0.2f), Quaternion.Euler(0f, 8f, 0f)); // the blanket turned back
            var lie = Quaternion.Euler(0f, 0f, -90f);
            mb.Prism(new Vector3(-0.05f, 0.018f, -0.09f), 0.018f, 0.018f, 0.1f, 9, blanket, lie, capTop: true, capBottom: true, topCol: fur);
            mb.Prism(new Vector3(-0.025f, 0.018f, -0.09f), 0.0195f, 0.0195f, 0.006f, 9, Palette.Timber, lie, capTop: true, capBottom: true);
            mb.Prism(new Vector3(0.019f, 0.018f, -0.09f), 0.0195f, 0.0195f, 0.006f, 9, Palette.Timber, lie, capTop: true, capBottom: true);
        }

        /// <summary>#854 (the owner, 2026-12-01: "pelts by the fire during camp, gone once there are homes"): a pelt laid flat by the fire to
        /// sit or lie on: the hide outline, darker rim, fur up, a little bigger than the mending pelt. No roll, seam or awl.</summary>
        public static void LaidPelt(MeshBuilder mb)
        {
            var skin = Color.Lerp(Palette.Hide, Palette.Canvas, 0.45f);
            var rim = Color.Lerp(skin, Palette.Bark, 0.5f);
            var fur = Color.Lerp(skin, Palette.Plaster, 0.35f);
            const float W = 0.075f, D = 0.11f, Y = 0.003f;
            Vector3 P(Vector2 q, float sc, float y) => new Vector3(q.x * W * sc, y, (0.5f - q.y) * D * sc);
            void Fan(float sc, float y, Color col)
            {
                var c = P(new Vector2(0f, 0.5f), sc, y);
                var o = Pieces.HideOutline;
                for (int i = 0; i < o.Length; i++)
                {
                    var a = P(o[i], sc, y); var b = P(o[(i + 1) % o.Length], sc, y);
                    mb.Tri(c, a, b, col); mb.Tri(c, b, a, col);
                }
            }
            Fan(1f, Y, rim);
            Fan(0.84f, Y + 0.0015f, fur);
        }

        /// <summary>A bedroll unrolled on the ground to be mended (Front slot, before someone seated): the pelt-shaped hide spread flat
        /// (the rack's hide outline, darker rim), its far end still rolled up, a half-sewn seam across it and the bone awl lying on it.</summary>
        public static void Pelt(MeshBuilder mb)
        {
            var skin = Color.Lerp(Palette.Hide, Palette.Canvas, 0.45f);
            var rim = Color.Lerp(skin, Palette.Bark, 0.5f);
            var fur = Color.Lerp(skin, Palette.Plaster, 0.35f);
            const float W = 0.06f, D = 0.085f, Y = 0.003f; // half across, full length (toward the far end, local -z)
            Vector3 P(Vector2 q, float sc, float y) => new Vector3(q.x * W * sc, y, 0.035f - (0.5f + (q.y - 0.5f) * sc) * D);
            void Fan(float sc, float y, Color col)
            {
                var c = P(new Vector2(0f, 0.5f), sc, y);
                var o = Pieces.HideOutline;
                for (int i = 0; i < o.Length; i++)
                {
                    var a = P(o[i], sc, y); var b = P(o[(i + 1) % o.Length], sc, y);
                    mb.Tri(c, a, b, col); mb.Tri(c, b, a, col); // both faces (it is seen from above, the winding never matters)
                }
            }
            Fan(1f, Y, rim);
            Fan(0.82f, Y + 0.0015f, fur);
            // the far end still rolled (along x)
            var lie = Quaternion.Euler(0f, 0f, -90f);
            mb.Prism(new Vector3(-0.05f, 0.014f, -0.052f), 0.014f, 0.014f, 0.1f, 8, skin, lie, capTop: true, capBottom: true, topCol: fur);
            mb.Prism(new Vector3(-0.01f, 0.014f, -0.052f), 0.0165f, 0.0165f, 0.006f, 8, Palette.Timber, lie, capTop: true, capBottom: true);
            // the seam: dark stitches across the middle, half done; the bone awl beside them
            for (int i = 0; i < 5; i++) mb.Box(new Vector3(-0.03f + i * 0.012f, Y + 0.003f, -0.006f + (i % 2) * 0.004f), new Vector3(0.007f, 0.002f, 0.002f), Palette.Timber, Quaternion.Euler(0f, 30f, 0f));
            mb.Box(new Vector3(0.03f, Y + 0.004f, 0.012f), new Vector3(0.045f, 0.004f, 0.005f), Palette.Plaster, Quaternion.Euler(0f, 25f, 0f));
        }

        /// <summary>Sign-off 2026-11-14: the hide scraper: a flat grey stone with a pale worked edge, held in the fist, edge down the arm.</summary>
        public static void Scraper(MeshBuilder mb)
        {
            mb.Ico(new Vector3(0f, -0.012f, 0f), 0.026f, new Vector3(1.35f, 0.55f, 0.9f), Palette.Rock, 0.12f, Palette.RockDark);
            mb.Box(new Vector3(0f, -0.03f, 0f), new Vector3(0.05f, 0.006f, 0.018f), Palette.RockLight);
        }

        public static void Tinder(MeshBuilder mb)
        {
            mb.Ico(new Vector3(0f, 0.006f, 0f), 0.05f, new Vector3(1.7f, 0.85f, 1f), DryGrass, 0.2f, DryGrassDark);
            mb.Ico(new Vector3(0.03f, 0.03f, 0.004f), 0.03f, new Vector3(1.4f, 0.8f, 1f), Color.Lerp(DryGrass, Palette.Straw, 0.5f), 0.22f);
            mb.Ico(new Vector3(-0.04f, 0.026f, -0.004f), 0.024f, new Vector3(1.3f, 0.8f, 1f), Color.Lerp(DryGrass, PegDoll.DryGrassDark, 0.3f), 0.22f);
            for (int i = 0; i < 4; i++)
            {
                float a = -18f + i * 12f;
                var q = Quaternion.Euler(0f, i * 9f - 14f, -90f + a);
                mb.Prism(new Vector3(-0.095f, 0f + i * 0.008f, -0.008f + i * 0.005f), 0.004f, 0.003f, 0.19f, 4, Palette.Bark, q);
            }
        }

        /// <summary>#656/#677: a fallen branch (over the shoulder): a crooked bark limb with two side twigs and a leaf tuft at the thin end,
        /// picked up off the ground. Not a cut log (no pale end face).</summary>
        public static void Branch(MeshBuilder mb)
        {
            var q = Quaternion.Euler(0f, 0f, -90f);
            mb.Prism(new Vector3(-0.08f, 0f, 0f), 0.011f, 0.007f, 0.17f, 5, Palette.Bark, q);
            mb.Prism(new Vector3(0.02f, 0.002f, 0f), 0.005f, 0.002f, 0.06f, 4, Palette.Bark, Quaternion.Euler(0f, 0f, 45f));
            mb.Prism(new Vector3(0.05f, 0.002f, 0f), 0.004f, 0.002f, 0.05f, 4, Palette.Bark, Quaternion.Euler(30f, 0f, 120f));
            mb.Ico(new Vector3(0.095f, 0.004f, 0f), 0.016f, new Vector3(1.2f, 0.8f, 1f), new Color(0.47f, 0.56f, 0.3f), 0.2f);
        }

        /// <summary>#656/#677: the founders' carried basket of food (held in the hand): a deeper basket with a rim, dried food heaped in it.</summary>
        public static void FoodBasket(MeshBuilder mb)
        {
            mb.Prism(new Vector3(0, -0.016f, 0), 0.034f, 0.046f, 0.046f, 8, Palette.Thatch, topCol: Color.Lerp(Palette.Thatch, Palette.Bark, 0.4f));
            mb.Prism(new Vector3(0, 0.028f, 0), 0.047f, 0.047f, 0.006f, 8, Palette.Bark);
            mb.Ico(new Vector3(-0.012f, 0.034f, 0.004f), 0.017f, new Vector3(1f, 0.7f, 1f), new Color(0.55f, 0.30f, 0.32f), 0.1f);
            mb.Ico(new Vector3(0.014f, 0.034f, -0.006f), 0.015f, new Vector3(1f, 0.7f, 1f), new Color(0.72f, 0.52f, 0.30f), 0.1f);
            mb.Ico(new Vector3(0.002f, 0.036f, 0.016f), 0.012f, new Vector3(1f, 0.7f, 1f), new Color(0.45f, 0.36f, 0.55f), 0.1f);
        }

        /// <summary>#656/#677: the founders' bundle of sticks (hugged, Arms slot), tied in two places: kept, never burned or built with.</summary>
        public static void StickBundle(MeshBuilder mb)
        {
            var q = Quaternion.Euler(0f, 0f, -90f);
            for (int i = 0; i < 5; i++)
            {
                float y = (i % 3) * 0.009f - 0.006f, z = (i / 3) * 0.01f - 0.004f + (i % 2) * 0.003f;
                mb.Prism(new Vector3(-0.075f + (i % 2) * 0.008f, y, z), 0.0055f, 0.0045f, 0.15f, 5, i % 2 == 0 ? Palette.Bark : Color.Lerp(Palette.Bark, Palette.WoodLight, 0.35f), q);
            }
            mb.Prism(new Vector3(-0.035f, 0.003f, 0.001f), 0.016f, 0.017f, 0.008f, 6, Palette.Straw, q);
            mb.Prism(new Vector3(0.03f, 0.003f, 0.001f), 0.016f, 0.017f, 0.008f, 6, Palette.Straw, q);
        }

        /// <summary>Where a slot sits on an adult doll (scale 1), relative to the feet, and how the prop is turned there.</summary>
        public static (Vector3 pos, Quaternion rot) SlotPose(PropSlot slot)
        {
            switch (slot)
            {
                case PropSlot.Head: return (new Vector3(0, HeadY + HeadR + 0.008f, 0), Quaternion.identity);
                case PropSlot.Back: return (new Vector3(0, BodyH * 0.75f, 0.062f), Quaternion.identity);
                case PropSlot.Shoulder: return (new Vector3(ShoulderX * 0.6f, BodyH + 0.008f, 0), Quaternion.Euler(0, 90f, 0));
                case PropSlot.Arms: return (new Vector3(0, BodyH * 0.6f, -0.058f), Quaternion.identity);
                case PropSlot.Front: return (new Vector3(0, 0f, -0.11f), Quaternion.identity);
                default: return (new Vector3(0, -ArmLen, 0), Quaternion.identity); // relative to the right arm's pivot
            }
        }
    }
}
