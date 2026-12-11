using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The mess on the land (#37, ported from the prototypes' MessView): up to <see cref="MaxWeeds"/> patches of weeds standing for the overgrowth (each worth
    /// 1/<see cref="MaxWeeds"/>). Built in the style kit's flat colours with <see cref="MeshBuilder"/>, drawn in the box's own
    /// material and children of the box (not of its generated root, so a rebuild does not lose them). The view follows the
    /// sim: a weed patch the sweepers trimmed, or a clean all, shrinks away; a new one pops in.
    /// (The trash heaps were removed in #313.) The pieces are inert until
    /// <see cref="CareView"/> picks one with the finger.
    /// </summary>
    public class MessProps : MonoBehaviour
    {
        /// <summary>#94: while set, the weeds grow in one overgrown patch round this point (box coordinates) instead of being scattered.</summary>
        public static Vector2? PatchCentre;
        public const float PatchRadius = 0.5f;
        public const int MaxWeeds = 8;
        public const float WeedUnit = 1f / MaxWeeds;
        const float LeaveSeconds = 0.4f, AppearSeconds = 0.35f, Gravity = 2.2f;
        /// <summary>The weed patches' size on the land (user 2026-10-30: bigger, clearly visible at default zoom; was 1.5).</summary>
        public const float WeedScale = 2.4f;

        /// <summary>What a piece is (#311): a weed patch (the overgrowth) or a tuft of weed round the Keeper's tree. (#685: the creeping vine is gone.)</summary>
        public enum Kind { Weed, TreeWeed }

        public class Piece
        {
            public bool weed;               // a weed patch or a tuft round the tree
            public Kind kind;
            public int key;                 // the weed patch's index; the tree tuft's index
            public Transform t;
            public Vector3 baseScale = Vector3.one;
            public float age, wobble, leaveT;
            public bool held, leaving;
            public Vector3 vel, spin;
            public float lift;
            public Vector3 Center => t.position + Vector3.up * 0.08f * t.lossyScale.y;
        }

        BoxView box;
        Transform holder;
        readonly Dictionary<int, Piece> weeds = new(), treeWeeds = new();
        readonly List<Piece> all = new(), leavers = new();
        readonly List<Mesh> meshes = new();
        readonly Vector2[] spots = new Vector2[MaxWeeds];
        readonly bool[] spotKnown = new bool[MaxWeeds];
        Transform spotsRoot;
        long spotsMonth = -1;
        bool first = true;

        public IReadOnlyList<Piece> AllPieces => all;
        public int WeedCount => weeds.Count;
        /// <summary>Choose every weed spot again (the patch moved).</summary>
        public void ResetSpots() { spotsRoot = null; for (int i = 0; i < MaxWeeds; i++) spotKnown[i] = false; }

        void Awake()
        {
            box = GetComponent<BoxView>();
            holder = new GameObject("CareProps") { hideFlags = HideFlags.DontSave }.transform;
            holder.SetParent(transform, false);
        }

        void OnDestroy()
        {
            foreach (var m in meshes) if (m != null) Destroy(m);
            if (holder != null) Destroy(holder.gameObject);
        }

        // ---------------- follow the sim ----------------
        public void Sync(SimCore sim, float dt)
        {
            if (box == null || sim == null) return;
            // weeds: a tossed patch leaves its index free for the next one; fewer wanted drops the highest index
            float og = sim.State.overgrowth;
            int want = og < 0.03f ? 0 : Mathf.Clamp(Mathf.CeilToInt(og * MaxWeeds - 1e-3f), 1, MaxWeeds);
            RefreshSpots(sim);
            while (weeds.Count > want)
            {
                int hi = -1;
                foreach (var k in weeds.Keys) hi = Mathf.Max(hi, k);
                Leave(weeds[hi], Vector3.zero); weeds.Remove(hi);
            }
            for (int i = 0; i < MaxWeeds && weeds.Count < want; i++) if (!weeds.ContainsKey(i)) AddWeed(i);
            SyncTreeWeeds(sim);
            if (builtLook != WeedLook) SwapWeedLooks();
            first = false;
            Animate(dt);
        }

        void RefreshSpots(SimCore sim)
        {
            var root = box.Root;
            // #523: looked at again every sim day (not only each month), so a patch on ground that just turned trodden is moved within a day
            long month = sim.State.month * 1000000L + (long)(sim.State.simHours / 24.0);
            if (root == spotsRoot && month == spotsMonth) return;
            bool rebuilt = root != spotsRoot;
            spotsRoot = root; spotsMonth = month; trodden = sim;
            if (root == null) return;
            for (int i = 0; i < MaxWeeds; i++)
            {
                if (spotKnown[i] && !rebuilt && box.FreeForProp(spots[i], 0.2f) && !Trodden(spots[i])) continue;
                spotKnown[i] = FindSpot(i, out spots[i]);
                if (weeds.TryGetValue(i, out var w) && spotKnown[i]) w.t.localPosition = Ground(spots[i]);
            }
        }

        SimCore trodden;
        /// <summary>#523: the fire's ring, the lots and the paths people walk stay clear of weeds (SimCore.IsTroddenGround).</summary>
        bool Trodden(Vector2 p) => trodden != null && trodden.IsTroddenGround(p.x, p.y);

        bool FindSpot(int i, out Vector2 spot)
        {
            for (int k = 0; k < 60; k++)
            {
                var p = PatchCentre.HasValue
                    ? PatchCentre.Value + new Vector2(Land.Hash3(i * 41 + k, 3, 17) * 2f - 1f, Land.Hash3(i * 53 + k, 9, 23) * 2f - 1f) * PatchRadius
                    : new Vector2((Land.Hash3(i * 41 + k, 3, 17) * 2f - 1f) * (Land.HX - 0.5f), Land.CZ + (Land.Hash3(i * 53 + k, 9, 23) * 2f - 1f) * (Land.HZ - 0.5f));
                if (!box.FreeForProp(p, 0.22f) || Trodden(p)) continue;
                bool clash = false;
                for (int j = 0; j < MaxWeeds; j++) if (j != i && spotKnown[j] && (spots[j] - p).sqrMagnitude < (PatchCentre.HasValue ? 0.26f : 0.38f) * (PatchCentre.HasValue ? 0.26f : 0.38f)) { clash = true; break; }
                if (!clash) { spot = p; return true; }
            }
            spot = default;
            return false;
        }

        Vector3 Ground(Vector2 p) => new(p.x, box.GroundHeight(p.x, p.y), p.y);

        void AddWeed(int i)
        {
            if (!spotKnown[i]) spotKnown[i] = FindSpot(i, out spots[i]);
            if (!spotKnown[i])
            {
                // #523: the fallback spot must be open ground too: search outward from (0, 1.6), else skip this patch
                var fb = new Vector2(0f, 1.6f); bool ok = false;
                for (int ring = 0; ring < 12 && !ok; ring++)
                    for (int a = 0; a < 12 && !ok; a++)
                    {
                        float ang = a * Mathf.PI / 6f, rr = ring * 0.15f;
                        var q = fb + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
                        if (box.FreeForProp(q, 0.22f) && !Trodden(q)) { spots[i] = q; ok = true; }
                    }
                if (!ok) return; // no open spot: no patch this sync (it is tried again next sync)
                spotKnown[i] = true;
            }
            var piece = MakePiece(true, i, $"Weeds{i}", WeedMesh(i));
            piece.t.localPosition = Ground(spots[i]);
            weeds[i] = piece;
        }

        // ---------------- #311: the weeds round the Keeper's tree ----------------
        public const int TreeTufts = AquariumCiv.Sim.Eco.EcoModel.TreeWeedSlots;
        const float TreeWeedScale = 1.7f, TreeWeedRing = 0.24f;

        void SyncTreeWeeds(SimCore sim)
        {
            int want = sim.EcologyOn ? sim.EcoTreeWeedPieces : 0;
            var tree = sim.EcoTree;
            while (treeWeeds.Count > want)
            {
                int hi = -1;
                foreach (var k in treeWeeds.Keys) hi = Mathf.Max(hi, k);
                Leave(treeWeeds[hi], Vector3.zero); treeWeeds.Remove(hi);
            }
            for (int i = 0; i < TreeTufts && treeWeeds.Count < want; i++)
            {
                if (treeWeeds.ContainsKey(i)) continue;
                var piece = MakePiece(true, i, $"TreeWeeds{i}", WeedMesh(i + 40), Kind.TreeWeed, TreeWeedScale);
                treeWeeds[i] = piece;
            }
            foreach (var kv in treeWeeds)
            {
                float a = kv.Key * 2.1f + 0.6f;
                var p = new Vector2(tree.x + Mathf.Cos(a) * TreeWeedRing, tree.z + Mathf.Sin(a) * TreeWeedRing);
                kv.Value.t.localPosition = Ground(p);
            }
        }

        Piece MakePiece(bool weed, int key, string name, Mesh mesh, Kind kind = Kind.Weed, float scale = WeedScale)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(holder, false);
            go.transform.localRotation = Quaternion.Euler(0f, Land.Hash3(key, weed ? 5 : 6, 2) * 360f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = box.SolidMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            meshes.Add(mesh);
            var p = new Piece { weed = weed, kind = kind, key = key, t = go.transform, baseScale = Vector3.one * scale, age = first ? AppearSeconds : 0f };
            go.transform.localScale = first ? p.baseScale : Vector3.zero;
            all.Add(p);
            return p;
        }

        // ---------------- looks ----------------
        // #559: weeds read as something to pull, not as a pretty bush: thin pointed blades and bent stalks in yellow-green and
        // straw, leaning every way, a few seed heads, dead brown at the base. No dome, no flowers (the garden's bushes have both).
        public const int WeedBlades = 34, WeedStalks = 3;
        /// <summary>The widest a weed blade is at its foot, in mesh units (a blade is a sliver; tests pin it).</summary>
        public const float WeedBladeHalfWidth = 0.009f;
        static readonly Color WeedFoot = new(0.36f, 0.27f, 0.16f), WeedDry = new(0.70f, 0.55f, 0.24f), WeedYellow = new(0.82f, 0.74f, 0.30f),
            WeedGreen = new(0.52f, 0.60f, 0.20f), WeedSeed = new(0.30f, 0.20f, 0.10f);

        /// <summary>A bent blade: a foot, a knee that leans out, a tip that droops further. Two thin triangles per segment (both faces).</summary>
        static void WeedBlade(MeshBuilder mb, Vector3 g, float h, float yaw, float lean, float halfW, Color mid)
        {
            var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side = new Vector3(-dir.z, 0f, dir.x) * halfW;
            var knee = g + dir * (h * lean * 0.35f) + Vector3.up * (h * 0.55f);
            var tip = g + dir * (h * lean) + Vector3.up * (h * 0.92f);
            var foot = new Color(WeedFoot.r, WeedFoot.g, WeedFoot.b);
            const float still = 0.012f;
            // lower half: a sliver from the brown foot to the knee
            mb.TriCorners(g - side, knee, g + side, foot, mid, foot, still, 0.5f, still);
            mb.TriCorners(g + side, knee, g - side, foot, mid, foot, still, 0.5f, still);
            // upper half: from the knee (narrower) to a sharp tip
            var ks = side * 0.55f;
            mb.TriCorners(knee - ks, tip, knee + ks, mid, mid, mid, 0.5f, 1f, 0.5f);
            mb.TriCorners(knee + ks, tip, knee - ks, mid, mid, mid, 0.5f, 1f, 0.5f);
        }

        /// <summary>The weed patch: a dead-brown scrap at the foot, <see cref="WeedBlades"/> thin blades leaning every way and
        /// <see cref="WeedStalks"/> bent stalks with a small dark seed head. Its tallest point stays about as high as before, so the tap area is unchanged.</summary>
        public static Mesh WeedMesh(int seed) => WeedLook switch { 1 => DandelionMesh(seed), 2 => ThistleMesh(seed), 3 => DockMesh(seed), _ => BladeWeedMesh(seed) };

        // ---------------- #968 options: weeds that read apart from the grass (the owner picks one; the others go) ----------------
        /// <summary>#968: which weed is drawn. 0 = the #559 blades (too like the grass, feedback#133), 1 = A dandelion rosette,
        /// 2 = B thistle, 3 = C dock. The debug panel steps through them.</summary>
        public static int WeedLook = 0;
        public static readonly string[] WeedLookNames = { "blades (#559)", "A dandelion", "B thistle", "C dock" };
        int builtLook;

        void SwapWeedLooks()
        {
            builtLook = WeedLook;
            foreach (var p in all)
            {
                if (!p.weed || p.t == null) continue;
                var mf = p.t.GetComponent<MeshFilter>(); if (mf == null) continue;
                var m = WeedMesh(p.kind == Kind.TreeWeed ? p.key + 40 : p.key);
                meshes.Add(m); mf.sharedMesh = m;
            }
        }

        /// <summary>Debug: the next #968 weed look, with enough overgrowth that a few patches stand.</summary>
        public static string DebugNextWeedLook()
        {
            WeedLook = (WeedLook + 1) % WeedLookNames.Length;
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim != null && sim.State.overgrowth < 0.5f) sim.State.overgrowth = 0.5f;
            return "weeds: " + WeedLookNames[WeedLook];
        }

        static readonly Color LeafDark = new(0.24f, 0.40f, 0.12f), LeafMid = new(0.33f, 0.50f, 0.16f), DandelionHead = new(0.98f, 0.80f, 0.12f),
            SeedClock = new(0.95f, 0.95f, 0.90f), ThistleGrey = new(0.46f, 0.56f, 0.44f), ThistleBulb = new(0.38f, 0.50f, 0.30f),
            ThistleTop = new(0.66f, 0.30f, 0.70f), DockLeaf = new(0.20f, 0.34f, 0.10f), DockRib = new(0.55f, 0.22f, 0.16f), DockSeed = new(0.56f, 0.26f, 0.12f);

        /// <summary>A broad leaf from <paramref name="g"/> along <paramref name="yaw"/>: lifted by <paramref name="lift"/> (0 flat,
        /// 1 straight up), <paramref name="teeth"/> notches a side (the dandelion's), both faces.</summary>
        static void BroadLeaf(MeshBuilder mb, Vector3 g, float yaw, float len, float halfW, float lift, int teeth, Color col, Color rib)
        {
            var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var along = (dir * Mathf.Cos(lift * 1.4f) + Vector3.up * Mathf.Sin(lift * 1.4f)).normalized;
            var side = new Vector3(-dir.z, 0f, dir.x);
            var tip = g + along * len + Vector3.down * (len * 0.12f * (1f - lift)); // the tip droops a little
            rib = Color.Lerp(col, rib, 0.3f); // the midrib only tints the middle of the leaf
            int n = Mathf.Max(2, teeth + 1);
            Vector3 lastL = g, lastR = g, lastM = g;
            for (int i = 1; i <= n; i++)
            {
                float f = i / (float)n, w = halfW * Mathf.Sin(Mathf.PI * Mathf.Min(f, 0.92f)) * (teeth > 0 && i % 2 == 1 ? 1.35f : 1f);
                var m = Vector3.Lerp(g, tip, f) + Vector3.up * (len * 0.06f * Mathf.Sin(Mathf.PI * f));
                var l = i == n ? tip : m - side * w; var r = i == n ? tip : m + side * w;
                mb.TriC(lastL, l, lastM, col, col, rib); mb.TriC(lastM, l, lastL, rib, col, col);
                mb.TriC(lastM, m, lastR, rib, rib, col); mb.TriC(lastR, m, lastM, col, rib, rib);
                mb.TriC(lastM, l, m, rib, col, rib); mb.TriC(m, l, lastM, rib, col, rib);
                mb.TriC(lastM, m, r, rib, rib, col); mb.TriC(r, m, lastM, col, rib, rib);
                mb.TriC(lastR, m, r, col, rib, col); mb.TriC(r, m, lastR, col, rib, col);
                lastL = l; lastR = r; lastM = m;
            }
        }

        /// <summary>A thin bent stem from <paramref name="g"/> to <paramref name="tip"/> (both faces), swaying.</summary>
        static void Stem(MeshBuilder mb, Vector3 g, Vector3 tip, float halfW, Color col)
        {
            var d = tip - g; var side = Vector3.Cross(d, Vector3.up).normalized * halfW;
            var knee = g + d * 0.5f + side * 2f;
            mb.sway = 0.35f;
            mb.Tri(g - side, knee, g + side, col); mb.Tri(g + side, knee, g - side, col);
            mb.Tri(knee - side, tip, knee + side, col); mb.Tri(knee + side, tip, knee - side, col);
            mb.sway = 0f;
        }

        /// <summary>#968 A: a dandelion rosette: 8 flat toothed leaves lying on the ground in a star, 2 yellow heads on stems and a
        /// white seed clock. Flat dark leaves and bright dots: nothing in the grass has either.</summary>
        static Mesh DandelionMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 17 + 5) { jitter = 0.04f };
            float turn = mb.Range(0f, 6.28f);
            for (int k = 0; k < 8; k++)
                BroadLeaf(mb, new Vector3(0f, 0.003f, 0f), turn + k * 0.785f + mb.Range(-0.2f, 0.2f), mb.Range(0.085f, 0.12f), 0.018f,
                    mb.Range(0.04f, 0.14f), 4, k % 2 == 0 ? LeafDark : LeafMid, LeafDark);
            for (int k = 0; k < 3; k++)
            {
                float a = turn + k * 2.1f + mb.Range(0f, 0.6f), r = mb.Range(0.005f, 0.025f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var tip = g + new Vector3(Mathf.Cos(a) * 0.015f, mb.Range(0.06f, 0.075f), Mathf.Sin(a) * 0.015f);
                Stem(mb, g, tip, 0.0025f, LeafMid);
                mb.sway = 0.35f;
                if (k < 2) mb.Prism(tip - Vector3.up * 0.006f, 0.014f, 0.011f, 0.009f, 7, DandelionHead); // a flat yellow head
                else mb.Prism(tip - Vector3.up * 0.012f, 0.012f, 0.012f, 0.022f, 6, SeedClock);           // the seed clock
                mb.sway = 0f;
            }
            return mb.ToMesh("CareWeeds");
        }

        /// <summary>#968 B: a thistle: 2-3 stiff upright stems in grey-green, spiky leaves sticking out sideways, a green bulb with a
        /// purple tuft on each. Upright and spiky: the grass bends, the thistle doesn't.</summary>
        static Mesh ThistleMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 19 + 7) { jitter = 0.03f };
            int stems = 2 + seed % 2;
            for (int k = 0; k < stems; k++)
            {
                float a = k / (float)stems * 6.28f + mb.Range(0f, 1f), r = k == 0 ? 0f : mb.Range(0.025f, 0.045f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = k == 0 ? mb.Range(0.075f, 0.085f) : mb.Range(0.05f, 0.065f);
                var tip = g + new Vector3(Mathf.Cos(a) * 0.006f, h, Mathf.Sin(a) * 0.006f);
                mb.Prism(g, 0.004f, 0.003f, h, 4, ThistleGrey);
                // spiky leaves: pointed slivers out to the sides, at 3 heights, turning round the stem
                for (int j = 0; j < 3; j++)
                {
                    float y = h * (0.2f + j * 0.22f), yaw = a + j * 2.3f + mb.Range(-0.3f, 0.3f);
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        var dir = new Vector3(Mathf.Cos(yaw + (sgn > 0 ? 0f : 3.14f)), 0.25f, Mathf.Sin(yaw + (sgn > 0 ? 0f : 3.14f))).normalized;
                        var b = g + Vector3.up * y; float len = mb.Range(0.03f, 0.045f) * (1f - j * 0.2f);
                        var side = Vector3.Cross(dir, Vector3.up).normalized * 0.008f;
                        var mid = b + dir * len * 0.5f;
                        var t = b + dir * len;
                        mb.Tri(b - side * 0.3f, mid + side, t, ThistleGrey); mb.Tri(t, mid + side, b - side * 0.3f, ThistleGrey);
                        mb.Tri(b + side * 0.3f, t, mid - side, ThistleGrey); mb.Tri(mid - side, t, b + side * 0.3f, ThistleGrey);
                        mb.Tri(mid + side, mid + side * 1.6f + dir * 0.006f, mid + dir * 0.008f, ThistleGrey); // a spine
                        mb.Tri(mid - side, mid + dir * 0.008f, mid - side * 1.6f + dir * 0.006f, ThistleGrey);
                    }
                }
                mb.sway = 0.2f;
                mb.Prism(tip - Vector3.up * 0.004f, 0.007f, 0.009f, 0.012f, 6, ThistleBulb);          // the bulb
                mb.Prism(tip + Vector3.up * 0.008f, 0.009f, 0.012f, 0.012f, 7, ThistleTop);          // the purple tuft
                mb.sway = 0f;
            }
            return mb.ToMesh("CareWeeds");
        }

        /// <summary>#968 C: a dock: 4-5 big oval leaves, very dark green with red stalks, tilted up from the ground, and one tall
        /// rust-brown seed spike. Big leaves and a rust spike: the grass is fine and light.</summary>
        static Mesh DockMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 23 + 11) { jitter = 0.03f };
            float turn = mb.Range(0f, 6.28f);
            int leaves = 4 + seed % 2;
            for (int k = 0; k < leaves; k++)
                BroadLeaf(mb, new Vector3(0f, 0.002f, 0f), turn + k * 6.28f / leaves + mb.Range(-0.25f, 0.25f), mb.Range(0.09f, 0.12f), 0.03f,
                    mb.Range(0.3f, 0.5f), 0, DockLeaf, DockRib);
            var g = new Vector3(mb.Range(-0.01f, 0.01f), 0f, mb.Range(-0.01f, 0.01f));
            var tip = g + new Vector3(0.008f, 0.085f, 0.004f);
            Stem(mb, g, tip, 0.003f, DockRib);
            mb.sway = 0.3f;
            for (int j = 0; j < 5; j++) // the rusty seed clusters up the spike
            {
                var at = Vector3.Lerp(g, tip, 0.45f + j * 0.13f);
                mb.Prism(at - Vector3.up * 0.005f, 0.008f - j * 0.0008f, 0.004f, 0.012f, 5, DockSeed);
            }
            mb.sway = 0f;
            return mb.ToMesh("CareWeeds");
        }

        /// <summary>The #559 blade weed (WeedLook 0).</summary>
        public static Mesh BladeWeedMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 13 + 3) { jitter = 0.08f };
            // a few dead brown scraps lying at the foot
            for (int k = 0; k < 3; k++)
            {
                float a = mb.Range(0f, 6.28f), r = mb.Range(0.02f, 0.07f);
                var g = new Vector3(Mathf.Cos(a) * r, 0.004f, Mathf.Sin(a) * r);
                var d = new Vector3(Mathf.Cos(a + 1.3f), 0f, Mathf.Sin(a + 1.3f)) * mb.Range(0.025f, 0.04f);
                var sd = new Vector3(-d.z, 0f, d.x) * 0.25f;
                mb.Tri(g - sd, g + d, g + sd, WeedFoot);
                mb.Tri(g + sd, g + d, g - sd, WeedFoot);
            }
            for (int k = 0; k < WeedBlades; k++)
            {
                float a = mb.Range(0f, 6.28f), r = mb.Range(0.01f, 0.12f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                // some blades are short and dry, some tall and yellow-green; the lean is outward-ish but uneven
                var col = k % 4 == 0 ? WeedDry : k % 5 == 0 ? WeedGreen : WeedYellow;
                float h = mb.Range(0.035f, 0.07f);
                WeedBlade(mb, g, h, a + mb.Range(-1.2f, 1.2f), mb.Range(0.25f, 0.85f), mb.Range(0.006f, 0.009f), col);
            }
            for (int k = 0; k < WeedStalks; k++)
            {
                float a = k / (float)WeedStalks * 6.28f + mb.Range(0f, 1.2f), r = mb.Range(0.01f, 0.09f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = mb.Range(0.06f, 0.078f), yaw = a + mb.Range(-0.8f, 0.8f), lean = mb.Range(0.3f, 0.6f);
                var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var knee = g + dir * (h * lean * 0.3f) + Vector3.up * (h * 0.55f);
                var tip = g + dir * (h * lean) + Vector3.up * h;
                var side = new Vector3(-dir.z, 0f, dir.x) * 0.003f;
                mb.sway = 0.35f;
                mb.Tri(g - side, knee, g + side, WeedDry); mb.Tri(g + side, knee, g - side, WeedDry);
                mb.Tri(knee - side, tip, knee + side, WeedDry); mb.Tri(knee + side, tip, knee - side, WeedDry);
                // the seed head: a small dark, pointed spike on the tip
                var up = (tip - knee).normalized;
                mb.Prism(tip - up * 0.004f, 0.005f, 0f, 0.02f, 4, WeedSeed, Quaternion.FromToRotation(Vector3.up, up));
                mb.sway = 0f;
            }
            return mb.ToMesh("CareWeeds");
        }

        // ---------------- touch ----------------
        /// <summary>The mess nearest to the finger (within <paramref name="radiusPx"/> on screen), or null.</summary>
        public Piece Pick(Camera cam, Vector2 screenPos, float radiusPx)
        {
            Piece best = null;
            float bestD = radiusPx;
            foreach (var p in all)
            {
                if (p.leaving || p.t == null) continue;
                var sp = cam.WorldToScreenPoint(p.Center);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screenPos, sp);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>The piece really under a finger: within <paramref name="leastPx"/> of its middle, or inside its own size on screen when it's bigger than that.</summary>
        public Piece PickUnder(Camera cam, Vector2 screenPos, float leastPx)
        {
            Piece best = null;
            float bestD = float.MaxValue, tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var p in all)
            {
                if (p.leaving || p.t == null) continue;
                var sp = cam.WorldToScreenPoint(p.Center);
                if (sp.z <= 0f) continue;
                float reach = Mathf.Max(leastPx, PieceRadius * p.t.lossyScale.y * Screen.height / (2f * sp.z * tan));
                float d = Vector2.Distance(screenPos, sp);
                if (d < reach && d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>About how far a piece of mess reaches from its middle at scale 1 (box units).</summary>
        const float PieceRadius = 0.1f;

        /// <summary>Every piece's screen point (tests).</summary>
        public void OnScreen(Camera cam, List<Vector2> into)
        {
            into.Clear();
            foreach (var p in all)
                if (!p.leaving && p.t != null) into.Add(cam.WorldToScreenPoint(p.Center));
        }

        public void Wobble(Piece p) { if (p != null) p.wobble = 1f; }
        public void SetHeld(Piece p, bool held) { if (p != null) p.held = held; }

        /// <summary>The piece is thrown out with this world velocity and leaves the dictionaries (the caller tells the sim).</summary>
        public void Throw(Piece p, Vector3 velocity)
        {
            if (p == null) return;
            Forget(p);
            Leave(p, velocity);
        }

        void Forget(Piece p)
        {
            switch (p.kind)
            {
                case Kind.TreeWeed: treeWeeds.Remove(p.key); break;
                default: weeds.Remove(p.key); break;
            }
        }

        /// <summary>#311: the tweezers lift a piece out: it pops up a little and is gone (the caller tells the sim).</summary>
        public void Pluck(Piece p)
        {
            if (p == null || p.leaving) return;
            Forget(p);
            Leave(p, Vector3.up * 0.45f * Mathf.Max(0.4f, p.baseScale.y * 0.5f));
        }

        /// <summary>#311: a wild sapling came out of the ground at a box-local point: its ghost pops up and fades while the land rebuilds without it.
        /// #730: the landscaping tool's pop too; <paramref name="bush"/> pops a low round bush instead, <paramref name="size"/> scales it (a young tree, 1.6).</summary>
        public void PopSapling(Vector3 local, bool bush = false, float size = 1f)
        {
            var mb = new MeshBuilder(local.GetHashCode()) { jitter = 0.01f };
            if (bush)
            {
                mb.Ico(new Vector3(0f, 0.045f, 0f), 0.07f, new Vector3(1.2f, 0.85f, 1.2f), Palette.LeafA, 0.2f);
                mb.Ico(new Vector3(0.04f, 0.07f, 0.02f), 0.045f, Vector3.one, Palette.LeafB, 0.2f);
            }
            else
            {
                mb.M = Matrix4x4.Scale(Vector3.one * size);
                mb.Prism(Vector3.zero, 0.012f, 0.008f, 0.13f, 5, Palette.Bark);
                mb.Ico(new Vector3(0f, 0.15f, 0f), 0.06f, new Vector3(1f, 1.15f, 1f), Palette.LeafB, 0.2f);
                mb.Ico(new Vector3(0.02f, 0.2f, 0.01f), 0.04f, Vector3.one, Palette.LeafC, 0.2f);
                mb.M = Matrix4x4.identity;
            }
            var p = MakePiece(true, Mathf.Abs(local.GetHashCode()), "PluckedSapling", mb.ToMesh("CareSapling"), Kind.Weed, 1f);
            p.t.localPosition = local;
            p.t.localScale = Vector3.one;
            Leave(p, Vector3.up * 0.45f);
        }

        void Leave(Piece p, Vector3 velocity)
        {
            if (p.leaving) return;
            p.leaving = true; p.held = false; p.leaveT = 0f; p.vel = velocity;
            p.spin = new Vector3(Land.Hash3(p.key, 1, 1) - 0.5f, 0.4f, Land.Hash3(p.key, 2, 2) - 0.5f) * 540f;
            leavers.Add(p);
        }

        void Animate(float dt)
        {
            foreach (var p in all)
            {
                if (p.leaving || p.t == null) continue;
                p.age += dt;
                float g = Mathf.Clamp01(p.age / AppearSeconds);
                float grow = 1f - (1f - g) * (1f - g) * (1f - 0.6f * g); // eases out with a little overshoot
                p.wobble = Mathf.Max(0f, p.wobble - dt * 1.6f);
                p.lift = Mathf.MoveTowards(p.lift, p.held ? 0.05f : 0f, dt * 0.5f);
                float sway = p.wobble * Mathf.Sin(Time.unscaledTime * 26f) * 7f;
                p.t.localScale = p.baseScale * grow * (p.held ? 1.12f : 1f);
                float yaw = p.t.localEulerAngles.y;
                p.t.localRotation = Quaternion.Euler(sway, yaw, sway * 0.6f);
                var lp = p.t.localPosition;
                lp.y = box.GroundHeight(lp.x, lp.z) + p.lift;
                p.t.localPosition = lp;
            }
            for (int i = leavers.Count - 1; i >= 0; i--)
            {
                var p = leavers[i];
                if (p.t == null) { leavers.RemoveAt(i); all.Remove(p); continue; }
                p.leaveT += dt;
                p.vel.y -= Gravity * dt;
                p.t.position += p.vel * dt;
                p.t.Rotate(p.spin * dt, Space.Self);
                float k = Mathf.Clamp01(p.leaveT / LeaveSeconds);
                p.t.localScale = p.baseScale * (1f - k * k);
                if (k >= 1f) { Destroy(p.t.gameObject); leavers.RemoveAt(i); all.Remove(p); }
            }
        }
    }
}
