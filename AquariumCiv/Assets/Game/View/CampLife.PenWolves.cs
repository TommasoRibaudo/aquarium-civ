// #446 (docs/design/animation-specs.md B26): the wolves at the duck pen in the people's days, every era a pen stands in (the village's,
// or the cheat's anywhere). The sim circles the pen once (SimCore.PenMonth: WolvesCircledPen; nothing taken); without a grown dog the
// people weave a thorn fence by themselves, with one the Keeper is asked (LifeChoices.Pen, staged by LifePlanner.WolfChoice).
// Here, in order, each once: the night (two wolves trot once round the pen 0.2 u off the fence: PenWolves.Plan; the ducks huddle in the
// middle with quacking head jabs: PenLife.Huddle), the morning (the paw prints round the pen, drawn like the rabbit tracks; villagers find
// them and point), the answer: a thorn fence (#442's thorn ring and weave round the pen, the torch stake by the gate lit at night) or the
// dogs keep watch (the first grown dog sleeps at the pen gate every night, CampLife.Dogs; seen once: the wolves come, it barks, they turn
// back). Either way the pen is safe from then on (the sim: PenOpenToWolves). The wolves' rules are counted every frame: PenWolfRuleBreaks
// (inside the tent ring, within 0.3 u of anyone) must stay 0. A circling while the box was closed is simply there (its fence, its dog).
// Cheats: SimDebugPanel's "#446" block.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsPenWolfUse(CampUse u) => u >= CampUse.PenNight && u <= CampUse.PenGuard;
        const int ThingPenWolves = ThingVillageBase + 446;
        /// <summary>The night plays in these view hours (from, to across midnight); the morning finds the tracks in these; the weave by day.</summary>
        public const float PenNightFrom = 21.5f, PenNightTo = 4f, PenMorningFrom = 7.4f, PenMorningTo = 11f, PenWeaveFrom = 8f, PenWeaveTo = 16f;
        /// <summary>The prints stay this many view days after the night.</summary>
        public const int PenTracksDays = 2;

        // the session's chain (none of it saved: a circling while away is just there)
        long penCircledSeen = long.MinValue; PenGuard penGuardSeen = PenGuard.None; bool penSeenInit;
        bool penNightDue, penTracksDue, penWeaveDue, penGuardNightDue, penChain;
        CampScene penNight, penTracks, penWeave, penGuardScene;
        PenWolves.Night penPlan;
        long penTracksUntil = long.MinValue; bool penTracksDirty;
        Transform penThings, penTracksT, penStakeT, penFlameT; readonly List<Transform> penThornT = new(); Mesh penTracksMesh;
        readonly QuadDoll[] penWolf = new QuadDoll[2]; readonly int[] penLent = { -1, -1 };
        static Mesh penThornMesh;

        // ---------------------------------------------------------------- tests and the readout
        public int PenNights { get; private set; }
        public int PenTrackScenes { get; private set; }
        public int PenWeaves { get; private set; }
        public int PenGuardNights { get; private set; }
        /// <summary>Frames a pen wolf was drawn inside the tent ring or within 0.3 u of anyone. Must stay 0.</summary>
        public int PenWolfRuleBreaks { get; private set; }
        public int PenWolfFrames { get; private set; }
        public float PenWolfMinToPeople { get; private set; } = float.MaxValue;
        public int PenThornsShown { get { int n = 0; foreach (var t in penThornT) if (t != null && t.gameObject.activeSelf) n++; return n; } }
        public bool PenStakeShown => penStakeT != null && penStakeT.gameObject.activeSelf;
        public bool PenStakeLit => penFlameT != null && penFlameT.gameObject.activeSelf;
        public bool PenTracksShown => penTracksT != null && penTracksT.gameObject.activeSelf;
        public int PenTrackPrints { get; private set; }
        public string PenWhy { get; private set; } = "";
        /// <summary>The pen wolves drawn now (box x, z).</summary>
        public readonly List<Vector2> PenWolvesAt = new();

        void ResetPenWolves() { penSeenInit = false; penNightDue = penTracksDue = penWeaveDue = penGuardNightDue = penChain = false; penNight = penTracks = penWeave = penGuardScene = null; penTracksUntil = long.MinValue; }

        void DestroyPenWolves()
        {
            if (penThings != null) Kill(penThings.gameObject);
            penThings = penTracksT = penStakeT = penFlameT = null; penThornT.Clear();
            if (penTracksMesh != null) Kill(penTracksMesh);
            penTracksMesh = null;
            for (int i = 0; i < 2; i++) { penWolf[i]?.Destroy(); penWolf[i] = null; LendPenWolf(i, -1); }
        }

        bool PenGeometry(out Vector2 centre, out Vector2 front)
        {
            centre = default; front = Vector2.down;
            var pen = sim?.Settlement?.DuckPen();
            if (pen == null || !sim.DuckPenStands) return false;
            centre = new Vector2(pen.x, pen.z); front = FrontOf(pen);
            return true;
        }

        static bool PenNightHour(float h) => h >= PenNightFrom || h < PenNightTo;

        // ================================================================== each frame (every era)
        void StepPenWolves(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (sim == null || planner == null || !sim.EcologyOn) return;
            if (!penSeenInit) { penSeenInit = true; penCircledSeen = sim.PenCircledMonth; penGuardSeen = sim.DuckPenGuard; }
            // the sim's news: the circling (once), the answer
            if (sim.PenCircledMonth != penCircledSeen)
            {
                penCircledSeen = sim.PenCircledMonth;
                if (penCircledSeen >= 0) { penNightDue = penTracksDue = true; }
            }
            if (sim.DuckPenGuard != penGuardSeen)
            {
                var was = penGuardSeen; penGuardSeen = sim.DuckPenGuard;
                if (was == PenGuard.None && penGuardSeen == PenGuard.Fence) penWeaveDue = true;
                if (was == PenGuard.None && penGuardSeen == PenGuard.Dogs) penGuardNightDue = true;
            }
            // scenes that have left the stage
            if (penNight != null && !scenes.Contains(penNight)) { penNight = null; penTracksUntil = now.day + PenTracksDays; if (penChain) Later(1f, () => CheatPenMorning()); }
            if (penTracks != null && !scenes.Contains(penTracks)) { penTracks = null; if (penChain && penWeaveDue) Later(1f, () => StartPenWeave(pv.Activities, clock, true) ?? "the thorn fence round the pen"); else if (penChain) penChain = false; }
            if (penWeave != null && !scenes.Contains(penWeave)) { penWeave = null; penChain = false; }
            if (penGuardScene != null && !scenes.Contains(penGuardScene)) penGuardScene = null;
            if (!PenGeometry(out _, out _) || OnlyCheats || penChain) return;
            float h = Hour;
            // the night (the circling's): at the next night hour
            if (penNightDue && penNight == null && PenNightHour(h) && sim.WolvesPlaced) PenWhy = StartPenNight(acts, time, false) ?? "the wolves round the pen";
            else if (!penNightDue && penTracksDue && penTracks == null && penNight == null && h >= PenMorningFrom && h < PenMorningTo)
                PenWhy = StartPenTracks(acts, time, false) ?? "the tracks round the pen";
            else if (!penNightDue && !penTracksDue && penWeaveDue && penWeave == null && h >= PenWeaveFrom && h < PenWeaveTo && !ChoiceReacting())
                PenWhy = StartPenWeave(acts, time, false) ?? "the thorn fence round the pen";
            else if (penGuardNightDue && penGuardScene == null && PenNightHour(h) && sim.WolvesPlaced)
                PenWhy = StartPenGuard(acts, time, false) ?? "the dog barks the wolves off";
        }

        // ================================================================== starting each beat (null = started, else why not)
        string StartPenNight(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!PenGeometry(out var c, out _)) return "no duck pen";
            var g = sim.WolfGroundNow(); var den = DenNow();
            penPlan = PenWolves.Plan(g, c.x, c.y, Settlement.PenRingRadius, den.x, den.y, AllPeople(acts), sim.Settlement.WaterAt);
            penNightDue = false;
            if (!penPlan.ok) { penTracksUntil = now.day + PenTracksDays; return "the wolves stay in the trees: " + penPlan.why; }
            var s = PenWolfScenes.Night(penPlan, time);
            Add(Thing(s, ThingPenWolves));
            if (!scenes.Contains(s)) return "not staged";
            penNight = s; PenNights++;
            penTracksDirty = true;
            return null;
        }

        string StartPenTracks(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!PenGeometry(out var c, out var front)) return "no duck pen";
            var who = VPick(acts, c, a => IsGrown(a), 3, false);
            if (who.Count < 2) who = VPick(acts, c, a => IsGrown(a), 3, true);
            if (who.Count == 0) return "nobody to find the tracks";
            var at = AtAll(who);
            // the prints on the finders' side of the pen, not the gate's: the middle of where they come from, at the circuit
            var mid = Vector2.zero; foreach (var p in at) mid += p; mid /= at.Count;
            var outDir = Dir2(c, mid);
            if (Vector2.Dot(outDir, front) > 0.85f) outDir = Rotate(front, 60f);
            var spot = c + outDir * (Settlement.PenRingRadius + PenWolves.FenceGap);
            var s = PenWolfScenes.Tracks(who, at, c, spot, time);
            Add(Thing(s, ThingPenWolves));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            penTracks = s; penTracksDue = false; PenTrackScenes++;
            if (penTracksUntil < now.day) penTracksUntil = now.day + 1;
            return null;
        }

        string StartPenWeave(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!PenGeometry(out var c, out var front)) return "no duck pen";
            var who = VPick(acts, c, a => IsGrown(a), 3, force);
            if (who.Count < (force ? 1 : 2)) return "two grown-ups needed";
            var ring = new List<Vector2>(); foreach (var (x, z) in PenWolves.ThornRing(c.x, c.y, Settlement.PenRingRadius, front.x, front.y)) ring.Add(new Vector2(x, z));
            var st = PenWolves.TorchStake(c.x, c.y, Settlement.PenRingRadius, front.x, front.y);
            var s = PenWolfScenes.Thorns(who, AtAll(who), c, ring, new Vector2(st.x, st.z), FireNow(), time);
            Add(Thing(s, ThingPenWolves));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            penWeave = s; penWeaveDue = false; PenWeaves++;
            return null;
        }

        string StartPenGuard(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!PenGeometry(out var c, out var front)) return "no duck pen";
            var dog = PenDog();
            if (dog == null) { penGuardNightDue = false; return "no grown dog"; }
            var den = DenNow();
            var plan = PenWolves.Guard(sim.WolfGroundNow(), c.x, c.y, Settlement.PenRingRadius, front.x, front.y, den.x, den.y, AllPeople(acts), sim.Settlement.WaterAt);
            penGuardNightDue = false;
            if (!plan.ok) return plan.why;
            var s = PenWolfScenes.Guard(dog.id, plan, c, time);
            Add(Thing(s, ThingPenWolves));
            if (!scenes.Contains(s)) return "not staged";
            penGuardScene = s; PenGuardNights++;
            return null;
        }

        /// <summary>The dog that keeps watch at the pen: the first grown dog (not an old one), once the Keeper chose the dogs.</summary>
        Dog PenDog() => sim != null && sim.DuckPenGuard == PenGuard.Dogs ? FirstDog(DogStage.Grown, true) : null;

        /// <summary>CampLife.Dogs: the watch dog's bed outside the pen gate at night (false: not this dog, or no pen).</summary>
        bool PenDogBed(Dog d, out Vector2 bed, out Vector2 face)
        {
            bed = face = default;
            var dog = PenDog();
            if (dog == null || dog.id != d.id || !PenGeometry(out var c, out var front)) return false;
            var b = PenWolves.DogBed(c.x, c.y, Settlement.PenRingRadius, front.x, front.y);
            bed = new Vector2(b.x, b.z); face = bed + Rotate(c - bed, 90f);
            return true;
        }

        // ================================================================== during the scenes and after: the wolves, the ducks, the thorns, the prints
        void DrawPenWolves(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            if (sim == null || planner == null) return;
            if (penThings == null || penThings.parent != root)
            {
                if (penThings != null) Kill(penThings.gameObject);
                penThings = new GameObject("Pen wolf things") { hideFlags = HideFlags.DontSave }.transform;
                penThings.SetParent(root, false);
                penThornT.Clear(); penTracksT = penStakeT = penFlameT = null;
                for (int i = 0; i < 2; i++) { penWolf[i]?.Destroy(); penWolf[i] = null; }
                penTracksDirty = penPlan.ok;
            }
            bool pen = PenGeometry(out var c, out var front) && sim.EcologyOn;
            // the wolves of the night or of the guarded night (actors 2 and 3)
            CampScene ws = null; foreach (var s in scenes) if (s.use is CampUse.PenNight or CampUse.PenGuard) ws = s;
            PenWolvesAt.Clear();
            for (int w = 0; w < 2; w++) DrawPenWolf(w, ws, root, material, time, groundAt);
            // the ducks huddle while the wolves are round the pen
            float huddle = 0f;
            if (ws != null && ws.use == CampUse.PenNight) huddle = PenWolves.Huddle(penPlan, time - ws.t0);
            if (PenLife.Instance != null) PenLife.Instance.Huddle = huddle;
            // the prints
            if (penTracksDirty) { penTracksDirty = false; BuildPenTracks(material, groundAt); }
            if (penTracksT != null) penTracksT.gameObject.SetActive(pen && PenTrackPrints > 0 && now.day <= penTracksUntil && (penNight == null || time - penNight.t0 > penPlan.tRoundEnd));
            // the thorn fence and the torch stake: the fence answer, round the pen (drawn bundle by bundle while it is woven)
            int thorns = 0; bool stake = false;
            if (pen && sim.DuckPenGuard == PenGuard.Fence && !penWeaveDue) { thorns = PenWolves.ThornBundles; stake = true; }
            if (pen && penWeave != null && scenes.Contains(penWeave))
            {
                float u = time - penWeave.t0;
                thorns = Mathf.Clamp(Mathf.FloorToInt((u - penWeave.a) / penWeave.b) + 1, 0, PenWolves.ThornBundles);
                stake = u >= penWeave.c;
            }
            while (penThornT.Count < PenWolves.ThornBundles) penThornT.Add(MkPenThing("Pen thorn bundle", PenThornMesh(), material));
            var ring = pen ? PenWolves.ThornRing(c.x, c.y, Settlement.PenRingRadius, front.x, front.y) : null;
            for (int i = 0; i < penThornT.Count; i++)
            {
                bool on = i < thorns && ring != null;
                penThornT[i].gameObject.SetActive(on);
                if (!on) continue;
                var p = new Vector2(ring[i].x, ring[i].z);
                penThornT[i].localPosition = new Vector3(p.x, groundAt(p.x, p.y), p.y);
                penThornT[i].localRotation = Quaternion.Euler(0f, Mathf.Atan2(p.x - c.x, p.y - c.y) * Mathf.Rad2Deg + 90f, 0f);
            }
            if (penStakeT == null) penStakeT = MkPenThing("Pen torch stake", StakeMesh(), material);
            if (penFlameT == null) { penFlameT = MkPenThing("Pen torch flame", FlameMesh(), material); penFlameT.SetParent(penStakeT, false); penFlameT.localPosition = new Vector3(0f, 0.105f, 0f); }
            penStakeT.gameObject.SetActive(stake);
            if (stake)
            {
                var st = PenWolves.TorchStake(c.x, c.y, Settlement.PenRingRadius, front.x, front.y);
                penStakeT.localPosition = new Vector3(st.x, groundAt(st.x, st.z), st.z);
                bool lit = WolfScraps.TorchLit(Hour);
                penFlameT.gameObject.SetActive(lit);
                if (lit) penFlameT.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(time * 11f + 1f) + 0.08f * Mathf.Sin(time * 17f));
            }
        }

        /// <summary>The pen stake's warm light on the ground at night (DrawGlows').</summary>
        void PenWolfGlows(System.Func<float, float, float> groundAt)
        {
            PenGuardGlow(groundAt);
            if (!PenStakeLit || penStakeT == null) return;
            var p = penStakeT.localPosition;
            GlowQuad(new Vector3(p.x, groundAt(p.x, p.z) + 0.004f, p.z), 0.45f, 4f, new Vector2(0.37f, 1f), new Color(1f, 0.62f, 0.3f) * 0.85f);
        }

        /// <summary>clipfix5 (#446): where the guard night's dog was drawn this frame (DrawDog).</summary>
        Vector2 penGuardDogAt; int penGuardDogFrame = -1;
        /// <summary>Tests: frames the guard dog was drawn lit.</summary>
        public int PenGuardLitFrames { get; private set; }

        /// <summary>clipfix5 (#446, live: the night pen was dark and the dog hard to tell from the ground): while the guard night plays, the fire's
        /// warm light reaches the watch dog: a soft pool on the ground round it and a wash on the dog itself (the drive-off's torch light, smaller
        /// and dimmer), so its wake, trot and barks read against the dark; the wolves stay in the dark beyond it.</summary>
        void PenGuardGlow(System.Func<float, float, float> groundAt)
        {
            if (penGuardScene == null || !scenes.Contains(penGuardScene) || penGuardDogFrame < Time.frameCount - 1) return;
            var d = penGuardDogAt; const float ph = 0.37f;
            GlowQuad(new Vector3(d.x, groundAt(d.x, d.y) + 0.004f, d.y), 0.3f, 4f, new Vector2(ph, 1f), new Color(1f, 0.64f, 0.32f) * 0.6f);
            GlowQuad(new Vector3(d.x, groundAt(d.x, d.y) + 0.04f, d.y), 0.12f, 7f, new Vector2(ph, 0.05f), new Color(1f, 0.66f, 0.36f) * 0.75f);
            PenGuardLitFrames++;
        }

        /// <summary>DrawDogs keeps its holder (and the glows) while the pen's torch burns.</summary>
        bool PenThingsShown => PenStakeShown || penNight != null || penGuardScene != null;

        void DrawPenWolf(int w, CampScene s, Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            int actor = w == 0 ? PenWolfScenes.WolfA : PenWolfScenes.WolfB;
            float u = s != null ? time - s.t0 : 0f;
            QuadPart part = null, before = null;
            if (s != null)
                foreach (var q in s.quads)
                {
                    if (q.actor != actor) continue;
                    if (u >= q.from && u < q.to) part = q;
                    else if (q.to <= u && (before == null || q.to > before.to)) before = q;
                }
            if (part == null)
            {
                if (penWolf[w] != null && penWolf[w].go != null) penWolf[w].SetActive(false);
                if (s == null) LendPenWolf(w, -1);
                return;
            }
            if (penLent[w] < 0) LendPenWolf(w, FreeWolfId(w));
            if (penWolf[w] == null || penWolf[w].go == null)
            {
                penWolf[w] = new QuadDoll(QuadLook.Of(QuadKind.Wolf, Mathf.Max(1, penLent[w])), root, material);
                penWolf[w].go.name = "Pen wolf " + (w + 1);
            }
            // where: from the part before's end toward this part's, by time (the plan's own timing; no steering)
            var from = before != null ? before.pos : part.pos;
            float k = part.to - part.from > 1e-4f ? Mathf.Clamp01((u - part.from) / (part.to - part.from)) : 1f;
            var at = Vector2.Lerp(from, part.pos, k);
            var mv = part.pos - from; bool moving = mv.sqrMagnitude > 1e-6f && k < 1f;
            bool backing = moving && part.act == QuadAct.Alert;
            var look = moving && !backing ? mv : part.face - at;
            float yaw = look.sqrMagnitude > 1e-6f ? Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg : 0f;
            var p = QuadPose.Stand(new Vector3(at.x, groundAt(at.x, at.y), at.y), yaw);
            // fading in out of the dark at the first part, out at the last
            float first = float.MaxValue, last = 0f; foreach (var q in s.quads) if (q.actor == actor) { first = Mathf.Min(first, q.from); last = Mathf.Max(last, q.to); }
            p.scale = Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Clamp01((u - first) / 0.6f), Mathf.Clamp01((last - u) / 0.6f)));
            PoseQuad(ref p, moving && !backing, part.speed, part.act, u - part.from, time + w * 0.41f, false);
            if (backing) { QuadMotion.Walk(ref p, -time); QuadMotion.Alert(ref p, 1f, 0f, false); p.neck = -4f; p.tail = -20f; }
            if (moving && s.use == CampUse.PenNight) { p.neck += 10f; p.tail = -6f; } // nose down to the pen, trotting
            penWolf[w].Apply(p); penWolf[w].SetActive(p.scale > 0.02f);
            PenWolvesAt.Add(at);
            // the hard rules, every frame it is drawn
            PenWolfFrames++;
            bool bad = WolfRules.InTentRing(at.x, at.y, sim.WolfGroundNow().ring);
            foreach (var a in pv.Activities)
            {
                if (!(At(a.who.Key) is Vector2 q)) continue;
                float d = (q - at).magnitude;
                PenWolfMinToPeople = Mathf.Min(PenWolfMinToPeople, d);
                if (d < WolfRules.PersonGap) bad = true;
            }
            if (bad) PenWolfRuleBreaks++;
        }

        int FreeWolfId(int w)
        {
            var wv = WolfView.Instance;
            int n = wv != null ? wv.Field.Count : 2;
            for (int i = 1; i < n; i++)
            {
                if (wv != null && wv.Field.IsPup(i)) continue;
                if (i == WolfView.LentId || WolfView.HuntLent.Contains(i) || i == penLent[1 - w]) continue;
                return i;
            }
            return w + 1; // no pack drawn (a cheat in a fresh box): a look of its own
        }

        void LendPenWolf(int w, int id)
        {
            if (penLent[w] >= 0) WolfView.HuntLent.Remove(penLent[w]);
            penLent[w] = id;
            if (id >= 0) WolfView.HuntLent.Add(id);
        }

        /// <summary>The paw prints round the pen from the night's plan, a shade darker than the ground (as the rabbit tracks), each a pad and
        /// four toes.</summary>
        void BuildPenTracks(Material material, System.Func<float, float, float> groundAt)
        {
            if (penThings == null) return;
            var prints = PenWolves.Prints(penPlan);
            PenTrackPrints = prints.Count;
            var mb = new MeshBuilder(4460) { jitter = 0f };
            var col = new Color(0.4f, 0.32f, 0.2f);
            foreach (var (x, z, yaw) in prints)
            {
                float y = groundAt(x, z);
                var rot = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                mb.M = Matrix4x4.TRS(new Vector3(x, y + 0.0025f, z), rot, Vector3.one);
                mb.Ico(Vector3.zero, 1f, new Vector3(PenWolves.PrintR, 0.0012f, PenWolves.PrintR * 0.9f), col, 0.04f); // the pad
                for (int t = 0; t < 4; t++)
                {
                    float tx = (t - 1.5f) * 0.0055f, tz = PenWolves.PrintR + 0.003f - Mathf.Abs(t - 1.5f) * 0.002f;
                    mb.Ico(new Vector3(tx, 0f, tz), 1f, new Vector3(0.0028f, 0.0012f, 0.0032f), col, 0.04f); // the toes
                }
                mb.M = Matrix4x4.identity;
            }
            if (penTracksT == null)
            {
                var go = new GameObject("Pen wolf tracks") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(penThings, false);
                go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sharedMaterial = material;
                penTracksT = go.transform;
            }
            if (penTracksMesh != null) Kill(penTracksMesh);
            penTracksMesh = mb.ToMesh("PenWolfTracks"); penTracksMesh.hideFlags = HideFlags.DontSave;
            penTracksT.GetComponent<MeshFilter>().sharedMesh = penTracksMesh;
            penTracksT.gameObject.SetActive(false);
        }

        Transform MkPenThing(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(penThings, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>B26's thorn fence: #442's thorn bundle made darker and spikier and stood up a little, a hedge of branches (0.11 u long,
        /// 0.04 u high) [est].</summary>
        static Mesh PenThornMesh()
        {
            if (penThornMesh != null) return penThornMesh;
            var mb = new MeshBuilder(4461);
            var bark = new Color(0.24f, 0.18f, 0.13f); var dark = new Color(0.17f, 0.13f, 0.1f);
            for (int i = 0; i < 5; i++)
                mb.Box(new Vector3(0f, 0.007f + i * 0.007f, (i % 2 == 0 ? 0.003f : -0.003f)), new Vector3(0.11f, 0.006f, 0.006f), i % 2 == 0 ? bark : dark, Quaternion.Euler(0f, -12f + i * 6f, 8f * (i - 2)));
            for (int i = 0; i < 10; i++)
            {
                float x = -0.05f + i * 0.011f, y = 0.012f + (i % 3) * 0.009f;
                mb.Box(new Vector3(x, y + 0.008f, (i % 2 == 0 ? 0.006f : -0.006f)), new Vector3(0.0025f, 0.018f, 0.0025f), dark, Quaternion.Euler(i % 2 == 0 ? 35f : -35f, 0f, (i % 3 - 1) * 25f));
            }
            return penThornMesh = Done(mb, "PenThornBundle");
        }

        // ================================================================== cheats (SimDebugPanel's #446 block)
        string ForcePenWolf(CampUse use)
        {
            if (sim == null || planner == null) return "no box yet";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.PenNight: return StartPenNight(acts, time, true) ?? "two wolves round the duck pen";
                case CampUse.PenTracks: return StartPenTracks(acts, time, true) ?? "the tracks round the pen";
                case CampUse.PenThorns: penWeaveDue = false; return StartPenWeave(acts, time, true) ?? "the thorn fence round the pen";
                case CampUse.PenGuard: return StartPenGuard(acts, time, true) ?? "the dog barks the wolves off the pen";
            }
            return "not a pen wolf use: " + use;
        }

        /// <summary>"Wolves at the pen now": the wolves placed and the duck pen built if need be; the sim's circling (once: a second press replays
        /// the night only); at night (the clock skips there) the two wolves trot round the pen, and the chain goes on by itself: the morning
        /// (the clock skips to it) the tracks and the finders, then without a dog the thorn fence; with a dog the choice waits ("Ask: pen").</summary>
        internal string CheatPenWolves(SimCore sim)
        {
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (this.sim == null) this.sim = sim;
            string ready = EnsureWolves();
            if (ready != null) return ready;
            string built = "";
            if (sim.Settlement?.DuckPen() == null) built = sim.DebugDuckPenNow() + "; ";
            if (sim.Settlement?.DuckPen() == null) return built + "no ground for the duck pen's lot";
            if (!sim.PenBuildSeen(LotKind.DuckPen)) { sim.AckPenBuild(LotKind.DuckPen); RefreshBox(); }
            bool first = sim.DebugWolvesAtPenNow();
            penSeenInit = true; penCircledSeen = sim.PenCircledMonth; penGuardSeen = sim.DuckPenGuard;
            penTracksDue = true; penWeaveDue = sim.DuckPenGuard == PenGuard.Fence; // a replay weaves the fence again
            penChain = true;
            bool skip = !PenNightHour(pv.ViewHour);
            if (skip) PeopleView.DebugSetHour(22.5f);
            Later(skip ? 3f : 0.3f, () => { var r = StartPenNight(pv.Activities, clock, true); if (r != null) { penChain = true; Later(1f, () => CheatPenMorning()); } return r ?? "two wolves round the duck pen"; });
            return built + (first ? "the pack circles the pen tonight" : "the night replayed (the sim's circling stays once)") + (skip ? " (skipped to night)" : "") +
                   (sim.DuckPenGuard == PenGuard.Fence ? "; no dog: the thorn fence follows" : sim.DuckPenGuard == PenGuard.None ? "; a dog: 'Ask: pen' after the morning" : "; the pen is guarded already");
        }

        string CheatPenMorning()
        {
            bool skip = pv.ViewHour < PenMorningFrom || pv.ViewHour >= PenMorningTo;
            if (skip) PeopleView.DebugSetHour(PenMorningFrom + 0.4f);
            Later(skip ? 3f : 0.3f, () => StartPenTracks(pv.Activities, clock, true) ?? "the tracks round the pen");
            return "the morning after" + (skip ? " (skipped to it)" : "");
        }

        /// <summary>"Pen guard night now": the dogs keep watch (a grown dog first if none: 'Grown dog now'), at night the wolves come and the dog
        /// barks them off.</summary>
        internal string CheatPenGuard(SimCore sim)
        {
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (this.sim == null) this.sim = sim;
            if (sim.DuckPenGuard != PenGuard.Dogs) return "the dogs don't keep watch yet: a grown dog, 'Wolves at the pen now', then 'Ask: pen' and the dogs";
            bool skip = !PenNightHour(pv.ViewHour);
            if (skip) PeopleView.DebugSetHour(22.5f);
            Later(skip ? 3f : 0.3f, () => StartPenGuard(pv.Activities, clock, true) ?? "the dog barks the wolves off the pen");
            return "the wolves come to the guarded pen" + (skip ? " (skipped to night)" : "");
        }

        public string PenWolvesStatus() => $"wolves at the pen (#446): guard {sim?.DuckPenGuard}, circled {(sim != null && sim.PenCircledMonth >= 0 ? "yes" : "no")}; nights {PenNights}, " +
                                           $"tracks {PenTrackScenes} ({PenTrackPrints} prints{(PenTracksShown ? ", shown" : "")}), weaves {PenWeaves}, guard nights {PenGuardNights}; thorns {PenThornsShown}, " +
                                           $"stake {(PenStakeShown ? PenStakeLit ? "lit" : "out" : "-")}; rule breaks {PenWolfRuleBreaks} (nearest {(PenWolfMinToPeople < 99f ? PenWolfMinToPeople.ToString("0.00") : "-")}); {PenWhy}";
    }

    public static partial class CampCheats
    {
        /// <summary>#446 "Wolves at the pen now".</summary>
        public static string PenWolvesNow() => Camp == null ? "no PeopleView" : Camp.CheatPenWolves(WolfSim);
        /// <summary>#446 "Pen guard night now".</summary>
        public static string PenGuardNow() => Camp == null ? "no PeopleView" : Camp.CheatPenGuard(WolfSim);
        public static string PenWolvesStatus() => Camp == null ? "no PeopleView" : Camp.PenWolvesStatus();
    }
}
