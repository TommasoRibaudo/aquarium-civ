using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using LifeProp = AquariumCiv.Life.Prop;
using LifeSlot = AquariumCiv.Life.PropSlot;

namespace AquariumCiv.View
{
    /// <summary>
    /// The people in the box doing things (#30, life-in-the-box §9): one peg doll per person the activity planner (#29)
    /// knows, notables first, then the crowd, up to <see cref="maxPeople"/>. Every frame each doll walks the planner's
    /// route (<see cref="LifePlanner.PositionAt"/>: the worn paths), takes its slot at the place (a ring round the fire
    /// or the green, a spread in a field, a half-ring at a door), faces its partner, its work or the fire, and plays its
    /// activity as a procedural pose (<see cref="DollMotion"/>) with its prop in the right slot. Role holders wear their
    /// role's colour (a wide sash and a headband, <see cref="Palette.RoleAccent"/>); notables a thin sash.
    /// <para>
    /// The view day: one view day per sim month (its number is the month, taken at midnight: <see cref="LifeClock.NextViewDay"/>),
    /// the hour runs on <see cref="LifeClock"/>'s uneven ~5-minute day from <see cref="startHour"/>. The planner is asked for everyone every
    /// <see cref="replanSeconds"/>; positions and poses every frame. With this component on the box, the
    /// <see cref="BoxView"/> drops the layout's standing people (#33's placeholders).
    /// </para>
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(BoxView))]
    public partial class PeopleView : MonoBehaviour
    {
        [Tooltip("Dolls drawn at most (life-in-the-box §9 budget: ~60).")]
        public int maxPeople = SimLayout.MaxPeople;
        [Tooltip("The view hour a session starts at (the planner's clock, 0–24).")]
        public float startHour = 9f;
        [Tooltip("View-clock speed (1 = the ~5-minute day).")]
        public float timeScale = 1f;

        /// <summary>#146: how much bigger people are at full view (debug panel; 0 = their real size everywhere).</summary>
        public static float DollScaleAmount = AquariumCiv.Lighting.CameraReach.DollScaleUp;
        BoxCamera rig;
        float dollZoomScale = 1f;
        /// <summary>#361: the dolls' zoom factor, which the berry and root arcs share (animation-specs §0.1).</summary>
        public float DollZoom => dollZoomScale;
        public float replanSeconds = 0.2f;
        [Tooltip("Animate in edit mode (otherwise edit mode only updates when the Editor repaints).")]
        public bool animateInEditMode;
        /// <summary>A test steps <see cref="Tick"/> itself on a fixed frame time, so <c>Update</c> keeps out of it.</summary>
        [System.NonSerialized] public bool HandDriven;

        public ViewTime Now => now;
        /// <summary>#696 diagnosis: called when a doll whose plan says asleep is drawn shown, with the code path that did it.</summary>
        public static System.Action<string> SleeperShown;
        /// <summary>#698 diagnosis: called when a non-baby doll is hidden by <c>Drive</c> itself (an activity of None, or a plan place with no position).</summary>
        public static System.Action<string> HideReason;
        /// <summary>Batch 3 leftovers (the cheat pass's doll-jump watch): told of every doll whose drawn point moves more than
        /// <see cref="StepWatchOver"/> in one frame, with why (probes only; null in play).</summary>
        public static System.Action<string> StepWatch;
        public static float StepWatchOver = 0.1f;
        /// <summary>The hour the box shows, also before the first tick (<see cref="Now"/> is midnight then).</summary>
        public float ViewHour => clockStarted ? now.hour : startHour;

        /// <summary>#1008: the box opens at the village's own hour (<see cref="LifeClock.VillageTime"/>), not at <see cref="startHour"/>.
        /// Play tests turn it off in their set-up so a box opens at 09:00 as they expect; the as-played opens turn it back on.</summary>
        public static bool OpenAtVillageTime = true;
        /// <summary>#1008: a sim step bigger than this share of a month in one frame is a jump (a resume's catch-up, a skip), not play.</summary>
        public const double JumpAfterDay = 0.1;
        double lastSimHours;

        /// <summary>#1008: where a box opens: the village's own time, on a day number never shown before (the save keeps the last
        /// one, so a view that ran ahead of the sim last visit doesn't hand its day back); or the old 09:00 on the sim's month.</summary>
        /// <summary>#1008 cheat: open the box again at the village's own hour, as a player's open does (a test box opens at 09:00).</summary>
        public static string DebugOpenAtVillageTime()
        {
            var p = Find();
            if (p == null) return "no PeopleView";
            OpenAtVillageTime = true;
            p.OpenAgain();
            p.Tick(0f);
            DayLightDriver.Instance?.Snap(p.now.hour);
            return "village time: " + p.now;
        }

        /// <summary>#1009 (the panel, the walk): today a little before the lunch call's bell, to watch the ring and the town go to lunch.
        /// A camp, a rest day or a box with nobody to ring has no call: it says so and stays.</summary>
        public static string DebugToLunchCall()
        {
            var p = Find();
            if (p == null || p.planner == null) return "no PeopleView";
            var c = p.planner.CallsOn(p.now.day);
            if (!c.lunchCalled) return c.ringer < 0 ? "no lunch call: nobody rings a bell (a church's priest)" : "no lunch call today (a rest day, or the camp's own lunch)";
            string s = DebugSetHour(c.lunch - LifePlanner.NoonRingHours - 0.1f);
            return $"lunch call at {Mathf.Floor(c.lunch):00}:{Mathf.Floor(c.lunch % 1f * 60f):00}; " + s;
        }

        /// <summary>#1008 (tests, a resume): open the box again at the next frame, as if it had just been opened.</summary>
        public void OpenAgain() { clockStarted = false; replanIn = 0f; snapAll = true; }

        ViewTime OpenTime(SimCore sim)
        {
            if (!OpenAtVillageTime) return new ViewTime(sim.State.month, startHour);
            var v = LifeClock.VillageTime(sim.State.simHours, sim.Config.StepHours);
            return new ViewTime(System.Math.Max(v.day, sim.State.lastViewDay), v.hour);
        }
        public LifePlanner Planner => planner;
        public IReadOnlyList<PersonActivity> Activities => acts;
        /// <summary>Average milliseconds of this component's frame work (planning + all dolls), for the perf budget (≤ 0.5 ms).</summary>
        public double FrameMs { get; private set; }

        /// <summary>#429 clipfix5: within this of the bank stand a spearer wades straight in, whatever the shore cells between say.</summary>
        const float SpearNear = 0.35f;

        sealed class Doll
        {
            public Vector2 dbgSpot, dbgSlot, dbgStand; public string dbgBy = ""; // tests: the plan's spot and the slot's target this frame (where a place's ring put them)
            /// <summary>#429 clipfix5: the spearer's bank stand and face, held for the whole spear block (keyed by its start and end hours): picked
            /// fresh each frame it flipped between neighbouring shore cells as the pond's level moved, and the doll walked out of the water between them.</summary>
            public float spearStart = float.NaN, spearEnd; public Vector2 spearStand, spearFace;
            public PegDollView view;
            /// <summary>B90 fix: the drawn size over the doll's own (eased; under 1 inside a shop's opening: CampPart.fit, PegDoll.SizeToFit; #935:
            /// under a door or a roof of a use's place, at least PegDoll.MinFitSize: Headroom.FitNow).</summary>
            public float size = 1f;
            public uint sig;
            public Vector2 pos;
            public float yaw, speed, phase;
            /// <summary>#494: 0 to 1, how much they are looking out at the camera from the glass (eased); tilts the head up a little more.</summary>
            public float gaze;
            public bool placed, wasHidden;
            public PersonActivity act;
            /// <summary>The place this person holds a slot at, and which (stable while they stay, rule 6).</summary>
            public Place slotPlace;
            public int slot = -1;
            /// <summary>Their place in line at this kind of spot at a home (<see cref="SlotSpots.Home"/>).</summary>
            public int homeRank;
            public Vector2 lastSpot;
            /// <summary>#189: the planned point (<see cref="pos"/>) stays the plan's; the doll is drawn at <see cref="drawn"/>, eased aside
            /// by <see cref="offset"/> and kept off the solids. <see cref="heading"/> is the way the plan walks, its index this frame's in the crowd.</summary>
            public Vector2 drawn, offset, heading;
            /// <summary>#858 (tests): the rule that chose the facing this frame and the point it faced.</summary>
            public string dbgYawBy = ""; public Vector2 dbgFace;
            /// <summary>B3 tester fixes: the choice thing this person may step onto this frame (a use's seat on it: the stump, the rails, the
            /// boat, the table's benches), -1 none, -2 every one (a staged moment's own spot, standing).</summary>
            public int enterProp = -1;
            /// <summary>Tester p9: kept off the footprints (<see cref="footSolids"/>: the stall counters, the wells, the homes) this frame. Off for
            /// a camp or village scene's cast (its beats place them: the kid peeking out of a tent, the kids under a counter), a staged moment's,
            /// a tent being raised and a stallholder behind the counter.</summary>
            public bool footKeep;
            /// <summary>Tester 2026-12-07: kept out of the trade buildings' bodies (<see cref="bodyBoxes"/>) this frame: everyone drawn (standing,
            /// staged, walking: the path net runs round the lots, so only the crowd's sidestep can reach a wall) but one a camp use is drawing now
            /// (it places its cast itself).</summary>
            public bool bodyKeep;
            /// <summary>B3 tester fixes: the feeder kneels at the fire (signed off 2026-11-14): only the flames' own 0.2 holds her.</summary>
            public bool atFlames;
            public float sceneKeep; public Vector2 sceneFire; // #441 Pass 5: the white wolf's ring round the fire this frame (0: none)
            public int crowdIndex = -1;
            /// <summary>0..1: how far the tall grass between a stalking hunter and the camera has flattened (GrassHide); eases in and out.</summary>
            public float grassHide;
            /// <summary>The pose drawn last frame and the move it was (#203: a change of move blends over <see cref="BlendSeconds"/>, from <see cref="blendFrom"/>).</summary>
            public DollPose pose, blendFrom;
            public DollStyle drew;
            public float blendT = BlendSeconds;
            /// <summary>#203: the walk's phase, added up frame by frame; the way the doll goes, smoothed, which it faces; and whether it counts as walking.</summary>
            public float stride;
            public Vector2 velocity;
            public bool walking;
            /// <summary>#355: the pose's hit, as a once-per-contact edge for <see cref="WorkHit"/>.</summary>
            public HitEdge hitEdge;
            /// <summary>#361: the pose clock the berry beats loop on (<see cref="TryGetBerryDoll"/>).</summary>
            public float poseClock;
            /// <summary>#363: who they last stood talking with, and when (a couple leaving together walks together, see <see cref="Mates"/>).</summary>
            public int mateKey;
            public float mateTime = -999f;
            /// <summary>#791: walking together, eased: how much of the held hands and the lean is on (0..1), which side they walk on (true: the
            /// lead, kept until the other is clearly on the other side) and the lean's way (-1..1, eased toward the side).</summary>
            public float mateHold, mateLean;
            public bool mateLead;
            /// <summary>#361: when the tip at the stash began (the first frame the doll stood still at the pile): the beat runs from there.</summary>
            public float tipStart;
            /// <summary>#404: at the lookout tower: since when (the first frame they stood still there), and where, how high, facing what, how (ApartGroupsView.TowerUse).</summary>
            public float towerSince = -1f, towerLift;
            public bool atTower;
            public Vector2 towerAt, towerFace;
            public DollStyle towerStyle;
        }

        BoxView box;
        SimLayoutSource src;
        LifePlanner planner;
        SimCore plannerSim;
        Transform peopleRoot;
        ViewTime now;
        bool clockStarted;
        /// <summary>This frame every doll is put straight where its plan says (a clock or box jump), else they walk there.</summary>
        bool snapAll;
        /// <summary>A sim running ahead of the view (the first year's fast clock): the dolls walk to the new day's plans instead
        /// of snapping there at every skip.</summary>
        public bool SoftDayTurns;
        float replanIn, lastTime = -1f;
        /// <summary>The poses' clock: seconds this view has run, so a pose moves with the frames it is stepped by.</summary>
        float poseClock;
        readonly List<PersonActivity> acts = new();
        /// <summary>#362: the thrown spear, and the hunt step the doll being driven is in (set by <see cref="HuntSpot"/>).</summary>
        readonly HuntStage huntStage = new();
        HuntStep huntStep; HuntPlan huntPlan;
        /// <summary>#426: the deer hunt the doll being driven is in (null none), and its place in the plan's hunters (0 = the shooter).</summary>
        DeerHuntPlan deerPlan; int deerRole;
        /// <summary>#363: the hunt plan each hunter was last handed a spear for (once per plan).</summary>
        readonly Dictionary<int, HuntPlan> spearHanded = new Dictionary<int, HuntPlan>();
        public HuntStage HuntStage => huntStage;
        readonly Dictionary<int, Doll> dolls = new();
        readonly Dictionary<Place, int> countAt = new();
        readonly HashSet<(Place, int)> taken = new();
        readonly Dictionary<(Place, SlotSpots.HomeSpot), int> homeRanks = new();
        /// <summary>Where the dolls placed so far this frame stand (rule 6: one doll per spot, also after a slot moved off a lot).</summary>
        readonly List<Vector2> claimed = new();
        /// <summary>#791: this frame's rack crew stands and where the carriers are (the crew carry it round the fire): a pair's beat keeps a body's width off them.</summary>
        readonly List<Vector2> rackStands = new();
        /// <summary>#779: where the people a held scene (a camp use, a staged moment, a life scene) places stand this frame, by key: camp life keeps a body's width off them.</summary>
        readonly List<(int key, Vector2 at)> heldSpots = new();
        /// <summary>Sign-off 2026-11-14: the laid-out bedrolls (CampBedrolls) taken this frame, one person on each.</summary>
        readonly HashSet<int> restTaken = new();
        /// <summary>Batch 2: where the kids in a play group stand this frame (the still ones keep off them; the game's own members don't push each other).</summary>
        readonly List<Vector2> playSpots = new();
        /// <summary>Pieces standing on open ground (a well by the fire): rings and spreads keep off them.</summary>
        readonly List<(Vector2 c, float r)> blockers = new();
        /// <summary>#189: who stands where this frame, and what nobody walks through (the fire, the stash pile).</summary>
        readonly CrowdAvoid crowd = new();
        readonly MealDirector meals = new(); // #365 B9: bowls, the poke, the pot
        readonly List<Solid> solids = new();
        /// <summary>Tester p9: the footprints nobody stands or walks in (the probe found people inside the stalls, in the well, in huts): each
        /// stall's counter (two circles along it), each well, each home's inscribed circle. Only for dolls with <see cref="Doll.footKeep"/>.</summary>
        readonly List<Solid> footSolids = new();
        /// <summary>Tester 2026-12-07 (people stood inside the town workshop's house and the guildhall): each trade building's drawn body
        /// (<see cref="Pieces.TradeBody"/>), box-local x, z middle, half sizes and the lot's yaw. Only for dolls with <see cref="Doll.bodyKeep"/>.</summary>
        readonly List<(float cx, float cz, float hx, float hz, float yaw)> bodyBoxes = new();
        readonly List<Vector4> bodyRects = new();
        /// <summary>Tester p9: a stall counter's two circles (centres this far either side of its middle, this radius: the 0.26 × 0.12 counter;
        /// the stallholder 0.09 behind the middle and a shopper 0.12 before it stay outside) and the room kept round a well's rim.</summary>
        const float CounterHalf = 0.065f, CounterR = 0.08f, WellPad = 0.04f;
        /// <summary>B3 tester fixes: the fires at <see cref="CrowdAvoid.FireKeep"/> (the feet drawn are kept out of them too), and the choice
        /// things' footprints with the thing each belongs to.</summary>
        readonly List<Solid> fireSolids = new(), propSolids = new(), oneSolid = new() { default };
        readonly List<int> propSolidOf = new();
        readonly List<(int id, string kind, Vector2 at, float yaw)> propFeet = new();
        readonly List<(float x, float z, float r)> propCircles = new();
        /// <summary>B3 tester fixes: half a doll's width round a thing's footprint (a person's middle stays this far out of it).</summary>
        public const float PropPad = 0.035f;
        /// <summary>B3 tester fixes: every use's, game's and plan's spot keeps this far from a fire's middle (the rituals' MomentStagePlan.FireClear).</summary>
        public const float FireClear = MomentStagePlan.FireClear;
        /// <summary>#189: how much faster than the plan the drawn doll may catch up with where it should be.</summary>
        const float DrawnSlack = 0.35f;
        /// <summary>#698: a drawn doll this near its tent's spot is in (hidden at once); further off it walks there first.</summary>
        const float TentArrived = 0.04f;
        /// <summary>Tester run 9: catching up with the plan: the least extra speed, and how it grows with the gap (per second) on the way and into a slot.</summary>
        const float CatchLeast = 0.03f, CatchWalking = 1f, CatchArriving = 3f;
        /// <summary>Tester run 9: under this speed a doll hasn't really got a way to face, and turns at <see cref="SlowTurn"/> at the most (degrees a second).</summary>
        const float FaceFrom = 0.2f, SlowTurn = 110f;
        /// <summary>#203: how fast the way a walker goes settles (per second) (TurnRate and MostTurn: PeopleView.Consts.cs).</summary>
        const float HeadingRate = 8f, VelocityRate = 10f, GazeTurnRate = 2.2f, GazeHeadUp = 6f; // #494: 2.2 a second is a ~0.5 s lazy follow
        /// <summary>#203: slower than this a doll isn't walking, faster than that it is: a doll easing onto its spot doesn't flick between the two.</summary>
        const float WalkStops = 0.03f, WalkStarts = 0.05f;
        /// <summary>#203: how long one move takes to become the next.</summary>
        const float BlendSeconds = 0.16f;
        /// <summary>#189: off, walkers go where the plan says (debug panel; the perf test compares the two).</summary>
        public static bool AvoidCrowds = true;
        const float Personal = 0.075f; // closest two standing dolls get, centre to centre
        /// <summary>#150: past the pile's edge, what rings keep off it; and past that edge, where someone stands to set a load down.</summary>
        const float StashBlockMargin = 0.02f, StashStandOff = 0.04f;
        readonly Dictionary<int, Lot> lotOfBuilding = new();
        /// <summary>Verify run 2026-11-07: per home building, the side its chopping block stands (<see cref="SlotSpots.Home"/>'s blockSide).</summary>
        readonly Dictionary<int, int> blockSideOf = new();
        /// <summary>#705: the washing line's place per home building (cached with the lots), and what draws the lines.</summary>
        readonly Dictionary<int, (bool ok, LaundryAnchor an)> lineAnchorOf = new();
        readonly LaundryView laundryView = new();
        public LaundryView Washing => laundryView;
        readonly List<Lot> standingLots = new();
        /// <summary>Every lot not retired, open ones (the plaza, the church square, a pen, the weir) and fields too: a washing line keeps off them all.</summary>
        readonly List<Lot> allLots = new();
        readonly Dictionary<int, Notable> notables = new();
        readonly HashSet<int> seen = new();
        readonly List<int> gone = new();
        long lotsMonth = long.MinValue;
        int lotsCount = -1;
        double msAvg;

        BoxView Box => box != null ? box : box = GetComponent<BoxView>();
        SimLayoutSource Source => src != null ? src : src = GetComponent<SimLayoutSource>();

        public static PeopleView Find() => FindAnyObjectByType<PeopleView>();

        void OnEnable()
        {
            if (Box != null && Source != null) Box.PlannedPeople = true; // no sim (a demo layout): its people stay
            replanIn = 0f;
            lastTime = -1f;
        }

        void OnDisable()
        {
            if (box != null) box.PlannedPeople = false;
            foreach (var d in dolls.Values) if (d.view != null) Kill(d.view.gameObject);
            dolls.Clear();
            kidPlay?.Clear(); // #358
            camp?.FreeMeshes(); // #1091
            // DontSave: like BoxView's root, a deferred Destroy can be lost on the way into play mode (BoxView.OrphanRoots).
            if (peopleRoot != null) DestroyImmediate(peopleRoot.gameObject);
            peopleRoot = null;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void Update()
        {
            if (HandDriven) return;
            float t = Time.realtimeSinceStartup;
            float dt = lastTime < 0f ? 0f : Mathf.Clamp(t - lastTime, 0f, 0.25f);
            lastTime = t;
            if (!Application.isPlaying && !animateInEditMode && clockStarted) dt = 0f;
            Tick(dt);
#if UNITY_EDITOR
            if (!Application.isPlaying && animateInEditMode) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }

        /// <summary>#791 (tests): the frame time the last <see cref="Tick"/> stepped the dolls by. A test sampling positions from a coroutine
        /// must divide by this, not by its own clock: a hitch between this frame's tick and the sample splits the frames differently.</summary>
        public float LastTickDt { get; private set; }

        /// <summary>#791 (tests): the furthest a doll may move in one frame and not be seen to jump: <see cref="JumpStep"/> in a frame of the
        /// game's resting pace (<see cref="FrameRateDirector.Rest"/> fps, so 3 u/s), and that speed over a longer frame. An Editor hitch carries
        /// a longer step of the same walk; a teleport moves further than any frame's time explains.</summary>
        public static float JumpLimit(float dt) => JumpStep * Mathf.Max(1f, dt * FrameRateDirector.Rest);
        public const float JumpStep = 0.1f;
        /// <summary>#791 (tests): did a step of <paramref name="step"/> world units in a frame of <paramref name="dt"/> real seconds jump?</summary>
        public static bool IsJump(float step, float dt) => step > JumpLimit(dt);

        /// <summary>One frame: advance the view clock by <paramref name="dt"/> real seconds, replan if due, move and pose
        /// every doll. Public for tests and edit-mode renders.</summary>

        public void Tick(float dt)
        {
            LastTickDt = dt;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var sim = Source != null ? Source.Sim : null;
            if (sim == null || Box == null || Box.Root == null) return;
            Box.PlannedPeople = true;
            GrassHide.Begin();
            if (rig == null && Camera.main != null) rig = Camera.main.GetComponent<BoxCamera>();
            dollZoomScale = rig != null ? AquariumCiv.Lighting.CameraReach.DollScale(rig.zoom, DollScaleAmount) : 1f;
            bool newSim = planner == null || plannerSim != sim;
            if (newSim) { planner = LifePlanner.Wired(sim); plannerSim = sim; replanIn = 0f; snapAll = clockStarted; }

            // The view day turns at midnight, not when the sim's month ticks mid-day (that swapped everyone's plan and the
            // dolls jumped, #30); a sim that jumped ahead (a catch-up, a skip) or another box is taken at once, in place.
            HuntSlowMo.Tick(this, now); // #362: the "Slow-mo next hunt" cheat
            if (!clockStarted || newSim)
            {
                // #1008: the box opens at the village's own hour (night included), on a day never played before.
                now = OpenTime(sim);
                lastSimHours = sim.State.simHours;
            }
            else
            {
                var next = LifeClock.Advance(new ViewTime(0, now.hour), dt * Mathf.Max(0f, timeScale));
                long day = LifeClock.NextViewDay(now.day, next.day, sim.State.month);
                if (day != now.day && next.day == 0 && !SoftDayTurns) snapAll = true;
                now = new ViewTime(day, next.hour);
                // #1008: the village lived on while the view stood still (back from the background, a time skip): the view goes
                // to where the village's clock is, forward only (a moment that held the sim leaves the view ahead, and it stays so).
                // #1063: not while the first run's year plays (a month every 1.25 s, SoftDayTurns): the people walk to their new plans
                // there; the jump snapped every doll across the box at each month's turn
                if (OpenAtVillageTime && !SoftDayTurns && sim.State.simHours - lastSimHours > sim.Config.StepHours * JumpAfterDay)
                {
                    var v = LifeClock.VillageTime(sim.State.simHours, sim.Config.StepHours);
                    if (LifeClock.SecondsOf(v) > LifeClock.SecondsOf(now)) { now = v; snapAll = true; }
                }
                lastSimHours = sim.State.simHours;
            }
            if (now.day > sim.State.lastViewDay)
            {
                sim.State.lastViewDay = now.day;
                // #1012 (B5): the view writes life back: the day's meetings, as played, go to the sim, which keeps the ties
                if (planner != null) foreach (var (a, b) in planner.MeetingsOn(now.day)) sim.ReportMeeting(a, b);
            }
            clockStarted = true;

            replanIn -= dt;
            if (replanIn <= 0f || acts.Count == 0)
            {
                replanIn = replanSeconds;
                MReplan.Begin(); Replan(sim); MReplan.End();
            }
            MAnimate.Begin(); Animate(sim, dt); MAnimate.End();
            snapAll = false;
            msAvg = msAvg <= 0 ? sw.Elapsed.TotalMilliseconds : msAvg * 0.95 + sw.Elapsed.TotalMilliseconds * 0.05;
            FrameMs = msAvg;
        }

        void Replan(SimCore sim)
        {
            planner.PlanAll(now, acts);
            if (acts.Count > maxPeople) acts.RemoveRange(maxPeople, acts.Count - maxPeople);
            // Slots that stay put: the planner numbers a place's slots in person order, so someone leaving would shift
            // everyone after them round the ring. Keep each person's slot while they stay; a newcomer takes the lowest
            // free one. countAt holds the slots in use + 1 (the ring's spacing).
            countAt.Clear();
            taken.Clear();
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                if (a.moving || !dolls.TryGetValue(a.who.Key, out var d) || d.slotPlace != a.place || d.slot < 0) continue;
                taken.Add((a.place, d.slot));
            }
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                if (!dolls.TryGetValue(a.who.Key, out var d)) { d = new Doll { phase = Hash01(a.who.Key, 5) * 37f }; dolls[a.who.Key] = d; }
                if (a.moving) { d.slotPlace = Place.None; d.slot = -1; continue; }
                if (d.slotPlace != a.place || d.slot < 0)
                {
                    int s = 0;
                    while (taken.Contains((a.place, s))) s++;
                    taken.Add((a.place, s));
                    d.slotPlace = a.place; d.slot = s;
                }
                a.slot = d.slot;
                acts[i] = a;
                countAt.TryGetValue(a.place, out int c);
                countAt[a.place] = Mathf.Max(c, d.slot + 1);
            }
            // #200: who's where round each home. Only those on view count: someone indoors holds no spot at the door.
            homeRanks.Clear();
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                if (a.moving || a.place.kind != PlaceKind.Home || DollMotion.StyleOf(a.kind) == DollStyle.Hidden || !dolls.TryGetValue(a.who.Key, out var d)) continue;
                var at = (a.place, SlotSpots.SpotFor(a.kind, a.start));
                homeRanks.TryGetValue(at, out int rank);
                homeRanks[at] = rank + 1;
                d.homeRank = rank;
            }
            notables.Clear();
            foreach (var n in sim.State.notables) if (n.alive) notables[n.id] = n;
            blockers.Clear();
            solids.Clear();
            fireSolids.Clear();
            footSolids.Clear();
            bodyBoxes.Clear();
            foreach (var pc in Box.layout.pieces)
            {
                if (pc.era != Era.Camp && pc.kind is PieceKind.Shop or PieceKind.Bakery or PieceKind.Guildhall or PieceKind.Smithy or PieceKind.Workshop)
                {
                    TradeBodyBoxes(pc, bodyRects);
                    foreach (var r in bodyRects) bodyBoxes.Add((r.x, r.y, r.z, r.w, pc.yaw));
                }
                if (pc.kind == PieceKind.Stall)
                {   // tester p9: along the counter (the piece's local x)
                    float yr = pc.yaw * Mathf.Deg2Rad; var along = new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr));
                    footSolids.Add(new Solid(pc.x + along.x * CounterHalf, pc.z + along.y * CounterHalf, CounterR));
                    footSolids.Add(new Solid(pc.x - along.x * CounterHalf, pc.z - along.y * CounterHalf, CounterR));
                }
                else if (pc.kind == PieceKind.Well) footSolids.Add(new Solid(pc.x, pc.z, (pc.era >= Era.Town ? 0.16f : 0.13f) + WellPad)); // the fountain's basin, the well's rim
                else if (pc.kind == PieceKind.Home) footSolids.Add(new Solid(pc.x, pc.z, Mathf.Min(pc.w, pc.d) * 0.5f));
                if (pc.kind == PieceKind.Fire) fireSolids.Add(new Solid(pc.Pos.x, pc.Pos.y, CrowdAvoid.FireKeep)); // B3 tester fixes: FireKeep, not the flames' 0.2
                if (pc.kind != PieceKind.Fire && pc.kind != PieceKind.LogSeat)
                    blockers.Add((pc.Pos, Mathf.Min(pc.w, pc.d) * 0.5f + 0.05f));
            }
            if (planner.TryGetStash(out var pile))
            {
                blockers.Add((new Vector2(pile.x, pile.z), CampStash.PileExtent + StashBlockMargin)); // #150
                solids.Add(new Solid(pile.x, pile.z, CampStash.PileExtent));
            }
            solids.AddRange(ExtraSolids); // #694: a sleeping dog
            if (StatueSolid.HasValue) solids.Add(StatueSolid.Value); // #776: the founder's statue on the green
            // B3 tester fixes: every choice thing standing on the ground is solid (people walked through the woodpile and stood in the pot)
            propSolids.Clear(); propSolidOf.Clear();
            var cpv = ConsequencePropsView.Instance;
            if (cpv != null)
            {
                cpv.Footprints(propFeet);
                foreach (var f in propFeet)
                {
                    propCircles.Clear();
                    ConsequenceFootprint.Circles(f.kind, f.at.x, f.at.y, f.yaw, PropPad, propCircles);
                    foreach (var c in propCircles) { propSolids.Add(new Solid(c.x, c.z, c.r)); propSolidOf.Add(f.id); }
                }
            }
            var st = sim.Settlement;
            int lots = st != null ? st.Lots.Count : 0;
            if (sim.State.month != lotsMonth || lots != lotsCount)
            {
                lotsMonth = sim.State.month; lotsCount = lots;
                lotOfBuilding.Clear();
                blockSideOf.Clear();
                lineAnchorOf.Clear();
                standingLots.Clear();
                allLots.Clear();
                if (st != null)
                    foreach (var l in st.Lots)
                    {
                        if (!l.retired) allLots.Add(l);
                        if (!l.retired && !l.open && l.kind != LotKind.Farm && l.kind != LotKind.Pasture && l.kind != LotKind.Orchard) standingLots.Add(l);
                        if (l.buildingId > 0 && (!lotOfBuilding.TryGetValue(l.buildingId, out var old) || (old.retired && !l.retired))) lotOfBuilding[l.buildingId] = l;
                    }
            }
        }

        /// <summary>Within this much of another building's lot a yard spot is under its eaves (a roof overhangs its lot).</summary>
        const float EavesReach = 0.12f;

        /// <summary>Verify run 2026-11-07: kindling was split in the gap between two houses, hidden by their roofs. The block goes on the
        /// side of the door with room: +1 as drawn, -1 the other side, 0 out in front when both are shut. Cached per building.</summary>
        int BlockSide(Lot lot, Vector2 door, float outAngle)
        {
            if (blockSideOf.TryGetValue(lot.buildingId, out int side)) return side;
            side = 0;
            foreach (int s in new[] { 1, -1 })
            {
                bool clear = true;
                for (int rank = 0; rank < 3 && clear; rank++) // the second and third at the block stand further out: their spots count too
                {
                    var (dx, dz) = SlotSpots.Home(SlotSpots.HomeSpot.Block, rank, outAngle, s);
                    clear = !UnderEaves(lot, door + new Vector2(dx, dz));
                }
                if (clear) { side = s; break; }
            }
            blockSideOf[lot.buildingId] = side;
            return side;
        }

        /// <summary>The point is on or near another standing building's lot.</summary>
        bool UnderEaves(Lot own, Vector2 p) => NearLot(standingLots, own, p, EavesReach);

        static bool InLot(Lot l, Vector2 p, float reach)
        {
            float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            float lx = p.x - l.x, lz = p.y - l.z;
            float u = lx * c - lz * s, v = lx * s + lz * c; // into the lot's own frame
            return Mathf.Abs(u) < l.w * 0.5f + reach && Mathf.Abs(v) < l.d * 0.5f + reach;
        }

        static bool NearLot(List<Lot> lots, Lot own, Vector2 p, float reach)
        {
            foreach (var l in lots) if (l != own && InLot(l, p, reach)) return true;
            return false;
        }

        // ---------------- #705: the washing line's place ----------------

        /// <summary>Where a home's washing line stands (B28.a): on the Line spot's side of the door, swapped to the other side when a neighbour's roof or
        /// a path or a thing is in the way, else out in front; never on a path cell. Cached with the lots. A line later at the same home sits further along.</summary>
        bool LineAnchorFor(Place home, int ordinal, int cloths, out LaundryAnchor an)
        {
            an = default;
            if (!home.IsBuilding) return false;
            if (!lineAnchorOf.TryGetValue(home.buildingId, out var c))
            {
                c = (ComputeLineAnchor(home, out var calc), calc);
                lineAnchorOf[home.buildingId] = c;
            }
            if (!c.ok) return false;
            an = c.an;
            if (ordinal > 0) an.centre += an.along * (ordinal * (LaundryLines.Length(cloths) + 0.08f));
            return true;
        }

        /// <summary>Tests and the cheat: where this home's washing line stands (false when it has none).</summary>
        public bool TryGetLineAnchor(Place home, out LaundryAnchor an) => LineAnchorFor(home, 0, Laundry4(), out an);
        static int Laundry4() => AquariumCiv.Life.Laundry.Capacity;

        bool ComputeLineAnchor(Place home, out LaundryAnchor an)
        {
            an = default;
            if (planner == null || !planner.Positions.TryGetPosition(home, out float hx, out float hz)) return false;
            var spot = new Vector2(hx, hz);
            Lot lot = null;
            Vector2 outDir;
            if (lotOfBuilding.TryGetValue(home.buildingId, out var l) && !l.open && l.kind != LotKind.Farm && l.kind != LotKind.Pasture && l.kind != LotKind.Orchard)
            {
                lot = l;
                var centre = new Vector2(l.x, l.z);
                outDir = (spot - centre).sqrMagnitude > 1e-6f ? (spot - centre).normalized : Vector2.down;
            }
            else if (planner.FirePoint(out float fx, out float fz) && (spot - new Vector2(fx, fz)).sqrMagnitude > 1e-6f) outDir = (spot - new Vector2(fx, fz)).normalized; // a tent: away from the fire
            else outDir = Vector2.down;
            float baseAng = Mathf.Atan2(outDir.y, outDir.x);
            var side = new Vector2(-outDir.y, outDir.x);
            int blockSide = lot != null ? BlockSide(lot, spot, baseAng) : 0; // the chopping block's side: the line takes the other
            var settle = plannerSim != null ? plannerSim.Settlement : null;
            var own = lot ?? (lotOfBuilding.TryGetValue(home.buildingId, out var ownLot) ? ownLot : null); // a tent's open lot is its own too
            bool Fits(Vector2 centreAt, Vector2 w, Vector2 o)
            {
                for (int k = -2; k <= 2; k++)
                    for (int e = 0; e < 2; e++)
                    {
                        var q = centreAt + w * (k * LaundryLines.Pitch) + o * (e * LaundryLines.StandOut);
                        if (lot != null && UnderEaves(lot, q)) return false;
                        if (NearLot(allLots, own, q, 0.02f)) return false; // every other lot, open ones too (the plaza, a pen, the weir, a field)
                        if (settle != null && (own == null || !InLot(own, q, 0.02f)) && settle.WalkCost(SiteMap.CellAt(q.x, q.y)) == 0) return false; // a closed cell (not the home's own)
                        if (RackSites.PathAt(plannerSim, q.x, q.y)) return false; // #700: never on a path cell
                        if (Box != null && Box.land != null && Box.land.IsWater(q.x, q.y)) return false;
                        foreach (var (bp, br) in blockers) if ((q - bp).sqrMagnitude < (br + 0.02f) * (br + 0.02f)) return false;
                        foreach (var sd in solids) if ((q - new Vector2(sd.x, sd.z)).sqrMagnitude < (sd.r + 0.12f) * (sd.r + 0.12f)) return false;
                        foreach (var sd in fireSolids) if ((q - new Vector2(sd.x, sd.z)).sqrMagnitude < (sd.r + 0.12f) * (sd.r + 0.12f)) return false;
                        foreach (var sd in propSolids) if ((q - new Vector2(sd.x, sd.z)).sqrMagnitude < (sd.r + 0.06f) * (sd.r + 0.06f)) return false; // B3 tester fixes
                    }
                return true;
            }
            // the Line spot's own side first (SlotSpots.Home: -YardSide x side, flipped with the block), then the other; the cord starts 0.12 u past the spot
            foreach (int sgn in new[] { -1, 1 })
            {
                if (sgn == blockSide) continue; // the block stands there
                var w = side * sgn;
                var c0 = spot + outDir * SlotSpots.YardOut + w * (SlotSpots.YardSide + 0.12f);
                if (Fits(c0, w, outDir)) { an = new LaundryAnchor { centre = c0, along = w, outDir = outDir }; return true; }
            }
            var front = spot + outDir * SlotSpots.FrontOut;
            if (Fits(front, side, outDir)) { an = new LaundryAnchor { centre = front, along = side, outDir = outDir }; return true; }
            // the next free spot by the home: rings round it, from the way out round both sides; the cord across the ray, the stand outward
            foreach (float ringR in new[] { 0.5f, 0.65f, 0.8f, 1.0f })
                for (int step = 0; step < 16; step++)
                {
                    float ringA = baseAng + ((step + 1) / 2) * ((step & 1) == 1 ? 1f : -1f) * (Mathf.PI / 8f);
                    var ringO = new Vector2(Mathf.Cos(ringA), Mathf.Sin(ringA));
                    var c1 = spot + ringO * ringR;
                    if (lot != null && InLot(lot, c1, 0.02f)) continue; // behind the home
                    var ringW = new Vector2(-ringO.y, ringO.x);
                    if (Fits(c1, ringW, ringO)) { an = new LaundryAnchor { centre = c1, along = ringW, outDir = ringO }; return true; }
                }
            var fallback = -blockSide == 0 ? -1 : -blockSide;
            an = new LaundryAnchor { centre = spot + outDir * SlotSpots.YardOut + side * fallback * (SlotSpots.YardSide + 0.12f), along = side * fallback, outDir = outDir };
            return true;
        }

        /// <summary>The doll's stand for a hang or a take-in: on the out side of the cord at the cloth she is on, facing it. The line is the planner's one for her chore.</summary>
        bool LaundryStand(PersonActivity a, out Vector2 at, out Vector2 face, out int cloths)
        {
            at = face = default; cloths = 0;
            var lines = planner.LaundryOn(now.day);
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                // #1052: a chore cut into back-to-back pieces is one line from its first piece: any piece inside the line's chore is hers
                bool mine = a.kind == ActivityKind.HangWashing ? l.home == a.place && a.start >= l.start - 0.02f && a.start < l.leave - 0.01f : l.home == a.place && Mathf.Abs(l.takeAt - a.start) < 0.02f;
                if (!mine || !LineAnchorFor(l.home, l.ordinal, l.cloths, out var an)) continue;
                cloths = l.cloths;
                float from = a.kind == ActivityKind.HangWashing ? l.start : a.start, to = a.kind == ActivityKind.HangWashing ? l.leave : a.end;
                float since = to > from ? LifeClock.RealSecondsBetween(from, Mathf.Clamp(now.hour, from, to)) : 0f;
                float along;
                if (a.kind == ActivityKind.HangWashing)
                {
                    along = LaundryBeats.HangAlong(since, l.cloths, dollZoomScale);
                }
                else along = LaundryLines.SlotAlong(LaundryBeats.PluckingCloth(since, l.cloths), l.cloths, dollZoomScale);
                at = an.centre + an.along * along + an.outDir * (LaundryLines.StandOut * dollZoomScale);
                face = at - an.outDir;
                return true;
            }
            return false;
        }

        // ---------------- dolls ----------------
        /// <summary>#655: where a frame of the people goes, for the profiler and FrameCostProbe.</summary>
        static readonly Unity.Profiling.ProfilerMarker MReplan = new("People.Replan"), MAnimate = new("People.Animate"),
            MScenes = new("People.Scenes"), MDolls = new("People.Dolls"), MLook = new("People.Look"), MPlace = new("People.Place"),
            MHooks = new("People.Hooks"), MPos = new("People.PositionAt"), MSlot = new("People.Slot");

        void Animate(SimCore sim, float dt)
        {
            if (peopleRoot == null)
            {
                peopleRoot = new GameObject("Planned People") { hideFlags = HideFlags.DontSave }.transform;
                peopleRoot.SetParent(transform, false);
            }
            bool camp = sim.State.era == Era.Camp;
            poseClock += dt;
            float time = poseClock;
            MScenes.Begin();
            KidPlay.Step(planner, acts, now, time, peopleRoot); // #358: the play groups
            // #365 B9: the bowls round the fire, who pokes it, the pot beside it; #848: only once a fire burns there
            meals.Lit = !camp || planner.FireNow != CampFireStage.None;
            meals.Step(acts, time, pl => planner.Positions.TryGetPosition(pl, out float mx, out float mz) ? new Vector2(mx, mz) : (Vector2?)null, planner.StageOf, planner.JobOf,
                k => dolls.TryGetValue(k, out var md) && md.placed ? md.pos : (Vector2?)null);
            if (camp && !meals.HasFire && planner.FireNow != CampFireStage.None && planner.FirePoint(out float cfx, out float cfz)) meals.FireAt(new Vector2(cfx, cfz)); // #692: the pot stands by the fire with nobody there
            Camp.Step(plannerSim, planner, acts, now, time, meals); // #692: the camp's things used (the fire, the pot's day, the pole)
            seen.Clear();
            claimed.Clear();
            rackStands.Clear();
            Camp.SoupSpots(claimed); // #1101: the pot's ground and the cook's block
            // 2026-11-24 (the ADay test: a doll eating at the market stood on the log-pile sitter's seat): the spots a camp or village use holds
            // this frame are taken before anyone else picks a spot, so a settled doll's slot moves off them (Standable) instead of under a sitter
            for (int i = 0; i < acts.Count; i++)
            {
                if (Camp.Busy(acts[i].who.Key) && Camp.TryCue(acts[i].who.Key, time, out var held, out _) && !held.keepSpot) claimed.Add(held.pos);
                // #791: so is a rack crew's stand (the crew carry it round the fire, past the story's listeners): a listener's spot moves off it
                else if (acts[i].kind == ActivityKind.MoveRack && !acts[i].moving && !acts[i].enRoute && planner.TryGetRackRole(acts[i].who, now, out var rp, out var rr, out float rs))
                { rp.Stand(rr, rs, out float rx, out float rz, out _, out _, out _); claimed.Add(new Vector2(rx, rz)); rackStands.Add(new Vector2(rx, rz)); if (dolls.TryGetValue(acts[i].who.Key, out var rd) && rd.placed) rackStands.Add(rd.drawn); }
            }
            heldSpots.Clear();
            for (int i = 0; i < acts.Count; i++)
            {
                var ha = acts[i]; int hk = ha.who.Key;
                if (Camp.Busy(hk) && Camp.TryCue(hk, time, out var hp, out _)) { if (!hp.keepSpot) heldSpots.Add((hk, hp.pos)); continue; }
                if (StagedSpot != null && !Camp.CheatHolds(hk) && StagedSpot(ha, now, out float hx, out float hz, out _)) heldSpots.Add((hk, new Vector2(hx, hz)));
                else if (LifeSpot != null && !Camp.CheatHolds(hk) && LifeSpot(ha, now, out hx, out hz, out _)) heldSpots.Add((hk, new Vector2(hx, hz)));
            }
            restTaken.Clear();
            if (plannerSim != null && plannerSim.EcologyOn && plannerSim.State.era != Era.Camp && CampBedrolls.Count > 0) CampBedrolls.Clear(); // #854: homes now: the pelts are put away
            if (plannerSim != null && plannerSim.EcologyOn && plannerSim.State.era == Era.Camp) // sign-off 2026-11-14: this session's laid-out bedrolls (CampBedrolls), drawn by the fire; #854: pelts, camp only
            {
                CampBedrolls.Bind(plannerSim.State.seed);
                if (Box != null && Box.Root != null && planner != null && planner.FirePoint(out float cbx, out float cbz)) CampBedrolls.Draw(Box.Root, Box.land, new Vector2(cbx, cbz));
            }
            if (Box != null && Box.Root != null && planner != null) // #705 (B28): the washing lines, drawn from the planner's day
                laundryView.Tick(planner.LaundryOn(now.day), now, peopleRoot, Box.SolidMaterial, LineAnchorFor, (lx, lz) => Box.SurfaceHeight(lx, lz), dollZoomScale, poseClock);
            MScenes.End();
            playSpots.Clear();
            // #189: everyone on view where they were drawn last frame, for the walkers to keep clear of (nobody goes round a sleeper they can't see, #203).
            crowd.Clear();
            for (int i = 0; i < acts.Count; i++)
                if (dolls.TryGetValue(acts[i].who.Key, out var c))
                    c.crowdIndex = AvoidCrowds && c.placed && !c.wasHidden && !c.pose.hidden ? crowd.Add(acts[i].who.Key, c.drawn.x, c.drawn.y, PlanWalks(acts[i]), c.heading.x, c.heading.y) : -1;
            crowd.Build();
            MDolls.Begin();
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                int key = a.who.Key;
                seen.Add(key);
                MLook.Begin();
                var stage = planner.StageOf(a.who);
                Notable n = null;
                if (a.who.IsNotable) notables.TryGetValue(a.who.notableId, out n);
                string role = n != null ? sim.RoleOf(n) : null;
                bool kid = stage == LifeStage.Kid || stage == LifeStage.Baby;
                if (n != null && !kid && DressAs.TryGetValue(n.id, out var dressed)) role = PegDoll.RoleOf(dressed); // #1069 cheat
                var look = LookOf(a.who, n, role, camp, kid);
                uint sig = LookSig(look, kid);
                if (!dolls.TryGetValue(key, out var d)) { d = new Doll { phase = Hash01(key, 5) * 37f }; dolls[key] = d; }
                if (d.view == null || d.sig != sig)
                {
                    if (d.view != null) Kill(d.view.gameObject);
                    d.view = PegDollView.Create(peopleRoot, Box.SolidMaterial, look, kid, Seed(a.who));
                    d.view.name = Label(a.who, n, role);
                    d.sig = sig;
                }
                d.act = a;
                MLook.End();
                Drive(d, a, stage, dt, time);
            }
            MDolls.End();
            GrassHide.Flush();
            // #362: the thrown spear flies and stands in the ground
            huntStage.Tick(planner, now, peopleRoot, Box.SolidMaterial,
                who => dolls.TryGetValue(who.Key, out var hd) && hd.view != null ? hd.view.prop : null, (hx, hz) => Box.SurfaceHeight(hx, hz));
            KidPlay.DrawBalls(peopleRoot, Box.SolidMaterial, dollZoomScale); // #358
            Camp.AfterDolls(peopleRoot, Box.SolidMaterial, time, (cx, cz) => Box.SurfaceHeight(cx, cz)); // #692
            gone.Clear();
            foreach (var kv in dolls) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int k in gone) { if (dolls[k].view != null) Kill(dolls[k].view.gameObject); dolls.Remove(k); }
        }

        void Drive(Doll d, PersonActivity a, LifeStage stage, float dt, float time)
        {
            MPlace.Begin();
            var v = d.view;
            var land = Box.land;
            // Babies are drawn on their carer (#192, §4 "Everyone"); 2026-11-06: a walking-age one on its feet toddles after them (ToddleFollow).
            Doll carerDoll = null;
            bool toddling = stage == LifeStage.Baby && a.carryOnFoot && !a.carriedBy.IsNone && dolls.TryGetValue(a.carriedBy.Key, out carerDoll) && carerDoll.placed && !carerDoll.pose.hidden;
            bool hidden = (stage == LifeStage.Baby && !toddling) || a.kind == ActivityKind.None;
            // #404: at the lookout tower: up the ladder, on the platform, at its foot, or the kids' dare
            bool towerNow = a.place.kind == PlaceKind.Tower && !a.moving && !a.enRoute && !hidden;
            if (!towerNow) d.towerSince = -1f;
            else if (d.towerSince < 0f) d.towerSince = time;
            d.atTower = towerNow && ApartGroupsView.TowerUse(a.slot, stage == LifeStage.Kid, time - d.towerSince,
                a.end > a.start ? LifeClock.RealSecondsBetween(Mathf.Clamp(now.hour, a.start, a.end), a.end) : 99f, time,
                out d.towerAt, out d.towerLift, out d.towerFace, out d.towerStyle);
            float x = 0f, z = 0f;
            Vector2? huntFace = null;
            MHooks.Begin();
            bool hunting = a.hunt != HuntPhase.None && HuntSpot(a, out x, out z, out huntFace);
            // #656/#677: the new start's own scenes (the arrival with the basket and the bundle, the first logs carried home) hold their cast
            StartCue startCue = default;
            bool started = !hunting && StartHook != null && stage != LifeStage.Baby && !Camp.Busy(a.who.Key) /* #692: a cheat's use takes them from a new-start scene */ && StartHook(a, out startCue);
            if (started) { x = startCue.pos.x; z = startCue.pos.y; huntFace = startCue.face; }
            bool tenting = !hunting && (started || (a.tent != TentPhase.None && !Camp.LastEveningHolds(a.who.Key) && TentSpot(a, out x, out z, out huntFace)) // #284: the planned walk to the frame and the lot
                || (StagedSpot != null && !Camp.CheatHolds(a.who.Key) && StagedSpot(a, now, out x, out z, out huntFace)) // #370: a staged moment's own spots (the aisle, the ring, the glass) ride the same path; #695: never over a cheat's use
                || (LifeSpot != null && !Camp.CheatHolds(a.who.Key) && LifeSpot(a, now, out x, out z, out huntFace)) // #427: a placed-life scene holds them (the dawn drink: stop and watch)
                || (TellerSpot != null && !Camp.Busy(a.who.Key) && TellerSpot(a, now, out x, out z, out huntFace))); // B76: the teller behind the fire, the listeners round it
            MHooks.End();
            MPos.Begin();
            if (hunting || tenting) hidden = false;
            else if (!planner.PositionAt(a.who, now, out x, out z) && !planner.Positions.TryGetPosition(a.place, out x, out z)) hidden = true;
            MPos.End();
            if (hidden && stage == LifeStage.Kid && HideReason != null) HideReason($"{a.who} hidden by Drive: kind {a.kind} place {a.place.kind} moving {a.moving} (kind None, or no position for the plan: #698 diagnosis)");
            var spot = new Vector2(x, z);
            var target = spot;
            int claimedFrom = claimed.Count; // #791: what this doll claims below; replaced by where it ends up standing
            Vector2? face = null;
            if (hunting || tenting)
            {
                // 2026-11-24 (tester: two listeners 0.008 u apart): a listener's spot round the teller keeps a body's width from the others'
                if (!hunting && a.kind == ActivityKind.ListenStory) target = Apart(target, claimed);
                else if (!hunting && !started && a.tent != TentPhase.None) target = ApartFromHeld(Apart(target, claimed, BodySpots.BodyW), a.who.Key); // #779: the raising and the return to a tent's lot share spots with whoever stands there
                face = huntFace; claimed.Add(target);
            }
            else if (!a.moving && !a.enRoute && !hidden && pins.TryGetValue(a.who.Key, out var pin)) // #224: the choice scene stands them on their own spot
            {
                target = pin; // the scene chose it clear of the others
                face = target + GlassNormal(planner.GlassSide);
                claimed.Add(target);
            }
            else if (!a.moving && !a.enRoute && !hidden) // #197: a run-in stops on the path, it does not take a slot at a place
            {
                MSlot.Begin();
                target = SlotSpot(d, a, spot, out face);
                d.dbgSpot = spot; d.dbgSlot = target;
                bool yard = a.place.kind == PlaceKind.Home && (target - spot).sqrMagnitude > SlotSpots.AtDoorReach * SlotSpots.AtDoorReach;
                if (!d.atTower) target = Standable(target, spot, !InField(a.place), yard); // #404: a spot on the ladder or the platform is the tower's own
                if (!d.atTower) target = SettleSlot(target, spot, a.who.Key, !(a.place.kind == PlaceKind.Fire && a.kind is ActivityKind.Cook or ActivityKind.FeedFire) /* their own spots at the flames, below */); // #779: a place's slots collide (a notable and a crowd extra got the same one at a home): a body's width apart
                d.dbgStand = target;
                MSlot.End();
                claimed.Add(target);
                if (yard && lotOfBuilding.TryGetValue(a.place.buildingId, out var yardLot))
                {
                    var from = new Vector2(yardLot.x, yardLot.z);
                    face = target + (target - from).normalized; // moved round a corner, still looking away from the house
                }
            }
            // #700 (B27): a path came over a rack: the crew stand where the plan says (RackMovePlan.Stand), at the beat's own pace
            RackMovePlan rackPlan = null; RackRole rackRole = RackRole.Lifter; float rackSince = 0f; bool rackNow = false;
            if (!hidden && !hunting && !tenting && !a.moving && !a.enRoute && a.kind == ActivityKind.MoveRack && planner.TryGetRackRole(a.who, now, out rackPlan, out rackRole, out rackSince))
            {
                rackPlan.Stand(rackRole, rackSince, out float rsx, out float rsz, out float rmx, out float rmz, out _);
                target = new Vector2(rsx, rsz); face = new Vector2(rmx, rmz); rackNow = true; claimed.Add(target);
            }
            // #705 (B28): hanging out the washing, or taking it in: she stands at the line, on the out side of the cord at the cloth she is on, facing it
            bool laundryNow = false; int clothCount = a.count;
            if (!hidden && !hunting && !tenting && !a.moving && !a.enRoute && a.place.kind == PlaceKind.Home && a.kind is ActivityKind.HangWashing or ActivityKind.TakeInWashing
                && LaundryStand(a, out var lineAt, out var lineFace, out clothCount)) { target = lineAt; face = lineFace; laundryNow = true; claimed.Add(target); }
            // #365 B9.d: the cook stands at the pot, facing it
            if (!hidden && !hunting && !tenting && !a.moving && !a.enRoute && a.kind == ActivityKind.Cook && a.place.kind == PlaceKind.Fire && meals.HasFire && meals.PotHot /* #692 (B30.e): a cold pot is set out, nobody stirs it */) { target = CookClear(meals.CookSpot(target), meals.Pot, claimedFrom); face = meals.CampPot ? meals.Fire : meals.Pot; claimed.Add(target); } // #859: clear of the others there
            // #358: a play group has them: its game says where they stand, what they face and the move (KidPlayDirector).
            PlayCue playCue = default; KidGame playGame = null; int playIx = -1;
            bool playing = !hidden && !hunting && !tenting && KidPlay.TryCue(a.who.Key, time, out playCue, out playGame, out playIx);
            if (playing) { var cueAt = OutOfFire(PlayOffLots(playCue.pos, spot), CrowdAvoid.FireKeep + 0.01f); target = FreeOfPeople(cueAt, false) ? cueAt : Standable(cueAt, cueAt, true, false, false); target = Apart(target, playSpots); face = playCue.face; playSpots.Add(target); } // batch 2: never on top of a still grown-up (nor in a lot); 2026-11-24 (tester): nor inside another kid at play
            // #692: a camp use has them (borrowed from their free time, or inside their own work): its part says where, what they face, the move, the prop
            CampPart campPart = null; float campInto = 0f;
            // #744 (tester): wading in for the ball, or down in a dried pond's hollow (still 'pond' to the paths): where the game says,
            // past the lot, crowd and ashore nudges above, which would put the fetcher back on the shore
            if (playing && (playCue.sink > 0f || (BallGame.PondAt != null && land.IsWater(playCue.pos.x, playCue.pos.y) && !BallGame.PondAt(playCue.pos))))
            { target = playCue.pos; playSpots[playSpots.Count - 1] = target; }
            bool camping = !hidden && !hunting && !tenting && Camp.Busy(a.who.Key) && !PairStage.TryCue(a.who.Key, time, out _, out _) && Camp.TryCue(a.who.Key, time, out campPart, out campInto);
            bool campMoves = camping && !campPart.keepSpot;
            if (camping)
            {
                playing = false;
                if (campMoves) target = campPart.pos;
                if (campPart.face != default) face = campPart.face; // #789 tester: and it wins over the planner's chat partner (below)
            }
            // #363 B7: a pair moment has them (hand over, walk together, hug): the pair's shared clock says where they stand and what they face.
            if (hunting && a.hunt == HuntPhase.TakeSpear) HandSpear(d, a, time);
            PairCue pairCue = default; PairEvent pairEv = null;
            bool paired = !hidden && !playing && !tenting && PairStage.TryCue(a.who.Key, time, out pairEv, out pairCue);
            if (paired) { target = pairCue.pos; face = pairCue.face; if (rackStands.Count > 0) target = Apart(target, rackStands, BodySpots.BodyW); } // #791: a hand-over by the fire stood inside the rack crew carrying it round
            d.dbgBy = (playing ? "play " : "") + (camping ? "camp:" + Camp.UseOf(a.who.Key) + " " : "") + (paired ? "pair:" + pairEv : "") + (toddling ? "toddle" : "");
            if (toddling) // 2026-11-06: behind the walking carer, pottering in front of a standing one, sat down where it plopped
            {
                var cf = Quaternion.Euler(0f, carerDoll.yaw, 0f) * Vector3.back;
                var camF = Camera.main != null ? Camera.main.transform.forward : Vector3.zero; // batch 4: the toddler keeps to the near side
                target = ToddleFollow.Target(a.who.Key, time, carerDoll.drawn, new Vector2(cf.x, cf.z), carerDoll.walking, carerDoll.velocity, d.pos, new Vector2(camF.x, camF.z));
                face = carerDoll.drawn;
            }
            // #365 B9.c: someone at the fire gets up and pokes it with a stick
            float pokeSince = 0f; bool pokeBig = false;
            bool poking = !hidden && !paired && !playing && !tenting && !camping && !a.moving && meals.Poking(a.who.Key, time, out pokeSince, out pokeBig);
            // #779: a camp-life standing spot (a slot, the laundry line's stand, the cook's) inside a held scene's ring moves off it: a body's width from each of the
            // scene's people (the wedding's guests, a camp use's cast), never on top of one
            if (!hidden && !hunting && !tenting && !camping && !paired && !a.moving && !a.enRoute && !d.atTower && heldSpots.Count > 0) { var was = target; target = ApartFromHeld(target, a.who.Key); if (was != target) d.dbgBy += " held"; }
            if (a.kind != ActivityKind.Swim && a.kind != ActivityKind.Splash && !(playing && playCue.sink > 0f) /* #359: wading in on purpose */ && land.IsWater(target.x, target.y)
                && !(playing && BallGame.PondAt != null && !BallGame.PondAt(target)) /* #744 (tester): a dried pond's hollow is dry ground to play in */
                && !(IceView.Instance != null && IceView.Instance.OnIce(target)) /* #618: on the ice */)
            {
                var wet = target;
                target = Ashore(land, target);
                if (!a.moving) face = wet; // the fisher faces the water
            }
            // #360: drawing water: kneel at the real water's edge, facing the water (the slot's side of it), not in the middle of the pond.
            bool drawing = a.kind == ActivityKind.FetchWater && !a.moving && !a.enRoute && !hidden && !hunting && !tenting && a.place.kind is PlaceKind.Pond or PlaceKind.Stream or PlaceKind.Puddle;
            if (drawing) target = DrawStand(land, plannerSim, a.place.kind, spot, target, a.slot, out face);
            // #364: fishing: the fisher stands 0.06 u back from the real water edge facing the water (the water run's spot), so the line's end is on the water
            bool fishing = (a.kind == ActivityKind.Fish || a.kind == ActivityKind.Gather && a.prop == Prop.Basket /* #574: the egg pick at the reeds */) && !a.moving && !a.enRoute && !hidden && !hunting && !tenting && !playing && a.place.kind == PlaceKind.Pond;
            if (fishing && a.kind == ActivityKind.Fish && IceStand(plannerSim, a.slot, out var onIce, out var hole, FishBeats.LineReach * (v != null ? v.scale : 1f) * dollZoomScale)) { target = onIce; face = hole; } // #618: through a hole in the ice, the rod's tip over it
            else if (fishing) target = DrawStand(land, plannerSim, PlaceKind.Pond, spot, target, a.slot, out face);
            Vector2? wadeFrom = null; // #429: the spearer's bank stand: the wade into the water starts from there
            if (fishing && a.kind == ActivityKind.Fish && a.prop == LifeProp.Spear && face.HasValue && !(IceView.Instance != null && IceView.Instance.OnIce(target))) // #429 (B16.b): knee-deep in the shallows
            {
                // polish-p9 Pass 4 (#429): from the spearing stand (the main pond, the shallows really wet, 0.6 u off the fire), never the nearest
                // wet cell to the pond place (a stray one by the fire: the spearer "waded" on dry sand 0.27 u from it); none, and it stays on the bank
                // #429 clipfix5: the stand is picked once per spear block and kept while its wade point is still under the water
                float dollScale = (v != null ? v.scale : 1f) * dollZoomScale;
                var heldWade = SpearFishingView.WadeStand(d.spearStand, d.spearFace, dollScale, out _);
                bool held = d.spearStart == a.start && d.spearEnd == a.end && plannerSim != null && PondShore.IsWet(plannerSim, heldWade.x, heldWade.y);
                if (!held && planner.SpearSpot(a.slot, out float spx, out float spz, out float sfx, out float sfz))
                { d.spearStart = a.start; d.spearEnd = a.end; d.spearStand = new Vector2(spx, spz); d.spearFace = new Vector2(sfx, sfz); held = true; }
                if (held)
                {
                    wadeFrom = d.spearStand;
                    target = SpearFishingView.WadeStand(d.spearStand, d.spearFace, dollScale, out var wadeFace);
                    face = wadeFace;
                }
            }
            if (!hunting && !tenting && !a.moving && !drawing && !fishing && !playing /* #359 */ && a.place.kind is PlaceKind.Pond or PlaceKind.Stream) face = land.pond;
            if (!hunting && !tenting && !a.moving && lookAt.Count > 0 && lookAt.TryGetValue(a.who.Key, out var lookTo)) face = lookTo; // #282: turned to the first rabbit
            if (!hunting && !tenting && !a.moving && a.facesGlass && a.place.kind != PlaceKind.Glass) face = target + GlassNormal(planner.GlassSide); // #92: a dance for the sky, a wave; at the glass itself SlotSpot turns each one a little (#190)
            // sign-off 2026-11-14 (ChoreBeats): the feeder kneels close at the fire (the ring's 0.3 is too far to push grass in); the scraper
            // stands at the hide rack facing it
            if (!hidden && !campMoves && !a.moving && !a.enRoute && a.kind == ActivityKind.FeedFire && a.place.kind == PlaceKind.Fire && planner.FirePoint(out float ffx, out float ffz))
            {
                // between the fire and its grass heap (Pieces.GrassHeapAt), the heap behind them: the gather is a turn round to it
                var fp = new Vector2(ffx, ffz); var away = new Vector2(Pieces.GrassHeapAt.x, Pieces.GrassHeapAt.z);
                target = fp + away.normalized * FeedReach; face = fp;
            }
            if (!hidden && !campMoves && !a.moving && !a.enRoute && a.kind == ActivityKind.ScrapeHide && a.place.kind == PlaceKind.HideRack && planner.Positions.TryGetPosition(RackMiddle, out float rkx, out float rkz))
            {
                var rk = new Vector2(rkx, rkz); var away = target - rk;
                if (away.sqrMagnitude < 1e-6f) away = Vector2.right;
                target = rk + away.normalized * ScrapeReach; face = rk;
            }
            // (#798 statue test: these three work spots never take a doll out of a camp scene that places it; the scene says where)
            // #684: a woodcutter at a living land's tree stands so the axe's blade lands on the trunk at chop height (it struck the ground beside it), the two of a tree on opposite sides
            if (!hidden && !campMoves && !a.moving && !a.enRoute && a.kind == ActivityKind.Chop && a.place.kind == PlaceKind.Woods && plannerSim != null && plannerSim.EcologyOn)
            {
                target = DollMotion.ChopStand(spot, Hash01(a.who.Key, 7) * Mathf.PI * 2f + a.slot * Mathf.PI, out var chopFace);
                face = chopFace;
            }
            // sign-off 2026-11-14 (2nd run): resting at the fire (a sit, a nap, a meal, a story), on one of the laid-out bedrolls, one each
            if (!hidden && !a.moving && !a.enRoute && !campMoves && CampBedrolls.Count > 0 && a.place.kind is PlaceKind.Fire or PlaceKind.Green
                && a.kind is ActivityKind.SitOut or ActivityKind.SitTogether or ActivityKind.ListenStory or ActivityKind.Listen or ActivityKind.Nap or ActivityKind.Eat
                && planner.FirePoint(out float rfx, out float rfz))
            {
                int n = CampBedrolls.Count, at = (int)((uint)(a.who.Key * 2654435761u) % (uint)n);
                for (int k = 0; k < n; k++, at = (at + 1) % n)
                    if (restTaken.Add(at)) { target = CampBedrolls.Spots[at]; face = new Vector2(rfx, rfz); break; }
            }
            // #494: at the glass, looking out: turned toward the camera, from where they stand (see GazesAtCamera).
            bool gazing = !a.moving && !a.enRoute && !hidden && !hunting && !tenting && !playing && GazesAtCamera(a.kind, a.place.kind) && CameraPlanePoint(out camPlane);
            float rim = !a.moving && a.place.kind == PlaceKind.Glass ? 0.05f : 0.12f; // #92: right up at the glass
            target.x = Mathf.Clamp(target.x, -Land.HX + rim, Land.HX - rim);
            target.y = Land.ClampZ(target.y, rim);
            // B3 tester fixes: no spot is in the fire. A use's, a game's or the plan's spot within FireClear of a fire goes out to that ring (the
            // rituals' rule); the cook stirs at the pot (FireKeep); the feeder kneels at her signed-off reach (sign-off 2026-11-14).
            bool feeding = !hidden && !a.moving && !a.enRoute && a.kind == ActivityKind.FeedFire && a.place.kind == PlaceKind.Fire;
            bool stirring = !hidden && !hunting && !tenting && !a.moving && !a.enRoute && a.kind == ActivityKind.Cook && a.place.kind == PlaceKind.Fire && meals.HasFire && meals.PotHot;
            bool atSoup = camping && Camp.AtSoup(a.who.Key); // #1101: up on the block, at the poles: inside the ring everyone else keeps
            d.atFlames = feeding || atSoup;
            if (!hidden && !feeding && !atSoup)
            {
                var was = target; target = OutOfFire(target, stirring ? CrowdAvoid.FireKeep + 0.01f : FireClear);
                // #791: pushed out onto the ring, it may land on a spot already taken (a pair's listener stood on a drinker): the nearest clear one
                if (was != target) { d.dbgBy += " fire"; if (!stirring && !hunting && !a.moving && !a.enRoute) target = FreeSpot(target, spot, a.who.Key, true, was); }
            }
            // polish-p9 Pass 4/5 (#441): while the white wolf plays, everyone keeps out of the fire's wider ring (LifePlanner.SceneFireKeep: the cast
            // 0.39 on every walk leg, the rest 0.45, the cook and the feeder too, a kid's game, a seat at the tavern); KeepOutAll holds the doll drawn
            // to it whatever else pushes it (the crowd's shoves, a slot the way to which is blocked)
            d.sceneKeep = 0f;
            bool crowdPushed = false;
            if (!hidden && !hunting)
            {
                float wide = planner.SceneFireKeep(a.who, now, out float skx, out float skz);
                if (wide > 0f)
                {
                    d.sceneKeep = wide; d.sceneFire = new Vector2(skx, skz);
                    var was = target; target = OutOfRing(target, d.sceneFire, wide);
                    if (was != target)
                    {
                        d.dbgBy += " crowd"; d.atFlames = false; crowdPushed = true;
                        if (!tenting && !a.moving && !a.enRoute) target = OutOfRing(FreeSpot(target, spot, a.who.Key, true, was), d.sceneFire, wide);
                    }
                }
            }
            // #791: the spot claimed is where they stand after every push (a pair's cue, the fire's ring), so the dolls after them keep off it:
            // a drinker took the spot a pair's cue had just put a woman on
            if (!hidden && !a.moving && !a.enRoute && claimed.Count > claimedFrom)
            {
                claimed.RemoveRange(claimedFrom, claimed.Count - claimedFrom);
                claimed.Add(target);
            }
            else if (!hidden && !a.moving && !a.enRoute && paired) claimed.Add(target);
            // B3 tester fixes: a use whose seat is on its thing may step onto it; a staged moment's spot is its own (the feast's benches)
            d.enterProp = hidden ? -1 : camping ? Camp.EnterThing(a.who.Key) : tenting && !started && a.tent == TentPhase.None && !d.walking ? -2 : -1;
            d.footKeep = !d.walking && !a.moving && !hidden && !tenting && !hunting && d.enterProp != -2 && !(Camp != null && Camp.Busy(a.who.Key))
                         && !(a.kind == ActivityKind.MindStall && a.place.kind == PlaceKind.Plaza); // tester p9
            d.bodyKeep = !hidden && !d.atTower && !camping; // tester 2026-12-07: staged moments too (the festival's walk out of the workshop, the wedding's watcher in the guildhall), and a walker's sidestep // walkers stay on the path net, which runs round these already: the keep-off on a walk braked town crowds hard (WalkSmoothViewTests)

            // Chase the target: walks are continuous already (the planner's route); taking a slot on arrival glides at a
            // walking pace, never faster than the walk itself. Unseen (indoors) or a clock jump: just be there. A plan that
            // changed under them (the month ticked: a new home) is walked to at the walking pace, never
            // jumped (#30): the planner's point moving faster than any walk is such a change, not a walk to keep up with.
            var prev = d.pos;
            // How fast the planner's own point moves (the walk), not the slot target, which steps on arrival.
            float pace = LifePlanner.RealWalkSpeed * Mathf.Max(1f, timeScale);
            float targetSpeed = dt > 0f && d.placed ? (spot - d.lastSpot).magnitude / dt : 0f;
            if (targetSpeed > pace * 3f) targetSpeed = pace;
            d.lastSpot = spot;
            bool inTent = !a.moving && !a.enRoute && DollMotion.StyleOf(a.kind) == DollStyle.Hidden; // #696: asleep or indoors: nobody sees them, so a changed slot is taken at once, not walked to
            // #698: ...but a doll still DRAWN out in the open (a play group, a chase, held it past the plan's walk to bed) is seen: it walks the rest
            // of the way to the tent, and goes in on arriving, it does not vanish on the spot.
            bool tentWalk = false; // #698: still on its way to the tent, drawn walking (never Hidden) until it is there
            if (inTent && d.placed && !d.pose.hidden && !snapAll && dt > 0f)
            {
                // where it is heading: its slot, or the place's middle when the way to the slot is blocked (a lot in between): that middle is "there"
                var tentGoal = a.moving || Clear(d.pos, target) ? target : spot;
                if ((tentGoal - d.pos).sqrMagnitude > TentArrived * TentArrived) { inTent = false; tentWalk = true; }
            }
            bool jump = !d.placed || d.wasHidden || dt <= 0f || snapAll || inTent || camping && campMoves && campPart.style == DollStyle.Hidden; // #930: a camp part hidden (up the mill's inside stair) is on its spot at once, never walked there
            if (jump) d.pos = target;
            else if (playing) d.pos = Vector2.MoveTowards(d.pos, target, Mathf.Min(0.75f, playCue.speed * 1.15f + 0.15f + (target - d.pos).magnitude * 3f) * dt); // #358: the game's pace (a run in tag), catching up fast
            else if (paired) d.pos = Vector2.MoveTowards(d.pos, target, Mathf.Min(0.75f, pairCue.speed * 1.1f + (target - d.pos).magnitude * 1.5f) * dt); // #363: the pair's pace
            else if (campMoves && campPart.glide) d.pos = Vector2.MoveTowards(d.pos, target, campPart.speed * dt); // #917: a side step, at its own pace (no catching up)
            else if (campMoves) d.pos = Vector2.MoveTowards(d.pos, target, Mathf.Min(0.75f, campPart.speed * 1.1f + (target - d.pos).magnitude * 1.5f) * dt); // #692: the use's pace
            else if (toddling) d.pos = Vector2.MoveTowards(d.pos, target, ToddleFollow.Speed((target - d.pos).magnitude) * dt); // 2026-11-06: a toddler's pace
            else
            {
                // Into a slot: straight if the way is clear, else by the place's middle (no cutting across a house corner).
                var goal = a.moving || crowdPushed /* #441 Pass 5: the ring's spot, not back by the fire */ || Clear(d.pos, target)
                    || wadeFrom.HasValue && ((d.pos - wadeFrom.Value).sqrMagnitude < SpearNear * SpearNear || Clear(d.pos, wadeFrom.Value)) /* #429 clipfix4: the water is never "clear" to walk into: the way to the bank stand is; clipfix5: and from beside the stand (the pond place's own spot is 0.06 u off it, across a closed shore cell) the wade is straight on: it stood dry on that spot for the whole recording */
                    || IceView.Instance != null && IceView.Instance.OnIce(target) /* #618: out onto the ice */ ? target : spot;
                float gap = (goal - d.pos).magnitude;
                // Tester run 9: most of a town's hard brakes were this, not the crowd. Off a slot a walker ran at twice the walk to reach the plan's point, then dropped to the walk
                // on reaching it. Now the catching up fades as they near it, and they settle into the walk.
                d.pos = Vector2.MoveTowards(d.pos, goal, (targetSpeed + Mathf.Min(DrawnSlack, CatchLeast + gap * (a.moving ? CatchWalking : CatchArriving))) * dt);
            }
            if (rackNow && !jump) d.pos = (target - d.pos).sqrMagnitude < 0.12f * 0.12f ? target : Vector2.MoveTowards(d.pos, target, 0.45f * dt); // #700: the carried parts ride on the plan's points, so the crew keep to them
            d.wasHidden = hidden;
            float inst = dt > 0f && d.placed ? (d.pos - prev).magnitude / dt : 0f;
            var drawnWas = d.drawn;
            bool wasPlaced = d.placed;
            StepDrawn(d, a, jump, hidden, prev, inst, dt);
            if (!hidden && !jump && KeepClear.Count > 0)
                foreach (var kc in KeepClear)
                    if (!kc.cast.Contains(a.who.Key)) { var one = new[] { kc.solid }; CrowdAvoid.KeepOut(ref d.drawn.x, ref d.drawn.y, one, d.heading.x, d.heading.y); }
            if (StepWatch != null && wasPlaced && !hidden && (d.drawn - drawnWas).magnitude > StepWatchOver)
                StepWatch($"{a.who} drawn {(d.drawn - drawnWas).magnitude:0.000} u in {dt * 1000f:0} ms: jump {jump} (wasHidden {d.wasHidden}, snapAll {snapAll}, inTent {inTent}) pos step {(d.pos - prev).magnitude:0.000} target gap {(target - d.pos).magnitude:0.000} playing {playing} paired {paired} camp {camping}/{campMoves} toddling {toddling} kind {a.kind} at {a.place.kind} moving {a.moving}");
            if (!jump) inst = (d.drawn - drawnWas).magnitude / dt; // the legs follow the doll drawn: one still easing back to its plan walks there
            d.speed = Mathf.Lerp(d.speed, inst, dt > 0f ? 1f - Mathf.Exp(-dt * 10f) : 1f);
            d.placed = true;

            if (d.speed > WalkStarts) d.walking = true; else if (d.speed < WalkStops) d.walking = false;
            // 2026-11-23 (the stump clip): a use's seated part is a seat, never walking legs: the climb's last speed (still over WalkStops for a
            // tenth of a second) drew the walk without the seat's lift, so the kid dipped to the ground between climbing up and sitting
            if (camping && !campPart.poseWalking && campPart.style is DollStyle.Sit or DollStyle.SortBasket or DollStyle.EatMeal) d.walking = false;
            bool walking = d.walking && !rackNow && !laundryNow && !(camping && (campPart.step || campPart.glide)); // #917: a camp glide; #700: the carry's legs are part of the beat's pose; #705: the side step along the cord too; B86: a use's own step
            MPlace.End();
            var style = DollMotion.StyleOf(a.kind);
            if (style == DollStyle.HangWash && !laundryNow) style = DollStyle.Hang; // #705: no line here (the weaver's cloth at the workshop): the old hanging mime
            // #362: a crouched creep (0.1 u/s) is faster than the walk threshold, but it is a stalk, not a walk
            bool keepsHunchStyle = hunting && (a.hunt is HuntPhase.Stalk or HuntPhase.Strike or HuntPhase.Bolt or HuntPhase.PullSpear or HuntPhase.PickUp or HuntPhase.HoldUp
                || DeerBeats.Crouched(a.hunt)); // #426
            if (walking && !inTent && style != DollStyle.Hop && !keepsHunchStyle) style = a.kind == ActivityKind.RunOver || (stage == LifeStage.Kid && a.kind == ActivityKind.Play) ? DollStyle.Run : DollStyle.Walk;
            if (tentWalk && !hidden) style = DollStyle.Walk; // #698: asleep or indoors by the plan but still out in the open: a walk, not a vanish
            if (hidden) style = DollStyle.Hidden;
            if (!walking && !hidden) style = BerryMotion.Retarget(style, a.kind, a.place.kind); // #361: berries and roots you can see
            if (playing) style = playCue.style; // #358
            if (camping) style = walking && campMoves && !campPart.carried && campPart.style != DollStyle.Hidden /* #930 */ ? (campPart.run ? DollStyle.Run : DollStyle.Walk) : campPart.style; // #692; #694: a kid riding a dog is carried (no steps)
            else if (!walking && a.kind == ActivityKind.Cook && a.place.kind == PlaceKind.Fire && meals.HasFire && (!meals.PotHot || meals.CampPot)) style = meals.PotHot ? DollStyle.Stand : DollStyle.Sit; // #692 (B30.e): no pot on: the cook sits by the fire; #1101: between two stirs they stand by the pot (the stir is a scene)
            if (d.atTower && !walking) style = d.towerStyle; // #404
            if (toddling) style = DollStyle.Toddle; // 2026-11-06: it toddles, walking or not
            if (started && !walking) style = startCue.style; // #656/#677: the scene's pose (stand, set down, pick up)
            if (HideReason != null && style == DollStyle.Hidden && !hidden && stage != LifeStage.Baby && (target - d.pos).sqrMagnitude > 0.5f * 0.5f) HideReason($"{a.who} drawn Hidden {(target - d.pos).magnitude:0.00} u short of its target: walking {walking} speed {d.speed:0.000} inTent {inTent} jump {jump} moving {a.moving} enRoute {a.enRoute} kind {a.kind} at {a.place.kind} hour {now.hour:0.00} drawn {d.drawn} pos {d.pos} target {target} timeScale {timeScale}"); // #698 diagnosis
            if (SleeperShown != null && a.kind == ActivityKind.Sleep && !a.moving && style != DollStyle.Hidden) SleeperShown($"{a.who} asleep but drawn {style}: walking {walking} speed {d.speed:0.00} hidden {hidden} playing {playing} paired {paired} toddling {toddling} started {started} tower {d.atTower} drawn {d.drawn} target {target} slot {a.slot}"); // #696 diagnosis
            if (!walking && !hidden && !started && style == DollStyle.Lift && a.kind == ActivityKind.Prepare && a.place.kind == PlaceKind.Stash && a.prop == LifeProp.Basket) style = DollStyle.SortBasket; // sign-off 2026-11-14
            if (!walking && !hidden && !started && style == DollStyle.SitWeave && a.prop == LifeProp.Hide) style = DollStyle.Mend; // sign-off 2026-11-14: a bedroll mended
            // #656/#677: hungry, shown, never punished: now and then someone stops and looks up at the sky
            if (!started && !walking && !hidden && !hunting && !playing && !paired && !camping && HungryLook != null && style is DollStyle.Stand or DollStyle.Talk or DollStyle.Pick && HungryLook(a.who, time)) style = DollStyle.LookUp;
            if (paired && !walking && pairEv.kind != PairKind.WalkTogether) style = pairEv.takerSeated && pairCue.index == 1 ? DollStyle.Sit : DollStyle.Stand; // #363: the beat is the whole pose (no seated knapper under a hand-over); #365: a bowl is handed to someone who stays seated
            else if (style == DollStyle.EatMeal && !walking && meals.Waiting(a.who.Key, time)) style = DollStyle.Sit; // #365 B9.b: sitting, hands in the lap, until the bowl comes round
            if (!a.moving && !a.partner.IsNone && a.kind is ActivityKind.Chat or ActivityKind.Court or ActivityKind.SitTogether or ActivityKind.Eat or ActivityKind.Visit)
            { d.mateKey = a.partner.Key; d.mateTime = time; } // #363: who they last stood with

            // Props.
            var (kind, slot) = PropOf(a.prop, a.PropSlot, a.kind, a.water);
            // #1069 (office-looks.md): in office time (a role beat, or the role's own work) an empty hand holds the office's thing
            if (kind == PropKind.None && v != null && v.look.office != Office.None && !hidden && (OfficeThingsAlways || OfficeTime(a))) (kind, slot) = PegDoll.OfficeProp(v.look.office);
            if (a.kind == ActivityKind.RingBell && CampLife.BellByRope && !camping) { kind = PropKind.None; if (style == DollStyle.Bell) style = DollStyle.Stand; } // #926 (B88.c): a town church rings by its rope (the beat), never the hand bell
            style = DollMotion.ToolStyle(style, a.kind, kind); // #401: weeding with a hoe is the hoe's swing
            // #360: the bucket comes up full at the start of the lift (the plan's block keeps the empty one until it walks home).
            if (kind == PropKind.BucketEmpty && a.kind == ActivityKind.FetchWater && !a.moving && a.end > a.start &&
                WaterBeats.Full(LifeClock.RealSecondsBetween(a.start, Mathf.Clamp(now.hour, a.start, a.end)), a.who.Key, a.slot))
                kind = a.water == WaterKind.Muddy ? PropKind.BucketMuddy : PropKind.Bucket;
            // #364: a fisher's block runs on its own seconds (the cheat's shift on top) and what is left of it: the bites, the yank, the end beat (FishBeats);
            // in the end beat the line is in and the last catch is held up on the stick.
            float fishS = 0f, fishLeft = 99f;
            bool fishNow = style == DollStyle.Fish && a.kind == ActivityKind.Fish && !a.moving && !hidden;
            bool spearNow = fishNow && a.prop == LifeProp.Spear; // #429 (B16.b): spearing in the shallows, not the line
            if (spearNow) fishNow = false;
            float fishRate = 1f;
            if (fishNow || spearNow)
            {
                float at = a.end > a.start ? Mathf.Clamp(now.hour, a.start, a.end) : a.start;
                fishS = LifeClock.RealSecondsBetween(a.start, at) + (spearNow ? SpearFishingView.ShiftOf(a.who.Key) : FishingView.ShiftOf(a.who.Key));
                fishLeft = a.end > a.start ? LifeClock.RealSecondsBetween(at, a.end) : 99f;
                fishRate = spearNow ? SpearFishingView.RateOf(a.who.Key) : FishingView.RateOf(a.who.Key); // #429: slower bites near the fish floor
                if (spearNow ? SpearBeats.HoldsFish(a.who.Key, fishS, fishLeft, fishRate) : FishBeats.HoldsFish(a.who.Key, fishS, fishLeft, fishRate)) (kind, slot) = (PropKind.Fish, PropSlot.Hand);
            }
            if (hunting) (kind, slot) = HuntProp(a, kind, slot);   // #362: the spear leaves the hand; the catch is lifted up
            if (a.kind == ActivityKind.Eat && kind == PropKind.None && !walking && style == DollStyle.EatMeal) (kind, slot) = (PropKind.Bowl, PropSlot.Hand); // #365 B9.a: the meal's bowl (a berry snack at a bush is TasteBerry, not this style)
            if (!camping && meals.CampPot && a.kind == ActivityKind.Cook && a.place.kind == PlaceKind.Fire && !walking) kind = PropKind.None; // #1101: the ladle is the pot's
            if (poking && pokeSince > -0.05f) (kind, slot) = (PropKind.Stick, PropSlot.Hand); // #365 B9.c
            if (paired && pairCue.propMode == 1) (kind, slot) = (pairCue.prop, pairCue.slot); // #363: the handed thing is in exactly one pair of hands
            if (camping) (kind, slot) = (campPart.prop, campPart.slot); // #692
            if (playing && !(kind == PropKind.Stick && playGame is TagGame)) kind = PropKind.None; // #358: the group's ball is the director's; a stick is kept for tag
            if (playing && playCue.stick) { kind = PropKind.Twig; slot = PropSlot.Hand; } // #359: the stick duel (batch 2: a short twig)
            if (!started && !hunting && !playing && !paired && !camping) (kind, slot) = NewStartProp(a, kind, slot, walking); // #656/#677: dry grass and twigs, a fallen branch
            if (!walking && !started && !hunting && !playing && !paired && !camping) // sign-off 2026-11-14 (ChoreBeats): what each hand-work move holds
            {
                if (style == DollStyle.FeedFire) (kind, slot) = ChoreBeats.FeedHolds(ChoreBeats.Clock(ChoreBeats.FeedBeat, time + d.phase, a.pace))
                    ? (plannerSim != null && plannerSim.FireStage == CampFireStage.Logs ? PropKind.Log : PropKind.Tinder, PropSlot.Arms) : (PropKind.None, PropSlot.Hand); // a log for the log fire
                else if (style == DollStyle.ScrapeHide) (kind, slot) = (PropKind.Scraper, PropSlot.Hand);
                else if (style == DollStyle.SortBasket) (kind, slot) = (PropKind.Basket, PropSlot.Hand); // in the left hand (HoldInLeft), the right sorts
                else if (style == DollStyle.Mend) (kind, slot) = (PropKind.Pelt, PropSlot.Front);
            }
            if (started) (kind, slot) = (startCue.prop, startCue.slot); // #656/#677: the scene says what they carry
            if (!camping && kind is PropKind.Bucket or PropKind.BucketEmpty && plannerSim != null && a.who.Key == plannerSim.SpoutBucketUserId) // the scenes say their own (B80.c, the watering uses)
                kind = kind == PropKind.Bucket ? PropKind.SpoutBucket : PropKind.SpoutBucketEmpty; // #722 (2.1): the tinkerer's crooked bucket, in their hand
            if (StagedLook != null && !hunting && !camping && !paired && !playing && !started && !Camp.CheatHolds(a.who.Key)) StagedLook(a, walking, ref style, ref kind, ref slot); // S-ritual
            if (v.propKind != kind || v.propSlot != slot || (kind != PropKind.None && v.prop == null)) v.SetProp(kind, slot);
            v.HoldInLeft(BerryMotion.BasketInLeft(style) || kind is PropKind.Bowl or PropKind.BowlEmpty); // #361: the right hand picks, the basket rides in the left; #365: so does the meal's bowl

            // Facing: along the walk, else the partner, the ring's centre, the work or the water.
            float want = d.yaw;
            if (jump || dt <= 0f) d.velocity = Vector2.zero;
            else d.velocity = Vector2.Lerp(d.velocity, (d.drawn - drawnWas) / dt, 1f - Mathf.Exp(-dt * VelocityRate));
            d.dbgYawBy = "keep"; d.dbgFace = face ?? new Vector2(float.NaN, float.NaN); // #858: which rule turned them, and to what
            if (playing) { d.dbgYawBy = "play"; if ((face.Value - d.pos).sqrMagnitude > 1e-5f) want = Yaw(d.pos, face.Value); } // #358: the game says what they face, running or not
            else if (paired && !walking && face.HasValue) { d.dbgYawBy = "pair"; if ((face.Value - d.pos).sqrMagnitude > 1e-5f) want = Yaw(d.pos, face.Value); } // #363
            // #858 (feedback: a fisher fished facing away from the pond): a doll creeping too slowly for a heading (still "walking" by the
            // stop/start band) faces what it does, as one standing does; it used to keep whatever way it last faced
            else if (walking && !((hunting || tenting) && huntFace.HasValue) && d.velocity.sqrMagnitude > 0.05f * 0.05f) { d.dbgYawBy = "walk"; want = Yaw(Vector2.zero, d.velocity); }
            else
            {
                if (camping && campPart.face != default && face.HasValue) { d.dbgYawBy = "camp"; if ((face.Value - d.pos).sqrMagnitude > 1e-5f) want = Yaw(d.pos, face.Value); } // #789 tester (2026-11-27): a camp scene says what each one faces; the planner's partner turned the seated elder and partner to each other, 89 degrees off the scene's facing
                else if (!a.partner.IsNone && dolls.TryGetValue(a.partner.Key, out var p) && p.placed && (p.pos - d.pos).sqrMagnitude < 0.6f * 0.6f && p.pos != d.pos)
                {
                    d.dbgYawBy = "partner " + a.partner.Key;
                    want = Yaw(d.pos, p.pos);
                    // #767: a fisher talking keeps the rod over the water: the shoulders turn a little toward the partner, no more (the head is part of the body mesh, so it cannot turn alone)
                    if (fishNow && face.HasValue && (face.Value - d.pos).sqrMagnitude > 1e-5f) want = FishBeats.ChatYaw(Yaw(d.pos, face.Value), want);
                }
                else if (face.HasValue && (face.Value - d.pos).sqrMagnitude > 1e-5f) { d.dbgYawBy = "face"; want = Yaw(d.pos, face.Value); }
            }
            // 2026-11-06: a carer standing near their toddler when it plops turns to it and bends (ToddleFollow.CarerPose below).
            Vector2? bendTo = null;
            if (!a.carrying.IsNone && a.carryOnFoot && !walking && !paired && !playing && style == DollStyle.Stand && ToddleFollow.PlopSince(a.carrying.Key, time) >= 0f
                && dolls.TryGetValue(a.carrying.Key, out var tod) && tod.placed && (tod.drawn - d.drawn).sqrMagnitude < ToddleFollow.BendReach * ToddleFollow.BendReach)
            { bendTo = tod.drawn; if ((tod.drawn - d.pos).sqrMagnitude > 1e-5f) want = Yaw(d.pos, tod.drawn); }
            if (gazing)
            {   // #494: the Keeper is there: face the camera from here (they converge a little), lazily
                var toCam = camPlane - d.pos;
                if (toCam.sqrMagnitude > 1e-4f) want = Yaw(d.pos, camPlane);
            }
            d.gaze = dt > 0f ? Mathf.MoveTowards(d.gaze, gazing ? 1f : 0f, dt / 0.8f) : (gazing ? 1f : 0f);
            // nearly stopped in a crowd, a body doesn't spin. #791: by the slower of the smoothed speed and this frame's: the smoothed one lags, so a
            // walker slowing to a crawl a few frames into a walk still turned at the walk's 300°/s on the spot
            float most = walking || a.moving ? Mathf.Lerp(SlowTurn, MostTurn, Mathf.Min(d.speed, inst) / FaceFrom) : MostTurn;
            d.yaw = dt > 0f ? d.yaw + Mathf.Clamp(Mathf.DeltaAngle(d.yaw, want) * (1f - Mathf.Exp(-dt * (gazing ? GazeTurnRate : TurnRate))), -most * dt, most * dt) : want;

            // Pose: the apprentice copies the master a beat late (§4).
            float phase = time + d.phase - (a.copiesPartner ? 0.35f : 0f);
            d.poseClock = phase; // #361
            if (!a.partner.IsNone && !a.copiesPartner && a.kind is ActivityKind.Chat or ActivityKind.Argue) phase += a.who.Key < a.partner.Key ? 0f : 0.65f;
            int steps = ActivityInfo.LoopSteps(a.kind);
            // #92: a story told once (the lens look, the tap-back's knocks) runs on real seconds into the activity.
            float since = a.end > a.start ? LifeClock.RealSecondsBetween(a.start, Mathf.Clamp(now.hour, a.start, a.end)) : 0f;
            bool holds = kind != PropKind.None && kind != PropKind.Mask; // a mask is worn, the hands stay free
            // #192: a baby in the arms holds them the way a load does; on the back it rides, and the hands stay on the work.
            bool babyArms = !a.carrying.IsNone && !a.carryOnBack && !a.carryOnFoot && !holds;
            d.stride = Mathf.Repeat(d.stride + DollMotion.Cadence(playing ? playCue.under : style, d.speed) * Mathf.PI * dt, Mathf.PI * 2f);
            if (paired && pairEv.kind == PairKind.WalkTogether && pairCue.index == 1 && dolls.TryGetValue(pairEv.group.KeyOf(0), out var strideLead)) d.stride = strideLead.stride; // #363: strides in step
            float tipSince = 0f;
            if (style == DollStyle.TipBasket) // #361: the tip plays from the moment the doll stands still at the pile, not from the plan's start
            {
                if (d.drew != DollStyle.TipBasket) d.tipStart = time;
                tipSince = since = time - d.tipStart;
            }
            var pose = playing ? playGame.PoseOf(playIx, time, phase, d.stride, d.speed, out _) : DollMotion.Evaluate(style, phase, style == DollStyle.Chop ? a.pace * (0.9f + 0.2f * Hash01(a.who.Key, 6)) : a.pace /* #573: each chopper has their own tempo, so two at one tree never strike together */, a.step, steps, babyArms ? PropSlot.Arms : slot, holds || babyArms, d.speed, a.progress, since, laundryNow ? clothCount : a.count, d.stride); // #358; #705: the line's cloths
            if (rackNow) RackMoveBeats.Apply(ref pose, rackPlan, rackRole, rackSince, d.stride, holds); // #700 (B27)
            // sign-off 2026-11-14 (2nd run): a bedroll mended by the fire is laid out there for the rest of the session
            if (d.drew == DollStyle.Mend && style != DollStyle.Mend && !jump && plannerSim != null && plannerSim.State.era == Era.Camp && planner.FirePoint(out float bfx, out float bfz)) CampBedrolls.Lay(new Vector2(bfx, bfz)); // #854: camp only
            if (style != d.drew)
            {
                d.blendFrom = d.pose;
                d.blendT = pose.hidden || pose.lying || d.pose.hidden || d.pose.lying || jump ? BlendSeconds : 0f;
                d.drew = style;
            }
            if (d.blendT < BlendSeconds)
            {
                d.blendT += dt;
                pose = DollMotion.Blend(d.blendFrom, pose, Mathf.SmoothStep(0f, 1f, d.blendT / BlendSeconds));
            }
            float stabSince = float.NaN, stabFar = 0f; // #1092
            if (hunting && deerPlan != null)
            {   // #426 (B13): the deer hunt's beats: the crouch and the lead's point, the stalk, the shot, the kneel, the tie, the pole carry
                var stalkNow = default(HuntStalk.Now);
                if (a.hunt == HuntPhase.DeerStalk) stalkNow = HuntStalk.Sample(since, deerPlan.freezeA, deerPlan.freezeB);
                DeerBeats.Apply(ref pose, a.hunt, since, stalkNow, deerRole, d.stride, walking);
            }
            else if (hunting)
            {
                var stalkNow = default(HuntStalk.Now);
                if (a.hunt == HuntPhase.Stalk && huntPlan != null) stalkNow = HuntStalk.Sample(since, huntPlan.freezeA, huntPlan.freezeB);
                if (a.hunt == HuntPhase.Strike && huntPlan != null && huntPlan.pokes)
                {   // #1092 (B97): too near for a throw: the stab, as far out as the rabbit (or the ground beside it) is
                    stabSince = since;
                    stabFar = new Vector2(huntPlan.landX - d.pos.x, huntPlan.landZ - d.pos.y).magnitude / Mathf.Max(0.1f, v.scale * dollZoomScale * d.size);
                    HuntBeats.PokePose(ref pose, since, stabFar);
                }
                else DollMotion.Hunt(ref pose, a.hunt, a.progress, since, stalkNow);
            }
            StagedPose?.Invoke(a, v, ref pose); // #370: a staged moment's one-shot beats (a cheer, a bow, the lift, the ring)
            if (RitualPose != null && !camping && !Camp.CheatHolds(a.who.Key)) RitualPose(a, walking, d.stride, ref pose); // S-ritual: the ritual's own beats
            LifePose?.Invoke(a, v, ref pose); // #427: a placed-life scene's beats (the kid holding still, the "shh", a point)
            NestPose?.Invoke(a, v, ref pose); // #709: the kids' look and the gatherer's take at the nest (NestView)
            DogPose?.Invoke(a, v, ref pose); // #694 B56.a: the hunter's whistle before and the pat after (CampLife.Dogs)
            if (poking) MealBeats.Poke.Apply(ref pose, pokeSince); // #365 B9.c: up from the sit, the stick into the fire, back down
            if (camping && campPart.pose != null && (!walking || campPart.poseWalking || !campMoves)) campPart.pose(ref pose, campInto, campPart.Len); // #692
            if (toddling) ToddleFollow.ToddlerPose(ref pose, a.who.Key, time); // 2026-11-06: the plop
            else if (bendTo.HasValue) ToddleFollow.CarerPose(ref pose, a.carrying.Key, time);
            if (a.kind == ActivityKind.FetchWater) // #360: the draw (kneel, dip, lift) at the water; the heavy walk home with the full bucket
            {
                if (style == DollStyle.DrawWater) WaterBeats.Apply(ref pose, since, a.who.Key, a.slot);
                else if (style == DollStyle.Walk && a.moving) WaterBeats.Heavy(ref pose, d.stride);
            }
            if (fishNow) FishBeats.Apply(ref pose, fishS, a.who.Key, fishLeft, fishRate); // #364
            else if (spearNow) SpearBeats.Apply(ref pose, fishS, a.who.Key, fishLeft, fishRate); // #429 (B16.b)
            if (a.kind == ActivityKind.HangFish && style == DollStyle.Hang && !a.moving && !hidden) RackSmokeBeats.HangAndFan(ref pose, since); // #429 (B16.c): the fish up one at a time, then the fan
            // #363 B7: the pair beats lie over the pose the loop drew.
            if (paired) PairStage.Apply(pairEv, pairCue.index, time, ref pose, d.stride);
            if (paired && pairCue.index == 0 && PairStage.HeartDue(pairEv, time)) ShowMeDirector.Instance?.Chatter.Heart(a.who.Key, 1.6f); // visit loop: a heart over the carer as the arms close
            else if (style == DollStyle.Talk && !a.partner.IsNone && a.kind is ActivityKind.Chat or ActivityKind.Court or ActivityKind.Visit
                     && dolls.TryGetValue(a.partner.Key, out var chatMate) && chatMate.placed && (chatMate.pos - d.pos).sqrMagnitude < 0.6f * 0.6f)
            {
                // The listener nods on the talker's beats, the talker turns an open hand, the last 1.2 s are a shared laugh; one clock for the pair.
                float left = LifeClock.RealSecondsBetween(Mathf.Clamp(now.hour, a.start, a.end), a.end);
                PairBeats.Talk(ref pose, PairBeats.TalkAt(a.who.Key, a.partner.Key, time, left), Desync.Of(a.who.Key, 363).amp, holds);
            }
            else if (style == DollStyle.Walk && (WalkMates(d, a, time, dt) || d.mateHold > 0f))
                PairBeats.WalkTogether(ref pose, d.mateLead, time, d.stride, PairBeats.PairSeed(a.who.Key, d.mateKey), Mathf.SmoothStep(0f, 1f, d.mateHold), d.mateLean);
            else d.mateHold = 0f;
            // #676 (tester): no opaque HitFx puff at each stir any more (it read as a lid or a dumpling at close zoom): the pot's own soft steam rises all the time
            if (!walking && !camping && a.place.kind == PlaceKind.SupperTable && a.place.index != 1 && style is DollStyle.EatMeal or DollStyle.Sit && SupperBench(a.slot)) pose.lift += PropGeo.SeatLift(PropGeo.BenchTop); // #986: on the long table's bench
            if (d.gaze > 0f && !pose.lying) pose.lean -= GazeHeadUp * d.gaze; // #494: the head tilts up a little more toward the camera
            d.pose = pose;
            v.gameObject.SetActive(!pose.hidden);
            // B90 fix (owner 2026-12-07): a camp use's part may fit the doll under a lintel; the size eases while seen, is there at once while hidden
            // #935: and the shared fit-under rule: under a door or a roof of the scene's place (CampRoof) the doll is fitted to it where it stands
            d.size = PegDoll.EaseSize(d.size, camping ? PegDoll.SizeToFit(Headroom.FitNow(campPart, d.pos, pose.lift), v.scale * dollZoomScale, campPart.fitDeep, PegDoll.DressedTopOf(v.look)) : 1f, pose.hidden || d.wasHidden, dt);
            bool struck = d.hitEdge.Step(pose.hidden ? 0f : pose.hit); // #355
            if (pose.hidden) return;
            v.SetBaby(!a.carrying.IsNone && !a.carryOnFoot, a.carryOnBack);
            float s = v.scale * d.size;
            var yawQ = Quaternion.Euler(0, d.yaw + pose.yaw, 0);
            var ground = new Vector3(d.drawn.x, (Box != null ? Box.SurfaceHeight(d.drawn.x, d.drawn.y) : land.Height(d.drawn.x, d.drawn.y)) + (d.atTower ? d.towerLift : 0f), d.drawn.y); // #404: up the tower
            if (playing && playCue.sink > 0f && KidPlay.PondLevel(out float pondY)) ground.y = pondY - playCue.sink; // #359: wading, jumped in
            if (spearNow && (d.drawn - target).sqrMagnitude < 0.03f * 0.03f && KidPlay.PondLevel(out float spearY)) ground.y = Mathf.Min(ground.y, spearY - SpearBeats.Sink * v.scale * dollZoomScale); // #429: knee-deep
            d.grassHide = Mathf.MoveTowards(d.grassHide, hunting && (a.hunt is HuntPhase.Stalk or HuntPhase.Strike or HuntPhase.ToCatch or HuntPhase.PickUp or HuntPhase.HoldUp or HuntPhase.CarryBack || DeerBeats.Crouched(a.hunt)) ? 1f : 0f, dt / 0.35f);
            // t3-hunt: the catch's phases (walk to it, lift, hold up, carry home) flatten a wider patch than the stalk does
            if (d.grassHide > 0f) GrassHide.Add(peopleRoot.TransformPoint(ground), d.grassHide, hunting && a.hunt is HuntPhase.ToCatch or HuntPhase.PickUp or HuntPhase.HoldUp or HuntPhase.CarryBack ? GrassHide.WideRadius : GrassHide.Radius);
            var tilt = pose.lying ? Quaternion.Euler(90f, 0, 0) : Quaternion.Euler(-pose.lean, 0, pose.roll);
            var feet = ground + yawQ * (pose.offset * s) + Vector3.up * pose.lift; // B3 tester fixes: a seat's lift is the thing's height, not scaled
            {   // B3 tester fixes: a pose's own step (a hop's little circle, a lean) never takes the feet into the fire or onto a thing
                var fp = new Vector2(feet.x, feet.z); var was = fp;
                KeepOutAll(d, ref fp);
                feet.x += fp.x - was.x; feet.z += fp.y - was.y;
            }
            v.transform.SetLocalPositionAndRotation(feet, yawQ * tilt);
            float zs = (toddling ? dollZoomScale * ToddleFollow.ToddlerScale : dollZoomScale) * d.size; // 2026-11-06: the little one is littler than a kid; B90 fix: d.size
            v.transform.localScale = new Vector3(zs, pose.squash * zs, zs);
            v.ApplyArms(pose);
            if (!float.IsNaN(stabSince)) v.AimSpear(HuntBeats.PokeSpearUp(stabSince, stabFar), pose.lean); // #1092
            if (style == DollStyle.TipBasket) BasketTip?.Invoke(a.who, v, tipSince); // #361: every frame of the tip (BerryPickView pours the berries)
            Vector3 fishLine = default;
            if (spearNow)
            {   // #429 (B16.b): the spear's point aimed down at the water (up with a catch); the strike lands a reach out, on the water
                v.AimSpear(SpearBeats.SpearUp(fishS, a.who.Key, fishLeft, fishRate), pose.lean);
                float level = KidPlay.PondLevel(out float spearLevel) ? spearLevel : Land.WaterY;
                var yq = Quaternion.Euler(0, d.yaw, 0);
                fishLine = peopleRoot.TransformPoint(new Vector3(ground.x, level, ground.z) + (yq * Vector3.back * SpearBeats.StrikeReach + yq * Vector3.right * SpearBeats.StrikeSide) * (s * dollZoomScale));
                Spearing?.Invoke(a.who, v, fishS, fishLeft, fishLine);
            }
            if (fishNow)
            {   // #364: the line's end, on the water, a rod's reach out along the way the fisher faces: the splash is there and the fish leaves from there
                float level = KidPlay.PondLevel(out float pondLevel) ? pondLevel : Land.WaterY;
                var fwd = Quaternion.Euler(0, d.yaw, 0) * Vector3.back;
                fishLine = peopleRoot.TransformPoint(new Vector3(ground.x, level, ground.z) + fwd * (FishBeats.LineReach * s * dollZoomScale));
                // #618: on the ice the line goes down through the fisher's own hole
                if (a.kind == ActivityKind.Fish && IceView.Instance != null && IceView.Instance.OnIce(new Vector2(ground.x, ground.z)) && IceStand(plannerSim, a.slot, out _, out var iceHole, FishBeats.LineReach * s * dollZoomScale) && iceHole.HasValue)
                    fishLine = peopleRoot.TransformPoint(new Vector3(iceHole.Value.x, IceView.Instance.IceY, iceHole.Value.y));
                Fishing?.Invoke(a.who, v, fishS, fishLeft, fishLine);
            }
            if (struck && !camping /* the user's review of #692 part 1: a camp use fires its own effects (a kid's plan at the pond splashed at the fire) */)
            {   // #355; #362: a throw's hit is the spear coming down, so the puff is where it lands, not at the hand; #364: a yank's is the line's end
                var hitAt = hunting && a.hunt == HuntPhase.Strike && huntPlan != null
                    ? peopleRoot.TransformPoint(HuntStage.LandPoint(huntPlan, (hx, hz) => Box.SurfaceHeight(hx, hz)))
                    : fishNow || spearNow ? fishLine : WorkHitPoint.HitPoint(v);
                WorkHit?.Invoke(a.who, a.place, poking ? (pokeBig ? DollStyle.PokeFireBig : DollStyle.PokeFire) : style, hitAt); // #365: the poke's sparks
            }
        }

        // ---------------------------------------------------------------- #363: pairs

        /// <summary>True when this walker and the one they last stood talking with leave together: both walking, near, the same way. <paramref name="lead"/>
        /// is the one whose right side faces the other (the other walks at their right hand).</summary>
        bool Mates(Doll d, in PersonActivity a, float time, out float side, out Doll mate)
        {
            side = 0f; mate = null;
            if (time - d.mateTime > 120f || !dolls.TryGetValue(d.mateKey, out mate) || mate.mateKey != a.who.Key || time - mate.mateTime > 120f) return false;
            if (!mate.placed || !mate.walking || (mate.pos - d.pos).sqrMagnitude > 0.45f * 0.45f) return false;
            if (d.velocity.sqrMagnitude < 0.0025f || mate.velocity.sqrMagnitude < 0.0025f) return false;
            var h = d.velocity.normalized;
            if (Vector2.Dot(h, mate.velocity.normalized) < 0.8f) return false;
            side = Vector2.Dot(mate.pos - d.pos, new Vector2(h.y, -h.x)); // > 0: the mate is at this one's right hand (this one leads)
            return true;
        }

        /// <summary>#363 walking together, eased (#791): the hold comes on and off over <see cref="MateHoldSeconds"/>, the side is kept until the
        /// mate is clearly on the other one, the lean follows the side over <see cref="MateLeanSeconds"/>, and the later of the two falls into the
        /// other's stride by catching up, not by a jump of the legs. True while they walk together.</summary>
        bool WalkMates(Doll d, in PersonActivity a, float time, float dt)
        {
            bool on = Mates(d, a, time, out float side, out var mate);
            if (on)
            {
                if (d.mateHold <= 0f) d.mateLead = side > 0f;
                else if (d.mateLead ? side < -MateSwapSide : side > MateSwapSide) d.mateLead = !d.mateLead;
                if (a.who.Key > d.mateKey) // strides in step (a pair is exempt from the neighbours rule): the later one catches up, a step at most
                    d.stride = Mathf.Repeat(d.stride + Mathf.Clamp(Mathf.DeltaAngle(d.stride * Mathf.Rad2Deg, mate.stride * Mathf.Rad2Deg) * Mathf.Deg2Rad, -Mathf.PI * dt, Mathf.PI * dt), Mathf.PI * 2f);
            }
            EaseMates(ref d.mateHold, ref d.mateLean, on, d.mateLead, dt);
            return on;
        }

        /// <summary>A hunter takes the spear (the hunt's TakeSpear step): if a toolmaker is knapping near, they walk it over and hand it across.
        /// Once per hunt plan; squeezed into what is left of the step.</summary>
        void HandSpear(Doll hunter, in PersonActivity a, float time)
        {
            int key = a.who.Key;
            if (huntPlan == null || (spearHanded.TryGetValue(key, out var done) && done == huntPlan)) return;
            spearHanded[key] = huntPlan;
            int best = -1; float bestD = PairStage.MaxHandOverReach * PairStage.MaxHandOverReach;
            foreach (var kv in dolls)
            {
                var o = kv.Value;
                if (kv.Key == key || o.act.kind != ActivityKind.Knap || !o.placed || o.pose.hidden || PairStage.TryCue(kv.Key, time, out _, out _)) continue;
                float dd = (o.pos - hunter.pos).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = kv.Key; }
            }
            if (best < 0) return;
            float window = LifeClock.RealSecondsBetween(now.hour, Mathf.Max(now.hour, huntStep.end));
            var ev = PairStage.HandOver(PairBeats.PairSeed(best, key) ^ (int)now.day, time, best, key, dolls[best].pos, hunter.pos, PropKind.Spear, window);
            if (ev == null) return;
            ev.cutAt = time + window + 0.2f;
            PairStage.Add(ev);
        }

        /// <summary>Debug (#363): "Hand over now" / "Walk together now" / "Hug now": the two nearest people on view play the pair beat.</summary>
        public static string DebugPair(PairKind kind)
        {
            var pv = Find();
            return pv == null ? "no people" : pv.StagePair(kind);
        }

        string StagePair(PairKind kind)
        {
            float time = poseClock;
            int ka = 0, kb = 0; float best = float.MaxValue;
            foreach (var x in dolls)
                foreach (var y in dolls)
                {
                    if (x.Key >= y.Key) continue;
                    Doll p = x.Value, q = y.Value;
                    if (!p.placed || !q.placed || p.pose.hidden || q.pose.hidden || p.view == null || q.view == null) continue;
                    if (PairStage.TryCue(x.Key, time, out _, out _) || PairStage.TryCue(y.Key, time, out _, out _)) continue;
                    float dd = (p.pos - q.pos).sqrMagnitude;
                    if (dd < best) { best = dd; ka = x.Key; kb = y.Key; }
                }
            if (best == float.MaxValue) return "pairs: need two people on view";
            Doll a = dolls[ka], b = dolls[kb];
            int seed = PairBeats.PairSeed(ka, kb) ^ (int)now.day;
            PairEvent ev;
            switch (kind)
            {
                case PairKind.HandOver:
                    ev = PairStage.HandOver(seed, time, ka, kb, a.pos, b.pos, PropKind.Spear, 0f, 3f);
                    break;
                case PairKind.WalkTogether:
                {
                    var mid = (a.pos + b.pos) * 0.5f;
                    var toMid = -mid; // toward the middle of the box, so they stay on the ground
                    if (toMid.sqrMagnitude < 0.09f) toMid = new Vector2(1f, 0f);
                    var heading = toMid.normalized;
                    var right = new Vector2(heading.y, -heading.x);
                    bool aLead = Vector2.Dot(b.pos - a.pos, right) > 0f; // whoever has the other on the right leads
                    ev = PairStage.WalkTogether(seed, time, aLead ? ka : kb, aLead ? kb : ka, aLead ? a.pos : b.pos, heading, 7f);
                    break;
                }
                default:
                    ev = PairStage.Hug(seed, time, ka, kb, a.pos, b.pos, true, b.view.scale < a.view.scale * 0.9f);
                    break;
            }
            if (ev == null) return "pairs: too far apart";
            PairStage.Add(ev);
            return $"pairs: {kind} with {ka} and {kb}";
        }

        // ---------------------------------------------------------------- #283: the hunt

        /// <summary>Where a hunter (or the kid who follows) is now, from the hunt plan's own coordinates (box units), and what they face
        /// (the rabbit while they stalk). False when the plan has no step for them now.</summary>
        bool HuntSpot(in PersonActivity a, out float x, out float z, out Vector2? face)
        {
            x = z = 0f; face = null;
            deerPlan = null;
            if (!planner.HuntStepAt(a.who, now, out var st, out var plan)) { huntPlan = null; return DeerSpot(a, out x, out z, out face); }
            huntStep = st; huntPlan = plan;
            float x0 = st.x0, z0 = st.z0, x1 = st.x1, z1 = st.z1;
            bool startOpen = st.phase is HuntPhase.ToFire or HuntPhase.KidFollow, endOpen = st.phase is HuntPhase.Return or HuntPhase.KidBack;
            if (startOpen && !planner.Positions.TryGetPosition(st.from, out x0, out z0)) { x0 = plan.fireX; z0 = plan.fireZ; }
            if (endOpen && !planner.Positions.TryGetPosition(st.to, out x1, out z1)) { x1 = plan.fireX; z1 = plan.fireZ; }
            float f = Mathf.Clamp01((now.hour - st.start) / Mathf.Max(1e-4f, st.end - st.start));
            if (st.phase == HuntPhase.Stalk)   // #362: seven creeping steps and the freezes, the same clock the rabbit sits up on
                f = HuntStalk.Sample(LifeClock.RealSecondsBetween(st.start, Mathf.Max(st.start, now.hour)), plan.freezeA, plan.freezeB).fraction;
            var p = Vector2.Lerp(AtFire(plan, x0, z0, a.who.Key), AtFire(plan, x1, z1, a.who.Key), f);
            x = p.x; z = p.y;
            if (st.phase == HuntPhase.Strike && plan.pokes) face = new Vector2(plan.landX, plan.landZ); // #1092: where the point goes
            else if (st.faceRabbit) face = new Vector2(plan.targetX, plan.targetZ);
            else if (st.phase == HuntPhase.HoldUp) face = new Vector2(plan.holdX + HuntOpen.CamX, plan.holdZ + HuntOpen.CamZ); // t3-hunt: the catch is held up to the camera side (the camp is where the camera looks, and the kid runs over)
            else if (st.faceSpear) face = new Vector2(plan.landX, plan.landZ);
            else if (st.phase is HuntPhase.TakeSpear or HuntPhase.Skin or HuntPhase.Cook) face = new Vector2(plan.fireX, plan.fireZ);
            return true;
        }

        /// <summary>#426: where a deer hunter is now, from the deer hunt's own coordinates, and what they face (the deer from the crouch to the
        /// shot and over it, the fire for the bow and the pole, the arrow they pull, the set-down spot).</summary>
        bool DeerSpot(in PersonActivity a, out float x, out float z, out Vector2? face)
        {
            x = z = 0f; face = null;
            if (!planner.DeerHuntStepAt(a.who, now, out var st, out var plan)) return false;
            huntStep = st; deerPlan = plan; deerRole = plan.hunters.IndexOf(a.who);
            float x0 = st.x0, z0 = st.z0, x1 = st.x1, z1 = st.z1;
            if (st.phase == HuntPhase.ToFire && !planner.Positions.TryGetPosition(st.from, out x0, out z0)) { x0 = x1; z0 = z1; }
            if (st.phase == HuntPhase.Return && !planner.Positions.TryGetPosition(st.to, out x1, out z1)) { x1 = x0; z1 = z0; }
            float f = Mathf.Clamp01((now.hour - st.start) / Mathf.Max(1e-4f, st.end - st.start));
            if (st.phase == HuntPhase.DeerStalk) f = HuntStalk.Sample(LifeClock.RealSecondsBetween(st.start, Mathf.Max(st.start, now.hour)), plan.freezeA, plan.freezeB).fraction;
            x = Mathf.Lerp(x0, x1, f); z = Mathf.Lerp(z0, z1, f);
            if (st.faceRabbit) face = new Vector2(plan.targetX, plan.targetZ);
            else if (st.phase is HuntPhase.DeerTakeBow or HuntPhase.DeerTakePole) face = new Vector2(plan.fireX, plan.fireZ);
            else if (st.phase == HuntPhase.DeerPullArrow) face = new Vector2(plan.landX, plan.landZ);
            else if (st.phase == HuntPhase.DeerSetDown) face = new Vector2(plan.setX, plan.setZ);
            else if (st.phase == HuntPhase.DeerWait && st.prop != Prop.None && !st.moving && now.hour >= plan.landHour) face = new Vector2(plan.targetX, plan.targetZ);
            return true;
        }

        /// <summary>#284: where a tent builder (or the kid who watches) is now, from the raising plan's coordinates, and what they face
        /// (the frame while they take a load, the lot while they raise it).</summary>
        bool TentSpot(in PersonActivity a, out float x, out float z, out Vector2? face)
        {
            x = z = 0f; face = null;
            if (!planner.TentStepAt(a.who, now, out var st, out var plan)) return false;
            float x0 = st.x0, z0 = st.z0, x1 = st.x1, z1 = st.z1;
            if (st.phase == TentPhase.ToFrame && !planner.Positions.TryGetPosition(st.from, out x0, out z0)) { x0 = x1; z0 = z1; }
            if (st.phase == TentPhase.Return && !planner.Positions.TryGetPosition(st.to, out x1, out z1)) { x1 = x0; z1 = z0; }
            float f = Mathf.Clamp01((float)((now.Absolute - plan.StartAbsolute - st.start) / Mathf.Max(1e-4f, st.end - st.start)));
            var p = Vector2.Lerp(new Vector2(x0, z0), new Vector2(x1, z1), f);
            x = p.x; z = p.y;
            if (st.phase is TentPhase.TakeLoad) face = new Vector2(plan.frameX, plan.frameZ);
            else if (st.phase is TentPhase.Raise or TentPhase.Stand or TentPhase.KidWatch or TentPhase.KidCheer) face = new Vector2(plan.lotX, plan.lotZ);
            return true;
        }

        /// <summary>#362: what the hunter holds now. The spear is in the hand until the throw releases it, and again once it is pulled out
        /// of the ground; a catch is held up in the hand (not over the shoulder) from the moment it is lifted.</summary>
        (PropKind, PropSlot) HuntProp(in PersonActivity a, PropKind kind, PropSlot slot)
        {
            if (deerPlan != null) return DeerBeats.PropOf(a.hunt, kind, slot); // #426
            float since = a.end > a.start ? LifeClock.RealSecondsBetween(a.start, Mathf.Clamp(now.hour, a.start, a.end)) : 0f;
            switch (a.hunt)
            {
                case HuntPhase.Strike: if (!(huntPlan != null && huntPlan.pokes) && !HuntBeats.SpearInHand(a.hunt, since)) return (PropKind.None, PropSlot.Hand); break;
                case HuntPhase.PullSpear: if (huntPlan != null && now.hour < huntPlan.takeHour) return (PropKind.None, PropSlot.Hand); break;
                case HuntPhase.PickUp: if (huntPlan != null && now.hour >= huntPlan.takeHour) return (PropKind.Rabbit, PropSlot.Hand); break;
                case HuntPhase.HoldUp: return (PropKind.Rabbit, PropSlot.Hand);
            }
            return (kind, slot);
        }

        /// <summary>A point on the fire itself becomes a spot on the ring round it, so nobody stands in the flames.</summary>
        static Vector2 AtFire(HuntPlan plan, float x, float z, int key)
        {
            float dx = x - plan.fireX, dz = z - plan.fireZ;
            if (dx * dx + dz * dz > 0.05f * 0.05f) return new Vector2(x, z);
            float ang = Hash01(key, 283) * Mathf.PI * 2f;
            return new Vector2(plan.fireX + Mathf.Cos(ang) * 0.34f, plan.fireZ + Mathf.Sin(ang) * 0.34f);
        }

        /// <summary>#189: from the planned point to the drawn one: the walker's offset eases toward what the crowd presses (it fades when
        /// nothing does), a point in a solid slides out to its rim, and the doll follows a moment behind at no more than a walking pace, so a
        /// change of side is a walk and a corner a curve (#203).</summary>
        /// <summary>2026-11-23 (the user on the stump clip: "while up they go down then up again"): the plan walks this person, for the crowd. A
        /// camp use that holds them (sat on the stump, the boat) is where they are, whatever their own day says: when the plan turned to a walk
        /// mid-sit, the crowd eased the two kids apart (0.07 u, under Personal), the drawn doll moved, read as walking and dropped off the seat.</summary>
        bool PlanWalks(in PersonActivity a) => a.moving && !(Camp != null && Camp.Busy(a.who.Key));

        void StepDrawn(Doll d, in PersonActivity a, bool jump, bool hidden, Vector2 prev, float inst, float dt)
        {
            // The way the plan walks, settling over a moment: a corner of the route turns the sidestep with it, not in one frame.
            bool walks = PlanWalks(a);
            if (!walks || jump || hidden || dt <= 0f) d.heading = Vector2.zero;
            else d.heading = Vector2.Lerp(d.heading, (d.pos - prev) / dt, 1f - Mathf.Exp(-dt * HeadingRate));
            float px = 0f, pz = 0f;
            if (d.crowdIndex >= 0 && !jump && !hidden) crowd.Push(d.crowdIndex, out px, out pz);
            if (jump || hidden) d.offset = Vector2.zero;
            else if (walks) CrowdAvoid.Ease(ref d.offset.x, ref d.offset.y, px, pz, dt);
            else d.offset = Vector2.MoveTowards(d.offset, Vector2.zero, DrawnSlack * dt); // arrived: back onto their spot at a stroll, off whatever the walk brushed
            var wanted = d.pos + d.offset;
            if (Box.land.IsWater(wanted.x, wanted.y)) wanted = d.pos; // eased aside, never into the pond
            if (hidden) { d.drawn = wanted; return; }
            KeepOutAll(d, ref wanted);
            if (jump) { d.drawn = wanted; return; }
            CrowdAvoid.Follow(ref d.drawn.x, ref d.drawn.y, wanted.x, wanted.y, (inst + DrawnSlack) * dt, dt);
            KeepOutAll(d, ref d.drawn);
        }

        /// <summary>#779: every circle the crowd keeps people out of now (the stash, a sleeping dog, the choices' things, the fires): x, z, radius.
        /// A story scene keeps its spots clear of them, so nobody is pushed off the spot the scene gave them (and into the next person).</summary>
        public void SolidCircles(List<Vector3> into)
        {
            foreach (var s in solids) into.Add(new Vector3(s.x, s.z, s.r));
            foreach (var s in propSolids) into.Add(new Vector3(s.x, s.z, s.r));
            foreach (var s in fireSolids) into.Add(new Vector3(s.x, s.z, s.r));
        }

        /// <summary>B3 tester fixes: out of the solids (the stash, a sleeping dog), out of every choice thing but the one this person's use seats
        /// them on, and last out of the fire (at FireKeep; the feeder at the flames' 0.2), so a thing beside the fire never pushes anyone in.</summary>
        void KeepOutAll(Doll d, ref Vector2 p)
        {
            CrowdAvoid.KeepOut(ref p.x, ref p.y, solids, d.heading.x, d.heading.y);
            if (d.footKeep) CrowdAvoid.KeepOut(ref p.x, ref p.y, footSolids, d.heading.x, d.heading.y); // tester p9: out of the stalls, the wells, the homes
            if (d.bodyKeep) foreach (var b in bodyBoxes) CrowdAvoid.KeepOutBox(ref p.x, ref p.y, b.cx, b.cz, b.hx, b.hz, b.yaw, d.heading.x, d.heading.y); // tester 2026-12-07: out of the trade buildings' walls
            if (d.enterProp != -2)
                for (int i = 0; i < propSolids.Count; i++)
                {
                    if (propSolidOf[i] == d.enterProp) continue;
                    oneSolid[0] = propSolids[i];
                    CrowdAvoid.KeepOut(ref p.x, ref p.y, oneSolid, d.heading.x, d.heading.y);
                }
            for (int i = 0; i < fireSolids.Count; i++)
            {
                var f = fireSolids[i];
                oneSolid[0] = d.atFlames ? new Solid(f.x, f.z, CrowdAvoid.FireRadius) : f;
                CrowdAvoid.KeepOut(ref p.x, ref p.y, oneSolid, d.heading.x, d.heading.y);
            }
            if (d.sceneKeep > 0f) { oneSolid[0] = new Solid(d.sceneFire.x, d.sceneFire.y, d.sceneKeep); CrowdAvoid.KeepOut(ref p.x, ref p.y, oneSolid, d.heading.x, d.heading.y); } // #441 Pass 5: the white wolf's ring, last
        }

        /// <summary>Tester 2026-12-07: a trade piece's body boxes in the box's frame (<see cref="Pieces.TradeBody"/>'s rectangles turned and moved
        /// to the lot): x, z middle and half sizes; the yaw is the lot's.</summary>
        public static void TradeBodyBoxes(PieceData pc, List<Vector4> into)
        {
            Pieces.TradeBody(pc.kind, pc.era, pc.houseSet, pc.houseLook, pc.w, pc.d, pc.seed, pc.kind == PieceKind.Workshop ? Pieces.TradeOf(pc) : Pieces.Trade.Weaver, into);
            var q = Quaternion.Euler(0f, pc.yaw, 0f);
            for (int i = 0; i < into.Count; i++)
            {
                var r = into[i];
                var c = q * new Vector3(r.x, 0f, r.y);
                into[i] = new Vector4(pc.x + c.x, pc.z + c.z, r.z, r.w);
            }
        }

        /// <summary>#441 Pass 5: <paramref name="p"/> moved out to <paramref name="r"/> from <paramref name="c"/> when inside it.</summary>
        static Vector2 OutOfRing(Vector2 p, Vector2 c, float r)
        {
            float x = p.x, z = p.y;
            LifePlanner.PushOut(ref x, ref z, c.x, c.y, r);
            return new Vector2(x, z);
        }

        /// <summary>B3 tester fixes: a spot within <paramref name="r"/> of a fire's middle, moved out to that ring (the way it lay from the fire;
        /// at the very middle, toward the front glass).</summary>
        Vector2 OutOfFire(Vector2 p, float r)
        {
            foreach (var f in fireSolids)
            {
                var c = new Vector2(f.x, f.z); var dv = p - c; float m = dv.magnitude;
                if (m >= r) continue;
                p = c + (m > 1e-4f ? dv / m : Vector2.down) * r;
            }
            return p;
        }

        /// <summary>Tests (B3 tester fixes): the fires' middles this frame.</summary>
        public void FireMiddles(List<Vector2> into) { into.Clear(); foreach (var f in fireSolids) into.Add(new Vector2(f.x, f.z)); }
        /// <summary>Tests: the choice thing this person may step onto now (-1 none, -2 any: a staged moment's spot).</summary>
        public int EnterPropOf(int key) => dolls.TryGetValue(key, out var d) ? d.enterProp : -1;
        /// <summary>Tests: the person feeds the fire now (kneels at the flames, signed off 2026-11-14).</summary>
        public bool AtFlames(int key) => dolls.TryGetValue(key, out var d) && d.atFlames;

        /// <summary>Where in the place this person stands (rule 6: one doll per slot) and what they face there.</summary>
        /// <summary>#862: the town's market plaza standing now (null: none, or no settlement).</summary>
        AquariumCiv.Sim.Settle.Lot PlazaLot() => plannerSim != null && plannerSim.Settlement != null ? plannerSim.Settlement.Plaza() : null;

        /// <summary>#923 [est]: the mourners' fan at the graves: its spread (radians, about 150 degrees) and its radius from the graves' spot.</summary>
        public const float MournFan = 2.6f, MournR = 0.12f;
        /// <summary>#923: the graves lie about this far in from the mourners' spot (the faces turn to them).</summary>
        public const float MournGraves = AquariumCiv.Sim.Settle.ChurchLooks.MournOut + 0.07f;

        Vector2 SlotSpot(Doll d, PersonActivity a, Vector2 spot, out Vector2? face)
        {
            face = null;
            countAt.TryGetValue(a.place, out int count);
            count = Mathf.Max(1, count);
            float h = Hash01(a.place.GetHashCode(), 11) * Mathf.PI * 2f;
            switch (a.place.kind)
            {
                case PlaceKind.Tower when d.atTower: // #404
                    face = d.towerFace;
                    return d.towerAt;
                case PlaceKind.Glass:
                {
                    // #190: a loose group, some closer, some behind, a few turned to each other; the wary (stage 1) keep a step
                    // back, the kids press right up. The group's seed lasts the day, so the spots stay put while they stand there.
                    var n = GlassNormal(planner.GlassSide);
                    var along = new Vector2(-n.y, n.x);
                    float back = a.kind is ActivityKind.GazeWary or ActivityKind.LookUpWary or ActivityKind.WaveWary ? 0.16f
                        : a.kind is ActivityKind.SitOut ? 0.06f : -0.09f; // the kids' noses on the glass
                    var stand = GlassSpots.Spot(unchecked(a.place.GetHashCode() * 31 + (int)now.day), a.slot, a.who.Key);
                    var p = spot + along * stand.along - n * (back + stand.depth);
                    float cos = Mathf.Cos(stand.turn), sin = Mathf.Sin(stand.turn);
                    face = p + n * cos + along * sin;
                    return p;
                }
                case PlaceKind.Prop when a.kind == ActivityKind.Pray:
                {
                    // fb4 #566: a small arc on the camera's side of the pole, kneeling, facing it: the Keeper sees their backs and the pole beyond.
                    var cam = Camera.main;
                    var box = Box;
                    Vector2 toCam = new Vector2(0f, -1f);
                    if (cam != null)
                    {
                        var cp = box != null ? box.transform.InverseTransformPoint(cam.transform.position) : cam.transform.position;
                        var v = new Vector2(cp.x - spot.x, cp.z - spot.y);
                        if (v.sqrMagnitude > 1e-6f) toCam = v.normalized;
                    }
                    const float PrayR = 0.28f, PrayStep = 0.17f;
                    int k = a.slot;
                    float off = ((k + 1) / 2) * ((k & 1) == 1 ? 1f : -1f) * PrayStep / PrayR;
                    float ang = Mathf.Atan2(toCam.y, toCam.x) + off;
                    face = spot;
                    return spot + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * PrayR;
                }
                case PlaceKind.Plaza: // #862 (B84.0): the stallholders behind their counters, the shoppers inside the U looking at the goods
                {
                    var plz = PlazaLot();
                    if (plz == null) goto case PlaceKind.Market;
                    var stalls = SimLayout.PlazaStallSpots(plannerSim.Settlement, plz, SimLayout.StallsFor(plannerSim.State.population, plz));
                    var stl = stalls[Mathf.Abs(a.slot) % stalls.Count];
                    var front = new Vector2(-Mathf.Sin(stl.yaw * Mathf.Deg2Rad), -Mathf.Cos(stl.yaw * Mathf.Deg2Rad)); // the counter's customer side
                    if (a.kind == ActivityKind.MindStall)
                    {
                        // #979: a plaza with fewer stall spots than stallholders: the second at a counter stands beside the first, not on them
                        int share = Mathf.Abs(a.slot) / stalls.Count;
                        var along = new Vector2(-front.y, front.x);
                        face = stl.at + front;
                        return stl.at - front * MarketScenes.BehindCounter + along * (share == 0 ? 0f : ((share & 1) == 1 ? 0.12f : -0.12f) * ((share + 1) / 2));
                    }
                    // a shopper: before a counter (the stall for this slot), a little to one side when two share it
                    int row = Mathf.Abs(a.slot) / stalls.Count;
                    var side = new Vector2(-front.y, front.x);
                    face = stl.at;
                    return stl.at + front * (MarketScenes.BeforeCounter + row * 0.06f) + side * ((row & 1) == 1 ? 0.07f : 0f);
                }
                case PlaceKind.Relic:
                case PlaceKind.Prop: // #371: round the thing a choice left, the same ring
                {
                    // #92: round the relic (the crumb, the doll's post, the tripod, the pulled weeds), a little back from it.
                    float r = 0.2f + Mathf.Max(0, count - 6) * 0.02f;
                    float ang = h + a.slot * Mathf.PI * 2f / Mathf.Max(count, 6);
                    face = spot;
                    return spot + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                }
                case PlaceKind.Remembering when a.place.index == 1 && planner.Positions.TryGetPosition(Place.Land(PlaceKind.Remembering, 2), out float chX, out float chZ):
                {
                    // #923: the churchyard: the plan's spot is just outside the church lot beside its graves (ChurchLooks.MournLocal); the
                    // mourners stand in a fan round it on the open side, away from the church's middle, facing the graves. A ring round
                    // the graves would stand in the church's walls.
                    var away = spot - new Vector2(chX, chZ);
                    var awayDir = away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.down;
                    float baseAng = Mathf.Atan2(awayDir.y, awayDir.x);
                    int n = Mathf.Max(count, 5);
                    float ang = baseAng + (a.slot - (n - 1) * 0.5f) * (MournFan / (n - 1));
                    float r = MournR + Mathf.Max(0, count - 6) * 0.015f;
                    face = spot - awayDir * MournGraves;
                    return spot + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                }
                case PlaceKind.SupperTable when plannerSim != null && AquariumCiv.Sim.Settle.SupperTable.For(plannerSim, out var supper):
                {
                    // #986 (B93.c): the cook at the stand; everyone else on the benches by slot (from the head, both sides), the overflow round the foot
                    if (a.place.index == 1)
                    {
                        AquariumCiv.Sim.Settle.SupperTable.CookSpot(supper, out float cx, out float cz);
                        face = new Vector2(supper.standX, supper.standZ);
                        return new Vector2(cx, cz);
                    }
                    AquariumCiv.Sim.Settle.SupperTable.Seat(supper, Mathf.Max(0, a.slot), out float sx, out float sz, out float fx, out float fz, out _);
                    face = new Vector2(fx, fz);
                    return new Vector2(sx, sz);
                }
                case PlaceKind.Fire:
                case PlaceKind.Green:
                case PlaceKind.Remembering:
                case PlaceKind.Market:
                case PlaceKind.ChurchSquare: // #861: the church square, a ring on its middle
                {
                    // A ring facing the middle; more people widen it a little.
                    float r = a.place.kind switch { PlaceKind.Fire => 0.3f, PlaceKind.Remembering => 0.2f, _ => 0.36f } + Mathf.Max(0, count - 8) * 0.015f;
                    // #861 (B83.0): the green's grass edge, round the town's paving (some warm evenings the small groups sit there)
                    if (a.place.kind == PlaceKind.Green && a.place.index == AquariumCiv.Life.LifePlanner.GrassEdgeIndex && plannerSim != null)
                        r = AquariumCiv.Sim.TownSquare.EdgeR(plannerSim.State.population) + Mathf.Max(0, count - 12) * 0.01f;
                    float ang = h + a.slot * Mathf.PI * 2f / Mathf.Max(count, 8); // fixed spacing up to 8, so arrivals don't shift the ring
                    face = spot;
                    return spot + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                }
            }
            if (a.place.kind == PlaceKind.Stash && planner.Positions.TryGetPosition(CampStash.Pile, out float pileX, out float pileZ))
            {
                // #150: a fan on the fire's side of the pile, turning round it as more come, facing it: a load is set down, not walked over.
                var pile = new Vector2(pileX, pileZ);
                var toFire = spot - pile;
                float start = toFire.sqrMagnitude > 1e-6f ? Mathf.Atan2(toFire.y, toFire.x) : 0f;
                int row = a.slot / StashFan, k = a.slot % StashFan;
                float r = CampStash.PileExtent + StashStandOff + row * SlotSpots.Gap;
                float ang = start + ((k + 1) / 2) * ((k & 1) == 1 ? 1f : -1f) * SlotSpots.Gap / r;
                face = pile;
                return pile + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            }
            if (a.place.IsBuilding && lotOfBuilding.TryGetValue(a.place.buildingId, out var lot) && !lot.open &&
                lot.kind != LotKind.Farm && lot.kind != LotKind.Pasture && lot.kind != LotKind.Orchard)
            {
                // At a door: a half-ring outside it, facing the building (the sawyer at the mill, the server at the tavern).
                var centre = new Vector2(lot.x, lot.z);
                // B86.e: a house look with an open woodpile: the chopper's block stands at the pile's end (the first at it)
                if (a.place.kind == PlaceKind.Home && d.homeRank == 0 && SlotSpots.SpotFor(a.kind, a.start) == SlotSpots.HomeSpot.Block && Camp != null && Camp.HomeBlockAt(lot.x, lot.z, out var blockAt, out var blockFace)
                    && !UnderEaves(lot, blockAt)) // #979: a block under a neighbour's eaves: the yard spot below (it pulls back) instead
                { face = blockFace; return blockAt; }
                var outDir = (spot - centre).sqrMagnitude > 1e-6f ? (spot - centre).normalized : Vector2.down;
                float baseAng = Mathf.Atan2(outDir.y, outDir.x);
                var (dx, dz) = a.place.kind == PlaceKind.Home ? SlotSpots.Home(SlotSpots.SpotFor(a.kind, a.start), d.homeRank, baseAng, BlockSide(lot, spot, baseAng)) // #200: at most two at the door, the rest in the yard
                    : SlotSpots.Door(a.slot, baseAng); // a fan outside the door, no two closer than SlotSpots.Gap
                var at = spot + new Vector2(dx, dz);
                // #979: a yard spot under another building (both sides of the door shut, the spot out front taken by a neighbour's barn):
                // it comes back toward the door until it is clear (the door itself is always open ground)
                if (a.place.kind == PlaceKind.Home && UnderEaves(lot, at))
                    for (int k = 1; k <= 5 && UnderEaves(lot, at); k++) at = Vector2.Lerp(spot + new Vector2(dx, dz), spot, k / 5f);
                // #986 (PeopleViewTests): a door fan's spot on closed ground (a neighbour's lot, the market plaza beside the tavern): the nearest
                // open spot round the door, an arm's gap from the fan's other spots
                else if (a.place.kind != PlaceKind.Home && a.slot > 0 && plannerSim?.Settlement is AquariumCiv.Sim.Settle.Settlement sst && DoorSpotClosed(sst, at))
                    at = OpenDoorSpot(sst, a.place, spot, baseAng, a.slot, at);
                // #200: at home they look out over the town. Facing their own wall, a sitter or a chopper looks as if they're building it.
                face = a.place.kind == PlaceKind.Home ? at + (at - centre).normalized : centre;
                return at;
            }
            if (a.place.kind == PlaceKind.BushCell)
            {
                // P8 #288: at a real bush (a berry bush, the cell's centre): each picker at their own side of it, an arm's reach off, facing it.
                float ba = h + a.slot * 2.39996f;
                face = spot;
                return spot + new Vector2(Mathf.Cos(ba), Mathf.Sin(ba)) * (0.17f + 0.03f * (a.slot / 3));
            }
            // Open ground (a field, the woods, the pond): a loose spiral round the spot, facing it.
            float spread = a.place.kind is PlaceKind.Field or PlaceKind.Pasture or PlaceKind.Meadow or PlaceKind.Woods or PlaceKind.ForestEdge or PlaceKind.Bushes ? 0.2f : 0.12f;
            // #1010 (people-and-narrator B4): each step of a task out here is the next row: a short way over and back across the
            // ground (rows of 0.09), so the step shows as a few paces to the next spot, not a pose held for half a minute.
            if (spread > 0.12f && a.taskStep > 0 && a.Group is ActivityGroup.Work or ActivityGroup.Chore)
                spot += RowOver(h, a.taskStep);
            if (spread <= SlotSpots.Gap)
            {
                // A bare doorstep: rings round the spot, nobody closer than the gap.
                var (ox, oz) = SlotSpots.Open(a.slot, h);
                face = a.slot == 0 ? spot + new Vector2(Mathf.Cos(h), Mathf.Sin(h)) * 0.1f : spot;
                return spot + new Vector2(ox, oz);
            }
            if (a.slot == 0) { face = spot + new Vector2(Mathf.Cos(h), Mathf.Sin(h)) * 0.1f; return spot; }
            float ga = h + a.slot * 2.39996f;
            face = spot;
            return spot + new Vector2(Mathf.Cos(ga), Mathf.Sin(ga)) * spread * Mathf.Sqrt(a.slot);
        }

        /// <summary>#1010: the next row for step <paramref name="step"/> of a task: across the ground (the place's own heading
        /// <paramref name="h"/>), back and forth over four rows; step 0 is where they stand now.</summary>
        static readonly int[] RowOf = { 0, 1, 2, 1, 0, -1 };
        public static Vector2 RowOver(float h, int step)
        {
            const float Row = 0.09f;
            int k = RowOf[step % RowOf.Length]; // over two rows and back past the first
            return new Vector2(-Mathf.Sin(h), Mathf.Cos(h)) * (k * Row);
        }

        static bool DoorSpotClosed(AquariumCiv.Sim.Settle.Settlement st, Vector2 q) { int c = SiteMap.CellAt(q.x, q.y); return c >= 0 && st.WalkCost(c) == 0; }

        /// <summary>#986: for door fan slot <paramref name="slot"/> whose own spot is on closed ground: the first open spot (from the fan's own radius
        /// outward, from its own angle round both ways) at least <see cref="SlotSpots.Gap"/> × 0.8 from every other slot's fan spot at that place.</summary>
        Vector2 OpenDoorSpot(AquariumCiv.Sim.Settle.Settlement st, Place place, Vector2 spot, float baseAng, int slot, Vector2 fallback)
        {
            countAt.TryGetValue(place, out int n);
            n = Mathf.Max(n, slot + 1);
            var own = fallback - spot;
            float r0 = Mathf.Max(SlotSpots.Gap, own.magnitude), a0 = Mathf.Atan2(own.y, own.x);
            for (int ring = 0; ring < 3; ring++)
                for (int k = 0; k <= 12; k++)
                    foreach (int sgn in k == 0 ? new[] { 1 } : new[] { 1, -1 })
                    {
                        float ang = a0 + sgn * k * (Mathf.PI / 12f), r = r0 + ring * SlotSpots.Gap;
                        var q = spot + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                        if (DoorSpotClosed(st, q)) continue;
                        bool near = false;
                        for (int j = 0; j < n && !near; j++)
                        {
                            if (j == slot) continue;
                            var (jx, jz) = SlotSpots.Door(j, baseAng);
                            near = (spot + new Vector2(jx, jz) - q).magnitude < SlotSpots.Gap * 0.8f;
                        }
                        if (!near) return q;
                    }
            return fallback;
        }

        /// <summary>#986: does supper slot <paramref name="slot"/> sit on a bench of the long table (false: the overflow, on the ground round its foot)?</summary>
        bool SupperBench(int slot) => plannerSim != null && AquariumCiv.Sim.Settle.SupperTable.For(plannerSim, out var t) && Mathf.Max(0, slot) < AquariumCiv.Sim.Settle.SupperTable.Rows(t) * 2;

        /// <summary>#150: carriers in one row round the pile before the next stands behind it.</summary>
        const int StashFan = 7;

        static bool InField(Place p) => p.kind is PlaceKind.Field or PlaceKind.Pasture;

        /// <summary>#92: out through the front glass (box-local x, z) for a <see cref="LifePlanner.GlassSide"/>.</summary>
        public static Vector2 GlassNormal(int side) => (side & 3) switch { 0 => Vector2.down, 1 => Vector2.right, 2 => Vector2.up, _ => Vector2.left };

        /// <summary>A slot that fell on a building's lot (a ring round the market running into a house) moves to the nearest
        /// walkable ground: round the same ring first, then closer to the middle. The spot itself if nothing is free.</summary>
        static readonly float[] Rings = { 1f, 1.4f, 0.75f, 1.8f, 0.5f };
        static readonly float[] FarRings = { 2.3f, 3f }; // batch 2

        Vector2 Standable(Vector2 p, Vector2 centre, bool offLots, bool noCloser = false, bool players = true)
        {
            var st = offLots && plannerSim != null ? plannerSim.Settlement : null;
            bool Free(Vector2 q)
            {
                if (!FreeOfPeople(q, players)) return false;
                if (!offLots) return true;
                foreach (var b in blockers) if ((b.c - q).sqrMagnitude < b.r * b.r) return false;
                if (st == null) return true;
                int c = SiteMap.CellAt(q.x, q.y);
                if (IceView.Instance != null && IceView.Instance.OnIce(q)) return true; // #618: standing on the ice
                return (c < 0 || st.WalkCost(c) > 0) && Clear(centre, q);
            }
            if (Free(p)) return p;
            var off = p - centre;
            float r = Mathf.Max(off.magnitude, Personal), a0 = Mathf.Atan2(off.y, off.x);
            foreach (float shrink in Rings)
                for (int k = 0; k <= 12 && (!noCloser || shrink >= 1f); k++) // #200: a yard spot never slides back to the door
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        float a = a0 + sgn * k * 15f * Mathf.Deg2Rad;
                        var q = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * shrink;
                        if (Free(q)) return q;
                    }
            // Batch 2: no standable spot clear of the lots: further out first, then still never on another doll (both fell back to the door: ADay "stacked").
            foreach (float far in FarRings)
                for (int k = 0; k <= 12; k++)
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        float a = a0 + sgn * k * 15f * Mathf.Deg2Rad;
                        var q = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Max(r, 0.2f) * far;
                        if (Free(q)) return q;
                    }
            foreach (float shrink in Rings)
                for (int k = 0; k <= 12; k++)
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        float a = a0 + sgn * k * 15f * Mathf.Deg2Rad;
                        var q = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * Mathf.Max(1f, shrink);
                        if (FreeOfPeople(q, players)) return q;
                    }
            return noCloser ? p : centre;
        }

        /// <summary>Batch 2: no still doll (and, with <paramref name="players"/>, no kid at play) within <see cref="Personal"/>.</summary>
        /// <summary>2026-11-24 (tester: two village kids at play fused into one body, 0.000-0.023 u apart for over a second): a spot within a body's
        /// width (<see cref="BodyGap"/>) of one already taken this frame is pushed out to that width, away from it (sideways when they coincide).</summary>
        /// <summary>#859 (feedback: two people on one spot by the pot): the cook's spot at the pot turns round it (same distance) to the nearest
        /// angle clear of everyone already standing this frame (<see cref="claimed"/>); it used to take its spot whoever stood there.</summary>
        Vector2 CookClear(Vector2 want, Vector2 pot, int others)
        {
            var off = want - pot;
            float r = off.magnitude;
            if (r < 1e-4f) return want;
            float a0 = Mathf.Atan2(off.y, off.x);
            for (int k = 0; k <= 8; k++)
                for (int sgn = 1; sgn >= -1; sgn -= 2)
                {
                    if (k == 0 && sgn < 0) continue;
                    float a = a0 + sgn * k * 0.35f; // ~20 degrees a step, both ways
                    var p = pot + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    bool free = true;
                    for (int i = 0; i < others && i < claimed.Count && free; i++) free = (claimed[i] - p).sqrMagnitude >= BodyGap * BodyGap; // the others' claims, not their own
                    if (free) return p;
                }
            return want;
        }

        static Vector2 Apart(Vector2 t, List<Vector2> taken, float gap = BodyGap)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                int near = -1; float nd = gap;
                for (int i = 0; i < taken.Count; i++) { float d = (taken[i] - t).magnitude; if (d < nd) { nd = d; near = i; } }
                if (near < 0) return t;
                var away = t - taken[near];
                away = away.sqrMagnitude > 1e-8f ? away.normalized : new Vector2(Mathf.Cos(pass * 2.4f), Mathf.Sin(pass * 2.4f));
                t = taken[near] + away * gap;
            }
            return t;
        }

        /// <summary>#791 (Village_NobodyStandsInsideAnybody: two drinkers stood on two others' tavern spots, the same pairs every run): a slot's
        /// spot takes every push it will get this frame before it is claimed: out of a held scene's ring and out of the fire's ring (a tavern by the
        /// fire has slots inside it), then a body's width from the spots taken. Claimed first and pushed after, it landed on a spot already taken.</summary>
        Vector2 SettleSlot(Vector2 t, Vector2 from, int self, bool outOfFire)
        {
            var t0 = t;
            for (int pass = 0; pass < 3; pass++)
            {
                var was = t;
                if (heldSpots.Count > 0) t = ApartFromHeld(t, self);
                if (outOfFire) t = OutOfFire(t, FireClear);
                t = Apart(t, claimed, BodySpots.BodyW);
                if ((t - was).sqrMagnitude < 1e-8f) break;
            }
            if (!Clear(from, t) && Clear(from, t0)) return FreeSpot(t0, from, self, outOfFire, null); // pushed behind a lot: one it can walk to
            return FreeSpot(t, from, self, outOfFire, null);
        }

        /// <summary>#791: <paramref name="t"/> if it is clear (out of the fire's ring when <paramref name="outOfFire"/>, a body's width from every
        /// spot claimed this frame but <paramref name="ignore"/>, out of every held scene's ring but its own), else the nearest clear spot round it
        /// (rings a body's width apart). Between a fire's ring and a taken spot the pushes undo each other: one pushes in, the other out onto it.</summary>
        Vector2 FreeSpot(Vector2 t, Vector2 from, int self, bool outOfFire, Vector2? ignore)
        {
            if (SpotClear(t, from, self, outOfFire, ignore, false)) return t; // where it already is: as the slot rules left it
            for (int ring = 1; ring <= 4; ring++)
            {
                bool found = false; Vector2 best = t; float bd = float.MaxValue;
                for (int k = 0; k < 12; k++)
                {
                    float ang = (k * 30f + ring * 15f) * Mathf.Deg2Rad;
                    var q = t + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (BodySpots.BodyW * ring);
                    if (outOfFire) q = OutOfFire(q, FireClear);
                    float dq = (q - t).sqrMagnitude;
                    if (dq < bd && SpotClear(q, from, self, outOfFire, ignore, true)) { best = q; bd = dq; found = true; }
                }
                if (found) return best;
            }
            return t;
        }

        /// <summary>#791: also walkable and reached straight from the place's middle <paramref name="from"/> (a doll that can't reach its spot
        /// waits at the middle, on whoever else waits there).</summary>
        bool SpotClear(Vector2 q, Vector2 from, int self, bool outOfFire, Vector2? ignore, bool reach)
        {
            var st = plannerSim != null ? plannerSim.Settlement : null;
            if (reach && st != null) { int cq = SiteMap.CellAt(q.x, q.y); if (cq >= 0 && st.WalkCost(cq) <= 0) return false; }
            if (reach) foreach (var bk in blockers) if ((bk.c - q).sqrMagnitude < bk.r * bk.r) return false;
            if (reach && !Clear(from, q)) return false;
            if (outOfFire) foreach (var f in fireSolids) if ((q - new Vector2(f.x, f.z)).sqrMagnitude < (FireClear - 1e-3f) * (FireClear - 1e-3f)) return false;
            float g2 = (BodySpots.BodyW - 1e-3f) * (BodySpots.BodyW - 1e-3f);
            foreach (var c in claimed) if (!(ignore.HasValue && c == ignore.Value) && (c - q).sqrMagnitude < g2) return false;
            float h2 = (HeldGap - 1e-3f) * (HeldGap - 1e-3f);
            foreach (var h in heldSpots) if (h.key != self && (h.at - q).sqrMagnitude < h2) return false;
            return true;
        }

        /// <summary>#779: <paramref name="t"/> pushed out of a body's width (<see cref="HeldGap"/>) of every held scene person's spot but its own.</summary>
        Vector2 ApartFromHeld(Vector2 t, int self)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                int near = -1; float nd = HeldGap;
                for (int i = 0; i < heldSpots.Count; i++) { if (heldSpots[i].key == self) continue; float dd = (heldSpots[i].at - t).magnitude; if (dd < nd) { nd = dd; near = i; } }
                if (near < 0) return t;
                var away = t - heldSpots[near].at;
                away = away.sqrMagnitude > 1e-8f ? away.normalized : new Vector2(Mathf.Cos(pass * 2.4f + self), Mathf.Sin(pass * 2.4f + self));
                t = heldSpots[near].at + away * HeldGap;
            }
            return t;
        }
        const float HeldGap = 0.09f;

        /// <summary>The least distance between two people's spots (the ADay test's "one doll per spot" is 0.05).</summary>
        const float BodyGap = 0.055f;

        bool FreeOfPeople(Vector2 q, bool players = true)
        {
            foreach (var o in claimed) if ((o - q).sqrMagnitude < Personal * Personal) return false;
            if (players) foreach (var o in playSpots) if ((o - q).sqrMagnitude < Personal * Personal) return false;
            return true;
        }

        /// <summary>Is the straight line between two points on walkable ground (no lot, no pond)? A line that starts on a
        /// lot (a market's middle) is checked from where it leaves it. True without a settlement.</summary>
        bool Clear(Vector2 a, Vector2 b)
        {
            var st = plannerSim != null ? plannerSim.Settlement : null;
            if (st == null) return true;
            bool Walkable(Vector2 q) { int c = SiteMap.CellAt(q.x, q.y); return c < 0 || st.WalkCost(c) > 0; }
            bool outside = Walkable(a);
            int n = Mathf.CeilToInt((b - a).magnitude / 0.04f);
            for (int i = 1; i < n; i++)
            {
                bool w = Walkable(Vector2.Lerp(a, b, i / (float)n));
                if (!outside) { outside = w; continue; }
                if (!w) return false;
            }
            return true;
        }

        /// <summary>#360: where someone kneels to draw water, and what they face: 0.06 u back from the real edge of the pond (the first dry point
        /// out from its middle, turned by the slot so two drawers stand apart), <see cref="PuddleStandOff"/> off a puddle's middle, or 0.1 u off the wet bed.</summary>
        /// <summary>#360 (batch 2): a drawn puddle reaches ~0.1 u from its cell's middle (EcoSurface.BuildPuddles: R up to 0.086, x1.2, a 0.015 nudge), so the drawer kneels just outside it, not in it.</summary>
        public const float PuddleStandOff = 0.13f;

        static Vector2 DrawStand(Land land, SimCore sim, PlaceKind kind, Vector2 spot, Vector2 slotSpot, int slot, out Vector2? face)
        {
            // #495: on a living land the pond is the eco water that is drawn, and it grows: stand on its dry edge, facing it (the fixed Land pond is not it)
            if (kind == PlaceKind.Pond && PondShore.NearestShore(sim, spot.x, spot.y, slot, out float shx, out float shz, out float fcx, out float fcz))
            {
                face = new Vector2(fcx, fcz);
                return new Vector2(shx, shz);
            }
            var water = kind == PlaceKind.Pond ? land.pond : spot;
            var dir = kind == PlaceKind.Pond ? land.centre - water : slotSpot - water;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
            dir.Normalize();
            float turn = ((slot + 1) / 2) * (slot % 2 == 1 ? 1f : -1f) * 0.45f; // radians
            float c = Mathf.Cos(turn), sn = Mathf.Sin(turn);
            dir = new Vector2(dir.x * c - dir.y * sn, dir.x * sn + dir.y * c);
            var edge = water;
            if (kind == PlaceKind.Pond) for (int i = 0; i < 200 && land.IsWater(edge.x, edge.y); i++) edge += dir * 0.02f;
            var stand = edge + dir * (kind == PlaceKind.Pond ? 0.06f : kind == PlaceKind.Puddle ? PuddleStandOff : 0.1f);
            face = stand - dir; // one step towards the water
            return stand;
        }

        /// <summary>#618: where an ice fisher sits on a frozen pond big enough (PondIce.FishingSpot, nearest the camp's fire, a hole each by
        /// the person's key) and the hole they face. False when nobody may be on the ice now.</summary>
        static bool IceStand(SimCore sim, int slot, out Vector2 sit, out Vector2? hole, float reach)
        {
            sit = default; hole = null;
            var ice = IceView.Instance;
            if (sim == null || ice == null || !ice.PeopleOnIce) return false;
            var g = sim.EcoGround;
            if (!AquariumCiv.Sim.Eco.PondIce.FishingSpot(sim, g.campX, g.campZ, ((slot % 5) + 5) % 5, out float sx, out float sz, out float hx, out float hz)) return false;
            // the fisher faces the hole, side-on to the camera, the rod's reach from it (so the line drops from the tip into the hole)
            var h = new Vector2(hx, hz);
            var side = new Vector2(sx - hx, sz - hz);
            side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector2.right;
            sit = h + side * Mathf.Clamp(reach, 0.05f, 0.2f); hole = h;
            if (!ice.OnIce(sit)) { sit = h - side * Mathf.Clamp(reach, 0.05f, 0.2f); }
            return ice.OnIce(sit);
        }

        static Vector2 Ashore(Land land, Vector2 p)
        {
            var dir = land.centre - p;
            if (dir.sqrMagnitude < 1e-6f) return p;
            dir.Normalize();
            for (int i = 0; i < 40 && land.IsWater(p.x, p.y); i++) p += dir * 0.03f;
            return p + dir * 0.03f;
        }

        /// <summary>#494: the activities in which someone looks out through the glass (and so at the camera): the look-ups, the kids pressing
        /// hands, the adults sitting facing it at dusk, a small wave; the gather is these at the Glass place. Nothing else turns to the camera.</summary>
        public static bool GazesAtCamera(ActivityKind k, PlaceKind place) => k switch
        {
            ActivityKind.LookAtGlass or ActivityKind.LookUpWary or ActivityKind.GazeWary or ActivityKind.PressHands or ActivityKind.WaveWary => true,
            ActivityKind.LookUp or ActivityKind.Gaze or ActivityKind.SitOut or ActivityKind.Wave => place == PlaceKind.Glass,
            _ => false,
        };

        Vector2 camPlane;

        /// <summary>#494: where the camera is on the ground plane, in the people's own (box-local) frame. False without a camera.</summary>
        public bool CameraPlanePoint(out Vector2 p)
        {
            p = default;
            var cam = Camera.main;
            if (cam == null || peopleRoot == null) return false;
            var l = peopleRoot.InverseTransformPoint(cam.transform.position);
            p = new Vector2(l.x, l.z);
            return true;
        }

        /// <summary>The yaw that turns the doll's front (local −z) from <paramref name="from"/> towards <paramref name="to"/>.</summary>
        static float Yaw(Vector2 from, Vector2 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 180f;
        }

        // ---------------- looks ----------------
        static int Seed(PersonRef who) => who.IsNotable ? 40000 + who.notableId * 13 : 9000 + who.crowdIndex;

        /// <summary>#1069 cheat "Office looks: dress notables": notable id → the office's look they wear (the role itself is unchanged).</summary>
        public static readonly Dictionary<int, Office> DressAs = new();
        /// <summary>#1069 cheat "Office looks: hold things": office-holders hold their office's thing whenever their hand is empty.</summary>
        public static bool OfficeThingsAlways;

        /// <summary>#1069 cheat: the living grown-up notables, nearest to the box's middle first, dressed in the offices in turn
        /// (chief, headman, lord, priest, miller, innkeeper, guildmaster, master builder, merchant, captain) to compare them side by side.</summary>
        public string DressNotablesInOffices()
        {
            DressAs.Clear();
            var ids = new List<int>();
            foreach (var kv in notables) if (kv.Value.alive && kv.Value.age >= 16f) ids.Add(kv.Key);
            ids.Sort();
            int o = 1;
            foreach (int id in ids) { if (o > (int)Office.Captain) break; DressAs[id] = (Office)o++; }
            return $"office looks: {DressAs.Count} notables dressed";
        }

        /// <summary>#1069: office time: a role beat (the round, the court, the bell, the night watch) or the role's own work (the mill, the
        /// site, the big stall), when the office-holder carries the office's thing.</summary>
        static bool OfficeTime(in PersonActivity a) =>
            a.source == ActivitySource.RoleBeat || a.kind is ActivityKind.Haggle or ActivityKind.Direct or ActivityKind.Inspect or ActivityKind.MillWork or ActivityKind.HoldCourt;

        static PegDoll.Look LookOf(PersonRef who, Notable n, string role, bool camp, bool kid)
        {
            var look = PegDoll.PickLook(Seed(who), camp, kid, -1);
            if (role != null)
            {
                look.role = true;
                look.accent = Palette.RoleAccent(role);
                if (!kid)
                {
                    // #1069 (office-looks.md): the office's own silhouette; no straw hat over it
                    look.office = PegDoll.OfficeOf(role);
                    look.tunic = PegDoll.OfficeTunic(look.office, look.tunic);
                    if (look.office != Office.None && look.hairStyle == 3) look.hairStyle = 0;
                }
            }
            else if (n != null && !kid)
                look.accent = Palette.Accents[(n.id * 7 + 3) % Palette.Accents.Length]; // a notable's thin sash (camp: headband)
            // Gold is the leader's (chief, headman, lord): nobody else wears it, so the leader is the one gold dot in the box.
            if (!look.role && look.accent == Palette.Accents[1]) look.accent = Palette.Accents[(Seed(who) & 1) == 0 ? 0 : 3];
            return look;
        }

        static uint LookSig(PegDoll.Look l, bool kid)
        {
            unchecked
            {
                uint h = 2166136261u;
                void Add(uint v) { h = (h ^ v) * 16777619u; }
                Add(kid ? 1u : 0u); Add(l.camp ? 1u : 0u); Add(l.role ? 1u : 0u); Add((uint)l.office);
                Add((uint)Mathf.RoundToInt(l.accent.r * 255f)); Add((uint)Mathf.RoundToInt(l.accent.g * 255f)); Add((uint)Mathf.RoundToInt(l.accent.b * 255f)); Add((uint)Mathf.RoundToInt(l.accent.a * 255f));
                return h;
            }
        }

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>The planner's prop (one of ~40) as one of the view's code-built props, and where it rides. Small things
        /// that wouldn't read at phone size (a mug, a flower, a bell) aren't drawn.</summary>
        public static (PropKind kind, PropSlot slot) PropOf(LifeProp prop, LifeSlot lifeSlot, ActivityKind activity, WaterKind water = WaterKind.None)
        {
            var slot = lifeSlot switch
            {
                LifeSlot.Head => PropSlot.Head,
                LifeSlot.Shoulder => PropSlot.Shoulder,
                LifeSlot.Back or LifeSlot.Pulled => PropSlot.Back,
                LifeSlot.Arms => PropSlot.Arms,
                LifeSlot.Rolled => PropSlot.Front,
                _ => PropSlot.Hand,
            };
            var kind = prop switch
            {
                LifeProp.Basket or LifeProp.Loaves => PropKind.Basket,
                LifeProp.Log => PropKind.Log,
                LifeProp.Goods or LifeProp.Cloth or LifeProp.Wool or LifeProp.Handcart => PropKind.Bundle,
                LifeProp.Hide => PropKind.Bundle,
                LifeProp.Broom => PropKind.Broom,
                LifeProp.Stick or LifeProp.Crook or LifeProp.Saw => PropKind.Stick,
                LifeProp.MeasuringRod => PropKind.MeasuringRod,
                // #92: the relics and the scholars' things
                LifeProp.Crumb => PropKind.Crumb,
                LifeProp.Mask => PropKind.Mask,
                LifeProp.Doll => PropKind.Doll,
                LifeProp.Sandal => PropKind.Sandal,
                LifeProp.Tripod => PropKind.Tripod,
                LifeProp.Lens => PropKind.Lens,
                LifeProp.Slate or LifeProp.Notebook => PropKind.Slate,
                LifeProp.Sheaf => PropKind.Sheaf,
                LifeProp.Lantern => PropKind.Lantern,
                LifeProp.Buckets => water == WaterKind.Muddy ? PropKind.BucketMuddy : PropKind.Bucket,
                LifeProp.EmptyBucket => PropKind.BucketEmpty,
                LifeProp.Sack or LifeProp.SeedBag => PropKind.Sack,
                LifeProp.Block => PropKind.Block,
                LifeProp.Barrel => PropKind.Barrel,
                LifeProp.Axe => PropKind.Axe,
                LifeProp.Spear => PropKind.Spear,
                LifeProp.Rabbit => PropKind.Rabbit, // #283
                LifeProp.Bow => PondLife.ArrowsWhite ? PropKind.BowFletched : PropKind.Bow, // #426; #428 (B15.b): white-tipped arrows at the grip from the day after the feathers
                LifeProp.Pole => PropKind.Pole,
                LifeProp.Pots or LifeProp.Honey => PropKind.Pot,
                LifeProp.Hoe or LifeProp.Scythe => PropKind.Hoe,
                LifeProp.Hammer or LifeProp.Hammerstone or LifeProp.Pick => PropKind.Hammer,
                LifeProp.FishStick => PropKind.Fish,
                LifeProp.FishBasket => PropKind.FishBasket, // #543
                LifeProp.Torch => PropKind.Stick, // #442: the burning stick (the flame: CampLife.Wolves)
                LifeProp.Thorns => PropKind.StickBundle,
                LifeProp.ScrapBowl => PropKind.Bowl,
                LifeProp.Rod => PropKind.Rod,
                LifeProp.Ball => PropKind.Ball, // #358: drawn (it fell to None)
                LifeProp.Mug => PropKind.Mug, // B86: the drinker's and the server's mug (it fell to None)
                _ => PropKind.None,
            };
            // Fit the slot to the mesh: a bundle rides on the back, buckets hang from the hand, a block is hugged.
            if (kind is PropKind.Basket or PropKind.FishBasket) slot = PropSlot.Hand; // #361: a basket is held in a hand (the left one while the right picks, PegDollView.HoldInLeft), never hugged: SlotOf says Arms
            else if (kind == PropKind.Bundle && slot != PropSlot.Shoulder) slot = PropSlot.Back;
            else if (kind is PropKind.Bucket or PropKind.BucketMuddy or PropKind.BucketEmpty or PropKind.SpoutBucket or PropKind.SpoutBucketEmpty) slot = PropSlot.Hand;
            else if (kind == PropKind.Block && slot == PropSlot.Hand) slot = PropSlot.Arms;
            else if (kind == PropKind.Barrel) slot = PropSlot.Front;
            else if (kind == PropKind.Ball) slot = PropSlot.Arms; // #358: hugged
            else if (kind == PropKind.Slate && activity == ActivityKind.WriteDown) slot = PropSlot.Arms; // hugged, the hand writes
            if (activity == ActivityKind.Harvest && prop == LifeProp.Scythe) kind = PropKind.None; // #401: the crop is picked by hand (DollStyle.Pick); a scythe drawn as a hoe flailed blade-over with the reaching arm
            return (kind, slot);
        }

        /// <summary>Is this person's doll walking (on a route, or gliding into its slot)?</summary>
        readonly Dictionary<int, Vector2> pins = new();
        readonly Dictionary<int, Vector2> lookAt = new();

        /// <summary>#282: turn this person (while they stand) to face a spot (box units); the first rabbit's sign sets it for whoever points.</summary>
        public void LookAt(PersonRef who, Vector2 at) => lookAt[who.Key] = at;
        public void ClearLookAt(PersonRef who) => lookAt.Remove(who.Key);

        // ---------------------------------------------------------------- #358: kids' play (KidPlayDirector)
        KidPlayDirector kidPlay;
        /// <summary>#358: the play groups (tag, ball, the rabbit chase, the ring dance) and the panel's play cheats.</summary>
        public KidPlayDirector KidPlay => kidPlay ??= new KidPlayDirector(this);
        /// <summary>#367: the clock the play groups and pair beats run on (real seconds of posing), for the background-life director.</summary>
        public float PoseClock => poseClock;
        internal Land LandForPlay => Box != null ? Box.land : null;

        /// <summary>Batch 2 (#358): how many points of a ring of radius <paramref name="r"/> round <paramref name="c"/> (and its middle) fall on a
        /// building's lot, so a play group can pick open ground (its kids ran through the houses: ADay "inside a lot").</summary>
        /// <summary>Play-lots fix: a game's target (tag's flee area, the ball's circle, a chase, a hide spot, the woods ring) never stands in a
        /// building's lot: a target that falls in one slides to the nearest open ground (toward the group's spot first).</summary>
        Vector2 PlayOffLots(Vector2 p, Vector2 toward)
        {
            var st = plannerSim != null ? plannerSim.Settlement : null;
            if (st == null) return p;
            var ice = IceView.Instance; // #618: the frozen pond is open ground for the kids' slide
            bool InLot(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && st.WalkCost(c) == 0 && !(ice != null && ice.OnIce(new Vector2(x, z))); }
            var dir = toward - p;
            var q = OpenGround.Nudge(p.x, p.y, InLot, dir.x, dir.y);
            return new Vector2(q.x, q.z);
        }

        /// <summary>#770: is a point inside a building's footprint (or the water)? The frozen pond counts as open (the kids slide on it). Null: no settlement.</summary>
        internal System.Func<float, float, bool> FootprintBlocked()
        {
            var raw = LifePlanner.FootprintBlocked(plannerSim);
            if (raw == null) return null;
            var ice = IceView.Instance;
            return (x, z) => raw(x, z) && !(ice != null && ice.OnIce(new Vector2(x, z)));
        }

        internal int LotHitsNear(Vector2 c, float r)
        {
            var st = plannerSim != null ? plannerSim.Settlement : null;
            if (st == null) return 0;
            int n = 0;
            for (int k = -1; k < 12; k++)
            {
                var q = k < 0 ? c : c + new Vector2(Mathf.Cos(k * Mathf.PI / 6f), Mathf.Sin(k * Mathf.PI / 6f)) * r;
                int cell = SiteMap.CellAt(q.x, q.y);
                if (cell >= 0 && st.WalkCost(cell) == 0) n++;
            }
            return n;
        }
        internal BoxView BoxForPlay => Box; // #359
        public PegDollView ViewOf(int key) => dolls.TryGetValue(key, out var d) ? d.view : null;
        /// <summary>#692: where a person's doll is drawn now (box x, z), if it is on view.</summary>
        /// <summary>#441: the way a placed doll faces now (degrees, before its pose's own turn); null when it isn't drawn.</summary>
        internal float? DrawnYaw(int key) => dolls.TryGetValue(key, out var d) && d.placed ? d.yaw : (float?)null;
        internal Vector2? DrawnAt(int key) => dolls.TryGetValue(key, out var d) && d.placed && d.view != null && d.view.gameObject.activeInHierarchy && !d.pose.hidden ? d.drawn : (Vector2?)null;
        // ---------------------------------------------------------------- #692: the camp's things used (CampLife)
        CampLife camp;
        /// <summary>#692: the camp uses (the fire, the pot's day, the pole) and their cheats.</summary>
        public CampLife Camp => camp ??= new CampLife(this);
        public static string DebugCamp(CampUse use) { var p = Find(); return p == null ? "no PeopleView" : p.Camp.Force(use); }
        internal float GroundAt(float x, float z) => Box != null ? Box.SurfaceHeight(x, z) : 0f;
        /// <summary>How big a person's doll is drawn (doll scale × zoom), for where its hands are.</summary>
        internal bool ScaleOf(int key, out float s)
        {
            s = 0f;
            if (!dolls.TryGetValue(key, out var d) || d.view == null) return false;
            s = d.view.scale * dollZoomScale * d.size;
            return true;
        }
        /// <summary>The person on view nearest a spot who passes <paramref name="ok"/> and isn't in <paramref name="not"/> (a key, or −1).</summary>
        internal int NearestShown(Vector2 at, System.Func<PersonRef, bool> ok, List<int> not)
        {
            int best = -1; float bd = float.MaxValue;
            foreach (var a in acts)
            {
                int k = a.who.Key;
                if (not.Contains(k) || !dolls.TryGetValue(k, out var d) || !d.placed || d.pose.hidden || d.view == null || !d.view.gameObject.activeInHierarchy) continue;
                if (a.hunt != HuntPhase.None || a.tent != TentPhase.None || !ok(a.who)) continue;
                float dd = (d.drawn - at).sqrMagnitude;
                if (dd < bd) { bd = dd; best = k; }
            }
            return best;
        }
        /// <summary>Where a few people are drawn, on average (a home's kids in its yard).</summary>
        internal bool MeanDrawn(int[] keys, out Vector2 mean)
        {
            mean = Vector2.zero; int n = 0;
            foreach (int k in keys) if (dolls.TryGetValue(k, out var d) && d.placed) { mean += d.drawn; n++; }
            if (n == 0) return false;
            mean /= n;
            return true;
        }

        /// <summary>#355: a stroke landed: a doll's <see cref="DollPose.hit"/> went 0 → 1 (a loop's chop, hoe or knock, a beat's
        /// <see cref="BeatPhase.Contact"/>), once per contact. Who, where they work, the move, and the tool's end in world space
        /// (<see cref="WorkHitPoint.HitPoint"/>). Puffs (HitFx) and the targets' answers subscribe here.</summary>
        public event System.Action<PersonRef, Place, DollStyle, Vector3> WorkHit;

        /// <summary>#364: every frame a fisher stands fishing: who, the doll, the block's seconds so far (with the cheat's shift), the seconds left, and the line's end (world, on the water).</summary>
        public event System.Action<PersonRef, PegDollView, float, float, Vector3> Fishing;
        /// <summary>#429 (B16.b): one call a frame per spearer standing in the shallows: the block's seconds, the seconds left, where the strike lands on the water.</summary>
        public event System.Action<PersonRef, PegDollView, float, float, Vector3> Spearing;
        /// <summary>#361: every frame a doll tips its basket onto the stash pile: who, their view, seconds into the tip.</summary>
        public event System.Action<PersonRef, PegDollView, float> BasketTip;

        /// <summary>#370: a staged moment (<c>StagedMoments</c>) places its cast on the plan's own spots and lays its beats over their pose.</summary>
        public delegate bool StagedSpotHook(in PersonActivity a, ViewTime now, out float x, out float z, out Vector2? face);
        public delegate void StagedPoseHook(in PersonActivity a, PegDollView view, ref DollPose pose);
        public static StagedSpotHook StagedSpot;
        /// <summary>S-ritual: a ritual's beat says the move and what is in the hands (View/Moments/StagedMoments.Rituals.cs).</summary>
        public delegate bool StagedLookHook(in PersonActivity a, bool walking, ref DollStyle style, ref PropKind kind, ref PropSlot slot);
        public static StagedLookHook StagedLook;
        /// <summary>B76: the picked teller behind the fire and the listeners' half ring (View/CampLife.Teller.cs).</summary>
        public static StagedSpotHook TellerSpot;
        /// <summary>S-ritual: a ritual's beat's pose over the loop (it knows the walk and its phase).</summary>
        public delegate void RitualPoseHook(in PersonActivity a, bool walking, float stride, ref DollPose pose);
        public static RitualPoseHook RitualPose;
        public static StagedPoseHook StagedPose;
        /// <summary>#427: the placed-life scenes' own hooks (DeerScenesView: the dawn at the pond), beside the staged moments'.</summary>
        public static StagedSpotHook LifeSpot;
        public static StagedPoseHook LifePose;
        /// <summary>#709: the nest's beats (NestView): B71.c the kids' look, B71.d the gatherer's take, laid over the pose after the scenes'.</summary>
        public static StagedPoseHook NestPose;
        /// <summary>#694 (B56.a): the hunter's whistle and the pat on the dog, laid over a real hunt's poses (CampLife.Dogs).</summary>
        public static StagedPoseHook DogPose;
        /// <summary>#694 (B56.e): things people step round this frame (a dog asleep by the fire), filled by CampLife.Dogs.</summary>
        public static readonly List<Solid> ExtraSolids = new();
        /// <summary>#776 (B81): the founder's statue on the green is solid (people go round it); CampLife sets it while the statue is drawn.</summary>
        public static Solid? StatueSolid;
        /// <summary>#695: spots kept clear of everyone but the people a use names (B58.c: the bakery door while the kids wait for a crust).</summary>
        public static readonly List<(Solid solid, HashSet<int> cast)> KeepClear = new();

        /// <summary>#656/#677: what a new-start scene asks of one person this frame: where they stand (box units), what they face, the
        /// pose while they stand still, and what they hold.</summary>
        public struct StartCue
        {
            public Vector2 pos;
            public Vector2? face;
            public DollStyle style;
            public PropKind prop;
            public PropSlot slot;
        }
        public delegate bool StartCueHook(in PersonActivity a, out StartCue cue);
        /// <summary>#656/#677: the new start's scenes (NewStartView: the arrival, the first logs). True holds the person this frame.</summary>
        public static StartCueHook StartHook;
        /// <summary>The move a person's doll draws now (tests, the sign-off walk), and whether it walks.</summary>
        public string DrawnOf(PersonRef who) => dolls.TryGetValue(who.Key, out var d) ? $"{d.drew}{(d.walking ? " (walking)" : "")}" : "no doll";

        /// <summary>Sign-off 2026-11-14 (ChoreBeats): how close the grass-fire feeder kneels to the flames, and the scraper stands to the hide rack.</summary>
        public const float FeedReach = 0.15f, ScrapeReach = 0.11f;
        static readonly Place RackMiddle = Place.Land(PlaceKind.HideRack, 1);

        /// <summary>#656/#677: true while this person (standing) looks up at the sky for hunger (NewStartView).</summary>
        public static System.Func<PersonRef, float, bool> HungryLook;

        /// <summary>#656/#677: the grass fire's tending reads as an armful of dry grass and twigs (the gather at the meadow's edge picks by
        /// hand, the walk to the fire hugs the armful), never a staff, an axe or a log; the deadfall run's carry home is a fallen branch
        /// over the shoulder, never a cut log. Off a new-start box, what the planner said.</summary>
        static (PropKind, PropSlot) NewStartProp(in PersonActivity a, PropKind kind, PropSlot slot, bool walking)
        {
            if (LifePlanner.IsTinderGather(a)) return walking ? (PropKind.Tinder, PropSlot.Arms) : (PropKind.None, PropSlot.Hand); // the walk out with nothing; the pick by hand
            if (a.kind == ActivityKind.Carry && a.prop == LifeProp.Stick && a.from.kind == PlaceKind.Meadow) return (PropKind.Tinder, PropSlot.Arms);
            if (a.kind == ActivityKind.Carry && a.prop == LifeProp.Log && a.from.kind == PlaceKind.Deadfall) return (PropKind.Branch, PropSlot.Shoulder);
            if (LifePlanner.IsDeadfallGather(a)) return (PropKind.None, PropSlot.Hand); // bare hands under the tree
            return (kind, slot);
        }

        /// <summary>#282: everyone standing out in the box now (placed, shown), with their box-local spots: what rabbits keep away from
        /// and who is nearest to a sign.</summary>
        public void StandingNow(List<PersonRef> who, List<float> xs, List<float> zs)
        {
            who.Clear(); xs.Clear(); zs.Clear();
            foreach (var a in acts)
                if (dolls.TryGetValue(a.who.Key, out var d) && d.placed && !d.pose.hidden && d.view != null && d.view.gameObject.activeInHierarchy)
                { who.Add(a.who); xs.Add(d.drawn.x); zs.Add(d.drawn.y); }
        }

        /// <summary>#224: stand this person on their own spot (box units) while they are at a place, instead of a slot there: the choice
        /// scene puts its two candidates either side of the fire. A walk is still the planner's; the pin holds once they arrive.</summary>
        public void Pin(PersonRef who, Vector2 at) => pins[who.Key] = at;

        /// <summary>#224: everyone back to their slots.</summary>
        public void ClearPins() => pins.Clear();

        public int PinCount => pins.Count;

        public bool IsWalking(PersonRef who) => dolls.TryGetValue(who.Key, out var d) && d.walking;

        /// <summary>The activity a doll is showing (tests, reports).</summary>
        public bool TryGetActivity(PegDollView view, out PersonActivity act)
        {
            foreach (var d in dolls.Values) if (d.view == view) { act = d.act; return true; }
            act = default;
            return false;
        }

        /// <summary>#573: the activity a person's doll is showing (false when they have no doll).</summary>
        public bool TryGetActivityOf(PersonRef who, out PersonActivity act)
        {
            if (dolls.TryGetValue(who.Key, out var d)) { act = d.act; return true; }
            act = default;
            return false;
        }

        /// <summary>Debug (#192): a baby for the first grown notable, and who has them today. Their hours are in the planner's Describe.</summary>
        public static string DebugBaby()
        {
            var pv = Find();
            var sim = pv != null && pv.Source != null ? pv.Source.Sim : null;
            var baby = sim?.DebugBirth();
            if (baby == null) return "no adult to bear";
            pv.planner?.Invalidate();
            return $"born: {baby.FullName}";
        }

        /// <summary>Debug (#197): a rival bicker or a friend chat now, on the people's own walks and spots.</summary>
        public static string DebugRunIn(bool bicker)
        {
            var pv = Find();
            if (pv == null || pv.planner == null) return "no people";
            return pv.planner.ForceRunIn(bicker ? ActivityKind.Argue : ActivityKind.Chat, pv.now);
        }

        /// <summary>Debug (#697/#696): make one replan happen the way <paramref name="trigger"/> would (see <see cref="LifePlanner.ReplanTriggers"/>); the
        /// people must keep what they are doing: the sleepers stay in their tents, the walkers finish their walk.</summary>
        public static string DebugReplan(string trigger)
        {
            var pv = Find();
            if (pv == null || pv.planner == null) return "no people";
            return pv.planner.DebugTrigger(trigger);
        }

        /// <summary>Debug (#360): "Water run now": three adults draw water at dawn, and the clock goes to the walk out.</summary>
        public static string DebugWaterRun()
        {
            var pv = Find();
            if (pv == null || pv.planner == null) return "no people";
            string who = pv.planner.ForceWaterRun(3);
            DebugSetHour(5.7f);
            return who;
        }

        /// <summary>The way a doll faces (box-local, on the ground), for tests.</summary>
        public bool TryGetDollFacing(PersonRef who, out Vector2 forward)
        {
            forward = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed) return false;
            var f = Quaternion.Euler(0f, d.yaw, 0f) * Vector3.back; // a doll faces local -z
            forward = new Vector2(f.x, f.z);
            return true;
        }

        /// <summary>#426: a person's doll as drawn now (its transform; the deer hunt's pole rides on the carriers' shoulders). False if hidden or none.</summary>
        public bool TryGetDollTransform(PersonRef who, out Transform t)
        {
            t = null;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed || d.view == null || !d.view.gameObject.activeInHierarchy) return false;
            t = d.view.transform;
            return true;
        }

        /// <summary>The pose a person's doll was drawn in last (tests).</summary>
        /// <summary>Tests (B76): the move a doll is drawn with now (Stand when it has none).</summary>
        /// <summary>#791 (tests): a walker's walking-together hold (0..1), so a stride skip says whether a pair was easing in or out.</summary>
        public float DebugMateHold(int key) => dolls.TryGetValue(key, out var d) ? d.mateHold : 0f;
        public DollStyle StyleOf(int key) => dolls.TryGetValue(key, out var d) && d.placed ? d.drew : DollStyle.Stand;

        public bool TryGetDollPose(PersonRef who, out DollPose pose)
        {
            pose = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed) return false;
            pose = d.pose;
            return true;
        }

        /// <summary>Where a person's doll stands now (box-local x, z), false if they have none.</summary>
        /// <summary>Tests: where this person's plan put them and where their slot at the place did, this frame.</summary>
        public string DebugSpotOf(PersonRef who) => dolls.TryGetValue(who.Key, out var d) ? $"plan ({d.dbgSpot.x:0.00},{d.dbgSpot.y:0.00}) slot ({d.dbgSlot.x:0.00},{d.dbgSlot.y:0.00}) stand ({d.dbgStand.x:0.00},{d.dbgStand.y:0.00}) pos ({d.pos.x:0.00},{d.pos.y:0.00}) drawn ({d.drawn.x:0.00},{d.drawn.y:0.00}) off ({d.offset.x:0.00},{d.offset.y:0.00}) by [{d.dbgBy}] yaw {d.yaw:0} by {d.dbgYawBy} to ({d.dbgFace.x:0.00},{d.dbgFace.y:0.00}) doing {d.act.kind}@{d.act.place.kind} slot {d.act.slot} keep foot {d.footKeep} body {d.bodyKeep} enRoute {d.act.enRoute} busy {Camp != null && Camp.Busy(who.Key)}" : "-";

        /// <summary>#840: the plan's point and the crowd's offset from it (the drawn doll is the two, kept off the solids), for the walk tests.</summary>
        public bool DebugDollPlan(PersonRef who, out Vector2 plan, out Vector2 offset)
        {
            plan = offset = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed) return false;
            plan = d.pos; offset = d.offset;
            return true;
        }

        public bool TryGetDollPosition(PersonRef who, out Vector2 pos)
        {
            pos = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed) return false;
            pos = d.drawn;
            return true;
        }

        /// <summary>#39: the top of a person's doll (just over the head) in world space, false if they have no doll or it is
        /// hidden (indoors, a baby). For world labels (the pin marker) and the person card's relationship lines.</summary>
        public bool TryGetDollTop(PersonRef who, out Vector3 world)
        {
            world = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed || d.view == null || !d.view.gameObject.activeInHierarchy) return false;
            var t = d.view.transform;
            float top = (PegDoll.HeadY + PegDoll.HeadR) * d.view.scale * dollZoomScale * d.size;
            world = t.parent != null ? t.parent.TransformPoint(t.localPosition + Vector3.up * top) : t.position + Vector3.up * top;
            return true;
        }

        /// <summary>#361: a doll's view and the clock its berry beat loops on, for <see cref="BerryPickView"/>.</summary>
        public bool TryGetBerryDoll(PersonRef who, out PegDollView view, out float poseClock)
        {
            view = null; poseClock = 0f;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed || d.view == null || !d.view.gameObject.activeInHierarchy) return false;
            view = d.view; poseClock = d.poseClock;
            return true;
        }

        /// <summary>#39: the feet of a person's doll in world space (see <see cref="TryGetDollTop"/>).</summary>
        public bool TryGetDollFeet(PersonRef who, out Vector3 world)
        {
            world = default;
            if (!dolls.TryGetValue(who.Key, out var d) || !d.placed || d.view == null || !d.view.gameObject.activeInHierarchy) return false;
            world = d.view.transform.position;
            return true;
        }

        /// <summary>#148: everyone in the crowd who has a doll in the box now.</summary>
        public void CrowdShown(List<PersonRef> into)
        {
            into.Clear();
            foreach (var a in acts)
                if (a.who.IsCrowd && dolls.TryGetValue(a.who.Key, out var d) && d.placed && d.view != null && d.view.gameObject.activeInHierarchy) into.Add(a.who);
        }

        /// <summary>#39: the notables who have a doll in the box now (ids).</summary>
        public void NotablesShown(List<int> into)
        {
            into.Clear();
            foreach (var kv in dolls)
                if (kv.Key > 0 && kv.Value.placed && kv.Value.view != null && kv.Value.view.gameObject.activeInHierarchy) into.Add(kv.Key);
        }

        // ---------------- reports and debug ----------------
        string Label(PersonRef who, Notable n, string role)
        {
            if (n == null) return plannerSim?.CrowdName(who.crowdIndex) ?? "Crowd " + who.crowdIndex; // #148
            return n.FullName + (role != null ? " (" + role + ")" : "");
        }

        /// <summary>"Ivo Lund (chief, hunter): Chop at Woods with Axe" — what a watcher should be able to say.</summary>
        public string Describe(PersonActivity a)
        {
            var sim = plannerSim;
            Notable n = null;
            if (a.who.IsNotable && sim != null) n = sim.FindNotable(a.who.notableId);
            string role = n != null && sim != null ? sim.RoleOf(n) : null;
            string job = planner != null ? planner.JobOf(a.who) : null;
            var sb = new StringBuilder();
            sb.Append(n != null ? n.FullName : sim?.CrowdName(a.who.crowdIndex) ?? "crowd " + a.who.crowdIndex);
            var tags = new List<string>();
            if (role != null) tags.Add(role);
            if (!string.IsNullOrEmpty(job)) tags.Add(job);
            if (planner != null) tags.Add(planner.StageOf(a.who).ToString().ToLowerInvariant());
            sb.Append(" (").Append(string.Join(", ", tags)).Append("): ");
            sb.Append(a.kind);
            sb.Append(a.moving ? " to " : " at ").Append(a.place);
            if (a.moving && a.from != a.place) sb.Append(" from ").Append(a.from);
            var (pk, ps) = PropOf(a.prop, a.PropSlot, a.kind, a.water);
            if (pk != PropKind.None) sb.Append(" with ").Append(pk).Append(" (").Append(ps).Append(')');
            if (!a.partner.IsNone) sb.Append(" with ").Append(a.partner);
            if (dolls.TryGetValue(a.who.Key, out var d) && d.view != null)
                sb.Append(string.Format(CultureInfo.InvariantCulture, " · doll {0} at ({1:0.00}, {2:0.00}){3}", d.view.gameObject.activeSelf ? "shown" : "hidden", d.pos.x, d.pos.y, d.walking ? " walking" : ""));
            return sb.ToString();
        }

        public string Status() => planner == null ? "people: not started" : string.Format(CultureInfo.InvariantCulture,
            "people: {0} · {1} {2:00}:{3:00} ({4}{5}) · {6:0.00} ms/frame", dolls.Count, LifeClock.PhaseOf(now.hour), Mathf.Floor(now.hour),
            Mathf.Floor((now.hour % 1f) * 60f), planner.SeasonOn(now.day), planner.IsRestDay(now.day) ? ", rest day" : "", FrameMs);

        /// <summary>Debug: set the view hour (0–24) on the sim's current month.</summary>
        public static string DebugSetHour(float hour)
        {
            var p = Find();
            if (p == null) return "no PeopleView";
            string s = p.SetHour(hour);
            DayLightDriver.Instance?.Snap(p.now.hour); // the light is there at once: a night can be judged straight away
            return s;
        }

        /// <summary>Sets this view's hour (0–24) on the sim's current month.</summary>
        public string SetHour(float hour)
        {
            now = new ViewTime(TodayFor(plannerSim, now, clockStarted), Mathf.Repeat(hour, 24f)); // a jump within today (#1008: never back to a day already played)
            clockStarted = true;
            replanIn = 0f;
            Tick(0f);
            return Status();
        }

        /// <summary>A moment's light (an era moment's beat, the last moment): the view hour moves to <paramref name="hour"/> on
        /// the sim's current month, but nobody is put anywhere: on the next frames every doll walks from where it stands to
        /// where the new hour has it, at the walking pace (tester batch 2: <see cref="DebugSetHour"/>'s Tick(0) snapped all
        /// of them 0.7-2.6 u in one frame at the bell, the cheer and the last moment's evening).</summary>
        public static void SetHourGently(float hour)
        {
            var p = Find();
            if (p == null) return;
            p.now = new ViewTime(TodayFor(p.plannerSim, p.now, p.clockStarted), Mathf.Repeat(hour, 24f));
            p.clockStarted = true;
            p.replanIn = 0f;
        }

        /// <summary>#1008: the day an hour jump lands on: today, or the sim's month if that is further on (a skip). Before it had
        /// the sim's month always, and a view ahead of the sim went back to a day it had played.</summary>
        static long TodayFor(SimCore sim, ViewTime now, bool started)
        {
            long month = sim != null ? sim.State.month : now.day;
            return started ? System.Math.Max(now.day, month) : month;
        }

        /// <summary>Debug: jump the view clock on by <paramref name="hours"/> view hours.</summary>
        public static string DebugSkipHours(float hours)
        {
            var p = Find();
            if (p == null) return "no PeopleView";
            var t = p.now.AddHours(Mathf.Max(0f, hours)); // past midnight: tomorrow, not today's early hours again (#1008)
            p.now = new ViewTime(t.day, p.now.hour);
            return DebugSetHour(t.hour);
        }

        // ---- #365 B9 cheats: one block ----
        /// <summary>Debug (#365): the midday meal now: the clock to 12.05 h, everyone walks to eat (at the fire in the camp: the bowls go round, then they eat, then they lean back full).</summary>
        public static string DebugMealNow()
        {
            var p = Find();
            if (p == null) return "no PeopleView";
            p.meals.Reset();
            SetHourGently(12.05f);
            return "meal now: hour 12.05, bowls go round once three are seated at the fire";
        }

        /// <summary>Debug (#365): someone sitting at the fire pokes it now (a big poke: the flare).</summary>
        public static string DebugPokeFireNow()
        {
            var p = Find();
            return p == null ? "no PeopleView" : p.meals.ForcePoke(p.poseClock);
        }
        // ---- end #365 ----

        /// <summary>Debug: the view clock's speed (1 = normal, 10 = a day in 30 s).</summary>
        /// <summary>#404: the townsfolk up the lookout tower now (on the ladder or the platform).</summary>
        public void TowerClimbers(List<PersonRef> into)
        {
            into.Clear();
            foreach (var a in acts)
                if (dolls.TryGetValue(a.who.Key, out var d) && d.atTower && d.towerLift > 0.1f) into.Add(a.who);
        }

        public static string DebugSpeed(float scale) { var p = Find(); if (p == null) return "no PeopleView"; p.timeScale = scale; return $"view clock ×{scale}"; }

        /// <summary>Debug / tester: what <paramref name="count"/> people are doing now (notables first, then a spread of
        /// the crowd), one line each; <paramref name="count"/> ≤ 0 lists everyone.</summary>
        public static string DebugReport(int count = 8)
        {
            var p = Find();
            if (p == null) return "no PeopleView";
            if (p.acts.Count == 0) p.Tick(0f);
            var sb = new StringBuilder(p.Status());
            int n = p.acts.Count, take = count <= 0 ? n : Mathf.Min(count, n);
            for (int i = 0; i < take; i++)
            {
                int k = count <= 0 || take == n ? i : (int)((long)i * n / take);
                sb.Append('\n').Append(p.Describe(p.acts[k]));
            }
            return sb.ToString();
        }
    }
}
