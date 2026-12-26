using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The camp begins (#284 phase 2; keepers-hands §2 beat 2 to 3): a frame of poles stands by the fire with the hides stretched on it
    /// (one per hide drying, they pile up); when the sim raises a tent from hides (<see cref="SimCore.TentRaised"/>) the builders walk to the
    /// frame, take poles and hides, carry them to the lot and raise it, and the tent grows with <see cref="LifePlanner.TentRaised"/>. The first
    /// tent of a living land (<see cref="SimCore.CampBegan"/>) is the small moment: a short camera lean to the lot, and a builder says a line
    /// when the last pole is up (the chronicle card already fired with the gate).
    /// </summary>
    [DefaultExecutionOrder(6)]
    public class CampView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static CampView Instance { get; private set; }

        /// <summary>The line the builder says when the first tent stands (era words: the hides and poles of the camp).</summary>
        public static readonly string[] FirstLines =
        {
            "We finally have a roof of our own.",
            "Look, we made a tent from the rabbit hides.",
        };

        /// <summary>A raising that cannot start (nobody free, no lot) is given up on after this many real seconds: the tent just stands.</summary>
        public const float GiveUpSeconds = 8f;
        /// <summary>The tent grows in steps of this much (each step refreshes the box once; the rising tent is a live piece, #632,
        /// so a step rescales it and rebuilds no chunk).</summary>
        public const float GrowStep = 0.1f;

        BoxView box;
        PeopleView people;
        SimCore boundSim;
        Transform holder, rootSeen;
        GameObject frame;
        int frameKey;

        sealed class Pending { public int id; public bool first, placed; public float waited; }
        readonly List<Pending> pending = new();
        readonly Dictionary<int, TentPlan> active = new();
        readonly Dictionary<int, int> shownStep = new();
        readonly HashSet<int> lineSaid = new();
        readonly List<int> doneBuf = new();
        readonly List<(float x, float z)> points = new();
        double lastAbs = double.NaN;

        /// <summary>A view-clock step bigger than this in one frame (hours) is a jump (a day catching up at midnight after a season
        /// step, a debug hour, a return to the box), not time passing: raisings under way are moved with it (#294).</summary>
        public const double JumpHours = 1.5;
        /// <summary>Raisings carried over a view-clock jump (tests, debug).</summary>
        public int Carried { get; private set; }

        /// <summary>Hides drawn on the frame now, raisings under way, moments played and the last line said (tests, debug).</summary>
        public int HidesShown { get; private set; }
        public bool FrameShown => frame != null && frame.activeSelf;
        public int RaisingsActive => active.Count;
        /// <summary>Tests: the buildings whose tent is rising now.</summary>
        public IEnumerable<int> ActiveRaisingIds => active.Keys;
        public int RaisingsStarted { get; private set; }
        public int MomentsPlayed { get; private set; }
        public int Leans { get; private set; }
        public string LastLine { get; private set; }
        public int GaveUp { get; private set; }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;
        PeopleView People => people != null ? people : people = PeopleView.Find();

        public static CampView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<CampView>();
            return v != null ? v : b.gameObject.AddComponent<CampView>();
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
            SimLayout.BuildingGrow = GrowOf;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (SimLayout.BuildingGrow == (System.Func<int, float>)GrowOf) SimLayout.BuildingGrow = null;
            Bind(null);
            if (holder != null) Destroy(holder.gameObject);
            holder = null; frame = null; pending.Clear(); active.Clear(); shownStep.Clear(); lastAbs = double.NaN;
        }

        void Bind(SimCore sim)
        {
            if (sim == boundSim) return;
            if (boundSim != null) { boundSim.TentRaised -= OnTent; boundSim.CampBegan -= OnCamp; }
            boundSim = sim;
            pending.Clear(); active.Clear(); shownStep.Clear(); lineSaid.Clear(); foundersHeld = false; firstTentId = -1;
            if (sim == null) return;
            sim.TentRaised += OnTent;
            sim.CampBegan += OnCamp;
        }

        void OnTent(Building b, bool first)
        {
            if (b == null) return;
            // Hidden from the moment it is built until its planned raising starts (the layout asks GrowOf).
            pending.Add(new Pending { id = b.id, first = first });
            if (first) firstTentId = b.id;
        }

        /// <summary>clipfix5 (Tester1Fix Camp_GateAtNight): the camp's first tent (the moment, with its line). The founders' hold (#656) takes
        /// every hut out of the queue and puts them back on the set-down; the first tent is a hut, and it came back as an ordinary raising, so its
        /// line was never said. Kept here, it goes back in as the first.</summary>
        int firstTentId = -1;

        void OnCamp(Building b) { MomentsPlayed++; }

        /// <summary>#656 (2026-11-14, "they should build them after dropping the inventory"): on a new start the founders' tents stand
        /// only once the basket and the bundle are set down; then they are raised, one after another, the usual way (poles and hides
        /// carried from the frame).</summary>
        bool foundersHeld;
        /// <summary>Times the founders' tents were released to go up after a set-down (tests, debug).</summary>
        public int FounderRaisings { get; private set; }

        static bool FoundersWait(SimCore sim) => sim != null && sim.NewStartOn && !sim.StockSetDown;

        static bool IsHut(SimCore sim, int buildingId)
        {
            foreach (var b in sim.State.buildings) if (b.id == buildingId) return b.type == BuildingType.Hut;
            return false;
        }

        /// <summary>How much of a building stands: 1, unless its tent is waiting to be raised or is being raised.</summary>
        float GrowOf(int buildingId)
        {
            if (FoundersWait(boundSim) && IsHut(boundSim, buildingId)) return 0.02f; // #656: not before the set-down
            foreach (var p in pending) if (p.id == buildingId) return 0.02f;
            if (active.TryGetValue(buildingId, out var plan) && People != null && People.Planner != null)
                return Quantize(People.Planner.TentRaised(buildingId, People.Now));
            return 1f;
        }

        static float Quantize(float g) => g >= 0.999f ? 1f : Mathf.Floor(g / GrowStep) * GrowStep;

        void Update()
        {
            var sim = Sim;
            Bind(sim != null && sim.EcologyOn ? sim : null);
            var pv = People;
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || pv == null || pv.Planner == null) { HideFrame(); return; }
            if (rootSeen != box.Root) { holder = null; frame = null; frameKey = 0; rootSeen = box.Root; }
            var planner = pv.Planner;
            var now = pv.Now;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool refresh = false;

            // #294: the view clock can jump (the day catches up with the sim's month at midnight after a season step; a debug
            // hour; a return at night). A raising planned before the jump would read as long over (or not begun) and the tent
            // would just stand: it is carried over instead, so it plays from where it was, whatever the hour.
            double clockStep = double.IsNaN(lastAbs) ? 0.0 : now.Absolute - lastAbs;
            lastAbs = now.Absolute;
            if (active.Count > 0 && (clockStep > JumpHours || clockStep < -0.01))
            {
                foreach (var plan in active.Values) Shift(plan, clockStep);
                Carried++;
            }

            // #656: the founders' tents wait for the set-down, then go up one by one
            if (FoundersWait(sim))
            {
                if (!foundersHeld)
                {
                    foundersHeld = true; refresh = true;
                    // an arrival replayed (cheat, walkthrough): any raising of the founders' tents starts over after the set-down
                    foreach (var b in sim.State.buildings)
                    {
                        if (b.type != BuildingType.Hut) continue;
                        active.Remove(b.id); shownStep.Remove(b.id); planner.ForgetTent(b.id);
                        pending.RemoveAll(q => q.id == b.id);
                    }
                }
            }
            else if (foundersHeld)
            {
                foundersHeld = false;
                foreach (var b in sim.State.buildings)
                {
                    if (b.type != BuildingType.Hut || active.ContainsKey(b.id)) continue;
                    bool queued = false;
                    foreach (var q in pending) if (q.id == b.id) { queued = true; break; }
                    if (!queued) pending.Add(new Pending { id = b.id, first = b.id == firstTentId && !lineSaid.Contains(b.id) });
                }
                FounderRaisings++; // a release after a set-down (a tent still going up from before simply carries on)
                refresh = true;
            }

            // raisings waiting for their lot (one at a time: a second waits for the first to stand)
            bool firstUnderWay = false;
            foreach (var a in active.Values) if (a.first) { firstUnderWay = true; break; }
            for (int i = 0; i < pending.Count; i++)
            {
                var p = pending[i];
                if (!p.placed) { p.placed = true; sim.Settlement?.PlacePending(); } // the lot comes now, not at the month's end (as the shaping show does)
                // one tent at a time, but the camp's first tent (the moment, with its line) never waits behind another raising (clipfix4: the
                // founders' tent going up after the set-down held it, and the moment's line was never said): it goes up beside it, with other
                // builders (LifePlanner.ChooseBuilders takes nobody already raising a tent)
                if (active.Count > 0 && !(p.first && !firstUnderWay)) continue;
                if (planner.BeginTentRaising(p.id, now, p.first, out var plan))
                {
                    pending.RemoveAt(i--);
                    active[p.id] = plan; shownStep[p.id] = 0;
                    RaisingsStarted++;
                    if (p.first) { Lean(sim, plan); firstUnderWay = true; }
                    refresh = true;
                }
                else if (active.Count == 0 && (p.waited += dt) > GiveUpSeconds) // the first tent with nobody free beside a raising waits for it, as any other
                {
                    pending.RemoveAt(i--); GaveUp++; refresh = true; // nobody to raise it: it just stands
                }
            }

            // raisings under way: grow the tent, say the first one's line
            doneBuf.Clear();
            foreach (var kv in active)
            {
                var plan = kv.Value;
                float g = Quantize(planner.TentRaised(kv.Key, now));
                int step = Mathf.RoundToInt(g * 100f);
                if (!shownStep.TryGetValue(kv.Key, out int was) || was != step) { shownStep[kv.Key] = step; refresh = true; }
                if (plan.first && now.Absolute >= plan.StartAbsolute + plan.raiseEnd && lineSaid.Add(kv.Key)) SayFirst(sim, plan);
                if (now.Absolute >= plan.EndAbsolute || now.Absolute < plan.StartAbsolute - 0.01) doneBuf.Add(kv.Key);
            }
            foreach (int id in doneBuf) { active.Remove(id); shownStep.Remove(id); refresh = true; }
            if (doneBuf.Count > 0) planner.PruneTents(now);
            if (refresh) box.Refresh();

            UpdateFrame(sim, planner, now);
        }

        /// <summary>Moves a raising by <paramref name="hours"/> (a view-clock jump): its people and the tent are where they were.</summary>
        static void Shift(TentPlan plan, double hours)
        {
            double abs = plan.StartAbsolute + hours;
            long day = (long)System.Math.Floor(abs / 24.0);
            plan.startTime = new ViewTime(day, (float)(abs - day * 24.0));
        }

        // ---------------------------------------------------------------- the moment
        void Lean(SimCore sim, TentPlan plan)
        {
            var cam = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (cam == null || !GlassVoice.CameraFree()) return;
            // between the lot and the frame, so the hides and the rising tent are both in view
            float x = (plan.lotX + plan.frameX) * 0.5f, z = (plan.lotZ + plan.frameZ) * 0.5f;
            if (cam.NudgeToward(box.transform.TransformPoint(box.land.OnGround(x, z)))) Leans++;
        }

        void SayFirst(SimCore sim, TentPlan plan)
        {
            string line = FirstLines[(sim.State.seed & int.MaxValue) % FirstLines.Length];
            var show = ShowMeDirector.Instance;
            if (show == null) return;
            foreach (var w in plan.workers)
            {
                if (w.isKid || !w.who.IsNotable) continue;
                show.SayLine(line, w.who, 4f);
                LastLine = line;
                return;
            }
            foreach (var w in plan.workers)
            {
                if (w.isKid) continue;
                show.SayLine(line, w.who, 4f);
                LastLine = line;
                return;
            }
        }

        // ---------------------------------------------------------------- the hide frame
        void HideFrame() { if (frame != null) frame.SetActive(false); HidesShown = 0; }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Hide frame") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        void UpdateFrame(SimCore sim, LifePlanner planner, ViewTime now)
        {
            if (planner.RackMoveCovers(RackKind.Hide, now)) { HideFrame(); return; } // #700 (B27): the take-down and set-up beat draws it (RackMoveView)
            if (FoundersWait(sim)) { HideFrame(); return; } // #656 (2026-11-14): no rack before the basket and the bundle are set down
            int n = planner.HideFramePoints(now, points);
            bool wanted = n > 0 || active.Count > 0 || pending.Count > 0 || planner.RackStands(RackKind.Hide, now); // #961: the rule the rack move shares
            if (!wanted || !planner.HideFrame(out float cx, out float cz, out float dx, out float dz)) { HideFrame(); return; }
            if (!ReplayGate.Shows(sim.ThingSince("frame"))) { HideFrame(); return; } // #669: not built yet in the replayed month
            int key = 17;
            key = key * 31 + n;
            key = key * 31 + Mathf.RoundToInt(cx * 200f);
            key = key * 31 + Mathf.RoundToInt(cz * 200f);
            key = key * 31 + Mathf.RoundToInt(dx * 100f);
            if (frame == null || key != frameKey)
            {
                if (frame != null) Destroy(frame);
                frame = BuildFrame(cx, cz, dx, dz, points);
                frameKey = key;
            }
            frame.SetActive(true);
            if (!ReplayGate.Active) sim.NoteThing("frame"); // #669
            HidesShown = points.Count;
        }

        /// <summary>The hide rack (#332, replacing #284's bar): an A-frame of crossed poles at each end with a ridge pole, and a pelt hung on
        /// it for each point (hide-shaped, dark edge, cream lacing), with a folded pile at its foot as they come off dry. Built in the box's
        /// own coordinates by <see cref="Pieces.HideRack"/>.</summary>
        GameObject BuildFrame(float cx, float cz, float dx, float dz, List<(float x, float z)> hides)
        {
            var mb = new MeshBuilder(box.seed + 284) { jitter = 0f };
            var land = box.land;
            
            float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg; // local +z runs along the bar, +x away from the fire
            var centre = land.OnGround(cx, cz);
            mb.M = Matrix4x4.TRS(centre, Quaternion.Euler(0f, yaw, 0f), Vector3.one);


            Pieces.HideRack(mb, hides.Count, PileFor(hides.Count), box.seed + 284);
            mb.M = Matrix4x4.identity;
            var go = new GameObject("HideFrame") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Holder(), false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("HideFrame");
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = box.SolidMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        /// <summary>Folded hides at the rack's foot: the hides beyond the two stretched on it, at most three.</summary>
        public static int PileFor(int hidesOnFrame) => Mathf.Clamp(hidesOnFrame - Pieces.RackMaxOnFrame, 0, 3);

        
    }
}
