using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The box's buildings and props, drawn with <see cref="MeshBuilder"/> and the <see cref="Palette"/> (ported from the
    /// style-kit spike's StyleBox and the Growth Lab's GrowthArt). Every function draws in the builder's local space: the
    /// caller sets <c>mb.M</c> to the lot's frame (origin = lot centre on the ground, local -z = the front). Windows and
    /// lanterns are lamps (<see cref="MeshBuilder.lamp"/>): they light at night through <see cref="NightLamps"/>.
    /// </summary>
    public static partial class Pieces
    {
        /// <summary>Lot-local ground height: maps a local point onto the terrain and back (for fences and crops on slopes).</summary>
        public delegate Vector3 Ground(Vector3 local);

        // ---------------- dispatcher ----------------
        /// <summary>Draws one <see cref="PieceData"/> into <paramref name="mb"/>, whose M must already be the lot's frame.</summary>
        public static void Draw(MeshBuilder mb, PieceData p, Ground ground)
        {
            float w = p.w, d = p.d;
            bool camp = p.era == Era.Camp, town = p.era == Era.Town;
            Vector3 Front(float depth) => new(0, 0, -d / 2f + 0.02f + depth / 2f);
            switch (p.kind)
            {
                case PieceKind.Home:
                    if (camp)
                    {
                        Teepee(mb, Vector3.zero, Mathf.Clamp(Mathf.Min(w, d) * 0.42f, 0.14f, 0.38f), Mathf.Clamp(Mathf.Min(w, d) * 1.1f, 0.42f, 0.66f),
                            p.seed % 2 == 0 ? Palette.Hide : Palette.Canvas, 0f, p.seed);
                        break;
                    }
                    {
                        int storeys = p.storeys > 0 ? p.storeys : town ? 2 : 1;
                        float hd = Mathf.Min(d * 0.9f, town ? 0.32f : 0.42f), hw = w * 0.92f;
                        float wallH = storeys > 1 ? 0.2f : town ? 0.27f : 0.3f;
                        float roofH = Mathf.Clamp(hd * 0.62f, 0.2f, 0.3f);
                        House(mb, Front(hd), hw, hd, wallH, roofH, Wall(p.seed), RoofColor(p.roof, p.seed, p.era), p.chimney, true, storeys, Phase(p.seed), glass: town);
                    }
                    break;
                case PieceKind.Fire: if (p.variant == SimLayout.GrassFireVariant) { GrassFire(mb, Vector3.zero, Phase(p.seed)); GrassHeap(mb, GrassHeapAt); } else { Firepit(mb, Vector3.zero, true, Phase(p.seed)); if (camp) LogStack(mb, GrassHeapAt); } break; // sign-off 2026-11-14: the logs it is fed from
                case PieceKind.Well:
                    if (town) Fountain(mb, Vector3.zero, p.seed);
                    else Well(mb, Vector3.zero, !camp);
                    break;
                case PieceKind.Woodpile: Woodpile(mb, Vector3.zero, 0f); break;
                case PieceKind.DryingRack: DryingRack(mb, Vector3.zero); break;
                case PieceKind.LeanTo: LeanTo(mb); break;
                case PieceKind.Bench: Bench(mb, Vector3.zero); break;
                case PieceKind.Lantern: Lantern(mb, Vector3.zero, Phase(p.seed)); break;
                case PieceKind.Granary: Granary(mb, Vector3.zero); break;
                case PieceKind.Crates: Crates(mb, Vector3.zero); break;
                case PieceKind.LogSeat: break; // #332: the log seats round the fire are gone (people sit on the ground); an old save's LogSeat draws nothing
                case PieceKind.Stall:
                    if (town) MarketStall(mb, Vector3.zero, p.seed);
                    else Stall(mb, Vector3.zero, 0f, Palette.Tunics[Mathf.Abs(p.seed) % Palette.Tunics.Length]);
                    break;
                case PieceKind.Windmill:
                    if (camp) Granary(mb, Vector3.zero);
                    else if (town) TowerMill(mb, Vector3.zero, p.seed * 37f, Phase(p.seed), !LiveSails);
                    else Windmill(mb, Vector3.zero, p.seed * 37f, Palette.Plaster, false, Phase(p.seed), !LiveSails);
                    break;
                case PieceKind.Lumbermill:
                    if (camp) { Woodpile(mb, new Vector3(0, 0, -d * 0.1f), 20f); Log(mb, new Vector3(w * 0.2f, 0.03f, d * 0.2f), 0.035f, 0.3f, 70f, Palette.Bark); }
                    else
                    {
                        // #860: design B; the town's saw frame takes the hand sawpit's place. The timber yard's two extra woodpiles are gone:
                        // the yard has its own log pile and plank stack now, and they landed on them
                        Lumbermill(mb, Vector3.zero, w, d, pit: !town);
                        if (town) SawFrame(mb, PitSpot(w, d));
                    }
                    break;
                case PieceKind.Market:
                    if (camp)
                    {
                        mb.Box(new Vector3(0, 0.005f, 0), new Vector3(0.3f, 0.01f, 0.2f), Palette.Hide);
                        Crates(mb, new Vector3(-0.05f, 0, 0));
                    }
                    else if (town) TownMarketHall(mb, Vector3.zero, w, d, Phase(p.seed), p.seed);
                    else MarketHall(mb, Vector3.zero, w, d, false, Phase(p.seed));
                    break;
                case PieceKind.Tavern:
                    if (camp) { Firepit(mb, Vector3.zero, true, Phase(p.seed)); break; }
                    House(mb, Front(0.34f), w * 0.9f, 0.34f, town ? 0.2f : 0.28f, 0.26f, Palette.PlasterWarm, town ? Palette.Terracotta : Palette.Thatch, true, true, town ? 2 : 1, Phase(p.seed), glass: town);
                    {
                        var sign = new Vector3(w * 0.5f, 0, -d / 2f + 0.02f);
                        mb.Box(sign + new Vector3(0, 0.16f, 0), new Vector3(0.02f, 0.32f, 0.02f), Palette.Timber);
                        mb.Box(sign + new Vector3(-0.05f, 0.27f, 0), new Vector3(0.08f, 0.06f, 0.01f), Palette.Ember);
                        mb.Box(new Vector3(-w * 0.25f, 0.04f, -d / 2f + 0.01f), new Vector3(0.18f, 0.016f, 0.05f), Palette.WoodLight);
                        if (town) { Barrel(mb, new Vector3(w * 0.32f, 0, -d / 2f + 0.03f)); Barrel(mb, new Vector3(w * 0.42f, 0, -d / 2f + 0.07f)); }
                    }
                    break;
                case PieceKind.Church:
                    if (camp) StandingStones(mb, Vector3.zero);
                    else Church(mb, Vector3.zero, w, d, Phase(p.seed));
                    break;
                case PieceKind.StandingStones: StandingStones(mb, Vector3.zero); break;
                case PieceKind.Watermill:
                    if (town) TownWatermill(mb, Vector3.zero, w, d, Phase(p.seed));
                    else Watermill(mb, Vector3.zero, w, d, Phase(p.seed));
                    break;
                case PieceKind.Smithy: Smithy(mb, Vector3.zero, w, d, Phase(p.seed), town); break;
                case PieceKind.Dyer: Dyer(mb, Vector3.zero, w, d); break;
                case PieceKind.Shop:
                    if (camp) { Teepee(mb, Vector3.zero, 0.16f, 0.46f, Palette.Canvas, 0f, p.seed); Crates(mb, new Vector3(w * 0.3f, 0, -d * 0.3f)); break; }
                    Shop(mb, Front(0.3f), w * 0.86f, 0.3f, town, Phase(p.seed), p.seed);
                    break;
                case PieceKind.Workshop:
                    if (camp) { LeanTo(mb); break; }
                    if (town) { TradeWorkshop(mb, w, d, TradeOf(p), Phase(p.seed), p.seed); break; }
                    House(mb, Front(0.3f) + new Vector3(-w * 0.1f, 0, 0), w * 0.66f, 0.3f, 0.24f, 0.2f, Wall(p.seed), town ? Palette.Slate : Palette.Thatch, true, true, 1, Phase(p.seed), glass: town);
                    Shed(mb, new Vector3(w * 0.32f, 0, d * 0.05f), 0.16f, 0.22f, 0.17f, Palette.WoodLight, Palette.Timber);
                    Crates(mb, new Vector3(w * 0.25f, 0, -d * 0.32f));
                    break;
                case PieceKind.Guildhall:
                    if (camp) { StandingStones(mb, Vector3.zero); break; }
                    if (town) TownGuildhall(mb, w, d, Phase(p.seed), p.seed);
                    else Guildhall(mb, Front(0.36f), w * 0.92f, 0.36f, Phase(p.seed), p.seed);
                    break;
                case PieceKind.Bakery:
                    if (camp) { Teepee(mb, Vector3.zero, 0.16f, 0.46f, Palette.Canvas, 0f, p.seed); break; } // a camp has no bakery; only a stray save gets here
                    if (town) { TownBakery(mb, w, d, Phase(p.seed), p.seed); break; }
                    House(mb, Front(0.3f), w * 0.8f, 0.3f, 0.2f, 0.18f, Palette.PlasterWarm, Palette.Terracotta, true, true, 1, Phase(p.seed), glass: false); // the village bakery (the town's is TownBakery)
                    break;
                case PieceKind.Barn:
                    if (camp) { DryingRack(mb, Vector3.zero); break; }
                    if (p.variant == 0) Barn(mb, Vector3.zero, Mathf.Min(w * 0.85f, 0.26f), Mathf.Min(d * 0.85f, 0.2f), 0.13f, RoofColor(RoofStyle.Auto, p.seed, Era.Village));
                    else { Shed(mb, new Vector3(0, 0, d * 0.1f), Mathf.Min(w * 0.8f, 0.24f), Mathf.Min(d * 0.7f, 0.17f), 0.13f, Palette.Thatch, Palette.Timber); Woodpile(mb, new Vector3(0, 0, d * 0.08f), 90f); }
                    break;
                case PieceKind.Gathering: Gathering(mb, ground, w, d, p.seed); break;
                case PieceKind.Orchard: Orchard(mb, ground, w, d, p.seed); break;
                case PieceKind.Herd: Herd(mb, ground, w, d, p.seed, Mathf.Max(2, p.variant)); break;
                case PieceKind.Jetty: Jetty(mb, ground, w, d); break;
                case PieceKind.Quarry: Quarry(mb, ground, w, d, p.seed); break;
                case PieceKind.Kiln: Kiln(mb, w, d); break;
                case PieceKind.Outcrop: Outcrop(mb, ground, Mathf.Max(0.1f, w * 0.5f), p.variant, p.seed); break;
                case PieceKind.DuckPen: DuckPen(mb, ground, w, d, p.seed, p.variant == 1 ? 0f : 1f, p.variant >= PenMaskVariant ? p.variant - PenMaskVariant : -1); break; // #431
                case PieceKind.FishPond: FishPond(mb, ground, w, d, p.seed, p.variant == 1 ? 0.45f : p.variant == 2 ? 0.8f : 1f); break;
                case PieceKind.Weir: Weir(mb, ground, p.seed, p.variant == 0, p.variant == 2 ? -1 : 1); break; // #432
                case PieceKind.SquareFurniture: SquareFurniture(mb, (AquariumCiv.Sim.Settle.SquareThing)p.variant, p.seed); break; // #861
            }
        }

        // ---------------- #33: the sim's other lot kinds and the shapings ----------------
        /// <summary>A shop: a two-storey town house (one in the village) with a striped awning and crates out front.</summary>
        public static void Shop(MeshBuilder mb, Vector3 at, float w, float d, bool town, float lampPhase, int seed)
        {
            House(mb, at, w, d, town ? 0.2f : 0.26f, 0.22f, Wall(seed), RoofColor(RoofStyle.Auto, seed, Era.Town), false, true, town ? 2 : 1, lampPhase, glass: town);
            var aw = at + new Vector3(0, 0.27f, -d / 2f - 0.05f);
            mb.Box(aw, new Vector3(w * 0.85f, 0.012f, 0.11f), Palette.Tunics[Mathf.Abs(seed) % Palette.Tunics.Length], Quaternion.Euler(-18, 0, 0), true);
            Crates(mb, at + new Vector3(-w * 0.3f, 0, -d / 2f - 0.09f));
        }

        /// <summary>The guildhall (a town placeholder until M6): a stone plinth, two jettied storeys, a banner.</summary>
        public static void Guildhall(MeshBuilder mb, Vector3 at, float w, float d, float lampPhase, int seed)
        {
            mb.Box(at + new Vector3(0, 0.04f, 0), new Vector3(w + 0.08f, 0.08f, d + 0.08f), Palette.RockDark);
            House(mb, at + new Vector3(0, 0.05f, 0), w, d, 0.22f, 0.26f, Palette.PlasterWarm, Palette.Slate, true, true, 2, lampPhase, glass: false); // the village's (the town's is TownGuildhall)
            var pole = at + new Vector3(-w * 0.45f, 0, -d / 2f - 0.04f);
            mb.Box(pole + new Vector3(0, 0.3f, 0), new Vector3(0.018f, 0.6f, 0.018f), Palette.Timber);
            mb.sway = 0.4f;
            mb.Box(pole + new Vector3(0.05f, 0.5f, 0), new Vector3(0.09f, 0.14f, 0.006f), Palette.Accents[Mathf.Abs(seed) % Palette.Accents.Length]);
            mb.sway = 0f;
        }

        /// <summary>A family's barn: plank walls, corner posts, a big door at the front, a steep roof.</summary>
        public static void Barn(MeshBuilder mb, Vector3 at, float w, float d, float h, Color roof)
        {
            var plank = Color.Lerp(Palette.Bark, Palette.WoodLight, 0.45f);
            mb.Box(at + new Vector3(0, h / 2f, 0), new Vector3(w, h, d), plank);
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                mb.Box(at + new Vector3(x * (w / 2f - 0.008f), h / 2f, z * (d / 2f - 0.008f)), new Vector3(0.022f, h, 0.022f), Palette.Timber);
            mb.Box(at + new Vector3(0, h * 0.38f, -d / 2f - 0.006f), new Vector3(w * 0.42f, h * 0.76f, 0.012f), Palette.Timber);
            float half = d / 2f + 0.04f, rh = h * 0.75f;
            float slope = Mathf.Sqrt(half * half + rh * rh), ang = Mathf.Atan2(rh, half) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
                mb.Box(at + new Vector3(0, h + rh / 2f, s * half / 2f), new Vector3(w + 0.06f, 0.028f, slope), roof, Quaternion.Euler(s * ang, 0, 0), true);
            foreach (int s in new[] { -1, 1 })
            {
                float x = at.x + s * w / 2f;
                var a = new Vector3(x, at.y + h, at.z - d / 2f); var b = new Vector3(x, at.y + h + rh * (d / 2f) / half, at.z); var c = new Vector3(x, at.y + h, at.z + d / 2f);
                if (s > 0) mb.Tri(a, b, c, plank); else mb.Tri(c, b, a, plank);
            }
        }

        static Vector3 LotSpot(int seed, int k, float w, float d, float inset = 0.7f) =>
            new((Land.Hash3(seed, k, 41) - 0.5f) * w * inset, 0, (Land.Hash3(seed, k, 42) - 0.5f) * d * inset);

        /// <summary>The camp's farm: gathering grounds, berry bushes and a drying rack (decisions 2026-10-29: farms
        /// exist in the camp but look different).</summary>
        public static void Gathering(MeshBuilder mb, Ground ground, float w, float d, int seed)
        {
            for (int k = 0; k < 5; k++) Bush(mb, ground(LotSpot(seed, k, w, d)), mb.Range(0.06f, 0.09f), true);
            DryingRack(mb, ground(new Vector3(0, 0, -d * 0.32f)));
            mb.Prism(ground(new Vector3(w * 0.28f, 0, -d * 0.3f)), 0.035f, 0.03f, 0.06f, 7, Palette.Bark, topCol: Palette.Ember); // a basket of berries
        }

        /// <summary>Fruit trees in rows (an orchard on a grove, village era on).</summary>
        public static void Orchard(MeshBuilder mb, Ground ground, float w, float d, int seed)
        {
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 3; j++)
                {
                    var g = ground(new Vector3((i - 0.5f) * w * 0.5f + (Land.Hash3(seed, i, j) - 0.5f) * 0.03f, 0, (j - 1f) * d * 0.3f));
                    FruitTree(mb, g, 0.5f + 0.12f * Land.Hash3(seed, j, i + 9));
                }
        }

        public static void FruitTree(MeshBuilder mb, Vector3 g, float s)
        {
            Tree(mb, g, s, false);
            for (int f = 0; f < 5; f++)
            {
                float a = f * 1.3f + mb.Range(0f, 1f);
                mb.Ico(g + new Vector3(Mathf.Cos(a) * 0.15f * s, (0.38f + mb.Range(0f, 0.2f)) * s, Mathf.Sin(a) * 0.15f * s), 0.018f, Vector3.one, f % 2 == 0 ? Palette.Ember : Palette.Wheat, 0.1f);
            }
        }

        /// <summary>A few sheep (a herd shaping, a pasture): woolly bodies, dark heads, grazing every which way.</summary>
        public static void Herd(MeshBuilder mb, Ground ground, float w, float d, int seed, int count)
        {
            for (int k = 0; k < count; k++)
            {
                var g = ground(LotSpot(seed, k + 3, w, d, 0.6f));
                var f = Quaternion.Euler(0, Land.Hash3(seed, k, 43) * 360f, 0);
                mb.Ico(g + Vector3.up * 0.05f, 0.045f, new Vector3(1.25f, 0.85f, 0.9f), Color.Lerp(Palette.Plaster, Palette.Canvas, Land.Hash3(seed, k, 44)), 0.2f);
                mb.Ico(g + Vector3.up * 0.06f + f * new Vector3(0.055f, 0, 0), 0.02f, new Vector3(1.2f, 0.9f, 0.9f), Palette.Door, 0.1f);
                foreach (int s in new[] { -1, 1 })
                    mb.Box(g + f * new Vector3(s * 0.025f, 0.012f, 0), new Vector3(0.01f, 0.024f, 0.01f), Palette.Door);
            }
        }

        /// <summary>A fishing jetty: planks on posts from the lot out over the water at its back (+z), a small boat.</summary>
        public static void Jetty(MeshBuilder mb, Ground ground, float w, float d)
        {
            float water = Land.WaterY - mb.M.m13; // the water level in the lot's local space
            float DeckY(float z) => Mathf.Max(ground(new Vector3(0, 0, z)).y, water) + 0.03f;
            float len = d / 2f + 0.3f;
            int n = 0;
            for (float z = -d * 0.2f; z < len; z += 0.05f, n++)
                mb.Box(new Vector3(0, DeckY(z), z), new Vector3(0.12f, 0.012f, 0.042f), n % 2 == 0 ? Palette.WoodLight : Color.Lerp(Palette.WoodLight, Palette.Bark, 0.3f));
            foreach (int s in new[] { -1, 1 })
                for (float z = 0.05f; z < len; z += 0.15f)
                    mb.Box(new Vector3(s * 0.065f, DeckY(z) - 0.04f, z), new Vector3(0.018f, 0.1f, 0.018f), Palette.Timber);
            var boat = new Vector3(0.14f, water + 0.015f, len - 0.08f);
            mb.Box(boat, new Vector3(0.07f, 0.03f, 0.18f), Palette.Bark);
            mb.Box(boat + Vector3.up * 0.012f, new Vector3(0.05f, 0.012f, 0.15f), Palette.WoodLight);
            Crates(mb, ground(new Vector3(-0.12f, 0, -d * 0.15f)));
        }

        /// <summary>A quarry: rubble, cut blocks and a timber hoist.</summary>
        public static void Quarry(MeshBuilder mb, Ground ground, float w, float d, int seed)
        {
            for (int k = 0; k < 6; k++)
                mb.Ico(ground(LotSpot(seed, k, w, d, 0.8f)), mb.Range(0.045f, 0.08f), new Vector3(1.2f, 0.7f, 1f), k % 2 == 0 ? Palette.Rock : Palette.RockLight, 0.25f, Palette.RockDark);
            for (int k = 0; k < 4; k++)
            {
                var g = ground(new Vector3(-w * 0.2f + (k % 2) * 0.09f, 0, -d * 0.25f + (k / 2) * 0.08f));
                mb.Box(g + new Vector3(0, 0.025f + (k == 3 ? 0.05f : 0), 0), new Vector3(0.07f, 0.05f, 0.06f), Palette.Stone, Quaternion.Euler(0, k * 7f, 0));
            }
            var h = ground(new Vector3(w * 0.22f, 0, 0));
            foreach (int s in new[] { -1, 1 }) mb.Box(h + new Vector3(s * 0.06f, 0.14f, 0), new Vector3(0.018f, 0.3f, 0.018f), Palette.Timber, Quaternion.Euler(0, 0, -s * 12f));
            mb.Box(h + new Vector3(0, 0.28f, 0), new Vector3(0.1f, 0.018f, 0.018f), Palette.Timber);
        }

        /// <summary>A kiln: a clay dome with a glowing mouth, pots drying out front, a woodpile.</summary>
        public static void Kiln(MeshBuilder mb, float w, float d)
        {
            var c = new Vector3(0, 0, d * 0.1f);
            mb.Ico(c + Vector3.up * 0.06f, 0.15f, new Vector3(1f, 0.9f, 1f), Color.Lerp(Palette.Terracotta, Palette.Loam, 0.4f), 0.08f);
            mb.Prism(c + Vector3.up * 0.18f, 0.035f, 0.03f, 0.08f, 6, Palette.RockDark);
            mb.emission = 0.8f;
            mb.Box(c + new Vector3(0, 0.05f, -0.135f), new Vector3(0.07f, 0.06f, 0.02f), Palette.Fire);
            mb.emission = 0f;
            for (int k = 0; k < 4; k++)
                mb.Prism(new Vector3(-w * 0.3f + k * 0.06f, 0, -d * 0.32f), 0.022f, 0.016f, 0.05f, 7, Color.Lerp(Palette.Terracotta, Palette.SoilLight, k * 0.2f));
            Woodpile(mb, new Vector3(w * 0.3f, 0, -d * 0.25f), 90f);
        }

        /// <summary>The Keeper's outcrop: pushed-up rock, tinted by what it holds (0 stone, 1 clay by the water, 2 ore).</summary>
        public static void Outcrop(MeshBuilder mb, Ground ground, float r, int deposit, int seed)
        {
            Color a, b;
            switch (deposit)
            {
                case 1: a = Color.Lerp(Palette.Terracotta, Palette.Loam, 0.5f); b = Palette.Loam; break;
                case 2: a = Palette.RockDark; b = Color.Lerp(Palette.RockDark, Palette.Iron, 0.5f); break;
                default: a = Palette.Rock; b = Palette.RockLight; break;
            }
            for (int k = 0; k < 6; k++)
            {
                float ang = (k + Land.Hash3(seed, k, 45)) / 6f * Mathf.PI * 2f, rr = r * (k == 0 ? 0f : 0.45f + 0.4f * Land.Hash3(seed, k, 46));
                var g = ground(new Vector3(Mathf.Cos(ang) * rr, 0, Mathf.Sin(ang) * rr));
                float size = (k == 0 ? 0.11f : 0.055f) + 0.03f * Land.Hash3(seed, k, 47);
                mb.Ico(g + Vector3.up * size * 0.25f, size, new Vector3(1.1f, k == 0 ? 1.1f : 0.75f, 1f), k % 2 == 0 ? a : b, 0.28f, Palette.RockDark);
            }
            if (deposit == 2)
                for (int k = 0; k < 4; k++)
                    mb.Ico(ground(new Vector3((Land.Hash3(seed, k, 48) - 0.5f) * r, 0, (Land.Hash3(seed, k, 49) - 0.5f) * r)) + Vector3.up * 0.05f, 0.014f, Vector3.one, Palette.Ember, 0.1f);
        }

        /// <summary>A lamp's phase in 0..1 from a seed: when in the dusk it comes on.</summary>
        public static float Phase(int seed) => Land.Hash3(seed, 7, 3);

        public static Color RoofColor(RoofStyle style, int seed, Era era)
        {
            switch (style)
            {
                case RoofStyle.Thatch: return Palette.Thatch;
                case RoofStyle.Terracotta: return Palette.Terracotta;
                case RoofStyle.Slate: return Palette.Slate;
            }
            float h = Land.Hash3(seed, 5, 9);
            if (era == Era.Village) return h < 0.62f ? Palette.Thatch : h < 0.85f ? Palette.Terracotta : Palette.Slate;
            return h < 0.25f ? Palette.Thatch : h < 0.7f ? Palette.Terracotta : Palette.Slate;
        }

        public static Color Wall(int seed) => Land.Hash3(seed, 6, 2) < 0.35f ? Palette.PlasterWarm : Palette.Plaster;

        // ---------------- houses ----------------
        /// <summary>The half-timbered house: stone footing, plaster walls, timber posts, a gable roof along x with an
        /// overhang, a door and windows on the front (-z), optional chimney and jettied upper storeys. #896: the windows are dark by
        /// day (dark glass, or with <paramref name="glass"/> false a shutter hole and a warm line under the door at night) and light at
        /// dusk (<see cref="MeshBuilder.Window"/>).</summary>
        public static void House(MeshBuilder mb, Vector3 at, float w, float d, float wallH, float roofH, Color wall, Color roof, bool chimney, bool timber = true, int storeys = 1, float lampPhase = 0.5f, bool glass = true)
        {
            mb.Box(at + new Vector3(0, 0.05f, 0), new Vector3(w + 0.05f, 0.1f, d + 0.05f), Palette.Stone);
            float y0 = at.y + 0.1f;
            for (int s = 0; s < storeys; s++)
            {
                float jut = s * 0.025f;
                float sw = w + 2 * jut, sd = d + 2 * jut;
                var c = new Vector3(at.x, y0 + wallH / 2f, at.z);
                mb.Box(c, new Vector3(sw, wallH, sd), s == 0 ? wall : Color.Lerp(wall, Palette.PlasterWarm, 0.4f));
                if (timber)
                {
                    foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        mb.Box(new Vector3(at.x + x * (sw / 2f - 0.01f), y0 + wallH / 2f, at.z + z * (sd / 2f - 0.01f)), new Vector3(0.033f, wallH, 0.033f), Palette.Timber);
                    mb.Box(new Vector3(at.x, y0 + wallH - 0.015f, at.z - sd / 2f - 0.003f), new Vector3(sw, 0.03f, 0.012f), Palette.Timber);
                    if (s > 0) mb.Box(new Vector3(at.x, y0 + 0.012f, at.z - sd / 2f - 0.004f), new Vector3(sw, 0.024f, 0.014f), Palette.Timber);
                }
                float wy = y0 + wallH * 0.6f, ph = lampPhase + s * 0.17f;
                var pane = glass ? Palette.WindowGlass : Palette.ShutterHole;
                if (s == 0) mb.Window(new Vector3(at.x - sw * 0.2f, wy, at.z - sd / 2f - 0.006f), new Vector3(0.075f, 0.07f, 0.012f), ph, pane);
                else
                {
                    mb.Window(new Vector3(at.x - sw * 0.22f, wy, at.z - sd / 2f - 0.006f), new Vector3(0.065f, 0.06f, 0.012f), ph, pane);
                    mb.Window(new Vector3(at.x + sw * 0.22f, wy, at.z - sd / 2f - 0.006f), new Vector3(0.065f, 0.06f, 0.012f), ph, pane);
                }
                mb.Window(new Vector3(at.x + sw / 2f + 0.006f, wy, at.z), new Vector3(0.012f, 0.065f, 0.07f), ph, pane);
                mb.Window(new Vector3(at.x - sw / 2f - 0.006f, wy, at.z), new Vector3(0.012f, 0.065f, 0.07f), ph, pane);
                if (s == 0) mb.Box(new Vector3(at.x - sw * 0.2f, wy - 0.045f, at.z - sd / 2f - 0.012f), new Vector3(0.1f, 0.015f, 0.02f), Palette.Timber); // sill
                y0 += wallH;
            }
            float top = y0, ww = w + 2 * (storeys - 1) * 0.025f, dd = d + 2 * (storeys - 1) * 0.025f;
            float oh = 0.065f, half = dd / 2f + oh;
            float slope = Mathf.Sqrt(half * half + roofH * roofH), ang = Mathf.Atan2(roofH, half) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
                mb.Box(new Vector3(at.x, top + roofH / 2f, at.z + s * half / 2f), new Vector3(ww + 2 * oh, 0.034f, slope), roof, Quaternion.Euler(s * ang, 0, 0), true);
            foreach (int s in new[] { -1, 1 })
            {
                float x = at.x + s * ww / 2f;
                var a = new Vector3(x, top, at.z - dd / 2f); var b = new Vector3(x, top + roofH * (dd / 2f) / half, at.z); var c = new Vector3(x, top, at.z + dd / 2f);
                if (s > 0) mb.Tri(a, b, c, wall); else mb.Tri(c, b, a, wall);
            }
            mb.Box(new Vector3(at.x + w * 0.18f, at.y + 0.1f + 0.09f, at.z - d / 2f - 0.006f), new Vector3(0.1f, 0.18f, 0.012f), Palette.Door);
            // #896, research 24 section 3.1: a house with no glass shows a thin warm line under its door at night (the hearth inside)
            if (!glass) mb.Window(new Vector3(at.x + w * 0.18f, at.y + 0.1f + 0.006f, at.z - d / 2f - 0.0135f), new Vector3(0.088f, 0.008f, 0.004f), lampPhase + 0.09f, Palette.ShutterHole); // by day: the dark gap under the door
            if (chimney) mb.Box(new Vector3(at.x + ww * 0.28f, top + roofH * 0.75f, at.z + dd * 0.12f), new Vector3(0.07f, roofH * 0.9f, 0.07f), Palette.Stone);
        }

        // ---------------- camp ----------------
        /// <summary>A teepee with its door flap facing local -z rotated by <paramref name="doorYaw"/>, and poles out of the top.</summary>
        public static void Teepee(MeshBuilder mb, Vector3 p, float r, float h, Color cover, float doorYaw, int seed = 0)
        {
            p -= Vector3.up * 0.02f;
            mb.Prism(p, r, 0.03f, h, 7, cover, Quaternion.Euler(0, Land.Hash(seed, 3) * 50f, 0), true, false, Palette.Bark);
            // A painted band round the cover, so a white tent isn't plain (spike polish note).
            float bandY = h * 0.32f, bandR = Mathf.Lerp(r, 0.03f, bandY / h) + 0.004f;
            var band = Palette.Accents[Mathf.Abs(seed) % Palette.Accents.Length];
            mb.Prism(p + Vector3.up * bandY, bandR, Mathf.Lerp(r, 0.03f, (bandY + 0.035f) / h) + 0.004f, 0.035f, 7, Color.Lerp(band, cover, 0.25f),
                Quaternion.Euler(0, Land.Hash(seed, 3) * 50f, 0), false);
            var fwd = Quaternion.Euler(0, doorYaw, 0) * Vector3.back;
            var right = Vector3.Cross(Vector3.up, fwd);
            var basePt = p + fwd * (r * 0.93f);
            mb.Tri(basePt - right * r * 0.5f + Vector3.up * 0.01f, basePt + Vector3.up * h * 0.38f - fwd * r * 0.3f, basePt + right * r * 0.5f + Vector3.up * 0.01f, Palette.Door);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                var tip = p + Vector3.up * (h + 0.09f) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.05f;
                var mid = p + Vector3.up * h * 0.85f;
                var dir = tip - mid;
                mb.Prism(mid, 0.008f, 0.006f, dir.magnitude, 4, Palette.Bark, Quaternion.FromToRotation(Vector3.up, dir.normalized));
            }
        }

        /// <summary>
        /// The fire pit: a stone ring, crossed logs, an ember bed and flames. Flames are 1.5× the spike's (props 1.5–2×,
        /// life-in-the-box §5) with a bright core, so the fire reads and blooms at full-box zoom; the view adds a glow
        /// billboard (<see cref="BoxView"/>) and a warm pool on the ground. <paramref name="seats"/> adds three log seats.
        /// </summary>
        public static void Firepit(MeshBuilder mb, Vector3 p, bool seats, float phase = 0f) => Firepit(mb, p, seats, phase, FireLooks.Active);

        /// <summary><see cref="Firepit(MeshBuilder, Vector3, bool, float)"/> in a given look (#65). Embers warms the stones
        /// and seats in the mesh and lays its logs radially, hot ends in; the others share the #63 ring and logs.</summary>
        public static void Firepit(MeshBuilder mb, Vector3 p, bool seats, float phase, FireLook look)
        {
            bool warm = look == FireLook.Embers;
            mb.emission = warm ? 0.12f : 0f;
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                var rock = i % 2 == 0 ? Palette.Rock : Palette.RockDark;
                mb.Ico(p + new Vector3(Mathf.Cos(a), 0.01f, Mathf.Sin(a)) * 0.14f, 0.042f, new Vector3(1, 0.7f, 1), warm ? Color.Lerp(rock, Palette.Ember, 0.22f) : rock, 0.25f);
            }
            mb.emission = 0f;
            if (warm) RadialLogs(mb, p);
            else for (int i = 0; i < 3; i++) Log(mb, p + Vector3.up * 0.025f, 0.02f, 0.22f, i * 60f, Palette.Bark);
            mb.emission = 0.6f;
            mb.Prism(p, 0.085f, 0.075f, 0.016f, 7, Palette.Ember);
            FireBody(mb, p, phase, look);
            mb.emission = 0f;
            // #332: no log seats round the fire any more (the `seats` flag stays for callers): people sit on the ground.
        }

        /// <summary>
        /// #656/#677: the fire before the first wild wood: a small heap of dry grass and thin twigs in a scrape, with a few low, quick
        /// flames (shorter and narrower than the log fire's, more of them, each on its own fast flicker phase) and a small ember bed.
        /// No logs, no ring of stones: a handful of pebbles kicked round it. The view gives it a smaller light (BoxView.Glows).
        /// </summary>
        /// <summary>Sign-off 2026-11-14 (ChoreBeats.Feed): the heap of dry grass and twigs kept beside the grass fire, where the feeder
        /// crouches to gather an armful: a low straw mound, a few loose tufts, thin twigs poking out.</summary>
        /// <summary>Where the grass heap lies from the fire's middle (the fire piece is never turned, so this is box-local too): the
        /// feeder kneels between the two (PeopleView, <see cref="PeopleView.FeedReach"/>), the heap behind them.</summary>
        public static readonly Vector3 GrassHeapAt = new Vector3(0.24f, 0f, 0.07f);

        public static void GrassHeap(MeshBuilder mb, Vector3 p)
        {
            var dry = PegDoll.DryGrass; var dark = PegDoll.DryGrassDark;
            mb.Ico(p + new Vector3(0f, 0.012f, 0f), 0.055f, new Vector3(1.5f, 0.55f, 1.1f), dry, 0.2f, dark);
            mb.Ico(p + new Vector3(0.035f, 0.022f, 0.015f), 0.032f, new Vector3(1.3f, 0.7f, 1f), Color.Lerp(dry, Palette.Straw, 0.5f), 0.22f);
            mb.Ico(p + new Vector3(-0.05f, 0.008f, -0.02f), 0.026f, new Vector3(1.4f, 0.5f, 1f), Color.Lerp(dry, dark, 0.4f), 0.22f);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, i * 47f + 10f, -72f + i * 9f);
                mb.Prism(p + new Vector3(-0.03f + i * 0.02f, 0.02f, -0.01f + (i % 2) * 0.02f), 0.0035f, 0.0028f, 0.11f, 4, Palette.Bark, q);
            }
        }

        /// <summary>Sign-off 2026-11-14 (ChoreBeats.Feed at the log fire): a small stack of split logs beside the camp's fire, where the
        /// grass heap lies for a grass fire: three logs below, two above, crosswise to the line from the fire.</summary>
        public static void LogStack(MeshBuilder mb, Vector3 p)
        {
            float yaw = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg + 90f;
            var r = Quaternion.Euler(0f, yaw, 0f);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 3 - row; i++)
                {
                    var c = p + r * new Vector3(0f, 0.016f + row * 0.026f, (i - (2 - row) * 0.5f) * 0.03f);
                    Log(mb, c, 0.014f, 0.13f, yaw, (i + row) % 2 == 0 ? Palette.Bark : Palette.WoodLight);
                }
        }

        public static void GrassFire(MeshBuilder mb, Vector3 p, float phase)
        {
            // the scrape and a few pebbles
            mb.Prism(p + Vector3.up * 0.002f, 0.12f, 0.11f, 0.004f, 9, Color.Lerp(Palette.RockDark, Palette.Bark, 0.5f));
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.4f;
                mb.Ico(p + new Vector3(Mathf.Cos(a), 0.004f, Mathf.Sin(a)) * 0.115f, 0.016f, new Vector3(1f, 0.6f, 1f), i % 2 == 0 ? Palette.Rock : Palette.RockDark, 0.25f);
            }
            // the heap of dry grass round the flames (warmed where it burns)
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.2f;
                var at = p + new Vector3(Mathf.Cos(a) * 0.055f, 0.01f, Mathf.Sin(a) * 0.055f);
                mb.Ico(at, 0.03f, new Vector3(1.2f, 0.45f, 1f), Color.Lerp(PegDoll.DryGrass, Palette.Ember, 0.15f), 0.3f, PegDoll.DryGrassDark);
            }
            // thin twigs leaned in over the grass, crossing in the middle (sticks, never logs)
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + 15f;
                var rot = Quaternion.Euler(0, a, 0) * Quaternion.Euler(62f, 0, 0);
                mb.Prism(p + Quaternion.Euler(0, a, 0) * new Vector3(0, 0.008f, -0.085f), 0.0045f, 0.003f, 0.1f, 4, Palette.Bark, rot);
            }
            mb.emission = 0.6f;
            mb.Prism(p, 0.05f, 0.045f, 0.012f, 7, Palette.Ember);
            Coals(mb, p, 0.05f, 0.025f, 0.02f, 6);
            float y0 = 0.02f;
            mb.flameBaseY = mb.M.MultiplyPoint3x4(p + Vector3.up * y0).y; mb.flameHeight = 0.12f; mb.sway = 0f; mb.emission = 1f;
            float yaw0 = H01(phase * 91f + 3f) * 72f;
            for (int i = 0; i < 5; i++)
            {
                var yaw = Quaternion.Euler(0, yaw0 + i * 72f, 0);
                float h = Mathf.Lerp(0.07f, 0.105f, H01(phase * 29f + i * 5.3f));
                mb.flamePhase = Mathf.Repeat(phase + i * 0.23f, 1f);
                mb.Prism(p + yaw * new Vector3(0, y0, i == 0 ? 0f : 0.022f), 0.026f, 0f, h, 4, Hot(Palette.FlameCoreA, 1.1f), yaw * Quaternion.Euler(i == 0 ? 0f : 14f, 0, 0), topCol: Hot(Palette.FlameBodyA, 1f), ramp: true);
            }
            mb.emission = 0f; mb.flameHeight = 0f;
        }

        /// <summary>The look's flame body, on top of the ember bed. Soft has only coals: its flames are glow quads
        /// (<see cref="BoxView"/>).</summary>
        public static void FireBody(MeshBuilder mb, Vector3 p, float phase, FireLook look)
        {
            switch (look)
            {
                case FireLook.Soft: Coals(mb, p, 0.06f, 0.03f, 0.022f, 5); break;
                case FireLook.Embers: EmberHeap(mb, p, phase); break;
                case FireLook.Paper: PaperFlames(mb, p, phase); break;
                default: Flames(mb, p, phase); break;
            }
        }

        /// <summary>Linear brightness of a fully emissive face per unit of vertex colour (Stylized.mat's _Emission).</summary>
        public const float EmissionBoost = 3f;

        /// <summary>
        /// A palette colour for a face at emission 1 (the shader ignores the lights there, so day and night match and flat
        /// faces don't go dark). That face shows albedo x <see cref="EmissionBoost"/>, so the colour is scaled to come out as
        /// the palette colour x <paramref name="gain"/> in linear. Bloom starts at 1.3: only gains above it get a bloom.
        /// </summary>
        public static Color Hot(Color c, float gain = 1f)
        {
            float k = Mathf.Pow(gain / EmissionBoost, 1f / 2.2f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>A low glowing dome of coals, unlit (6 sides = 54 vertices).</summary>
        static void Coals(MeshBuilder mb, Vector3 p, float rBottom, float rTop, float h, int sides)
        {
            mb.emission = 1f;
            mb.Prism(p + Vector3.up * 0.012f, rBottom, rTop, h, sides, Hot(Palette.Ember, 1.1f), topCol: Hot(Palette.FlameCoreB, 1.4f), ramp: true);
            mb.emission = 0f;
        }

        /// <summary>Four half logs from the rim to the middle, hot at the inner end. 180 vertices against the #63 logs' 216.</summary>
        static void RadialLogs(MeshBuilder mb, Vector3 p)
        {
            mb.emission = 0.35f;
            for (int i = 0; i < 4; i++)
            {
                var rot = Quaternion.Euler(0, i * 90f + 25f, 0) * Quaternion.Euler(84f, 0, 0);
                mb.Prism(p + Vector3.up * 0.036f, 0.02f, 0.018f, 0.16f, 5, Palette.Ember, rot, topCol: Palette.Bark, ramp: true);
            }
            mb.emission = 0f;
        }

        /// <summary>Embers: the coal heap and three stubby flames, 0.13-0.18 tall, gold going to orange, each on its own
        /// flicker phase. 90 vertices.</summary>
        public static void EmberHeap(MeshBuilder mb, Vector3 p, float phase)
        {
            Coals(mb, p, 0.1f, 0.05f, 0.035f, 6);
            float y0 = 0.03f;
            mb.flameBaseY = mb.M.MultiplyPoint3x4(p + Vector3.up * y0).y; mb.flameHeight = 0.2f; mb.sway = 0f; mb.emission = 1f;
            float yaw0 = H01(phase * 91f + 1f) * 120f;
            for (int i = 0; i < 3; i++)
            {
                var yaw = Quaternion.Euler(0, yaw0 + i * 120f, 0);
                float h = Mathf.Lerp(0.13f, 0.18f, H01(phase * 33f + i * 7.7f));
                mb.flamePhase = Mathf.Repeat(phase + i * 0.37f, 1f);
                mb.Prism(p + yaw * new Vector3(0, y0, 0.03f), 0.052f, 0f, h, 4, Hot(Palette.FlameCoreB, 1f), yaw * Quaternion.Euler(10f, 0, 0), topCol: Hot(Palette.FlameBodyB, 1f), ramp: true);
            }
            mb.emission = 0f; mb.flameHeight = 0f;
        }

        /// <summary>
        /// Paper: six folded tongues, back to front: three tall orange ones, two gold-orange, one gold (0.27 tall at most).
        /// Each is a bent double pyramid of 8 faces, 24 vertices (144 in all), two tones per tongue, like a folded strip of
        /// paper; the fold reads with no lights because the tones are in the vertex colours. Each tongue flickers on its own
        /// phase.
        /// </summary>
        public static void PaperFlames(MeshBuilder mb, Vector3 p, float phase)
        {
            float y0 = 0.012f;
            mb.flameBaseY = mb.M.MultiplyPoint3x4(p + Vector3.up * y0).y; mb.flameHeight = 0.3f; mb.sway = 0f; mb.emission = 1f;
            float yaw0 = H01(phase * 91f + 1f) * 120f;
            void Tongue(int i, float yaw, float r, float h, float w, Color low, Color belly, Color tip)
            {
                mb.flamePhase = Mathf.Repeat(phase + i * 0.37f, 1f);
                float a = yaw0 + yaw + (H01(phase * 57f + i * 3.1f) - 0.5f) * 24f;
                PaperTongue(mb, p + Quaternion.Euler(0, a, 0) * new Vector3(0, y0, r), a, h, w, 0.04f + 0.03f * H01(phase * 71f + i * 5.3f), low, belly, tip);
            }
            Color gold = Hot(Palette.FlameCoreA, 1.3f), amber = Hot(Palette.FlameCoreB, 1.25f), orange = Hot(Palette.FlameBodyA, 1.1f), red = Hot(Palette.FlameBodyB, 1f);
            Tongue(0, 0f, 0.05f, 0.27f, 0.078f, orange, orange, red);
            Tongue(1, 125f, 0.05f, 0.23f, 0.07f, orange, orange, red);
            Tongue(2, 235f, 0.05f, 0.25f, 0.07f, orange, orange, red);
            Tongue(3, 60f, 0.03f, 0.19f, 0.066f, amber, amber, orange);
            Tongue(4, 190f, 0.03f, 0.17f, 0.062f, amber, amber, orange);
            Tongue(5, 300f, 0.012f, 0.14f, 0.058f, gold, gold, amber);
            mb.emission = 0f; mb.flameHeight = 0f;
        }

        /// <summary>One tongue: from a pointed foot out to a diamond belly at 45 % of the height, then to a tip leaning
        /// <paramref name="lean"/> outwards. Faces at each side of the blade are the lit fold, the others a shade deeper.</summary>
        public static void PaperTongue(MeshBuilder mb, Vector3 foot, float yawDeg, float h, float halfWidth, float lean, Color low, Color belly, Color tip)
        {
            var q = Quaternion.Euler(0, yawDeg, 0);
            var bellyC = foot + q * new Vector3(0, h * 0.45f, lean * 0.3f);
            var tipP = foot + q * new Vector3(lean * 0.35f, h, lean);
            Vector3 wide = q * Vector3.right * halfWidth, deep = q * Vector3.forward * (halfWidth * 0.45f);
            var ring = new[] { bellyC + wide, bellyC + deep, bellyC - wide, bellyC - deep };
            for (int i = 0; i < 4; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % 4];
                bool lit = i % 2 == 0;
                Color l = lit ? low : Fold(low), m = lit ? belly : Fold(belly), t = lit ? tip : Fold(tip);
                FacetOut(mb, foot, a, b, bellyC, l, m, m);
                FacetOut(mb, a, tipP, b, bellyC, m, t, m);
            }
        }

        /// <summary>The shaded side of a paper fold.</summary>
        static Color Fold(Color c) => new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, c.a);

        /// <summary>A gradient triangle wound to face away from <paramref name="inside"/>.</summary>
        static void FacetOut(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color ca, Color cb, Color cc)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) mb.TriC(a, c, b, ca, cc, cb);
            else mb.TriC(a, b, c, ca, cb, cc);
        }

        static float H01(float x) => Mathf.Repeat(Mathf.Sin(x * 12.9898f) * 43758.5453f, 1f);

        /// <summary>Vertices in the flames (about 120): the budget the flicker shader and the phone's vertex stage see per fire.</summary>
        public const int FlameVertexBudget = 130;

        /// <summary>
        /// Three nested layers with a colour ramp up each (no lemon: green never above 0.65 of red): a gold core (0.10 tall),
        /// an orange body (0.24) and five red outer tongues (0.12-0.20), each two overlapping cones, the upper one leaning
        /// further so the tip curls. The vertices carry the flame flag and a height weight in UV1 (<see cref="MeshBuilder.flameHeight"/>),
        /// so the Stylized shader stretches and wobbles them: the flicker costs nothing on the CPU. Emission is low
        /// (0.3 tips, 0.4 body, 0.5 core): only the core gets near the bloom threshold, the rest stays orange.
        /// </summary>
        public static void Flames(MeshBuilder mb, Vector3 p, float phase)
        {
            float y0 = 0.012f;
            mb.flameBaseY = mb.M.MultiplyPoint3x4(p + Vector3.up * y0).y; mb.flameHeight = 0.3f; mb.flamePhase = phase; mb.sway = 0f;
            // Outer tongues, behind the body (random yaw and lean from the fire's phase, so a rebuild never changes them).
            mb.emission = 0.3f;
            float yaw0 = H01(phase * 91f + 1f) * 72f;
            for (int i = 0; i < 5; i++)
            {
                float a = yaw0 + i * 72f + (H01(phase * 57f + i * 3.1f) - 0.5f) * 36f;
                float h = Mathf.Lerp(0.12f, 0.2f, H01(phase * 33f + i * 7.7f));
                float lean = Mathf.Lerp(12f, 22f, H01(phase * 71f + i * 5.3f));
                var yaw = Quaternion.Euler(0, a, 0);
                var q1 = yaw * Quaternion.Euler(lean, 0, 0);
                var q2 = yaw * Quaternion.Euler(lean + 16f, 0, 0);
                var b1 = p + yaw * new Vector3(0, y0, 0.042f);
                var mid = Color.Lerp(Palette.FlameTongueA, Palette.FlameTongueB, 0.45f);
                mb.Prism(b1, 0.035f, 0f, h * 0.7f, 3, Palette.FlameTongueA, q1, topCol: mid, ramp: true);
                mb.Prism(b1 + q1 * Vector3.up * (h * 0.32f), 0.02f, 0f, h * 0.68f, 3, mid, q2, topCol: Palette.FlameTongueB, ramp: true);
            }
            mb.emission = 0.4f;
            mb.Prism(p + Vector3.up * (y0 + 0.025f), 0.06f, 0f, 0.215f, 5, Palette.FlameBodyA, Quaternion.Euler(0, 20f, 0), topCol: Palette.FlameBodyB, ramp: true);
            mb.emission = 0.4f; // spec 0.5; 0.4 keeps the gold core from tonemapping to pale lemon (tester #63)
            mb.Prism(p + new Vector3(0, y0, 0), 0.07f, 0f, 0.10f, 5, Palette.FlameCoreA, Quaternion.Euler(0, 50f, 0), topCol: Palette.FlameCoreB, ramp: true);
            mb.emission = 0f; mb.flameHeight = 0f;
        }

        public static void Log(MeshBuilder mb, Vector3 centre, float r, float len, float yaw, Color col)
        {
            var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90, 0, 0);
            mb.Prism(centre - rot * Vector3.up * (len / 2f), r, r, len, 6, col, rot, true, true, Palette.WoodLight);
        }

        /// <summary>#677 (the user, 2026-11-14): a fallen branch lying under a wild tree near the Keeper's tree, the deadfall the people
        /// gather by hand. Four shapes (<paramref name="variant"/> 0..3: a limb with side twigs, a fork, a bent limb with a dry leaf
        /// tuft, a little heap of twigs), each one <paramref name="mirror"/>ed to the other side for more variety, sized by
        /// <paramref name="len"/> and laid along <paramref name="yaw"/> (degrees). <paramref name="p"/> is the ground point at its middle.</summary>
        public static void FallenBranch(MeshBuilder mb, Vector3 p, float len, float yaw, int variant, bool mirror, float dryness)
        {
            float side = mirror ? -1f : 1f;
            var bark = Color.Lerp(Palette.Bark, new Color(0.56f, 0.52f, 0.47f), Mathf.Clamp01(dryness)); // weathered: browner to greyer
            var light = Color.Lerp(bark, Palette.WoodLight, 0.45f);
            var yawQ = Quaternion.Euler(0f, yaw, 0f);
            // a limb lying flat from a (local x across, z along) point, turned by a (local) angle, thickness r0 -> r1
            void Limb(float x, float z, float ang, float l, float r0, float r1, Color col)
            {
                var start = p + yawQ * new Vector3(x * side, 0f, z);
                var rot = yawQ * Quaternion.Euler(0f, ang * side, 0f) * Quaternion.Euler(90f, 0f, 0f);
                mb.Prism(start + Vector3.up * (r0 * 0.7f), r0, r1, l, 5, col, rot, true, true, light);
            }
            float h = len * 0.5f, r = Mathf.Max(0.006f, len * 0.08f);
            switch (variant & 3)
            {
                case 0: // a straight limb, two twigs off one side, a stub off the other
                    Limb(0f, -h, 0f, len, r, r * 0.55f, bark);
                    Limb(0f, -h * 0.15f, 38f, len * 0.34f, r * 0.45f, r * 0.2f, bark);
                    Limb(0f, h * 0.45f, 30f, len * 0.24f, r * 0.35f, r * 0.15f, bark);
                    Limb(0f, -h * 0.55f, -55f, len * 0.12f, r * 0.5f, r * 0.4f, light);
                    break;
                case 1: // a fork: the limb splits two thirds along
                    Limb(0f, -h, 0f, len * 0.6f, r, r * 0.7f, bark);
                    Limb(0f, -h + len * 0.58f, 24f, len * 0.46f, r * 0.68f, r * 0.3f, bark);
                    Limb(0f, -h + len * 0.58f, -20f, len * 0.4f, r * 0.62f, r * 0.25f, bark);
                    break;
                case 2: // a bent limb in two pieces, a tuft of dry leaves still on its end
                    Limb(0f, -h, 0f, len * 0.55f, r, r * 0.8f, bark);
                    Limb(0f, -h + len * 0.53f, 28f, len * 0.5f, r * 0.8f, r * 0.4f, bark);
                    {
                        var tip = p + yawQ * new Vector3(side * len * 0.24f, 0f, -h + len * 0.98f);
                        mb.Ico(tip + Vector3.up * (r * 1.4f), len * 0.11f, new Vector3(1.2f, 0.55f, 1f), Color.Lerp(new Color(0.62f, 0.5f, 0.28f), new Color(0.47f, 0.52f, 0.3f), 1f - dryness), 0.25f);
                    }
                    break;
                default: // a small heap of thin twigs, crossed
                    for (int i = 0; i < 4; i++)
                    {
                        float a = -35f + i * 24f + (i % 2) * 9f;
                        float l = len * (0.55f + 0.12f * (i % 3));
                        Limb((i - 1.5f) * r * 1.6f, -l * 0.5f, a, l, r * 0.55f, r * 0.3f, i % 2 == 0 ? bark : light);
                    }
                    break;
            }
        }

        public static void Woodpile(MeshBuilder mb, Vector3 p, float yaw)
        {
            var r = Quaternion.Euler(0, yaw, 0);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4 - row; i++)
                {
                    var c = p + r * new Vector3((i - (3 - row) / 2f) * 0.055f, 0.028f + row * 0.048f, 0);
                    Log(mb, c, 0.026f, 0.26f, yaw, i % 2 == 0 ? Palette.Bark : Palette.WoodLight);
                }
        }

        public static void DryingRack(MeshBuilder mb, Vector3 p)
        {
            // #332: the same A-frame rack as the camp's hide frame, two pelts, bar along world x
            var saved = mb.M;
            mb.M = saved * Matrix4x4.TRS(p, Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            HideRack(mb, 2, 0, 7);
            mb.M = saved;
        }

        /// <summary>The hide outline (#332): a pelt with four legs and a neck, as (across -1..1, down 0..1).</summary>
        internal static readonly Vector2[] HideOutline =
        {
            new(-0.5f, 0f), new(0.5f, 0f), new(0.95f, 0.12f), new(0.7f, 0.30f), new(0.8f, 0.58f), new(1f, 0.84f), new(0.55f, 0.80f),
            new(0.28f, 1f), new(-0.28f, 1f), new(-0.55f, 0.80f), new(-1f, 0.84f), new(-0.8f, 0.58f), new(-0.7f, 0.30f), new(-0.95f, 0.12f),
        };

        public const float RackHeight = 0.22f, RackLeanDeg = -12f;
        /// <summary>How far the rack reaches from its centre line across the bar (poles, leaning frames, folded pile), for clearances.</summary>
        public const float RackHalfDepth = 0.2f;
        /// <summary>Hides stretched on the frame at most (the rest lie folded at its foot).</summary>
        public const int RackMaxOnFrame = 2;
        const float FrameW = 0.17f, FrameL = 0.19f, FrameGap = 0.02f;

        /// <summary>Half the rack's length along the bar for this many hides on it.</summary>
        public static float RackHalfLength(int onFrame) => onFrame >= 2 ? 0.22f : 0.13f;

        /// <summary>A hide drying rack (#332), in the builder's local space with the bar along z and the origin on the ground at its centre:
        /// an A-frame of two crossed poles at each end and a ridge pole; from the ridge hangs a square frame of poles leaning back off +x for each
        /// of up to <see cref="RackMaxOnFrame"/> hides, a big pelt stretched in it and laced to the poles all round; the hides beyond those lie
        /// as <paramref name="pile"/> folded slabs at the foot on the -x side.</summary>
        public static void HideRack(MeshBuilder mb, int hides, int pile, int seed)
        {
            float savedJitter = mb.jitter, savedSway = mb.sway;
            mb.jitter = 0f; mb.sway = 0f;
            var wood = new Color(0.40f, 0.28f, 0.16f);
            var woodDark = new Color(0.28f, 0.19f, 0.11f);
            var cord = new Color(0.93f, 0.86f, 0.68f);
            float h = RackHeight;
            int on = Mathf.Min(hides, RackMaxOnFrame);
            float halfLen = RackHalfLength(on);
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * halfLen;
                for (int k = 0; k < 2; k++)
                {
                    float side = k == 0 ? -1f : 1f;
                    Pole(mb, new Vector3(side * 0.07f, -0.005f, z), new Vector3(-side * 0.035f, h + 0.045f, z), 0.016f, k == 0 ? wood : woodDark);
                }
                mb.Box(new Vector3(0f, h - 0.03f, z), new Vector3(0.026f, 0.012f, 0.018f), cord); // the lashing where they cross
            }
            mb.Box(new Vector3(0f, h, 0f), new Vector3(0.020f, 0.020f, halfLen * 2f + 0.07f), wood); // the ridge pole in the forks
            var lean = Quaternion.Euler(0f, 0f, RackLeanDeg);
            var down = lean * Vector3.down;
            var normal = lean * Vector3.right;
            for (int i = 0; i < on; i++)
            {
                uint r = (uint)((i + 1) * 2654435761u + (uint)seed * 97u);
                float tone = ((r >> 8) & 255) / 255f;
                var skin = Color.Lerp(new Color(0.60f, 0.34f, 0.15f), new Color(0.68f, 0.40f, 0.19f), tone);
                float z = (i - (on - 1) * 0.5f) * (FrameW + 0.02f);
                var top = new Vector3(0.016f, h - 0.012f, z);
                StretchFrame(mb, top, down, normal, wood, woodDark);
                HidePelt(mb, top + down * (FrameL * 0.5f), Vector3.forward * 0.062f, down * 0.15f, normal, skin, cord);
            }
            for (int i = 0; i < pile; i++) // the folded hides at the foot, as they come off dry
            {
                float sgn = i % 2 == 0 ? 1f : -1f;
                var skin = Color.Lerp(new Color(0.55f, 0.31f, 0.14f), new Color(0.72f, 0.44f, 0.21f), i % 2 == 0 ? 0.9f : 0.1f);
                var at = new Vector3(-0.135f + 0.008f * sgn, 0.009f + i * 0.018f, 0.012f * sgn);
                var rot = Quaternion.Euler(0f, (11f + 9f * i) * sgn, 0f);
                float k = 1f - i * 0.1f;
                mb.Box(at, new Vector3(0.095f * k, 0.017f, 0.08f * k), skin, rot);
                mb.Box(at, new Vector3(0.099f * k, 0.007f, 0.084f * k), new Color(0.2f, 0.11f, 0.05f), rot); // the dark rim underneath each
            }
            mb.jitter = savedJitter; mb.sway = savedSway;
        }

        /// <summary>The square of poles a hide is stretched in, hanging from <paramref name="top"/> (its top edge's middle) along <paramref name="down"/>.</summary>
        static void StretchFrame(MeshBuilder mb, Vector3 top, Vector3 down, Vector3 normal, Color wood, Color woodDark)
        {
            var z = Vector3.forward;
            var tl = top - z * (FrameW * 0.5f); var tr = top + z * (FrameW * 0.5f);
            var bl = tl + down * FrameL; var br = tr + down * FrameL;
            Pole(mb, tl, tr, 0.012f, woodDark); Pole(mb, bl, br, 0.012f, woodDark);
            Pole(mb, tl, bl, 0.012f, wood); Pole(mb, tr, br, 0.012f, wood);
        }

        static void Pole(MeshBuilder mb, Vector3 a, Vector3 b, float thick, Color col)
        {
            var dir = b - a;
            if (dir.sqrMagnitude < 1e-10f) return;
            mb.Box((a + b) * 0.5f, new Vector3(thick, dir.magnitude, thick), col, Quaternion.FromToRotation(Vector3.up, dir.normalized));
        }

        /// <summary>One pelt centred on <paramref name="centre"/>: <paramref name="halfAcross"/> is half its width along the bar, <paramref name="downFull"/>
        /// its full length. Dark rim, paler skin inside it (paler flesh side behind), and cream lacing from every point of the outline out to the frame.</summary>
        static void HidePelt(MeshBuilder mb, Vector3 centre, Vector3 halfAcross, Vector3 downFull, Vector3 normal, Color skin, Color cord)
        {
            var rim = Color.Lerp(skin, new Color(0.16f, 0.08f, 0.04f), 0.65f);
            var inner = Color.Lerp(skin, new Color(0.86f, 0.62f, 0.38f), 0.35f);
            var back = Color.Lerp(skin, new Color(0.95f, 0.88f, 0.72f), 0.4f);
            Vector3 P(Vector2 q, float scale, float off) =>
                centre + halfAcross * (q.x * scale) + downFull * ((q.y - 0.5f) * scale) + normal * off;
            void Fan(float scale, float off, Color col)
            {
                var c = P(new Vector2(0f, 0.5f), scale, off);
                for (int i = 0; i < HideOutline.Length; i++)
                {
                    var a = P(HideOutline[i], scale, off); var b = P(HideOutline[(i + 1) % HideOutline.Length], scale, off);
                    mb.Tri(c, a, b, col); mb.Tri(c, b, a, col); // both faces
                }
            }
            Fan(1f, 0f, rim);
            Fan(0.78f, -0.0025f, inner);
            Fan(0.78f, 0.0025f, back);
            // lacing out to the nearest side of the frame
            float fx = FrameW * 0.5f - 0.006f, fy = FrameL * 0.5f - 0.004f;
            float ax = halfAcross.magnitude, ay = downFull.magnitude;
            var dn = downFull.normalized; var ac = halfAcross.normalized;
            for (int i = 0; i < HideOutline.Length; i++)
            {
                var v = P(HideOutline[i], 1f, 0.002f);
                float u = HideOutline[i].x * ax, w = (HideOutline[i].y - 0.5f) * ay; // across, down from the centre
                float dx = fx - Mathf.Abs(u), dy = fy - Mathf.Abs(w);
                Vector3 end = dx < dy ? centre + ac * (Mathf.Sign(u) * fx) + dn * w : centre + ac * u + dn * (Mathf.Sign(w) * fy);
                end += normal * 0.002f;
                Pole(mb, v, end, 0.0045f, cord);
            }
        }

        /// <summary>A hide lean-to, open side facing local -z.</summary>
        public static void LeanTo(MeshBuilder mb)
        {
            mb.Box(new Vector3(0, 0.2f, 0.05f), new Vector3(0.55f, 0.02f, 0.46f), Palette.Hide, Quaternion.Euler(-48f, 0, 0), true);
            foreach (int s in new[] { -1, 1 }) mb.Box(new Vector3(s * 0.25f, 0.17f, -0.11f), new Vector3(0.025f, 0.34f, 0.025f), Palette.Bark);
            mb.Box(new Vector3(0, 0.34f, -0.11f), new Vector3(0.6f, 0.025f, 0.025f), Palette.Bark);
            mb.Box(new Vector3(0, 0.012f, 0.08f), new Vector3(0.4f, 0.02f, 0.26f), Palette.Canvas);
        }

        public static void Bush(MeshBuilder mb, Vector3 g, float r, bool berries, LandColors look = null)
        {
            mb.sway = 0.3f;
            mb.Ico(g + Vector3.up * r * 0.5f, r, new Vector3(1.2f, 0.8f, 1.1f), (look ?? LandColors.River).leafB, 0.25f);
            mb.sway = 0f;
            if (berries)
                for (int k = 0; k < 4; k++)
                    mb.Ico(g + new Vector3(mb.Range(-r, r) * 0.7f, r * mb.Range(0.6f, 1.1f), mb.Range(-r, r) * 0.7f), 0.016f, Vector3.one, Palette.Ember, 0.1f);
        }

        // ---------------- village ----------------
        public static void Well(MeshBuilder mb, Vector3 p, bool roofed)
        {
            mb.Prism(p, 0.13f, 0.13f, 0.12f, 9, Palette.Stone, topCol: Palette.RockDark);
            mb.Prism(p + Vector3.up * 0.121f, 0.09f, 0.09f, 0.001f, 9, Palette.WaterDeep);
            if (!roofed) return;
            foreach (int s in new[] { -1, 1 }) mb.Box(p + new Vector3(s * 0.11f, 0.2f, 0), new Vector3(0.025f, 0.28f, 0.025f), Palette.Timber);
            mb.Box(p + new Vector3(0, 0.32f, 0), new Vector3(0.26f, 0.02f, 0.02f), Palette.Timber);
            mb.Prism(p + new Vector3(0.0f, 0.2f, 0), 0.02f, 0.02f, 0.05f, 6, Palette.WoodLight); // bucket
            foreach (int s in new[] { -1, 1 })
                mb.Box(p + new Vector3(0, 0.37f, s * 0.07f), new Vector3(0.3f, 0.02f, 0.17f), Palette.Thatch, Quaternion.Euler(s * 35f, 0, 0), true);
        }

        public static void Bench(MeshBuilder mb, Vector3 p)
        {
            mb.Box(p + new Vector3(0, 0.05f, 0), new Vector3(0.24f, 0.018f, 0.06f), Palette.WoodLight);
            foreach (int s in new[] { -1, 1 }) mb.Box(p + new Vector3(s * 0.09f, 0.022f, 0), new Vector3(0.02f, 0.045f, 0.05f), Palette.Timber);
        }

        /// <summary>#861 (owner 2026-12-02): the church square's furniture, standing on the paving (<see cref="Paving.Top"/>): a stone-footed bench
        /// with a back (its seat at <see cref="PropGeo.BenchTop"/> over the stones, the sitters' height), a small broadleaf in a ring of stones, a
        /// lamp post (<see cref="Lantern"/>), a low stone planter with flowers. The front (a bench's sitters' side) is local −z.</summary>
        public static void SquareFurniture(MeshBuilder mb, AquariumCiv.Sim.Settle.SquareThing kind, int seed)
        {
            var b = new Vector3(0f, Paving.Top, 0f);
            switch (kind)
            {
                case AquariumCiv.Sim.Settle.SquareThing.Bench:
                {
                    float top = PropGeo.BenchTop, hl = ChurchSquareDress.BenchHalf;
                    mb.Box(b + new Vector3(0f, top - 0.008f, 0f), new Vector3(hl * 2f, 0.016f, 0.062f), Palette.WoodLight);
                    foreach (int s in new[] { -1, 1 })
                    {
                        mb.Box(b + new Vector3(s * (hl - 0.03f), (top - 0.016f) * 0.5f, 0.002f), new Vector3(0.034f, top - 0.016f, 0.056f), Palette.Stone, null, true);
                        mb.Box(b + new Vector3(s * (hl - 0.03f), top + 0.024f, 0.027f), new Vector3(0.014f, 0.05f, 0.012f), Palette.Timber);
                    }
                    mb.Box(b + new Vector3(0f, top + 0.04f, 0.029f), new Vector3(hl * 2f - 0.01f, 0.024f, 0.01f), Palette.WoodLight, Quaternion.Euler(-8f, 0f, 0f));
                    break;
                }
                case AquariumCiv.Sim.Settle.SquareThing.Tree:
                {
                    float r = ChurchSquareDress.TreeRing;
                    for (int k = 0; k < 9; k++)
                    {
                        float a = k * Mathf.PI * 2f / 9f;
                        mb.Box(b + new Vector3(Mathf.Cos(a) * (r - 0.012f), 0.012f, Mathf.Sin(a) * (r - 0.012f)), new Vector3(0.03f, 0.026f, 0.022f), // dress 2: the ring's outside on its footprint (it hung over the kerb)
                            Color.Lerp(Palette.Stone, Palette.RockLight, Land.Hash3(seed, k, 8616) * 0.5f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), true);
                    }
                    mb.Prism(b, r * 0.72f, r * 0.72f, 0.02f, 9, Palette.SoilDark);
                    Tree(mb, b + Vector3.up * 0.02f, 0.5f, false);
                    break;
                }
                case AquariumCiv.Sim.Settle.SquareThing.Planter:
                {
                    float h = ChurchSquareDress.PlanterHalf;
                    mb.Box(b + new Vector3(0f, 0.022f, 0f), new Vector3(h * 2f, 0.044f, h * 2f), Palette.Stone, null, true);
                    mb.Box(b + new Vector3(0f, 0.045f, 0f), new Vector3(h * 2f - 0.012f, 0.004f, h * 2f - 0.012f), Palette.SoilDark);
                    mb.sway = 0.4f;
                    for (int k = 0; k < 7; k++)
                    {
                        float x = (Land.Hash3(seed, k, 8617) - 0.5f) * (h * 1.4f), z = (Land.Hash3(seed, k, 8618) - 0.5f) * (h * 1.4f);
                        mb.Ico(b + new Vector3(x, 0.056f, z), 0.011f, Vector3.one, Palette.LeafB, 0.15f);
                        mb.Ico(b + new Vector3(x, 0.066f, z), 0.006f, Vector3.one, Palette.Flowers[(k + seed) & 3], 0.05f);
                    }
                    mb.sway = 0f;
                    break;
                }
                default:
                    Lantern(mb, b, Phase(seed));
                    break;
            }
        }

        /// <summary>A lantern on a post: dark iron cage round a lamp that lights at night (flickering on, NightLamps).</summary>
        public static void Lantern(MeshBuilder mb, Vector3 p, float lampPhase)
        {
            // #526: shorter (0.24 u, was 0.32) so it reads as a lamp post by a door, not a pole; a bigger lamp head under a cap, so it is a lantern by day too.
            mb.Box(p + new Vector3(0, 0.12f, 0), new Vector3(0.025f, 0.24f, 0.025f), Palette.Timber);
            mb.Box(p + new Vector3(0.03f, 0.235f, 0), new Vector3(0.07f, 0.015f, 0.015f), Palette.Timber);
            var lp = p + new Vector3(0.065f, 0.165f, 0);
            mb.Box(lp + new Vector3(0, 0.065f, 0), new Vector3(0.07f, 0.012f, 0.07f), Palette.Iron);   // cap
            mb.Box(lp + new Vector3(0, 0.077f, 0), new Vector3(0.04f, 0.012f, 0.04f), Palette.Iron);
            mb.emission = 0.3f;
            mb.lamp = lampPhase;
            mb.Box(lp + new Vector3(0, 0.02f, 0), new Vector3(0.055f, 0.07f, 0.055f), Palette.Lamp);  // the lamp head
            mb.lamp = -1f;
            mb.emission = 0f;
            mb.Box(lp + new Vector3(0, -0.02f, 0), new Vector3(0.062f, 0.01f, 0.062f), Palette.Iron);
        }

        /// <summary>A fence along a polyline in lot-local (or world) space, posts every ~0.2 u.</summary>
        public static void Fence(MeshBuilder mb, Ground ground, Vector3[] pts)
        {
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                var a = pts[i]; var b = pts[i + 1];
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.2f));
                for (int k = 0; k <= n; k++)
                {
                    var p = Vector3.Lerp(a, b, k / (float)n);
                    var gp = ground(p);
                    mb.Box(gp + Vector3.up * 0.07f, new Vector3(0.025f, 0.15f, 0.025f), Palette.Timber, Quaternion.Euler(0, mb.Range(-8f, 8f), mb.Range(-4f, 4f)));
                    if (k == n) continue;
                    var gq = ground(Vector3.Lerp(a, b, (k + 1) / (float)n));
                    var dir = gq - gp;
                    if (dir.sqrMagnitude < 1e-6f) continue;
                    var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    foreach (float y in new[] { 0.06f, 0.11f })
                        mb.Box((gp + gq) / 2f + Vector3.up * y, new Vector3(0.014f, 0.016f, dir.magnitude), Palette.WoodLight, rot);
                }
            }
        }

        /// <summary>One crop plant at a ground point (wheat ear or green shoot), swaying in the wind.</summary>
        public static void Crop(MeshBuilder mb, Vector3 p, Color col)
        {
            mb.sway = 0.7f;
            mb.Prism(p, 0.022f, 0f, mb.Range(0.09f, 0.13f), 4, col, Quaternion.Euler(0, mb.Range(0, 90f), 0));
            mb.sway = 0f;
        }

        public static void Granary(MeshBuilder mb, Vector3 at)
        {
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                mb.Box(at + new Vector3(x * 0.09f, 0.06f, z * 0.09f), new Vector3(0.03f, 0.12f, 0.03f), Palette.Bark);
            mb.Box(at + new Vector3(0, 0.17f, 0), new Vector3(0.24f, 0.1f, 0.24f), Palette.WoodLight);
            mb.Prism(at + new Vector3(0, 0.22f, 0), 0.2f, 0f, 0.16f, 6, Palette.Thatch);
        }

        public static void Crates(MeshBuilder mb, Vector3 p)
        {
            mb.Box(p + new Vector3(0, 0.035f, 0), new Vector3(0.07f, 0.07f, 0.07f), Palette.WoodLight, Quaternion.Euler(0, 15, 0));
            mb.Box(p + new Vector3(0.08f, 0.03f, 0.02f), new Vector3(0.06f, 0.06f, 0.06f), Palette.Hide, Quaternion.Euler(0, -10, 0));
            mb.Prism(p + new Vector3(0.03f, 0.0f, 0.08f), 0.035f, 0.03f, 0.06f, 7, Palette.Bark, topCol: Palette.Wheat);
        }

        public static void Stall(MeshBuilder mb, Vector3 p, float yaw, Color canopy)
        {
            var keep = mb.M;
            mb.M = keep * Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            mb.Box(new Vector3(0, 0.07f, 0), new Vector3(0.2f, 0.03f, 0.11f), Palette.WoodLight);
            foreach (int s in new[] { -1, 1 }) mb.Box(new Vector3(s * 0.09f, 0.1f, 0.04f), new Vector3(0.016f, 0.2f, 0.016f), Palette.Timber);
            mb.Box(new Vector3(0, 0.2f, 0.0f), new Vector3(0.24f, 0.012f, 0.16f), canopy, Quaternion.Euler(-14, 0, 0), true);
            mb.Ico(new Vector3(-0.04f, 0.1f, -0.01f), 0.022f, Vector3.one, Palette.Flowers[1], 0.1f);
            mb.Ico(new Vector3(0.04f, 0.1f, 0.0f), 0.022f, Vector3.one, Palette.Ember, 0.1f);
            mb.M = keep;
        }

        /// <summary>An open-sided shed: posts and a pitched roof (lumber mill, market hall, dyer's shed).</summary>
        public static void Shed(MeshBuilder mb, Vector3 at, float w, float d, float h, Color roof, Color post)
        {
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (0, 1) })
                mb.Box(at + new Vector3(x * (w / 2f - 0.02f), h / 2f, z * (d / 2f - 0.02f)), new Vector3(0.03f, h, 0.03f), post);
            float half = d / 2f + 0.05f, rh = 0.12f;
            float slope = Mathf.Sqrt(half * half + rh * rh), ang = Mathf.Atan2(rh, half) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
                mb.Box(at + new Vector3(0, h + rh / 2f, s * half / 2f), new Vector3(w + 0.1f, 0.03f, slope), roof, Quaternion.Euler(s * ang, 0, 0), true);
        }

        /// <summary>#202: the live box turns its sails by itself (<see cref="WindView"/>), so its chunks leave them out. Set round a chunk build only: everyone else (the
        /// shelf, the kit shots) gets the whole mill.</summary>
        [System.ThreadStatic] public static bool LiveSails;
        /// <summary>Where the sails hang on each mill, from its foot (the mill's own axes).</summary>
        public static readonly Vector3 WindmillHub = new(0f, 0.54f, -0.13f), TowerHub = new(0f, 0.69f, -0.15f);

        public static void Windmill(MeshBuilder mb, Vector3 at, float yaw, Color body, bool stone, float lampPhase, bool sails = true)
        {
            float h = 0.56f;
            mb.Prism(at, 0.13f, 0.085f, h, 8, body, topCol: body);
            mb.Prism(at + Vector3.up * h, 0.105f, 0.0f, 0.14f, 8, stone ? Palette.Slate : Palette.Thatch);
            mb.Box(at + new Vector3(0, 0.08f, -0.125f), new Vector3(0.07f, 0.13f, 0.02f), Palette.Door);
            mb.Window(at + new Vector3(0, 0.34f, -0.1f), new Vector3(0.045f, 0.05f, 0.02f), lampPhase, stone ? Palette.WindowGlass : Palette.ShutterHole); // #896
            var hub = at + new Vector3(0, h - 0.02f, -0.13f);
            mb.Box(hub, new Vector3(0.04f, 0.04f, 0.05f), Palette.Timber);
            if (sails) WindmillSails(mb, hub, yaw * 0.13f);
        }

        /// <summary>The post mill's four sails about <paramref name="hub"/>.</summary>
        public static void WindmillSails(MeshBuilder mb, Vector3 hub, float turn)
        {
            for (int k = 0; k < 4; k++)
            {
                var r = Quaternion.Euler(0, 0, 45f + k * 90f + turn);
                mb.Box(hub + r * new Vector3(0, 0.2f, 0) - new Vector3(0, 0, 0.02f), new Vector3(0.016f, 0.4f, 0.01f), Palette.Timber, r);
                mb.Box(hub + r * new Vector3(0.035f, 0.23f, 0) - new Vector3(0, 0, 0.024f), new Vector3(0.06f, 0.3f, 0.005f), Palette.Canvas, r);
            }
        }

        public static void MarketHall(MeshBuilder mb, Vector3 at, float w, float d, bool town, float lampPhase)
        {
            if (town)
            {
                mb.Box(at + new Vector3(0, 0.02f, 0), new Vector3(w, 0.04f, d), Palette.Stone);
                foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (0, 1) })
                    mb.Box(at + new Vector3(x * (w / 2f - 0.03f), 0.12f, z * (d / 2f - 0.03f)), new Vector3(0.05f, 0.2f, 0.05f), Palette.Stone);
                House(mb, at + new Vector3(0, 0.12f, 0), w - 0.02f, d - 0.02f, 0.18f, 0.2f, Palette.PlasterWarm, Palette.Terracotta, false, true, 1, lampPhase, glass: town);
            }
            else Shed(mb, at, w - 0.06f, d - 0.06f, 0.22f, Palette.Terracotta, Palette.Timber);
            Crates(mb, at + new Vector3(-w * 0.2f, 0, -d * 0.1f));
        }

        public static void Church(MeshBuilder mb, Vector3 at, float w, float d, float lampPhase)
        {
            float nw = w * 0.8f, nd = d * 0.72f;
            var nave = at + new Vector3(0, 0, d * 0.12f);
            mb.Box(nave + new Vector3(0, 0.03f, 0), new Vector3(nw + 0.04f, 0.06f, nd + 0.04f), Palette.RockDark);
            mb.Box(nave + new Vector3(0, 0.06f + 0.16f, 0), new Vector3(nw, 0.32f, nd), Palette.Stone);
            float rh = 0.2f, half = nw / 2f + 0.05f;
            float slope = Mathf.Sqrt(half * half + rh * rh), ang = Mathf.Atan2(rh, half) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
                mb.Box(nave + new Vector3(s * half / 2f, 0.38f + rh / 2f, 0), new Vector3(slope, 0.032f, nd + 0.08f), Palette.Slate, Quaternion.Euler(0, 0, -s * ang), true);
            foreach (int s in new[] { -1, 1 })
            {
                float z = nave.z + s * nd / 2f;
                var a = new Vector3(nave.x - nw / 2f, at.y + 0.38f, z); var b = new Vector3(nave.x, at.y + 0.38f + rh * (nw / 2f) / half, z); var c = new Vector3(nave.x + nw / 2f, at.y + 0.38f, z);
                if (s < 0) mb.Tri(a, b, c, Palette.Stone); else mb.Tri(c, b, a, Palette.Stone);
            }
            for (int k = -1; k <= 1; k++)
                foreach (int s in new[] { -1, 1 })
                    mb.Window(nave + new Vector3(s * (nw / 2f + 0.006f), 0.26f, k * nd * 0.28f), new Vector3(0.012f, 0.1f, 0.045f), lampPhase, Palette.WindowGlass); // #896
            var tower = at + new Vector3(0, 0, -d / 2f + 0.12f);
            mb.Box(tower + new Vector3(0, 0.33f, 0), new Vector3(0.2f, 0.66f, 0.2f), Palette.Stone);
            mb.Prism(tower + new Vector3(0, 0.66f, 0), 0.15f, 0f, 0.3f, 4, Palette.Slate, Quaternion.Euler(0, 45, 0));
            mb.Box(tower + new Vector3(0, 0.1f, -0.106f), new Vector3(0.08f, 0.16f, 0.012f), Palette.Door);
            mb.Box(tower + new Vector3(0, 0.5f, -0.106f), new Vector3(0.05f, 0.08f, 0.012f), Palette.RockDark);
        }

        public static void StandingStones(MeshBuilder mb, Vector3 at)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                mb.Box(at + new Vector3(Mathf.Cos(a) * 0.17f, 0.08f, Mathf.Sin(a) * 0.17f), new Vector3(0.05f, mb.Range(0.13f, 0.2f), 0.035f), i % 2 == 0 ? Palette.Rock : Palette.RockLight, Quaternion.Euler(mb.Range(-6, 6), -a * Mathf.Rad2Deg, 0));
            }
        }

        public static void Watermill(MeshBuilder mb, Vector3 at, float w, float d, float lampPhase)
        {
            House(mb, at + new Vector3(0, 0, -0.03f), w * 0.78f, d * 0.6f, 0.28f, 0.2f, Palette.Stone, Palette.Slate, true, false, 1, lampPhase, glass: false); // the village's (the town's is TownWatermill)
            var axle = at + new Vector3(w * 0.12f, 0.12f, d / 2f + 0.03f);
            var rot = Quaternion.Euler(0, 0, 90);
            mb.Prism(axle - new Vector3(0.04f, 0, 0), 0.17f, 0.17f, 0.08f, 10, Palette.Timber, rot, true, true, Palette.WoodLight);
            for (int k = 0; k < 8; k++)
            {
                var r = Quaternion.Euler(k * 45f, 0, 0);
                mb.Box(axle + r * new Vector3(0, 0.17f, 0), new Vector3(0.1f, 0.012f, 0.05f), Palette.WoodLight, r);
            }
        }

        public static void Smithy(MeshBuilder mb, Vector3 at, float w, float d, float lampPhase, bool glass = false)
        {
            House(mb, at + new Vector3(0, 0, 0.04f), w * 0.8f, d * 0.55f, 0.24f, 0.18f, Palette.Stone, Palette.Slate, false, false, 1, lampPhase, glass);
            var ch = at + new Vector3(w * 0.28f, 0, 0.1f);
            mb.Box(ch + new Vector3(0, 0.3f, 0), new Vector3(0.09f, 0.6f, 0.09f), Palette.RockDark);
            mb.emission = 1f;
            mb.Box(ch + new Vector3(0, 0.08f, -0.05f), new Vector3(0.06f, 0.05f, 0.012f), Palette.Fire);
            mb.emission = 0f;
            var f = at + new Vector3(-w * 0.15f, 0, -d * 0.36f);
            mb.Box(f + new Vector3(0, 0.03f, 0), new Vector3(0.05f, 0.06f, 0.05f), Palette.Bark);
            mb.Box(f + new Vector3(0, 0.07f, 0), new Vector3(0.09f, 0.025f, 0.04f), Palette.RockDark);
            mb.Prism(f + new Vector3(0.12f, 0, 0.0f), 0.035f, 0.032f, 0.07f, 8, Palette.Bark, topCol: Palette.WaterDeep);
        }

        public static void Dyer(MeshBuilder mb, Vector3 at, float w, float d)
        {
            Shed(mb, at + new Vector3(0, 0, d * 0.18f), w * 0.7f, d * 0.45f, 0.2f, Palette.Thatch, Palette.Timber);
            Color[] dyes = { Palette.Tunics[0], Palette.Tunics[1], Palette.Tunics[2] };
            for (int k = 0; k < 3; k++)
                mb.Prism(at + new Vector3(-w * 0.28f + k * 0.11f, 0, -d * 0.22f), 0.045f, 0.045f, 0.06f, 8, Palette.Bark, topCol: dyes[k]);
            var p = at + new Vector3(w * 0.18f, 0, -d * 0.18f);
            foreach (int s in new[] { -1, 1 }) mb.Box(p + new Vector3(s * 0.12f, 0.11f, 0), new Vector3(0.016f, 0.22f, 0.016f), Palette.Timber);
            mb.sway = 0.35f;
            for (int k = 0; k < 3; k++)
                mb.Box(p + new Vector3(-0.07f + k * 0.07f, 0.15f, 0), new Vector3(0.055f, 0.12f, 0.006f), dyes[(k + 1) % 3]);
            mb.sway = 0f;
        }

        /// <summary>
        /// #860: the village lumber mill, design B (the owner's pick): a sawyers' yard on a trodden dirt patch. A plank shed at the back left
        /// (open front, board walls, thatch, fresh boards drying inside, a crosscut saw on the gable), an angled sawpit at the front with a
        /// half-sawn log on its bearers and the long pit saw standing in the cut, a log pile on the right with its pale ends to the camera, a
        /// plank stack at the back right and a chopping stump with an axe. Drawn in the design's own units (a 0.6 x 0.5 yard, lot-local:
        /// +x right, -z the front) and scaled evenly to fit the lot (about 1,500 triangles).
        /// </summary>
        /// <summary>#860: the middle of design B's sawpit on a lot of w x d (the mill's (-0.07, -0.12) at its scale).</summary>
        public static Vector3 PitSpot(float w, float d) { float k = Mathf.Min(w / 0.6f, d / 0.5f); return new Vector3(-0.07f * k, 0f, -0.12f * k); }

        /// <summary>#860 (the owner picked design B, 2026-12-01): the village's sawyers' yard. <paramref name="pit"/> false: the town's saw frame
        /// stands where the hand sawpit was (the caller draws it at <see cref="PitSpot"/>).</summary>
        public static void Lumbermill(MeshBuilder mb, Vector3 at, float w, float d, bool pit = true)
        {
            var saved = mb.M;
            var yard = saved * Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * Mathf.Min(w / 0.6f, d / 0.5f));
            mb.M = yard;
            var boardDark = Color.Lerp(Palette.WoodLight, Palette.Timber, 0.35f); // the darker boards of the walls
            var plank = Color.Lerp(Palette.Sand, Palette.WoodLight, 0.15f);       // fresh boards, a shade under Sand
            // a round log from a to b; its far end (b) is the light cut end, the near end takes the side colour
            void Round(Vector3 a, Vector3 b, float r, int n, Color side, Color cut)
            {
                var dir = b - a;
                mb.Prism(a, r, r, dir.magnitude, n, side, Quaternion.FromToRotation(Vector3.up, dir.normalized), true, true, cut, mb.Range(0f, 1f));
            }
            // a flat patch on the ground (x, z outline), fanned from its middle
            void Patch(float y, Color col, params Vector2[] pts)
            {
                var c = Vector2.zero; float area = 0f;
                for (int i = 0; i < pts.Length; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Length]; c += p; area += p.x * q.y - q.x * p.y; }
                c /= pts.Length;
                for (int i = 0; i < pts.Length; i++)
                {
                    var p = pts[i]; var q = pts[(i + 1) % pts.Length];
                    if (area < 0f) (p, q) = (q, p);
                    mb.Tri(new Vector3(c.x, y, c.y), new Vector3(q.x, y, q.y), new Vector3(p.x, y, p.y), col);
                }
            }

            // the work yard: a trodden dirt patch over the lot
            {
                var pts = new Vector2[14];
                for (int i = 0; i < 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 2f, rr = 1f + 0.05f * Mathf.Sin(i * 2.3f) + 0.03f * Mathf.Cos(i * 5.1f);
                    pts[i] = new Vector2(Mathf.Cos(a) * 0.31f * rr, Mathf.Sin(a) * 0.26f * rr);
                }
                Patch(0.004f, Palette.Path, pts);
            }

            // ---- the plank shed (back left): open front, board back wall and left wall, thatch roof
            {
                const float sx = -0.115f, sz = 0.125f, sw = 0.31f, sd = 0.19f, sh = 0.2f;
                float x0 = sx - sw / 2f, x1 = sx + sw / 2f, z0 = sz - sd / 2f, z1 = sz + sd / 2f;
                foreach (float px in new[] { x0, sx, x1 })
                    foreach (float pz in new[] { z0, z1 })
                    {
                        mb.Box(new Vector3(px, 0.012f, pz), new Vector3(0.05f, 0.024f, 0.05f), Palette.Stone);
                        mb.Box(new Vector3(px, sh / 2f + 0.012f, pz), new Vector3(0.034f, sh, 0.034f), Palette.Timber);
                    }
                foreach (float pz in new[] { z0, z1 }) mb.Box(new Vector3(sx, sh + 0.027f, pz), new Vector3(sw + 0.04f, 0.03f, 0.036f), Palette.Timber); // wall plates
                foreach (float px in new[] { x0, x1 }) mb.Box(new Vector3(px, sh + 0.027f, sz), new Vector3(0.036f, 0.03f, sd + 0.04f), Palette.Timber); // tie beams
                for (int i = 0; i < 9; i++) // the back wall: upright boards in two tones
                    mb.Box(new Vector3(x0 + 0.02f + (i + 0.5f) * (sw - 0.04f) / 9f, 0.012f + sh / 2f, z1 + 0.004f), new Vector3((sw - 0.04f) / 9f - 0.004f, sh, 0.014f), i % 2 == 0 ? Palette.WoodLight : boardDark);
                for (int i = 0; i < 6; i++) // the left wall
                    mb.Box(new Vector3(x0 - 0.004f, 0.012f + sh / 2f, z0 + 0.02f + (i + 0.5f) * (sd - 0.04f) / 6f), new Vector3(0.014f, sh, (sd - 0.04f) / 6f - 0.004f), i % 2 == 1 ? Palette.WoodLight : boardDark);
                // the roof: a thatch gable along x with a ridge beam, boarded gable ends
                float top = sh + 0.042f, rise = 0.12f, ohx = 0.045f, half = sd / 2f + 0.055f;
                float slope = Mathf.Sqrt(half * half + rise * rise), ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                    mb.Box(new Vector3(sx, top + rise / 2f - 0.004f, sz + s * half / 2f), new Vector3(sw + 2f * ohx, 0.04f, slope), Palette.Thatch, Quaternion.Euler(s * ang, 0, 0), true);
                mb.Box(new Vector3(sx, top + rise + 0.012f, sz), new Vector3(sw + 2f * ohx + 0.01f, 0.03f, 0.045f), Palette.Timber);
                foreach (float gx in new[] { x0 - 0.002f, x1 + 0.002f })
                {
                    var a = new Vector3(gx, top, z0); var b = new Vector3(gx, top + rise * (sd / 2f) / half, sz); var c = new Vector3(gx, top, z1);
                    mb.Tri(a, b, c, Palette.WoodLight); mb.Tri(c, b, a, Palette.WoodLight);
                }
                // inside: fresh boards drying on bearers, their ends to the front
                for (int i = 0; i < 3; i++) mb.Box(new Vector3(sx - 0.08f + i * 0.08f, 0.03f, sz + 0.01f), new Vector3(0.05f, 0.016f, sd - 0.05f), Palette.Timber);
                for (int layer = 0; layer < 4; layer++)
                    for (int j = 0; j < 4; j++)
                        mb.Box(new Vector3(sx - 0.105f + j * 0.07f + (layer % 2 == 1 ? 0.01f : 0f), 0.046f + layer * 0.02f, sz + 0.01f), new Vector3(0.06f, 0.014f, sd - 0.06f), (j + layer) % 2 == 1 ? plank : Palette.Sand);
                // a two-man crosscut saw hanging on the left wall, outside
                mb.Box(new Vector3(x0 - 0.016f, 0.13f, sz), new Vector3(0.006f, 0.028f, 0.17f), Palette.RockLight);
                foreach (int s in new[] { -1, 1 }) mb.Box(new Vector3(x0 - 0.018f, 0.13f, sz + s * 0.095f), new Vector3(0.01f, 0.05f, 0.014f), Palette.Timber);
            }

            // ---- the sawpit (front), turned so the saw comes forward and its tiller reads as a T: a timber-lined pit, two bearers,
            // a log half sawn into three boards, the long pit saw upright in the cut, sawdust in the pit and heaped at its lip
            if (pit)
            {
                const float pw = 0.32f, pd = 0.11f, lr = 0.04f, ly = 0.089f, cut = 0.075f, bl = 0.1f;
                mb.M = yard * Matrix4x4.TRS(new Vector3(-0.07f, 0f, -0.12f), Quaternion.Euler(0f, 28f, 0f), Vector3.one);
                Patch(0.006f, Palette.SoilDark, new Vector2(-pw / 2f, -pd / 2f), new Vector2(pw / 2f, -pd / 2f), new Vector2(pw / 2f, pd / 2f), new Vector2(-pw / 2f, pd / 2f));
                foreach (int s in new[] { -1, 1 })
                {
                    mb.Box(new Vector3(0f, 0.012f, s * (pd / 2f + 0.013f)), new Vector3(pw + 0.052f, 0.024f, 0.026f), Palette.Timber);
                    mb.Box(new Vector3(s * (pw / 2f + 0.013f), 0.012f, 0f), new Vector3(0.026f, 0.024f, pd), Palette.Timber);
                }
                Patch(0.009f, Palette.Straw, new Vector2(-0.07f, -0.03f), new Vector2(0.11f, -0.035f), new Vector2(0.12f, 0.03f), new Vector2(-0.05f, 0.035f));
                foreach (float bx in new[] { -0.1f, 0.11f }) mb.Box(new Vector3(bx, 0.036f, 0f), new Vector3(0.034f, 0.026f, pd + 0.07f), Palette.WoodLight);
                Round(new Vector3(cut, ly, 0f), new Vector3(-0.175f, ly, 0f), lr, 8, Palette.Bark, Palette.Sand); // the round end, bark on
                for (int k = 0; k < 3; k++) // the sawn end: three boards with a kerf between them, pale sawn ends
                {
                    float off = (k - 1) * 0.026f, th = (k == 1 ? 0.026f : 0.024f) - 0.004f, hgt = k == 1 ? 0.06f : 0.048f;
                    mb.Box(new Vector3(cut + 0.004f + bl / 2f, ly - 0.002f, off), new Vector3(bl, hgt, th), k == 1 ? Palette.Sand : Palette.Bark);
                    mb.Box(new Vector3(cut + 0.005f + bl, ly - 0.002f, off), new Vector3(0.003f, hgt, th), Palette.Sand);
                }
                mb.Box(new Vector3(cut + 0.002f, 0.2f, 0f), new Vector3(0.008f, 0.34f, 0.008f), Palette.Timber);     // the saw's back rib
                mb.Box(new Vector3(cut + 0.024f, 0.2f, 0f), new Vector3(0.04f, 0.32f, 0.006f), Palette.RockLight);  // its blade
                mb.Box(new Vector3(cut + 0.002f, 0.376f, 0f), new Vector3(0.036f, 0.036f, 0.16f), Palette.WoodLight); // the top sawyer's tiller: thick and light, so it reads as the T's bar, not a loose plank
                mb.Box(new Vector3(cut + 0.002f, 0.026f, 0f), new Vector3(0.02f, 0.016f, 0.09f), Palette.Timber);    // the box handle down in the pit
                mb.Prism(new Vector3(cut, 0f, -0.078f), 0.05f, 0.012f, 0.022f, 8, Palette.Straw);                     // sawdust heaped at the lip
                Patch(0.006f, Palette.Straw, new Vector2(cut - 0.08f, -0.06f), new Vector2(cut + 0.05f, -0.11f), new Vector2(cut + 0.1f, -0.07f), new Vector2(cut + 0.02f, -0.04f));
                mb.M = yard;
            }

            // ---- the log pile (right): 4-3-2 logs along z between stakes, their pale cut ends to the front
            {
                const float lx = 0.195f, lz = -0.085f, r = 0.027f;
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 4 - row; i++)
                    {
                        float x = lx + (i - (3 - row) / 2f) * 2f * r * 1.02f, y = r + row * r * 1.72f;
                        float len = 0.19f + mb.Range(-0.02f, 0.02f), z = lz + mb.Range(-0.01f, 0.01f);
                        Round(new Vector3(x, y, z + len / 2f), new Vector3(x, y, z - len / 2f), r * mb.Range(0.95f, 1.05f), 7, Palette.Bark, Palette.Sand);
                    }
                foreach (int s in new[] { -1, 1 })
                    foreach (float z in new[] { lz - 0.06f, lz + 0.06f })
                        mb.Box(new Vector3(lx + s * (4f * r + 0.012f), 0.065f, z), new Vector3(0.018f, 0.13f, 0.018f), Palette.Timber, Quaternion.Euler(0f, 0f, s * 6f));
            }

            // ---- the plank stack (back right): six layers of light boards on dark stickers
            for (int layer = 0; layer < 6; layer++)
            {
                const float ax = 0.195f, az = 0.15f;
                float y = 0.012f + layer * 0.024f;
                foreach (int s in new[] { -1, 1 }) mb.Box(new Vector3(ax + s * 0.05f, y, az), new Vector3(0.02f, 0.012f, 0.12f), Palette.Timber);
                for (int j = 0; j < 3; j++)
                    mb.Box(new Vector3(ax + (layer % 2 == 1 ? 0.008f : -0.006f), y + 0.012f, az - 0.038f + j * 0.038f), new Vector3(0.17f, 0.012f, 0.034f), (j + layer) % 2 == 1 ? plank : Palette.Sand);
            }

            // ---- the chopping stump with an axe in it, an offcut lying at its side (the design's loose chips are left out: the front was busy)
            {
                const float tx = -0.245f, tz = -0.16f;
                mb.Prism(new Vector3(tx, 0f, tz), 0.034f, 0.034f, 0.05f, 7, Palette.Bark, topCol: Palette.WoodLight);
                mb.Box(new Vector3(tx + 0.004f, 0.08f, tz), new Vector3(0.008f, 0.07f, 0.008f), Palette.Timber, Quaternion.Euler(0f, 0f, -25f));
                mb.Box(new Vector3(tx - 0.006f, 0.054f, tz), new Vector3(0.026f, 0.02f, 0.006f), Palette.Iron, Quaternion.Euler(0f, 0f, -25f));
                Round(new Vector3(tx - 0.05f, 0.016f, tz + 0.03f), new Vector3(tx - 0.05f, 0.016f, tz - 0.03f), 0.016f, 7, Palette.Bark, Palette.WoodLight);
            }
            mb.M = saved;
        }

        // ---------------- nature ----------------
        /// <summary>A tree of the layout, in the box's colours (#115).</summary>
        public static void Tree(MeshBuilder mb, Vector3 g, TreeData t, LandColors c)
        {
            switch (t.shape)
            {
                case TreeShape.Palm: Palm(mb, g, t.scale, c); break;
                case TreeShape.Cactus: Cactus(mb, g, t.scale, c); break;
                case TreeShape.Conifer: Conifer(mb, g, t.scale, c); break;
                default: Tree(mb, g, t.scale, t.pine, c); break;
            }
        }

        public static void Tree(MeshBuilder mb, Vector3 g, float s, bool pine, LandColors look = null)
        {
            look ??= LandColors.River;
            g -= Vector3.up * 0.02f;
            mb.Prism(g, 0.045f * s, 0.032f * s, 0.3f * s, 6, look.bark);
            mb.sway = 1f;
            if (pine)
            {
                for (int i = 0; i < 3; i++)
                    mb.Prism(g + Vector3.up * (0.2f + i * 0.17f) * s, (0.24f - i * 0.06f) * s, 0f, 0.3f * s, 7, look.pine, Quaternion.Euler(0, i * 20f, 0), false, true);
            }
            else
            {
                var col = mb.Range(0, 3) switch { 0 => look.leafA, 1 => look.leafB, _ => look.leafC };
                mb.Ico(g + Vector3.up * 0.42f * s, 0.2f * s, new Vector3(1.1f, 0.95f, 1.1f), col, 0.18f, look.leafB);
                mb.Ico(g + new Vector3(0.1f, 0.55f, 0.04f) * s, 0.14f * s, Vector3.one, col, 0.18f);
                mb.Ico(g + new Vector3(-0.09f, 0.5f, -0.06f) * s, 0.13f * s, Vector3.one, Color.Lerp(col, look.leafC, 0.4f), 0.18f);
            }
            mb.sway = 0f;
        }

        /// <summary>A date palm (#115): a thin trunk that leans as it climbs, and a crown of drooping fronds.</summary>
        public static void Palm(MeshBuilder mb, Vector3 g, float s, LandColors look)
        {
            g -= Vector3.up * 0.02f;
            float lean = mb.Range(0f, Mathf.PI * 2f);
            var bend = new Vector3(Mathf.Cos(lean), 0f, Mathf.Sin(lean));
            var p = g;
            const int Segs = 4;
            for (int i = 0; i < Segs; i++)
            {
                float t = (i + 1f) / Segs;
                var next = g + Vector3.up * (0.66f * s * t) + bend * (0.13f * s * t * t);
                var d = next - p;
                mb.Prism(p, Mathf.Lerp(0.042f, 0.024f, i / (float)Segs) * s, Mathf.Lerp(0.042f, 0.024f, t) * s, d.magnitude, 5, Color.Lerp(look.bark, look.sand, (i & 1) * 0.15f), Quaternion.FromToRotation(Vector3.up, d.normalized));
                p = next;
            }
            mb.sway = 1f;
            const int Fronds = 7;
            float turn = mb.Range(0f, 6.28f);
            for (int f = 0; f < Fronds; f++)
            {
                float a = turn + f * Mathf.PI * 2f / Fronds + mb.Range(-0.2f, 0.2f);
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-o.z, 0f, o.x);
                float len = mb.Range(0.3f, 0.38f) * s, wid = 0.055f * s;
                var col = f % 3 == 0 ? look.leafA : f % 3 == 1 ? look.leafB : look.leafC;
                // Up and out, then down: three joints, both faces.
                Vector3 p0 = p, p1 = p + o * len * 0.4f + Vector3.up * len * 0.2f, p2 = p + o * len * 0.8f + Vector3.up * len * 0.08f, p3 = p + o * len * 1.08f - Vector3.up * len * 0.26f;
                FrondPart(mb, p0, p1, side, wid * 0.35f, wid, col);
                FrondPart(mb, p1, p2, side, wid, wid * 0.8f, col);
                mb.Tri(p2 - side * wid * 0.8f, p2 + side * wid * 0.8f, p3, col);
                mb.Tri(p2 + side * wid * 0.8f, p2 - side * wid * 0.8f, p3, col);
            }
            mb.sway = 0f;
        }

        static void FrondPart(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 side, float wa, float wb, Color col)
        {
            mb.Quad(a - side * wa, a + side * wa, b + side * wb, b - side * wb, col);
            mb.Quad(b - side * wb, b + side * wb, a + side * wa, a - side * wa, col);
        }

        /// <summary>A saguaro (#115): a ribbed column and one or two raised arms.</summary>
        public static void Cactus(MeshBuilder mb, Vector3 g, float s, LandColors look)
        {
            g -= Vector3.up * 0.02f;
            float h = 0.42f * s * mb.Range(0.85f, 1.15f), r = 0.042f * s;
            var col = look.pine;
            var light = Color.Lerp(look.pine, look.leafC, 0.35f);
            mb.Prism(g, r, r * 0.92f, h, 7, col, topCol: light);
            mb.Ico(g + Vector3.up * h, r * 0.92f, Vector3.one, light, 0.04f);
            float yaw = mb.Range(0f, 360f);
            int arms = mb.Range(1, 3);
            for (int a = 0; a < arms; a++)
            {
                var o = Quaternion.Euler(0f, yaw + a * 180f, 0f) * Vector3.right;
                float y = h * (a == 0 ? 0.5f : 0.62f), reach = r * 2.6f, up = h * mb.Range(0.22f, 0.34f), ar = r * 0.66f;
                var at = g + Vector3.up * y;
                mb.Prism(at, ar, ar, reach, 6, col, Quaternion.FromToRotation(Vector3.up, o));
                mb.Ico(at + o * reach, ar, Vector3.one, col, 0.03f);
                mb.Prism(at + o * reach, ar, ar * 0.9f, up, 6, col, topCol: light);
                mb.Ico(at + o * reach + Vector3.up * up, ar * 0.9f, Vector3.one, light, 0.03f);
            }
        }

        /// <summary>A high fir (#115): taller and narrower than the valley's pine, four tiers, snow on the tips above the snow line.</summary>
        public static void Conifer(MeshBuilder mb, Vector3 g, float s, LandColors look)
        {
            g -= Vector3.up * 0.02f;
            mb.Prism(g, 0.036f * s, 0.028f * s, 0.2f * s, 6, look.bark);
            mb.sway = 1f;
            float snow = look.look.SnowAmount(g.y + 0.2f);
            for (int i = 0; i < 4; i++)
            {
                var tier = Color.Lerp(look.pine, look.leafB, i * 0.1f);
                mb.Prism(g + Vector3.up * (0.14f + i * 0.16f) * s, (0.19f - i * 0.036f) * s, 0f, 0.3f * s, 7, tier, Quaternion.Euler(0, i * 26f, 0), false, true, snow > 0f ? Color.Lerp(tier, look.snow, 0.8f * snow) : tier);
            }
            mb.sway = 0f;
        }

        public static void Rock(MeshBuilder mb, Vector3 g, float r, bool light, LandColors look = null)
        {
            look ??= LandColors.River;
            mb.Ico(g + Vector3.up * r * 0.2f, r, new Vector3(1.2f, 0.6f, 1f), light ? look.rockLight : look.rock, 0.22f, look.rockDark);
        }

        /// <summary>A boulder of the setting's rock (#115): bigger and rougher than the scatter, settled into the ground.</summary>
        public static void Boulder(MeshBuilder mb, Vector3 g, BoulderData b, LandColors look)
        {
            var col = b.shade == 1 ? look.rockDark : b.shade == 2 ? look.rockLight : look.rock;
            mb.Ico(g + Vector3.up * b.radius * 0.28f, b.radius, new Vector3(1.15f, 0.8f, 1f), col, 0.3f, look.rockDark);
            if (b.radius > 0.13f) mb.Ico(g + new Vector3(b.radius * 0.9f, b.radius * 0.05f, b.radius * 0.5f), b.radius * 0.5f, new Vector3(1f, 0.7f, 1f), Color.Lerp(col, look.rockDark, 0.4f), 0.3f, look.rockDark);
        }

        /// <summary>#657 (playtest: the grass looked like it floats): how far a tuft's base sinks into the ground, so it never starts above
        /// the low-poly triangle under it (the ground point is the smooth height, the drawn face can sit a little lower).</summary>
        public const float TuftSink = 0.012f;
        /// <summary>#657: the base's colour as a share of the blade's (a contact shade), and its sway weight (still).</summary>
        public const float TuftBaseShade = 0.55f, TuftBaseSway = 0.012f;

        public static void GrassTuft(MeshBuilder mb, Vector3 g, float h, Color col, bool tall = false)
        {
            g.y -= TuftSink; h += TuftSink; // the same height above the ground as before, the base below it
            float tip = tall ? GrassHide.TallSway : 1f; // the tall-grass marker: the hunt's hide-near safety net reads it
            // #657: the base corners are darker (they meet the ground, not a bright edge against it) and keep still in the wind; only the tip
            // sways (a base weight just over 0.01, so the season look still treats the blade as foliage)
            var baseCol = new Color(col.r * TuftBaseShade, col.g * TuftBaseShade, col.b * TuftBaseShade, col.a);
            for (int b = 0; b < 3; b++)
            {
                float a = b * 2.1f + mb.Range(0f, 1f);
                var lean = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * h * 0.35f;
                var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.012f;
                var top = g + lean + Vector3.up * h;
                mb.TriCorners(g - side, top, g + side, baseCol, col, baseCol, TuftBaseSway, tip, TuftBaseSway);
                mb.TriCorners(g + side, top, g - side, baseCol, col, baseCol, TuftBaseSway, tip, TuftBaseSway);
            }
            mb.sway = 0f;
        }

        public static void Reed(MeshBuilder mb, Vector3 g, Color col)
        {
            mb.sway = 0.8f + GrassHide.TallSway - 1f;
            mb.Prism(g, 0.012f, 0f, mb.Range(0.14f, 0.24f), 3, col, Quaternion.Euler(mb.Range(-8f, 8f), 0, mb.Range(-8f, 8f)));
            mb.sway = 0f;
        }
    }
}
