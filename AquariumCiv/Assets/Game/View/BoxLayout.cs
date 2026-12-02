using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>What a placed piece is. The view dresses each kind per era (a camp's Home is a tent, a village's a hut or
    /// a house, a town's a jettied house). Kinds are looks, not sim roles: the sim-to-view mapping is <see cref="SimLayout"/>.</summary>
    public enum PieceKind
    {
        Home, Fire, Well, Woodpile, DryingRack, LeanTo, Bench, Lantern, Granary, Crates, LogSeat, Stall,
        Windmill, Lumbermill, Market, Tavern, Church, StandingStones, Watermill, Smithy, Dyer,
        // #33: the rest of the sim's lot kinds and the Keeper's shapings (town ones stay placeholders until M6).
        Shop, Workshop, Guildhall, Barn, Gathering, Orchard, Herd, Jetty, Quarry, Kiln, Outcrop,
        /// <summary>The town's bakery (#112): chimney, loaf sign. Appended last (saved as an int).</summary>
        Bakery,
        /// <summary>#431 (B18): the village's duck pen and fish pond (PiecesPens.cs; variant 1 = not built up yet: the stakes only, the hole
        /// only, until the build scene plays). Appended last (saved as an int).</summary>
        DuckPen, FishPond,
        /// <summary>#432 (B19): the weir on the canal's mouth (PiecesWeir.cs; variant 0 built, 1 or 2 = not built yet: the stakes in a bundle on
        /// the bank at local +x or -x, until the build scene plays). Appended last (saved as an int).</summary>
        Weir,
    }

    public enum RoofStyle { Auto, Thatch, Terracotta, Slate }
    public enum PathTier { Trail, Path, Road }
    public enum CropKind { Wheat, Sprout, Fallow, Gathering, Pasture }
    /// <summary>Dirt: the camp's trodden circle. Green, Cobble: the village green, the town square. Yard: a family's
    /// shared yard (trodden grass). Meadow: commons kept open. Flowers: a dye meadow in bloom. Meadow and Flowers leave
    /// room for grass and flowers.</summary>
    public enum ClearingKind { Dirt, Green, Cobble, Yard, Meadow, Flowers }

    /// <summary>
    /// A piece on a lot: centre (x, z) on the ground, yaw in degrees (local -z = the front, the door side, faces the
    /// path), lot size w × d in box units. <see cref="seed"/> keeps a piece's random details stable across rebuilds (use
    /// the building id).
    /// </summary>
    [Serializable]
    public class PieceData
    {
        public PieceKind kind;
        public float x, z, yaw, w = 0.5f, d = 0.45f;
        public Era era = Era.Village;
        public RoofStyle roof = RoofStyle.Auto;
        /// <summary>Homes: 1 or 2 (town houses). 0 = pick from the era.</summary>
        public int storeys;
        public bool chimney;
        public int seed;
        /// <summary>A per-kind look switch (barn or shed; an outcrop's deposit: 0 stone, 1 clay, 2 ore; a timber yard).</summary>
        public int variant;
        /// <summary>0..1: how much of the piece is there (the time-lapse grows a new building in and shrinks a cleared one away, #78).</summary>
        public float grow = 1f;
        /// <summary>#632: drawn apart from its ground chunk while it grows (a tent being raised): <see cref="grow"/> scales its own
        /// object, so a raising step rebuilds no chunk. The chunk takes it back (one rebuild) when it stops being live.</summary>
        [NonSerialized] public bool live;

        public Vector2 Pos => new(x, z);
    }

    /// <summary>A field as a ground polygon (counter- or clockwise), crop rows running along <see cref="rowYaw"/>.</summary>
    [Serializable]
    public class FieldData
    {
        public Vector2[] polygon;
        public CropKind crop = CropKind.Wheat;
        public float rowYaw;
        public bool fence = true;
        /// <summary>Index of the polygon edge left open as the gate (-1 = fully fenced).</summary>
        public int gateEdge = 0;
        public int seed;
    }

    /// <summary>A worn or laid path: a polyline painted into the ground; the tier sets its width and surface.</summary>
    [Serializable]
    public class PathData
    {
        public Vector2[] points;
        public PathTier tier = PathTier.Path;
        /// <summary>Laid with cobbles whatever its tier (#34; #90 spreads cobbles along the main path). A town road is
        /// always cobbled; this cobbles a trail or path too, at its own width.</summary>
        public bool cobbled;
    }

    /// <summary>#274: a bridge where a path crosses a canal: centre, the span's direction (unit, x/z), its length across the
    /// water and the deck's width. Planks in the camp and the village, stone from the town.</summary>
    [Serializable]
    public class BridgeData
    {
        public Vector2 centre;
        public Vector2 dir = Vector2.up;
        public float length = 0.34f, width = 0.12f;
        public Era era = Era.Village;
        public bool Stone => era == Era.Town;
    }

    /// <summary>An open patch of ground: the camp's trodden circle, a village green, a town square.</summary>
    [Serializable]
    public class ClearingData
    {
        public Vector2 centre;
        /// <summary>The circle's radius; for a rounded rectangle, the radius that holds it (its half diagonal).</summary>
        public float radius = 0.5f;
        public ClearingKind kind = ClearingKind.Dirt;
        /// <summary>#861: a rounded rectangle instead of the circle when both are over 0: half its width (along the lot's x) and half its
        /// depth, turned by <see cref="yaw"/> (degrees, as a lot's), its corners rounded by <see cref="corner"/>. 0 = the circle.</summary>
        public float halfW, halfD, yaw, corner;

        public bool Rect => halfW > 0f && halfD > 0f;

        /// <summary>#861 step 1: a star-shaped outline round <see cref="centre"/> instead (the grown town square): its radius at
        /// <c>outlineR.Length</c> even angles, the first along +x, turning toward +z (Sim.TownSquare.Outline). Null = the circle or rectangle.</summary>
        public float[] outlineR;
        public bool Outlined => outlineR != null && outlineR.Length >= 3;
        /// <summary>#861 step 1: the slab's height over the others (the plaza's cobbled middle over its earth floor).</summary>
        public float lift;
        /// <summary>#861 step 2a (decisions.md 2026-12-02): a lane joining two squares (Sim.SquareLanes): a long narrow slab whose stones are
        /// laid to fit its width and stop at the edges of the pavings in <see cref="under"/> (the squares it reaches in under and, past a bend,
        /// the lane's first leg), so the joins show one stone surface. It lies a hair under them (<see cref="lift"/> below 0).</summary>
        public bool lane;
        public List<ClearingData> under;
        /// <summary>#861 step 1: a disc the stones leave out (the statue on the town square stands on the bare base); radius 0 = none.</summary>
        public Vector2 hole;
        public float holeR;

        /// <summary>The outline's radius toward the angle <paramref name="a"/> (radians), between its two nearest samples.</summary>
        public float RadiusAt(float a)
        {
            int n = outlineR.Length;
            float t = a / (2f * Mathf.PI) * n;
            t -= Mathf.Floor(t / n) * n;
            int k = (int)t % n;
            return Mathf.Lerp(outlineR[k], outlineR[(k + 1) % n], t - Mathf.Floor(t));
        }

        /// <summary>Signed distance from <paramref name="p"/> to the clearing's edge: negative inside, 0 on the edge.</summary>
        public float Edge(Vector2 p)
        {
            float dx = p.x - centre.x, dz = p.y - centre.y;
            if (Outlined) return Mathf.Sqrt(dx * dx + dz * dz) - RadiusAt(Mathf.Atan2(dz, dx)); // radial, near enough to the true distance at the edge
            if (!Rect) return Mathf.Sqrt(dx * dx + dz * dz) - radius;
            float r = yaw * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            float lx = Mathf.Abs(dx * cs - dz * sn) - (halfW - corner), lz = Mathf.Abs(dx * sn + dz * cs) - (halfD - corner);
            float ox = Mathf.Max(lx, 0f), oz = Mathf.Max(lz, 0f);
            return Mathf.Sqrt(ox * ox + oz * oz) + Mathf.Min(Mathf.Max(lx, lz), 0f) - corner;
        }
    }

    [Serializable]
    public class TreeData
    {
        public Vector2 pos;
        public float scale = 1f;
        public bool pine;
        /// <summary>#115: Auto is the valley's broadleaf or pine (<see cref="pine"/>).</summary>
        public TreeShape shape;
    }

    public enum TreeShape { Auto, Palm, Cactus, Conifer }

    /// <summary>#115: a boulder of the setting's rock (shade 0 rock, 1 dark, 2 light).</summary>
    [Serializable]
    public class BoulderData
    {
        public Vector2 pos;
        public float radius = 0.1f;
        public int shade;
    }

    /// <summary>A peg doll to place (until the activity planner, #29/#30, moves them).</summary>
    [Serializable]
    public class VillagerData
    {
        public Vector2 pos;
        public float yaw;
        public bool kid;
        /// <summary>Camp people wear hide tones with one bright accent (headband or sash).</summary>
        public Era era = Era.Village;
        public int seed;
        /// <summary>-1 = none; otherwise an index into <see cref="Palette.Accents"/> (role accent or camp headband).</summary>
        public int accent = -1;
        public PropKind prop = PropKind.None;
        public PropSlot slot = PropSlot.Hand;
    }

    /// <summary>
    /// Everything the view draws inside the box, as plain data. <see cref="SimLayout"/> fills it from the live sim (#33);
    /// the demo layout (Demo/TemporaryDemoLayout.cs) is kept for tests. <see cref="BoxView.Rebuild"/> turns it into meshes.
    /// </summary>
    [Serializable]
    public class BoxLayout
    {
        public List<PieceData> pieces = new();
        public List<FieldData> fields = new();
        public List<PathData> paths = new();
        public List<ClearingData> clearings = new();
        /// <summary>#861: the rounded-rectangle clearings among <see cref="clearings"/>, each drawn as its own paving slab (BoxView, Paving).</summary>
        public List<ClearingData> pavings = new();
        public List<TreeData> trees = new();
        public List<BoulderData> boulders = new();
        public List<VillagerData> villagers = new();
        /// <summary>Dug channels: short polylines (cell centre to cell centre) carved into the ground as water strips.</summary>
        public List<Vector2[]> canals = new();
        /// <summary>#274: bridges where laid or worn paths cross the dug channels.</summary>
        public List<BridgeData> bridges = new();
        /// <summary>Scatter trees, bushes, rocks, grass and flowers into the free ground (away from pieces, fields, paths).</summary>
        public bool autoNature = true;
        /// <summary>With <see cref="autoNature"/>: also scatter trees. Off when the sim's forest gives the trees.</summary>
        public bool autoTrees = true;
        public float natureDensity = 1f;
        public bool reeds = true;
        /// <summary>P8: the living land (cover, the pond, the Keeper's tree). Off = the old static land.</summary>
        public EcoLayer eco = new();

        public void Clear()
        {
            pieces.Clear(); fields.Clear(); paths.Clear(); clearings.Clear(); pavings.Clear(); trees.Clear(); boulders.Clear(); villagers.Clear(); canals.Clear(); bridges.Clear();
            autoNature = true; autoTrees = true; eco.on = false;
        }

        // Builders, so callers can write layout.House(...).Fire(...) without object initialisers.
        public PieceData Add(PieceKind kind, float x, float z, float yaw = 0f, float w = 0.5f, float d = 0.45f, Era era = Era.Village, int seed = 0)
        {
            var p = new PieceData { kind = kind, x = x, z = z, yaw = yaw, w = w, d = d, era = era, seed = seed == 0 ? pieces.Count + 1 : seed };
            pieces.Add(p);
            return p;
        }

        public PieceData House(float x, float z, float yaw, float w, float d, Era era, RoofStyle roof = RoofStyle.Auto, int storeys = 0, bool chimney = false, int seed = 0)
        {
            var p = Add(PieceKind.Home, x, z, yaw, w, d, era, seed);
            p.roof = roof; p.storeys = storeys; p.chimney = chimney;
            return p;
        }

        public FieldData Field(Vector2[] polygon, CropKind crop, float rowYaw = 0f, bool fence = true, int gateEdge = 0)
        {
            var f = new FieldData { polygon = polygon, crop = crop, rowYaw = rowYaw, fence = fence, gateEdge = gateEdge, seed = fields.Count + 11 };
            fields.Add(f);
            return f;
        }

        public PathData Path(PathTier tier, params Vector2[] points)
        {
            var p = new PathData { points = points, tier = tier };
            paths.Add(p);
            return p;
        }

        /// <summary>A cobbled path (any tier): see <see cref="PathData.cobbled"/>.</summary>
        public PathData CobbledPath(PathTier tier, params Vector2[] points)
        {
            var p = Path(tier, points);
            p.cobbled = true;
            return p;
        }

        public ClearingData Clearing(Vector2 centre, float radius, ClearingKind kind)
        {
            var c = new ClearingData { centre = centre, radius = radius, kind = kind };
            clearings.Add(c);
            return c;
        }

        /// <summary>#861: a rounded-rectangle clearing (a paved square with straight edges): see <see cref="ClearingData.Rect"/>.</summary>
        public ClearingData RectClearing(Vector2 centre, float halfW, float halfD, float yaw, float corner, ClearingKind kind)
        {
            corner = Mathf.Clamp(corner, 0f, Mathf.Min(halfW, halfD));
            var c = new ClearingData { centre = centre, radius = Mathf.Sqrt(halfW * halfW + halfD * halfD), kind = kind, halfW = halfW, halfD = halfD, yaw = yaw, corner = corner };
            clearings.Add(c);
            pavings.Add(c);
            return c;
        }

        /// <summary>#861 step 1: a star-shaped paved clearing (the town square as one smooth outline): see <see cref="ClearingData.outlineR"/>.</summary>
        public ClearingData OutlineClearing(Vector2 centre, float[] radii, ClearingKind kind)
        {
            float max = 0f;
            foreach (float r in radii) max = Mathf.Max(max, r);
            var c = new ClearingData { centre = centre, radius = max, kind = kind, outlineR = (float[])radii.Clone() };
            clearings.Add(c);
            pavings.Add(c);
            return c;
        }

        public VillagerData Villager(Vector2 pos, float yaw, Era era, int seed, bool kid = false, int accent = -1, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand)
        {
            var v = new VillagerData { pos = pos, yaw = yaw, era = era, seed = seed, kid = kid, accent = accent, prop = prop, slot = slot };
            villagers.Add(v);
            return v;
        }
    }
}
