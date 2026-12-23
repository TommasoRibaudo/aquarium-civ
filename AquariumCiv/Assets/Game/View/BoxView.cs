using System.Collections.Generic;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace AquariumCiv.View
{
    /// <summary>Anything that can fill a <see cref="BoxLayout"/> before the box builds or refreshes (the live sim,
    /// <see cref="SimLayoutSource"/>; the demo layout in tests). Put it on the same GameObject as the <see cref="BoxView"/>.</summary>
    public interface IBoxLayoutSource
    {
        void FillLayout(BoxLayout layout);
    }

    /// <summary>
    /// The terrarium, drawn with the style kit (docs/design/spikes/style-kit.md): terrain with the pond, the soil
    /// cross-section behind the glass, the plinth, frame, shelf and wall, nature, and whatever the <see cref="layout"/>
    /// holds (pieces, fields, paths, clearings, canals, people). No layout logic lives here: where things go comes from
    /// the layout (<see cref="SimLayout"/>, #33).
    /// <para>
    /// Chunked (research 08 §3.8): the parts that never change (soil cut, box, shelf, wall, pond rim) are one Base mesh;
    /// the land inside the glass is four chunks (the box's quarters), each with its terrain, fields, pieces and nature,
    /// ambient occlusion baked into vertex alpha per chunk. <see cref="Refresh"/> refills the layout, hashes what touches
    /// each chunk and rebuilds only the chunks whose hash changed (a new building or a path-tier change rebuilds its
    /// quarter, not the box). People are kept and moved, made only when new. Water, glows and the four glass panes are
    /// separate. Nothing generated is saved with the scene.
    /// </para>
    /// </summary>
    [ExecuteAlways]
    public partial class BoxView : MonoBehaviour
    {
        public Land land = new();
        /// <summary>Filled by an <see cref="IBoxLayoutSource"/> on enable and on <see cref="Refresh"/> (not saved with the
        /// scene: the sim owns it).</summary>
        [System.NonSerialized] public BoxLayout layout = new();
        public int seed = 7;
        [Tooltip("Terrain grid (made even); finer grids keep painted paths and the shore smooth.")]
        public int terrainX = 96, terrainZ = 70;
        public bool bakeAO = true;
        public int aoRays = 10;
        public float aoDistance = 0.45f;
        [Tooltip("Log every chunk rebuild with its timing.")]
        public bool logRebuilds = true;
        /// <summary>Refresh rebuilds chunks without the AO bake (the time-lapse scrub, #78); the chunks wait in
        /// <see cref="AoPending"/> until <see cref="FlushAo"/> and the next Refresh bake them.</summary>
        [System.NonSerialized] public bool deferAO;
        readonly HashSet<int> aoPending = new();
        public int AoPending => aoPending.Count;
        /// <summary>Marks the chunks that were built without AO as changed, so the next <see cref="Refresh"/> (with
        /// <see cref="deferAO"/> off) rebuilds them with it.</summary>
        public void FlushAo() { foreach (int k in aoPending) chunkHash[k] = ~chunkHash[k] ^ 0x9E3779B9u; aoPending.Clear(); }
        public Material solid, water, glass, glow;
        [Tooltip("Alpha-blended smoke for the camp fires (FireSmoke.mat); a runtime material is made when empty.")]
        public Material smoke;
        public string lastBuildInfo, lastRefreshInfo;
        /// <summary>The last <see cref="Refresh"/>: chunks rebuilt, total and AO milliseconds.</summary>
        [System.NonSerialized] public List<int> lastChunks = new();
        [System.NonSerialized] public double lastRefreshMs, lastAoMs;
        /// <summary>The last incremental Refresh's phases, ms: fill, fields+hash, build, mesh+collider, AO, rest (the time-lapse test sums them).</summary>
        [System.NonSerialized] public readonly double[] lastPhaseMs = new double[6];

        public const float GlassMargin = 0.1f;
        public const int ChunkCount = 4;
        /// <summary>Bumped on every full <see cref="Rebuild"/> (the land may have changed shape): overlays cache ground heights by it.</summary>
        public int LandVersion { get; private set; }
        /// <summary>The cover each ground cell was last drawn with (set when its chunk builds): the mist view shows a patch of green on cells the sim has turned to grass but the chunk has not drawn yet (#266, #277).</summary>
        public readonly byte[] BakedCover = new byte[AquariumCiv.Sim.Settle.SiteMap.N];
        public bool BakedValid { get; private set; }
        /// <summary>Milliseconds spent building chunks since the start (Refresh and the catch-up frames), and how many chunk builds: tests diff them per frame (#277).</summary>
        public double RebuildMsTotal { get; private set; }
        bool spreadCatchUp;
        /// <summary>After a stroke with <see cref="deferAO"/>: the chunks still waiting rebuild (with AO) one a frame instead of together.</summary>
        public void CatchUp() { spreadCatchUp = true; }
        bool Spread => deferAO || spreadCatchUp;
        void SnapBaked(int only = -1)
        {
            var c = layout.eco.cover;
            for (int i = 0; i < AquariumCiv.Sim.Settle.SiteMap.N; i++)
                if (only < 0 || ChunkOf(AquariumCiv.Sim.Settle.SiteMap.CXc(i), AquariumCiv.Sim.Settle.SiteMap.CZc(i)) == only) BakedCover[i] = c[i];
            BakedValid = true;
        }
        public static float PathWidth(PathTier t) => t switch { PathTier.Trail => 0.055f, PathTier.Road => 0.13f, _ => 0.085f };
        public const int AoLayer = 2; // Ignore Raycast: the AO colliders stay out of everyone else's raycasts

        Transform root, peopleRoot;
        MeshFilter waterFilter;
        uint waterHash;
        /// <summary>P8: the layout carries the living land (cover, the pond, the Keeper's tree): see BoxView.Eco.cs.</summary>
        bool Eco => layout.eco.on;
        /// <summary>The land's natural colours (#115). Read on the chunk workers; set with the land.</summary>
        LandColors Co => land.Colors;
        readonly List<Material> panes = new();
        readonly List<MeshRenderer> paneRenderers = new();
        Material frameMat;
        Vector2[] shore;
        readonly List<(Vector2 p, float r)> taken = new();
        readonly List<(Vector2 p, bool sprout)> reedSpots = new();
        readonly MeshFilter[] chunkFilters = new MeshFilter[ChunkCount];
        readonly MeshCollider[] chunkColliders = new MeshCollider[ChunkCount];
        readonly uint[] chunkHash = new uint[ChunkCount];
        uint landHash;
        GameObject glowGo, smokeGo;
        Material glowMat, smokeMat;
        readonly Dictionary<int, (PegDollView doll, uint sig)> dollByKey = new();
        public Transform Root => root;
        public IReadOnlyList<PegDollView> Dolls => dolls;
        readonly List<PegDollView> dolls = new();
        static readonly List<VillagerData> NoVillagers = new();
        bool plannedPeople;
        /// <summary>B87/B90 (#928/#932): the chunks leave out the parts that follow the hour (stall shutters, CV1's fish, shop counters) when
        /// the planner's people are on in play: CampLife.DrawTradeParts draws them open or shut. Read on the main thread (chunks build on workers).</summary>
        bool tradeApart;
        public bool TradePartsApart => tradeApart;
        static bool HourParts(PieceKind k) => k == PieceKind.Stall || k == PieceKind.Market || k == PieceKind.Shop || k == PieceKind.Bakery || k == PieceKind.Church; // #926: the town church's bell and rope

        /// <summary>A <see cref="PeopleView"/> draws the people from the activity planner (#30): the layout's standing
        /// people (#33's placeholders) are dropped, and come back when it lets go.</summary>
        public bool PlannedPeople
        {
            get => plannedPeople;
            set { if (plannedPeople == value) return; plannedPeople = value; if (root != null) SyncPeople(); }
        }

        /// <summary>The style kit's shared solid material (the one every generated mesh and doll uses).</summary>
        public Material SolidMaterial => Solid;
        /// <summary>#930: the built pieces' material (snow on their tops in winter, the windows' glow): WindView's turning mill bodies use it.</summary>
        public Material BuiltMaterial => SnowMaterial;
        /// <summary>The fires' glow material (the Glow shader), for fires drawn outside the layout (#231's apart camps).</summary>
        public Material GlowMaterial => glow != null ? glow : glowMat != null ? glowMat : glowMat = new Material(Shader.Find("AquariumCiv/View/Glow")) { hideFlags = HideFlags.DontSave };

        /// <summary>#202: the chunks leave the sails out only when an enabled <see cref="WindView"/> on this box has them: asking if a wind is allowed left any box
        /// nothing had bootstrapped with bare mills. Read here, on the main thread: chunks build on workers.</summary>
        bool sailsApart;

        /// <summary>Times the chunks have been rebuilt: a mill's sails go up with the chunk it stands in.</summary>
        public int ChunkBuilds { get; private set; }

        void OnEnable()
        {
            frameFadeSent = false;
            sailsApart = false;
            if (Application.isPlaying && WindView.AutoCreate)
            {
                var wind = GetComponent<WindView>();
                if (wind == null) wind = gameObject.AddComponent<WindView>();
                sailsApart = wind.enabled; // a second box stays out of it: the wind is one a scene
            }
#if UNITY_EDITOR
            SweepOrphans();
#endif
            var src = GetComponent<IBoxLayoutSource>();
            if (src != null) src.FillLayout(layout);
            // The planner's people replace the layout's standing ones: don't build dolls it would take down on the same frame.
            if (src is SimLayoutSource && TryGetComponent<PeopleView>(out var pv) && pv.enabled) plannedPeople = true;
            Rebuild();
        }

        void OnDisable() => Clear();

        void Clear()
        {
            foreach (var q in aoQueue) q.mb.Free();
            aoQueue.Clear();
            if (root != null)
            {
                // The box's own generated meshes (not the built-in cube of the panes, nor the dolls' shared prop meshes).
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    if (m != null && (m.name.StartsWith("Box") || m.name == "Water" || m.name == "Glows" || m.name == "Smoke")) Kill(m);
                }
                // A root built in edit mode is DontSave: when play mode starts, a deferred Destroy is lost to the domain reload
                // and the scene unload only detaches it, so it has to go now (see SweepOrphans).
                if (root.gameObject.hideFlags != HideFlags.None) DestroyImmediate(root.gameObject);
                else Kill(root.gameObject);
            }
            foreach (var m in panes) if (m != null) DestroyImmediate(m);
            panes.Clear();
            livePieces.Clear(); // #632: their objects and "BoxLive" meshes went with the root
            paneRenderers.Clear();
            lidRenderer = null;
            if (landMat != null) { DestroyImmediate(landMat); landMat = null; }
            if (frameMat != null) DestroyImmediate(frameMat);
            frameMat = null;
            dolls.Clear();
            dollByKey.Clear();
            root = peopleRoot = null;
            glowGo = smokeGo = null;
        }

        /// <summary>Generated objects stay out of the scene file in edit mode. In play mode they need no flag: without one they
        /// die with the scene, while DontSave would outlive it.</summary>
        static HideFlags GenFlags => Application.isPlaying ? HideFlags.None : HideFlags.DontSave;

#if UNITY_EDITOR
        /// <summary>Generated roots no box owns. DontSave objects survive a scene unload and domain reloads, parentless and
        /// sceneless, and they keep rendering: their land meshes die but the panes use the built-in cube, so every leaked root
        /// stacked four more panes on the box (81 roots = a 98 % opaque haze that hid the land and the grime, Editor only,
        /// tester batch 3). The dolls in them go the same way: body and arm meshes die with the scene while the shared prop
        /// meshes are DontSave, so each leaked root left its hoes, axes and red-topped baskets standing in the town with
        /// nobody holding them (the "red discs and sticks", tester batch 3, K_b2).</summary>
        public static List<GameObject> OrphanRoots()
        {
            var list = new List<GameObject>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t != null && t.parent == null && (t.name == "Generated" || t.name == "Planned People") && !t.gameObject.scene.IsValid() && !UnityEditor.EditorUtility.IsPersistent(t))
                    list.Add(t.gameObject);
            return list;
        }

        static void SweepOrphans()
        {
            foreach (var go in OrphanRoots()) DestroyImmediate(go);
        }
#endif

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        Material Solid => solid != null ? solid : solid = new Material(Shader.Find("AquariumCiv/View/Stylized")) { hideFlags = HideFlags.DontSave };
        /// <summary>#576: the solid material for the ground and what is built into it: snow settles on it (people, props and frames keep <see cref="Solid"/>).</summary>
        Material SnowMaterial { get { if (landMat == null) { landMat = new Material(Solid) { hideFlags = HideFlags.DontSave, name = "Land" }; landMat.SetFloat("_SeasonSnow", 1f); } return landMat; } }
        Material landMat;

        int NX => Mathf.Max(8, terrainX + (terrainX & 1));
        int NZ => Mathf.Max(8, terrainZ + (terrainZ & 1));

        // ---------------- build ----------------
        /// <summary>Builds everything from the current <see cref="layout"/> (no refill).</summary>
        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            Clear();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            tradeApart = Application.isPlaying && plannedPeople;
            root = new GameObject("Generated") { hideFlags = GenFlags }.transform;
            root.SetParent(transform, false);
            shore = land.Shoreline(64);
            ShoreField();
            ReedSpots();
            PrepareFields();
            Reserve();

            var bm = new MeshBuilder(seed);
            if (!Eco) PondRim(bm); // P8: the living land's pond rises and spreads; it gets no fixed rim
            Substrate(bm);
            var fm = new MeshBuilder(seed + 1);
            BoxAndRoom(bm, fm);
            var baseMesh = bm.ToMesh("BoxBase");
            Spawn("Base", baseMesh, Solid, true);
            AoCollider("AO Base", baseMesh);
            var frameMesh = fm.ToMesh("BoxFrame");
            Spawn("Frame", frameMesh, FrameMaterial(), true);
            AoCollider("AO Frame", frameMesh);

            var builders = new MeshBuilder[ChunkCount];
            var terrainVerts = new int[ChunkCount];
            var meshes = new Mesh[ChunkCount];
            int verts = baseMesh.vertexCount, tris = baseMesh.triangles.Length / 3;
            for (int k = 0; k < ChunkCount; k++)
            {
                builders[k] = BuildChunk(k, out terrainVerts[k]);
                meshes[k] = builders[k].ToMesh("BoxChunk" + k);
                chunkFilters[k] = Spawn("Chunk " + k, meshes[k], SnowMaterial, true).GetComponent<MeshFilter>();
                chunkColliders[k] = AoCollider("AO " + k, meshes[k]);
                verts += meshes[k].vertexCount; tris += builders[k].TriangleCount;
            }
            double aoMs = 0;
            if (bakeAO)
            {
                var t = System.Diagnostics.Stopwatch.StartNew();
                Physics.SyncTransforms();
                var all = new List<(MeshBuilder, int, Mesh)> { (bm, 0, baseMesh), (fm, 0, frameMesh) };
                for (int k = 0; k < ChunkCount; k++) all.Add((builders[k], terrainVerts[k], meshes[k]));
                BakeAO(all);
                aoMs = t.Elapsed.TotalMilliseconds;
            }
            waterFilter = Spawn("Water", Eco ? EcoWaterMesh() : WaterMesh(), water != null ? water : Solid, false).GetComponent<MeshFilter>();
            waterHash = Eco ? layout.eco.WaterHash() : 0;
            tableFilter = null; sheenFilter = null; tableKey = int.MinValue; SyncEcoTable(); // P8: the water table in the soil cut
            Glows();
            SyncLivePieces();
            SyncPeople();
            Glass();
            SetDroplets(Eco ? layout.eco.droplets : 0f);
            LandVersion++; padHash = PadHash(); SnapBaked();
            aoPending.Clear();
            for (int k = 0; k < ChunkCount; k++) chunkHash[k] = 0;
            ChunkBuilds++;
            ChunkHashes(chunkHash, haveParts);
            System.Array.Copy(chunkHash, wantHash, ChunkCount);
            for (int i = 0; i < haveParts.Length; i++) System.Array.Copy(haveParts[i], wantParts[i], ChunkCount);
            landHash = LandHash();
            lastBuildInfo = $"{verts} verts, {tris} tris, {layout.pieces.Count} pieces, {dolls.Count} people, AO {aoMs:0} ms, total {sw.ElapsedMilliseconds} ms";
        }

        /// <summary>
        /// Refills the layout from the source and rebuilds only what changed: the chunks whose contents hash differently,
        /// the glows, and the people (kept, moved, made or removed). A changed land rebuilds everything. While
        /// <see cref="deferAO"/> is on (the time-lapse scrub, #78) at most <see cref="ScrubChunksPerFrame"/> chunks rebuild here
        /// and the others wait, one more each frame (<see cref="ChunksWaiting"/>), so a scrub step never hitches
        /// (user 2026-10-30). Returns the timing.
        /// </summary>
        public string Refresh()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            refreshFrame = Time.frameCount;
            int gc0 = System.GC.CollectionCount(0);
            var src = GetComponent<IBoxLayoutSource>();
            if (src != null) src.FillLayout(layout);
            double fillMs = sw.Elapsed.TotalMilliseconds;
            if (root == null || LandHash() != landHash)
            {
                Rebuild();
                lastChunks.Clear(); for (int k = 0; k < ChunkCount; k++) lastChunks.Add(k);
                lastRefreshInfo = "full rebuild: " + lastBuildInfo;
                return lastRefreshInfo;
            }
            uint pads = PadHash();
            if (pads != padHash) { padHash = pads; LandVersion++; } // tester 2026-12-07: the plaza stalls' ground was levelled (or let go)
            PrepareFields();
            Reserve();
            if (Eco) PruneSpots(); // #730: a lifted tree or bush leaves no spot behind for the kids, the deer or the charms
            System.Array.Clear(wantHash, 0, ChunkCount);
            tradeApart = Application.isPlaying && plannedPeople;
            ChunkHashes(wantHash, wantParts);
            PickChunks(Spread ? ScrubChunksPerFrame : ChunkCount);
            string why = logRebuilds && lastChunks.Count > 0 ? WhyRebuilt() : ""; // #632: before RebuildChunks takes the new parts
            double prepMs = sw.Elapsed.TotalMilliseconds;
            RebuildChunks(sw, out double buildMs, out double meshMs, out double aoMs);
            if (Eco && layout.eco.WaterHash() != waterHash) RefreshEcoWater();
            SyncEcoTable();
            if (!Application.isPlaying || EcoMistView.Instance == null) SetDroplets(Eco ? layout.eco.droplets : 0f); // live, the mist view eases it
            Glows();
            SyncLivePieces(); // #632
            int made = SyncPeople();
            lastRefreshMs = sw.Elapsed.TotalMilliseconds;
            RebuildMsTotal += lastRefreshMs;
            lastAoMs = aoMs;
            lastPhaseMs[0] = fillMs; lastPhaseMs[1] = prepMs - fillMs; lastPhaseMs[2] = lastChunks.Count == 0 ? 0 : buildMs - prepMs;
            lastPhaseMs[3] = lastChunks.Count == 0 ? 0 : meshMs - buildMs; lastPhaseMs[4] = aoMs;
            lastPhaseMs[5] = lastRefreshMs - lastPhaseMs[0] - lastPhaseMs[1] - lastPhaseMs[2] - lastPhaseMs[3] - aoMs;
            lastRefreshInfo = lastChunks.Count == 0
                ? $"no chunk changed, {made} new people, {lastRefreshMs:0.0} ms"
                : $"rebuilt chunk(s) {string.Join(",", lastChunks)} in {lastRefreshMs:0.0} ms (AO {aoMs:0.0} ms), {made} new people, {layout.pieces.Count} pieces, {ChunksWaiting} waiting " +
                  $"[fill {fillMs:0.0}, fields+hash {prepMs - fillMs:0.0}, build {buildMs - prepMs:0.0}, mesh+collider {meshMs - buildMs:0.0}, AO {aoMs:0.0}, rest {lastRefreshMs - meshMs - aoMs:0.0}, gc {System.GC.CollectionCount(0) - gc0}]" + why;
            if (logRebuilds && lastChunks.Count > 0) Debug.Log("[BoxView] " + lastRefreshInfo);
            return lastRefreshInfo;
        }

        /// <summary>Chunks one <see cref="deferAO"/> refresh, or one frame after it, may rebuild (#78).</summary>
        public const int ScrubChunksPerFrame = 1;
        /// <summary>Chunks whose new look waits for a frame of their own.</summary>
        public int ChunksWaiting { get { int n = 0; for (int k = 0; k < ChunkCount; k++) if (wantHash[k] != chunkHash[k]) n++; return n; } }

        // What the layout wants each chunk to hash to, and how many refreshes each has waited (the longest wait goes first).
        readonly uint[] wantHash = new uint[ChunkCount];
        // #632: the same, part by part (BoxView.HashParts), for the rebuild log's "why".
        uint[][] wantPartsBuf, havePartsBuf;
        uint[][] wantParts => wantPartsBuf ??= NewParts();
        uint[][] haveParts => havePartsBuf ??= NewParts();

        /// <summary>#632: which parts of each chunk picked for a rebuild changed, e.g. " why 1: eco; 3: pieces, eco".</summary>
        string WhyRebuilt()
        {
            var sb = new System.Text.StringBuilder(" why");
            foreach (int k in lastChunks)
            {
                sb.Append(' ').Append(k).Append(':');
                bool any = false;
                for (int i = 0; i < HashParts.Length; i++)
                    if (wantParts[i][k] != haveParts[i][k]) { sb.Append(any ? ", " : " ").Append(HashParts[i]); any = true; }
                if (!any) sb.Append(" new");
                sb.Append(';');
            }
            return sb.ToString();
        }
        readonly int[] chunkWaited = new int[ChunkCount];
        int refreshFrame = -1;
        /// <summary>Milliseconds the last catch-up chunk took (tests time these with the scrub steps).</summary>
        [System.NonSerialized] public double lastWaitingMs;

        /// <summary>Fills <see cref="lastChunks"/> with up to <paramref name="budget"/> dirty chunks, longest waiting first.</summary>
        void PickChunks(int budget)
        {
            lastChunks.Clear();
            for (int k = 0; k < ChunkCount; k++)
            {
                if (wantHash[k] == chunkHash[k]) { chunkWaited[k] = 0; continue; }
                chunkWaited[k]++;
                lastChunks.Add(k);
            }
            if (lastChunks.Count <= budget) return;
            lastChunks.Sort((a, b) => chunkWaited[a] != chunkWaited[b] ? chunkWaited[b].CompareTo(chunkWaited[a]) : a.CompareTo(b));
            lastChunks.RemoveRange(budget, lastChunks.Count - budget);
            lastChunks.Sort();
        }

        /// <summary>Rebuilds <see cref="lastChunks"/> to <see cref="wantHash"/> from the layout as it is.</summary>
        void RebuildChunks(System.Diagnostics.Stopwatch sw, out double buildMs, out double meshMs, out double aoMs)
        {
            var builders = new List<(int k, MeshBuilder mb, int tv, Mesh mesh)>();
            var built = new MeshBuilder[lastChunks.Count];
            var tvs = new int[lastChunks.Count];
            // The dirty chunks build side by side on worker threads (pure maths into their own builders).
            // The catch-up after a stroke draws a chunk a frame before it bakes it (aoQueue): it carries the old AO too, or each
            // quarter would flash flat for that frame.
            bool defer = bakeAO && deferAO, carry = bakeAO && carryAo && (deferAO || spreadCatchUp);
            System.Threading.Tasks.Parallel.For(0, lastChunks.Count, i =>
            {
                int k = lastChunks[i];
                built[i] = BuildChunk(k, out tvs[i]);
                // #624: a chunk built without the bake keeps the AO it had, so the stroked quarter doesn't go flat and bright.
                if (carry) CarryAo(built[i], tvs[i], aoMemory[k]);
            });
            buildMs = sw.Elapsed.TotalMilliseconds;
            for (int i = 0; i < lastChunks.Count; i++)
            {
                int k = lastChunks[i], tv = tvs[i];
                var mb = built[i];
                var mesh = mb.ToMesh("BoxChunk" + k);
                var old = chunkFilters[k].sharedMesh;
                chunkFilters[k].sharedMesh = mesh;
                // The collider is only there for the AO rays: a deferred chunk cooks it when it bakes (every deferred chunk
                // rebuilds together, FlushAo).
                if (!defer) chunkColliders[k].sharedMesh = mesh;
                Kill(old);
                builders.Add((k, mb, tv, mesh));
                chunkHash[k] = wantHash[k];
                for (int pi = 0; pi < HashParts.Length; pi++) haveParts[pi][k] = wantParts[pi][k]; // #632
                SnapBaked(k);
                ChunkBuilds++;
                chunkWaited[k] = 0;
            }
            meshMs = sw.Elapsed.TotalMilliseconds;
            aoMs = 0;
            if (defer) foreach (var (k, _, _, _) in builders) aoPending.Add(k);
            else if (bakeAO && builders.Count > 0 && spreadCatchUp)
            {
                // Catching up after a stroke (#277): the chunk is drawn now, its AO is baked next frame from the builder kept here, so no
                // frame pays for both the build and the bake.
                foreach (var b in builders) { aoPending.Remove(b.k); DropQueuedAo(b.k); aoQueue.Add(b); }
                return;
            }
            else if (bakeAO && builders.Count > 0)
            {
                foreach (var (k, _, _, _) in builders) aoPending.Remove(k);
                var t = System.Diagnostics.Stopwatch.StartNew();
                Physics.SyncTransforms();
                var all = new List<(MeshBuilder, int, Mesh)>();
                foreach (var (_, mb, tv, mesh) in builders) all.Add((mb, tv, mesh));
                BakeAO(all);
                aoMs = t.Elapsed.TotalMilliseconds;
            }
            foreach (var (_, mb, _, _) in builders) mb.Free();
        }

        readonly List<(int k, MeshBuilder mb, int tv, Mesh mesh)> aoQueue = new();

        /// <summary>#624: the AO a chunk had at its last bake, by sample key (<see cref="PackKey"/>), by ground cell
        /// (<see cref="AoCellSize"/>, for samples the bake never saw, such as a new grass tuft) and on average.</summary>
        sealed class AoMemory
        {
            public readonly Dictionary<long, float> byKey;
            public readonly Dictionary<int, float> byCell = new();
            public float mean = 1f;
            public AoMemory(int keys) { byKey = new Dictionary<long, float>(keys); }
        }
        readonly AoMemory[] aoMemory = new AoMemory[ChunkCount];
        const float AoCellSize = 0.05f; // half a site cell
        /// <summary>Tests turn it off to see the old look (a stroked chunk with no AO at all).</summary>
        [System.NonSerialized] public bool carryAo = true;

        /// <summary>Mean vertex AO (colour alpha) of chunk <paramref name="k"/> as drawn now; 1 = no shading.</summary>
        public float ChunkAoMean(int k)
        {
            var mesh = chunkFilters[k] != null ? chunkFilters[k].sharedMesh : null;
            if (mesh == null || mesh.vertexCount == 0) return 1f;
            var cols = new List<Color>(mesh.vertexCount);
            mesh.GetColors(cols);
            double s = 0; foreach (var c in cols) s += c.a;
            return cols.Count > 0 ? (float)(s / cols.Count) : 1f;
        }

        static int AoCell(float x, float z) => (Mathf.FloorToInt(x / AoCellSize) + 2048) | ((Mathf.FloorToInt(z / AoCellSize) + 2048) << 12);

        /// <summary>Which chunk a mesh is drawn as, or -1 (the base and the frame).</summary>
        int ChunkOfMesh(Mesh mesh)
        {
            for (int k = 0; k < ChunkCount; k++) if (chunkFilters[k] != null && chunkFilters[k].sharedMesh == mesh) return k;
            return -1;
        }

        /// <summary>Keeps a finished bake of chunk <paramref name="k"/> for <see cref="CarryAo"/>.</summary>
        void RememberAo(int k, AoWork w)
        {
            var m = new AoMemory(w.nk);
            var sum = new Dictionary<int, Vector2>();
            double total = 0;
            for (int id = 0; id < w.nk; id++)
            {
                float a = w.ao[id];
                m.byKey[w.keys[id]] = a;
                total += a;
                var o = w.origins[id];
                int c = AoCell(o.x, o.z);
                sum.TryGetValue(c, out var s);
                sum[c] = new Vector2(s.x + a, s.y + 1f);
            }
            foreach (var kv in sum) m.byCell[kv.Key] = kv.Value.x / kv.Value.y;
            if (w.nk > 0) m.mean = (float)(total / w.nk);
            aoMemory[k] = m;
        }

        /// <summary>
        /// #624: writes the remembered AO into a chunk built without the bake (a mist stroke, #277; the time-lapse scrub, #78),
        /// keyed the same way <see cref="AoBegin"/> keys its samples. A sample the last bake didn't have takes its ground cell's
        /// AO, else the chunk's mean. Runs on worker threads: it only reads the memory, which changes on the main thread.
        /// </summary>
        static void CarryAo(MeshBuilder mb, int terrainVerts, AoMemory m)
        {
            if (m == null) return;
            var verts = mb.verts; var norms = mb.normals; var uvs = mb.uvs; var colors = mb.colors;
            int nv = verts.Count;
            float Look(long key, Vector3 p)
            {
                if (m.byKey.TryGetValue(key, out float a)) return a;
                return m.byCell.TryGetValue(AoCell(p.x, p.z), out a) ? a : m.mean;
            }
            void Set(int i, float a) { var c = colors[i]; c.a = a; colors[i] = c; }
            for (int i = 0; i < terrainVerts && i < nv; i++) Set(i, Look(PackKey(verts[i], default, false), verts[i]));
            for (int i = terrainVerts; i + 2 < nv; i += 3)
            {
                Vector3 a = verts[i], b = verts[i + 1], c = verts[i + 2], n = norms[i];
                float area = Vector3.Cross(b - a, c - a).sqrMagnitude;
                if (area < 0.000025f || uvs[i].x > 0.5f)
                {
                    var mid = (a + b + c) * (1f / 3f);
                    float v = Look(PackKey(mid, n, true), mid);
                    Set(i, v); Set(i + 1, v); Set(i + 2, v);
                    continue;
                }
                for (int q = 0; q < 3; q++) Set(i + q, Look(PackKey(verts[i + q], n, true), verts[i + q]));
            }
        }

        void DropQueuedAo(int k)
        {
            for (int i = aoQueue.Count - 1; i >= 0; i--) if (aoQueue[i].k == k) { aoQueue[i].mb.Free(); aoQueue.RemoveAt(i); }
        }

        void BakeQueuedAo()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var (k, mb, tv, mesh) = aoQueue[0];
            aoQueue.RemoveAt(0);
            if (chunkFilters[k] != null && chunkFilters[k].sharedMesh == mesh)
            {
                Physics.SyncTransforms();
                BakeAO(new List<(MeshBuilder, int, Mesh)> { (mb, tv, mesh) });
            }
            mb.Free();
            lastWaitingMs = sw.Elapsed.TotalMilliseconds;
            RebuildMsTotal += lastWaitingMs;
        }

        /// <summary>A frame without a refresh: the next waiting chunk (the layout has not moved on since it was hashed).</summary>
        void BuildWaitingChunk()
        {
            if (root != null && aoQueue.Count > 0 && refreshFrame != Time.frameCount) { BakeQueuedAo(); return; }
            if (root == null || !Spread || refreshFrame == Time.frameCount) return;
            if (ChunksWaiting == 0) { spreadCatchUp = false; return; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            PickChunks(ScrubChunksPerFrame);
            RebuildChunks(sw, out _, out _, out _);
            lastWaitingMs = sw.Elapsed.TotalMilliseconds;
            RebuildMsTotal += lastWaitingMs;
        }

        /// <summary>Debug hook: rebuild every box in the scene (after editing a layout from `script eval`).</summary>
        public static string DebugRebuild()
        {
            var s = "";
            foreach (var b in FindObjectsByType<BoxView>(FindObjectsSortMode.None)) { b.Rebuild(); s += b.lastBuildInfo + "\n"; }
            return s;
        }

        /// <summary>Debug hook: refresh every box in the scene from its source (only changed chunks rebuild).</summary>
        public static string DebugRefresh()
        {
            var s = "";
            foreach (var b in FindObjectsByType<BoxView>(FindObjectsSortMode.None)) s += b.Refresh() + "\n";
            return s;
        }

        /// <summary>Debug hook: a hash of every generated mesh of the box, position and colour, per part (#115: is the river valley
        /// bit for bit what it was? Two builds of one layout must print the same).</summary>
        public static string DebugFingerprint()
        {
            var s = new System.Text.StringBuilder();
            foreach (var b in FindObjectsByType<BoxView>(FindObjectsSortMode.None))
            {
                if (b.root == null) continue;
                var whole = Hash.New();
                foreach (Transform t in b.root)
                {
                    if (!t.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || t.name.StartsWith("Glass") || t.name == "Lid" || t.name == "Glows" || t.name == "Smoke") continue;
                    var m = mf.sharedMesh;
                    var e = Hash.New();
                    foreach (var v in m.vertices) { e.Add(Mathf.RoundToInt(v.x * 2048f)); e.Add(Mathf.RoundToInt(v.y * 2048f)); e.Add(Mathf.RoundToInt(v.z * 2048f)); } // past float noise
                    var ao = Hash.New();
                    foreach (var c in m.colors32) { e.Add((uint)(c.r | c.g << 8 | c.b << 16)); ao.Add((int)c.a); }
                    s.Append($"{t.name} {m.vertexCount} {e.h:x8}/{ao.h:x8}; ");
                    whole.Add(e.h);
                }
                s.Append($"box {b.land.preset} {whole.h:x8}\n");
            }
            return s.ToString();
        }

        GameObject Spawn(string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name) { hideFlags = GenFlags };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Is anything solid of the box (a roof, a wall, a tree, a rise of the land) on the straight line between two world points, short of its
        /// end? The real meshes, so what it says is what the camera sees.</summary>
        public bool Blocked(Vector3 from, Vector3 to)
        {
            var d = to - from;
            float len = d.magnitude;
            if (len < 1e-4f) return false;
            var ray = new Ray(from, d / len);
            foreach (var c in chunkColliders)
                if (c != null && c.sharedMesh != null && c.Raycast(ray, out _, len)) return true;
            return false;
        }

        MeshCollider AoCollider(string name, Mesh mesh)
        {
            var go = new GameObject(name) { hideFlags = GenFlags | HideFlags.HideInHierarchy | HideFlags.HideInInspector, layer = AoLayer };
            go.transform.SetParent(root, false);
            var c = go.AddComponent<MeshCollider>();
            c.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
            c.sharedMesh = mesh;
            return c;
        }

        // ---------------- chunks ----------------
        /// <summary>Which quarter of the box a ground point is in: bit 0 = right (x ≥ 0), bit 1 = back (z ≥ 0).</summary>
        public static int ChunkOf(float x, float z) => (x < 0f ? 0 : 1) + (z < Land.CZ ? 0 : 2); // #658: the quarters meet at the box centre, z = CZ
        public static int ChunkOf(Vector2 p) => ChunkOf(p.x, p.y);

        static void ChunkBounds(int k, out float x0, out float x1, out float z0, out float z1)
        {
            bool right = (k & 1) != 0, back = (k & 2) != 0;
            x0 = right ? 0f : -Land.HX; x1 = right ? Land.HX : 0f;
            z0 = back ? Land.CZ : Land.ZMin; z1 = back ? Land.ZMax : Land.CZ;
        }

        MeshBuilder BuildChunk(int k, out int terrainVerts)
        {
            var mb = MeshBuilder.Rent(seed * 31 + k * 7);
            Terrain(mb, k);
            terrainVerts = mb.VertexCount;
            // #861 dress 2: the ground's own vertices say so (UV1 = (0, GroundFlag): no lamp, no flame, no frame, no paving), so the shader lays
            // winter's snow over its bare earth (paths, trails, worn rings) as over the grass; never the desert's, whose ground is sand
            if (Co.look.setting != BoxSetting.DesertOasis)
                for (int i = 0; i < terrainVerts; i++) if (mb.lamps[i] == Vector2.zero) mb.lamps[i] = new Vector2(0f, GroundFlag);
            foreach (var f in layout.fields)
                if (f.polygon != null && f.polygon.Length >= 3 && ChunkOf(Centroid(f.polygon)) == k) FieldMesh(mb, f);
            foreach (var p in layout.pieces)
                if (!p.live && ChunkOf(p.x, p.z) == k && !HiddenPieces.Contains(p.seed)) PieceMesh(mb, p); // #632: live pieces are their own objects; #897: a house the upgrade beat draws itself
            foreach (var br in layout.bridges)
                if (ChunkOf(br.centre.x, br.centre.y) == k) { int b0 = mb.VertexCount; Bridges.Build(mb, br, land.Height); mb.FlagBuilt(b0); } // #889: snow on the deck and rails
            if (layout.pavings.Count > 0)
            {
                // #861: the paved squares, in the town square's stone (BoxView.Cobble's colours); step 1: the plaza's packed-earth floor, and
                // a few loose stones on the worn ring round each square
                var stone = Color.Lerp(Palette.Stone, Co.path, 0.2f);
                for (int q = 0; q < layout.pavings.Count; q++)
                {
                    var pv = layout.pavings[q];
                    if (ChunkOf(pv.centre) != k) continue;
                    var floor = pv.kind == ClearingKind.Dirt ? Color.Lerp(Co.dirt, Co.path, 0.25f) : Color.Lerp(stone, Co.rockDark, 0.55f);
                    Paving.Build(mb, pv, land.Height, stone, floor, Co.rockLight, Color.Lerp(Co.dirt, Co.path, 0.25f)); // step 2b: a centre's plaza floor
                    Paving.LooseStones(mb, pv, land.Height, stone, Co.rockLight, seed * 31 + q, layout.pavings,
                        ribbons.Count > 0 ? (System.Func<Vector2, bool>)(p => PavedDist(p.x, p.y) < PavedRoads.HalfWidth + 0.01f) : null); // step 3: none on a road
                }
            }
            foreach (var (face, front, halfW) in layout.doorSteps)
            {
                // #861 (owner 2026-12-02): the church door's stone step down to its square, in the squares' stone
                if (ChunkOf(face.x, face.y) != k) continue;
                var stone = Color.Lerp(Palette.Stone, Co.path, 0.2f);
                Paving.DoorStep(mb, face, front, halfW, land.Height, layout.pavings, stone, Color.Lerp(stone, Co.rockDark, 0.55f));
            }
            if (ribbons.Count > 0)
            {
                // #861 step 3: the town's paved roads, in the squares' stone and grout
                var stone = Color.Lerp(Palette.Stone, Co.path, 0.2f);
                int tris = 0;
                foreach (var r in ribbons)
                    if (ChunkOf(r.Mid) == k) tris += PavedRoads.Build(mb, r, land.Height, stone, Color.Lerp(stone, Co.rockDark, 0.55f), Co.rockLight);
                roadTris[k] = tris;
            }
            else roadTris[k] = 0;
            Nature(mb, k);
            return mb;
        }

        /// <summary>#861 dress 2: UV1.y on the ground's own vertices (Stylized.shader SeasonColour: the earth's winter cover).</summary>
        public const float GroundFlag = 7f;
        /// <summary>#861 dress 2 [est]: the kerb's shade on the grass beside a paved square or road (a town's: no earth apron).</summary>
        public const float KerbShade = 0.035f;

        readonly int[] roadTris = new int[4];

        /// <summary>#861 tweak: the buildings a paved road stops at (their lots, a few cm in from the edge [est]).</summary>
        static readonly HashSet<PieceKind> RoadStops = new()
        {
            PieceKind.Home, PieceKind.Granary, PieceKind.Windmill, PieceKind.Lumbermill, PieceKind.Market, PieceKind.Tavern, PieceKind.Church,
            PieceKind.Watermill, PieceKind.Smithy, PieceKind.Dyer, PieceKind.Shop, PieceKind.Workshop, PieceKind.Guildhall, PieceKind.Barn,
            PieceKind.Kiln, PieceKind.Bakery,
        };

        public static System.Func<Vector2, bool> UnderBuilding(BoxLayout layout)
        {
            var lots = new List<(Vector2 c, Vector2 a, Vector2 f, float hw, float hd)>();
            foreach (var p in layout.pieces)
            {
                if (!RoadStops.Contains(p.kind) || p.grow < 0.5f) continue;
                float r = p.yaw * Mathf.Deg2Rad;
                lots.Add((p.Pos, new Vector2(Mathf.Cos(r), -Mathf.Sin(r)), new Vector2(Mathf.Sin(r), Mathf.Cos(r)), p.w * 0.5f - 0.03f, p.d * 0.5f - 0.03f));
            }
            if (lots.Count == 0) return null;
            return q =>
            {
                foreach (var l in lots)
                {
                    var d = q - l.c;
                    if (Mathf.Abs(Vector2.Dot(d, l.a)) < l.hw && Mathf.Abs(Vector2.Dot(d, l.f)) < l.hd) return true;
                }
                return false;
            };
        }

        static Rect FieldBox(FieldData f)
        {
            if (f.polygon == null || f.polygon.Length == 0) return Rect.zero;
            Vector2 min = f.polygon[0], max = f.polygon[0];
            foreach (var q in f.polygon) { min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Vector2 Centroid(Vector2[] poly)
        {
            var c = Vector2.zero;
            foreach (var q in poly) c += q;
            return c / poly.Length;
        }

        // FNV-1a over the bits of whatever touches a chunk.
        struct Hash
        {
            public uint h;
            public static Hash New() => new() { h = 2166136261u };
            public void Add(uint v) { unchecked { for (int i = 0; i < 4; i++) { h ^= (v >> (i * 8)) & 0xFF; h *= 16777619u; } } }
            public void Add(int v) => Add((uint)v);
            public void Add(bool v) => Add(v ? 1u : 0u);
            public void Add(float v) => Add((uint)System.BitConverter.SingleToInt32Bits(v));
            public void Add(Vector2 v) { Add(v.x); Add(v.y); }
        }

        /// <summary>Mixes an item's hash into every chunk its box (grown by the reach of nature checks, the path fringe
        /// and the fire's warm pool) overlaps.</summary>
        static void Into(uint[] h, float minX, float minZ, float maxX, float maxZ, uint v)
        {
            const float M = 0.22f;
            for (int k = 0; k < ChunkCount; k++)
            {
                ChunkBounds(k, out float x0, out float x1, out float z0, out float z1);
                if (k % 2 == 0) x0 -= 9f; else x1 += 9f; // outer edges reach anything outside the land
                if (k < 2) z0 -= 9f; else z1 += 9f;
                if (maxX < x0 - M || minX > x1 + M || maxZ < z0 - M || minZ > z1 + M) continue;
                unchecked { h[k] = (h[k] ^ v) * 16777619u + 0x9E3779B9u; }
            }
        }

        /// <summary>#632: the parts of a chunk's hash, kept apart so the rebuild log can say which one changed.</summary>
        static readonly string[] HashParts = { "base", "eco", "bushes", "pieces", "fields", "paths", "clearings", "trees", "boulders", "bridges", "canals", "pads" };
        uint[][] NewParts() { var a = new uint[HashParts.Length][]; for (int i = 0; i < a.Length; i++) a[i] = new uint[ChunkCount]; return a; }

        void ChunkHashes(uint[] h, uint[][] parts)
        {
            foreach (var a in parts) System.Array.Clear(a, 0, ChunkCount);
            var g = Hash.New();
            g.Add(seed); g.Add(NX); g.Add(NZ); g.Add(layout.autoNature); g.Add(layout.autoTrees); g.Add(layout.natureDensity);
            g.Add(layout.reeds); g.Add(layout.townPaving); g.Add(bakeAO); g.Add(aoRays); g.Add(aoDistance);
            for (int k = 0; k < ChunkCount; k++) parts[0][k] = g.h + (uint)k;
            if (Eco)
                for (int k = 0; k < ChunkCount; k++)
                {
                    ChunkBounds(k, out float ex0, out float ex1, out float ez0, out float ez1);
                    parts[1][k] = layout.eco.HashRect(ex0 - 0.25f, ex1 + 0.25f, ez0 - 0.25f, ez1 + 0.25f);
                }
            if (Eco)
                lock (BushSpots)
                    foreach (int c in HiddenBushes) // #424: a bush the thicket's arrival draws (and gives back) rebuilds its chunk
                    {
                        float bx = AquariumCiv.Sim.Settle.SiteMap.CXc(c), bz = AquariumCiv.Sim.Settle.SiteMap.CZc(c);
                        Into(parts[2], bx - 0.15f, bz - 0.15f, bx + 0.15f, bz + 0.15f, unchecked((uint)c * 2654435761u + 424u));
                    }
            foreach (var p in layout.pieces)
            {
                var e = Hash.New();
                e.Add((int)p.kind); e.Add(p.x); e.Add(p.z); e.Add(p.yaw); e.Add(p.w); e.Add(p.d); e.Add((int)p.era); e.Add((int)p.roof);
                e.Add(p.storeys); e.Add(p.chimney); e.Add(p.seed); e.Add(p.variant); e.Add(p.live); e.Add((int)p.houseSet); e.Add(p.houseLook); // #894
                if (!p.live) e.Add(p.grow); // #632: a live piece's grow scales its own object (SyncLivePieces), not the chunk
                e.Add(HiddenPieces.Contains(p.seed)); // #897
                if (HourParts(p.kind)) e.Add(tradeApart); // B87/B90
                float r = PieceRadius(p) + (p.kind == PieceKind.Fire ? 0.6f : 0f);
                Into(parts[3], p.x - r, p.z - r, p.x + r, p.z + r, e.h);
            }
            foreach (var f in layout.fields)
            {
                if (f.polygon == null || f.polygon.Length == 0) continue;
                var e = Hash.New();
                Vector2 min = f.polygon[0], max = f.polygon[0];
                foreach (var q in f.polygon) { e.Add(q); min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
                e.Add((int)f.crop); e.Add(f.rowYaw); e.Add(f.fence); e.Add(f.gateEdge); e.Add(f.seed);
                Into(parts[4], min.x - 0.1f, min.y - 0.1f, max.x + 0.1f, max.y + 0.1f, e.h);
            }
            foreach (var path in layout.paths)
            {
                if (path.points == null) continue;
                for (int i = 0; i + 1 < path.points.Length; i++)
                {
                    Vector2 a = path.points[i], b = path.points[i + 1];
                    var e = Hash.New(); e.Add(a); e.Add(b); e.Add((int)path.tier); e.Add(path.cobbled); e.Add(path.paved);
                    Into(parts[5], Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), e.h);
                }
            }
            foreach (var r in ribbons) Into(parts[5], r.min.x, r.min.y, r.max.x, r.max.y, r.hash); // #861 step 3: built in its middle's chunk
            foreach (var c in layout.clearings)
            {
                var e = Hash.New(); e.Add(c.centre); e.Add(c.radius); e.Add((int)c.kind); e.Add(c.halfW); e.Add(c.halfD); e.Add(c.yaw); e.Add(c.corner);
                e.Add(c.merged); e.Add(c.inset); e.Add(c.lift); if (c.Fielded) { e.Add(c.fieldOrigin); e.Add(c.fieldNX); foreach (float v in c.field) e.Add(v); } // #861 step 2b
                float r = c.radius + 0.12f;
                Into(parts[6], c.centre.x - r, c.centre.y - r, c.centre.x + r, c.centre.y + r, e.h);
            }
            foreach (var t in layout.trees)
            {
                var e = Hash.New(); e.Add(t.pos); e.Add(t.scale); e.Add(t.pine); e.Add((int)t.shape);
                float r = 0.2f * t.scale;
                Into(parts[7], t.pos.x - r, t.pos.y - r, t.pos.x + r, t.pos.y + r, e.h);
            }
            foreach (var b in layout.boulders)
            {
                var e = Hash.New(); e.Add(b.pos); e.Add(b.radius); e.Add(b.shade);
                Into(parts[8], b.pos.x - b.radius, b.pos.y - b.radius, b.pos.x + b.radius, b.pos.y + b.radius, e.h);
            }
            foreach (var br in layout.bridges)
            {
                var e = Hash.New(); e.Add(br.centre); e.Add(br.dir); e.Add(br.length); e.Add(br.width); e.Add((int)br.era);
                Into(parts[9], br.centre.x - 0.3f, br.centre.y - 0.3f, br.centre.x + 0.3f, br.centre.y + 0.3f, e.h);
            }
            foreach (var cn in layout.canals)
            {
                if (cn == null || cn.Length == 0) continue;
                var e = Hash.New();
                Vector2 min = cn[0], max = cn[0];
                foreach (var q in cn) { e.Add(q); min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
                Into(parts[10], min.x - 0.1f, min.y - 0.1f, max.x + 0.1f, max.y + 0.1f, e.h);
            }
            if (land.pads != null) // tester 2026-12-07: the plaza stalls' levelled ground rebuilds the chunks it lies in
                foreach (var pd in land.pads)
                {
                    var e = Hash.New(); e.Add(pd.x); e.Add(pd.z); e.Add(pd.yaw); e.Add(pd.hw); e.Add(pd.hd); e.Add(pd.y);
                    float r = Mathf.Max(pd.hw, pd.hd) + AquariumCiv.Sim.Settle.Terrain.PadSkirt;
                    Into(parts[11], pd.x - r, pd.z - r, pd.x + r, pd.z + r, e.h);
                }
            for (int k = 0; k < ChunkCount; k++)
            {
                uint v = 2166136261u;
                foreach (var a in parts) unchecked { v = (v ^ a[k]) * 16777619u; }
                h[k] = v;
            }
        }

        /// <summary>Tester 2026-12-07: the levelled ground (Land.pads) as last built; a change bumps <see cref="LandVersion"/> so the
        /// height caches (EcoSurface) refill, while only the chunks it lies in are rebuilt.</summary>
        uint padHash;
        uint PadHash()
        {
            var e = Hash.New();
            if (land.pads != null) foreach (var pd in land.pads) { e.Add(pd.x); e.Add(pd.z); e.Add(pd.yaw); e.Add(pd.hw); e.Add(pd.hd); e.Add(pd.y); }
            return e.h;
        }

        uint LandHash()
        {
            var e = Hash.New();
            e.Add(land.preset); e.Add(land.mirror); e.Add(land.noiseOffset); e.Add(land.pond); e.Add(land.centre); e.Add(seed); e.Add(NX); e.Add(NZ);
            e.Add(layout.eco.on); // P8: the living land swaps the base (no fixed pond rim): switching it rebuilds the box
            return e.h;
        }

        // ---------------- distance fields (paths per tier, canals) ----------------
        const float FieldRes = 0.025f, PathRange = 0.3f, CanalRange = 0.12f;
        static readonly int FX = Mathf.CeilToInt(2f * Land.HX / FieldRes) + 1, FZ = Mathf.CeilToInt(2f * Land.HZ / FieldRes) + 1;
        readonly float[][] pathField = new float[3][];
        /// <summary>Cobbled paths below road tier (#34/#90), per tier; only filled while there are any.</summary>
        readonly float[][] cobbleField = new float[3][];
        bool anyCobbled;
        float[] canalField, shoreField;
        /// <summary>#861 step 3: the town's paved roads as ribbons (PavedRoads), and the distance to their centrelines (the ground under
        /// them, where people stand on them); empty / null outside a town.</summary>
        List<PavedRoads.Ribbon> ribbons = new();
        /// <summary>The town's paved roads as drawn (shots and tests).</summary>
        public IReadOnlyList<PavedRoads.Ribbon> PavedRibbons => ribbons;
        float[] pavedField;
        /// <summary>#861 step 3: triangles of paved road in the last full build (the step's cost check).</summary>
        public int PavedRoadTris => roadTris[0] + roadTris[1] + roadTris[2] + roadTris[3];
        const float ShoreRange = 0.45f;

        /// <summary>Signed distance to the shoreline (negative in the pond), capped at ±<see cref="ShoreRange"/>, on the
        /// field grid: the ground colour and the free-spot checks read it instead of walking the shore per triangle.</summary>
        void ShoreField()
        {
            Fill(ref shoreField, ShoreRange);
            for (int i = 0; i < shore.Length; i++) Stamp(shoreField, shore[i], shore[(i + 1) % shore.Length], ShoreRange);
            Vector2 min = shore[0], max = shore[0];
            foreach (var q in shore) { min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
            for (int j = 0; j < FZ; j++)
                for (int i = 0; i < FX; i++)
                {
                    var p = new Vector2(-Land.HX + i * FieldRes, Land.ZMin + j * FieldRes);
                    if (p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y || !InPolygon(shore, p)) continue;
                    shoreField[j * FX + i] = -shoreField[j * FX + i];
                }
        }

        float ShoreSD(float x, float z) => Eco ? EcoShoreSD(x, z) : Sample(shoreField, x, z, ShoreRange);

        /// <summary>Stamps every path (by tier) and canal into distance grids, so painting the ground and finding free
        /// spots don't walk every polyline for every triangle.</summary>
        void PrepareFields()
        {
            for (int t = 0; t < 3; t++) Fill(ref pathField[t], PathRange);
            anyCobbled = false;
            foreach (var path in layout.paths)
                if (!layout.townPaving && path.cobbled && path.tier != PathTier.Road && path.points != null && path.points.Length > 0) { anyCobbled = true; break; }
            if (anyCobbled) for (int t = 0; t < 3; t++) Fill(ref cobbleField[t], PathRange);
            Fill(ref canalField, CanalRange);
            foreach (var path in layout.paths)
            {
                var pts = path.points;
                if (pts == null || pts.Length == 0) continue;
                var f = pathField[(int)path.tier];
                var cf = anyCobbled && path.cobbled && path.tier != PathTier.Road ? cobbleField[(int)path.tier] : null;
                if (pts.Length == 1) { Stamp(f, pts[0], pts[0], PathRange); if (cf != null) Stamp(cf, pts[0], pts[0], PathRange); continue; }
                var last = pts[0];
                for (int i = 1; i < pts.Length; i++)
                {
                    if (i < pts.Length - 1 && (pts[i] - last).sqrMagnitude < 0.05f * 0.05f) continue; // coarser for the field
                    Stamp(f, last, pts[i], PathRange);
                    if (cf != null) Stamp(cf, last, pts[i], PathRange);
                    last = pts[i];
                }
            }
            foreach (var cn in layout.canals)
            {
                if (cn == null || cn.Length == 0) continue;
                if (cn.Length == 1) Stamp(canalField, cn[0], cn[0], CanalRange);
                for (int i = 0; i + 1 < cn.Length; i++) Stamp(canalField, cn[i], cn[i + 1], CanalRange);
            }
            // #861 step 3: the town's roads as paved ribbons (stopping over a dug channel: the bridge carries the way)
            // #861 tweak: a road stops at a building's lot (the sim's road data untouched)
            ribbons = layout.townPaving ? PavedRoads.Ribbons(layout.paths, layout.pavings, q => CanalDist(q.x, q.y) < 0.1f, UnderBuilding(layout)) : new List<PavedRoads.Ribbon>();
            if (ribbons.Count == 0) pavedField = null;
            else
            {
                Fill(ref pavedField, PathRange);
                foreach (var r in ribbons)
                    for (int i = 0; i + 1 < r.p.Length; i++) Stamp(pavedField, r.p[i], r.p[i + 1], PathRange);
            }
        }

        /// <summary>#861 step 3: distance to the nearest paved road's centreline (<see cref="PathRange"/> when far or none).</summary>
        float PavedDist(float x, float z) => pavedField == null ? PathRange : Sample(pavedField, x, z, PathRange);

        static void Fill(ref float[] f, float v)
        {
            if (f == null || f.Length != FX * FZ) f = new float[FX * FZ]; // #658: a field built before the land grew is the wrong size
            for (int i = 0; i < f.Length; i++) f[i] = v;
        }

        static void Stamp(float[] f, Vector2 a, Vector2 b, float range)
        {
            int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - range + Land.HX) / FieldRes));
            int i1 = Mathf.Min(FX - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + range + Land.HX) / FieldRes));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - range - Land.ZMin) / FieldRes));
            int j1 = Mathf.Min(FZ - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + range - Land.ZMin) / FieldRes));
            float abx = b.x - a.x, abz = b.y - a.y, len2 = abx * abx + abz * abz;
            for (int j = j0; j <= j1; j++)
            {
                float pz = Land.ZMin + j * FieldRes;
                for (int i = i0; i <= i1; i++)
                {
                    float px = -Land.HX + i * FieldRes;
                    float t = len2 < 1e-10f ? 0f : Mathf.Clamp01(((px - a.x) * abx + (pz - a.y) * abz) / len2);
                    float dx = px - (a.x + abx * t), dz = pz - (a.y + abz * t);
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    int idx = j * FX + i;
                    if (d < f[idx]) f[idx] = d;
                }
            }
        }

        static float Sample(float[] f, float x, float z, float far)
        {
            if (f == null) return far;
            float fx = (x + Land.HX) / FieldRes, fz = (z - Land.ZMin) / FieldRes;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            if (i < 0 || j < 0 || i >= FX - 1 || j >= FZ - 1 || f.Length != FX * FZ) return far;
            float u = fx - i, v = fz - j;
            int o = j * FX + i;
            return (f[o] * (1 - u) + f[o + 1] * u) * (1 - v) + (f[o + FX] * (1 - u) + f[o + FX + 1] * u) * v;
        }

        float CanalDist(float x, float z) => Sample(canalField, x, z, CanalRange);

        /// <summary>The terrain's height with canals carved in (the dug channels sit a little below the land).</summary>
        public float GroundHeight(float x, float z)
        {
            float h = land.Height(x, z);
            float d = CanalDist(x, z);
            return d >= CanalRange ? h : h - 0.045f * (1f - Land.Smooth(0.035f, 0.085f, d));
        }

        /// <summary>#274: where people stand: the land, or the deck of a bridge when the point is on one.</summary>
        public float SurfaceHeight(float x, float z)
        {
            float h = land.Height(x, z);
            var ice = IceView.Instance; // #618: on a frozen pond big enough, people stand on the ice
            if (ice != null && ice.IceTop(x, z, out float iy) && iy > h) return iy;
            if (layout != null)
            {
                float top = -1f, centreTop = -1f; // #861: people stand on the paving (step 1: on the higher slab where two lie one on the other, the plaza's middle)
                bool onEarth = false;
                foreach (var pv in layout.pavings)
                {
                    float dx = x - pv.centre.x, dz = z - pv.centre.y;
                    if (dx * dx + dz * dz > pv.radius * pv.radius + 0.01f) continue;
                    if (pv.merged || pv.Edge(new Vector2(x, z)) >= 0f) continue;
                    float at = (pv.kind == ClearingKind.Dirt ? Paving.BaseLift : Paving.Top) + pv.lift;
                    if (pv.Fielded) centreTop = Mathf.Max(centreTop, at); // step 2b: a town centre's stones, but not on the plaza's earth inside it
                    else top = Mathf.Max(top, at);
                    onEarth |= pv.inset;
                }
                if (!onEarth) top = Mathf.Max(top, centreTop);
                if (top >= 0f) return h + top;
                if (pavedField != null && PavedDist(x, z) < PavedRoads.HalfWidth && CanalDist(x, z) >= 0.1f)
                    return h + Paving.Top - PavedRoads.Under; // #861 step 3: on a paved road's stones
            }
            if (layout != null)
                foreach (var b in layout.bridges)
                    if ((b.centre - new Vector2(x, z)).sqrMagnitude < 0.36f * 0.36f && Bridges.Deck(b, land.Height, new Vector2(x, z), out float y)) return Mathf.Max(h, y);
            return h;
        }

        // ---------------- queries ----------------
        public static float DistToPolyline(Vector2[] pts, Vector2 p)
        {
            float best = 99f;
            if (pts == null) return best;
            if (pts.Length == 1) return Vector2.Distance(p, pts[0]);
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                var a = pts[i]; var b = pts[i + 1];
                var ab = b - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        public static bool InPolygon(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        static float DistToRing(Vector2[] ring, Vector2 p)
        {
            float best = 99f;
            for (int i = 0; i < ring.Length; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Length];
                var ab = b - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        /// <summary>Open ground for a small prop here (not water, a path, a field, a building or a tree)? For the care layer's weeds (#37).</summary>
        public bool FreeForProp(Vector2 p, float r) => Free(p, r, taken);

        public bool InPond(Vector2 p) => Eco ? layout.eco.WaterCell(Sim.Settle.SiteMap.CellAt(p.x, p.y)) : shore != null && InPolygon(shore, p);

        /// <summary>Signed distance to the shoreline: negative in the pond.</summary>
        public float ShoreDistance(Vector2 p)
        {
            if (shore == null) shore = land.Shoreline(64);
            float d = DistToRing(shore, p);
            return InPolygon(shore, p) ? -d : d;
        }

        public static float PieceRadius(PieceData p) => p.kind switch
        {
            PieceKind.Lantern => 0.08f,
            PieceKind.Crates or PieceKind.Bench or PieceKind.LogSeat or PieceKind.SquareFurniture => 0.14f, // #861: the church square's furniture
            PieceKind.Fire => 0.48f,
            PieceKind.Woodpile or PieceKind.DryingRack or PieceKind.Well => 0.2f,
            PieceKind.Jetty => 0.5f * Mathf.Sqrt(p.w * p.w + p.d * p.d) + 0.3f,
            _ => 0.5f * Mathf.Sqrt(p.w * p.w + p.d * p.d),
        };

        void Reserve()
        {
            taken.Clear();
            foreach (var p in layout.pieces) taken.Add((p.Pos, PieceRadius(p)));
            foreach (var t in layout.trees) taken.Add((t.pos, 0.2f * t.scale));
            foreach (var b in layout.boulders) taken.Add((b.pos, b.radius));
        }

        static bool Grassy(ClearingKind k) => k == ClearingKind.Meadow || k == ClearingKind.Flowers;

        bool Free(Vector2 p, float r, List<(Vector2 p, float r)> near)
        {
            if (!land.Inside(p, r + GlassMargin)) return false;
            if (ShoreSD(p.x, p.y) < Mathf.Min(0.12f + r, ShoreRange * 0.999f)) return false;
            foreach (var (q, qr) in near) if ((p - q).sqrMagnitude < (qr + r) * (qr + r)) return false;
            foreach (var c in layout.clearings) if (!Grassy(c.kind) && c.Edge(p) < r) return false;
            foreach (var f in layout.fields)
            {
                var b = FieldBox(f);
                if (p.x < b.xMin - r - 0.06f || p.x > b.xMax + r + 0.06f || p.y < b.yMin - r - 0.06f || p.y > b.yMax + r + 0.06f) continue;
                if (InPolygon(f.polygon, p) || DistToRing(f.polygon, p) < r + 0.06f) return false;
            }
            for (int t = 0; t < 3; t++)
            {
                float d = Sample(pathField[t], p.x, p.y, PathRange), pw = PathWidth((PathTier)t) + r;
                if (d >= Mathf.Min(pw + 0.075f, PathRange * 0.999f)) continue; // past the widest margin: no noise needed (#631)
                if (d < Mathf.Min(pw + (r < 0.03f ? TuftMargin((PathTier)t, p.x, p.y) : 0.05f), PathRange * 0.999f)) return false;
            }
            if (CanalDist(p.x, p.y) < Mathf.Min(0.1f + r, CanalRange * 0.999f)) return false;
            return true;
        }

        /// <summary>#631: a trail's or path's edge wanders by about a triangle of the ground grid (0.0625), so it frays the same on both
        /// sides whatever its angle to the grid. Without it, a path along a grid axis showed one edge as a ruler line (it sat on a grid
        /// line) and the other jagged (it cut through the split triangles). A road keeps its kerb.</summary>
        static float EdgeFray(PathTier t, float x, float z) => t == PathTier.Road ? 0f : (Land.Noise(x * 14f + 3.1f, z * 14f - 1.7f) - 0.5f) * 0.06f;

        /// <summary>#631: the grass tufts keep this far off a path's edge, wandering too (a fixed margin lined them up along a straight path).</summary>
        static float TuftMargin(PathTier t, float x, float z) => t == PathTier.Road ? 0.05f : Mathf.Lerp(0.015f, 0.075f, Land.Noise(x * 11f - 5.3f, z * 11f + 2.9f));

        // ---------------- ground ----------------
        Color Cobble(float x, float z, float n)
        {
            var co = Co;
            float s = Land.Noise(x * 22f, z * 22f);
            // Stones and darker grout in a staggered grid, so the square reads as cobbles at default zoom (#91).
            float gx = x * 9f, gz = z * 9f + (Mathf.FloorToInt(x * 9f) & 1) * 0.5f;
            float fx = gx - Mathf.Floor(gx), fz = gz - Mathf.Floor(gz);
            bool grout = fx < 0.14f || fz < 0.14f;
            var stone = Color.Lerp(Color.Lerp(Palette.Stone, co.path, 0.2f), co.rockLight, s * 0.5f + (n - 0.5f) * 0.3f);
            return grout ? Color.Lerp(stone, co.rockDark, 0.55f) : stone;
        }

        Color Grass(float n, float y)
        {
            var co = Co;
            var g = n < 0.42f ? co.grassB : n < 0.66f ? co.grassA : co.grassC;
            var col = Color.Lerp(g, co.moss, Land.Smooth(Land.G + 0.35f, Land.G + 0.7f, y) * 0.5f);
            if (!co.Snowy) return col;
            // The mountain: bare rock on the way up, then the snow cap (#115).
            float line = co.look.snowLine;
            col = Color.Lerp(col, Color.Lerp(co.rock, co.rockDark, n), Land.Smooth(line - 0.45f, line - 0.12f, y + (n - 0.5f) * 0.2f));
            return Color.Lerp(col, co.snow, co.look.SnowAmount(y + (n - 0.5f) * 0.12f));
        }

        Color Meadow(float n) => Color.Lerp(Color.Lerp(Co.grassC, Co.sprout, 0.35f), Co.grassA, n * 0.5f);

        /// <summary>The ground's colour at a point (pond bed, shore, clearings, fields, canals, paths, grass) and how much
        /// it glows (the warm pool round a fire).</summary>
        public Color GroundColor(float x, float z, float y, out float glowAmount)
        {
            glowAmount = 0f;
            var p = new Vector2(x, z);
            var co = Co;
            float n = Land.Fbm(x * 1.4f, z * 1.4f + 5f);
            Color col;
            if (Eco)
            {
                if (EcoPondBed(x, z, y, out var bed)) return bed;
                col = EcoGround(x, z, y, n);
            }
            else
            {
                float sd = ShoreSD(x, z);
                if (sd < 0f) return y < Land.WaterY - 0.06f ? co.pondBed : Color.Lerp(co.sandWet, co.pondBed, Mathf.Clamp01(-sd / 0.12f));
                if (sd < 0.05f) return co.sand;
                col = Grass(n, y);
            }
            bool painted = false, paved = false;

            foreach (var c in layout.clearings)
            {
                if (Eco && Grassy(c.kind)) continue; // P8: the living land's own cover says where it's green
                float dx = x - c.centre.x, dz = z - c.centre.y, reach = c.radius + 0.2f;
                if (dx * dx + dz * dz > reach * reach) continue;
                if (c.Rect || c.Outlined || c.Fielded)
                {
                    if (c.merged || c.inset) continue; // step 2b: a square inside a town centre: the centre's own edge wears the ground
                    // #861: a paved square (the church square; step 1: the plaza, the town square) is its own slab (Paving) and keeps the paths
                    // off. Step 1 (decisions.md 2026-12-02): the ground round it is worn earth fading into the grass over Paving.Ring, and
                    // under it the same earth, so a triangle half out from under the slab shows the worn ring, not a stepped fringe
                    if (c.lift > 0f) continue; // a slab on another slab (the plaza's middle): the floor under it already wore the ground
                    // step 2a: wider and stronger (the owner found it too faint): darker trodden earth by the kerb, fading out into the grass
                    // dress 2 (owner 2026-12-02: "earth only made sense in the camp/village era"): a paved square (only a town has one) keeps
                    // no earth apron: the grass runs up to the kerb, a little darker in its shade; under the slab the same, so a triangle
                    // half out from under it fades from the kerb's shade into the grass (no yellow fringe, and nothing to stay yellow in winter)
                    bool town = c.kind == ClearingKind.Cobble;
                    float sd = c.Edge(p), ring = town ? KerbShade : Paving.Ring + 0.03f * (n - 0.5f);
                    if (sd >= ring) continue;
                    float worn = sd < 0f ? 1f : 1f - sd / ring;
                    if (town) col = Color.Lerp(col, Color.Lerp(col, co.rockDark, 0.5f), 0.45f * worn);
                    else
                    {
                        var earth = Color.Lerp(Color.Lerp(co.dirt, co.path, 0.3f), Color.Lerp(co.dirt, co.rockDark, 0.3f), worn * worn);
                        col = Color.Lerp(col, earth, 0.92f * Mathf.Pow(worn, 1.3f));
                    }
                    painted = true;
                    if (sd < 0f) paved = true;
                    continue;
                }
                float d = Vector2.Distance(p, c.centre), r = c.radius + 0.08f * (n - 0.5f);
                if (d > r + 0.12f) continue;
                if (d > r)
                {
                    if (c.kind == ClearingKind.Dirt) col = Color.Lerp(col, co.dirt, 0.35f);
                    else if (c.kind == ClearingKind.Cobble && d < r + KerbShade) col = Color.Lerp(col, Color.Lerp(col, co.rockDark, 0.5f), 0.45f * (1f - (d - r) / KerbShade)); // dress 2: the kerb's shade, no sandy edge (a town's)
                    else if (c.kind == ClearingKind.Green) col = Color.Lerp(col, co.path, Eco ? 0.15f : 0.45f); // a trodden ring round the green
                    continue;
                }
                col = c.kind switch
                {
                    // The village green: a mown lawn, brighter than the grass round it, so it reads at default zoom (#91).
                    ClearingKind.Green => Eco ? Color.Lerp(col, co.dirt, 0.3f) : Color.Lerp(Color.Lerp(co.grassC, Palette.Wheat, 0.3f), co.grassC, n * 0.35f),
                    ClearingKind.Cobble => Cobble(x, z, n),
                    ClearingKind.Yard => Color.Lerp(col, co.dirt, d < r * 0.7f ? 0.55f : 0.3f),
                    ClearingKind.Meadow => Meadow(n),
                    ClearingKind.Flowers => Color.Lerp(Meadow(n), Palette.Flowers[3], 0.15f),
                    // #704: the trodden dirt's outer band takes the ground's own colour (the living land's cover: dry, wet, green or snowy), never a fixed green
                    _ => d < r * 0.72f ? co.dirt : Color.Lerp(co.dirt, Eco ? col : co.grassB, 0.45f),
                };
                painted = !Grassy(c.kind);
            }
            if (!painted)
                foreach (var f in layout.fields)
                {
                    var b = FieldBox(f);
                    if (x < b.xMin || x > b.xMax || z < b.yMin || z > b.yMax || !InPolygon(f.polygon, p)) continue;
                    if (f.crop == CropKind.Gathering) { col = n < 0.5f ? Color.Lerp(co.dirt, col, 0.55f) : col; break; }
                    if (f.crop == CropKind.Pasture) { col = Color.Lerp(col, co.grassC, 0.45f); painted = true; break; }
                    float a = f.rowYaw * Mathf.Deg2Rad;
                    float across = x * Mathf.Cos(a) - z * Mathf.Sin(a);
                    col = (Mathf.FloorToInt(across / 0.08f) & 1) == 0 ? Palette.FieldSoil : Palette.FieldSoilLight;
                    painted = true;
                    break;
                }
            if (pavedField != null)
            {
                // #861 step 3: under a paved road the same worn earth as under a square (the slab hides it; a triangle half out from
                // under it shows earth, not a stepped fringe), fading into the ground over a narrow ring outside the kerb
                // dress 2: no earth by a paved road either (a town's): the kerb's shade on the grass, as by a paved square
                float dr = PavedDist(x, z) - PavedRoads.HalfWidth, ring = KerbShade;
                if (dr < ring)
                {
                    float worn = dr < 0f ? 1f : 1f - dr / ring;
                    col = Color.Lerp(col, Color.Lerp(col, co.rockDark, 0.5f), 0.45f * worn);
                    painted = true;
                    // #1080: an earth path is painted up to the road and on under it (the slab hides it): held off here, it left a strip of
                    // grass past every road's end, where the distance to the road is still under its half-width but no stone lies
                }
            }
            float dc = CanalDist(x, z);
            if (dc < 0.05f) { col = Color.Lerp(co.waterDeep, co.water, dc / 0.05f); painted = true; }
            else if (dc < 0.075f) { col = Color.Lerp(col, Palette.Mud, 0.55f); painted = true; }
            float thrN = (n - 0.5f) * 0.03f;
            bool onPath = false;
            for (int t = 0; t < 3 && !paved; t++) // #861: a path ends at a paved square's edge (the door's path meets it, never crosses it)
            {
                if (t == (int)PathTier.Road && pavedField != null && PavedDist(x, z) < PathRange * 0.7f) continue; // #861 step 3: the slab, not paint
                float d = Sample(pathField[t], x, z, PathRange), w = PathWidth((PathTier)t) + thrN;
                if (d >= w + 0.03f) continue; // past the most the edge frays: no noise needed (#631)
                w += EdgeFray((PathTier)t, x, z);
                if (d >= w) continue;
                col = (PathTier)t switch
                {
                    PathTier.Trail => Color.Lerp(Eco ? EcoGround(x, z, y, n) : Grass(n, y), co.dirt, 0.6f),
                    PathTier.Road => Cobble(x, z, n),
                    _ => Color.Lerp(co.path, co.dirt, (n - 0.4f) * 0.5f),
                };
                if (anyCobbled && (PathTier)t != PathTier.Road && Sample(cobbleField[t], x, z, PathRange) < w) col = Cobble(x, z, n);
                onPath = true;
            }
            if (!onPath && !painted)
                for (int t = 0; t < 3; t++)
                {
                    float d = Sample(pathField[t], x, z, PathRange), w = PathWidth((PathTier)t) + thrN + 0.035f;
                    if (d < w + 0.03f && d < w + EdgeFray((PathTier)t, x, z)) { col = Color.Lerp(col, co.dirt, 0.25f); break; }
                }
            foreach (var pc in layout.pieces)
            {
                if (pc.kind != PieceKind.Fire || Mathf.Abs(pc.x - x) > 0.6f || Mathf.Abs(pc.z - z) > 0.6f) continue;
                float d = Vector2.Distance(p, pc.Pos);
                if (d > 0.6f) continue;
                float k = 1f - d / 0.6f;
                k *= k;
                col = Color.Lerp(col, Color.Lerp(col, Palette.Glow, 0.6f), k * 0.55f);
                glowAmount = Mathf.Max(glowAmount, k * 0.07f);
            }
            return col;
        }

        /// <summary>One quarter of the terrain grid (the grid is even, so the quarters meet on grid lines), in row bands
        /// built in parallel (the ground colour only reads the layout and the fields) and appended in order.</summary>
        void Terrain(MeshBuilder mb, int k)
        {
            int nz = NZ;
            int j0 = (k & 2) != 0 ? nz / 2 : 0, j1 = (k & 2) != 0 ? nz : nz / 2;
            const int Bands = 6;
            var parts = new MeshBuilder[Bands];
            System.Threading.Tasks.Parallel.For(0, Bands, b =>
            {
                var pb = MeshBuilder.Rent(seed * 31 + k * 7 + b * 101);
                TerrainRows(pb, k, j0 + (j1 - j0) * b / Bands, j0 + (j1 - j0) * (b + 1) / Bands);
                parts[b] = pb;
            });
            foreach (var pb in parts) mb.AppendFree(pb);
        }

        void TerrainRows(MeshBuilder mb, int k, int j0, int j1)
        {
            int nx = NX, nz = NZ;
            float HX = Land.HX, HZ = Land.HZ;
            int i0 = (k & 1) != 0 ? nx / 2 : 0, i1 = (k & 1) != 0 ? nx : nx / 2;
            int w = i1 - i0 + 1;
            var h = new float[w * (j1 - j0 + 1)];
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    h[(j - j0) * w + (i - i0)] = GroundHeight(-HX + 2 * HX * i / nx, Land.ZMin + 2 * HZ * j / nz);
            Vector3 P(int i, int j) => new(-HX + 2 * HX * i / nx, h[(j - j0) * w + (i - i0)], Land.ZMin + 2 * HZ * j / nz);
            for (int i = i0; i < i1; i++)
                for (int j = j0; j < j1; j++)
                {
                    Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j);
                    if (((i + j) & 1) == 0) { GroundTri(mb, a, b, c); GroundTri(mb, a, c, d); }
                    else { GroundTri(mb, a, b, d); GroundTri(mb, b, c, d); }
                }
        }

        void GroundTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c)
        {
            var m = (a + b + c) / 3f;
            var col = GroundColor(m.x, m.z, m.y, out float g);
            mb.emission = g;
            mb.Tri(a, b, c, col);
            mb.emission = 0f;
        }

        static void QuadUp(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            if (Vector3.Cross(b - a, c - a).y > 0f) mb.Quad(a, b, c, d, col); // front faces have cross.y > 0 (see Box's top)
            else mb.Quad(d, c, b, a, col);
        }

        /// <summary>
        /// A smooth sand rim draped over the shoreline (spike polish note: the pond's sandy rim was jagged, because it was
        /// only the terrain grid's triangles below a height). Wet sand just over the water's edge, dry sand above it.
        /// </summary>
        void PondRim(MeshBuilder mb)
        {
            int n = shore.Length;
            var inner = new Vector3[n]; var mid = new Vector3[n]; var outer = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var s = shore[i];
                var prev = shore[(i - 1 + n) % n]; var next = shore[(i + 1) % n];
                var tangent = (next - prev).normalized;
                var nrm = new Vector2(tangent.y, -tangent.x);
                if (Vector2.Dot(nrm, s - land.pond) < 0) nrm = -nrm;
                float wob = 0.012f * (Land.Noise(i * 0.7f, 3.3f) - 0.5f);
                Vector3 At(Vector2 q, float lift) => new(q.x, Mathf.Max(land.Height(q.x, q.y), Land.WaterY) + lift, q.y);
                inner[i] = At(s - nrm * 0.035f, 0.004f);
                mid[i] = At(s + nrm * (0.03f + wob), 0.005f);
                outer[i] = At(s + nrm * (0.085f + wob * 2f), 0.004f);
            }
            var keep = mb.jitter; mb.jitter = 0.02f;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                QuadUp(mb, inner[i], mid[i], mid[k], inner[k], Co.sandWet);
                QuadUp(mb, mid[i], outer[i], outer[k], mid[k], Co.sand);
            }
            mb.jitter = keep;
        }

        /// <summary>The cut through the soil you see behind the glass: gravel, loam, soil, a moss lip, pebbles.</summary>
        void Substrate(MeshBuilder mb)
        {
            float HX = Land.HX;
            var corners = new[] { new Vector2(-HX, Land.ZMin), new Vector2(HX, Land.ZMin), new Vector2(HX, Land.ZMax), new Vector2(-HX, Land.ZMax) };
            var co = Co;
            Color[] cols = { Palette.Gravel, Palette.Loam, Palette.SoilLight, Eco ? DirtWet : co.moss }; // P8: no moss lip on a barren box
            for (int side = 0; side < 4; side++)
            {
                var p0 = corners[side]; var p1 = corners[(side + 1) % 4];
                float len = Vector2.Distance(p0, p1);
                int segs = Mathf.RoundToInt(len / 0.0625f);
                var outward = new Vector3(p1.y - p0.y, 0, -(p1.x - p0.x)).normalized;
                for (int s = 0; s < segs; s++)
                {
                    var a = Vector2.Lerp(p0, p1, s / (float)segs); var b = Vector2.Lerp(p0, p1, (s + 1) / (float)segs);
                    float[] la = Layers(a), lb = Layers(b);
                    for (int k = 0; k < 4; k++)
                        mb.Quad(new Vector3(a.x, la[k], a.y), new Vector3(a.x, la[k + 1], a.y), new Vector3(b.x, lb[k + 1], b.y), new Vector3(b.x, lb[k], b.y),
                            k == 3 && co.Snowy ? Color.Lerp(cols[3], co.snow, co.look.SnowAmount(la[4])) : cols[k]);
                    if (mb.Range(0f, 1f) < 0.4f)
                    {
                        var at = Vector2.Lerp(a, b, mb.Range(0f, 1f));
                        float r = mb.Range(0.035f, 0.075f);
                        var pos = new Vector3(at.x, mb.Range(0.05f, Layers(at)[1] - 0.02f), at.y) + outward * (-r * 0.45f);
                        var col = mb.Range(0, 3) switch { 0 => co.rock, 1 => co.rockLight, _ => co.rockDark };
                        mb.Ico(pos, r, new Vector3(1f, 0.75f, 1f), col, 0.2f);
                    }
                    if (mb.Range(0f, 1f) < 0.12f)
                    {
                        var at = Vector2.Lerp(a, b, mb.Range(0f, 1f));
                        var l = Layers(at);
                        mb.Ico(new Vector3(at.x, mb.Range(l[1] + 0.04f, l[2] - 0.04f), at.y) + outward * -0.015f, mb.Range(0.02f, 0.035f), Vector3.one, co.rockLight, 0.2f);
                    }
                }
            }
        }

        float[] Layers(Vector2 p)
        {
            float top = land.Height(p.x, p.y);
            float n1 = Land.Noise(p.x * 2.1f + p.y * 1.3f, 3.7f), n2 = Land.Noise(p.x * 1.7f - p.y * 2.2f, 8.1f), n3 = Land.Noise(p.x * 3.1f + p.y, 1.9f);
            return new[] { 0f, 0.18f + 0.06f * n1, 0.46f + 0.08f * n2, Mathf.Max(0.5f, top - 0.08f - 0.04f * n3), Eco ? top : Mathf.Max(top, Land.WaterY) }; // P8 (#297): a living land's cut ends at its own ground, not the old pond's level
        }

        /// <summary>Where the soil cut's top edge stands at a point on the box's edge, for the tests.</summary>
        public float DebugCutTop(Vector2 p) => Layers(p)[4];

        /// <summary>The solid material with blending on, for the frame alone: it stays its colour at alpha 1, and its near parts fade (#162).
        /// Blending, not a dither: a <c>clip()</c> in the one shader would cost every fragment in the box its early depth test on a tiler.</summary>
        Material FrameMaterial()
        {
            frameMat = new Material(Solid) { hideFlags = HideFlags.DontSave, name = "Frame" };
            frameMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            frameMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            frameMat.renderQueue = 2950; // after the opaque world and the ground overlays (EcoGround 2940-2946: #671, a fading part's depth cut them), before the glass
            return frameMat;
        }

        void BoxAndRoom(MeshBuilder mb, MeshBuilder frame)
        {
            float HX = Land.HX, HZ = Land.HZ, CZ = Land.CZ, GlassTop = Land.GlassTop;
            const float lip = 0.2f, plinthH = 0.3f;
            mb.Box(new Vector3(0, -plinthH / 2f, CZ), new Vector3(2 * HX + 2 * lip, plinthH, 2 * HZ + 2 * lip), Palette.Plinth);
            mb.Box(new Vector3(0, 0.012f, CZ), new Vector3(2 * HX + 2 * lip - 0.04f, 0.024f, 2 * HZ + 2 * lip - 0.04f), Palette.PlinthTop);
            float gx = HX + 0.075f, gz = HZ + 0.075f, t = 0.07f, gzF = CZ - gz, gzB = CZ + gz; // #658: front and back glass planes, centred on CZ
            // Parts 0..3 are the sides (front, back, left, right: the glass's order), 4..7 the corner posts: each fades by itself (#162).
            int post = 4;
            foreach (var (x, z) in new[] { (-gx, gzF), (gx, gzF), (gx, gzB), (-gx, gzB) })
            {
                frame.frameSide = post++;
                frame.Box(new Vector3(x, GlassTop / 2f, z), new Vector3(t, GlassTop, t), Palette.Frame);
            }
            foreach (float y in new[] { 0.05f, GlassTop })
            {
                frame.frameSide = 0; frame.Box(new Vector3(0, y, gzF), new Vector3(2 * gx + t, t, t), Palette.Frame);
                frame.frameSide = 1; frame.Box(new Vector3(0, y, gzB), new Vector3(2 * gx + t, t, t), Palette.Frame);
                frame.frameSide = 2; frame.Box(new Vector3(-gx, y, CZ), new Vector3(t, t, 2 * gz), Palette.Frame);
                frame.frameSide = 3; frame.Box(new Vector3(gx, y, CZ), new Vector3(t, t, 2 * gz), Palette.Frame);
            }
            // The glass's cut edge along the top of the frame: a pale, faintly glowing line (polish note: the glass read
            // only by its dark frame). Together with the shader's rim highlight it says "glass" at full view.
            float ey = GlassTop + t / 2f + 0.004f, ew = 0.022f;
            frame.emission = 0.12f;
            frame.frameSide = 0; frame.Box(new Vector3(0, ey, gzF), new Vector3(2 * gx + t, 0.008f, ew), Palette.GlassEdge);
            frame.frameSide = 1; frame.Box(new Vector3(0, ey, gzB), new Vector3(2 * gx + t, 0.008f, ew), Palette.GlassEdge);
            frame.frameSide = 2; frame.Box(new Vector3(-gx, ey, CZ), new Vector3(ew, 0.008f, 2 * gz - t), Palette.GlassEdge);
            frame.frameSide = 3; frame.Box(new Vector3(gx, ey, CZ), new Vector3(ew, 0.008f, 2 * gz - t), Palette.GlassEdge);
            frame.emission = 0f;
            frame.frameSide = -1;
            // The shelf: a grid top so the baked AO can draw the box's contact shadow on it.
            float sy = -plinthH, sx0 = -16f, sx1 = 16f, sz0 = -4.2f, sz1 = Land.ZMax + 1.4f, cell = 0.3f;
            var keep = mb.jitter; mb.jitter = 0f;
            for (float x = sx0; x < sx1 - 1e-3f; x += cell)
                for (float z = sz0; z < sz1 - 1e-3f; z += cell)
                {
                    int plank = Mathf.FloorToInt((z - sz0) / 0.9f);
                    var c = Color.Lerp(Palette.Shelf, Palette.ShelfEdge, Land.Hash(plank, 3) * 0.25f);
                    mb.Quad(new Vector3(x, sy, z), new Vector3(x, sy, z + cell), new Vector3(x + cell, sy, z + cell), new Vector3(x + cell, sy, z), c);
                }
            mb.Box(new Vector3(0, sy - 0.2f, sz0), new Vector3(sx1 - sx0, 0.4f, 0.02f), Palette.ShelfEdge);
            float wz = sz1, wy0 = sy, wy1 = 12f;
            for (int i = 0; i < 8; i++)
            {
                float y0 = Mathf.Lerp(wy0, wy1, i / 8f), y1 = Mathf.Lerp(wy0, wy1, (i + 1) / 8f);
                var c0 = Co.Room(Color.Lerp(Palette.WallBottom, Palette.WallTop, i / 8f)); var c1 = Co.Room(Color.Lerp(Palette.WallBottom, Palette.WallTop, (i + 1) / 8f));
                Vector3 a = new(sx0 * 2f, y0, wz), b = new(sx0 * 2f, y1, wz), c = new(sx1 * 2f, y1, wz), d = new(sx1 * 2f, y0, wz);
                mb.TriC(a, b, c, c0, c1, c1); mb.TriC(a, c, d, c0, c1, c0);
            }
            mb.jitter = keep;
        }

        // ---------------- layout ----------------
        Pieces.Ground LotGround(MeshBuilder mb)
        {
            return local =>
            {
                var wp = mb.M.MultiplyPoint3x4(local);
                var g = land.OnGround(wp.x, wp.z);
                return mb.M.inverse.MultiplyPoint3x4(g);
            };
        }

        // ---------------- #632: live pieces (a tent being raised) ----------------
        readonly Dictionary<int, (GameObject go, uint key)> livePieces = new();
        /// <summary>#897 (B85.2 R.b, R.d): pieces (by seed) the box leaves out while the house upgrade beat draws them itself (the tent slumps, the
        /// old roof comes off). View only; CampLife adds and removes them and calls <see cref="Refresh"/>.</summary>
        public static readonly HashSet<int> HiddenPieces = new();
        readonly List<int> liveGone = new();

        /// <summary>Live pieces drawn now (tests).</summary>
        public int LivePieceCount => livePieces.Count;

        /// <summary>#632: each live piece is its own object, its mesh built once at full size and scaled by <see cref="PieceData.grow"/>
        /// about its foot, exactly as <see cref="PieceMesh"/> would scale it, so a raising step costs a transform, not a chunk rebuild
        /// with its AO (90 ms on an A13, tester log #629). Objects of pieces no longer live (or gone) are removed.</summary>
        void SyncLivePieces()
        {
            if (root == null) return;
            liveGone.Clear();
            foreach (var kv in livePieces) liveGone.Add(kv.Key);
            foreach (var p in layout.pieces)
            {
                if (!p.live || HiddenPieces.Contains(p.seed)) continue; // #897: hidden, its object goes (liveGone)
                var e = Hash.New();
                e.Add((int)p.kind); e.Add(p.x); e.Add(p.z); e.Add(p.yaw); e.Add(p.w); e.Add(p.d); e.Add((int)p.era); e.Add((int)p.roof);
                e.Add(p.storeys); e.Add(p.chimney); e.Add(p.variant); e.Add((int)p.houseSet); e.Add(p.houseLook); // #894
                if (!livePieces.TryGetValue(p.seed, out var o) || o.go == null || o.key != e.h)
                {
                    if (o.go != null) { Kill(o.go.GetComponent<MeshFilter>().sharedMesh); Kill(o.go); }
                    float g = p.grow;
                    p.grow = 1f;
                    var mb = MeshBuilder.Rent(p.seed * 31 + 632);
                    PieceMesh(mb, p, false); // a live piece keeps its parts (CampLife draws only the chunks' ones)
                    p.grow = g;
                    var mesh = mb.ToMesh("BoxLive" + p.seed);
                    mb.Free();
                    o = (Spawn("Live " + p.seed, mesh, SnowMaterial, true), e.h);
                    livePieces[p.seed] = o;
                }
                liveGone.Remove(p.seed);
                float sink = 0f; // #894: was 0.04 for a village or town home (today's House sat its 0.1 u footing in the ground); the house looks stand on it with a footing below
                var foot = land.OnGround(p.x, p.z) - Vector3.up * sink;
                float s = Mathf.Max(0.02f, p.grow);
                o.go.transform.localScale = Vector3.one * s;
                o.go.transform.localPosition = foot * (1f - s); // scaled about the foot, as PieceMesh's matrix does
            }
            foreach (int seed in liveGone)
            {
                var go = livePieces[seed].go;
                if (go != null) { Kill(go.GetComponent<MeshFilter>().sharedMesh); Kill(go); }
                livePieces.Remove(seed);
            }
        }

        /// <summary>B87/B90: a piece's hour-following parts alone (<see cref="Pieces.PartsMode.Only"/>), open or shut, with
        /// <paramref name="fish"/> fish on CV1's rack, in the box's frame as the chunk draws the piece (CampLife.DrawTradeParts). Null if
        /// nothing is drawn.</summary>
        public Mesh TradePartsMesh(PieceData p, bool shut, int fish)
        {
            var lb = MeshBuilder.Rent(p.seed * 7919 + (int)p.era * 31 + seed);
            lb.M = Matrix4x4.TRS(land.OnGround(p.x, p.z), Quaternion.Euler(0, p.yaw, 0), Vector3.one * Mathf.Max(0.02f, p.grow));
            Pieces.TradeParts = Pieces.PartsMode.Only; Pieces.PartsShut = shut; Pieces.PartsFish = fish;
            try { Pieces.Draw(lb, p, LotGround(lb)); }
            finally { Pieces.TradeParts = Pieces.PartsMode.All; Pieces.PartsShut = false; Pieces.PartsFish = 0; }
            Mesh m = null;
            if (lb.VertexCount > 0) { m = lb.ToMesh("TradeParts" + p.seed); m.hideFlags = HideFlags.DontSave; }
            lb.Free();
            return m;
        }

        void PieceMesh(MeshBuilder mb, PieceData p, bool apart = true)
        {
            // Each piece gets its own builder seeded by its seed, so its look doesn't change when others are added.
            var lb = MeshBuilder.Rent(p.seed * 7919 + (int)p.era * 31 + seed);
            float sink = 0f; // #894: was 0.04 for a village or town home (today's House sat its 0.1 u footing in the ground); the house looks stand on it with a footing below
            lb.M = Matrix4x4.TRS(land.OnGround(p.x, p.z) - Vector3.up * sink, Quaternion.Euler(0, p.yaw, 0), Vector3.one * Mathf.Max(0.02f, p.grow));
            Pieces.LiveSails = sailsApart; // #202: this may be a worker thread
            Pieces.TradeParts = apart && tradeApart ? Pieces.PartsMode.Without : Pieces.PartsMode.All; // B87/B90
            Pieces.Draw(lb, p, LotGround(lb));
            Pieces.LiveSails = false;
            Pieces.TradeParts = Pieces.PartsMode.All;
            if (p.kind != PieceKind.Herd) lb.FlagBuilt(); // #889: roofs, sills, fence and wall tops take winter's snow (never the herd's animals)
            mb.AppendFree(lb);
        }

        void FieldMesh(MeshBuilder mb, FieldData f)
        {
            var fb = MeshBuilder.Rent(f.seed * 131 + seed);
            Pieces.Ground ground = q => land.OnGround(q.x, q.z);
            if (f.crop == CropKind.Wheat || f.crop == CropKind.Sprout)
            {
                var col = f.crop == CropKind.Wheat ? Palette.Wheat : Co.sprout;
                float a = f.rowYaw * Mathf.Deg2Rad;
                var across = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)); var along = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                Vector2 min = f.polygon[0], max = f.polygon[0];
                foreach (var q in f.polygon) { min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
                var c = (min + max) / 2f;
                float ext = (max - min).magnitude / 2f;
                for (float u = -ext; u <= ext; u += 0.08f)
                    for (float v = -ext; v <= ext; v += 0.07f)
                    {
                        var q = c + across * (u + 0.04f) + along * v + new Vector2(fb.Range(-0.012f, 0.012f), fb.Range(-0.012f, 0.012f));
                        if (!InPolygon(f.polygon, q) || DistToRing(f.polygon, q) < 0.05f) continue;
                        Pieces.Crop(fb, land.OnGround(q), col);
                    }
            }
            if (f.fence)
            {
                int n = f.polygon.Length;
                for (int e = 0; e < n; e++)
                {
                    Vector3 A = new(f.polygon[e].x, 0, f.polygon[e].y), B = new(f.polygon[(e + 1) % n].x, 0, f.polygon[(e + 1) % n].y);
                    if (e == f.gateEdge)
                    {
                        // Leave a gate in the middle of this edge.
                        float len = Vector3.Distance(A, B), gap = Mathf.Min(0.24f, len * 0.5f) / len;
                        Pieces.Fence(fb, ground, new[] { A, Vector3.Lerp(A, B, 0.5f - gap / 2f) });
                        Pieces.Fence(fb, ground, new[] { Vector3.Lerp(A, B, 0.5f + gap / 2f), B });
                    }
                    else Pieces.Fence(fb, ground, new[] { A, B });
                }
            }
            fb.FlagBuilt(); // #889: the fence's posts and rails take winter's snow (the crops sway: the shader skips them)
            mb.AppendFree(fb);
        }

        // ---------------- nature ----------------
        /// <summary>Reed spots along the shore: fixed by the seed and the land, so a chunk's reeds don't move when the
        /// layout changes (a spot is skipped while something stands on it).</summary>
        void ReedSpots()
        {
            reedSpots.Clear();
            var r = new System.Random(seed * 3 + 1);
            float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
            for (int i = 0; i < 120 && reedSpots.Count < 34; i++)
            {
                var s = shore[r.Next(0, shore.Length)];
                var dir = (s - land.pond).normalized;
                var at = s + dir * F(-0.03f, 0.1f) + new Vector2(F(-0.03f, 0.03f), F(-0.03f, 0.03f));
                if (!land.Inside(at, GlassMargin)) continue;
                reedSpots.Add((at, reedSpots.Count % 3 == 0));
            }
        }

        /// <summary>
        /// A chunk's nature. Every item comes from a fixed candidate (its spot, size and look hashed from the seed, the
        /// chunk and its index) and draws into its own builder, so a candidate that a new building or path now blocks
        /// simply goes, and nothing else in the chunk moves (tester #33: a new hut made bushes and rocks jump).
        /// </summary>
        void Nature(MeshBuilder mb, int k)
        {
            var near = new List<(Vector2 p, float r)>(taken);
            var co = Co;
            ChunkBounds(k, out float x0, out float x1, out float z0, out float z1);
            bool In(Vector2 p) => ChunkOf(p) == k;
            float H(int cat, int i, int c) => Land.Hash3(seed * 977 + k * 131 + cat, i, c);
            MeshBuilder Item(int cat, int i) => MeshBuilder.Rent(seed * 7919 + k * 104729 + cat * 15485863 + i * 31);
            foreach (var t in layout.trees)
                if (In(t.pos))
                {
                    var tb = MeshBuilder.Rent(Mathf.RoundToInt(t.pos.x * 1000f) * 7919 + Mathf.RoundToInt(t.pos.y * 1000f) + seed);
                    Pieces.Tree(tb, land.OnGround(t.pos), t, co);
                    mb.AppendFree(tb);
                }
            foreach (var b in layout.boulders)
                if (In(b.pos))
                {
                    var bb = MeshBuilder.Rent(Mathf.RoundToInt(b.pos.x * 1000f) * 104729 + Mathf.RoundToInt(b.pos.y * 1000f) + seed);
                    Pieces.Boulder(bb, land.OnGround(b.pos), b, co);
                    mb.AppendFree(bb);
                }
            if (Eco) { EcoNature(mb, k, near); return; } // P8: what grows comes from the sim's cover, cell by cell
            if (layout.reeds)
                for (int i = 0; i < reedSpots.Count; i++)
                {
                    var (at, sprout) = reedSpots[i];
                    if (!In(at)) continue;
                    bool clash = false;
                    foreach (var (q, qr) in taken) if (Vector2.Distance(at, q) < qr) { clash = true; break; }
                    if (clash || CanalDist(at.x, at.y) < 0.06f) continue;
                    var rb = Item(0, i);
                    Pieces.Reed(rb, new Vector3(at.x, Mathf.Max(land.Height(at.x, at.y), Land.WaterY), at.y), sprout ? co.sprout : co.leafB);
                    mb.AppendFree(rb);
                }
            if (!layout.autoNature) return;
            // Candidates per chunk: about a quarter of the old whole-box counts get through the free-spot checks.
            float kd = Mathf.Max(0f, layout.natureDensity);
            Vector2 Spot(int cat, int i) => new(Mathf.Lerp(x0, x1, H(cat, i, 1)), Mathf.Lerp(z0, z1, H(cat, i, 2)));
            if (layout.autoTrees)
                for (int i = 0, n = Mathf.RoundToInt(30 * kd); i < n; i++)
                {
                    var p = Spot(1, i);
                    float xm = land.mirror ? -p.x : p.x;
                    float bias = Land.Smooth(-0.6f, 1.8f, p.y) * 0.6f + Land.Smooth(1.5f, -2.5f, xm) * 0.5f + 0.1f;
                    if (H(1, i, 3) > bias || !Free(p, 0.22f, near)) continue;
                    var ib = Item(1, i);
                    Pieces.Tree(ib, land.OnGround(p), Mathf.Lerp(0.75f, 1.2f, H(1, i, 4)), H(1, i, 5) < 0.35f, co);
                    mb.AppendFree(ib);
                    near.Add((p, 0.2f));
                }
            for (int i = 0, n = Mathf.RoundToInt(9 * kd); i < n; i++)
            {
                var p = Spot(2, i);
                if (!Free(p, 0.1f, near)) continue;
                var ib = Item(2, i);
                // The desert's scrub is half cacti: its woods stand round the water, where the shares would make every one a palm.
                if (co.look.cactusShare > 0f && H(2, i, 5) < 0.55f) Pieces.Cactus(ib, land.OnGround(p), Mathf.Lerp(0.5f, 0.95f, H(2, i, 3)), co);
                else Pieces.Bush(ib, land.OnGround(p), Mathf.Lerp(0.07f, 0.12f, H(2, i, 3)), H(2, i, 4) < 0.33f, co);
                mb.AppendFree(ib);
                near.Add((p, 0.1f));
            }
            for (int i = 0, n = Mathf.RoundToInt(8 * kd * co.look.boulderDensity); i < n; i++)
            {
                var p = Spot(3, i);
                if (!Free(p, 0.08f, near)) continue;
                float r = Mathf.Lerp(0.05f, 0.14f, H(3, i, 3));
                var ib = Item(3, i);
                Pieces.Rock(ib, land.OnGround(p), r, H(3, i, 4) < 0.33f, co);
                mb.AppendFree(ib);
                near.Add((p, r));
            }
            for (int i = 0, n = Mathf.RoundToInt(150 * kd * co.look.tuftDensity); i < n; i++)
            {
                var p = Spot(4, i);
                if (!Free(p, 0.02f, near)) continue;
                var ib = Item(4, i);
                var g = land.OnGround(p);
                float h = Mathf.Lerp(0.05f, 0.1f, H(4, i, 3));
                float c3 = H(4, i, 4);
                Pieces.GrassTuft(ib, g, h, c3 < 0.33f ? co.tuftA : c3 < 0.66f ? co.tuftB : co.tuftC);
                bool flowers = false;
                foreach (var c in layout.clearings)
                    if (c.kind == ClearingKind.Flowers && Vector2.Distance(p, c.centre) < c.radius) { flowers = true; break; }
                if (flowers || H(4, i, 5) < 0.2f)
                    ib.Ico(g + Vector3.up * h * 0.8f, flowers ? 0.018f : 0.014f, Vector3.one, Palette.Flowers[Mathf.Min(Palette.Flowers.Length - 1, (int)(H(4, i, 6) * Palette.Flowers.Length))], 0.1f);
                mb.AppendFree(ib);
            }
        }

        Mesh WaterMesh()
        {
            var mb = new MeshBuilder(seed + 3) { jitter = 0f };
            var c = new Vector3(land.pond.x, Land.WaterY, land.pond.y);
            int n = shore.Length;
            for (int i = 0; i < n; i++)
            {
                // A little past the shoreline: the ground and the sand rim cover the edge.
                Vector2 s0 = shore[i] + (shore[i] - land.pond).normalized * 0.05f, s1 = shore[(i + 1) % n] + (shore[(i + 1) % n] - land.pond).normalized * 0.05f;
                Vector3 p0 = new(s0.x, Land.WaterY, s0.y), p1 = new(s1.x, Land.WaterY, s1.y);
                if (Vector3.Cross(p1 - c, p0 - c).y > 0) mb.TriC(c, p1, p0, Co.waterDeep, Co.water, Co.water);
                else mb.TriC(c, p0, p1, Co.waterDeep, Co.water, Co.water);
            }
            return mb.ToMesh("Water");
        }

        // ---------------- glows ----------------
        /// <summary>
        /// Soft additive glows in one mesh (one draw, rebuilt on every refresh: it is tiny): per fire a halo behind the flame,
        /// a flat warm pool on the ground, embers (and, by look, billboard flames, sparks and a warm wash: <see cref="FireLooks"/>);
        /// per lantern a small light that follows the night level. The motion of all of it is in the Glow shader. The fires'
        /// smoke is a second tiny mesh with its own alpha-blended material (one more draw for every fire in the box).
        /// </summary>
        /// <summary>#656/#677: the grass-and-twig fire's glow: a smaller halo and pool than the log fire's, a few quick sparks, thin smoke.</summary>
        public static readonly FireSpec GrassFireSpec = new FireSpec { haloRadius = 0.24f, poolRadius = 0.46f, poolBoost = 0.7f, washRadius = 0f, embers = 3, emberY = 0.06f, sparks = 6, smokePuffs = 1 };

        void Glows()
        {
            if (glowGo != null) { Kill(glowGo.GetComponent<MeshFilter>().sharedMesh); Kill(glowGo); glowGo = null; }
            if (smokeGo != null) { Kill(smokeGo.GetComponent<MeshFilter>().sharedMesh); Kill(smokeGo); smokeGo = null; }
            var verts = new List<Vector3>(); var cols = new List<Color>(); var corner = new List<Vector2>(); var data = new List<Vector2>(); var extra = new List<Vector2>(); var tris = new List<int>();
            var sVerts = new List<Vector3>(); var sCols = new List<Color>(); var sCorner = new List<Vector2>(); var sData = new List<Vector2>(); var sTris = new List<int>();
            var spots = new List<(Vector3 at, float threshold)>();
            var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
            void Add(Vector3 c, float radius, float kind, Color col, float x = 0f, float y = 0f)
            {
                int o = verts.Count;
                foreach (var k in corners) { verts.Add(c); cols.Add(col); corner.Add(k); data.Add(new Vector2(radius, kind)); extra.Add(new Vector2(x, y)); }
                tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            // A lamp's pool lies on the land, so a little grid, not a quad: a flat disc on a slope ends in a hard line where the ground comes through it.
            // The grid reaches past the radius by the largest pool a look asks for; the shader scales the falloff inside it.
            void AddPool(float x, float z, float radius, float phase, float strength)
            {
                const int Cells = 4;
                const float Reach = 1.35f;
                int o = verts.Count;
                for (int j = 0; j <= Cells; j++)
                    for (int i = 0; i <= Cells; i++)
                    {
                        var c = new Vector2(i * 2f / Cells - 1f, j * 2f / Cells - 1f) * Reach;
                        verts.Add(land.OnGround(x + c.x * radius, z + c.y * radius) + Vector3.up * 0.024f);
                        cols.Add(Palette.Lamp); corner.Add(c); data.Add(new Vector2(radius, 8f)); extra.Add(new Vector2(phase, strength));
                    }
                for (int j = 0; j < Cells; j++)
                    for (int i = 0; i < Cells; i++)
                    {
                        int a = o + j * (Cells + 1) + i;
                        tris.AddRange(new[] { a, a + Cells + 1, a + Cells + 2, a, a + Cells + 2, a + 1 });
                    }
            }
            void AddSmoke(Vector3 c, float phase, float period)
            {
                int o = sVerts.Count;
                foreach (var k in corners) { sVerts.Add(c); sCols.Add(Palette.FireSmoke); sCorner.Add(k); sData.Add(new Vector2(phase, period)); }
                sTris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            foreach (var p in layout.pieces)
            {
                var frame = Matrix4x4.TRS(land.OnGround(p.x, p.z), Quaternion.Euler(0, p.yaw, 0), Vector3.one);
                if (p.kind == PieceKind.Fire || (p.kind == PieceKind.Tavern && p.era == Era.Camp))
                {
                    var foot = frame.MultiplyPoint3x4(Vector3.zero);
                    float phase = Pieces.Phase(p.seed);
                    var look = FireLooks.Spec(FireLooks.Active);
                    if (p.kind == PieceKind.Fire && p.variant == SimLayout.GrassFireVariant) look = GrassFireSpec; // #656/#677: the small grass-and-twig fire's smaller light
                    spots.Add((frame.MultiplyPoint3x4(new Vector3(0, 0.16f, 0)), 0.05f));                                         // a fire lights its neighbours from the first dusk
                    Add(frame.MultiplyPoint3x4(new Vector3(0, 0.13f, 0)), look.haloRadius, 0f, Palette.FireHalo, phase, 0.13f);   // halo, behind the flame (y: its height above the ground, so the shader can fade it there)
                    Add(foot + Vector3.up * 0.02f, look.poolRadius, 4f, Palette.FirePool, phase, look.poolBoost);                 // warm pool on the ground
                    if (look.washRadius > 0f) Add(frame.MultiplyPoint3x4(new Vector3(0, 0.16f, 0)), look.washRadius, 7f, Palette.FlameBodyA, phase, 0.16f); // warm wash over the neighbours
                    for (int t = 0; t < look.softTongues; t++)                                                                     // billboard flames, the big one last
                    {
                        FireLooks.SoftTongue(t, look.softTongues, phase * 6.2832f, out float dx, out float dz, out float halfW, out float tall);
                        Add(foot + new Vector3(dx, 0.012f, dz), halfW, 5f, Color.white, Mathf.Repeat(phase + t * 0.37f, 1f), tall);
                    }
                    for (int e = 0; e < look.embers; e++)                                                                          // embers
                        Add(foot + Vector3.up * look.emberY, 0.012f, 3f, Palette.FireSpark, (e + Land.Hash3(p.seed, e, 11)) / look.embers, 1.2f + 0.8f * Land.Hash3(p.seed, e, 12));
                    for (int e = 0; e < look.sparks; e++)                                                                          // sparks
                        Add(foot + Vector3.up * 0.06f, 0.013f, 6f, Palette.FireSpark, (e + Land.Hash3(p.seed, e, 14)) / look.sparks, 1.4f + 1.1f * Land.Hash3(p.seed, e, 15));
                    for (int s = 0; s < look.smokePuffs; s++)                                                                      // smoke
                        AddSmoke(foot + Vector3.up * 0.3f, (s + Land.Hash3(p.seed, s, 13) * 0.4f) / look.smokePuffs, 4f);
                }
                else if (p.kind == PieceKind.Lantern)
                {
                    float phase = Pieces.Phase(p.seed);
                    Add(frame.MultiplyPoint3x4(new Vector3(0.065f, 0.185f, 0)), 0.26f, 1f + phase, Palette.Lamp);
                    var foot = frame.MultiplyPoint3x4(new Vector3(0.065f, 0f, 0));
                    AddPool(foot.x, foot.z, LanternPool, phase, 1f);
                    spots.Add((frame.MultiplyPoint3x4(new Vector3(0.065f, 0.185f, 0)), LampThreshold01(phase)));
                }
                else if (p.era != Era.Camp && HasWindows(p.kind))
                {
                    // The light from a house's front window on the path, a smaller and softer pool than a lantern's.
                    float phase = Pieces.Phase(p.seed);
                    var step = frame.MultiplyPoint3x4(new Vector3(-p.w * 0.18f, 0f, -p.d * 0.5f - 0.1f));
                    AddPool(step.x, step.z, WindowPool, phase, 0.6f);
                    spots.Add((step + Vector3.up * 0.16f, LampThreshold01(phase)));
                }
            }
            // #525: the grown Keeper's tree throws a faint warm pool on the ground at night. Same pool technique as a lantern (kind 8, one more
            // grid in the Glows mesh, no light), a third of a lantern's strength; the phase 0.05 puts its on-ramp where the tree's own glow
            // starts (KeeperTreeKit.GlowOf, lamp level 0.15) and it is full a little after, so it fades in and out with the dusk and the dawn.
            if (layout.eco != null && layout.eco.treeCell >= 0 && layout.eco.treeStage >= KeeperTreeKit.PoolStage)
            {
                int tc = layout.eco.treeCell;
                AddPool(AquariumCiv.Sim.Settle.SiteMap.CXc(tc), AquariumCiv.Sim.Settle.SiteMap.CZc(tc), KeeperTreeKit.PoolRadius(layout.eco.treeStage), KeeperTreeKit.PoolPhase, KeeperTreeKit.PoolStrength);
            }
            lampCount = spots.Count;
            if (LampX.Length < lampCount) { LampX = new float[lampCount]; LampY = new float[lampCount]; LampZ = new float[lampCount]; LampThreshold = new float[lampCount]; }
            for (int i = 0; i < lampCount; i++)
            {
                var w = transform.TransformPoint(spots[i].at);
                LampX[i] = w.x; LampY[i] = w.y; LampZ[i] = w.z; LampThreshold[i] = spots[i].threshold;
            }
            var bounds = new Bounds(new Vector3(0, 1.5f, Land.CZ), new Vector3(2 * Land.HX + 1f, 3f, 2 * Land.HZ + 1f));
            if (verts.Count > 0)
            {
                var m = new Mesh { name = "Glows" };
                m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, corner); m.SetUVs(1, data); m.SetUVs(2, extra); m.SetTriangles(tris, 0);
                m.bounds = bounds;
                var mat = glow != null ? glow : glowMat != null ? glowMat : glowMat = new Material(Shader.Find("AquariumCiv/View/Glow")) { hideFlags = HideFlags.DontSave };
                glowGo = Spawn("Glows", m, mat, false);
                glowGo.GetComponent<MeshRenderer>().receiveShadows = false;
            }
            if (sVerts.Count > 0)
            {
                var m = new Mesh { name = "Smoke" };
                m.SetVertices(sVerts); m.SetColors(sCols); m.SetUVs(0, sCorner); m.SetUVs(1, sData); m.SetTriangles(sTris, 0);
                m.bounds = bounds;
                var mat = smoke != null ? smoke : smokeMat != null ? smokeMat : smokeMat = new Material(Shader.Find("AquariumCiv/View/FireSmoke")) { hideFlags = HideFlags.DontSave };
                smokeGo = Spawn("Smoke", m, mat, false);
                smokeGo.GetComponent<MeshRenderer>().receiveShadows = false;
            }
        }

        /// <summary>What has lit windows, so a pool on the path at its door (Pieces: the callers with a lamp phase).</summary>
        static bool HasWindows(PieceKind k) => k is PieceKind.Home or PieceKind.Shop or PieceKind.Tavern or PieceKind.Guildhall or PieceKind.Church or PieceKind.Market or PieceKind.Smithy or PieceKind.Bakery or PieceKind.Workshop;

        /// <summary>Pool radii (world units) before the look's own size.</summary>
        public const float LanternPool = 0.7f, WindowPool = 0.36f;
        /// <summary>The level a lamp's mesh lights at, as the Stylized and Glow shaders' LampOn work it out from its phase.</summary>
        static float LampThreshold01(float phase) => 0.12f + phase * 0.6f;

        // The lamps of this layout for the driver (world space): filled when the glows are built, read every frame without allocating.
        int lampCount;
        public int LampCount => lampCount;
        public float[] LampX { get; private set; } = new float[0];
        public float[] LampY { get; private set; } = new float[0];
        public float[] LampZ { get; private set; } = new float[0];
        public float[] LampThreshold { get; private set; } = new float[0];
        public int LampSeed => seed;

        // ---------------- people ----------------
        static uint LookSig(VillagerData v)
        {
            var e = Hash.New(); e.Add(v.seed); e.Add((int)v.era == (int)Era.Camp); e.Add(v.kid); e.Add(v.accent);
            return e.h;
        }

        /// <summary>Keeps the people in step with the layout: a doll whose look is unchanged is moved (and its prop
        /// swapped), a new one is made, a gone one removed. Returns how many were made.</summary>
        int SyncPeople()
        {
            if (peopleRoot == null)
            {
                peopleRoot = new GameObject("People") { hideFlags = GenFlags }.transform;
                peopleRoot.SetParent(root, false);
            }
            var seen = new HashSet<int>();
            dolls.Clear();
            int made = 0;
            foreach (var v in plannedPeople ? NoVillagers : layout.villagers)
            {
                int key = v.seed;
                while (!seen.Add(key)) key += 1 << 24;
                uint sig = LookSig(v);
                PegDollView doll;
                if (dollByKey.TryGetValue(key, out var have) && have.doll != null && have.sig == sig) doll = have.doll;
                else
                {
                    if (have.doll != null) Kill(have.doll.gameObject);
                    var look = PegDoll.PickLook(v.seed, v.era == Era.Camp, v.kid, v.accent);
                    doll = PegDollView.Create(peopleRoot, Solid, look, v.kid, v.seed);
                    dollByKey[key] = (doll, sig);
                    made++;
                }
                doll.transform.SetLocalPositionAndRotation(land.OnGround(v.pos), Quaternion.Euler(0, v.yaw, 0));
                if (doll.propKind != v.prop || doll.propSlot != v.slot || (v.prop != PropKind.None && doll.prop == null)) doll.SetProp(v.prop, v.slot);
                dolls.Add(doll);
            }
            var gone = new List<int>();
            foreach (var kv in dollByKey) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int key in gone) { if (dollByKey[key].doll != null) Kill(dollByKey[key].doll.gameObject); dollByKey.Remove(key); }
            return made;
        }

        // ---------------- glass ----------------
        void Glass()
        {
            var shader = Shader.Find("AquariumCiv/View/Glass");
            if (glass == null && shader == null) return;
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            float gx = Land.HX + 0.075f, gz = Land.HZ + 0.075f, h = Land.GlassTop - 0.03f, t = 0.02f;
            var specs = new[]
            {
                ("Front", new Vector3(0, h / 2f, Land.CZ - gz), new Vector3(2 * gx, h, t), 0f, new Vector2(2 * gx, h)),
                ("Back", new Vector3(0, h / 2f, Land.CZ + gz), new Vector3(2 * gx, h, t), 0f, new Vector2(2 * gx, h)),
                ("Left", new Vector3(-gx, h / 2f, Land.CZ), new Vector3(t, h, 2 * gz), 1f, new Vector2(2 * gz, h)),
                ("Right", new Vector3(gx, h / 2f, Land.CZ), new Vector3(t, h, 2 * gz), 1f, new Vector2(2 * gz, h)),
            };
            foreach (var (name, pos, size, axis, pane) in specs)
            {
                var mat = new Material(glass != null ? glass : new Material(shader)) { hideFlags = HideFlags.DontSave };
                mat.SetFloat("_Axis", axis);
                mat.SetVector("_PaneSize", new Vector4(pane.x, pane.y, 0, 0));
                mat.SetFloat("_StreakOffset", name.Length * 0.37f);
                panes.Add(mat);
                var go = Spawn("Glass" + name, cube, mat, false);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                var r = go.GetComponent<MeshRenderer>();
                r.receiveShadows = false;
                paneRenderers.Add(r);
            }
            // #577: the lid. One more pane in the glass's look, flat on top of the frame (no collider and not on the grime layer: taps, the mister
            // and the tweezers go through it; no grime mask, CareView binds only the "Glass*" sides). Named "Lid" so nothing counts it as a side.
            {
                var lidMat = new Material(glass != null ? glass : new Material(shader)) { hideFlags = HideFlags.DontSave };
                lidMat.SetFloat("_Axis", 2f);
                lidMat.SetVector("_PaneSize", new Vector4(2 * gx, 2 * gz, 0, 0));
                lidMat.SetFloat("_StreakOffset", 1.9f);
                lidMat.renderQueue = 3005; // after the back panes, before the front ones: the camera is always above it
                panes.Add(lidMat);
                var lid = Spawn("Lid", cube, lidMat, false);
                lid.transform.localPosition = new Vector3(0, Land.GlassTop, Land.CZ);
                lid.transform.localScale = new Vector3(2 * gx, t, 2 * gz);
                lidRenderer = lid.GetComponent<MeshRenderer>();
                lidRenderer.receiveShadows = false;
                lidFade = 1f;
            }
            System.Array.Fill(paneFade, 1f);
            System.Array.Clear(frameFade, 0, frameFade.Length);
            System.Array.Fill(frameShown, 1f);
            SortPanes();
            FadeNearGlass(1f);
        }

        // Front, back, left, right, then the corner posts: the outward direction on the ground, box space.
        static readonly Vector3[] PartOut =
        {
            Vector3.back, Vector3.forward, Vector3.left, Vector3.right,
            new(-0.7071f, 0f, -0.7071f), new(0.7071f, 0f, -0.7071f), new(0.7071f, 0f, 0.7071f), new(-0.7071f, 0f, 0.7071f),
        };
        static readonly int FadeId = Shader.PropertyToID("_Fade"), FrameFadeId = Shader.PropertyToID("_AC_FrameFade");

        /// <summary>The debug panel's near-glass force: 0..1 stands in for the zoom, negative = off.</summary>
        public static float NearGlassForce = -1f;
        bool frameFadeSent;
        MeshRenderer lidRenderer;
        float lidFade = 1f;
        /// <summary>#577: the lid (null before the glass is built).</summary>
        public MeshRenderer Lid => lidRenderer;
        /// <summary>#577: what the lid shows now (1 = there, 0 = gone).</summary>
        public float LidOpacity => lidFade;
        readonly float[] paneFade = new float[4], frameShown = new float[8], frameFade = new float[8];
        /// <summary>What a pane shows now (1 = there, 0 = gone): tests and the debug read-out.</summary>
        public float PaneOpacity(int pane) => paneFade[pane];
        /// <summary>A part of the frame now (0..3 the sides, 4..7 the posts).</summary>
        public float FrameOpacity(int part) => frameShown[part];

        /// <summary>#162: panes and frame between the camera and the people fade as it comes close, and follow as it orbits; the back of the box never does, and clean mode brings everything back.</summary>
        void FadeNearGlass(float dt)
        {
            var cam = Camera.main;
            if (cam == null || root == null || paneRenderers.Count != 4 || !Application.isPlaying) return;
            var rig = cam.GetComponent<BoxCamera>();
            float ratio = rig != null ? rig.zoom : 1f;
            var care = CareView.Instance;
            bool clean = care != null && care.CleanMode;
            var to = transform.InverseTransformDirection(cam.transform.position - transform.TransformPoint(new Vector3(0f, 0f, Land.CZ))); // #658: from the box centre
            to.y = 0f;
            to.Normalize();
            // #319: how close the camera is to each pane itself (plane distance over the fit distance), on top of the zoom.
            var camLocal = transform.InverseTransformPoint(cam.transform.position) - new Vector3(0f, 0f, Land.CZ); // #658: relative to the box centre, so the panes are symmetric again
            float fit = rig != null ? Mathf.Max(0.01f, rig.FitDistance()) : 10f;
            float camp = rig != null ? NearGlassFade.CampCloseness(fit * rig.zoom, fit) : 0f; // the camp frame: no near glass edge (decisions 2026-11-06)
            float gx = Land.HX + 0.075f, gz = Land.HZ + 0.075f;
            for (int i = 0; i < 4; i++)
            {
                // Distance to the pane itself (its nearest point), not to its infinite plane: a far camera sees a side pane
                // edge-on with a small plane distance, and must not fade it (the default view faded the left pane to 0.17).
                var near = i < 2
                    ? new Vector3(Mathf.Clamp(camLocal.x, -gx, gx), Mathf.Clamp(camLocal.y, 0f, Land.GlassTop), i == 0 ? -gz : gz)
                    : new Vector3(i == 2 ? -gx : gx, Mathf.Clamp(camLocal.y, 0f, Land.GlassTop), Mathf.Clamp(camLocal.z, -gz, gz));
                float pd = Vector3.Dot(PartOut[i], camLocal) < (i < 2 ? gz : gx) ? float.MaxValue : Vector3.Distance(camLocal, near) / fit;
                float want = NearGlassFade.Opacity(ratio, Vector3.Dot(PartOut[i], to), false, clean, NearGlassForce, pd, camp);
                float now = NearGlassFade.Follow(paneFade[i], want, dt);
                if (Mathf.Abs(want - now) < 0.002f) now = want;
                if (now == paneFade[i]) continue;
                paneFade[i] = now;
                panes[i].SetFloat(FadeId, now);
            }
            if (lidRenderer != null && panes.Count > 4)
            {
                var up = camLocal - new Vector3(0f, Land.GlassTop, 0f);
                float facing = up.sqrMagnitude > 1e-6f ? up.y / up.magnitude : 0f;
                var nearLid = new Vector3(Mathf.Clamp(camLocal.x, -gx, gx), Land.GlassTop, Mathf.Clamp(camLocal.z, -gz, gz));
                float pd = camLocal.y < Land.GlassTop ? float.MaxValue : Vector3.Distance(camLocal, nearLid) / fit;
                float want = 1f - NearGlassFade.LidAmount(ratio, facing, clean, NearGlassForce, pd, camp);
                float now = NearGlassFade.Follow(lidFade, want, dt);
                if (Mathf.Abs(want - now) < 0.002f) now = want;
                if (now != lidFade) { lidFade = now; panes[4].SetFloat(FadeId, now); }
            }
            bool changed = false;
            for (int i = 0; i < 8; i++)
            {
                float pd = i < 4 ? (Vector3.Dot(PartOut[i], camLocal) - (i < 2 ? gz : gx)) / fit : float.MaxValue;
                float want = NearGlassFade.Opacity(ratio, Vector3.Dot(PartOut[i], to), true, clean, NearGlassForce, pd, camp);
                float now = NearGlassFade.Follow(frameShown[i], want, dt);
                if (Mathf.Abs(want - now) < 0.002f) now = want;
                if (now == frameShown[i]) continue;
                frameShown[i] = now;
                frameFade[i] = 1f - now;
                changed = true;
            }
            // Globals outlive a box: a new one starts from "all shown", so it sends that once, or the last box's fade stays on its frame.
            if (changed || !frameFadeSent) Shader.SetGlobalFloatArray(FrameFadeId, frameFade);
            frameFadeSent = true;
        }

        /// <summary>Back panes draw first, then the front ones (fixed queues, no per-frame distance sort).</summary>
        void SortPanes()
        {
            var cam = Camera.main;
            if (cam == null || root == null) return;
            foreach (var r in paneRenderers)
            {
                if (r == null) continue;
                var t = r.transform;
                var outward = new Vector3(Mathf.Sign(t.localPosition.x) * (t.localScale.x < 0.1f ? 1 : 0), 0, Mathf.Sign(t.localPosition.z) * (t.localScale.z < 0.1f ? 1 : 0));
                bool facing = Vector3.Dot(transform.TransformDirection(outward), cam.transform.position - t.position) > 0;
                r.sharedMaterial.renderQueue = facing ? 3010 : 3000;
            }
        }

        void LateUpdate() { BuildWaitingChunk(); SortPanes(); FadeNearGlass(Mathf.Min(Time.unscaledDeltaTime, 0.1f)); }

        // ---------------- ambient occlusion ----------------
        /// <summary>The last AO bake's breakdown (keys, timings), for profiling.</summary>
        [System.NonSerialized] public string aoStats;

        /// <summary>Builds every ray of every sample point (worker threads; plain jobs, no Burst needed).</summary>
        struct AoCommands : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Vector3> origins, normals, dirs;
            public PhysicsScene scene;
            public QueryParameters query;
            public Matrix4x4 toWorld;
            public float distance;
            public int rays;
            [NativeDisableParallelForRestriction] public NativeArray<RaycastCommand> commands;

            public void Execute(int k)
            {
                var n = toWorld.MultiplyVector(normals[k]).normalized;
                var o = toWorld.MultiplyPoint3x4(origins[k]) + n * 0.004f;
                var f = Quaternion.FromToRotation(Vector3.forward, n);
                for (int d = 0; d < rays; d++) commands[k * rays + d] = new RaycastCommand(scene, o, f * dirs[d], query, distance);
            }
        }

        /// <summary>Turns each sample point's hits into its AO (a miss leaves a zero normal).</summary>
        struct AoSum : IJobParallelFor
        {
            [ReadOnly] public NativeArray<RaycastHit> hits;
            public NativeArray<float> ao;
            public float distance;
            public int rays;

            public void Execute(int k)
            {
                float occ = 0f;
                for (int d = 0; d < rays; d++)
                {
                    var h = hits[k * rays + d];
                    if (h.normal.sqrMagnitude > 0.5f) occ += 1f - h.distance / distance * 0.6f;
                }
                ao[k] = 1f - 0.85f * occ / rays;
            }
        }

        static long PackKey(Vector3 p, Vector3 n, bool withNormal)
        {
            long x = Mathf.RoundToInt(p.x * 500f) & 0xFFFF, y = Mathf.RoundToInt(p.y * 500f) & 0xFFFF, z = Mathf.RoundToInt(p.z * 500f) & 0xFFFF;
            long k = x | (y << 16) | (z << 32);
            if (withNormal) k |= ((long)(Mathf.RoundToInt(n.x * 7f) + 8) << 48) | ((long)(Mathf.RoundToInt(n.y * 7f) + 8) << 53) | ((long)(Mathf.RoundToInt(n.z * 7f) + 8) << 58);
            return k;
        }

        /// <summary>
        /// Bakes AO into vertex alpha with batched raycasts against the AO colliders of the base and all four chunks: the
        /// rays are built, cast (RaycastCommand) and summed on worker threads. Terrain vertices (the first
        /// <paramref name="terrainVerts"/>) are sampled once per grid point; big faces per corner (contact shadows on
        /// walls); small faces and swaying foliage (grass, leaves, crops) once per face.
        /// </summary>
        sealed class AoWork
        {
            public int nv, nk;
            public int[] keyOf;
            public Mesh mesh;
            public Color[] colors;
            public long[] keys; // each sample's PackKey, kept for the chunk's AoMemory (#624)
            public NativeArray<Vector3> origins, normals, dirs;
            public NativeArray<RaycastCommand> cmds;
            public NativeArray<RaycastHit> hits;
            public NativeArray<float> ao;
            public JobHandle handle;

            public void Dispose()
            {
                handle.Complete();
                if (origins.IsCreated) origins.Dispose();
                if (normals.IsCreated) normals.Dispose();
                if (dirs.IsCreated) dirs.Dispose();
                if (cmds.IsCreated) cmds.Dispose();
                if (hits.IsCreated) hits.Dispose();
                if (ao.IsCreated) ao.Dispose();
            }
        }

        void BakeAO(MeshBuilder mb, int terrainVerts, Mesh mesh) => BakeAO(new List<(MeshBuilder, int, Mesh)> { (mb, terrainVerts, mesh) });

        /// <summary>Bakes several meshes: the rays of each start as soon as its sample points are keyed, so keying the
        /// next mesh overlaps the raycasts of the one before.</summary>
        void BakeAO(List<(MeshBuilder mb, int terrainVerts, Mesh mesh)> items)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var works = new List<AoWork>();
            int keys = 0;
            try
            {
                foreach (var (mb, tv, mesh) in items)
                {
                    var w = AoBegin(mb, tv, mesh);
                    if (w == null) continue;
                    works.Add(w);
                    keys += w.nk;
                    JobHandle.ScheduleBatchedJobs();
                }
                double keyMs = sw.Elapsed.TotalMilliseconds;
                foreach (var w in works)
                {
                    w.handle.Complete();
                    for (int i = 0; i < w.nv; i++) w.colors[i].a = w.ao[w.keyOf[i]];
                    w.mesh.SetColors(w.colors);
                    int k = ChunkOfMesh(w.mesh);
                    if (k >= 0) RememberAo(k, w);
                }
                aoStats = $"{works.Count} mesh(es), {keys} keys: keyed {keyMs:0.0} ms, total {sw.Elapsed.TotalMilliseconds:0.0} ms";
            }
            finally { foreach (var w in works) w.Dispose(); }
        }

        AoWork AoBegin(MeshBuilder mb, int terrainVerts, Mesh mesh)
        {
            int nv = mb.verts.Count;
            if (nv == 0) return null;
            var verts = mb.verts.ToArray();
            var norms = mb.normals.ToArray();
            var uvs = mb.uvs.ToArray();
            var w = new AoWork { nv = nv, mesh = mesh, keyOf = new int[nv], keys = new long[nv], colors = mb.colors.ToArray() };
            var keyOf = w.keyOf;
            var keys = w.keys;
            var origins = w.origins = new NativeArray<Vector3>(nv, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var normals = w.normals = new NativeArray<Vector3>(nv, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            int nk = 0;
            var byKey = new Dictionary<long, int>(nv / 2);
            for (int i = 0; i < terrainVerts; i++)
            {
                long key = PackKey(verts[i], default, false);
                if (!byKey.TryGetValue(key, out int id)) { id = nk++; byKey[key] = id; keys[id] = key; origins[id] = verts[i]; normals[id] = norms[i]; }
                keyOf[i] = id;
            }
            for (int i = terrainVerts; i + 2 < nv; i += 3)
            {
                Vector3 a = verts[i], b = verts[i + 1], c = verts[i + 2], n = norms[i];
                float area = Vector3.Cross(b - a, c - a).sqrMagnitude; // (2 x area) squared
                if (area < 0.000025f || uvs[i].x > 0.5f) // small faces and swaying foliage: once per face
                {
                    origins[nk] = (a + b + c) * (1f / 3f); normals[nk] = n; keys[nk] = PackKey(origins[nk], n, true);
                    keyOf[i] = keyOf[i + 1] = keyOf[i + 2] = nk++;
                    continue;
                }
                for (int q = 0; q < 3; q++)
                {
                    long key = PackKey(verts[i + q], n, true);
                    if (!byKey.TryGetValue(key, out int id)) { id = nk++; byKey[key] = id; keys[id] = key; origins[id] = verts[i + q]; normals[id] = n; }
                    keyOf[i + q] = id;
                }
            }
            w.nk = nk;
            int nr = aoRays;
            var dirs = w.dirs = new NativeArray<Vector3>(nr, Allocator.TempJob);
            var r = new System.Random(5);
            for (int i = 0; i < nr; i++)
            {
                float u = (i + 0.5f) / nr, v = (float)r.NextDouble();
                float rad = Mathf.Sqrt(u), phi = v * Mathf.PI * 2f + i * 2.4f;
                dirs[i] = new Vector3(rad * Mathf.Cos(phi), rad * Mathf.Sin(phi), Mathf.Sqrt(1 - u));
            }
            w.cmds = new NativeArray<RaycastCommand>(nk * nr, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            w.hits = new NativeArray<RaycastHit>(nk * nr, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            w.ao = new NativeArray<float>(nk, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var build = new AoCommands
            {
                origins = origins, normals = normals, dirs = dirs, scene = gameObject.scene.GetPhysicsScene(),
                query = new QueryParameters(1 << AoLayer, false, QueryTriggerInteraction.Ignore, false),
                toWorld = transform.localToWorldMatrix, distance = aoDistance, rays = nr, commands = w.cmds,
            }.Schedule(nk, 64);
            var cast = RaycastCommand.ScheduleBatch(w.cmds, w.hits, 128, 1, build);
            w.handle = new AoSum { hits = w.hits, ao = w.ao, distance = aoDistance, rays = nr }.Schedule(nk, 64, cast);
            return w;
        }
    }
}
