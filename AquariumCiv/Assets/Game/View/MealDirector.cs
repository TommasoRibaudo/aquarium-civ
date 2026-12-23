using System;
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #365 B9 Meals and the fire, the game side (the poses and the staging are the pure <see cref="MealBeats"/> and <see cref="MealStage"/>):
    /// <list type="bullet">
    /// <item><b>Bowls</b>: when three or more are seated at the fire to eat, the cook (else a kid, else the lowest key) walks round the ring from the pot
    /// and hands each a bowl (B7's hand over, 1.5 s a person); a seated eater without its bowl yet only waits. A meal anywhere else starts with the bowl.</item>
    /// <item><b>The fire</b>: every 5 to 8 s one of the grown-ups sitting at the fire (not eating) stands, pokes it with a stick, and sits again; the contact
    /// is the doll's <c>hit</c>, so <see cref="PeopleView.WorkHit"/> and HitFx make the sparks (every third poke a bigger burst).</item>
    /// <item><b>The pot</b>: #1101 (B98): the camp's one pot over the fire is MealDirector.Soup.cs (drawn) and CampLife.Soup.cs (run).</item>
    /// </list>
    /// </summary>
    public sealed partial class MealDirector
    {
        /// <summary>A cook at a village's fire (no camp pot) works at this spot beside it.</summary>
        static readonly Vector2 PotOffset = new Vector2(0.10f, -0.09f);
        /// <summary>The cook stands this far from the pot's middle (arm 0.075 u + the paddle reach the stew).</summary>
        public const float CookStandOff = 0.16f;
        /// <summary>Where the steam's own meshes start (they are laid at the pot's rim when drawn).</summary>
        public const float PotTop = 0.12f;

        public bool HasFire { get; private set; }
        /// <summary>#848: a fire burns at the fire place (a new box's camp has none until its first wood or grass). Set by the view before
        /// <see cref="Step"/>; while false, people planned at the fire place don't make it a fire: nobody tends it, sits by it or eats at it.</summary>
        public bool Lit { get; set; } = true;
        public Vector2 Fire { get; private set; }
        /// <summary>The pot's middle now: the camp's, wherever it is.</summary>
        public Vector2 Pot => CampPot ? SoupAt : Fire + PotOffset;
        /// <summary>#1101: gives the bowls out from the camp's pot (CampLife): who is seated and where, now, and when each has theirs. 0: no soup, they
        /// eat what they have (a bowl passed round); 1: done; 2: not yet.</summary>
        public Func<IReadOnlyList<int>, IReadOnlyList<Vector2>, float, Dictionary<int, float>, int> ServeSoup;

        readonly Dictionary<int, float> servedAt = new Dictionary<int, float>();
        readonly HashSet<int> fireEaters = new HashSet<int>();
        readonly List<int> seatedKeys = new List<int>();
        readonly List<Vector2> seatedPos = new List<Vector2>();
        readonly List<int> candidates = new List<int>();
        readonly Dictionary<int, int> stirSeen = new Dictionary<int, int>();
        bool passed, pending;
        float firstSeatedAt = -1f, lastEaterAt = -1f;
        int pokeKey = -1, lastPokeSlot = -1;
        float pokeStart;
        bool pokeBig;
        int fireSeed;
        GameObject potGo;
        Mesh steamMesh;
        readonly Mesh[] bubbleMeshes = new Mesh[StewKindCount];   // #676: one per kind, built the first time it shows
        MeshFilter potFilter;
        readonly MeshFilter[] bubbleFilters = new MeshFilter[3];
        /// <summary>#676: the kind the pot shows now.</summary>
        public StewKind Stew { get; private set; } = StewKind.Thin;
        const int StewKindCount = 4;
        readonly Transform[] bubbles = new Transform[3];
        GameObject steamGo;
        Material steamMat;
        bool steamWinter;

        static readonly HashSet<ActivityKind> Pokers = new HashSet<ActivityKind>
        {
            ActivityKind.SitOut, ActivityKind.Chat, ActivityKind.Listen, ActivityKind.ListenStory, ActivityKind.Sing, ActivityKind.SitTogether,
        };

        /// <summary>Clears everything (a new box, a time jump).</summary>
        public void Reset()
        {
            servedAt.Clear(); fireEaters.Clear(); stirSeen.Clear();
            passed = pending = false; firstSeatedAt = -1f; pokeKey = -1; lastPokeSlot = -1;
            PairStage.Clear();
        }

        /// <summary>Once a frame, before the dolls are driven. <paramref name="dollAt"/>: where a doll stands now (null if not placed).</summary>
        public void Step(IReadOnlyList<PersonActivity> acts, float time, Func<Place, Vector2?> placeAt, Func<PersonRef, LifeStage> stageOf,
                         Func<PersonRef, string> jobOf, Func<int, Vector2?> dollAt)
        {
            fireEaters.Clear(); seatedKeys.Clear(); seatedPos.Clear(); candidates.Clear();
            HasFire = false;
            CookAtFire = VillageScenes.Nobody;
            int eaters = 0, giverKey = -1, kidKey = -1, cookKey = -1;
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                if (a.place.kind != PlaceKind.Fire) continue;
                if (!HasFire && Lit && placeAt(a.place) is Vector2 f) { Fire = f; fireSeed = a.place.buildingId + 365; HasFire = true; }
                int key = a.who.Key;
                bool seated = !a.moving && !a.enRoute;
                if (seated && a.kind == ActivityKind.Cook) CookAtFire = key; // #692 (B30)
                if (a.kind == ActivityKind.Eat)
                {
                    eaters++; fireEaters.Add(key);
                    if (seated && dollAt(key) is Vector2 p) { seatedKeys.Add(key); seatedPos.Add(p); }
                    var st = stageOf(a.who);
                    if (jobOf(a.who) == "cook") cookKey = key;
                    else if (st == LifeStage.Kid && kidKey < 0) kidKey = key;
                }
                else if (seated && Pokers.Contains(a.kind) && stageOf(a.who) is LifeStage.Adult or LifeStage.Elder) candidates.Add(key);
            }
            Eaters = eaters;
            if (!HasFire) { passed = pending = false; return; }
            candidates.Sort();

            // ---- bowls
            if (eaters > 0) lastEaterAt = time;
            if (passed && (eaters == 0 || time - lastEaterAt > 5f)) { passed = false; servedAt.Clear(); firstSeatedAt = -1f; }
            if (!passed)
            {
                if (seatedKeys.Count >= 3)
                {
                    if (firstSeatedAt < 0f) firstSeatedAt = time;
                    pending = true;
                    if (seatedKeys.Count >= eaters * 0.6f || time - firstSeatedAt > 3f)
                    {
                        giverKey = cookKey >= 0 && seatedKeys.Contains(cookKey) ? cookKey : kidKey >= 0 && seatedKeys.Contains(kidKey) ? kidKey : seatedKeys[0];

                        servedAt.Clear();
                        int soup = ServeSoup != null ? ServeSoup(seatedKeys, seatedPos, time, servedAt) : 0;
                        if (soup == 2 && time - firstSeatedAt < 8f) return; // the pot is on its way: they wait for it
                        if (soup == 0)
                        {
                            var takers = new List<int>(seatedKeys); var tpos = new List<Vector2>(seatedPos);
                            int gi = seatedKeys.IndexOf(giverKey);
                            var stand = gi >= 0 ? seatedPos[gi] : Fire + Vector2.right * 0.3f;
                            foreach (var e in MealStage.Pass(fireSeed ^ (int)(time * 10f), time + 0.3f, giverKey, stand, Fire, stand, takers, tpos, servedAt)) PairStage.Add(e);
                        }
                        passed = true; pending = false;
                    }
                }
                else { pending = false; firstSeatedAt = -1f; }
            }

            // ---- the poke
            if (pokeKey >= 0 && (time >= pokeStart + MealBeats.Poke.Duration || !candidates.Contains(pokeKey))) pokeKey = -1;
            if (pokeKey < 0 && candidates.Count > 0 && forcePoke)
            {
                forcePoke = false; pokeKey = candidates[BeatHash.Pick(candidates.Count, fireSeed, (int)time, 3654)]; pokeStart = time; pokeBig = true;
            }
            if (pokeKey < 0 && candidates.Count > 0)
            {
                int n = MealBeats.PokeSlotAt(fireSeed, time, out float start, out bool big);
                if (n != lastPokeSlot && time >= start && time < start + 0.3f)
                {
                    lastPokeSlot = n;
                    pokeKey = candidates[MealBeats.PokerIndex(fireSeed, n, candidates.Count)];
                    pokeStart = start; pokeBig = big;
                }
            }
        }

        // ---- #692: what the camp uses read
        /// <summary>The grown-ups sitting at the fire, not eating (sorted keys): the pokers, the warm hands, the spit's turner.</summary>
        public IReadOnlyList<int> Sitters => candidates;
        /// <summary>How many eat at the fire now (a meal on), and the cook standing at the pot (−1 none).</summary>
        public int Eaters { get; private set; }
        public int CookAtFire { get; private set; } = VillageScenes.Nobody; // #695: no cook (crowd keys are negative)
        /// <summary>The doll is in a poke now (another use leaves them be).</summary>
        public bool PokingNow(int key) => key == pokeKey;

        /// <summary>#692: nobody at the fire this frame, but the camp's fire burns: the pot and the uses still know where it is.</summary>
        public void FireAt(Vector2 at) { if (HasFire || !Lit) return; Fire = at; HasFire = true; fireSeed = 365; }

        bool forcePoke;
        /// <summary>The debug cheat: the next <see cref="Step"/> that finds a grown-up sitting at the fire makes it poke at once (a big one).</summary>
        public string ForcePoke(float time) { forcePoke = true; return HasFire && candidates.Count > 0 ? "poke: " + candidates.Count + " at the fire" : "poke: nobody sits at the fire yet, it will start when someone does"; }

        /// <summary>True while the doll is asked to wait for its bowl (seated at the fire, the bowls not yet round).</summary>
        public bool Waiting(int key, float time)
        {
            if (!fireEaters.Contains(key)) return false;
            if (passed) return servedAt.TryGetValue(key, out float at) && time < at;
            return pending;
        }

        /// <summary>The doll is poking the fire now: seconds into the beat (a breath before it: negative), and whether it is the big one.</summary>
        public bool Poking(int key, float time, out float since, out bool big)
        {
            since = time - pokeStart; big = pokeBig;
            return key == pokeKey && since >= -0.05f && since < MealBeats.Poke.Duration;
        }

        /// <summary>The cook's spot: at the pot, on the side of the ring slot the plan gave.</summary>
        public Vector2 CookSpot(Vector2 slot)
        {
            if (CampPot) return SoupFoot; // #1101: beside the block, waiting for the next stir
            var d = slot - Pot;
            if (d.sqrMagnitude < 1e-6f) d = new Vector2(0f, -1f);
            return Pot + d.normalized * CookStandOff;
        }

        /// <summary>True on the frame a new stir begins for this cook (steam rises); <paramref name="clock"/> is the doll's pose clock.</summary>
        public bool StirBegan(int key, float clock, float pace)
        {
            int idx = MealBeats.StirIndex(clock, pace, out _, out _);
            bool had = stirSeen.TryGetValue(key, out int last);
            stirSeen[key] = idx;
            return had && idx > last;
        }

        // ---------------------------------------------------------------- the user's review of #692 part 1: a swell of steam you can read
        /// <summary>A puff of steam in a face (B30.c), a sniff (B30.d), a ladle's dip (B30.b): the pot's own soft steam swells for
        /// <see cref="BurstSeconds"/>: <see cref="BurstPuffs"/> bigger white wisps rising faster and fading (the HitFx steam puff read as a flat grey disc).</summary>
        public const int BurstPuffs = 7;
        public const float BurstSeconds = 1.8f, BurstPeriod = 1.3f, BurstRise = 0.24f, BurstSizeTo = 0.05f, BurstAlpha = 0.6f;
        float burstAt = -99f, burstScale = 1f;
        GameObject burstGo; Material burstMat; Mesh burstMesh;

        public void SteamBurst(float scale = 1f) { burstAt = Time.time; burstScale = Mathf.Clamp(scale, 0.3f, 1.5f); }
        /// <summary>Tests: a burst is drawn now.</summary>
        public bool BurstShown => burstGo != null && burstGo.activeInHierarchy;

        void DrawBurst()
        {
            float k = (Time.time - burstAt) / BurstSeconds;
            if (k < 0f || k >= 1f) { if (burstGo != null) burstGo.SetActive(false); return; }
            if (burstGo == null)
            {
                var sh = Shader.Find("AquariumCiv/View/FireSmoke");
                if (sh == null) return;
                burstMat = new Material(sh) { name = "Camp_StewSteamBurst", hideFlags = HideFlags.DontSave };
                burstMat.SetFloat("_Rise", BurstRise);
                burstMat.SetFloat("_SizeFrom", SteamSizeFrom * 1.6f);
                burstMat.SetFloat("_SizeTo", BurstSizeTo);
                burstMat.SetFloat("_Drift", SteamDrift * 1.4f);
                burstMat.SetFloat("_NightFade", 0.2f);
                var verts = new List<Vector3>(); var cols = new List<Color>(); var corner = new List<Vector2>(); var data = new List<Vector2>(); var tris = new List<int>();
                var col = MeshBuilder.Linear(new Color(1f, 1f, 0.98f));
                Vector2[] corners = { new(-1f, -1f), new(-1f, 1f), new(1f, 1f), new(1f, -1f) };
                for (int i = 0; i < BurstPuffs; i++)
                {
                    var at = SteamStart(i, BurstPuffs, out float phase);
                    int o = verts.Count;
                    foreach (var c in corners) { verts.Add(at); cols.Add(col); corner.Add(c); data.Add(new Vector2(phase, BurstPeriod)); }
                    tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
                }
                burstMesh = new Mesh { name = "Camp_StewSteamBurst", hideFlags = HideFlags.DontSave };
                burstMesh.SetVertices(verts); burstMesh.SetColors(cols); burstMesh.SetUVs(0, corner); burstMesh.SetUVs(1, data); burstMesh.SetTriangles(tris, 0);
                burstMesh.bounds = new Bounds(new Vector3(0f, PotTop + BurstRise * 0.5f, 0f), new Vector3(0.4f, BurstRise + 0.15f, 0.4f));
                burstGo = new GameObject("Stew steam burst") { hideFlags = HideFlags.DontSave };
                burstGo.transform.SetParent(potGo.transform, false);
                burstGo.AddComponent<MeshFilter>().sharedMesh = burstMesh;
                var r = burstGo.AddComponent<MeshRenderer>();
                r.sharedMaterial = burstMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            // swells in fast, holds, fades out over the last half
            float a = Mathf.Clamp01(k / 0.14f) * (1f - Mathf.Clamp01((k - 0.5f) / 0.5f));
            burstMat.SetFloat("_Alpha", BurstAlpha * burstScale * a);
            burstGo.SetActive(true);
        }

        static GameObject Child(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>B30.e: four bowls stacked, each a little crooked.</summary>
        static Mesh BuildStack()
        {
            var mb = new MeshBuilder(3654);
            for (int i = 0; i < 4; i++)
                mb.Prism(new Vector3(0.002f * (i % 2), i * 0.011f, -0.002f * (i % 3)), 0.018f, 0.034f, 0.013f, 8, Palette.Terracotta, topCol: new Color(0.62f, 0.38f, 0.20f));
            var m = mb.ToMesh("Camp_BowlStack"); m.hideFlags = HideFlags.DontSave; return m;
        }

        /// <summary>#692 (B30.e): the cold, empty pot's inside (a flat dark disc under the rim), and the water before the food goes in (B30.a).</summary>
        /// <summary>#986: the empty pot's look (the cold pot on the village's cooking stand).</summary>
        public static StewLook EmptyStewLook => EmptyLook;
        static readonly StewLook EmptyLook = new StewLook { mid = new Color(0.09f, 0.07f, 0.06f), edge = new Color(0.07f, 0.05f, 0.05f), bubble = Color.black, bits = new Color[0] };
        static readonly StewLook WaterLook = new StewLook { mid = new Color(0.42f, 0.55f, 0.62f), edge = new Color(0.30f, 0.40f, 0.46f), bubble = Color.white, bits = new Color[0] };

        // ---------------------------------------------------------------- #676 (tester): steam that reads as steam
        /// <summary>#676: the soft puffs over the stew (more in winter). Each rises <see cref="SteamRise"/> over <see cref="SteamPeriod"/> s,
        /// widening <see cref="SteamSizeFrom"/> to <see cref="SteamSizeTo"/> and fading from <see cref="SteamAlpha"/> to 0, drifting aside;
        /// their phases are spread, so they never stack in a column. Drawn by the FireSmoke shader (alpha-blended, soft edged, animated on the
        /// GPU) at a light steam colour; it fades only a little at night (the cook works at dusk).</summary>
        public const int SteamPuffs = 4, SteamPuffsWinter = 7;
        public const float SteamPeriod = 2.6f, SteamRise = 0.16f, SteamSizeFrom = 0.007f, SteamSizeTo = 0.03f, SteamAlpha = 0.3f, SteamDrift = 0.035f;

        /// <summary>#676: puff <paramref name="i"/> of <paramref name="n"/>: its start over the stew (pot space, off the middle) and its phase.</summary>
        public static Vector3 SteamStart(int i, int n, out float phase)
        {
            phase = (i + 0.37f * ((i * 7) % 3)) / n;
            float a = i * 2.39996f + 0.4f, r = 0.012f + 0.018f * ((i * 5) % 4) / 3f;   // golden-angle ring: never two on one spot
            return new Vector3(Mathf.Cos(a) * r, PotTop - 0.004f, Mathf.Sin(a) * r);
        }

        void DrawSteam(bool winter)
        {
            if (steamGo != null && steamWinter == winter) { steamGo.SetActive(true); return; }
            if (steamMat == null)
            {
                var sh = Shader.Find("AquariumCiv/View/FireSmoke");
                if (sh == null) return;
                steamMat = new Material(sh) { name = "Camp_StewSteam", hideFlags = HideFlags.DontSave };
                steamMat.SetFloat("_Alpha", SteamAlpha);
                steamMat.SetFloat("_Rise", SteamRise);
                steamMat.SetFloat("_SizeFrom", SteamSizeFrom);
                steamMat.SetFloat("_SizeTo", SteamSizeTo);
                steamMat.SetFloat("_Drift", SteamDrift);
                steamMat.SetFloat("_NightFade", 0.4f);
            }
            steamWinter = winter;
            int n = winter ? SteamPuffsWinter : SteamPuffs;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var corner = new List<Vector2>(); var data = new List<Vector2>(); var tris = new List<int>();
            var col = MeshBuilder.Linear(new Color(0.97f, 0.96f, 0.93f));
            Vector2[] corners = { new(-1f, -1f), new(-1f, 1f), new(1f, 1f), new(1f, -1f) };
            for (int i = 0; i < n; i++)
            {
                var at = SteamStart(i, n, out float phase);
                int o = verts.Count;
                foreach (var k in corners) { verts.Add(at); cols.Add(col); corner.Add(k); data.Add(new Vector2(phase, SteamPeriod)); }
                tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            if (steamMesh != null) UnityEngine.Object.Destroy(steamMesh);
            steamMesh = new Mesh { name = "Camp_StewSteam", hideFlags = HideFlags.DontSave };
            steamMesh.SetVertices(verts); steamMesh.SetColors(cols); steamMesh.SetUVs(0, corner); steamMesh.SetUVs(1, data); steamMesh.SetTriangles(tris, 0);
            steamMesh.bounds = new Bounds(new Vector3(0f, PotTop + SteamRise * 0.5f, 0f), new Vector3(0.3f, SteamRise + 0.1f, 0.3f));
            if (steamGo == null)
            {
                steamGo = new GameObject("Stew steam") { hideFlags = HideFlags.DontSave };
                steamGo.transform.SetParent(potGo.transform, false);
                steamGo.AddComponent<MeshFilter>();
                var r = steamGo.AddComponent<MeshRenderer>();
                r.sharedMaterial = steamMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            steamGo.GetComponent<MeshFilter>().sharedMesh = steamMesh;
            steamGo.SetActive(true);
        }

        /// <summary>#676: the steam puffs drawn now (tests).</summary>
        public int SteamShown => steamGo != null && steamGo.activeInHierarchy && steamMesh != null ? steamMesh.vertexCount / 4 : 0;
        /// <summary>#676: one bubble's life on the stew: it swells, holds a moment, pops, and comes back elsewhere after a rest.</summary>
        public const float BubbleCycle = 1.4f;

        /// <summary>#676: bubble <paramref name="i"/>'s size (0 between pops) and spot on the stew (pot space) at time <paramref name="t"/>.</summary>
        public static float BubbleAt(float t, int i, out Vector3 at)
        {
            float c = t / BubbleCycle + i * 0.37f + i * i * 0.11f;
            int n = Mathf.FloorToInt(c);
            float f = c - n;
            uint h = unchecked((uint)(n * 73856093) ^ (uint)((i + 1) * 19349663));
            h ^= h >> 13; h = unchecked(h * 0x5bd1e995); h ^= h >> 15;
            float a = (h & 0xffff) / 65535f * Mathf.PI * 2f, r = 0.006f + ((h >> 16) & 0xff) / 255f * 0.026f;
            at = new Vector3(Mathf.Cos(a) * r, StewTop, Mathf.Sin(a) * r);
            // swell over 0..0.45, hold to 0.55, a last puff up to 0.6 (the pop), then rest till the next cycle
            return f < 0.45f ? Mathf.SmoothStep(0f, 1f, f / 0.45f) : f < 0.55f ? 1f : f < 0.6f ? 1f + (f - 0.55f) * 6f : 0f;
        }

        public void Destroy()
        {
            DestroySoup();
            for (int i = 0; i < StewKindCount; i++) { if (bubbleMeshes[i] != null) UnityEngine.Object.Destroy(bubbleMeshes[i]); bubbleMeshes[i] = null; }
            if (steamMesh != null) UnityEngine.Object.Destroy(steamMesh);
            if (steamMat != null) UnityEngine.Object.Destroy(steamMat);
            steamMesh = null; steamMat = null; steamGo = null;
        }

        /// <summary>The stew's middle above the pot's foot, where BubbleAt lays the bubbles (MealDirector.Soup moves them to the level).</summary>
        const float StewTop = 0.108f;

        Mesh BubbleMeshFor(StewKind k) => bubbleMeshes[(int)k] != null ? bubbleMeshes[(int)k] : (bubbleMeshes[(int)k] = BuildBubble(LookOf(k)));

        static Mesh BuildBubble(StewLook look)
        {
            var mb = new MeshBuilder(3652);
            mb.Ico(Vector3.zero, 0.008f, new Vector3(1f, 0.7f, 1f), look.bubble, 0.05f);   // #676 (tester): big and light enough to read up close
            var mesh = mb.ToMesh("Camp_StewBubble");
            mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        /// <summary>#676 (playtest: "a light clay pot with a flat orange disc"): the soot-dark pot body (black at the foot, iron-brown up top),
        /// a lip that catches the light, and a domed, uneven brown stew with bits of root, meat and greens. Shared with the left-behind stew pot
        /// (ConsequenceProps), so the two read as the same pot. The body runs from <paramref name="baseY"/> up <paramref name="height"/>.</summary>
        public static void AddStewPot(MeshBuilder mb, float baseY, float rBottom, float rTop, float height, int seed, StewLook look = null, float stewAt = 0.93f)
        {
            look ??= Legacy;
            var rng = new System.Random(seed);
            const int sides = 11;
            float midR = (rBottom + rTop) * 0.5f, h2 = height * 0.5f, top = baseY + height;
            mb.Prism(new Vector3(0f, baseY, 0f), rBottom, midR, h2, sides, PotSoot, capTop: false, capBottom: true, topCol: PotBody, ramp: true);
            mb.Prism(new Vector3(0f, baseY + h2, 0f), midR, rTop, h2, sides, PotBody, capTop: false, topCol: PotUpper, ramp: true);
            // the lip: a short flare and a flat ring on top, lighter where it catches the light
            float lipOut = rTop * 1.1f, lipH = height * 0.09f, inR = rTop * 0.92f, stewEdge = baseY + height * stewAt; // #1101: stewAt, how far up the stew's edge is
            float lowR = stewAt > 0.9f ? inR : Mathf.Lerp(rBottom, rTop, stewAt) * 0.92f;
            mb.Prism(new Vector3(0f, top - lipH * 0.4f, 0f), rTop, lipOut, lipH, sides, PotUpper, capTop: false, topCol: PotLip, ramp: true);
            float lipTop = top + lipH * 0.6f;
            var below = new Vector3(0f, lipTop - 1f, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var up = Vector3.up * lipTop;
                mb.QuadOut(up + d0 * inR, up + d1 * inR, up + d1 * lipOut, up + d0 * lipOut, below, PotLip);
                // the inner wall from the lip down to the stew, facing in
                var low = Vector3.up * stewEdge;
                mb.QuadOut(up + d0 * inR, up + d1 * inR, low + d1 * lowR, low + d0 * lowR, (d0 + d1) * rTop * 4f + up, PotSoot);
            }
            // the stew: a low dome, uneven at the edge, dark broth toward the rim and a richer brown in the middle
            var mid = new Vector3(0f, stewEdge + height * 0.12f, 0f);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                ring[i] = new Vector3(Mathf.Cos(a) * lowR, stewEdge + (float)rng.NextDouble() * height * 0.05f, Mathf.Sin(a) * lowR);
            }
            for (int i = 0; i < sides; i++)
                mb.TriC(mid, ring[(i + 1) % sides], ring[i], look.mid, look.edge, look.edge);
            // bits: root, meat, greens and a pale tuber, half sunk in the broth
            var bits = look.bits;
            for (int i = 0; i < bits.Length; i++)
            {
                float a = i * 2.39996f + 0.3f, r = lowR * (0.2f + 0.6f * (i / (float)bits.Length));
                float br = rTop * (look.bitSize + (float)rng.NextDouble() * 0.06f);
                float y = Mathf.Lerp(mid.y, stewEdge, r / lowR) - br * 0.15f;
                mb.Ico(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), br, new Vector3(1f, 0.6f, 1f), bits[i], 0.25f);
            }
        }

        static readonly Color PotSoot = new Color(0.10f, 0.08f, 0.07f), PotBody = new Color(0.17f, 0.12f, 0.09f),
            PotUpper = new Color(0.25f, 0.18f, 0.13f), PotLip = new Color(0.47f, 0.35f, 0.25f),
            StewMid = new Color(0.50f, 0.27f, 0.12f), StewEdge = new Color(0.33f, 0.17f, 0.08f), StewBubble = new Color(0.80f, 0.62f, 0.42f),
            StewRoot = new Color(0.90f, 0.50f, 0.16f), StewMeat = new Color(0.45f, 0.22f, 0.16f), StewGreen = new Color(0.36f, 0.55f, 0.20f),
            StewTuber = new Color(0.86f, 0.77f, 0.56f);

        /// <summary>#676: how a stew looks: the broth (middle, toward the rim), the lumps that float in it (one colour each, in ring order), their
        /// size (fraction of the rim radius), and the bubbles' colour.</summary>
        public sealed class StewLook
        {
            public Color mid, edge, bubble;
            public Color[] bits;
            public float bitSize = 0.14f;
        }

        static readonly StewLook Legacy = new StewLook { mid = StewMid, edge = StewEdge, bubble = StewBubble, bits = new[] { StewRoot, StewMeat, StewGreen, StewTuber, StewRoot, StewMeat, StewGreen } };

        static readonly StewLook[] Looks =
        {
            // Thin: pale watery broth, two greens
            new StewLook { mid = new Color(0.58f, 0.52f, 0.38f), edge = new Color(0.40f, 0.35f, 0.25f), bubble = new Color(0.82f, 0.78f, 0.66f), bits = new[] { StewGreen, StewTuber } },
            // Berries: a purple-red broth with round dark berries and a few orange roots
            new StewLook { mid = new Color(0.52f, 0.15f, 0.26f), edge = new Color(0.34f, 0.09f, 0.18f), bubble = new Color(0.78f, 0.40f, 0.52f), bitSize = 0.11f,
                bits = new[] { new Color(0.30f, 0.07f, 0.22f), new Color(0.62f, 0.12f, 0.20f), StewRoot, new Color(0.30f, 0.07f, 0.22f), new Color(0.62f, 0.12f, 0.20f), StewTuber, new Color(0.30f, 0.07f, 0.22f), StewRoot } },
            // Fish: a pale golden-grey broth with pinkish-white chunks, silver skin and a sprig of green
            new StewLook { mid = new Color(0.66f, 0.58f, 0.38f), edge = new Color(0.46f, 0.41f, 0.28f), bubble = new Color(0.90f, 0.86f, 0.70f), bitSize = 0.15f,
                bits = new[] { new Color(0.92f, 0.82f, 0.74f), new Color(0.62f, 0.67f, 0.70f), new Color(0.92f, 0.82f, 0.74f), StewGreen, new Color(0.62f, 0.67f, 0.70f), new Color(0.92f, 0.82f, 0.74f), new Color(0.92f, 0.82f, 0.74f), StewTuber } },
            // Rabbit: a deep brown gravy with dark meat chunks, orange roots and a green
            new StewLook { mid = new Color(0.40f, 0.20f, 0.10f), edge = new Color(0.26f, 0.12f, 0.06f), bubble = new Color(0.70f, 0.50f, 0.34f), bitSize = 0.16f,
                bits = new[] { new Color(0.58f, 0.32f, 0.22f), StewRoot, new Color(0.58f, 0.32f, 0.22f), StewGreen, new Color(0.58f, 0.32f, 0.22f), StewRoot, new Color(0.50f, 0.26f, 0.18f) } },
        };

        /// <summary>#676: the look of each stew kind (the camp pot reads it; the EditMode test checks they differ).</summary>
        public static StewLook LookOf(StewKind k) => Looks[(int)k];

    }
}
