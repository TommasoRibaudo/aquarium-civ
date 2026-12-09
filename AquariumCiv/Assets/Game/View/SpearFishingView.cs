using AquariumCiv.Game;
using System.Collections.Generic;
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #429 B16.b Spearing (camp): the view side of <see cref="SpearBeats"/>. Listens to <see cref="PeopleView.Spearing"/> (one call a frame per spearer
    /// standing knee-deep: the block's seconds, the seconds left, where the strike lands on the water) and plays each strike's world:
    /// <list type="bullet">
    /// <item>the shadows drift close: <see cref="SpearBeats.LureLead"/> s before a strike the nearest fish shadow comes to the spot under the spear
    /// (<see cref="FishView.ToHook"/>), so the strike has a cause you can see; a spearer standing still in the water does not scare them
    /// (<see cref="Wading"/>, FishView skips them);</item>
    /// <item>the strike's splash is HitFx's (the pose's Contact at the strike point: droplets and rings, and the fish within 0.3 u dart from it);</item>
    /// <item>a hit: a fish on the spear, wriggling (<see cref="SpearBeats.FishOnSpear"/>), held up high; it is taken from the pond's stock
    /// (<see cref="FishingView.TakeFromPond"/>, never below the floor) and goes into the fish basket the carry takes to the rack
    /// (<c>LifePlanner.FishCaught</c>, the camp's chain);</item>
    /// <item>a miss: a splash of droplets up into the spearer's face.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(7)]
    public sealed class SpearFishingView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static SpearFishingView Instance { get; private set; }

        sealed class Spearer
        {
            public bool init; public float lastS, seen, left, rate = 1f;
            public Transform fish;
        }

        PeopleView people;
        float findT, clock;
        readonly Dictionary<int, Spearer> spearers = new();
        readonly Dictionary<int, float> shift = new();
        readonly HashSet<int> wantStrike = new();
        readonly List<int> gone = new();
        Mesh fishMesh;
        Transform holder;
        BoxView box;

        // for tests and the debug panel
        public int StrikesSeen { get; private set; }
        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Lured { get; private set; }
        /// <summary>Hits that took a fish from the pond's stock, and hits that went into the camp's fish basket.</summary>
        public int StockTaken { get; private set; }
        public int FishKept { get; private set; }
        public int SpearersShown { get { int n = 0; foreach (var f in spearers.Values) if (clock - f.seen < 0.25f) n++; return n; } }
        /// <summary>Is a fish up on someone's spear now (tests)?</summary>
        public bool FishUp { get { foreach (var f in spearers.Values) if (f.fish != null && f.fish.gameObject.activeSelf) return true; return false; } }

        /// <summary>Is this person spearing knee-deep now (FishView: a still spearer does not scare the fish)?</summary>
        public static bool Wading(int key) => Instance != null && Instance.spearers.TryGetValue(key, out var f) && Instance.clock - f.seen < 0.3f;

        /// <summary>The cheat's shift of a spearer's block seconds (PeopleView adds it to the block's own seconds).</summary>
        public static float ShiftOf(int key) => Instance != null && Instance.shift.TryGetValue(key, out var s) ? s : 0f;

        /// <summary>The bite rate this spearer's block started with, else the sim's now.</summary>
        public static float RateOf(int key)
            => Instance != null && Instance.spearers.TryGetValue(key, out var f) && f.init && Instance.clock - f.seen < FishingView.LatchGap ? f.rate : FishingView.CurrentRate();

        /// <summary>Where a spearer stands: from the bank stand (0.06 u back from the edge, facing the water) <see cref="SpearBeats.WadeIn"/> out into
        /// the shallows, still facing the same way (<paramref name="newFace"/>: well out over the water; the bank stand's face point is only 0.04 u
        /// past the edge, behind a spearer who waded in).</summary>
        public static Vector2 WadeStand(Vector2 stand, Vector2 face, float scale, out Vector2 newFace)
        {
            var dir = face - stand;
            newFace = face;
            if (dir.sqrMagnitude < 1e-8f) return stand;
            dir.Normalize();
            var at = stand + dir * (SpearBeats.WadeIn * scale);
            newFace = at + dir * 0.5f;
            return at;
        }

        public static SpearFishingView Ensure()
        {
            if (Instance != null) return Instance;
            var b = FindAnyObjectByType<BoxView>();
            return b != null ? (b.GetComponent<SpearFishingView>() ?? b.gameObject.AddComponent<SpearFishingView>()) : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (AutoCreate && Instance == null && FindAnyObjectByType<GameClock>() != null) Ensure();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
        }

        void OnDisable()
        {
            if (Instance != this) return;
            Instance = null;
            if (people != null) people.Spearing -= OnSpearer;
            people = null;
            foreach (var f in spearers.Values) if (f.fish != null) Destroy(f.fish.gameObject);
            spearers.Clear(); shift.Clear(); wantStrike.Clear();
            if (fishMesh != null) Destroy(fishMesh);
            if (holder != null) Destroy(holder.gameObject);
            holder = null; fishMesh = null;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            clock += dt;
            findT -= dt;
            if (findT <= 0f)
            {
                findT = 0.5f;
                var pv = PeopleView.Find();
                if (pv != people)
                {
                    if (people != null) people.Spearing -= OnSpearer;
                    people = pv;
                    if (people != null) people.Spearing += OnSpearer;
                }
            }
            gone.Clear();
            foreach (var kv in spearers)
            {
                var st = kv.Value;
                bool here = clock - st.seen < 0.25f;
                if (!here && st.fish != null && st.fish.gameObject.activeSelf) st.fish.gameObject.SetActive(false);
                if (clock - st.seen > 2f) gone.Add(kv.Key);
            }
            foreach (int k in gone)
            {
                if (spearers[k].fish != null) Destroy(spearers[k].fish.gameObject);
                spearers.Remove(k);
            }
        }

        // ---------------------------------------------------------------- the spearer's frame
        void OnSpearer(PersonRef who, PegDollView v, float s, float left, Vector3 point)
        {
            if (v == null) return;
            int key = who.Key;
            if (!spearers.TryGetValue(key, out var st)) spearers[key] = st = new Spearer();
            bool newBlock = !st.init || s < st.lastS - 0.25f || clock - st.seen > FishingView.LatchGap; // #888 (#880): a hitch keeps the block's rate
            bool fresh = newBlock || clock - st.seen > 0.5f;
            if (fresh && s < st.lastS - 0.25f) shift.Remove(key);
            if (newBlock) st.rate = FishingView.CurrentRate(); // the strikes of this block hit at the rate it started with
            st.seen = clock; st.left = left;
            if (wantStrike.Remove(key) && left > SpearBeats.HitBeat.Duration + FishBeats.EndSeconds + 2f)
            {   // "Spear a fish now": the next strike (a hit, if the pond allows one) comes after a short still wait with the shadow drawn close
                int k = SpearBeats.NextStrike(key, s, true, st.rate);
                if (k < 0) k = SpearBeats.NextStrike(key, s, false, st.rate);
                float delta = SpearBeats.StrikeAt(key, k) - (SpearBeats.LureLead + 0.4f) - s;
                shift[key] = (shift.TryGetValue(key, out var old) ? old : 0f) + delta;
                s += delta;
                fresh = true;
            }
            float from = fresh ? s : st.lastS;
            st.init = true;
            st.lastS = s;
            if (!fresh && s - from <= 1f)
            {
                int cur = SpearBeats.StrikeIndexAt(key, s + SpearBeats.LureLead);
                for (int k = Mathf.Max(0, cur - 1); k <= cur; k++) StrikeEvents(key, k, from, s, left, st, v, point);
            }
            ShowFish(st, v, s, left, key);
        }

        void StrikeEvents(int key, int k, float from, float to, float left, Spearer st, PegDollView v, Vector3 point)
        {
            float b = SpearBeats.StrikeAt(key, k);
            if (from < b - SpearBeats.LureLead && b - SpearBeats.LureLead <= to && !SpearBeats.Ending(left))
            {   // the shadows drift close: the nearest comes under the spear and stays till the strike
                var fv = FishView.Instance;
                if (fv != null && fv.ToHook(point, SpearBeats.LureLead - FishSchool.HookSeconds + SpearBeats.ContactAt)) Lured++;
            }
            float c = b + SpearBeats.ContactAt;
            if (!(from < c && c <= to) || SpearBeats.Ending(left)) return;
            StrikesSeen++;
            if (SpearBeats.Hit(key, k, st.rate))
            {
                Hits++;
                if (FishingView.TakeFromPond()) StockTaken++;
                if (people != null && people.Planner != null && people.Planner.FishCaught(key)) FishKept++;
            }
            else
            {   // the miss: a splash up into the spearer's face
                Misses++;
                if (!HitFx.Enabled) return;
                var face = v.transform.position + Vector3.up * (0.17f * v.transform.lossyScale.y);
                var o = PuffOptions.Default;
                o.groundY = point.y; o.hasAim = true; o.aim = face;
                HitFx.Puff(PuffKind.Droplets, point + Vector3.up * 0.01f, (face - point).normalized, 0.8f, o);
            }
        }

        /// <summary>The speared fish on the spear's point, across it, wriggling, while it is held up.</summary>
        void ShowFish(Spearer st, PegDollView v, float s, float left, int key)
        {
            bool up = SpearBeats.FishOnSpear(key, s, left, st.rate, out float wobble) && v.prop != null && v.prop.gameObject.activeInHierarchy;
            if (!up) { if (st.fish != null && st.fish.gameObject.activeSelf) st.fish.gameObject.SetActive(false); return; }
            if (st.fish == null) st.fish = NewFish();
            var p = v.prop;
            st.fish.SetPositionAndRotation(p.TransformPoint(new Vector3(0f, 0.155f, 0f)), p.rotation * Quaternion.Euler(wobble, 0f, 0f));
            st.fish.localScale = Vector3.one * (people != null ? people.DollZoom : 1f);
            if (!st.fish.gameObject.activeSelf) st.fish.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- the pieces
        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("SpearFishingPieces").transform;
                holder.SetParent(transform, false);
            }
            var ls = transform.lossyScale;
            holder.localScale = new Vector3(ls.x != 0f ? 1f / ls.x : 1f, ls.y != 0f ? 1f / ls.y : 1f, ls.z != 0f ? 1f / ls.z : 1f);
            return holder;
        }

        Transform NewFish()
        {
            var go = new GameObject("SpearedFish");
            go.transform.SetParent(Holder(), false);
            go.AddComponent<MeshFilter>().sharedMesh = FishMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = box != null ? box.SolidMaterial : null;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>A small silver-blue fish, 0.06 u long along local z (as the line's caught fish).</summary>
        Mesh FishMesh()
        {
            if (fishMesh == null)
            {
                var body = Color.Lerp(Palette.Water, Palette.Plaster, 0.5f);
                var mb = new MeshBuilder(429) { jitter = 0f };
                mb.Ico(Vector3.zero, 0.016f, new Vector3(0.5f, 0.75f, 1.85f), body, 0.04f);
                mb.Ico(new Vector3(0f, 0f, -0.032f), 0.011f, new Vector3(0.18f, 1.0f, 0.7f), Palette.Water, 0.02f);
                fishMesh = mb.ToMesh("SpearedFish");
                fishMesh.hideFlags = HideFlags.DontSave;
            }
            return fishMesh;
        }

        // ---------------------------------------------------------------- debug (SliceDebugPanel's #429 block)
        /// <summary>"Spear a fish now": a spearer in the shallows strikes (a hit, if the pond allows one) after a short still wait; with nobody
        /// spearing, one grown-up wades in with a spear for an hour.</summary>
        public static string DebugSpearNow()
        {
            var sv = Ensure();
            var pv = PeopleView.Find();
            if (sv == null || pv == null || pv.Planner == null) return "no people";
            string floor = FishingView.CurrentRate() <= 0f ? " (the fish are at their floor: it will miss)" : "";
            int n = 0;
            foreach (var kv in sv.spearers)
                if (sv.clock - kv.Value.seen < 0.3f && kv.Value.left > SpearBeats.HitBeat.Duration + FishBeats.EndSeconds + 2f) { sv.wantStrike.Add(kv.Key); n++; }
            if (n > 0) return $"{n} spearing: a strike in 2 s{floor}";
            if (pv.Planner.DebugSpearNow(pv.Now) < 0) return "no spearing: " + (string.IsNullOrEmpty(pv.Planner.DebugSpearWhy) ? "a camp on a living land with fish placed and water, and a grown-up free" : pv.Planner.DebugSpearWhy);
            foreach (int k in pv.Planner.DebugFisherKeys) sv.wantStrike.Add(k);
            return $"someone wades in with a spear: a strike on arrival{floor}";
        }
    }
}
