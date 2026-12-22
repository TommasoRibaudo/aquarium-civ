using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// P8 #286 (keepers-hands 2 beat 6): the pond's frogs and ducks, low poly and pooled (six frogs, two ducks, four lily pads,
    /// all made once and shown or hidden).
    /// <list type="bullet">
    /// <item>Frogs sit on the bank and on the lily pads: two or three by day, five or six at dusk and night (as the frog sound
    /// grows at night), none in winter. They puff their throat now and then (more at night), and hop into the water when a person
    /// comes near; a while later another sits somewhere else.</item>
    /// <item>Ducks (P9 #421/#424: as many as the sim's wild flock, up to its cap of 8; the pond's size no longer brings them): one duck paddles on it, dabbles
    /// (tail up) now and then, and sometimes waddles ashore for a while. A person coming close sends it paddling off.</item>
    /// </list>
    /// </summary>
    public class PondLife : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static PondLife Instance { get; private set; }

        public const int DuckPondCells = 20, TwoDucksPondCells = 40, MaxPads = 4;
        public static int MaxFrogs => AquariumCiv.Sim.AnimalBudget.Frogs;
        /// <summary>The most ducks the pond draws: the budget (#710). Tester 2026-11-08: it was 2, so a flock of 8 after a
        /// ten-year jump showed as 2.</summary>
        public static int MaxDucks => AquariumCiv.Sim.SimCore.DucksShownCap;
        /// <summary>A person closer than this (box units) sends a frog into the water, and a duck away.</summary>
        public const float FrogFlee = 0.32f, DuckFlee = 0.30f;

        sealed class Frog
        {
            public Transform root, throat; public GameObject go;
            public Vector3 at, from, to; public int state; // 0 hidden, 1 sit, 2 hop in, 3 gone (waiting)
            public float t, timer, puff; public bool onPad;
            /// <summary>#692 part 4 (B37): a camp scene has it: it sits on (no fleeing), or is posed in a kid's hands until <see cref="heldUntil"/>.</summary>
            public bool claimed; public float heldUntil = -1f;
        }
        sealed class Duck
        {
            public Transform root, head, tail; public GameObject go;
            public Vector2 at, to; public float yaw, timer, dabble; public int state; // 0 hidden, 1 paddle, 2 dabble, 3 ashore (walk), 4 stand ashore, 5 back
            public Vector2 shore;
            /// <summary>#364: seconds it keeps paddling off fast after a splash (the fisher's yank).</summary>
            public float flee;
            /// <summary>#618: seconds into the fly-off (winter) or the fly-in (spring); -100 = neither, below 0 = waiting its turn.</summary>
            public float fly = -100f; public bool flyIn; public Vector2 flyFrom, flyTo;
            /// <summary>#428: the wings (folded unless a scene spreads them).</summary>
            public Transform wingL, wingR;
            /// <summary>#428: a scene has it (the egg run's mother, the ducklings' mother): posed by <see cref="PoseDuck"/> until <see cref="heldUntil"/>.</summary>
            public bool claimed; public float heldUntil = -1f;
        }
        /// <summary>#428 (B15.c): a duckling, 0.025 u, yellow-brown.</summary>
        sealed class Duckling { public Transform root; public GameObject go; public Vector2 at; public float yaw; }

        /// <summary>#618: the wild ducks are away for the winter (PondIce.DucksAway): the flock flies off at the freeze and back in spring.</summary>
        public bool DucksAway { get; private set; }
        /// <summary>#618: seconds of a fly-off or a fly-in, and how high and far it goes (u).</summary>
        public const float FlySeconds = 2.6f, FlyHigh = 0.9f, FlyFar = 1.6f;
        /// <summary>Ducks flying now (tests).</summary>
        public int DucksFlying { get; private set; }

        BoxView box;
        Transform holder, rootSeen;
        readonly List<Frog> frogs = new();
        readonly List<Duck> ducks = new();
        readonly List<Transform> pads = new();
        readonly List<int> water = new(), bank = new();
        int poolKey = int.MinValue, poolCells = -1;
        float forceFrogsUntil = -1f, forceDucksUntil = -1f;
        readonly List<PersonRef> whoBuf = new(); readonly List<float> px = new(), pz = new();
        static Mesh frogBody, frogThroat, padMesh, duckBody, duckHead, duckTail, duckWing, ducklingBody;
        readonly List<Duckling> ducklings = new();
        /// <summary>#428: the mother's recent spots (newest first) the ambient line follows.</summary>
        readonly List<Vector2> trail = new();
        int tick;

        /// <summary>For tests and the panel.</summary>
        public int FrogsShown { get; private set; }
        public int DucksShown { get; private set; }
        public int PadsShown { get; private set; }
        public int FrogHops { get; private set; }
        public int ShoreVisits { get; private set; }
        public int FrogsSitting { get { int n = 0; foreach (var f in frogs) if (f.state == 1) n++; return n; } }
        public int DucksAshore { get { int n = 0; foreach (var d in ducks) if (d.state == 3 || d.state == 4) n++; return n; } }
        /// <summary>Extra spots (box-local x, z) that scare the animals like a person would (tests).</summary>
        public readonly List<Vector2> Scarers = new();
        public int WantedFrogs { get; private set; }
        public int WantedDucks { get; private set; }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static PondLife Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<PondLife>();
            return v != null ? v : b.gameObject.AddComponent<PondLife>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        void OnEnable() { if (Instance != null && Instance != this) { enabled = false; return; } Instance = this; box = GetComponent<BoxView>(); }
        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (holder != null) Destroy(holder.gameObject);
            holder = null; frogs.Clear(); ducks.Clear(); pads.Clear(); ducklings.Clear(); trail.Clear(); poolKey = int.MinValue;
        }

        // ---------------------------------------------------------------- cheats
        /// <summary>"Frogs now" (debug): the night's frogs show for a minute whatever the hour or season.</summary>
        public string FrogsNow()
        {
            if (box == null || box.layout.eco.pondCells <= 0) return "no pond yet (try 'water breaks the surface now')";
            forceFrogsUntil = Time.unscaledTime + 60f;
            return $"frogs: {MaxFrogs} for a minute";
        }

        /// <summary>"Ducks now" (debug): the ducks show for a minute whatever the pond's size (they need water to paddle on).</summary>
        public string DucksNow()
        {
            if (box == null || box.layout.eco.pondCells <= 0) return "no pond yet (try 'water breaks the surface now')";
            forceDucksUntil = Time.unscaledTime + 60f;
            return $"ducks: {MaxDucks} for a minute (pond is {box.layout.eco.pondCells} cells; they come by themselves from {DuckPondCells})";
        }

        /// <summary>
        /// #315: a croak is about to sound: one sitting frog puffs its throat with it (a sound goes with something on screen) and its
        /// world position comes back. False when no frog sits on the bank or a pad, so no croak plays.
        /// </summary>
        public bool TryCroak(out Vector3 world)
        {
            world = default;
            int n = 0;
            // a box rebuild destroys the pool's holder before the pool is rebuilt: a frog whose body is gone can't croak (B3FireWatch, 2026-12-10)
            foreach (var f in frogs) if (f.state == 1 && f.root != null) n++;
            if (n == 0) return false;
            int k = Random.Range(0, n);
            foreach (var f in frogs)
            {
                if (f.state != 1 || f.root == null || k-- > 0) continue;
                f.puff = 1f; f.timer = Mathf.Max(f.timer, 3f); // the call is the puff: its next idle puff is not right behind it
                world = f.root.position;
                return true;
            }
            return false;
        }

        /// <summary>Where the sitting frogs are (box-local), and the ducks (x, z), for tests.</summary>
        public void FrogSpots(List<Vector3> into) { into.Clear(); foreach (var f in frogs) if (f.state == 1) into.Add(f.at); }
        public void DuckSpots(List<Vector2> into) { into.Clear(); foreach (var d in ducks) if (d.state != 0) into.Add(d.at); }

        // ---------------------------------------------------------------- update
        void Update()
        {
            var sim = Sim;
            var pvNow = PeopleView.Find();
            ArrowsWhite = sim != null && pvNow != null && DuckBeats.ArrowsWhite(sim.ArrowsFletchedMonth, pvNow.Now.day); // #428 (B15.b)
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || box.layout.eco.pondCells <= 0) { HideAll(); return; }
            DropStalePool();
            var eco = box.layout.eco;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            EnsurePool();
            Rebuild(eco);

            var pv = PeopleView.Find();
            float hour = pv != null ? pv.Now.hour : 12f;
            if (pv != null && pv.Planner != null) pv.StandingNow(whoBuf, px, pz); else { whoBuf.Clear(); px.Clear(); pz.Clear(); }
            foreach (var s in Scarers) { px.Add(s.x); pz.Add(s.y); }

            int season = (int)((sim.State.month / 3 + 3) % 4);
            bool night = hour >= 17.5f || hour < 6f;
            var iceNow = IceView.Instance; // #618: nothing sits on the ice: the frogs keep under, the pads are frozen in
            bool iced = iceNow != null && iceNow.Amount > 0.3f;
            int wantF = water.Count == 0 || iced ? 0 : season == 3 ? 0 : night ? 5 : 2;
            wantF = Mathf.Min(wantF + (night ? 1 : 0) * (hour >= 20f || hour < 5f ? 1 : 0), MaxFrogs);
            wantF = Mathf.Min(wantF, 1 + water.Count / 3);
            if (Time.unscaledTime < forceFrogsUntil) wantF = MaxFrogs;
            // P9 #421/#424 (B12.d): the ducks are the sim's (placed by the Keeper), no longer the pond's size; none while their arrival plays
            int wantD = Mathf.Min(MaxDucks, sim.EcoDucksShown());
            bool away = pv != null && AquariumCiv.Sim.Eco.PondIce.DucksAway(sim, pv.Now.day); // #618
            if (away != DucksAway) StartFlights(away, wantD);
            DucksAway = away;
            if (away) wantD = 0;
            if (Time.unscaledTime < forceDucksUntil) wantD = MaxDucks;
            if (Time.unscaledTime < HoldDucksUntil) wantD = 0;
            if (!ReplayGate.Shows(-1)) wantD = 0; // #669: no record keeps how many ducks swam by year, so a replay shows none (only the box as it is now)
            WantedFrogs = wantF; WantedDucks = wantD;

            if (iced) { foreach (var p in pads) if (p != null) p.gameObject.SetActive(false); PadsShown = 0; } else UpdatePads(eco);
            UpdateFrogs(eco, wantF, night, dt);
            UpdateDucks(eco, wantD, dt);
            UpdateDucklings(eco, away || !ReplayGate.Shows(-1) ? 0 : sim.EcoDucklings, dt); // #428 (B15.c)
        }

        /// <summary>
        /// The pools hang under the box's root: a rebuilt box (a staged camp, a jump) destroys them before this Update sees the new root, and
        /// a splash from FishingView in that frame must not touch a destroyed frog (MissingReferenceException in Startle). Drops them at once.
        /// </summary>
        void DropStalePool()
        {
            bool gone = box == null || rootSeen != box.Root || (frogs.Count + ducks.Count > 0 && holder == null)
                        || frogs.Exists(f => f.go == null) || ducks.Exists(d => d.go == null); // polish-p9 Pass 2: any pooled animal destroyed: rebuild
            if (!gone) return;
            holder = null; frogs.Clear(); ducks.Clear(); pads.Clear(); ducklings.Clear(); trail.Clear(); poolKey = int.MinValue;
            rootSeen = box != null ? box.Root : null;
        }

        void HideAll()
        {
            if (holder != null) holder.gameObject.SetActive(false);
            FrogsShown = DucksShown = PadsShown = 0;
        }

        // ---------------------------------------------------------------- the pools
        void EnsurePool()
        {
            if (holder == null)
            {
                holder = new GameObject("PondLife") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            holder.gameObject.SetActive(true);
            if (frogs.Count == 0) { BuildMeshes(); for (int i = 0; i < MaxFrogs; i++) frogs.Add(MakeFrog(i)); }
            if (ducks.Count == 0) for (int i = 0; i < MaxDucks; i++) ducks.Add(MakeDuck(i));
            if (pads.Count == 0) for (int i = 0; i < MaxPads; i++) pads.Add(MakePad(i));
            if (ducklings.Count == 0) for (int i = 0; i < MaxDucklings; i++) ducklings.Add(MakeDuckling());
        }

        static GameObject Part(Transform parent, string name, Mesh m, Material mat, Vector3 at)
        {
            var g = new GameObject(name) { hideFlags = HideFlags.DontSave };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// <summary>P9 #424: the duck's parts (the ghost's silhouette and the ducks' arrival use the same duck); head and tail sit at
        /// <see cref="DuckHeadAt"/> and <see cref="DuckTailAt"/> from the body.</summary>
        public static void DuckMeshes(out Mesh body, out Mesh head, out Mesh tail)
        {
            BuildMeshes();
            body = duckBody; head = duckHead; tail = duckTail;
        }
        public static readonly Vector3 DuckHeadAt = new(0f, 0.040f, 0.030f), DuckTailAt = new(0f, 0.028f, -0.034f);

        /// <summary>P9 #424: while the ducks' arrival plays (until this unscaled time) the pond shows none of its own: the pair gliding
        /// down is the arrival's.</summary>
        public static float HoldDucksUntil = -1f;
        /// <summary>P9 #424: where the arrival's ducks stopped (box-local x, z): the pond's ducks start there instead of a cell of their own.</summary>
        public static readonly List<Vector2> DuckStarts = new();

        static void BuildMeshes()
        {
            if (frogBody != null) return;
            var green = new Color(0.30f, 0.52f, 0.18f); var belly = new Color(0.78f, 0.82f, 0.50f); var dark = new Color(0.07f, 0.08f, 0.05f);
            var mb = new MeshBuilder(61) { jitter = 0.02f };
            mb.Ico(new Vector3(0f, 0.012f, 0f), 0.014f, new Vector3(1f, 0.8f, 1.2f), green, 0.05f, belly);              // body
            mb.Ico(new Vector3(0f, 0.020f, 0.015f), 0.009f, new Vector3(1.2f, 0.8f, 1f), green, 0.04f);                   // head
            mb.Ico(new Vector3(0.006f, 0.027f, 0.018f), 0.0045f, Vector3.one, belly, 0.03f);                              // eyes
            mb.Ico(new Vector3(-0.006f, 0.027f, 0.018f), 0.0045f, Vector3.one, belly, 0.03f);
            mb.Ico(new Vector3(0.006f, 0.029f, 0.021f), 0.0022f, Vector3.one, dark, 0.02f);
            mb.Ico(new Vector3(-0.006f, 0.029f, 0.021f), 0.0022f, Vector3.one, dark, 0.02f);
            mb.Ico(new Vector3(0.012f, 0.005f, -0.010f), 0.006f, new Vector3(0.7f, 0.6f, 1.6f), green, 0.04f);            // folded hind legs
            mb.Ico(new Vector3(-0.012f, 0.005f, -0.010f), 0.006f, new Vector3(0.7f, 0.6f, 1.6f), green, 0.04f);
            frogBody = mb.ToMesh("FrogBody");
            var tb = new MeshBuilder(62) { jitter = 0f };
            tb.Ico(Vector3.zero, 0.007f, Vector3.one, belly, 0.02f);
            frogThroat = tb.ToMesh("FrogThroat");
            var pb = new MeshBuilder(63) { jitter = 0.02f };
            pb.Prism(Vector3.zero, 0.035f, 0.030f, 0.004f, 9, new Color(0.22f, 0.45f, 0.20f));
            pb.Ico(new Vector3(0.012f, 0.005f, 0.01f), 0.008f, new Vector3(1f, 0.3f, 1f), new Color(0.95f, 0.78f, 0.85f), 0.03f); // a pink bloom
            padMesh = pb.ToMesh("LilyPad");
            var db = new MeshBuilder(64) { jitter = 0.02f };
            var brown = new Color(0.50f, 0.38f, 0.24f); var cream = new Color(0.86f, 0.80f, 0.66f);
            db.Ico(new Vector3(0f, 0.016f, 0f), 0.026f, new Vector3(0.85f, 0.75f, 1.35f), brown, 0.05f, cream);           // body
            duckBody = db.ToMesh("DuckBody");
            var hb = new MeshBuilder(65) { jitter = 0.01f };
            hb.Ico(Vector3.zero, 0.014f, Vector3.one, new Color(0.14f, 0.40f, 0.22f), 0.04f);                              // green head
            hb.Ico(new Vector3(0f, -0.003f, 0.017f), 0.007f, new Vector3(1.1f, 0.5f, 1.5f), new Color(0.95f, 0.65f, 0.15f), 0.03f); // beak
            hb.Ico(new Vector3(0.008f, 0.004f, 0.008f), 0.0025f, Vector3.one, dark, 0.02f);
            hb.Ico(new Vector3(-0.008f, 0.004f, 0.008f), 0.0025f, Vector3.one, dark, 0.02f);
            duckHead = hb.ToMesh("DuckHead");
            var ab = new MeshBuilder(66) { jitter = 0.01f };
            ab.Ico(Vector3.zero, 0.012f, new Vector3(0.7f, 0.9f, 1.1f), cream, 0.03f);
            duckTail = ab.ToMesh("DuckTail");
            var wb = new MeshBuilder(67) { jitter = 0.01f }; // #428: a wing, pivoting at the shoulder (x 0), reaching out along +x
            wb.Ico(new Vector3(0.016f, 0f, -0.004f), 0.017f, new Vector3(1f, 0.25f, 0.75f), new Color(0.42f, 0.31f, 0.19f), 0.04f, cream);
            duckWing = wb.ToMesh("DuckWing");
            var kb = new MeshBuilder(68) { jitter = 0.02f }; // #428 (B15.c): a duckling, 0.025 u long, yellow-brown, its little head
            var fluff = new Color(0.86f, 0.72f, 0.32f);
            kb.Ico(new Vector3(0f, 0.008f, 0f), 0.0105f, new Vector3(0.9f, 0.8f, 1.2f), fluff, 0.05f, new Color(0.62f, 0.48f, 0.24f));
            kb.Ico(new Vector3(0f, 0.017f, 0.009f), 0.0065f, Vector3.one, fluff, 0.04f);
            kb.Ico(new Vector3(0f, 0.016f, 0.0155f), 0.003f, new Vector3(1.1f, 0.5f, 1.4f), new Color(0.95f, 0.6f, 0.15f), 0.02f);
            ducklingBody = kb.ToMesh("Duckling");
        }

        Frog MakeFrog(int i)
        {
            var f = new Frog();
            f.go = new GameObject("Frog") { hideFlags = HideFlags.DontSave };
            f.root = f.go.transform; f.root.SetParent(holder, false);
            f.root.localScale = Vector3.one * 1.8f; // small animals must still read at the default zoom
            Part(f.root, "Body", frogBody, box.SolidMaterial, Vector3.zero);
            f.throat = Part(f.root, "Throat", frogThroat, box.SolidMaterial, new Vector3(0f, 0.012f, 0.022f)).transform;
            f.throat.localScale = Vector3.zero;
            f.go.SetActive(false);
            f.timer = i * 0.9f;
            return f;
        }

        Duck MakeDuck(int i)
        {
            var d = new Duck();
            d.go = new GameObject("Duck") { hideFlags = HideFlags.DontSave };
            d.root = d.go.transform; d.root.SetParent(holder, false);
            Part(d.root, "Body", duckBody, box.SolidMaterial, Vector3.zero);
            d.head = Part(d.root, "Head", duckHead, box.SolidMaterial, DuckHeadAt).transform;
            d.tail = Part(d.root, "Tail", duckTail, box.SolidMaterial, DuckTailAt).transform;
            d.wingR = Part(d.root, "WingR", duckWing, box.SolidMaterial, new Vector3(0.017f, 0.026f, 0.002f)).transform;
            d.wingL = Part(d.root, "WingL", duckWing, box.SolidMaterial, new Vector3(-0.017f, 0.026f, 0.002f)).transform;
            d.wingL.localScale = new Vector3(-1f, 1f, 1f);
            Wings(d, 0f);
            d.go.SetActive(false);
            d.timer = 1f + i;
            return d;
        }

        Transform MakePad(int i)
        {
            var g = Part(holder, "LilyPad", padMesh, box.SolidMaterial, Vector3.zero);
            g.SetActive(false);
            return g.transform;
        }

        // ---------------------------------------------------------------- cells
        /// <summary>The pond's water cells and the bank cells beside them, rebuilt when the pond changes.</summary>
        void Rebuild(EcoLayer eco)
        {
            int key = eco.pondCells * 31 + Mathf.RoundToInt(eco.waterY * 1000f);
            if (key == poolKey && water.Count > 0) return;
            poolKey = key;
            water.Clear(); bank.Clear();
            for (int c = 0; c < SiteMap.N; c++) if (eco.WaterCell(c)) water.Add(c);
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (eco.WaterCell(c) || eco.At(c) == EcoLayer.Tree) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c); bool next = false;
                for (int dj = -1; dj <= 1 && !next; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= SiteMap.NX || b >= SiteMap.NZ) continue;
                        if (eco.WaterCell(SiteMap.Index(a, b))) { next = true; break; }
                    }
                if (next) bank.Add(c);
            }
        }

        bool IsWaterAt(EcoLayer eco, float x, float z) => eco.WaterCell(SiteMap.CellAt(x, z));
        Vector3 OnWater(EcoLayer eco, float x, float z, float up = 0f) => new Vector3(x, eco.waterY + up, z);
        Vector3 OnBank(EcoLayer eco, float x, float z) => new Vector3(x, Mathf.Max(box.land.Height(x, z), eco.waterY) , z);

        float NearestPerson(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < px.Count; i++) { float dx = px[i] - x, dz = pz[i] - z; float d = dx * dx + dz * dz; if (d < best) best = d; }
            return Mathf.Sqrt(best);
        }

        static float H(int a, int b) { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFF) / 65535f; }

        // ---------------------------------------------------------------- pads
        readonly List<Vector3> padAt = new();
        void UpdatePads(EcoLayer eco)
        {
            // a few lily pads on water cells that have water all round them (not at the edge)
            padAt.Clear();
            int want = Mathf.Min(MaxPads, water.Count / 5);
            for (int k = 0; k < water.Count && padAt.Count < want; k++)
            {
                int c = water[(k * 7 + 3) % water.Count];
                int i = SiteMap.I(c), j = SiteMap.J(c);
                bool inner = true;
                for (int dj = -1; dj <= 1 && inner; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= SiteMap.NX || b >= SiteMap.NZ || !eco.WaterCell(SiteMap.Index(a, b))) { inner = false; break; }
                    }
                if (!inner || !box.WaterDrawnAt(SiteMap.CXc(c), SiteMap.CZc(c))) continue; // #1084: not on a young pond's damp ground
                bool far = true;
                foreach (var p in padAt) if ((p.x - SiteMap.CXc(c)) * (p.x - SiteMap.CXc(c)) + (p.z - SiteMap.CZc(c)) * (p.z - SiteMap.CZc(c)) < 0.09f) far = false;
                if (far) padAt.Add(new Vector3(SiteMap.CXc(c), eco.waterY + 0.003f, SiteMap.CZc(c)));
            }
            PadsShown = padAt.Count;
            for (int i = 0; i < pads.Count; i++)
            {
                bool on = i < padAt.Count;
                if (on) { pads[i].localPosition = padAt[i]; pads[i].localRotation = Quaternion.Euler(0f, i * 70f, 0f); }
                pads[i].gameObject.SetActive(on);
            }
        }

        // ---------------------------------------------------------------- frogs
        /// <summary>The splash radius (box units) in which a frog hops in and a duck paddles off (#364: the fisher's yank; the spec says 0.5 u).</summary>
        public const float StartleRadius = 0.5f;
        public int Startles { get; private set; }

        /// <summary>
        /// #364: a splash at <paramref name="world"/> (the fish leaves the water): every sitting frog within <paramref name="radius"/> hops in, and every
        /// duck on the water or the bank within it paddles off the other way, fast, for a few seconds. Returns how many animals moved off.
        /// </summary>
        public int Startle(Vector3 world, float radius = StartleRadius)
        {
            if (box == null || box.Root == null || !isActiveAndEnabled) return 0;
            DropStalePool();
            var eco = box.layout.eco;
            if (eco.pondCells <= 0) return 0;
            var l = box.Root.InverseTransformPoint(world);
            var from = new Vector2(l.x, l.z);
            float r2 = radius * radius;
            int n = 0;
            // polish-p9 Pass 2: a frog's object can go without its holder (or before this frame's root check): never touch a destroyed one
            foreach (var f in frogs)
                if (f.go != null && f.root != null && f.state == 1 && !f.claimed && f.go.activeSelf && (new Vector2(f.at.x, f.at.z) - from).sqrMagnitude < r2) { Hop(f, eco); n++; }
            foreach (var d in ducks)
            {
                if (d.state == 0 || d.state == 3 || d.state == 4 || d.claimed || water.Count == 0 || (d.at - from).sqrMagnitude >= r2) continue;
                // the farthest water from the splash among a few cells
                Vector2 best = d.at; float bestD = -1f;
                for (int k = 0; k < 8; k++)
                {
                    int c = water[(int)((uint)(d.at.x * 977f + d.at.y * 131f + k * 7919f) % (uint)water.Count)];
                    var q = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c));
                    float dist = (q - from).sqrMagnitude;
                    if (dist > bestD) { bestD = dist; best = q; }
                }
                d.to = best; d.state = 5; d.timer = 4f; d.flee = 2.5f;
                n++;
            }
            Startles += n;
            return n;
        }

        void UpdateFrogs(EcoLayer eco, int want, bool night, float dt)
        {
            int active = 0;
            foreach (var f in frogs) if (f.state != 0) active++;
            int shown = 0;
            for (int i = 0; i < frogs.Count; i++)
            {
                var f = frogs[i];
                bool wanted = i < want;
                if (f.state == 0)
                {
                    if (!wanted) { f.go.SetActive(false); continue; }
                    f.timer -= dt;
                    if (f.timer <= 0f) Place(f, eco, i);
                    continue;
                }
                if (f.claimed && f.state == 1)
                {   // #692 part 4 (B37): held in the hands (posed by CampLife each frame), or sitting on while the kid creeps up
                    if (f.heldUntil >= 0f && Time.unscaledTime > f.heldUntil) { f.claimed = false; f.heldUntil = -1f; f.at = f.root.localPosition; Hop(f, eco); }
                    else { f.throat.localScale = Vector3.zero; shown++; continue; }
                }
                if (!wanted && f.state == 1) { f.go.SetActive(false); f.state = 0; f.timer = 1f; continue; }
                switch (f.state)
                {
                    case 1: // sitting
                        if (NearestPerson(f.at.x, f.at.z) < FrogFlee) { Hop(f, eco); break; }
                        f.timer -= dt;
                        if (f.timer <= 0f) { f.puff = 1f; f.timer = night ? Random.Range(2.5f, 6f) : Random.Range(7f, 16f); }
                        f.puff = Mathf.Max(0f, f.puff - dt * 1.4f);
                        float pk = Mathf.Sin(Mathf.Clamp01(f.puff) * Mathf.PI);
                        f.throat.localScale = Vector3.one * (pk * 1.6f);
                        break;
                    case 2: // hopping into the water
                        f.t += dt / 0.55f;
                        float u = Mathf.Clamp01(f.t);
                        var p = Vector3.Lerp(f.from, f.to, u);
                        p.y += Mathf.Sin(u * Mathf.PI) * 0.05f;
                        f.root.localPosition = p;
                        f.throat.localScale = Vector3.zero;
                        if (u >= 1f) { f.state = 3; f.go.SetActive(false); f.timer = Random.Range(9f, 16f); }
                        break;
                    case 3: break;
                }
                if (f.state == 3) { f.timer -= dt; if (f.timer <= 0f) { f.state = 0; f.timer = 0f; } }
                if (f.state == 1 || f.state == 2) shown++;
            }
            FrogsShown = shown;
        }

        void Place(Frog f, EcoLayer eco, int idx)
        {
            // half the frogs take a lily pad when there is one; the rest a bank cell away from people
            bool pad = padAt.Count > 0 && (idx % 2 == 1);
            Vector3 p;
            if (pad) { p = padAt[(idx / 2) % padAt.Count] + Vector3.up * 0.004f; f.onPad = true; }
            else
            {
                if (bank.Count == 0) { f.timer = 2f; return; }
                int pick = -1;
                for (int tries = 0; tries < 8; tries++)
                {
                    int c = bank[Random.Range(0, bank.Count)];
                    if (NearestPerson(SiteMap.CXc(c), SiteMap.CZc(c)) < FrogFlee * 1.5f) continue;
                    bool taken = false;
                    foreach (var o in frogs) if (o != f && o.state == 1 && (o.at - new Vector3(SiteMap.CXc(c), o.at.y, SiteMap.CZc(c))).sqrMagnitude < 0.0036f) taken = true;
                    if (!taken) { pick = c; break; }
                }
                if (pick < 0) { f.timer = 2f; return; }
                float x = SiteMap.CXc(pick) + (H(pick, idx) - 0.5f) * 0.06f, z = SiteMap.CZc(pick) + (H(idx, pick) - 0.5f) * 0.06f;
                p = OnBank(eco, x, z); f.onPad = false;
            }
            if (pad && NearestPerson(p.x, p.z) < FrogFlee) { f.timer = 3f; return; }
            f.at = p; f.state = 1; f.t = 0f; f.timer = Random.Range(1.5f, 5f); f.puff = 0f;
            f.root.localPosition = p;
            f.root.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            f.go.SetActive(true);
        }

        void Hop(Frog f, EcoLayer eco)
        {
            // into the nearest water cell
            Vector3 best = f.at; float bd = float.MaxValue;
            if (f.onPad) { best = f.at + new Vector3(0.02f, -0.01f, 0.02f); bd = 0f; }
            else
                for (int k = 0; k < water.Count; k++)
                {
                    int c = water[k]; float dx = SiteMap.CXc(c) - f.at.x, dz = SiteMap.CZc(c) - f.at.z, d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; best = new Vector3(SiteMap.CXc(c), eco.waterY - 0.004f, SiteMap.CZc(c)); }
                }
            f.from = f.at; f.to = best; f.t = 0f; f.state = 2; FrogHops++;
            var dir = best - f.at; if (dir.sqrMagnitude > 1e-6f) f.root.localRotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
        }

        // ---------------------------------------------------------------- #692 part 4: the camp's uses (B37 a frog caught, B15.d crumbs)
        /// <summary>B37: claims the sitting bank frog (not on a pad) nearest <paramref name="near"/> within <paramref name="reach"/>: it sits on and
        /// never flees until <see cref="FrogHopIn"/> or <see cref="FreeFrog"/>. Its index, or −1.</summary>
        public int ClaimFrog(Vector2 near, float reach, out Vector3 at)
        {
            at = default; int best = -1; float bd = reach * reach;
            for (int i = 0; i < frogs.Count; i++)
            {
                var f = frogs[i];
                if (f.state != 1 || f.onPad || f.claimed || !f.go.activeSelf) continue;
                float d = (new Vector2(f.at.x, f.at.z) - near).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            if (best >= 0) { frogs[best].claimed = true; frogs[best].heldUntil = -1f; at = frogs[best].at; }
            return best;
        }

        /// <summary>B37's cheat: a frog sits at the bank spot <paramref name="spot"/> now (claimed). Its index, or −1 (no pond, no frog free).</summary>
        public int PlaceFrogAt(Vector2 spot)
        {
            if (box == null || box.Root == null) return -1;
            if (holder == null || frogs.Count == 0) return -1;
            var eco = box.layout.eco;
            for (int i = 0; i < frogs.Count; i++)
            {
                var f = frogs[i];
                if (f.claimed || f.state == 2) continue;
                f.at = OnBank(eco, spot.x, spot.y); f.state = 1; f.onPad = false; f.t = 0f; f.timer = 3f; f.puff = 0f;
                f.root.localPosition = f.at; f.root.localRotation = Quaternion.Euler(0f, i * 61f, 0f);
                f.go.SetActive(true);
                f.claimed = true; f.heldUntil = -1f;
                return i;
            }
            return -1;
        }

        /// <summary>B37: the claimed frog is in a kid's hands this frame (box-local position, yaw, a wriggle roll in degrees). If nobody poses
        /// it for a second it hops in by itself.</summary>
        public void PoseFrog(int i, Vector3 local, float yaw, float wriggle)
        {
            if (i < 0 || i >= frogs.Count || !frogs[i].claimed) return;
            var f = frogs[i];
            f.heldUntil = Time.unscaledTime + 1f;
            f.root.localPosition = local; f.root.localRotation = Quaternion.Euler(0f, yaw, wriggle);
            f.go.SetActive(true);
        }

        /// <summary>B37: the claimed frog hops into the nearest water (let go, or quicker than the kid).</summary>
        public void FrogHopIn(int i)
        {
            if (i < 0 || i >= frogs.Count || box == null) return;
            var f = frogs[i];
            if (!f.claimed) return;
            f.claimed = false; f.heldUntil = -1f; f.at = f.root.localPosition;
            if (f.state == 1) Hop(f, box.layout.eco);
        }

        /// <summary>The scene ended without a hop: the frog is its own again.</summary>
        public void FreeFrog(int i) { if (i >= 0 && i < frogs.Count) { frogs[i].claimed = false; frogs[i].heldUntil = -1f; } }

        public bool FrogHeld(int i) => i >= 0 && i < frogs.Count && frogs[i].claimed;
        public bool FrogAt(int i, out Vector3 local) { local = default; if (i < 0 || i >= frogs.Count || !frogs[i].go.activeSelf) return false; local = frogs[i].root.localPosition; return true; }

        float lureUntil = -1f; Vector2 lureWater, lureBank; bool climbed, climbNow;
        /// <summary>B15.d, called each frame while the crumbs fly: the ducks paddle fast (2×) to the water in front of <paramref name="bank"/> and
        /// peck there, never shy of the kids; with <paramref name="climb"/> the nearest climbs out onto the bank (once a lure). A new
        /// <paramref name="fresh"/> lure starts over.</summary>
        public void Lure(Vector2 bank, Vector2 toWater, bool climb, bool fresh)
        {
            if (fresh || !Luring) climbed = false;
            lureUntil = Time.unscaledTime + 0.5f; climbNow = climb;
            lureBank = bank + toWater * 0.03f; lureWater = bank + toWater * 0.2f;
        }
        public bool Luring => Time.unscaledTime < lureUntil;
        /// <summary>Ducks that came to the crumbs (tests).</summary>
        public int LuredDucks { get; private set; }
        public bool DuckClimbedOut => climbed;

        /// <summary>B15.d: one duck's step while the crumbs draw them; true when it took the duck.</summary>
        bool LureStep(Duck d, int i, EcoLayer eco, float dt)
        {
            if (!Luring || d.state == 0 || d.fly > -10f || d.claimed) return false;
            var spot = lureWater + new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f)) * 0.05f;
            if (!climbed && climbNow && (d.state == 1 || d.state == 2 || d.state == 5))
            {   // the nearest duck climbs out
                float bd = float.MaxValue; Duck near = null;
                foreach (var o in ducks) if (o.state != 0 && o.fly <= -10f) { float q = (o.at - lureBank).sqrMagnitude; if (q < bd) { bd = q; near = o; } }
                if (near == d) { climbed = true; d.shore = lureBank; d.to = lureBank; d.state = 3; }
            }
            if (d.state == 3) { Move(d, eco, 0.05f, dt, true); if ((d.at - d.shore).sqrMagnitude < 0.0004f) { d.state = 4; d.dabble = 0f; } Pose(d, eco); return true; }
            if (d.state == 4) { d.dabble += dt; Pose(d, eco); d.head.localRotation = Quaternion.Euler(30f + 25f * Mathf.Sin(Time.time * 9f), 0f, 0f); return true; } // pecking
            if (d.state == 5) d.state = 1;
            if ((d.at - spot).sqrMagnitude > 0.0009f)
            {
                if (d.state == 2) d.state = 1;
                d.to = spot;
                var before = d.at;
                Move(d, eco, 0.10f, dt);
                if ((d.at - before).sqrMagnitude < 1e-10f) { d.at = Vector2.MoveTowards(d.at, spot, 0.10f * dt); } // the edge cell: still come
            }
            else if (d.state != 2) { d.state = 2; d.dabble = 0f; LuredDucks++; }
            else { d.dabble += dt; if (d.dabble > 3.2f) d.dabble = 0.3f; } // peck on
            Pose(d, eco);
            return true;
        }

        /// <summary>B15.d's cheat: the shown ducks (the nearest water to <paramref name="bank"/>) and whether any are on view.</summary>
        public int DucksOnWater { get { int n = 0; foreach (var d in ducks) if (d.state != 0 && d.fly <= -10f) n++; return n; } }

        // ---------------------------------------------------------------- ducks
        /// <summary>#618: the shown ducks take off (winter) or the flock comes back (spring): each on its own line, a moment apart.</summary>
        void StartFlights(bool leaving, int flock)
        {
            if (water.Count == 0) return;
            for (int i = 0; i < ducks.Count; i++)
            {
                var d = ducks[i];
                var outward = new Vector2(Mathf.Cos(i * 2.1f + 0.4f), Mathf.Sin(i * 2.1f + 0.4f));
                if (leaving)
                {
                    if (d.state == 0) continue;
                    d.fly = -0.25f * i - 0.001f; d.flyIn = false; d.flyFrom = d.at; d.flyTo = d.at + outward * FlyFar;
                }
                else if (i < flock)
                {
                    int c = water[(i * 13 + 5) % water.Count];
                    var spot = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c));
                    d.fly = -0.3f * i - 0.001f; d.flyIn = true; d.flyFrom = spot + outward * FlyFar; d.flyTo = spot;
                    d.at = spot; d.to = spot; d.state = 1; d.timer = 3f;
                    d.go.SetActive(false);
                }
            }
        }

        /// <summary>#618: one step of a duck's flight; true while it flies or waits its turn (then it is posed here, not on the water).</summary>
        bool Fly(Duck d, EcoLayer eco, float dt)
        {
            if (d.fly <= -10f) return false;
            if (d.fly < 0f)
            {   // its turn hasn't come: a leaver holds where it is, a comer isn't here yet
                d.fly += dt;
                if (d.flyIn) d.go.SetActive(false);
                return true;
            }
            float u = Mathf.Clamp01(d.fly / FlySeconds);
            float k = d.flyIn ? 1f - u : u; // 0 on the water .. 1 far up and away
            var p = Vector2.Lerp(d.flyIn ? d.flyTo : d.flyFrom, d.flyIn ? d.flyFrom : d.flyTo, k * k);
            float y = eco.waterY + 0.004f + FlyHigh * k * k;
            var dir = d.flyIn ? d.flyTo - d.flyFrom : d.flyTo - d.flyFrom;
            d.go.SetActive(true);
            d.root.localPosition = new Vector3(p.x, y, p.y);
            d.root.localRotation = Quaternion.Euler(d.flyIn ? 8f : -14f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, Mathf.Sin(d.fly * 14f) * 6f);
            d.fly += dt;
            if (d.fly < FlySeconds) return true;
            d.fly = -100f;
            if (!d.flyIn) { d.go.SetActive(false); d.state = 0; }
            else { d.at = d.flyTo; d.to = d.at; d.yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg; }
            return false;
        }

        void UpdateDucks(EcoLayer eco, int want, float dt)
        {
            int shown = 0, flying = 0;
            for (int i = 0; i < ducks.Count; i++)
            {
                var d = ducks[i];
                if (d.fly > -10f && Fly(d, eco, dt)) { flying++; continue; }
                if (d.claimed)
                {   // #428: a scene poses it (PoseDuck); let go a second after the last pose
                    if (Time.unscaledTime <= d.heldUntil) { shown++; continue; }
                    d.claimed = false; d.heldUntil = -1f; d.state = d.state == 0 ? 1 : 5; d.timer = 0f; Wings(d, 0f);
                }
                if (i >= want) { if (d.state != 0) { d.go.SetActive(false); d.state = 0; } continue; }
                if (d.state != 0 && LureStep(d, i, eco, dt)) { shown++; continue; } // #692 part 4 (B15.d)
                if (d.state == 0)
                {
                    int c = water[(i * 13 + 5) % water.Count];
                    d.at = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c)); d.to = d.at; d.state = 1; d.timer = Random.Range(2f, 5f);
                    if (i < DuckStarts.Count) { d.at = DuckStarts[i]; d.to = d.at; if (i == DuckStarts.Count - 1 || i == want - 1) DuckStarts.Clear(); } // #424: from where they landed
                    d.go.SetActive(true);
                }
                bool scared = NearestPerson(d.at.x, d.at.y) < DuckFlee;
                float speed = 0.05f;
                if (scared && d.state != 1) { d.state = 5; }
                switch (d.state)
                {
                    case 1: // paddling
                    case 5:
                        if (scared || (d.at - d.to).sqrMagnitude < 0.0004f || d.timer <= 0f) PickTarget(d, eco, scared);
                        d.timer -= dt;
                        if (scared || d.flee > 0f) speed = 0.12f;
                        d.flee = Mathf.Max(0f, d.flee - dt);
                        Move(d, eco, speed, dt);
                        if (!scared && (d.at - d.to).sqrMagnitude < 0.0009f && Random.value < dt * 0.25f) { d.state = 2; d.dabble = 0f; }
                        else if (!scared && d.state == 5) d.state = 1;
                        break;
                    case 2: // dabbling
                        d.dabble += dt;
                        if (scared) { d.state = 5; break; }
                        if (d.dabble > 3.2f)
                        {
                            d.state = 1; d.timer = 0f;
                            if (bank.Count > 0 && Random.value < 0.3f) StartShore(d, eco);
                        }
                        break;
                    case 3: // waddling ashore
                        Move(d, eco, 0.03f, dt, true);
                        if ((d.at - d.shore).sqrMagnitude < 0.0004f) { d.state = 4; d.dabble = 0f; ShoreVisits++; }
                        break;
                    case 4: // standing on the bank
                        d.dabble += dt;
                        if (d.dabble > 7f) { d.state = 5; d.timer = 0f; }
                        break;
                }
                Pose(d, eco);
                shown++;
            }
            DucksShown = shown; DucksFlying = flying;
        }

        void StartShore(Duck d, EcoLayer eco)
        {
            int c = bank[Random.Range(0, bank.Count)];
            d.shore = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c));
            if (NearestPerson(d.shore.x, d.shore.y) < DuckFlee * 1.5f) return;
            d.to = d.shore; d.state = 3;
        }

        void PickTarget(Duck d, EcoLayer eco, bool scared)
        {
            d.timer = Random.Range(4f, 9f);
            Vector2 best = d.at; float bestScore = float.MinValue;
            for (int k = 0; k < 6; k++)
            {
                int c = water[Random.Range(0, water.Count)];
                var q = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c));
                float dist = (q - d.at).magnitude;
                if (dist > 0.6f && !scared) continue;
                float score = scared ? NearestPerson(q.x, q.y) : -Mathf.Abs(dist - 0.25f);
                if (score > bestScore) { bestScore = score; best = q; }
            }
            d.to = best;
        }

        void Move(Duck d, EcoLayer eco, float speed, float dt, bool ashore = false)
        {
            var dir = d.to - d.at;
            float len = dir.magnitude;
            if (len < 0.004f) return;
            dir /= len;
            float step = Mathf.Min(len, speed * dt);
            var next = d.at + dir * step;
            // a paddling duck stays on the water: if the next cell is land, stop here and choose again
            if (!ashore && !IsWaterAt(eco, next.x, next.y)) { d.to = d.at; return; }
            d.at = next;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            d.yaw = Mathf.LerpAngle(d.yaw, yaw, 1f - Mathf.Exp(-6f * dt));
        }

        // ---------------------------------------------------------------- #428 the ducks' scenes (B15) and the ducklings
        /// <summary>#428 (B15.b): the hunters' arrows and quivers show white fletching (from the day after the feathers came).</summary>
        public static bool ArrowsWhite { get; private set; }
        /// <summary>The most ducklings drawn (the spec's line is 3-5).</summary>
        public const int MaxDucklings = 5;
        /// <summary>Tests: frames a scene posed a duck; ducklings drawn now; frames the charge drew the wings spread.</summary>
        public int PosedDuckFrames { get; private set; }
        public int DucklingsShown { get; private set; }
        public int FlapFrames { get; private set; }
        float linePosedUntil = -1f;

        /// <summary>#428: a scene takes the shown duck on the water nearest <paramref name="near"/> (not flying): it does only what
        /// <see cref="PoseDuck"/> says until <see cref="FreeDuck"/> (or a second without a pose). Its index, or −1.</summary>
        public int ClaimDuck(Vector2 near)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < ducks.Count; i++)
            {
                var d = ducks[i];
                if (d.state == 0 || d.claimed || d.fly > -10f || !d.go.activeSelf) continue;
                float q = (d.at - near).sqrMagnitude;
                if (q < bd) { bd = q; best = i; }
            }
            if (best >= 0) { ducks[best].claimed = true; ducks[best].heldUntil = Time.unscaledTime + 1f; }
            return best;
        }

        /// <summary>Where duck <paramref name="i"/> is now (box-local x, z).</summary>
        public bool DuckAt(int i, out Vector2 at) { at = default; if (i < 0 || i >= ducks.Count || ducks[i].state == 0) return false; at = ducks[i].at; return true; }

        /// <summary>#428: the claimed duck this frame: on the water or the bank at <see cref="DuckFrame.pos"/>, the hop, the wings, the neck, the tail.</summary>
        public void PoseDuck(int i, DuckFrame f)
        {
            if (i < 0 || i >= ducks.Count || !ducks[i].claimed || box == null) return;
            var d = ducks[i];
            var eco = box.layout.eco;
            d.heldUntil = Time.unscaledTime + 1f;
            d.at = f.pos; d.yaw = f.yaw; d.to = f.pos;
            d.state = f.onLand ? 4 : 1;
            bool water = IsWaterAt(eco, f.pos.x, f.pos.y) && !f.onLand;
            float y = water ? eco.waterY + 0.004f : Mathf.Max(box.land.Height(f.pos.x, f.pos.y), eco.waterY);
            d.root.localPosition = new Vector3(f.pos.x, y + f.hop, f.pos.y);
            float pitch = f.act == DuckAct.Charge ? -12f : f.act == DuckAct.Stand ? -18f : 0f; // up on the feet, breast out
            d.root.localRotation = Quaternion.Euler(pitch, f.yaw, 0f);
            d.head.localPosition = DuckHeadAt + new Vector3(0f, -0.008f * f.neck, 0.018f * f.neck); // the neck stretched out low
            d.head.localRotation = Quaternion.Euler(25f * f.neck, 0f, 0f);
            d.tail.localRotation = Quaternion.Euler(0f, f.tail, 0f);
            if (f.act == DuckAct.Sit) d.root.localPosition += Vector3.down * 0.006f; // down on the nest
            Wings(d, f.wing);
            d.go.SetActive(true);
            PosedDuckFrames++;
            if (f.wing > 30f) FlapFrames++;
        }

        public void FreeDuck(int i)
        {
            if (i < 0 || i >= ducks.Count) return;
            var d = ducks[i];
            if (!d.claimed) return;
            d.claimed = false; d.heldUntil = -1f; d.state = 5; d.timer = 0f;
            d.head.localPosition = DuckHeadAt; d.tail.localRotation = Quaternion.identity; Wings(d, 0f);
        }

        /// <summary>The wings: folded on the back at 0, spread up and out to <paramref name="deg"/>.</summary>
        static void Wings(Duck d, float deg)
        {
            if (d.wingR == null) return;
            bool open = deg > 1f;
            d.wingR.localRotation = Quaternion.Euler(0f, 0f, open ? deg : 0f);
            d.wingL.localRotation = Quaternion.Euler(0f, 0f, open ? -deg : 0f);
            d.wingR.localScale = new Vector3(open ? 1f : 0.55f, 1f, 1f); // folded: tucked against the body
            d.wingL.localScale = new Vector3(open ? -1f : -0.55f, 1f, 1f);
        }

        Duckling MakeDuckling()
        {
            var k = new Duckling();
            k.go = Part(holder, "Duckling", ducklingBody, box.SolidMaterial, Vector3.zero);
            k.root = k.go.transform;
            k.root.localScale = Vector3.one * 1.3f; // small animals must still read at the default zoom (the frogs' rule)
            k.go.SetActive(false);
            return k;
        }

        /// <summary>#428 (B15.c): a scene's line this frame: the ducklings at <paramref name="frames"/> (the mother is posed apart).</summary>
        public void PoseDucklings(IList<DuckFrame> frames)
        {
            if (box == null || holder == null) return;
            var eco = box.layout.eco;
            linePosedUntil = Time.unscaledTime + 0.5f;
            for (int i = 0; i < ducklings.Count; i++)
            {
                var k = ducklings[i];
                bool on = i < frames.Count;
                k.go.SetActive(on);
                if (!on) continue;
                var f = frames[i];
                k.at = f.pos; k.yaw = f.yaw;
                PlaceDuckling(k, eco, f.onLand, f.hop);
            }
            DucklingsShown = Mathf.Min(frames.Count, ducklings.Count);
        }

        void PlaceDuckling(Duckling k, EcoLayer eco, bool onLand, float hop)
        {
            bool water = !onLand && IsWaterAt(eco, k.at.x, k.at.y);
            float y = water ? eco.waterY + 0.003f + Mathf.Sin(Time.time * 2.4f + k.at.x * 30f) * 0.001f : Mathf.Max(box.land.Height(k.at.x, k.at.y), eco.waterY);
            k.root.localPosition = new Vector3(k.at.x, y + hop, k.at.y);
            k.root.localRotation = Quaternion.Euler(0f, k.yaw, 0f);
        }

        /// <summary>#428 (B15.c) the ambient line: after the hatch the first shown duck is the mother and <paramref name="count"/> ducklings
        /// (3-5) follow her trail, each 0.04 u behind the one before, catching up with a 0.25 s lag.</summary>
        void UpdateDucklings(EcoLayer eco, int count, float dt)
        {
            if (Time.unscaledTime < linePosedUntil) return; // a scene draws the line
            int n = count <= 0 ? 0 : Mathf.Clamp(count, 3, MaxDucklings);
            Duck mother = null;
            if (n > 0) foreach (var d in ducks) if (d.state != 0 && d.fly <= -10f && d.go.activeSelf) { mother = d; break; }
            if (mother == null) n = 0;
            if (n == 0) { foreach (var k in ducklings) k.go.SetActive(false); DucklingsShown = 0; trail.Clear(); return; }
            var m = mother.at;
            if (trail.Count == 0 || (trail[0] - m).sqrMagnitude > 0.003f * 0.003f) trail.Insert(0, m);
            if (trail.Count > 120) trail.RemoveAt(trail.Count - 1);
            bool landM = !IsWaterAt(eco, m.x, m.y);
            for (int i = 0; i < ducklings.Count; i++)
            {
                var k = ducklings[i];
                bool on = i < n;
                if (!on) { k.go.SetActive(false); continue; }
                var target = DuckBeats.TrailPoint(trail, 0.045f + DuckBeats.DucklingGap * (i + 1));
                if (!k.go.activeSelf) k.at = target;
                var before = k.at;
                k.at = Vector2.Lerp(k.at, target, 1f - Mathf.Exp(-dt / DuckBeats.DucklingLag));
                var dir = k.at - before;
                if (dir.sqrMagnitude > 1e-9f) k.yaw = Mathf.LerpAngle(k.yaw, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * dt));
                k.go.SetActive(true);
                PlaceDuckling(k, eco, landM && !IsWaterAt(eco, k.at.x, k.at.y), 0f);
            }
            DucklingsShown = n;
        }

        void Pose(Duck d, EcoLayer eco)
        {
            bool onWater = IsWaterAt(eco, d.at.x, d.at.y);
            float y = onWater ? eco.waterY + 0.004f + Mathf.Sin(Time.time * 2f + d.at.x * 20f) * 0.0015f
                              : Mathf.Max(box.land.Height(d.at.x, d.at.y), eco.waterY);
            d.root.localPosition = new Vector3(d.at.x, y, d.at.y);
            d.root.localRotation = Quaternion.Euler(0f, d.yaw, 0f);
            float dab = d.state == 2 ? Mathf.Sin(Mathf.Clamp01(d.dabble / 3.2f) * Mathf.PI) : 0f;
            d.root.localRotation *= Quaternion.Euler(dab * 55f, 0f, 0f); // tail up, head down
            d.head.localRotation = Quaternion.Euler(d.state == 4 ? Mathf.Sin(Time.time * 1.3f) * 12f : 0f, 0f, 0f);
        }
    }
}
