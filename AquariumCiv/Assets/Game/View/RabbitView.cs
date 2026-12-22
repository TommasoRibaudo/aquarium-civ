using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// Rabbits in the box (#282 phase 2; keepers-hands §2 beat 2): before the first rabbit, tracks in the grass at the meadow's
    /// edge; then the first rabbit hops in from the edge and a person nearby stops and points; then rabbits live in the meadow,
    /// as many as the sim counts (capped, <see cref="RabbitHerd.DefaultCap"/>). They graze, sit up and hop between green cells
    /// (<see cref="RabbitHerd.Field"/>), keep to the green, and scatter when someone comes close (<see cref="RabbitHerd.Scare"/>).
    /// <para><see cref="Field"/> and <see cref="FieldNow"/> are what the hunt planner shares (#283: <c>planner.Rabbits = Field</c>,
    /// sampled with <see cref="HuntClock.FieldSeconds"/>). Dolls are pooled.</para>
    /// </summary>
    [DefaultExecutionOrder(5)]
    public class RabbitView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static RabbitView Instance { get; private set; }

        /// <summary>P9 #424 (B12.b): the placed pair's arrival lasts this many seconds: they drop lightly from above the rim (0.5 s), land
        /// with a bounce and a grass puff, shake off, sit up and look round, then hop off into their day. (Was the first rabbit hopping
        /// in from the meadow's edge while a person pointed, #282; the people's reaction is LifeArrivalView's now.)</summary>
        public const float SignSeconds = 3.4f;
        /// <summary>The second of the pair lands this much after the first. #850 (feedback: placed rabbits "teleported"): the drop ends only
        /// when the second's hop into the field has ended too; it ended at <see cref="SignSeconds"/>, the second 0.18 s short of its spot,
        /// and the field took it the rest of the way (0.31 u) in one frame.</summary>
        public const float SecondLandsAfter = 0.18f;
        /// <summary>#850: the drop's last hop into the field goes at this pace (a hop's length over its time) and lasts at most this long.</summary>
        public const float LastHopSpeed = 2f * RabbitHerd.HopLen / RabbitHerd.HopTime, MaxLastHop = 3f; // twice a stroll: it catches its field pose (which wanders too)
        /// <summary>How far either rabbit of the dropping pair lands from the placed spot's centre (box units).</summary>
        public const float DropApart = 0.035f;
        public const float DropSeconds = 0.5f, DropHeight = 0.4f, BounceSeconds = 0.25f, ShakeSeconds = 0.7f, LookSeconds = 1.2f;
        /// <summary>Kept for old callers: the arrival plays at any hour now (B12.0: the people's reaction waits for dawn, not the arrival).</summary>
        public const float SignFromHour = 0f, SignToHour = 24f;

        /// <summary>The rabbits' shared field: the hunt planner takes this one (never its own).</summary>
        public RabbitHerd.Field Field { get; } = new RabbitHerd.Field();

        BoxView box;
        PeopleView people;
        Transform holder;
        Transform rootSeen;
        readonly List<RabbitDoll> pool = new();
        sealed class Slot
        {
            public RabbitDoll doll; public RabbitHerd.Scare scare = new(); public float grow; public int id;
            public float yawNow, yNow, aimYaw, aimY; public bool hopNow; // #1078: as drawn last frame, and as it was when chosen
            /// <summary>#362: this rabbit was hit by a thrown spear and lies where it fell until the hunter lifts it; a bolt the hunt set off
            /// (the first bound throws up grass).</summary>
            public HuntPlan fallenPlan; public bool huntBolt, wasRunning;
            /// <summary>#400: where the doll stood last frame (box-local x, z), for <see cref="BoundsInPlace"/>.</summary>
            public Vector2 lastAt; public bool hasLast;
        }
        readonly Dictionary<int, Slot> slots = new();
        readonly List<int> gone = new();
        readonly List<PersonRef> whoBuf = new();
        readonly List<float> px = new(), pz = new();
        double ownClock;
        float refreshT;
        int fieldSeason = int.MinValue, greenHash;
        bool fieldReady;

        // tracks
        GameObject tracks;
        int tracksKey;
        // #665: living tracks, fresh prints where the rabbits hop while they live
        GameObject liveTracks;
        Mesh liveMesh;
        long liveKey = long.MinValue;
        // the first rabbit's sign
        sealed class Sign { public readonly HashSet<int> hopping = new(); public int id; public float t; public Vector2 from; public PersonRef pointer; public readonly List<int> ids = new(); public readonly Dictionary<int, RabbitPose> at = new(); public bool landed; }
        Sign sign;

        /// <summary>Rabbit dolls shown now, and how many are fleeing, for tests and the debug panel.</summary>
        public int Shown { get { int n = 0; foreach (var s in slots.Values) if (s.doll != null && s.doll.gameObject.activeSelf) n++; return n; } }
        public int Fleeing { get { int n = 0; foreach (var s in slots.Values) if (s.scare.Fleeing) n++; return n; } }
        public bool TracksShown => tracks != null && tracks.activeSelf;
        /// <summary>#665: living trails drawn now (fresh prints of the rabbits alive), for tests and the tester. Never above <see cref="LiveTrailsMax"/>.</summary>
        public int LiveTrails { get; private set; }
        /// <summary>#665: where the living trails drawn now lie (box units), for tests and shots.</summary>
        public readonly List<Vector2> LiveTrailSpots = new();
        public bool SignPlaying => sign != null;
        public int SignsPlayed { get; private set; }
        /// <summary>#400 (playtest: "jump up and down on the same spot"): frames a rabbit was shown in the air in a hop or a bound without
        /// moving over the ground. Should stay 0; for tests and the tester.</summary>
        public int BoundsInPlace { get; private set; }
        /// <summary>Who pointed at the first rabbit (none before it), and whether they were really in the pointing activity.</summary>
        public PersonRef LastPointer => LifeArrivalView.Instance != null ? LifeArrivalView.Instance.LastPointer : PersonRef.None; // #424: the arrival view picks who points
        public int SignRabbitId => sign != null ? sign.id : -1;
        /// <summary>Where the dropping pair's first rabbit lands (box-local x, z), while the drop plays (tests).</summary>
        public bool TryGetDropSpot(out Vector2 at) { at = sign != null ? sign.from : default; return sign != null; }
        /// <summary>P9 #424: rabbits in the arrival's drop now (the pair), and how far it is (0..1).</summary>
        public int Dropping => sign != null ? sign.ids.Count : 0;
        public float DropProgress => sign != null ? Mathf.Clamp01(sign.t / SignSeconds) : 0f;
        /// <summary>P9 #424, the debug panel's "replay the rabbits' arrival": the drop plays again for the rabbits shown now.</summary>
        public bool ReplayDrop()
        {
            if (Field.Alive.Count == 0) return false;
            if (sign != null) EndSign(People);
            StartDrop();
            return true;
        }

        /// <summary>Extra spots (box-local x, z) that scare the rabbits like a person would: for tests and the debug panel.</summary>
        public readonly List<Vector2> Scarers = new();

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        /// <summary>The field's clock in seconds: the people's view day clock (what the hunt planner samples with).</summary>
        public double FieldNow
        {
            get
            {
                var pv = People;
                if (pv != null && pv.Planner != null) return HuntClock.FieldSeconds(pv.Now.day, pv.Now.hour);
                return ownClock;
            }
        }

        PeopleView People => people != null ? people : people = PeopleView.Find();

        public static RabbitView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<RabbitView>();
            return v != null ? v : b.gameObject.AddComponent<RabbitView>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (holder != null) Destroy(holder.gameObject);
            if (tracks != null) Destroy(tracks);
            DropLiveTracks();
            holder = null; tracks = null; slots.Clear(); pool.Clear();
        }

        void Update()
        {
            var sim = Sim;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            ownClock += dt;
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null) { HideAll(); return; }
            if (rootSeen != box.Root) { ForgetDolls(); rootSeen = box.Root; } // the box was rebuilt: its children went with the old root
            EnsureField(sim, dt);
            UpdateTracks(sim);
            UpdateLiveTracks(sim);
            TryStartSign(sim);
            UpdateRabbits(sim, dt);
        }

        // ---------------------------------------------------------------- the field
        void EnsureField(SimCore sim, float dt)
        {
            refreshT -= dt;
            int season = (int)(sim.State.month / 3);
            if (fieldReady && season == fieldSeason && refreshT > 0f) return;
            refreshT = 0.8f;
            // the green changes with the mists too, and the village builds on it (#400): refresh when the rabbits' ground changed
            int h = sim.EcoRabbitGroundKey();
            if (fieldReady && season == fieldSeason && h == greenHash) return;
            fieldReady = true; fieldSeason = season; greenHash = h;
            sim.EcoRabbitsRefresh(Field);
        }

        void HideAll()
        {
            foreach (var s in slots.Values) if (s.doll != null) { s.doll.gameObject.SetActive(false); pool.Add(s.doll); }
            slots.Clear();
            if (tracks != null) tracks.SetActive(false);
            if (liveTracks != null) liveTracks.SetActive(false);
            LiveTrails = 0;
            sign = null;
        }

        void ForgetDolls() { slots.Clear(); pool.Clear(); holder = null; tracks = null; tracksKey = 0; DropLiveTracks(); }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Rabbits") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        // ---------------------------------------------------------------- tracks
        /// <summary>#608: how many of the sim's track cells to draw: two trails for a pair, a third once the warren has grown (the sim picks three).</summary>
        public static int TrailsShown(int rabbits, int cells) => Mathf.Clamp(rabbits >= 5 ? 3 : 2, 0, cells);

        /// <summary>#608: 0 fresh .. 1 old, from the months since the tracks first showed (they leave six months after the first rabbit).</summary>
        public static float TrackAge(long monthsSince) => Mathf.Clamp01(monthsSince / 8f);

        void UpdateTracks(SimCore sim)
        {
            var cells = sim.EcoRabbitTrackCells;
            if (cells.Count == 0) { if (tracks != null) tracks.SetActive(false); return; }
            int n = TrailsShown(sim.EcoRabbitCount, cells.Count);
            long since = Mathf.Max(0, (int)(sim.State.month - Mathf.Max(0, (int)sim.State.eco.MonthOf(EcoMilestones.RabbitTracks))));
            int ageStep = Mathf.RoundToInt(TrackAge(since) * 8f);
            int key = 7 + ageStep * 131 + n * 17;
            for (int i = 0; i < n; i++) key = key * 31 + cells[i];
            if (tracks == null || key != tracksKey)
            {
                if (tracks != null) Destroy(tracks);
                tracks = BuildTracks(sim, cells, n, TrackAge(since));
                tracksKey = key;
            }
            tracks.SetActive(true);
        }

        // ---------------------------------------------------------------- #665: living tracks
        /// <summary>#665: a trail's life in view hours (three view days), and a slot for a new trail every quarter of it: at most
        /// <see cref="LiveTrailsMax"/> trails at once, each fading as it ages and replaced by a fresh one.</summary>
        public const float LiveTrailHours = 72f, LiveTrailEvery = LiveTrailHours / 4f;
        public const int LiveTrailsMax = 4;

        /// <summary>#665: the share of slots that leave a trail: every one on winter snow, fewer in the tall summer grass.</summary>
        public static float LiveTrailShare(Season season) => season == Season.Winter ? 1f : season == Season.Summer ? 0.5f : 0.75f;

        /// <summary>#665: which trail slots show at a view time (hours since day 0), oldest first: the slots born in the last
        /// <see cref="LiveTrailHours"/> that the season keeps. Stateless, so a skip or a reload draws the same prints.</summary>
        public static void LiveTrailSlots(double nowHours, uint seed, List<long> into)
        {
            into.Clear();
            long last = (long)System.Math.Floor(nowHours / LiveTrailEvery);
            for (long k = last - LiveTrailsMax + 1; k <= last; k++)
            {
                if (k < 0) continue;
                double born = k * (double)LiveTrailEvery;
                if (nowHours - born >= LiveTrailHours) continue;
                var season = LifeClock.SeasonOf((long)System.Math.Floor(born / 24.0));
                if (RabbitHerd.F(seed, (uint)k, 41) >= LiveTrailShare(season)) continue;
                into.Add(k);
            }
        }

        readonly List<long> liveSlots = new();
        readonly List<RabbitTrackLayout.Print> livePrints = new();
        readonly List<RabbitTrackLayout.Print> tryPrints = new();
        readonly HashSet<long> drawnSlots = new();

        /// <summary>#665: a living trail needs at least this many whole hops on the green.</summary>
        public const int LiveTrailMinHops = 2;
        /// <summary>#665: trails tried per slot (other headings and curves) before it settles for the longest piece on the green.</summary>
        public const int LiveTrailTries = 4;

        /// <summary>#665: of a trail's hops (four prints each, in order), the longest unbroken run whose prints all pass
        /// <paramref name="ok"/>: its first print and its print count (0 when no hop passes).</summary>
        public static void LongestRun(List<RabbitTrackLayout.Print> prints, System.Func<Vector2, bool> ok, out int from, out int count)
        {
            from = 0; count = 0;
            int runFrom = 0, run = 0;
            for (int h = 0; h + 4 <= prints.Count; h += 4)
            {
                bool hop = true;
                for (int i = h; i < h + 4; i++) if (!ok(prints[i].at)) { hop = false; break; }
                if (!hop) { run = 0; continue; }
                if (run == 0) runFrom = h;
                run += 4;
                if (run > count) { count = run; from = runFrom; }
            }
        }

        static Vector2 TrailMid(List<RabbitTrackLayout.Print> prints)
        {
            var m = Vector2.zero;
            foreach (var p in prints) m += p.at;
            return prints.Count > 0 ? m / prints.Count : m;
        }

        /// <summary>#665 (winter showed none, 2026-11-16): the trail at a rabbit's spot into <see cref="livePrints"/>. A whole trail that
        /// lies on the green wins; else other trails are tried, and the longest piece of at least <see cref="LiveTrailMinHops"/> hops on the
        /// green is kept. (It used to drop any trail with one print off the green, so a thin meadow, such as the winter one with
        /// fewer rabbits, almost never showed one.) Stateless: the same slot lays the same prints.</summary>
        bool LayLiveTrail(float x, float z, uint seed, uint salt, float keep)
        {
            System.Func<Vector2, bool> ok = p => Field.IsGreenAt(p.x, p.y);
            livePrints.Clear();
            int bestCount = 0;
            for (int t = 0; t < LiveTrailTries; t++)
            {
                tryPrints.Clear();
                RabbitTrackLayout.Build(x, z, seed, salt ^ (uint)(t * 0x9E3779B9u), keep, tryPrints);
                LongestRun(tryPrints, ok, out int from, out int count);
                if (count == tryPrints.Count && count > 0) { livePrints.Clear(); livePrints.AddRange(tryPrints); return true; }
                if (count > bestCount) { bestCount = count; livePrints.Clear(); livePrints.AddRange(tryPrints.GetRange(from, count)); }
            }
            return bestCount >= LiveTrailMinHops * 4;
        }

        /// <summary>#665 (2026-11-14, "they appear all together"): a trail the view hasn't shown yet is pressed in hop by hop over
        /// <see cref="TrailRevealSeconds"/> real seconds, and new trails wait their turn, <see cref="TrailStaggerSeconds"/> apart, so a skip,
        /// an open or a new slot never pops several whole trails in at once.</summary>
        public const float TrailRevealSeconds = 6f, TrailStaggerSeconds = 4f;
        readonly Dictionary<long, float> trailShownAt = new();
        readonly List<long> trailGone = new();
        float lastTrailStart = float.NegativeInfinity;

        /// <summary>#665: how many of a trail's <paramref name="prints"/> show <paramref name="secondsIn"/> after it began to appear (0 before).</summary>
        public static int TrailPrintsShown(float secondsIn, int prints)
        {
            if (secondsIn < 0f || prints <= 0) return 0;
            return Mathf.Clamp(Mathf.CeilToInt(secondsIn / TrailRevealSeconds * prints), 1, prints);
        }

        /// <summary>#665: when the view starts showing this slot's trail: now, or after the trail before it has had its stagger. Called
        /// oldest slot first while a build lays its trails (<see cref="drawnSlots"/> holds the ones laid so far).</summary>
        float TrailStart(long k, float now)
        {
            bool had = trailShownAt.TryGetValue(k, out float at);
            if (had && at <= now) return at; // begun: it keeps its time
            // wait only behind a trail laid before it in this build that is still appearing (a slot that went, or no longer fits, or
            // one long pressed in, holds nobody back). 2026-11-16: it waited behind any time on record, so a trail queued behind one
            // that then left kept waiting, and after a skip or a jump in the hour (the winter shot) none showed for seconds.
            float behind = float.NegativeInfinity;
            foreach (long o in drawnSlots)
                if (o != k && trailShownAt.TryGetValue(o, out float t) && t + TrailRevealSeconds > now) behind = Mathf.Max(behind, t);
            float fresh = Mathf.Max(now, behind + TrailStaggerSeconds);
            at = had ? Mathf.Min(at, fresh) : fresh; // a queued trail only ever moves up
            trailShownAt[k] = at; lastTrailStart = at;
            return at;
        }

        void DropLiveTracks()
        {
            if (liveTracks != null) Destroy(liveTracks);
            if (liveMesh != null) Destroy(liveMesh);
            liveTracks = null; liveMesh = null; liveKey = long.MinValue; LiveTrails = 0;
            trailShownAt.Clear(); lastTrailStart = float.NegativeInfinity;
        }

        /// <summary>#665: while rabbits live, a few fresh trails where they hop: each slot takes one rabbit (hashed) and lays a short trail
        /// at the spot the field had it when the slot was born, if that is green. Trails fade (lighter, fewer hops) over their life. The mesh is
        /// rebuilt only when the slots, the rabbits or a trail's fade step change.</summary>
        void UpdateLiveTracks(SimCore sim)
        {
            var pv = People;
            if (pv == null || pv.Planner == null || !Field.HasGreen || Field.Alive.Count == 0 || sim.EcoRabbitCount <= 0)
            {
                if (liveTracks != null) liveTracks.SetActive(false);
                LiveTrails = 0;
                return;
            }
            uint seed = (uint)sim.State.eco.seed;
            double nowH = pv.Now.Absolute;
            LiveTrailSlots(nowH, seed, liveSlots);
            float nowT = Time.unscaledTime;
            trailGone.Clear();
            foreach (var kv in trailShownAt) if (!liveSlots.Contains(kv.Key)) trailGone.Add(kv.Key);
            foreach (long g in trailGone) trailShownAt.Remove(g);
            long key = 17 + Field.Alive.Count * 7919L + greenHash;
            foreach (long k in liveSlots)
            {
                int step = Mathf.Clamp((int)((nowH - k * (double)LiveTrailEvery) / LiveTrailHours * 6.0), 0, 5);
                int reveal = trailShownAt.TryGetValue(k, out float st0) ? TrailPrintsShown(nowT - st0, 64) : -1; // the reveal's step, in 64ths; -1 not begun
                key = key * 31 + k * 7 + step + reveal * 1031L;
            }
            if (liveTracks != null && key == liveKey) { liveTracks.SetActive(LiveTrails > 0); return; }
            liveKey = key;
            var mb = new MeshBuilder(box.seed + 78) { jitter = 0f };
            var land = box.land;
            var fresh = new Color(0.44f, 0.35f, 0.22f);
            var worn = new Color(0.52f, 0.43f, 0.29f);
            int drawn = 0;
            drawnSlots.Clear();
            LiveTrailSpots.Clear();
            foreach (long k in liveSlots)
            {
                double born = k * (double)LiveTrailEvery;
                int id = Field.Alive[(int)(RabbitHerd.H(seed, (uint)k, 43) % (uint)Field.Alive.Count)];
                long day = (long)System.Math.Floor(born / 24.0);
                var pose = Field.Sample(id, HuntClock.FieldSeconds(day, (float)(born - day * 24.0)));
                if (!Field.IsGreenAt(pose.x, pose.z)) continue;
                float age = Mathf.Clamp01((float)((nowH - born) / LiveTrailHours));
                float old = Mathf.Round(age * 5f) / 5f;
                if (!LayLiveTrail(pose.x, pose.z, seed, (uint)(k * 2654435761L) ^ (uint)id, 1f - old * 0.8f)) continue;
                drawnSlots.Add(k);
                var col = Color.Lerp(fresh, worn, old);
                int shown = TrailPrintsShown(nowT - TrailStart(k, nowT), livePrints.Count);
                if (shown == 0) continue;
                for (int pi = 0; pi < shown; pi++) { var pr = livePrints[pi]; Print(mb, land, pr.at, pr.hind ? col : Color.Lerp(col, worn, 0.2f), pr.rx, pr.rz, pr.yaw); }
                LiveTrailSpots.Add(TrailMid(livePrints));
                drawn++;
            }
            LiveTrails = drawn;
            trailGone.Clear();
            foreach (var kv in trailShownAt) if (!drawnSlots.Contains(kv.Key)) trailGone.Add(kv.Key);
            foreach (long g in trailGone) trailShownAt.Remove(g);
            if (liveTracks == null)
            {
                liveTracks = new GameObject("RabbitLiveTracks") { hideFlags = HideFlags.DontSave };
                liveTracks.transform.SetParent(Holder(), false);
                liveTracks.AddComponent<MeshFilter>();
                var rend = liveTracks.AddComponent<MeshRenderer>();
                rend.sharedMaterial = box.SolidMaterial;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (liveMesh != null) Destroy(liveMesh);
            liveMesh = mb.ToMesh("RabbitLiveTracks");
            liveMesh.hideFlags = HideFlags.DontSave;
            liveTracks.GetComponent<MeshFilter>().sharedMesh = liveMesh;
            liveTracks.SetActive(drawn > 0);
        }

        GameObject BuildTracks(SimCore sim, IReadOnlyList<int> cells, int n, float age)
        {
            var mb = new MeshBuilder(box.seed + 77) { jitter = 0f };
            var land = box.land;
            // pressed in: a shade darker than the ground, not black blobs (fb7 pass: 0.25/0.18/0.10 still drew near-black pellets)
            var fresh = new Color(0.44f, 0.35f, 0.22f);
            var worn = new Color(0.52f, 0.43f, 0.29f);    // weathered nearly into it
            var list = new List<RabbitTrackLayout.Print>();
            for (int i = 0; i < n; i++)
            {
                int cell = cells[i];
                list.Clear();
                // the later trails are the older ones
                float old = Mathf.Clamp01(age + i * 0.2f);
                RabbitTrackLayout.Build(SiteMap.CXc(cell), SiteMap.CZc(cell), (uint)sim.State.eco.seed, (uint)cell, 1f - old, list);
                var col = Color.Lerp(fresh, worn, old);
                foreach (var p in list) Print(mb, land, p.at, p.hind ? col : Color.Lerp(col, worn, 0.2f), p.rx, p.rz, p.yaw);
            }
            var go = new GameObject("RabbitTracks") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Holder(), false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("RabbitTracks");
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = box.SolidMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>One print: a flat oval pressed into the ground (a hair above it, so it never sinks into the faceted land).</summary>
        static void Print(MeshBuilder mb, Land land, Vector2 at, Color col, float rx, float rz, float yawRad)
        {
            var g = land.OnGround(at.x, at.y);
            mb.M = Matrix4x4.TRS(g + Vector3.up * 0.0025f, Quaternion.Euler(0f, yawRad * Mathf.Rad2Deg, 0f), Vector3.one);
            mb.Ico(Vector3.zero, 1f, new Vector3(rx, 0.0012f, rz), col, 0.04f);
            mb.M = Matrix4x4.identity;
        }

        // ---------------------------------------------------------------- the first rabbit's sign
        void TryStartSign(SimCore sim)
        {
            if (sign != null || !sim.EcoRabbitArrivalPending || Field.Alive.Count == 0 || !Field.HasGreen) return;
            var pv = People;
            if (pv == null || pv.Planner == null) return;
            if (!sim.AckRabbitArrival()) return;
            StartDrop();
        }

        /// <summary>B12.b: the pair (every rabbit shown, at most two) drops where the field has them now; the people's reaction, the
        /// camera's nudge and the line are LifeArrivalView's.</summary>
        void StartDrop()
        {
            int id = Field.Alive[0];
            sign = new Sign { id = id };
            double now = FieldNow;
            foreach (int r in Field.Alive)
            {
                if (sign.ids.Count >= 2) break;
                sign.ids.Add(r);
                sign.at[r] = Field.Sample(r, now);
            }
            // tester 2026-11-08: the pair drops at the spot the Keeper chose (the ghost's cell, the warren), side by side, then hops
            // to where the field has them
            var sim = Sim;
            int home = sim != null ? sim.EcoRabbitWarren : -1;
            if (home >= 0)
                for (int k = 0; k < sign.ids.Count; k++)
                {
                    var q = sign.at[sign.ids[k]];
                    q.x = SiteMap.CXc(home) + (k == 0 ? -DropApart : DropApart);
                    q.z = SiteMap.CZc(home) + (k == 0 ? 0f : DropApart * 0.6f);
                    sign.at[sign.ids[k]] = q;
                }
            var sp = sign.at[id];
            sign.from = new Vector2(sp.x, sp.z);
            SignsPlayed++;
        }

        /// <summary>Where the first rabbit comes in from: just past the meadow's edge, on the side where the grass ends.</summary>
        Vector2 SignStart(float x, float z)
        {
            float best = float.MaxValue; var bestAt = new Vector2(x + 0.5f, z);
            for (int k = 0; k < 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2f; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                for (float r = 0.1f; r <= 0.9f; r += 0.05f)
                {
                    var p = new Vector2(x, z) + d * r;
                    if (Mathf.Abs(p.x) > Land.HX - 0.1f || !Land.InZ(p.y, 0.1f)) break;
                    if (!Field.IsGreenAt(p.x, p.y)) { if (r < best) { best = r; bestAt = new Vector2(x, z) + d * Mathf.Min(0.9f, r + 0.35f); } break; }
                }
            }
            bestAt.x = Mathf.Clamp(bestAt.x, -Land.HX + 0.1f, Land.HX - 0.1f);
            bestAt.y = Land.ClampZ(bestAt.y, 0.1f);
            return bestAt;
        }

        // ---------------------------------------------------------------- the rabbits
        void UpdateRabbits(SimCore sim, float dt)
        {
            if (!Field.HasGreen) { HideRabbitsOnly(); return; }
            Field.Sync(sim.EcoRabbitsShown());
            double t = FieldNow;
            var pv = People;
            var hunts = HookHunts(pv, sim);
            HuntEvents(hunts, pv);
            AimHunts(hunts, pv);
            if (pv != null && pv.Planner != null) pv.StandingNow(whoBuf, px, pz); else { whoBuf.Clear(); px.Clear(); pz.Clear(); }

            foreach (var sc in Scarers) { px.Add(sc.x); pz.Add(sc.y); }

            // leavers
            gone.Clear();
            foreach (var kv in slots) if (!IsAlive(kv.Key) && !Lies(kv.Value, pv)) gone.Add(kv.Key);
            foreach (int id in gone) { Release(slots[id]); slots.Remove(id); }

            foreach (int id in Field.Alive)
            {
                if (!slots.TryGetValue(id, out var s))
                {
                    s = new Slot { id = id, doll = Rent(id) };
                    slots[id] = s;
                }
                s.grow = Mathf.MoveTowards(s.grow, 1f, dt / 0.7f);
                var basePose = Field.Sample(id, t);
                RabbitPose p;
                float roll = 0f;
                // #850: the drop's last hop aims at the pose the field will draw after it (people nearby make it keep its distance: the
                // scare step), and that step keeps running through the drop, so the hand-over is seamless (it jumped 0.25 u to the scared pose)
                if (sign != null && sign.ids.Contains(id)) p = DropPose(id, s.scare.Step(dt, basePose, px, pz, Field, t), out roll);
                else
                {
                    var hunt = hunts != null ? HuntOn(hunts, id, pv.Now.hour) : null;
                    if (hunt != null)
                    {   // #283: the rabbit the hunter stalks does not mind the hunter (nor the kid behind) until the strike
                        FilterOut(hunt);
                        // #362: from the strike on it stands where the plan aimed (the planner waited for it not to hop), grazing
                        double hold = HuntClock.FieldSeconds(hunt.day, hunt.strikeStart);
                        if (LifePlanner.LateAim && hunt.aimed == 2) { basePose.x = hunt.targetX; basePose.z = hunt.targetZ; basePose.act = RabbitAct.Graze; basePose.phase = 0f; basePose.yaw = s.aimYaw; s.aimY = Mathf.MoveTowards(s.aimY, 0f, dt * 0.6f); basePose.y = s.aimY; }
                        else if (t > hold) { basePose = Field.Sample(id, hold); basePose.act = basePose.act == RabbitAct.Hop ? RabbitAct.Graze : basePose.act; basePose.y = 0f; basePose.phase = 0f; }
                        p = LifePlanner.LateAim && hunt.aimed == 2 ? basePose : s.scare.Step(dt, basePose, fpx, fpz, Field, t); // #1078: chosen: it stays where it is drawn until the spear lands
                        // #362: it sits up when the PLAN says so (the hunter freezes at the same moment), not when he happens to be near
                        if (p.act == RabbitAct.Graze && StalkFreeze(hunt, pv.Now.hour)) p.act = RabbitAct.SitUp;
                    }
                    else if (LifePlanner.LateAim && NearStalk(hunts, pv, basePose, s))
                    {   // #1078: the group round the hunted one minds everyone but the hunter and his kid, till the spear leaves the hand
                        p = s.scare.Step(dt, basePose, fpx, fpz, Field, t);
                    }
                    else p = s.scare.Step(dt, basePose, px, pz, Field, t);
                }
                s.yawNow = p.yaw; s.yNow = p.y; s.hopNow = p.act == RabbitAct.Hop || p.act == RabbitAct.Flee;
                // #400: kept off its day with no way back (or people stay there): it makes its home where it stands
                if (s.scare.TakeStranded(out float stX, out float stZ)) Field.Rehome(id, SiteMap.CellAt(stX, stZ), t);
                var d = s.doll;
                d.gameObject.SetActive(true);
                var tr = d.transform;
                tr.localPosition = box.land.OnGround(p.x, p.z) + Vector3.up * p.y;
                var at = new Vector2(p.x, p.z);
                if (s.hasLast && dt > 0f && !(sign != null && sign.ids.Contains(id)) && (p.act == RabbitAct.Hop || p.act == RabbitAct.Flee) && p.y > 0.002f && (at - s.lastAt).sqrMagnitude < 1e-10f) BoundsInPlace++;
                s.lastAt = at; s.hasLast = true;
                d.Roll(roll);
                d.Ground(GroundNormal(p.x, p.z));
                d.Face(p.yaw * Mathf.Rad2Deg, dt, p.act == RabbitAct.Flee);
                d.Show(p.act, p.phase, (float)t, s.grow);
                bool running = s.scare.Running;
                if (running && !s.wasRunning && s.huntBolt && HitFx.Enabled)
                    HitFx.Puff(PuffKind.Grass, box.Root.TransformPoint(tr.localPosition), Vector3.up, 0.8f);   // #362: the first bound
                if (!running) s.huntBolt = s.huntBolt && s.scare.Holding;
                s.wasRunning = running;
            }
            ShowFallen(pv, t, dt);
            if (sign != null)
            {
                sign.t += dt;
                if (!sign.landed && sign.t >= DropSeconds)
                {
                    sign.landed = true;
                    // #850 (feedback: placed rabbits "had to go to a place", teleporting): they live where they landed: their field home
                    // is the landing cell from now on (it was elsewhere in the field, often a unit or more away, and they rushed or jumped there)
                    foreach (int r in sign.ids) if (sign.at.TryGetValue(r, out var home)) Field.Rehome(r, SiteMap.CellAt(home.x, home.z), t);
                    if (HitFx.Enabled) foreach (int r in sign.ids) if (sign.at.TryGetValue(r, out var q)) HitFx.Puff(PuffKind.Grass, box.Root.TransformPoint(box.land.OnGround(q.x, q.z)), Vector3.up, 0.9f, true);
                }
                if (sign.t >= SignSeconds + SecondLandsAfter && sign.hopping.Count == 0 || sign.t >= SignSeconds + MaxLastHop || !slots.ContainsKey(sign.id)) EndSign(pv); // #850: after both have hopped into the field
            }
        }

        // ---------------------------------------------------------------- a knock on the glass startles (#333)
        readonly List<RabbitHerd.Field.Startled> startleBuf = new();

        /// <summary>On screen, a finger this close to a rabbit's doll is ON it (a fraction of the screen's height, about a fingertip).</summary>
        public const float OnRabbitScreen = 0.025f;
        /// <summary>On screen, the rabbits within this of a knock on the glass hear it and run (a fraction of the screen's height).</summary>
        public const float KnockScreenReach = 0.10f;
        readonly List<int> knockIds = new();

        /// <summary>#333 (the user, 2026-11-05): a knock on the GLASS close to rabbits makes the close ones run off; a tap ON a rabbit
        /// does nothing to it (nor does a tap on the land through the open top: GlassVoice only calls this for a knock). "Close" is what
        /// the player sees: the rabbits near the finger on screen. They run away from the land the finger points at. Returns how many.</summary>
        /// <summary>Debug: what a knock at this screen point would reach (the dolls' screen distances), without startling anything.</summary>
        public string DebugKnockReach(Vector2 screenPos)
        {
            var cam = Camera.main;
            if (cam == null) return "no camera";
            var parts = new List<string>();
            foreach (var kv in slots)
            {
                var d = kv.Value.doll;
                if (d == null || !d.gameObject.activeInHierarchy) continue;
                var sp = cam.WorldToScreenPoint(d.transform.position);
                parts.Add($"{kv.Key}:{((Vector2)sp - screenPos).magnitude:0}");
            }
            return $"on {OnRabbitScreen * Screen.height:0} reach {KnockScreenReach * Screen.height:0} [{string.Join(" ", parts)}]";
        }

        public int KnockAtScreen(Vector2 screenPos)
        {
            var cam = Camera.main;
            if (cam == null || box == null) return 0;
            float on = OnRabbitScreen * Screen.height, reach = KnockScreenReach * Screen.height;
            knockIds.Clear();
            foreach (var kv in slots)
            {
                var d = kv.Value.doll;
                if (d == null || !d.gameObject.activeInHierarchy) continue;
                var sp = cam.WorldToScreenPoint(d.transform.position);
                if (sp.z <= 0f) continue;
                float dist = ((Vector2)sp - screenPos).magnitude;
                if (dist <= on) return 0; // the finger is on a rabbit: nothing
                if (dist <= reach) knockIds.Add(kv.Key);
            }
            if (knockIds.Count == 0) return 0;
            float fx, fz;
            var shaping = ShapingView.Instance;
            if (shaping == null || !shaping.GroundPoint(screenPos, out fx, out fz))
            {
                var care = CareView.Instance;
                if (care == null || !care.GlassPointAt(screenPos, out var world)) return 0;
                var local = box.transform.InverseTransformPoint(world);
                fx = local.x; fz = local.z;
            }
            return Scatter(fx, fz, knockIds);
        }

        /// <summary>#333: a knock whose spot on the glass is above (x, z) (box-local ground). The rabbits within
        /// <see cref="RabbitHerd.KnockRadius"/> freeze with their ears up, then bolt to another part of the meadow and settle there
        /// (<see cref="RabbitHerd.Field.Knock"/> picks where). A rabbit the hunter is stalking and the first rabbit during its sign are
        /// left alone.</summary>
        public int KnockAtGround(float x, float z) => Scatter(x, z, null, true);

        int Scatter(float x, float z, List<int> ids) => Scatter(x, z, ids, true);

        int Scatter(float x, float z, List<int> ids, bool knock)
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn || !Field.HasGreen || slots.Count == 0) return 0;
            var pv = People;
            var hunts = pv != null && pv.Planner != null ? pv.Planner.HuntsOn(pv.Now.day) : null;
            float hour = pv != null ? pv.Now.hour : 0f;
            System.Func<int, bool> skip = id => (sign != null && sign.id == id) || (hunts != null && HuntOn(hunts, id, hour) != null);
            int n = ids != null ? Field.StartleThese(ids, x, z, FieldNow, skip, startleBuf) : knock ? Field.Knock(x, z, FieldNow, skip, startleBuf) : Field.Startle(x, z, FieldNow, skip, startleBuf);
            foreach (var st in startleBuf)
            {
                if (!slots.TryGetValue(st.id, out var s) || s.doll == null) continue;
                if (huntScatter) s.huntBolt = true;
                var at = s.doll.transform.localPosition;
                s.scare.Hold(at.x, at.z, x, z, st.until, RabbitHerd.Scare.NoticeSeconds, SiteMap.CXc(st.refuge), SiteMap.CZc(st.refuge));
            }
            return n;
        }

        /// <summary>Debug ("Startle all"): every rabbit freezes and runs to a new place, one after the other.</summary>
        public int DebugStartleAll()
        {
            int total = 0;
            var ids = new List<int>(Field.Alive);
            foreach (int id in ids)
                if (TryGetPosition(id, out var p)) total += Scatter(p.x - 0.05f, p.z, null, false);
            return total;
        }

        /// <summary>Debug ("Spawn rabbits here"): adds n rabbits (sim count) and sets them down around the ground under the middle of the
        /// screen. Returns a status line.</summary>
        public string DebugSpawnHere(int n)
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn) return "living land off";
            sim.DebugAddRabbits(n);
            Field.Sync(sim.EcoRabbitsShown());
            var shaping = ShapingView.Instance;
            float x = 0f, z = 0f;
            if (shaping == null || !shaping.GroundPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out x, out z)) return "no ground under the screen's middle";
            int cell = SiteMap.CellAt(x, z);
            if (!Field.IsGreenAt(x, z)) return "no green under the screen's middle";
            int k = 0;
            for (int i = Field.Alive.Count - 1; i >= 0 && k < n; i--, k++) Field.Rehome(Field.Alive[i], cell, FieldNow);
            return $"{k} rabbits set down here (shown {Field.Alive.Count})";
        }

        // ---------------------------------------------------------------- the hunt (#283)
        /// <summary>The hunter looks like a threat to the stalked rabbit only from the strike on; this near it sits up and looks about.</summary>
        const float StalkAlertRange = 0.8f;
        readonly List<float> fpx = new(), fpz = new();

        /// <summary>Gives the planner this view's field, settles the hunts whose strike is over (a catch takes the rabbit out of the
        /// field and the sim count) and returns the day's hunts (null when there is nothing to hunt with).</summary>
        IReadOnlyList<HuntPlan> HookHunts(PeopleView pv, SimCore sim)
        {
            if (pv == null || pv.Planner == null) return null;
            var pl = pv.Planner;
            if (!ReferenceEquals(pl.Rabbits, Field))
            {
                if (Field.Alive.Count == 0) return null; // a day planned with no rabbits would stay without a hunt
                pl.Rabbits = Field;
            }
            settledBuf.Clear();
            pl.ResolveHunts(pv.Now, settledBuf);
            foreach (var plan in settledBuf)   // #362: a hit rabbit stays where it fell until the hunter lifts it (the sim already counts it gone)
                if (plan.caught && slots.TryGetValue(plan.rabbitId, out var fs)) fs.fallenPlan = plan;
            return pl.HuntsOn(pv.Now.day);
        }

        // ---------------------------------------------------------------- #362: the thrown spear's effect on the rabbits
        readonly List<HuntPlan> settledBuf = new();
        readonly Dictionary<HuntPlan, int> huntFired = new();
        bool huntScatter;

        /// <summary>Is the hunted rabbit sitting up now (the hunter freezes at the same moment)?</summary>
        static bool StalkFreeze(HuntPlan hunt, float hour)
        {
            if (!hunt.TryStep(HuntPhase.Stalk, out var st)) return false;   // #680: by phase, a second try has no walk to the fire
            if (hour < st.start || hour >= st.end) return false;
            return HuntStalk.RabbitUp(LifeClock.RealSecondsBetween(st.start, hour), hunt.freezeA, hunt.freezeB);
        }

        /// <summary>The spear leaves the hand: every other rabbit near the target bolts (at the throw, not before). The spear lands:
        /// on a miss the target freezes and zigzags off; a hit rabbit falls (<see cref="ShowFallen"/>).</summary>
        void HuntEvents(IReadOnlyList<HuntPlan> hunts, PeopleView pv)
        {
            if (hunts == null || pv == null) return;
            if (huntFired.Count > 24) huntFired.Clear();
            for (int i = 0; i < hunts.Count; i++)
            {
                var plan = hunts[i];
                if (!plan.TryStep(HuntPhase.Strike, out var strike)) continue;
                double rel = HuntClock.FieldSeconds(pv.Now.day, pv.Now.hour) - HuntClock.FieldSeconds(plan.day, strike.start);
                if (rel < HuntTiming.ReleaseAt) continue;
                huntFired.TryGetValue(plan, out int fired);
                if ((fired & 1) == 0)
                {
                    huntFired[plan] = fired |= 1;
                    if (rel < HuntTiming.ReleaseAt + 2.5) { huntScatter = true; Scatter(plan.targetX, plan.targetZ, null, true); huntScatter = false; }
                }
                if ((fired & 2) == 0 && rel >= HuntTiming.LandAt && plan.resolved)
                {
                    huntFired[plan] = fired |= 2;
                    if (rel < HuntTiming.LandAt + 2.5 && !plan.caught) ScatterTarget(plan);
                }
            }
        }

        /// <summary>A miss: the target rabbit freezes (ears up, a flinch), then bolts away from the hunter.</summary>
        void ScatterTarget(HuntPlan plan)
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn || !Field.HasGreen || !slots.ContainsKey(plan.rabbitId)) return;
            huntIds.Clear(); huntIds.Add(plan.rabbitId);
            Field.StartleThese(huntIds, plan.lungeX, plan.lungeZ, FieldNow, null, startleBuf);
            foreach (var st in startleBuf)
            {
                if (!slots.TryGetValue(st.id, out var s) || s.doll == null) continue;
                s.huntBolt = true;
                var at = s.doll.transform.localPosition;
                s.scare.Hold(at.x, at.z, plan.lungeX, plan.lungeZ, st.until, RabbitHerd.Scare.NoticeSeconds, SiteMap.CXc(st.refuge), SiteMap.CZc(st.refuge));
            }
        }
        readonly List<int> huntIds = new();

        /// <summary>This slot's rabbit was hit and lies where it fell, until the hunter has lifted it.</summary>
        bool Lies(Slot s, PeopleView pv)
        {
            if (s.fallenPlan == null) return false;
            if (pv != null && (pv.Now.day != s.fallenPlan.day || pv.Now.hour >= s.fallenPlan.takeHour)) { s.fallenPlan = null; return false; }
            return true;
        }

        /// <summary>The hit rabbit: it jumps 0.05 u and falls on its side (roll 90 degrees over 0.25 s), limp, where the spear came down.</summary>
        void ShowFallen(PeopleView pv, double t, float dt)
        {
            foreach (var kv in slots)
            {
                var s = kv.Value;
                if (s.fallenPlan == null || s.doll == null || !Lies(s, pv)) continue;
                var plan = s.fallenPlan;
                double landAt = HuntClock.FieldSeconds(plan.day, plan.TryStep(HuntPhase.Strike, out var strike) ? strike.start : plan.strikeStart) + HuntTiming.LandAt;
                float u = Mathf.Clamp01((float)(t - landAt) / HuntTiming.FallSeconds);
                float e = u * u * (3f - 2f * u);
                var d = s.doll;
                d.gameObject.SetActive(true);
                d.transform.localPosition = box.land.OnGround(plan.targetX, plan.targetZ) + Vector3.up * (0.05f * 4f * u * (1f - u) + 0.018f * e);
                d.Roll(90f * e);
                d.Ground(GroundNormal(plan.targetX, plan.targetZ));
                d.Face(Mathf.Atan2(plan.targetX - plan.lungeX, plan.targetZ - plan.lungeZ) * Mathf.Rad2Deg + 70f, dt);
                d.Show(RabbitAct.Flee, 0.5f, (float)t, s.grow);
            }
        }

        // ---------------------------------------------------------------- #1078: the late choice
        readonly List<LifePlanner.SeenRabbit> seen = new();

        /// <summary>#1078: when a stalk starts, and again at the wind-up, the hunt takes the closest rabbit as drawn (<see cref="LifePlanner.AimHunt"/>).</summary>
        void AimHunts(IReadOnlyList<HuntPlan> hunts, PeopleView pv)
        {
            if (!LifePlanner.LateAim || hunts == null || pv == null) return;
            for (int i = 0; i < hunts.Count; i++)
            {
                var plan = hunts[i];
                if (plan.resolved || plan.gaveUp || plan.day != pv.Now.day || pv.Now.hour < plan.stalkStart || pv.Now.hour >= plan.releaseHour) continue;
                int stage = pv.Now.hour >= plan.strikeStart ? 1 : 0;
                if (plan.aimed > stage) continue;
                seen.Clear();
                foreach (var kv in slots)
                {
                    var s = kv.Value;
                    if (s.doll == null || !s.hasLast || !IsAlive(kv.Key) || s.scare.Running || s.scare.Holding || (sign != null && sign.ids.Contains(kv.Key))) continue;
                    seen.Add(new LifePlanner.SeenRabbit { id = kv.Key, x = s.lastAt.x, z = s.lastAt.y, hopping = s.hopNow });
                }
                if (pv.Planner.AimHunt(plan, stage, seen) && stage == 1 && slots.TryGetValue(plan.rabbitId, out var a)) { a.aimYaw = a.yawNow; a.aimY = a.yNow; }
                return; // the list may have changed (a second try dropped); any other hunt is looked at on the next frame
            }
        }

        /// <summary>#1078: is this rabbit one of the group a hunter is walking or creeping up to? Then <see cref="fpx"/> holds everyone but that
        /// hunter and the kid with him.</summary>
        bool NearStalk(IReadOnlyList<HuntPlan> hunts, PeopleView pv, RabbitPose at, Slot s)
        {
            if (hunts == null || pv == null) return false;
            for (int i = 0; i < hunts.Count; i++)
            {
                var h = hunts[i];
                if (h.resolved || h.gaveUp || h.day != pv.Now.day || pv.Now.hour < h.GuardFrom || pv.Now.hour >= h.releaseHour) continue;
                float dx = at.x - h.targetX, dz = at.z - h.targetZ;
                if (dx * dx + dz * dz > StalkGroup * StalkGroup) continue;
                fpx.Clear(); fpz.Clear();
                for (int k = 0; k < px.Count; k++)
                    if (k >= whoBuf.Count || (whoBuf[k] != h.hunter && (h.kid.IsNone || whoBuf[k] != h.kid))) { fpx.Add(px[k]); fpz.Add(pz[k]); }
                return true;
            }
            return false;
        }
        /// <summary>#1078: rabbits this near the hunted one are its group. [est]</summary>
        const float StalkGroup = 1.2f;

        static HuntPlan HuntOn(IReadOnlyList<HuntPlan> hunts, int id, float hour)
        {
            for (int i = 0; i < hunts.Count; i++)
            {
                var h = hunts[i];
                if (h.rabbitId != id || h.resolved || h.gaveUp || h.steps.Count < 3) continue; // #1078: gave up: it is nobody's rabbit
                if (hour >= h.GuardFrom && hour < h.resolveHour) return h; // from the walk-out on: spooked by a passer-by then, it was gone before the stalk (#680: a second try's rabbit from the first throw's walk-out)
            }
            return null;
        }

        void FilterOut(HuntPlan hunt)
        {
            // #333 review: the hunted rabbit minds nobody (not only the hunter and the kid) until the strike: the hunt is planned on its spot,
            // and since rabbits spread over the whole meadow, a passer-by near it would send it off and leave the hunter striking at grass.
            fpx.Clear(); fpz.Clear();
            for (int i = whoBuf.Count; i < px.Count; i++) { fpx.Add(px[i]); fpz.Add(pz[i]); } // the ghost scarers
        }

        bool NearAnyone(float x, float z, HuntPlan hunt, PeopleView pv, float range)
        {
            for (int i = 0; i < whoBuf.Count && i < px.Count; i++)
            {
                if (whoBuf[i] != hunt.hunter) continue;
                float dx = px[i] - x, dz = pz[i] - z;
                return dx * dx + dz * dz < range * range;
            }
            return false;
        }

        /// <summary>The ground's normal at (x, z), box-local, over a rabbit's length (so a single bump does not tip it).</summary>
        Vector3 GroundNormal(float x, float z)
        {
            const float e = 0.04f;
            var land = box.land;
            float hx = land.OnGround(x + e, z).y - land.OnGround(x - e, z).y;
            float hz = land.OnGround(x, z + e).y - land.OnGround(x, z - e).y;
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        bool IsAlive(int id) { var a = Field.Alive; for (int i = 0; i < a.Count; i++) if (a[i] == id) return true; return false; }

        /// <summary>B12.b, one rabbit of the dropping pair: falls 0.4 u (ease in), lands with a 35 % bounce, shakes off (roll 12 deg,
        /// 8 Hz, dying away), sits up and looks round, then hops from where it landed into the field's pose.</summary>
        RabbitPose DropPose(int id, RabbitPose basePose, out float roll)
        {
            roll = 0f;
            float t = sign.t;
            var p = sign.at.TryGetValue(id, out var landed) ? landed : basePose;
            if (sign.ids.IndexOf(id) == 1) t -= SecondLandsAfter; // the second lands a beat after the first
            p.act = RabbitAct.SitUp; p.phase = 0f; p.y = 0f;
            if (t < DropSeconds)
            {
                float u = Mathf.Clamp01(t / DropSeconds);
                p.y = DropHeight * (1f - u * u); // ease in: falling faster
                p.act = RabbitAct.Hop; p.phase = 0.5f;
                return p;
            }
            t -= DropSeconds;
            if (t < BounceSeconds) { float u = t / BounceSeconds; p.y = Mathf.Sin(Mathf.PI * u) * DropHeight * 0.35f * 0.25f; p.act = RabbitAct.Hop; p.phase = u; return p; }
            t -= BounceSeconds;
            if (t < ShakeSeconds) { roll = 12f * Mathf.Sin(t * 8f * Mathf.PI * 2f) * Mathf.Exp(-t / 0.3f); p.act = RabbitAct.Graze; return p; }
            t -= ShakeSeconds;
            if (t < LookSeconds) { p.yaw += Mathf.Sin(t / LookSeconds * Mathf.PI * 2f) * 0.6f; return p; } // sits up, looks round
            t -= LookSeconds;
            var a = new Vector2(p.x, p.z); var b = new Vector2(basePose.x, basePose.z);
            // #850: the last hop goes at a rabbit's hopping pace (it had a fixed 0.1-0.2 s, so a rabbit landing far from its field spot
            // zipped there at 4 u/s); the drop waits for it (EndSign)
            float hopFor = Mathf.Max(SignSeconds - DropSeconds - BounceSeconds - ShakeSeconds - LookSeconds, (b - a).magnitude / LastHopSpeed);
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, hopFor));
            if (k < 1f) sign.hopping.Add(id); else sign.hopping.Remove(id);
            var q = basePose;
            var at = Vector2.Lerp(a, b, k);
            q.x = at.x; q.z = at.y;
            if ((b - a).sqrMagnitude > 1e-4f) { q.act = RabbitAct.Hop; q.phase = k; q.y = Mathf.Sin(Mathf.PI * k) * RabbitHerd.HopArc; q.yaw = Mathf.Atan2(b.x - a.x, b.y - a.y); }
            return q;
        }

        void EndSign(PeopleView pv)
        {
            if (pv != null && sign != null && !sign.pointer.IsNone) pv.ClearLookAt(sign.pointer);
            sign = null;
        }

        void HideRabbitsOnly()
        {
            foreach (var s in slots.Values) Release(s);
            slots.Clear();
        }

        RabbitDoll Rent(int id)
        {
            int variant = (int)(RabbitHerd.H((uint)Field.Seed, (uint)id, 5) % RabbitDoll.Variants);
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (pool[i] == null) { pool.RemoveAt(i); continue; }
                if (pool[i].Variant != variant) continue;
                var d = pool[i]; pool.RemoveAt(i);
                d.transform.SetParent(Holder(), false);
                return d;
            }
            return RabbitDoll.Create(box, Holder(), variant);
        }

        void Release(Slot s)
        {
            if (s.doll == null) return;
            s.doll.gameObject.SetActive(false);
            pool.Add(s.doll);
        }

        // ---------------------------------------------------------------- tests and the debug panel
        /// <summary>Where a rabbit doll stands now (box-local), false when it isn't shown.</summary>
        public bool TryGetPosition(int id, out Vector3 local)
        {
            local = default;
            if (!slots.TryGetValue(id, out var s) || s.doll == null || !s.doll.gameObject.activeSelf) return false;
            local = s.doll.transform.localPosition; return true;
        }

        /// <summary>Debug: a rabbit's scare state and its scheduled (home) pose.</summary>
        public string DebugScare(int id)
        {
            if (!slots.TryGetValue(id, out var s)) return "none";
            var b = Field.Sample(id, FieldNow);
            return $"{s.scare.Debug} base ({b.x:0.00},{b.z:0.00}) {b.act}";
        }

        /// <summary>The rabbit is on its way somewhere (a run, or hopping back into its day), so it may be crossing bare earth.</summary>
        /// <summary>Startled by a knock (frozen to run, or running), not just shy of a passer-by.</summary>
        public bool IsStartled(int id) => slots.TryGetValue(id, out var s) && (s.scare.Holding || s.scare.Running);

        public bool InTransit(int id) => slots.TryGetValue(id, out var s) && s.scare.InTransit;

        public bool TryGetAct(int id, out bool fleeing)
        {
            fleeing = false;
            if (!slots.TryGetValue(id, out var s)) return false;
            fleeing = s.scare.Fleeing; return true;
        }

        /// <summary>The nearest shown rabbit to a box-local spot, or -1.</summary>
        public int NearestShown(float x, float z)
        {
            int best = -1; float bd = float.MaxValue;
            foreach (var kv in slots)
            {
                if (kv.Value.doll == null || !kv.Value.doll.gameObject.activeSelf) continue;
                var p = kv.Value.doll.transform.localPosition;
                float d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                if (d < bd) { bd = d; best = kv.Key; }
            }
            return best;
        }
    }
}
