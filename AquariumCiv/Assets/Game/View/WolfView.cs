using System.Collections.Generic;
using AquariumCiv.Audio;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #425 (placed-life §5.6, animation-specs P0, B12.f): the wolves you see, every day, at their den in the far wood. Pooled
    /// <see cref="QuadDoll"/>s (grey, low, tail down; the grey wolf with its pale face; this spring's pups as grey fluff), as many as the
    /// sim's pack, moved by <see cref="WolfPack.Field"/>: by day they lie at the den or trot between spots at the wood's edge and the pups
    /// play; at dusk they sit and howl; on a night the eyes show, one or two stand at the firelight's edge and watch.
    /// <para>The hard rules hold for every point drawn (<see cref="WolfRules"/>): never inside the tent ring (every tent + 0.25 u), never
    /// within 0.3 u of a person. Every frame's point is checked; a move whose next step would break a rule is not walked, the wolf goes
    /// round through the trees (it is shown at its target). Kept out from under the tree crowns too (<see cref="TreeCrowns"/>), as long as
    /// that point still keeps the rules.</para>
    /// <para>The arrival (LifeArrivalView, B12.f) draws its own dolls; when it ends they are handed over here. The first dusk's howl
    /// (<see cref="ForceHowl"/>) makes the pack sit and howl now.</para>
    /// </summary>
    [DefaultExecutionOrder(6)]
    public class WolfView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WolfView Instance { get; private set; }

        /// <summary>Speeds (box units a second): the trot (the catch-up), a little over the sim's leg trot.</summary>
        public const float TrotSpeed = 0.2f;
        /// <summary>The most wolves drawn (the sim's cap).</summary>
        public static int Cap => AquariumCiv.Sim.AnimalBudget.Wolves;

        public WolfPack.Field Field { get; } = new WolfPack.Field();

        sealed class Slot
        {
            public QuadDoll doll; public bool pup, grey;
            public Vector3 cur; public QuadTurn turn; public bool placed; // #771: eased heading
            public float yaw { get => turn.yaw; set { turn.yaw = value; turn.target = value; turn.held = true; turn.rate = 0f; } }
            public WolfAct lastAct; public float actSince; public float grow;
            // #441 (B21.b, B21.c): the eyes scared off by the stick on the fire; the knock's alert and bolt; gone into the trees until
            public float scareT = -1f, knockT = -1f, goneUntil = -1f, eyes;
            public Vector2 backFrom, backTo, boltFrom, boltTo, glassAt, stepFrom; public float stepSeconds; // clipfix5: the step out of the trees
            public long scaredNight = long.MinValue;
            // #441 (B21.b): the night's watch spot, held while it stays clear (Keep re-picks it from the people every frame, and a person
            // walking near the plain spot made the goal jump: the watcher trotted to and fro and never counted as watching)
            public Vector2 watchAt; public long watchNight = long.MinValue;
        }

        BoxView box;
        Transform holder, rootSeen;
        readonly List<Slot> slots = new();
        readonly List<PersonRef> whoBuf = new();
        readonly List<float> px = new(), pz = new(), people = new();
        float refreshT; int fieldKey = int.MinValue;
        float howlUntil = -1f, howlStart;
        double ownClock;
        // #441 (B21.a): the pack's short answer to the kid's howl; (B21.b) the cheat's eyes
        float answerAt = -1f, answerUntil = -1f, eyesForcedUntil = -1f;
        bool answerCounted;
        long nightKey;
        Mesh glowMesh; Transform glowT;
        readonly List<Vector3> glPos = new(); readonly List<Vector2> gUv0 = new(), gUv1 = new(), gUv2 = new(); readonly List<Color> gCol = new(); readonly List<int> gTri = new();

        /// <summary>LifeArrivalView's hand-over: where its dolls stand when the arrival ends (box-local).</summary>
        public static readonly List<(Vector3 at, float yaw)> HandOff = new();

        // ---------------------------------------------------------------- for tests and the panel
        public int Shown { get { int n = 0; foreach (var s in slots) if (s.doll.go != null && s.doll.go.activeSelf) n++; return n; } }
        public int PupsShown { get { int n = 0; foreach (var s in slots) if (s.pup && s.doll.go != null && s.doll.go.activeSelf) n++; return n; } }
        /// <summary>Frames a shown wolf stood where the rules forbid (inside the tent ring, near a person, too near the fire). Must stay 0.</summary>
        public int RuleBreaks { get; private set; }
        /// <summary>Frames a shown wolf stood under a crown (should stay 0 unless the rules left no other spot).</summary>
        public int UnderCrownFrames { get; private set; }
        /// <summary>Tests: the first frame a wolf stood under a crown, and why (empty: never).</summary>
        public string FirstUnder { get; private set; } = "";
        public int Detours { get; private set; }
        public bool Howling => Time.unscaledTime < howlUntil;
        /// <summary>The pack's own dusk howls seen start (the field's sit-howl; a forced howl is not one).</summary>
        public int DuskHowls { get; private set; }
        bool duskHowlWas;
        public string LastActs { get; private set; } = "";
        /// <summary>#441: every howl the pack starts (the dusk's and a forced one), the answers to a kid's howl, frames the eye dots glowed,
        /// frames an eye dot fell inside the tent ring (must stay 0), eyes scared off by the stick, wolves the Keeper's knock sent off.</summary>
        public int HowlsStarted { get; private set; }
        public int Answers { get; private set; }
        public int EyeFrames { get; private set; }
        public int EyesInTentRing { get; private set; }
        public int EyesScared { get; private set; }
        public int Knocked { get; private set; }
        /// <summary>clipfix5 (#441): knocked wolves that first stepped out of the trees to a clear spot.</summary>
        public int KnockSteppedOut { get; private set; }
        /// <summary>clipfix5 (#441): the longest step out of the trees in the last knock (s, unscaled): the look starts after it.</summary>
        public float KnockStepMax { get; private set; }
        readonly List<float> knockTaken = new();
        /// <summary>#441: was the last howl started forced (the cheats, the first dusk) rather than the dusk's own?</summary>
        public bool LastHowlForced { get; private set; }
        /// <summary>Extra spots (box-local x, z) that count as people: tests and the debug panel.</summary>
        public readonly List<Vector2> Scarers = new();

        public void WorldPositions(List<Vector3> into)
        {
            into.Clear();
            foreach (var s in slots) if (s.doll.go.activeSelf) into.Add(s.doll.go.transform.position);
        }

        public void LocalPositions(List<Vector3> into)
        {
            into.Clear();
            foreach (var s in slots) if (s.doll.go.activeSelf) into.Add(s.cur);
        }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static WolfView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<WolfView>();
            return v != null ? v : b.gameObject.AddComponent<WolfView>();
        }

        /// <summary>#694: the wolf lent to CampLife for a camp scene (the guard, the drive-off, the kids held close): hidden here while it is
        /// drawn there, so the pack is never drawn twice (−1: none lent).</summary>
        public static int LentId = -1;
        /// <summary>#440 (B20): the wolves lent to PackHuntView while the pack hunts (hidden here, drawn there; back when the hunt ends).</summary>
        public static readonly HashSet<int> HuntLent = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { HandOff.Clear(); LentId = -1; HuntLent.Clear(); }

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
            holder = null; slots.Clear(); glowT = null;
            if (glowMesh != null) Destroy(glowMesh);
            glowMesh = null;
        }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Wolves") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        /// <summary>#964: a box rebuild destroys the "Wolves" holder (it lives under box.Root) and every doll with it, while the slots still
        /// hold them; the early-outs in Update call this every frame, and a destroyed doll threw on every one (build 0.4.2 logs). Dead
        /// slots are dropped first, and the pool is rebuilt when the wolves are drawn again.</summary>
        void HideAll() { DropDeadSlots(); foreach (var s in slots) s.doll.SetActive(false); }

        void DropDeadSlots()
        {
            if (slots.Count == 0 || (holder != null && slots.TrueForAll(x => x.doll.go != null))) return;
            foreach (var s in slots) s.doll.Destroy();
            slots.Clear(); glowT = null;
            if (holder != null) { Destroy(holder.gameObject); holder = null; }
        }

        /// <summary>Test hook (#964): the early-outs' path, run now.</summary>
        public void DebugHideAll() => HideAll();

        /// <summary>The pack sits and howls now for <paramref name="seconds"/> (the first dusk's howl, the debug panel; B21.a is #441's).</summary>
        public void ForceHowl(float seconds = 5f) { howlStart = Time.unscaledTime; howlUntil = Time.unscaledTime + seconds; HowlsStarted++; LastHowlForced = true; }

        /// <summary>#441 (B21.a): the pack answers the kid's howl: a short sit-howl <paramref name="delay"/> s from now, for <paramref name="seconds"/>.</summary>
        public void AnswerHowl(float delay, float seconds = WolfNight.AnswerSeconds)
        {
            answerAt = Time.unscaledTime + Mathf.Max(0f, delay); answerUntil = answerAt + seconds; answerCounted = false;
        }
        bool Answering => answerAt >= 0f && Time.unscaledTime >= answerAt && Time.unscaledTime < answerUntil;

        /// <summary>#441 (B21.b, the cheat "Eyes now"): the two eldest wolves come to the firelight's edge and watch now, whatever the night's
        /// roll, for <paramref name="seconds"/> (or until scared off).</summary>
        public void ForceEyes(float seconds = 40f) { eyesForcedUntil = Time.unscaledTime + seconds; foreach (var s in slots) { s.scaredNight = long.MinValue; s.goneUntil = -1f; } }

        /// <summary>#441 (B21.b): the wolves watching at the firelight's edge now (box-local spots), not already backing off.</summary>
        public int WatchersNow(List<Vector3> into)
        {
            into?.Clear();
            int n = 0;
            foreach (var s in slots)
                if (s.doll.go.activeSelf && s.lastAct == WolfAct.Watch && s.scareT < 0f && s.knockT < 0f) { into?.Add(s.cur); n++; }
            return n;
        }

        /// <summary>#441 (B21.b): the stick lands on the fire: every watcher's eyes blink out, it backs off 0.3 u and goes, and stays in the
        /// trees the rest of the night. Returns how many.</summary>
        public int ScareEyes()
        {
            var sim = Sim; if (sim == null) return 0;
            var g = Field.Ground; int n = 0;
            foreach (var s in slots)
            {
                if (!s.doll.go.activeSelf || s.lastAct != WolfAct.Watch || s.scareT >= 0f || s.knockT >= 0f) continue;
                s.scareT = Time.unscaledTime; s.backFrom = new Vector2(s.cur.x, s.cur.z);
                WolfNight.BackOffSpot(g, s.cur.x, s.cur.z, people, out float bx, out float bz);
                s.backTo = new Vector2(bx, bz);
                n++; EyesScared++;
            }
            return n;
        }

        /// <summary>#441 (B21.c): the Keeper's knock (GlassVoice's tap): every wolf drawn within 2 u of the ground under the tap looks toward the
        /// glass, then melts into the trees. Returns how many.</summary>
        public int KnockAtScreen(Vector2 screenPos)
        {
            var cam = Camera.main; var sh = ShapingView.Instance;
            if (cam == null || box == null || box.Root == null || sh == null || !sh.GroundPoint(screenPos, out float x, out float z)) return 0;
            var c = box.Root.InverseTransformPoint(cam.transform.position);
            return KnockAtGround(x, z, c.x, c.z);
        }

        /// <summary>#441 (B21.c): a knock above box-local (x, z) on the glass toward (<paramref name="glassX"/>, <paramref name="glassZ"/>) (tests, the panel).</summary>
        public int KnockAtGround(float x, float z, float glassX, float glassZ)
        {
            var sim = Sim; if (sim == null) return 0;
            var g = Field.Ground; int n = 0;
            knockTaken.Clear(); KnockStepMax = 0f;
            float denX = Field.Den >= 0 ? SiteMap.CXc(Field.Den) : g.fireX, denZ = Field.Den >= 0 ? SiteMap.CZc(Field.Den) : g.fireZ;
            foreach (var s in slots)
            {
                if (!s.doll.go.activeSelf || s.knockT >= 0f || !WolfNight.KnockReaches(x, z, s.cur.x, s.cur.z)) continue;
                s.knockT = Time.unscaledTime; s.scareT = -1f; s.glassAt = new Vector2(glassX, glassZ);
                // clipfix5 (#441): a wolf under the trees first trots out to a clear spot at the firelight's edge, facing the camp, so its look
                // and bolt can be read (WolfNight.KnockStand); one already clear looks and bolts where it is
                WolfNight.KnockStand(g, s.cur.x, s.cur.z, denX, denZ, glassX, glassZ, people, (qx, qz, pad) => TreeCrowns.Under(box, sim, qx, qz, pad), knockTaken, out float sx, out float sz);
                knockTaken.Add(sx); knockTaken.Add(sz);
                s.stepFrom = new Vector2(s.cur.x, s.cur.z); s.boltFrom = new Vector2(sx, sz);
                s.stepSeconds = Vector2.Distance(s.stepFrom, s.boltFrom) / WolfNight.KnockStepSpeed;
                if (s.stepSeconds > 0.01f) KnockSteppedOut++;
                KnockStepMax = Mathf.Max(KnockStepMax, s.stepSeconds);
                WolfNight.BoltSpot(g, sx, sz, glassX, glassZ, denX, denZ, people, out float bx, out float bz);
                s.boltTo = new Vector2(bx, bz);
                n++; Knocked++;
            }
            return n;
        }

        double FieldNow
        {
            get
            {
                var pv = PeopleView.Find();
                if (pv != null && pv.Planner != null) return HuntClock.FieldSeconds(pv.Now.day, pv.Now.hour);
                return ownClock;
            }
        }

        void Update()
        {
            var sim = Sim;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            ownClock += dt;
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || !sim.WolvesPlaced) { HideAll(); return; }
            if (rootSeen != box.Root) { holder = null; slots.Clear(); glowT = null; rootSeen = box.Root; }
            DropDeadSlots(); // #964: the holder went without the root changing
            EnsureField(sim, dt);
            var la = LifeArrivalView.Instance;
            if (la != null && la.Playing(LifeSpecies.Wolves)) { HideAll(); return; }
            var pv = PeopleView.Find();
            if (pv != null && pv.Planner != null) pv.StandingNow(whoBuf, px, pz); else { whoBuf.Clear(); px.Clear(); pz.Clear(); }
            people.Clear();
            for (int i = 0; i < px.Count; i++) { people.Add(px[i]); people.Add(pz[i]); }
            foreach (var sc in Scarers) { people.Add(sc.x); people.Add(sc.y); }
            int count = Mathf.Min(Cap, Field.Count);
            while (slots.Count > count) { slots[slots.Count - 1].doll.Destroy(); slots.RemoveAt(slots.Count - 1); }
            double t = FieldNow;
            long day = pv != null ? pv.Now.day : 0;
            float hour = pv != null ? pv.ViewHour : 12f;
            nightKey = hour < WolfPack.NightTo ? day - 1 : day;
            if (Answering && !answerCounted) { answerCounted = true; Answers++; }
            int hand = 0;
            var acts = new System.Text.StringBuilder();
            bool duskHowl = false;
            for (int id = 0; id < count; id++)
            {
                bool pup = Field.IsPup(id), grey = id == WolfPack.GreyWolf;
                if (id >= slots.Count || slots[id].pup != pup)
                {
                    var look = QuadLook.Of(pup ? QuadKind.Pup : QuadKind.Wolf, id);
                    look.paleFace = grey && !pup; // the grey wolf's pale silver face (B22)
                    var s0 = new Slot { pup = pup, grey = grey, doll = new QuadDoll(look, Holder(), box.SolidMaterial) };
                    s0.doll.go.name = (pup ? "Pup " : grey ? "Grey wolf " : "Wolf ") + id;
                    if (id < slots.Count) { slots[id].doll.Destroy(); slots[id] = s0; } else slots.Add(s0);
                }
                var s = slots[id];
                if (id == LentId || HuntLent.Contains(id)) { s.doll.SetActive(false); s.placed = false; acts.Append('L'); continue; } // #694: drawn by CampLife now; #440: hunting
                var pose = Field.Sample(id, t, day, hour, people);
                if (!pup && id < 2 && Time.unscaledTime < eyesForcedUntil && s.scaredNight != nightKey) ForcedWatch(id, day, ref pose); // #441: the cheat "Eyes now"
                if ((Howling || Answering) && !pup) { pose.act = WolfAct.Howl; pose.visible = true; }
                else if (pose.act == WolfAct.Howl && pose.visible) duskHowl = true;
                if (pose.act == WolfAct.Watch && s.scaredNight == nightKey && s.scareT < 0f) { pose.visible = false; pose.act = WolfAct.Hidden; } // #441: it went, for the night
                if (pose.act == WolfAct.Watch && pose.visible) HoldWatch(s, ref pose);
                if (s.goneUntil >= 0f)
                {   // #441 (B21.c): melted into the trees after the knock; back at its spot a while later
                    if (Time.unscaledTime < s.goneUntil) { s.doll.SetActive(false); s.placed = false; acts.Append('G'); continue; }
                    s.goneUntil = -1f;
                }
                if (!s.placed)
                {
                    s.placed = true; s.grow = 1f;
                    if (hand < HandOff.Count) { s.cur = HandOff[hand].at; s.yaw = HandOff[hand].yaw; hand++; }
                    else { s.cur = box.land.OnGround(pose.x, pose.z); s.yaw = pose.yaw * Mathf.Rad2Deg; s.grow = 0f; }
                }
                Step(sim, s, pose, dt, (float)t);
                acts.Append(pose.act.ToString()[0]);
                if (s.lastAct != pose.act) // drawn as another act (t: trotting there, and how far from its spot)
                {
                    acts.Append(char.ToLowerInvariant(s.lastAct.ToString()[0]));
                    if (pose.act == WolfAct.Watch) acts.Append(Vector2.Distance(new Vector2(s.cur.x, s.cur.z), new Vector2(pose.x, pose.z)).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            if (hand > 0) HandOff.Clear();
            LastActs = acts.ToString();
            // user 2026-11-08: the everyday dusk howl is silent except once a visit (the CC0 chorus; LifeArrivalView.VoiceHowl)
            if (duskHowl && !duskHowlWas) { DuskHowls++; HowlsStarted++; LastHowlForced = false; la?.VoiceHowl(); }
            duskHowlWas = duskHowl;
            DrawEyes();
        }

        /// <summary>#441 (B21.b): a watcher keeps the night's spot while it stays allowed. A new spot is taken only when a person comes within
        /// the gap, and then with room to spare (<see cref="WatchRoom"/>): Keep's own pick sits right on a person's gap, so a doll's idle sway
        /// or a walker re-picked it every few frames and the watcher trotted to and fro, never counted as watching.</summary>
        void HoldWatch(Slot s, ref WolfPose pose)
        {
            var g = Field.Ground;
            if (s.watchNight == nightKey && WolfRules.Allowed(s.watchAt.x, s.watchAt.y, g, people, WolfRules.FirelightEdge))
            {
                pose.x = s.watchAt.x; pose.z = s.watchAt.y;
                pose.yaw = Mathf.Atan2(g.fireX - pose.x, g.fireZ - pose.z);
                return;
            }
            float x = pose.x, z = pose.z;
            if (Field.Den >= 0 && !Roomy(x, z))
            {
                float ax = SiteMap.CXc(Field.Den), az = SiteMap.CZc(Field.Den);
                bool found = false;
                for (int k = 1; k <= 16 && !found; k++)
                {
                    float f = k / 16f, px = x + (ax - x) * f, pz = z + (az - z) * f;
                    if (Roomy(px, pz)) { x = px; z = pz; found = true; }
                }
                if (found) { pose.x = x; pose.z = z; pose.yaw = Mathf.Atan2(g.fireX - x, g.fireZ - z); }
            }
            // out from under a crown once, here: Step's own push is skipped for a held watch (it went back and forth with the people
            // near the pushed spot, and the watcher trotted between the two, never counted as watching)
            float cx = pose.x, cz = pose.z;
            if (TreeCrowns.Push(box, Sim, ref cx, ref cz, 0.06f) && WolfRules.Allowed(cx, cz, g, people, WolfRules.FirelightEdge))
            { pose.x = cx; pose.z = cz; pose.yaw = Mathf.Atan2(g.fireX - cx, g.fireZ - cz); }
            if (s.watchNight == nightKey) { WatchRepicks++; WatchNote = $"re-picked ({pose.x:0.00},{pose.z:0.00}), nearest person {NearestPerson(s.watchAt):0.00} from the old spot"; }
            s.watchAt = new Vector2(pose.x, pose.z); s.watchNight = nightKey;
        }

        /// <summary>#441: the room a new watch spot keeps past <see cref="WolfRules.PersonGap"/>.</summary>
        const float WatchRoom = 0.15f;
        bool Roomy(float x, float z) => WolfRules.Allowed(x, z, Field.Ground, people, WolfRules.FirelightEdge) && !WolfRules.NearPerson(x, z, people, WolfRules.PersonGap + WatchRoom);
        float NearestPerson(Vector2 at)
        {
            float best = float.MaxValue;
            for (int k = 0; k + 1 < people.Count; k += 2) best = Mathf.Min(best, Vector2.Distance(at, new Vector2(people[k], people[k + 1])));
            return best;
        }
        /// <summary>Tests: how often a watcher had to take a new spot, and the last time why.</summary>
        public int WatchRepicks { get; private set; }
        public string WatchNote { get; private set; } = "";

        /// <summary>#441: the cheat's watcher: at the night's eyes spot for this wolf (as the sim would place it), kept off the people.</summary>
        void ForcedWatch(int id, long day, ref WolfPose pose)
        {
            var g = Field.Ground;
            if (Field.Den < 0) return;
            float denX = SiteMap.CXc(Field.Den), denZ = SiteMap.CZc(Field.Den);
            WolfPack.EyesSpot(g, Field.Seed, day, id, denX, denZ, Field.Boldness, out float x, out float z);
            if (!WolfRules.Keep(ref x, ref z, denX, denZ, g, people, WolfRules.FirelightEdge)) return;
            pose.x = x; pose.z = z; pose.act = WolfAct.Watch; pose.visible = true;
            pose.yaw = Mathf.Atan2(g.fireX - x, g.fireZ - z);
        }

        // ---------------------------------------------------------------- #441: the eyes (P0: an unlit emissive dot pair; the Glow shader's
        // kind 1 lamp dots glow from dusk, as CampLife's visitor's), one small mesh rebuilt each frame
        /// <summary>#446 sign-off (owner 2026-12-03, "the light emitted from the wolves' eyes is too much"): two small glints, not lamps.
        /// Was radius 0.024 u at 1.6x pale gold (the two quads, 0.012 u apart, merged into one lamp); now 0.014 u at 0.55x (about a third
        /// of the strength, and small enough to read as two dots). Shared with CampLife's visiting wolf. No real light: the eyes cast none.</summary>
        public const float EyeGlowRadius = 0.014f;
        public static readonly Color EyeGlow = new Color(1f, 0.86f, 0.45f) * 0.55f;

        void GlowQuad(Vector3 at, float radius, float kind, Color c)
        {
            int b = glPos.Count;
            foreach (var cn in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) })
            { glPos.Add(at); gUv0.Add(cn); gUv1.Add(new Vector2(radius, kind)); gUv2.Add(Vector2.zero); gCol.Add(c); }
            gTri.Add(b); gTri.Add(b + 2); gTri.Add(b + 1); gTri.Add(b); gTri.Add(b + 3); gTri.Add(b + 2);
        }

        void DrawEyes()
        {
            glPos.Clear(); gUv0.Clear(); gUv1.Clear(); gUv2.Clear(); gCol.Clear(); gTri.Clear();
            if (holder != null)
                foreach (var s in slots)
                {
                    if (!s.doll.go.activeSelf || s.eyes <= 0.01f || s.grow < 0.5f) continue;
                    var head = s.doll.HeadWorld; var muz = s.doll.MuzzleWorld;
                    var fwd = muz - head; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-8f ? fwd.normalized : Vector3.forward;
                    var right = Vector3.Cross(Vector3.up, fwd).normalized;
                    var mid = Vector3.Lerp(head, muz, 0.3f) + Vector3.up * 0.008f;
                    float half = WolfNight.EyeGap * 0.5f;
                    foreach (int sd in new[] { -1, 1 })
                    {
                        var at = holder.InverseTransformPoint(mid + right * (half * sd));
                        GlowQuad(at, EyeGlowRadius, 1f, EyeGlow * s.eyes); // as CampLife's visitor
                        var bl = box.Root.InverseTransformPoint(mid + right * (half * sd));
                        if (WolfRules.InTentRing(bl.x, bl.z, Field.Ground.ring)) EyesInTentRing++;
                    }
                    EyeFrames++;
                }
            if (glPos.Count == 0) { if (glowT != null) glowT.gameObject.SetActive(false); return; }
            var mat = box.GlowMaterial;
            if (mat == null) return;
            if (glowT == null)
            {
                var go = new GameObject("Wolf eyes") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                glowT = go.transform;
            }
            if (glowMesh == null) { glowMesh = new Mesh { name = "Wolf_Eyes", hideFlags = HideFlags.DontSave }; glowMesh.MarkDynamic(); }
            glowMesh.Clear();
            glowMesh.SetVertices(glPos); glowMesh.SetUVs(0, gUv0); glowMesh.SetUVs(1, gUv1); glowMesh.SetUVs(2, gUv2); glowMesh.SetColors(gCol); glowMesh.SetTriangles(gTri, 0);
            glowMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20f);
            glowT.GetComponent<MeshFilter>().sharedMesh = glowMesh;
            glowT.GetComponent<MeshRenderer>().sharedMaterial = mat;
            glowT.gameObject.SetActive(true);
        }

        void EnsureField(SimCore sim, float dt)
        {
            refreshT -= dt;
            if (refreshT > 0f && fieldKey != int.MinValue) return;
            refreshT = 0.8f;
            int key = (int)(sim.State.month / 3) * 7919 + sim.WolfDen * 31 + sim.EcoWolfCount * 7 + sim.EcoWolfPups * 3 + sim.State.buildings.Count * 131
                      + Mathf.RoundToInt(sim.WolfBoldness * 20f) * 17 + Mathf.RoundToInt(sim.WolfEyesChance * 20f) * 1009;
            if (key == fieldKey) return;
            fieldKey = key;
            sim.EcoWolfRefresh(Field);
        }

        bool Ok(float x, float z, float minFire) => WolfRules.Allowed(x, z, Field.Ground, people, minFire);

        /// <summary>#1062: the rule-break count: a wolf on the gap's edge (a resting wolf stops up to <see cref="QuadTurn.MoveOn"/> short of its
        /// safe spot, a walker passes) is no break; one that comes a centimetre into a person's gap, or breaks any other rule, is.</summary>
        public const float BreakSlack = 0.01f;
        bool Breaks(float x, float z, float minFire) => !Ok(x, z, minFire) && (WolfRules.NearPerson(x, z, people, WolfRules.PersonGap - BreakSlack) || !OkButPeople(x, z, minFire));
        bool OkButPeople(float x, float z, float minFire) => WolfRules.Allowed(x, z, Field.Ground, System.Array.Empty<float>(), minFire);

        void Step(SimCore sim, Slot s, WolfPose pose, float dt, float t)
        {
            s.eyes = Mathf.MoveTowards(s.eyes, s.lastAct == WolfAct.Watch && s.scareT < 0f && s.knockT < 0f ? 1f : 0f, dt / WolfNight.BlinkSeconds);
            if (s.knockT >= 0f) { StepKnocked(s, dt, t); return; }
            if (s.scareT >= 0f) { StepScared(s, dt, t); return; }
            if (!pose.visible) { s.doll.SetActive(false); s.placed = false; return; } // in the trees: it comes back out at its spot
            float minFire = WolfRules.MinFromFire(Field.Boldness);
            // the watch at the firelight's edge may come nearer the fire than the day's range (the sim's EyesSpot rule)
            float lim = pose.act == WolfAct.Watch ? WolfRules.FirelightEdge : minFire;
            float gx = pose.x, gz = pose.z;
            float cx = gx, cz = gz;
            bool held = pose.act == WolfAct.Watch && s.watchNight == nightKey; // #441: HoldWatch's spot is already off the crowns
            if (!held && TreeCrowns.Push(box, sim, ref cx, ref cz, s.pup ? 0.04f : 0.06f) && Ok(cx, cz, lim)) { gx = cx; gz = cz; }
            var at2 = new Vector2(s.cur.x, s.cur.z);
            var dv = new Vector2(gx, gz) - at2;
            float dist = dv.magnitude;
            bool moving = s.turn.Moving(dist);
            if (moving)
            {
                float step = Mathf.Min(dist, TrotSpeed * dt);
                var next = at2 + dv / dist * step;
                if (!Ok(next.x, next.y, lim)) { next = new Vector2(gx, gz); Detours++; s.grow = 0f; moving = false; } // round through the trees
                else { if (dist > QuadTurn.MoveOn) s.turn.Look(Mathf.Atan2(dv.x, dv.y) * Mathf.Rad2Deg, dt); s.turn.Step(dt, QuadTurn.TrotMaxRate); } // #771: no heading from a tiny dv, eased
                at2 = next;
            }
            else { s.turn.Look(pose.yaw * Mathf.Rad2Deg, dt); s.turn.Step(dt); } // #771: the idle turn on the spot eases
            s.cur = box.land.OnGround(at2.x, at2.y);
            if (Breaks(s.cur.x, s.cur.z, Mathf.Min(lim, WolfRules.FirelightEdge))) RuleBreaks++;
            if (TreeCrowns.Under(box, sim, s.cur.x, s.cur.z)) { UnderCrownFrames++; if (FirstUnder == "") FirstUnder = $"wolf act {pose.act} pose ({pose.x:0.00},{pose.z:0.00}) " + TreeCrowns.Which(box, sim, s.cur.x, s.cur.z); }
            s.grow = Mathf.MoveTowards(s.grow, 1f, dt / 0.6f);
            var act = moving ? WolfAct.Trot : pose.act;
            if (act != s.lastAct) { s.lastAct = act; s.actSince = 0f; } else s.actSince += dt;
            var p = QuadPose.Stand(s.cur, s.turn.yaw);
            p.scale = Mathf.SmoothStep(0f, 1f, s.grow);
            switch (act)
            {
                case WolfAct.Trot: QuadMotion.Trot(ref p, t + s.cur.x * 3f); p.tail = -6f; break;
                case WolfAct.Play: QuadMotion.PlayBow(ref p, t + s.cur.z * 5f); break;
                case WolfAct.Howl:
                    {
                        int id = slots.IndexOf(s);
                        if (Answering)
                        {   // #441 (B21.a): the short answer to the kid: one howl each, a breath apart
                            float u = Time.unscaledTime - answerAt - 0.3f * Mathf.Max(0, id);
                            if (u < 0f) { p.sit = 1f; break; }
                            QuadMotion.SitHowl(ref p, u, Mathf.Max(0.6f, answerUntil - answerAt - 1.0f));
                            break;
                        }
                        float since = Howling ? Time.unscaledTime - howlStart : s.actSince;
                        float u2 = since - WolfNight.JoinDelay(Field.Seed, Mathf.Max(0, id)); // #441: the others join 0.4-1.0 s apart (B21.a)
                        if (u2 < 0f) { p.sit = Mathf.Clamp01(since / 0.4f); break; } // sat, waiting for its turn
                        float k = Mathf.Repeat(u2, 6f); // a howl, a rest, again
                        QuadMotion.SitHowl(ref p, k, 2.6f);
                        if (k > 3.4f) { p.sit = 1f; p.neck = 0f; p.head = 0f; } // sits on between howls
                        break;
                    }
                case WolfAct.Watch:
                    QuadMotion.Alert(ref p, s.actSince, 0f, false);
                    p.neck = -4f; p.tail = -8f;
                    break;
                default:
                    if (s.pup) QuadMotion.SleepCurl(ref p, t);
                    else QuadMotion.LieDown(ref p, s.actSince + 0.6f);
                    break;
            }
            s.doll.Apply(p);
            s.doll.SetActive(true);
        }

        /// <summary>#441 (B21.b): the eyes out (in <see cref="WolfNight.BlinkSeconds"/>), a walk backward 0.3 u, then gone into the trees for the night.</summary>
        void StepScared(Slot s, float dt, float t)
        {
            float u = Time.unscaledTime - s.scareT;
            float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / WolfNight.BackSeconds));
            var at2 = Vector2.Lerp(s.backFrom, s.backTo, back);
            float go = Mathf.Clamp01((u - WolfNight.BackSeconds) / WolfNight.GoSeconds);
            if (go >= 1f) { s.scareT = -1f; s.scaredNight = nightKey; s.doll.SetActive(false); s.placed = false; return; }
            s.cur = box.land.OnGround(at2.x, at2.y);
            if (Breaks(s.cur.x, s.cur.z, WolfRules.FirelightEdge)) RuleBreaks++;
            var p = QuadPose.Stand(s.cur, s.turn.yaw);
            p.scale = Mathf.SmoothStep(0f, 1f, s.grow) * (1f - go);
            if (back < 1f) { QuadMotion.Walk(ref p, -t); p.neck = -4f; p.tail = -20f; } // backing off, low
            else { QuadMotion.Trot(ref p, t); p.tail = -12f; }
            s.lastAct = WolfAct.Hidden;
            s.doll.Apply(p); s.doll.SetActive(p.scale > 0.02f);
        }

        /// <summary>#441 (B21.c): the knock: <see cref="QuadMotion.Alert"/> toward the glass for 0.3 s, then the flat run into the trees (1.2 s, fading
        /// out over the last 0.4 s); gone a while.</summary>
        void StepKnocked(Slot s, float dt, float t)
        {
            float u = Time.unscaledTime - s.knockT;
            if (u < s.stepSeconds)
            {   // clipfix5 (#441): out of the trees to the clear spot first, at a trot
                var dv0 = s.boltFrom - s.stepFrom;
                var at0 = s.stepFrom + dv0 * Mathf.Clamp01(u / s.stepSeconds);
                if (!Ok(at0.x, at0.y, WolfRules.FirelightEdge)) at0 = new Vector2(s.cur.x, s.cur.z); // never through a rule
                s.cur = box.land.OnGround(at0.x, at0.y);
                if (dv0.sqrMagnitude > 1e-6f) { s.turn.Look(Mathf.Atan2(dv0.x, dv0.y) * Mathf.Rad2Deg, dt); s.turn.Step(dt, QuadTurn.TrotMaxRate); }
                var p0 = QuadPose.Stand(s.cur, s.turn.yaw);
                p0.scale = Mathf.SmoothStep(0f, 1f, s.grow);
                QuadMotion.Trot(ref p0, t);
                s.lastAct = WolfAct.Trot;
                s.doll.Apply(p0); s.doll.SetActive(true);
                return;
            }
            u -= s.stepSeconds;
            var to = s.glassAt - new Vector2(s.cur.x, s.cur.z);
            float glassYaw = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg;
            var p = QuadPose.Stand(s.cur, s.turn.yaw);
            p.scale = Mathf.SmoothStep(0f, 1f, s.grow);
            if (u < WolfNight.AlertSeconds)
            {
                QuadMotion.Alert(ref p, u, Mathf.DeltaAngle(s.turn.yaw, glassYaw), false);
            }
            else
            {
                float k = Mathf.Clamp01((u - WolfNight.AlertSeconds) / WolfNight.BoltSeconds);
                if (k >= 1f) { s.knockT = -1f; s.goneUntil = Time.unscaledTime + WolfNight.GoneSeconds; s.doll.SetActive(false); s.placed = false; return; }
                var dv = s.boltTo - s.boltFrom;
                var at2 = s.boltFrom + dv * k;
                if (!Ok(at2.x, at2.y, WolfRules.FirelightEdge)) at2 = new Vector2(s.cur.x, s.cur.z); // never through a rule: it waits and fades
                s.cur = box.land.OnGround(at2.x, at2.y);
                if (dv.sqrMagnitude > 1e-6f) { s.turn.Look(Mathf.Atan2(dv.x, dv.y) * Mathf.Rad2Deg, dt); s.turn.Step(dt, QuadTurn.TrotMaxRate * 2f); }
                p = QuadPose.Stand(s.cur, s.turn.yaw);
                p.scale = Mathf.SmoothStep(0f, 1f, s.grow) * (1f - Mathf.Clamp01((k * WolfNight.BoltSeconds - (WolfNight.BoltSeconds - 0.4f)) / 0.4f));
                QuadMotion.Bolt(ref p, t, false);
            }
            if (Breaks(s.cur.x, s.cur.z, WolfRules.FirelightEdge)) RuleBreaks++;
            s.lastAct = WolfAct.Trot;
            s.doll.Apply(p); s.doll.SetActive(p.scale > 0.02f);
        }

        // ---------------------------------------------------------------- clipfix5 (#441): the knock's cheat
        /// <summary>"Knock now": the Keeper's knock on the glass under the camera, above the first grown wolf drawn: the natural knock
        /// (<see cref="KnockAtGround"/>: wolves under the trees step out to a clear spot first, then look and bolt).</summary>
        public string DebugKnockNow()
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn || !sim.WolvesPlaced || box == null) return "no wolves placed";
            foreach (var s in slots)
            {
                if (s.pup || !s.doll.go.activeSelf || s.knockT >= 0f) continue;
                var glass = GlassPoint(s.cur);
                int n = KnockAtGround(s.cur.x, s.cur.z, glass.x, glass.y);
                return $"knock above ({s.cur.x:0.00},{s.cur.z:0.00}): {n} wolves, {KnockSteppedOut} stepped out of the trees first";
            }
            return "no grown wolf drawn";
        }

        /// <summary>clipfix5 (#441): the glass the Keeper knocks on: under the camera (box-local), else the front glass.</summary>
        Vector2 GlassPoint(Vector3 near)
        {
            var cam = Camera.main;
            if (cam != null && box != null && box.Root != null) { var c = box.Root.InverseTransformPoint(cam.transform.position); return new Vector2(c.x, c.z); }
            return new Vector2(near.x, AquariumCiv.Sim.Settle.Terrain.ZMin);
        }

        public string Status()
        {
            var sim = Sim;
            return $"wolves: shown {Shown} ({PupsShown} pups) of sim {(sim != null ? sim.EcoWolfCount : 0)}, den {(sim != null ? sim.WolfDen : -1)}, range {Field.Range.Count}, " +
                   $"acts {LastActs}; rule breaks {RuleBreaks}, detours {Detours}, under crowns {UnderCrownFrames}{(FirstUnder != "" ? " (first " + FirstUnder + ")" : "")}{(Howling ? ", howling" : "")}; " +
                   $"#441 watch re-picks {WatchRepicks} ({WatchNote}), howls {HowlsStarted}, answers {Answers}, eye frames {EyeFrames} (in the tent ring {EyesInTentRing}), scared {EyesScared}, knocked {Knocked}";
        }
    }
}
