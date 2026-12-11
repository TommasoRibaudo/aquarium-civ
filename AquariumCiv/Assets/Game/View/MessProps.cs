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
        public static Mesh WeedMesh(int seed) => WeedLook switch { 1 => TangleMesh(seed), 2 => WiltMesh(seed), 3 => CreeperMesh(seed), _ => BladeWeedMesh(seed) };

        // ---------------- #968 options: weeds that read apart from the grass AND as unwanted (owner 2026-12-11: no flowers, nothing
        // you'd keep: scruffy, half dead, spreading). The owner picks one; the others go. ----------------
        /// <summary>#968: which weed is drawn. 0 = the #559 blades (too like the grass, feedback#133), 1 = A dead tangle,
        /// 2 = B wilted dock, 3 = C creeping mat. The debug panel steps through them.</summary>
        public static int WeedLook = 0;
        public static readonly string[] WeedLookNames = { "blades (#559)", "A dead tangle", "B wilted dock", "C creeping mat" };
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

        static readonly Color Cane = new(0.33f, 0.18f, 0.16f), CaneDry = new(0.46f, 0.30f, 0.20f), Thorn = new(0.62f, 0.52f, 0.40f),
            DullLeaf = new(0.38f, 0.40f, 0.18f), SickLeaf = new(0.58f, 0.54f, 0.22f), DeadEdge = new(0.45f, 0.30f, 0.14f),
            DeadStalk = new(0.40f, 0.28f, 0.15f), MatLeaf = new(0.52f, 0.52f, 0.20f), MatDry = new(0.62f, 0.48f, 0.24f);

        /// <summary>A thin bent piece from a to b (both faces), <paramref name="halfW"/> wide.</summary>
        static void Twig(MeshBuilder mb, Vector3 a, Vector3 b, float halfW, Color col)
        {
            var d = b - a; var side = Vector3.Cross(d, Vector3.up); if (side.sqrMagnitude < 1e-8f) side = Vector3.right; side = side.normalized * halfW;
            var up = Vector3.Cross(side, d).normalized * halfW;
            mb.Quad(a - side, b - side * 0.7f, b + side * 0.7f, a + side, col); mb.Quad(a + side, b + side * 0.7f, b - side * 0.7f, a - side, col);
            mb.Quad(a - up, b - up * 0.7f, b + up * 0.7f, a + up, col); mb.Quad(a + up, b + up * 0.7f, b - up * 0.7f, a - up, col);
        }

        /// <summary>A small ragged leaf at <paramref name="g"/> pointing along <paramref name="dir"/>: a dull middle, a dead-brown tip.</summary>
        static void RaggedLeaf(MeshBuilder mb, Vector3 g, Vector3 dir, float len, float halfW, Color col, Color tip)
        {
            var side = Vector3.Cross(dir, Vector3.up); if (side.sqrMagnitude < 1e-8f) side = Vector3.right; side = side.normalized * halfW;
            var m = g + dir * (len * 0.45f); var t = g + dir * len + Vector3.down * (len * 0.25f);
            mb.TriC(g, m - side, m, col, col, col); mb.TriC(m, m - side, g, col, col, col);
            mb.TriC(g, m, m + side, col, col, col); mb.TriC(m + side, m, g, col, col, col);
            mb.TriC(m - side, t, m, col, tip, col); mb.TriC(m, t, m - side, col, tip, col);
            mb.TriC(m, t, m + side * 0.6f, col, tip, col); mb.TriC(m + side * 0.6f, t, m, col, tip, col); // one side bitten short
        }

        /// <summary>#968 A: a dead tangle: a low mound of dry twigs crossing every way, straw and grey-brown, a few dead leaves caught in
        /// it. Dead stuff in a heap: it wants clearing. (A thorny bramble read as spiders at the home view, 2026-12-11.)</summary>
        static Mesh TangleMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 29 + 13) { jitter = 0.03f };
            Color straw = new(0.66f, 0.55f, 0.34f), grey = new(0.48f, 0.42f, 0.34f);
            for (int k = 0; k < 46; k++)
            {
                // a point inside a low dome, and a short twig through it in any direction
                float a = mb.Range(0f, 6.28f), r = Mathf.Sqrt(mb.Range(0f, 1f)) * 0.075f;
                float top = 0.05f * Mathf.Sqrt(Mathf.Max(0f, 1f - (r / 0.08f) * (r / 0.08f)));
                var c = new Vector3(Mathf.Cos(a) * r, mb.Range(0.004f, top + 0.006f), Mathf.Sin(a) * r);
                float ya = mb.Range(0f, 6.28f), pitch = mb.Range(-0.6f, 0.6f);
                var d = new Vector3(Mathf.Cos(ya) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(ya) * Mathf.Cos(pitch)) * mb.Range(0.018f, 0.032f);
                mb.sway = 0.08f;
                Twig(mb, c - d, c + d, 0.0022f, k % 3 == 0 ? grey : k % 3 == 1 ? straw : DeadStalk);
            }
            for (int k = 0; k < 5; k++)
            {
                float a = mb.Range(0f, 6.28f), r = mb.Range(0.01f, 0.06f);
                var g = new Vector3(Mathf.Cos(a) * r, mb.Range(0.01f, 0.04f), Mathf.Sin(a) * r);
                RaggedLeaf(mb, g, new Vector3(Mathf.Cos(a + 1f), 0.3f, Mathf.Sin(a + 1f)).normalized, 0.026f, 0.012f, DeadEdge, DeadStalk);
            }
            mb.sway = 0f;
            return mb.ToMesh("CareWeeds");
        }

        /// <summary>#968 B: a wilted dock: 6 big leaves gone sick yellow-olive with dead-brown tips, flopped over onto the dirt, and two
        /// dead seed stalks snapped and hanging. Half dead: it wants pulling.</summary>
        static Mesh WiltMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 31 + 17) { jitter = 0.04f };
            float turn = mb.Range(0f, 6.28f);
            for (int k = 0; k < 6; k++)
            {
                float a = turn + k * 1.05f + mb.Range(-0.3f, 0.3f), len = mb.Range(0.08f, 0.11f), w = mb.Range(0.018f, 0.026f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0f, dir.x);
                var col = k % 3 == 0 ? DeadEdge : k % 2 == 0 ? SickLeaf : Color.Lerp(SickLeaf, DullLeaf, 0.5f);
                // up from the middle, then flopped: the knee is the high point, the rest hangs to the ground
                var g = Vector3.zero; var knee = dir * (len * 0.3f) + Vector3.up * mb.Range(0.03f, 0.045f);
                var mid = dir * (len * 0.6f) + Vector3.up * 0.02f; var tip = dir * len + Vector3.up * 0.002f;
                Vector3[] spine = { g, knee, mid, tip };
                float[] wide = { 0.15f, 0.8f, 1f, 0f };
                for (int i = 0; i < 3; i++)
                {
                    var p0 = spine[i]; var p1 = spine[i + 1]; float w0 = w * wide[i], w1 = w * wide[i + 1];
                    var c0 = i == 0 ? DeadStalk : col; var c1 = i == 2 ? DeadEdge : col;
                    mb.TriC(p0 - side * w0, p1 - side * w1, p1 + side * w1, c0, c1, c1); mb.TriC(p1 + side * w1, p1 - side * w1, p0 - side * w0, c1, c1, c0);
                    mb.TriC(p0 - side * w0, p1 + side * w1, p0 + side * w0, c0, c1, c0); mb.TriC(p0 + side * w0, p1 + side * w1, p0 - side * w0, c0, c1, c0);
                }
            }
            for (int k = 0; k < 2; k++) // the dead stalks: up, then snapped over and hanging
            {
                float a = turn + 0.5f + k * 3.1f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var g = dir * 0.01f; var snap = g + Vector3.up * mb.Range(0.06f, 0.075f) + dir * 0.008f;
                var hang = snap + dir * 0.03f + Vector3.down * 0.035f;
                mb.sway = 0.25f;
                Twig(mb, g, snap, 0.0025f, DeadStalk); Twig(mb, snap, hang, 0.002f, DeadStalk);
                for (int j = 0; j < 4; j++) mb.Prism(Vector3.Lerp(snap, hang, 0.25f + j * 0.22f) - Vector3.up * 0.004f, 0.005f, 0.002f, 0.008f, 4, DeadEdge);
                mb.sway = 0f;
            }
            return mb.ToMesh("CareWeeds");
        }

        /// <summary>#968 C: a creeping mat: 8 runners spreading flat over the dirt in a ragged star, tiny yellowed leaves in pairs along
        /// them and dry brown bits: it is taking over the ground.</summary>
        static Mesh CreeperMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 37 + 19) { jitter = 0.03f };
            float turn = mb.Range(0f, 6.28f);
            for (int k = 0; k < 8; k++)
            {
                float a = turn + k * 0.785f + mb.Range(-0.3f, 0.3f), reach = mb.Range(0.08f, 0.16f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0f, dir.x);
                float wig = mb.Range(-0.04f, 0.04f);
                Vector3 last = new Vector3(0f, 0.006f, 0f);
                const int segs = 6;
                for (int i = 1; i <= segs; i++)
                {
                    float f = i / (float)segs;
                    var p = dir * (reach * f) + side * (wig * Mathf.Sin(f * 5f)) + Vector3.up * (0.006f + 0.004f * Mathf.Sin(f * 9f + k));
                    Twig(mb, last, p, 0.0028f, f > 0.7f ? MatDry : DeadStalk);
                    var dry = (i + k) % 4 == 0;
                    var lc = dry ? MatDry : MatLeaf;
                    RaggedLeaf(mb, p, (side + Vector3.up * 0.5f).normalized, 0.022f, 0.009f, lc, DeadEdge);
                    RaggedLeaf(mb, p, (-side + Vector3.up * 0.5f).normalized, 0.022f, 0.009f, lc, DeadEdge);
                    last = p;
                }
            }
            for (int k = 0; k < 3; k++) // a few scruffy seed tufts standing up out of the mat
            {
                float a = turn + k * 2.1f, r = mb.Range(0.02f, 0.05f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                mb.sway = 0.3f;
                var tip = g + new Vector3(0.006f, mb.Range(0.035f, 0.05f), 0.004f);
                Twig(mb, g, tip, 0.002f, DeadStalk);
                mb.Prism(tip - Vector3.up * 0.006f, 0.006f, 0.003f, 0.014f, 5, MatDry);
                mb.sway = 0f;
            }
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
