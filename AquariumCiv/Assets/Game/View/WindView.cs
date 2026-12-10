using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #202: the mills' sails turn with the wind (<see cref="WindDrift"/>): some spells they stand still, some they drift round, some they go. Only
    /// sails are wind-driven in this box: the watermill's wheel is the stream's, and the festival's bunting is built into the chunks and hangs still.
    /// Each mill's sails are a mesh of their own, one draw call a mill, turned about the hub; <see cref="BoxView"/> leaves them out of its chunks.
    /// #930 (B89): the mill's turning part (the post mill's body, ladder and tail pole; the smock's cap) is a mesh of its own here too, the sails
    /// on it, so a mill faces where it was last turned (<see cref="MillPlan"/>: the miller's push, the cap's crank) and the sails point along it;
    /// each sail has a cloth, set by day and furled at night (the miller's dawn and dusk beats, else the hour); furled sails stand still. The
    /// wind blows from <see cref="WindDrift.SwingAt"/> off each mill's lot (the prevailing wind its builders faced it into). The turn and the cloths
    /// are view state, not saved: a reloaded box's mills face their lots.
    /// Debug: <see cref="DebugNext"/> holds the wind still, gentle or brisk; <see cref="DebugSwing"/> swings it.
    /// </summary>
    /// <remarks><see cref="BoxView"/> adds this itself, so every box that leaves its sails out has one. Runs after it, so sails go up in the frame their chunk does.</remarks>
    [RequireComponent(typeof(BoxView))]
    [DefaultExecutionOrder(100)]
    public class WindView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WindView Instance { get; private set; }

        /// <summary>The debug panel's held wind, negative when it blows by itself.</summary>
        public static float Held = -1f;
        /// <summary>#930 "Wind: swing 40°": degrees added to where the wind blows from.</summary>
        public static float DebugSwing;

        const float SyncSeconds = 0.5f;

        sealed class Mill
        {
            public GameObject go, body; public readonly Transform[] cloth = new Transform[4];
            public float x, z, yaw, baseAngle, grow; public Era era; public int seed; public AquariumCiv.Sim.Settle.HouseSet set;
            public bool Town => era == Era.Town;
        }

        /// <summary>#930: a mill's view state, by its piece's seed (kept over the layout's rebuilds, not saved).</summary>
        sealed class MillState
        {
            public bool init, set, parked, rule;
            public float turn, spinOff, parkedSpin, squash = 1f;
            public MillPlan plan; public float planT0, spin0, w, down, clothBefore;
            public readonly float[] cloth = new float[4];
        }

        BoxView box;
        Transform root;
        PeopleView people;
        readonly List<Mill> mills = new();
        readonly List<PieceData> found = new();
        readonly Dictionary<int, MillState> states = new();
        /// <summary>#924: one sails mesh per era and lean (the C smock's sail frames are white), made once; #930: one cloth per mill kind.</summary>
        readonly Mesh[] sailMeshes = new Mesh[4];
        readonly Mesh[] clothMeshes = new Mesh[2];
        float angle, nextSync;
        int builtAt = -1;

        /// <summary>The wind now (0 still, 1 brisk), how far the sails have gone (degrees), and how many mills have sails (tests, the debug panel).</summary>
        public float Wind { get; private set; }
        public float Angle => angle;
        public int Mills => mills.Count;
        /// <summary>#930: where the wind blows from now, degrees off the prevailing wind (each mill's lot yaw).</summary>
        public float Swing { get; private set; }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            foreach (var m in mills) if (m.body != null && m.body.GetComponent<MeshFilter>() is MeshFilter mf) Destroy(mf.sharedMesh);
            if (root != null) Destroy(root.gameObject);
            root = null;
            mills.Clear();
            states.Clear();
            for (int i = 0; i < sailMeshes.Length; i++) { if (sailMeshes[i] != null) Destroy(sailMeshes[i]); sailMeshes[i] = null; }
            for (int i = 0; i < clothMeshes.Length; i++) { if (clothMeshes[i] != null) Destroy(clothMeshes[i]); clothMeshes[i] = null; }
        }

        float Clock => people != null ? people.PoseClock : Time.unscaledTime;
        float Hour => people != null ? people.Now.hour : 12f;

        void LateUpdate()
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
            int seed = sim != null ? sim.State.seed : 1;
            Wind = Held >= 0f ? Held : WindDrift.At(seed, Time.unscaledTimeAsDouble);
            angle = Mathf.Repeat(angle + WindDrift.Degrees(Wind) * Time.unscaledDeltaTime, 360f);
            if (Time.unscaledTime >= nextSync || builtAt != box.ChunkBuilds)
            {
                nextSync = Time.unscaledTime + SyncSeconds;
                builtAt = box.ChunkBuilds;
                if (people == null) people = PeopleView.Find();
                Sync();
            }
            Swing = (people != null ? WindDrift.SwingAt(seed, people.Now.day, people.Now.hour) : 0f) + DebugSwing;
            foreach (var m in mills)
                if (m.go != null) Pose(m);
        }

        MillState State(int seed)
        {
            if (!states.TryGetValue(seed, out var st)) states[seed] = st = new MillState();
            if (!st.init)
            {
                st.init = true;
                st.set = st.rule = MillGeo.ClothsSet(Hour); st.parked = !st.set; st.parkedSpin = angle;
                for (int i = 0; i < 4; i++) st.cloth[i] = st.set ? 1f : 0f;
            }
            return st;
        }

        /// <summary>#930: where a mill's sails are now (their spin: as <see cref="Angle"/>, held when parked or played).</summary>
        float SpinOf(MillState st) => st.parked ? st.parkedSpin : angle + st.spinOff;

        void Step(MillState st, out float turn, out float spin)
        {
            st.squash = 1f;
            if (st.plan != null)
            {
                float t = Clock - st.planT0;
                var p = st.plan;
                turn = p.TurnAt(t);
                spin = p.SpinAt(t, st.spin0, st.w, st.down);
                st.squash = p.SquashAt(t);
                for (int i = 0; i < 4; i++) st.cloth[i] = p.ClothAt(i, t, st.clothBefore, st.spin0, st.w, st.down);
                if (t > p.End + MillGeo.Ramp || t < -1f) // done (or the clock went back: a reload)
                {
                    st.turn = p.turn1;
                    if (p.cloths.Count > 0) { st.set = p.cloths[p.cloths.Count - 1].set; st.parked = !st.set; }
                    for (int i = 0; i < 4; i++) st.cloth[i] = st.set ? 1f : 0f;
                    if (st.parked) st.parkedSpin = spin; else st.spinOff = spin - angle;
                    st.plan = null;
                }
                return;
            }
            // nobody seen doing it: the cloths by the hour (after the miller's own slots), the sails still while furled. Only when the hour
            // crosses dawn or dusk, so a cheat's set or furl holds until then.
            bool want = MillGeo.ClothsSet(Hour);
            if (want != st.rule)
            {
                st.rule = want;
                if (want == st.set) goto keep;
                float s = SpinOf(st);
                st.set = want; st.parked = !want;
                if (st.parked) st.parkedSpin = s; else st.spinOff = s - angle;
                for (int i = 0; i < 4; i++) st.cloth[i] = want ? 1f : 0f;
            }
            keep:
            turn = st.turn;
            spin = SpinOf(st);
        }

        void Pose(Mill m)
        {
            var st = State(m.seed);
            Step(st, out float turn, out float spin);
            var hub = m.Town ? Pieces.TowerHub : Pieces.WindmillHub;
            m.body.transform.SetLocalPositionAndRotation(box.land.OnGround(m.x, m.z), Quaternion.Euler(0f, m.yaw + turn, 0f));
            m.body.transform.localScale = new Vector3(m.grow, m.grow * st.squash, m.grow);
            m.go.transform.SetLocalPositionAndRotation(hub, Quaternion.Euler(0f, 0f, m.baseAngle - spin));
            float L = m.Town ? Pieces.SmockSailLength : Pieces.PostSailLength, rest = MillGeo.SailRest(m.Town);
            for (int i = 0; i < 4; i++)
            {
                var c = m.cloth[i];
                if (c == null) continue;
                float k = Mathf.Clamp01(st.cloth[i]);
                var r = Quaternion.Euler(0f, 0f, -(rest + 90f * i));
                c.SetLocalPositionAndRotation(r * new Vector3(0f, L * Pieces.SailClothFrom, 0f) + new Vector3(0f, 0f, -Pieces.SailClothOut), r);
                c.localScale = new Vector3(1f, Mathf.Lerp(Pieces.ClothFurledLength, 1f, k), Mathf.Lerp(Pieces.ClothFurledThick, 1f, k));
            }
        }

        /// <summary>The mills in the layout now: they come and go with the box, the years and the time-lapse.</summary>
        void Sync()
        {
            if (box == null || box.layout == null) return;
            found.Clear();
            foreach (var p in box.layout.pieces)
                if (p.kind == PieceKind.Windmill && p.era != Era.Camp) found.Add(p);
            while (mills.Count > found.Count)
            {
                Unmake(mills[mills.Count - 1]);
                mills.RemoveAt(mills.Count - 1);
            }
            for (int i = 0; i < found.Count; i++)
            {
                var p = found[i];
                if (i == mills.Count) mills.Add(new Mill());
                var m = mills[i];
                bool same = m.go != null && m.era == p.era && m.seed == p.seed && m.set == p.houseSet;
                m.x = p.x; m.z = p.z; m.yaw = p.yaw; m.era = p.era; m.seed = p.seed; m.set = p.houseSet;
                m.grow = Mathf.Max(0.02f, p.grow);
                m.baseAngle = p.seed * 37f * 0.13f;
                if (same) { Rematerial(m); continue; }
                Unmake(m);
                Make(m, p);
                Pose(m);
            }
        }

        /// <summary>A box rebuild (BoxView.Clear) destroys its built material and makes a new one: a mill kept over the rebuild (same era,
        /// seed and set) would draw with the dead one, a magenta body (tester 2026-12-10: the village mill after the town turn).</summary>
        void Rematerial(Mill m)
        {
            if (m.body == null) return;
            var built = box.BuiltMaterial; var solid = box.SolidMaterial;
            if (m.body.GetComponent<MeshRenderer>() is MeshRenderer br && br.sharedMaterial != built) br.sharedMaterial = built;
            if (m.go != null && m.go.GetComponent<MeshRenderer>() is MeshRenderer sr && sr.sharedMaterial != solid) sr.sharedMaterial = solid;
            for (int i = 0; i < 4; i++)
                if (m.cloth[i] != null && m.cloth[i].GetComponent<MeshRenderer>() is MeshRenderer cr && cr.sharedMaterial != solid) cr.sharedMaterial = solid;
        }

        void Unmake(Mill m)
        {
            if (m.body != null) { if (m.body.GetComponent<MeshFilter>() is MeshFilter mf) Destroy(mf.sharedMesh); Destroy(m.body); }
            m.body = null; m.go = null;
            for (int i = 0; i < 4; i++) m.cloth[i] = null;
        }

        void Make(Mill m, PieceData p)
        {
            if (root == null)
            {
                root = new GameObject("Sails") { hideFlags = HideFlags.DontSave }.transform;
                root.SetParent(transform, false);
            }
            // #930: the turning part, drawn as BoxView.PieceMesh would (its seed), so the chunk (MillPart.Base) and this make the whole mill
            var mb = new MeshBuilder(p.seed * 7919 + (int)p.era * 31 + box.seed);
            Pieces.MillLook(mb, p, false, Pieces.MillPart.Body);
            mb.FlagBuilt();
            var bodyMesh = mb.ToMesh((m.Town ? "SmockCap" : "PostBody") + p.seed);
            bodyMesh.hideFlags = HideFlags.DontSave;
            m.body = new GameObject(m.Town ? "Mill cap" : "Mill body") { hideFlags = HideFlags.DontSave };
            m.body.transform.SetParent(root, false);
            m.body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            m.body.AddComponent<MeshRenderer>().sharedMaterial = box.BuiltMaterial;
            m.go = new GameObject("Mill sails") { hideFlags = HideFlags.DontSave };
            m.go.transform.SetParent(m.body.transform, false);
            m.go.AddComponent<MeshFilter>().sharedMesh = SailsFor(m.Town, m.set);
            m.go.AddComponent<MeshRenderer>().sharedMaterial = box.SolidMaterial;
            var cloth = ClothFor(m.Town);
            for (int i = 0; i < 4; i++)
            {
                var c = new GameObject("Cloth " + i) { hideFlags = HideFlags.DontSave };
                c.transform.SetParent(m.go.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = cloth;
                c.AddComponent<MeshRenderer>().sharedMaterial = box.SolidMaterial;
                m.cloth[i] = c.transform;
            }
        }

        Mesh SailsFor(bool town, AquariumCiv.Sim.Settle.HouseSet set)
        {
            int i = (town ? 2 : 0) + (set == AquariumCiv.Sim.Settle.HouseSet.C ? 1 : 0);
            if (sailMeshes[i] != null) return sailMeshes[i];
            var mb = new MeshBuilder(7) { jitter = 0f };
            Pieces.MillSails(mb, town, set, false); // #924: about the hub (the origin), at rest; Pose turns it about its local z. #930: the cloths are their own
            var mesh = mb.ToMesh((town ? "SmockSails" : "PostSails") + set);
            mesh.hideFlags = HideFlags.DontSave;
            return sailMeshes[i] = mesh;
        }

        Mesh ClothFor(bool town)
        {
            int i = town ? 1 : 0;
            if (clothMeshes[i] != null) return clothMeshes[i];
            var mb = new MeshBuilder(7) { jitter = 0f };
            Pieces.MillCloth(mb, town);
            var mesh = mb.ToMesh(town ? "SmockCloth" : "PostCloth");
            mesh.hideFlags = HideFlags.DontSave;
            return clothMeshes[i] = mesh;
        }

        // ---------------- #930: the mills' uses (CampLife.Mill) ----------------
        /// <summary>A mill's state now, by its piece's seed: its body's turn off its lot, how far the wind is off its facing (signed, degrees),
        /// whether its cloths are set, whether a plan is playing on it. False: no such mill drawn.</summary>
        public bool MillNow(int pieceSeed, out float turn, out float off, out bool clothsSet, out bool playing)
        {
            turn = off = 0f; clothsSet = true; playing = false;
            if (Find(pieceSeed) == null) return false;
            var st = State(pieceSeed);
            turn = st.plan != null ? st.plan.turn1 : st.turn;
            off = Mathf.DeltaAngle(turn, Swing);
            clothsSet = st.plan != null && st.plan.cloths.Count > 0 ? st.plan.cloths[st.plan.cloths.Count - 1].set : st.set;
            playing = st.plan != null;
            return true;
        }

        Mill Find(int pieceSeed) { foreach (var m in mills) if (m.seed == pieceSeed && m.go != null) return m; return null; }

        /// <summary>Plays a mill's part of a scene from <paramref name="t0"/> (the scene's start on PeopleView's pose clock): the sails from where
        /// they are, at the wind's pace now.</summary>
        public void Play(int pieceSeed, MillPlan plan, float t0)
        {
            var mill = Find(pieceSeed);
            if (mill == null || plan == null) return;
            var st = State(pieceSeed);
            if (st.plan != null) { st.planT0 -= 1e4f; Step(st, out _, out _); } // the one playing ends where it would
            float spinNow = SpinOf(st);
            plan.parkedBefore = st.parked;
            st.plan = plan; st.planT0 = t0;
            st.w = WindDrift.Degrees(Wind);
            st.down = MillGeo.DownPhase(mill.baseAngle, mill.Town);
            st.spin0 = spinNow - (plan.parkedBefore ? 0f : st.w * Mathf.Max(0f, Clock - t0)); // as if it had turned at this pace since the start
            st.clothBefore = st.set ? 1f : 0f;
        }

        /// <summary>The sails' pace (degrees a second) at a mill: 0 when furled for the night.</summary>
        public float SailPace(int pieceSeed) => states.TryGetValue(pieceSeed, out var st) && st.parked && st.plan == null ? 0f : WindDrift.Degrees(Wind);

        /// <summary>Tests: the turning part's object of the <paramref name="i"/>-th mill and a sail's cloth (null: none).</summary>
        public Transform BodyOf(int i) => i < mills.Count && mills[i].body != null ? mills[i].body.transform : null;
        public Transform ClothOf(int i, int sail) => i < mills.Count ? mills[i].cloth[sail] : null;

        // ---------------- debug ----------------
        public static string Status() => Instance == null ? "wind: off" : $"wind: {Instance.Wind:0.00}{(Held >= 0f ? " (held)" : "")}, from {Instance.Swing:0} deg{(DebugSwing != 0f ? $" (swung {DebugSwing:0})" : "")}, {Instance.Mills} mills, sails {WindDrift.Degrees(Instance.Wind):0} deg/s";

        /// <summary>Debug: round the winds: by itself, still, gentle, brisk.</summary>
        public static string DebugNext()
        {
            Held = Held < 0f ? 0f : Held < WindDrift.Gentle ? WindDrift.Gentle : Held < WindDrift.Brisk ? WindDrift.Brisk : -1f;
            return Status();
        }
    }
}
