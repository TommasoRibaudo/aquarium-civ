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
            Rematerial();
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

        /// <summary>#984: a box rebuild (the town turn) destroys the built material and makes a new one; a weed kept over it drew with the dead
        /// one, magenta (as WindView's mills, 2026-12-10). Every piece takes the box's current material.</summary>
        void Rematerial()
        {
            Material built = null, solid = null;
            foreach (var p in all)
            {
                if (p.t == null || !(p.t.GetComponent<MeshRenderer>() is MeshRenderer r)) continue;
                var want = p.weed ? (built ??= box.BuiltMaterial) : (solid ??= box.SolidMaterial);
                if (r.sharedMaterial != want) r.sharedMaterial = want;
            }
        }

        Piece MakePiece(bool weed, int key, string name, Mesh mesh, Kind kind = Kind.Weed, float scale = WeedScale)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(holder, false);
            go.transform.localRotation = Quaternion.Euler(0f, Land.Hash3(key, weed ? 5 : 6, 2) * 360f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = weed ? box.BuiltMaterial : box.SolidMaterial; // #968: snow settles on the weeds in winter
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            meshes.Add(mesh);
            var p = new Piece { weed = weed, kind = kind, key = key, t = go.transform, baseScale = Vector3.one * scale, age = first ? AppearSeconds : 0f };
            go.transform.localScale = first ? p.baseScale : Vector3.zero;
            all.Add(p);
            return p;
        }

        // ---------------- looks ----------------
        // #968 (owner pick C, 2026-12-11; feedback#133: the #559 blades read as grass): a creeping mat. Runners spread flat over the
        // dirt in a ragged star with small yellowed leaves and dry brown bits, and a few scruffy seed tufts stand up out of it: a weed
        // taking over the ground, nothing you'd keep (no flowers, owner). In winter the season tint greys it and snow settles on it
        // (BuiltMaterial + FlagBuilt, as roofs and the grass: "it looks weird completely without snow").
        public const int WeedRunners = 8, WeedRunnerSteps = 5, WeedTufts = 3;
        static readonly Color MatLeaf = new(0.52f, 0.52f, 0.20f), MatDry = new(0.62f, 0.48f, 0.24f), MatStem = new(0.40f, 0.28f, 0.15f),
            MatTip = new(0.45f, 0.30f, 0.14f);

        /// <summary>A triangle seen from above (the mat is only ever looked down on): wound so it faces up, one face.</summary>
        static void UpTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            if (Vector3.Cross(b - a, c - a).y < 0f) mb.TriC(a, c, b, ca, cc, cb); else mb.TriC(a, b, c, ca, cb, cc);
        }

        /// <summary>A thin runner from a to b lying on the dirt: one flat strip, facing up.</summary>
        static void Runner(MeshBuilder mb, Vector3 a, Vector3 b, float halfW, Color col)
        {
            var d = b - a; var side = Vector3.Cross(d, Vector3.up); if (side.sqrMagnitude < 1e-8f) side = Vector3.right; side = side.normalized * halfW;
            UpTri(mb, a - side, b - side * 0.7f, b + side * 0.7f, col, col, col);
            UpTri(mb, a - side, b + side * 0.7f, a + side, col, col, col);
        }

        /// <summary>A small leaf at <paramref name="g"/> along <paramref name="dir"/>: two triangles facing up, a dead-brown tip, one side bitten short.</summary>
        static void MatLeafAt(MeshBuilder mb, Vector3 g, Vector3 dir, float len, float halfW, Color col)
        {
            var side = Vector3.Cross(dir, Vector3.up); if (side.sqrMagnitude < 1e-8f) side = Vector3.right; side = side.normalized * halfW;
            var m = g + dir * (len * 0.45f); var t = g + dir * len + Vector3.down * (len * 0.2f);
            UpTri(mb, g, m - side, t, col, col, MatTip);
            UpTri(mb, g, t, m + side * 0.6f, col, MatTip, col);
        }

        /// <summary>The weed patch (#968 C, the creeping mat): <see cref="WeedRunners"/> runners of <see cref="WeedRunnerSteps"/> steps
        /// spreading over the dirt, a leaf each side of every step, <see cref="WeedTufts"/> seed tufts standing up. Low and wide. In winter
        /// snow settles on about half its leaves (built flag), so the plant still shows through the white.</summary>
        public static Mesh WeedMesh(int seed)
        {
            var mb = new MeshBuilder(seed * 37 + 19) { jitter = 0.03f };
            var snowy = new System.Collections.Generic.List<(Vector3 g, Vector3 dir, Color col)>();
            float turn = mb.Range(0f, 6.28f);
            for (int k = 0; k < WeedRunners; k++)
            {
                float a = turn + k * 6.28f / WeedRunners + mb.Range(-0.3f, 0.3f), reach = mb.Range(0.08f, 0.16f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0f, dir.x);
                float wig = mb.Range(-0.04f, 0.04f);
                Vector3 last = new Vector3(0f, 0.006f, 0f);
                for (int i = 1; i <= WeedRunnerSteps; i++)
                {
                    float f = i / (float)WeedRunnerSteps;
                    var p = dir * (reach * f) + side * (wig * Mathf.Sin(f * 5f)) + Vector3.up * (0.006f + 0.004f * Mathf.Sin(f * 9f + k));
                    Runner(mb, last, p, 0.003f, f > 0.7f ? MatDry : MatStem);
                    var lc = (i + k) % 4 == 0 ? MatDry : MatLeaf;
                    var l1 = (side + Vector3.up * 0.5f).normalized; var l2 = (-side + Vector3.up * 0.5f).normalized;
                    // [est] half the leaves catch the snow: one side of each step, turn about
                    if ((i + k) % 2 == 0) { MatLeafAt(mb, p, l1, 0.022f, 0.009f, lc); snowy.Add((p, l2, lc)); }
                    else { MatLeafAt(mb, p, l2, 0.022f, 0.009f, lc); snowy.Add((p, l1, lc)); }
                    last = p;
                }
            }
            for (int k = 0; k < WeedTufts; k++) // scruffy seed tufts standing up out of the mat (some height to see and tap)
            {
                float a = turn + 1f + k * 2.1f, r = mb.Range(0.02f, 0.05f);
                var g = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var tip = g + new Vector3(0.006f, mb.Range(0.04f, 0.055f), 0.004f);
                var across = new Vector3(0.002f, 0f, -0.002f);
                mb.sway = 0.3f;
                mb.Tri(g - across, tip, g + across, MatStem); mb.Tri(g + across, tip, g - across, MatStem);
                mb.Prism(tip - Vector3.up * 0.006f, 0.007f, 0.003f, 0.016f, 4, MatDry);
                mb.sway = 0f;
            }
            int snowFrom = mb.VertexCount;
            foreach (var l in snowy) MatLeafAt(mb, l.g, l.dir, 0.022f, 0.009f, l.col);
            mb.FlagBuilt(snowFrom); // #968: in winter snow settles on these leaves (owner: "it looks weird completely without snow")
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
