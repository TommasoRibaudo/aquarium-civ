using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1069: the office looks (docs/design/office-looks.md, signed off by the owner 2026-12-20). Each office gets a silhouette nobody
    /// else has (a hat or headdress, at most one body piece) on top of the role's colour; the role's sash stays. The held things
    /// (staffs, scales, mallet, the miller's sack, the captain's spear, the innkeeper's mug) are props shown in office time
    /// (<see cref="OfficeProp"/>). Built from the Blender mock's numbers (F:/GameDev-media/office-looks/offices.py, round two).
    /// </summary>
    public static partial class PegDoll
    {
        static Color Hx(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static readonly Color OfficeGold = Hx("#F0C75E"), FeatherTip = Hx("#C4432B"), CloakRed = Hx("#A8322A"), HatBlack = Hx("#2F2A2E"),
            Steel = Hx("#9AA3AD"), PriestPlum = Hx("#7A5C86"), CaptainBlue = Hx("#3A4FC8"), BookRed = Hx("#5B2E2A");
        /// <summary>The priest's white (stole) and the miller's flour white.</summary>
        static Color OfficeWhite => Palette.Plaster;

        /// <summary>The office a role holder takes the look of; None for no role (and for kids, who never hold one).</summary>
        public static Office OfficeOf(string role) => role switch
        {
            Sim.RoleType.Chief => Office.Chief,
            Sim.RoleType.Headman => Office.Headman,
            Sim.RoleType.Lord => Office.Lord,
            Sim.RoleType.Priest => Office.Priest,
            Sim.RoleType.Miller => Office.Miller,
            Sim.RoleType.Innkeeper => Office.Innkeeper,
            Sim.RoleType.Guildmaster => Office.Guildmaster,
            Sim.RoleType.MasterBuilder => Office.Builder,
            Sim.RoleType.Merchant => Office.Merchant,
            Sim.RoleType.Captain => Office.Captain,
            _ => Office.None,
        };

        /// <summary>The role an office belongs to (its colour); the cheat's way back from an office.</summary>
        public static string RoleOf(Office o) => o switch
        {
            Office.Chief => Sim.RoleType.Chief, Office.Headman => Sim.RoleType.Headman, Office.Lord => Sim.RoleType.Lord,
            Office.Priest => Sim.RoleType.Priest, Office.Miller => Sim.RoleType.Miller, Office.Innkeeper => Sim.RoleType.Innkeeper,
            Office.Guildmaster => Sim.RoleType.Guildmaster, Office.Builder => Sim.RoleType.MasterBuilder, Office.Merchant => Sim.RoleType.Merchant,
            Office.Captain => Sim.RoleType.Captain, _ => null,
        };

        /// <summary>The tunic an office wears in place of the doll's own (the priest's plum robe); the doll's own otherwise.</summary>
        public static Color OfficeTunic(Office o, Color own) => o == Office.Priest ? PriestPlum : own;

        /// <summary>The sleeves: the miller's are flour white; the tunic's otherwise.</summary>
        public static Color Sleeve(Look look) => look.office == Office.Miller ? OfficeWhite : look.tunic;

        /// <summary>Whether the office's headwear covers the hair (no hair cap drawn under it).</summary>
        public static bool OfficeHidesHair(Office o) => o is Office.Headman or Office.Miller or Office.Innkeeper or Office.Builder or Office.Merchant or Office.Captain;

        /// <summary>How far the office's headwear rises over the head's middle (adult units): the fit-under rule's top
        /// (<see cref="DressedTopOf"/>). The chief's feathers, the lord's points and the merchant's hat go above the straw hat's crown.</summary>
        public static float OfficeCrown(Office o) => o switch
        {
            Office.Chief => 0.135f,
            Office.Headman => 0.105f,
            Office.Lord => 0.075f,
            Office.Merchant => 0.072f,
            Office.Guildmaster => 0.068f,
            _ => HatCrown,
        };

        /// <summary>The top of this doll dressed (adult units, feet at 0): <see cref="DressedTop"/>, or higher for tall office headwear.</summary>
        public static float DressedTopOf(Look look) => HeadY + Mathf.Max(HatCrown, OfficeCrown(look.office));

        /// <summary>What an office-holder holds in office time, and where (None: nothing, the look alone).</summary>
        public static (PropKind kind, PropSlot slot) OfficeProp(Office o) => o switch
        {
            Office.Chief => (PropKind.ChiefStaff, PropSlot.Hand),
            Office.Headman => (PropKind.HeadmanStaff, PropSlot.Hand),
            Office.Priest => (PropKind.PriestStaff, PropSlot.Hand),
            Office.Miller => (PropKind.Sack, PropSlot.Shoulder),
            Office.Innkeeper => (PropKind.Mug, PropSlot.Hand),
            Office.Builder => (PropKind.Mallet, PropSlot.Hand),
            Office.Merchant => (PropKind.Scales, PropSlot.Hand),
            Office.Captain => (PropKind.Spear, PropSlot.Hand),
            _ => (PropKind.None, PropSlot.Hand),
        };

        /// <summary>A quad seen from both sides (a cloak, an apron's edge).</summary>
        static void Quad2(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            mb.Quad(a, b, c, d, col);
            mb.Quad(d, c, b, a, col);
        }

        /// <summary>A panel over the front of the tunic (an apron, a tabard): angles 3π/2 ± <paramref name="w"/>, heights y0..y1.</summary>
        static void FrontPanel(MeshBuilder mb, float s, float y0, float y1, float w, Color col, float standoff = 0.004f)
        {
            Band(mb, s, (y0 + y1) * 0.5f * s, 0f, (y1 - y0) * 0.5f * s, Mathf.PI * 1.5f - w, Mathf.PI * 1.5f + w, 6, col, standoff);
        }

        /// <summary>A thin rod leaning by <paramref name="lean"/> (x, z per unit of height) from <paramref name="b"/>.</summary>
        static Quaternion Lean(float ax, float az) => Quaternion.Euler(Mathf.Atan(az) * Mathf.Rad2Deg, 0f, -Mathf.Atan(ax) * Mathf.Rad2Deg);

        /// <summary>The office's body pieces under the head (a cloak, an apron, a stole, a tabard, a chain), at scale <paramref name="s"/>.</summary>
        static void OfficeBody(MeshBuilder mb, Look look, float s)
        {
            float bh = BodyH * s;
            switch (look.office)
            {
                case Office.Lord:
                {
                    // A long red cloak from the shoulders round the back and sides to the front edges, wider than the body at the hem,
                    // and a pale fur collar.
                    const int segs = 10;
                    for (int i = 0; i < segs; i++)
                    {
                        float a0 = Mathf.PI * (-0.32f + 1.64f * i / segs), a1 = Mathf.PI * (-0.32f + 1.64f * (i + 1) / segs);
                        Vector3 P(float a, float y, float r) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                        Quad2(mb, P(a0, 0.005f * s, 0.085f * s), P(a0, bh * 0.98f, 0.05f * s), P(a1, bh * 0.98f, 0.05f * s), P(a1, 0.005f * s, 0.085f * s), CloakRed);
                    }
                    mb.Prism(new Vector3(0, bh * 0.9f, 0), 0.05f * s, 0.044f * s, 0.022f * s, 10, OfficeWhite);
                    break;
                }
                case Office.Priest:
                {
                    // The hood down on the shoulders, at the back; a white stole: two strips down the front.
                    mb.Ico(new Vector3(0, bh * 0.95f, 0.03f * s), 0.05f * s, new Vector3(1.05f, 0.55f, 0.9f), Color.Lerp(PriestPlum, Palette.Door, 0.2f), 0.05f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float a = Mathf.PI * 1.5f + k * 0.3f;
                        Band(mb, s, bh * 0.49f, 0f, bh * 0.48f, a - 0.17f, a + 0.17f, 2, OfficeWhite, 0.0045f);
                    }
                    break;
                }
                case Office.Miller:
                    FrontPanel(mb, s, 0f, BodyH * 0.8f, 0.55f, OfficeWhite);
                    break;
                case Office.Innkeeper:
                    FrontPanel(mb, s, 0f, BodyH * 0.75f, 0.6f, look.accent);
                    break;
                case Office.Guildmaster:
                    // A gold chain of office over the shoulders and a medal on the chest.
                    Band(mb, s, BodyH * 0.8f * s, 0f, 0.006f * s, Mathf.PI, Mathf.PI * 2f, 8, OfficeGold, 0.003f);
                    mb.Ico(new Vector3(0, BodyH * 0.6f * s, -TunicRadius(BodyH * 0.6f * s, s) - 0.004f * s), 0.012f * s, new Vector3(1f, 1f, 0.5f), OfficeGold, 0.03f);
                    break;
                case Office.Captain:
                    FrontPanel(mb, s, BodyH * 0.12f, BodyH * 0.95f, 0.75f, CaptainBlue);
                    break;
            }
        }

        /// <summary>The office's headwear, over a head at <paramref name="headY"/> (scaled). The role's colour is <c>look.accent</c>.</summary>
        static void OfficeHead(MeshBuilder mb, Look look, float s, float headY)
        {
            var acc = look.accent;
            Vector3 V(float x, float y, float z) => new Vector3(x * s, headY + y * s, z * s);
            switch (look.office)
            {
                case Office.Chief:
                    // A fan of four feathers behind the head, red tips (the gold headband is the camp's own, in Body).
                    if (!look.camp) mb.Prism(V(0, -0.002f, 0.004f), 0.0505f * s, 0.049f * s, 0.022f * s, 9, acc, capTop: false);
                    for (int k = 0; k < 4; k++)
                    {
                        float ax = k switch { 0 => -0.55f, 1 => -0.2f, 2 => 0.2f, _ => 0.55f }, h = k is 1 or 2 ? 0.12f : 0.1f, bx = (k - 1.5f) * 0.014f;
                        var q = Lean(ax, 0.12f); float stem = h - 0.03f;
                        mb.Prism(V(bx, 0.015f, 0.03f), 0.009f * s, 0.006f * s, stem * s, 4, Palette.Canvas, q);
                        mb.Prism(V(bx, 0.015f, 0.03f) + q * (Vector3.up * stem * s), 0.0065f * s, 0f, 0.035f * s, 4, FeatherTip, q);
                    }
                    break;
                case Office.Headman:
                {
                    // "They kept the feather": a soft brown cap with a gold band and the one feather.
                    mb.Ico(V(0, 0.02f, 0.004f), 0.05f * s, new Vector3(1f, 0.62f, 1f), Color.Lerp(Palette.Hide, Palette.Door, 0.35f), 0.05f);
                    mb.Prism(V(0, 0.005f, 0.004f), 0.051f * s, 0.05f * s, 0.013f * s, 10, acc, capTop: false);
                    var q = Lean(0.25f, 0.2f);
                    mb.Prism(V(0.03f, 0.02f, 0.02f), 0.01f * s, 0.006f * s, 0.09f * s, 4, Palette.Canvas, q);
                    mb.Prism(V(0.03f, 0.02f, 0.02f) + q * (Vector3.up * 0.09f * s), 0.006f * s, 0f, 0.035f * s, 4, FeatherTip, q);
                    break;
                }
                case Office.Lord:
                    // A gold circlet with six points.
                    mb.Prism(V(0, 0.004f, 0.004f), 0.05f * s, 0.051f * s, 0.016f * s, 12, acc, capTop: false);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = 2f * Mathf.PI * k / 6f + 0.3f;
                        mb.Prism(V(Mathf.Cos(a) * 0.05f, 0.02f, Mathf.Sin(a) * 0.05f + 0.004f), 0.011f * s, 0f, 0.034f * s, 4, acc);
                    }
                    break;
                case Office.Priest:
                    break; // bare-headed: the hood is down (OfficeBody)
                case Office.Miller:
                    // A floppy flour-white cap tilted to one side, the role's blue band.
                    mb.Ico(V(0.012f, 0.028f, 0.012f), 0.06f * s, new Vector3(1.1f, 0.5f, 1.05f), OfficeWhite, 0.05f);
                    mb.Prism(V(0, 0.005f, 0.004f), 0.051f * s, 0.05f * s, 0.012f * s, 10, acc, capTop: false);
                    break;
                case Office.Innkeeper:
                    // A rose headscarf knotted at the back.
                    mb.Ico(V(0, 0.012f, 0.006f), 0.05f * s, new Vector3(1f, 0.78f, 1f), acc, 0.05f);
                    mb.Ico(V(0, 0.01f, 0.05f), 0.016f * s, Vector3.one, acc, 0.05f);
                    break;
                case Office.Guildmaster:
                    // A wide-brimmed black hat with a teal band.
                    mb.Prism(V(0, 0.02f, 0.004f), 0.085f * s, 0.085f * s, 0.007f * s, 14, HatBlack, capBottom: true);
                    mb.Prism(V(0, 0.027f, 0.004f), 0.042f * s, 0.038f * s, 0.038f * s, 10, HatBlack);
                    mb.Prism(V(0, 0.027f, 0.004f), 0.043f * s, 0.042f * s, 0.01f * s, 10, acc, capTop: false);
                    break;
                case Office.Builder:
                    // A leather cap with a short peak and the role's orange band.
                    mb.Ico(V(0, 0.018f, 0.006f), 0.05f * s, new Vector3(1f, 0.6f, 1f), Palette.Hide, 0.05f);
                    mb.Prism(V(0, 0.004f, 0.006f), 0.051f * s, 0.05f * s, 0.012f * s, 10, acc, capTop: false);
                    mb.Box(V(0, 0.006f, -0.045f), new Vector3(0.05f, 0.005f, 0.022f) * s, Palette.Hide, null, true);
                    break;
                case Office.Merchant:
                    // A big puffed red hat over a darker band.
                    mb.Ico(V(0.006f, 0.035f, 0.006f), 0.06f * s, new Vector3(1.15f, 0.6f, 1.15f), acc, 0.05f);
                    mb.Prism(V(0, 0.012f, 0.004f), 0.05f * s, 0.05f * s, 0.012f * s, 10, Color.Lerp(acc, Palette.Door, 0.4f), capTop: false);
                    break;
                case Office.Captain:
                    // A grey iron helmet with a brim.
                    mb.Prism(V(0, 0.012f, 0.004f), 0.072f * s, 0.072f * s, 0.006f * s, 14, Steel, capBottom: true);
                    mb.Ico(V(0, 0.016f, 0.004f), 0.05f * s, new Vector3(1f, 0.75f, 1f), Steel, 0.04f);
                    break;
            }
        }

        /// <summary>The held things' meshes (grip at the origin, pointing local +y; the hand hangs ~0.045 over the ground).</summary>
        static void BuildOfficeProp(MeshBuilder mb, PropKind kind)
        {
            var wood = Color.Lerp(Palette.Timber, Palette.Straw, 0.2f);
            switch (kind)
            {
                case PropKind.ChiefStaff:
                case PropKind.HeadmanStaff:
                {
                    // A carved staff, 0.29 tall from the ground, three carved rings and a knob: red for the chief (a feather tied
                    // under it), gold for the headman.
                    mb.Prism(new Vector3(0, -0.045f, 0), 0.0065f, 0.0065f, 0.29f, 5, wood);
                    for (int k = 0; k < 3; k++) mb.Prism(new Vector3(0, -0.045f + 0.29f * (0.55f + 0.12f * k), 0), 0.0095f, 0.0095f, 0.008f, 6, Color.Lerp(wood, Palette.Door, 0.5f));
                    bool chief = kind == PropKind.ChiefStaff;
                    mb.Ico(new Vector3(0, 0.257f, 0), 0.016f, Vector3.one, chief ? FeatherTip : OfficeGold, 0.04f);
                    if (chief) mb.Prism(new Vector3(0.005f, 0.2f, 0), 0.008f, 0.004f, 0.05f, 4, Palette.Canvas, Lean(0.15f, 0f));
                    break;
                }
                case PropKind.PriestStaff:
                {
                    // A straight staff (0.27) with a gold ring on top.
                    mb.Prism(new Vector3(0, -0.045f, 0), 0.006f, 0.006f, 0.27f, 5, Color.Lerp(Palette.Timber, Palette.Straw, 0.25f));
                    const int n = 12; const float R = 0.03f; float cy = 0.225f + R;
                    for (int k = 0; k < n; k++)
                    {
                        float a0 = 2f * Mathf.PI * k / n, a1 = 2f * Mathf.PI * (k + 1) / n;
                        var p0 = new Vector3(Mathf.Sin(a0) * R, cy - Mathf.Cos(a0) * R, 0f); var p1 = new Vector3(Mathf.Sin(a1) * R, cy - Mathf.Cos(a1) * R, 0f);
                        var mid = (p0 + p1) * 0.5f; var d = p1 - p0;
                        mb.Box(mid, new Vector3(0.007f, d.magnitude + 0.002f, 0.012f), OfficeGold, Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg));
                    }
                    break;
                }
                case PropKind.Scales:
                {
                    // A gold balance held up: a post, a beam 0.15 across, two pans on cords.
                    mb.Box(new Vector3(0, 0.07f, 0), new Vector3(0.008f, 0.15f, 0.008f), OfficeGold);
                    mb.Box(new Vector3(0, 0.145f, 0), new Vector3(0.15f, 0.008f, 0.008f), OfficeGold);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        mb.Box(new Vector3(k * 0.07f, 0.115f, 0), new Vector3(0.003f, 0.06f, 0.003f), Color.Lerp(OfficeGold, Palette.Door, 0.4f));
                        mb.Prism(new Vector3(k * 0.07f, 0.073f, 0), 0.016f, 0.034f, 0.012f, 10, OfficeGold);
                    }
                    break;
                }
                case PropKind.Mallet:
                {
                    // A wooden mallet hanging head-down from the hand: a short handle, a barrel head across.
                    var head = Color.Lerp(Palette.Timber, Palette.Hide, 0.5f);
                    mb.Box(new Vector3(0, -0.015f, 0), new Vector3(0.012f, 0.06f, 0.012f), Palette.WoodLight);
                    mb.Prism(new Vector3(-0.04f, -0.07f, 0), 0.024f, 0.024f, 0.08f, 10, head, Quaternion.Euler(0f, 0f, -90f), true, true, Color.Lerp(head, Palette.Door, 0.3f));
                    break;
                }
            }
        }
    }
}
