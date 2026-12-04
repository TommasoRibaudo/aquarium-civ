using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>The handful of procedural moves a peg doll has (life-in-the-box §9); every activity is drawn as one.</summary>
    public enum DollStyle
    {
        Stand, Walk, Run, Hidden, Lie, Sit, SitStrike, SitWeave, Crouch, Chop, Hammer, Hoe, Pick, Scatter, Fish, Stir, Sweep,
        Saw, Lift, Talk, Argue, Speech, Haggle, Wave, Cheer, Point, LookUp, Hop, Mourn, Swim, Bell, Bless, Reach, Stretch,
        Hang, Look,
        // #92: at the glass and in the relic moments
        LookUpWary, PressHands, WaveSmall, Flinch, Peek, HopBack, Laugh, Measure, Knock, Write, Freeze, Bow, PoseBig,
        Lopsided, Taste, HoldUp,
        // P8 #266: stamping in a puddle
        Stomp,
        // #361: berries you can see (View/Beats/BerryBeats.cs)
        PickBerry, DigRoot, TasteBerry,
        // #360: kneeling to draw water (appended)
        DrawWater,
        // #358 kids' play (View/Beats/KidPlay.cs): the roles a play group draws, the toddle and the ring dance
        PlayChaser, PlayRunner, PlayTaunt, PlayThrow, PlayCatch, PlayCharge, Toddle, RingDance,
        // #361: tipping the basket onto the stash pile (View/Beats/BerryBeats.cs)
        TipBasket,
        // #359 kids' play 2 (View/Beats/KidPlay2.cs): splash, the woods games, hide and seek, snowballs
        PlaySplash, PlayJump, PlayShake, PlayCircle, PlayPeek, PlayDuel, PlayBlock, PlayCount, PlaySeek, PlayHide, PlayFound, PlayTouch, PlaySnowball,
        // #365 B9 meals and the fire (View/Beats/MealBeats.cs): eating in the ring, the stick into the fire (small, big: the flare)
        EatMeal, PokeFire, PokeFireBig,
        // fb4 #566: hands together, a small bow, at the feather pole
        Pray,
        // sign-off 2026-11-14 (#651/#677, View/Beats/ChoreBeats.cs): the camp's hand work
        FeedFire, ScrapeHide, SortBasket, Mend,
        // #700 (B27, View/Beats/RackMoveBeats.cs): the rack taken down and set up again; the pose is laid over by RackMoveBeats.Apply
        RackMove,
        // #705 (B28, View/Beats/LaundryBeats.cs): hanging out the washing, taking it in
        HangWash, TakeInWash,
        // B76 (View/Beats/TellerBeats.cs): the Keeper's pick telling tonight's story (the pose is laid over by TellerBeats; the unpicked teller keeps Speech)
        Tell,
    }

    /// <summary>
    /// One frame of a doll's pose, relative to where it stands and faces. Arms are absolute local Euler angles (degrees) of
    /// the stub arms (rest: (0, 0, ∓14); +x swings an arm forward, +z on the right arm raises it out to the side). Lean
    /// tips the whole doll forward about its feet. <see cref="extend"/> turns a hand tool to stick out along the arm (a
    /// strike), instead of standing upright in the fist (carried).
    /// </summary>
    public struct DollPose
    {
        /// <summary>Offset of the feet in the doll's own frame (x right, y up, z back), adult units (scaled by the doll).</summary>
        public Vector3 offset;
        /// <summary>B3 tester fixes: a lift onto a seat in box units, NOT scaled by the doll (a kid's 0.68 scale sank kids into the stump: a
        /// seat's height is the thing's, whoever sits on it).</summary>
        public float lift;
        public float yaw, lean, roll, squash;
        public Vector3 armL, armR;
        public bool extend, hidden, lying;
        /// <summary>1 on the frame-window of a stroke's hit (a dip, later a puff of chips or sparks), else 0.</summary>
        public float hit;

        public static DollPose Rest => new DollPose { squash = 1f, armL = new Vector3(0, 0, -14f), armR = new Vector3(0, 0, 14f) };
    }

    /// <summary>
    /// The pose of a peg doll at a moment (life-in-the-box §9, "Animation budget"): pure functions of the activity, real
    /// time, the planner's pace and loop step, and what the doll carries. Transform-only, no rigs: a rhythm per activity
    /// (chop-chop, the hoe's slow swing, the talk bob) is what says what someone does at full-box zoom (§2).
    /// </summary>
    public static class DollMotion
    {
        /// <summary>The arm angle a hand prop is built for (<see cref="PegDollView.SetProp"/>): upright in a slightly raised fist.</summary>
        public static readonly Vector3 HoldArm = new(-35f, 0f, 10f);

        /// <summary>Which move draws an activity when the doll stands at its place (walking is decided by the doll's speed).</summary>
        public static DollStyle StyleOf(ActivityKind k) => k switch
        {
            ActivityKind.None => DollStyle.Stand,
            ActivityKind.Sleep or ActivityKind.Indoors => DollStyle.Hidden,
            ActivityKind.Nap => DollStyle.Lie,
            ActivityKind.SitOut or ActivityKind.SitTogether or ActivityKind.ListenStory or ActivityKind.Listen or
                ActivityKind.Drink or ActivityKind.SitWithOld or ActivityKind.MindBabies or ActivityKind.Meeting => DollStyle.Sit,
            ActivityKind.Eat => DollStyle.EatMeal, // #365 B9: hand to mouth, chew, lean back full
            ActivityKind.Knap or ActivityKind.ThrowPot => DollStyle.SitStrike,
            ActivityKind.Weave => DollStyle.SitWeave,
            ActivityKind.Stretch => DollStyle.Stretch,
            ActivityKind.Play or ActivityKind.Snowball => DollStyle.Hop, // #358: Play is a play group's (KidPlayDirector); Hop is what a kid out of one shows
            ActivityKind.Toddle => DollStyle.Toddle, ActivityKind.Dance => DollStyle.RingDance, // #358
            ActivityKind.SweepStep or ActivityKind.Sweep => DollStyle.Sweep,
            ActivityKind.HangFish => DollStyle.Hang, // #543
            ActivityKind.HangWashing => DollStyle.HangWash, ActivityKind.TakeInWashing => DollStyle.TakeInWash, // #705 (B28)
            ActivityKind.TakeDownFish => DollStyle.Lift, // #543
            ActivityKind.Pray => DollStyle.Pray, // fb4 #566
            ActivityKind.MoveRack => DollStyle.RackMove, // #700
            ActivityKind.FeedFire => DollStyle.FeedFire, ActivityKind.ScrapeHide => DollStyle.ScrapeHide, // sign-off 2026-11-14 (ChoreBeats)
            ActivityKind.ChopKindling or ActivityKind.Chop or ActivityKind.CutStone => DollStyle.Chop,
            ActivityKind.Hammer or ActivityKind.Repair => DollStyle.Hammer,
            ActivityKind.Saw => DollStyle.Saw,
            ActivityKind.StackWood or ActivityKind.MillWork or ActivityKind.Serve or ActivityKind.Prepare or ActivityKind.TendHives or
                ActivityKind.OpenSails or ActivityKind.CarryTables or ActivityKind.Trim => DollStyle.Lift,
            ActivityKind.Gather or ActivityKind.Harvest or ActivityKind.Weed => DollStyle.Pick,
            ActivityKind.Sow => DollStyle.Scatter,
            ActivityKind.Hoe => DollStyle.Hoe,
            ActivityKind.Fish => DollStyle.Fish,
            ActivityKind.Stalk => DollStyle.Crouch,
            ActivityKind.Cook or ActivityKind.Brew or ActivityKind.Knead => DollStyle.Stir,
            ActivityKind.Herd or ActivityKind.Inspect or ActivityKind.Direct or ActivityKind.PacePlans or ActivityKind.Point or
                ActivityKind.JumpAndPoint => DollStyle.Point,
            ActivityKind.MindStall or ActivityKind.Haggle or ActivityKind.Shop => DollStyle.Haggle,
            ActivityKind.Speech or ActivityKind.HoldCourt or ActivityKind.StoryTell or ActivityKind.Mediate or ActivityKind.Sing => DollStyle.Speech,
            ActivityKind.LightLanterns => DollStyle.Reach,
            ActivityKind.RingBell => DollStyle.Bell,
            ActivityKind.Bless or ActivityKind.HandsOut => DollStyle.Bless,
            ActivityKind.LookAtGlass or ActivityKind.LookUp or ActivityKind.Study or ActivityKind.Gaze => DollStyle.LookUp,
            // #92: the glass by belief stage and the relic moments
            ActivityKind.LookUpWary or ActivityKind.GazeWary => DollStyle.LookUpWary,
            ActivityKind.PressHands => DollStyle.PressHands,
            ActivityKind.WaveWary => DollStyle.WaveSmall,
            ActivityKind.Flinch or ActivityKind.StepBack => DollStyle.Flinch,
            ActivityKind.Peek => DollStyle.Peek,
            ActivityKind.CreepUp or ActivityKind.PutOn => DollStyle.Crouch,
            ActivityKind.HopBack => DollStyle.HopBack,
            ActivityKind.LaughPoint => DollStyle.Laugh,
            ActivityKind.Measure => DollStyle.Measure,
            ActivityKind.WriteDown => DollStyle.Write,
            ActivityKind.Poke or ActivityKind.Give => DollStyle.Point,
            ActivityKind.Freeze => DollStyle.Freeze,
            ActivityKind.Bow => DollStyle.Bow,
            ActivityKind.CopyPose => DollStyle.PoseBig,
            ActivityKind.LopsidedDance => DollStyle.Lopsided,
            ActivityKind.Taste => DollStyle.Taste,
            ActivityKind.HoldUp => DollStyle.HoldUp,
            ActivityKind.Deliver or ActivityKind.SetUp or ActivityKind.PickUp => DollStyle.Lift,
            ActivityKind.Chat or ActivityKind.Court or ActivityKind.Visit => DollStyle.Talk,
            ActivityKind.Argue => DollStyle.Argue,
            ActivityKind.Swim or ActivityKind.Splash => DollStyle.Swim,
            ActivityKind.Stomp => DollStyle.Stomp,
            ActivityKind.FetchWater => DollStyle.DrawWater, // #360 (the walk home is Walk, by speed)
            ActivityKind.WashHands => DollStyle.Crouch,
            ActivityKind.TipLoad => DollStyle.TipBasket, // #361
            ActivityKind.Mourn or ActivityKind.Service => DollStyle.Mourn,
            ActivityKind.Cheer or ActivityKind.Clap => DollStyle.Cheer,
            ActivityKind.Wave => DollStyle.Wave,
            ActivityKind.Search or ActivityKind.Explore => DollStyle.Look,
            ActivityKind.RunOver => DollStyle.Run,
            _ => DollStyle.Stand, // watching, sheltering, a walk waiting to start
        };

        /// <summary>#203: steps a second at a ground speed. The stride is added up frame by frame from this: as a factor on the time, any change
        /// of speed threw the legs to another part of the swing.</summary>
        public static float Cadence(DollStyle style, float speed) => style == DollStyle.Run ? 3.2f : Mathf.Clamp(speed / 0.11f, 1.3f, 2.6f);

        /// <summary>A pose part way from one move to the next (<paramref name="k"/> 0 to 1): how a walker's arms come down when they stop.</summary>
        public static DollPose Blend(in DollPose a, in DollPose b, float k)
        {
            var p = b;
            p.offset = Vector3.Lerp(a.offset, b.offset, k);
            p.yaw = Mathf.LerpAngle(a.yaw, b.yaw, k);
            p.lean = Mathf.Lerp(a.lean, b.lean, k);
            p.roll = Mathf.Lerp(a.roll, b.roll, k);
            p.squash = Mathf.Lerp(a.squash, b.squash, k);
            p.armL = Vector3.Lerp(a.armL, b.armL, k);
            p.armR = Vector3.Lerp(a.armR, b.armR, k);
            return p;
        }

        /// <summary>Does this move swing a hand tool out along the arm (axe, hammer, hoe, rod, stirring stick)?</summary>
        public static bool Extends(DollStyle s) => s is DollStyle.Chop or DollStyle.Hammer or DollStyle.Hoe or DollStyle.Fish or DollStyle.Stir or DollStyle.SitStrike; // batch 5: SitStrike (knap)

        /// <summary>#401 (playtest: "hoes held the other way round", chopping kindling held wrong): a hand tool swung out along the
        /// arm, in the arm's frame. The handle runs on from the fist (the prop's +y down the arm's -y), and the working side (the
        /// mesh's -z: the axe's edge, the hoe's blade) faces the arm's +z, which is the side that leads the downstroke (forward with
        /// the arm overhead, down with it level). Before, the blade trailed: the hoe was raised blade-back, the axe struck edge-up.
        /// Striking tools also tip forward from the arm (<see cref="StrikeTip"/>), so they land on the ground or block in front
        /// rather than going on down the arm into the ground (the hoe's blade ended ~0.1 u under the soil on the hit).</summary>
        /// <summary>#684: the axe's stroke ends this high (u over the ground, the doll's own scale): where it bites a trunk, and at the
        /// chopping block's top (0.05). It struck the ground (tip at about -0.03) before, short of the tree.</summary>
        public const float ChopHeight = 0.06f;
        /// <summary>#684: the arm's lowest angle in the axe's stroke (degrees), which puts the blade at <see cref="ChopHeight"/> on the hit.</summary>
        public const float ChopLow = 52f;

        /// <summary>#684: where the axe's blade lands on the hit, from the doll's root: <see cref="ChopReach"/> u away, <see cref="ChopSide"/>
        /// degrees round to the right-arm side of straight ahead (measured over the stroke's hit frames, ToolGripTests).</summary>
        public const float ChopReach = 0.204f, ChopSide = 18.8f, ChopBite = 0.02f;

        /// <summary>#684: where a woodcutter stands at a tree (box-local x, z), at <paramref name="angle"/> round the trunk, and the point
        /// they face, so the axe's blade lands on the trunk's axis side, <see cref="ChopBite"/> into it, at <see cref="ChopHeight"/>.</summary>
        public static Vector2 ChopStand(Vector2 tree, float angle, out Vector2 face)
        {
            var stand = tree + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ChopReach + ChopBite);
            float toTree = angle + Mathf.PI; // the way from the stand to the trunk, as atan2(z, x)
            float front = toTree - ChopSide * Mathf.Deg2Rad; // turned so the blade (that much to the right) points at the trunk
            face = stand + new Vector2(Mathf.Cos(front), Mathf.Sin(front));
            return stand;
        }

        public static Quaternion ToolGrip(PropKind kind) => Quaternion.Euler(StrikeTip(kind), 0f, 0f) * Quaternion.Euler(180f, 0f, 0f);

        /// <summary>Owner 2026-12-04 ("the guy hitting with the handle while keeping the hammer top close to himself"): a tool that strikes with
        /// its head (hammer, axe, hoe). In the carried grip it stands upright in the fist, so with the arm swung forward it turns head-back.</summary>
        public static bool Strikes(PropKind kind) => kind is PropKind.Hammer or PropKind.Axe or PropKind.Hoe;

        /// <summary>Owner 2026-12-04: the arm angles (x, degrees forward) over which a striking tool turns from the carried grip to
        /// <see cref="ToolGrip"/>. Walking and standing with it carried keep the arm at or behind <see cref="HoldArm"/> (x about -35 ± 12).</summary>
        public const float StrikeArmFrom = 25f, StrikeArmTo = 55f;

        /// <summary>Owner 2026-12-04, every beat: how far the hand tool is turned from the carried grip (0) to <see cref="ToolGrip"/> (1).
        /// 1 on a move that swings it (<see cref="DollPose.extend"/>); for a striking tool (<see cref="Strikes"/>) also on a hit and as the
        /// right arm swings forward or up (<see cref="StrikeArmFrom"/> to <see cref="StrikeArmTo"/>, eased), so a scene's own pose that taps
        /// with a hammer strikes head first without setting the flag. PegDollView.ApplyArms and AnimBench's Bench both turn the tool by it.</summary>
        public static float StrikeGrip(in DollPose p, PropKind kind)
        {
            if (p.extend) return 1f;
            if (!Strikes(kind)) return 0f;
            if (p.hit > 0f) return 1f;
            return Smooth(0f, 1f, (p.armR.x - StrikeArmFrom) / (StrikeArmTo - StrikeArmFrom));
        }

        /// <summary>The hand tool's rotation in the arm's frame for a <see cref="StrikeGrip"/> of <paramref name="k"/>: <paramref name="rest"/>
        /// (the carried grip) turned toward <see cref="ToolGrip"/>, the wrist rolling the head over the top as the arm comes up.</summary>
        public static Quaternion GripRotation(Quaternion rest, PropKind kind, float k) =>
            k <= 0f ? rest : k >= 1f ? ToolGrip(kind) : Quaternion.Slerp(rest, ToolGrip(kind), k);

        /// <summary>#401: degrees a striking tool's handle leans forward of the arm while it is swung (the fist turns the tool out).
        /// The hoe most: a long handle held near its end, the blade meeting the row ahead.</summary>
        public static float StrikeTip(PropKind kind) => kind switch
        {
            PropKind.Hoe => 52f,
            PropKind.Axe => 55f,
            PropKind.Hammer => 45f,
            _ => 0f,
        };

        /// <summary>#401: the move for an activity given the tool actually in the hand. Weeding with a hoe is the hoe's chop at the row
        /// (the picking crouch swung the hoe, fixed to the reaching arm, blade over and back); weeding with a basket stays a pick.</summary>
        public static DollStyle ToolStyle(DollStyle style, ActivityKind kind, PropKind prop) =>
            style == DollStyle.Pick && kind == ActivityKind.Weed && prop == PropKind.Hoe ? DollStyle.Hoe : style;

        static float Frac(float x) => x - Mathf.Floor(x);
        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(a, b, Mathf.Clamp01(x));

        /// <summary>
        /// The pose at real time <paramref name="t"/> (seconds; give each doll its own offset so neighbours don't move in
        /// step). <paramref name="pace"/> slows strokes (the sim's pace penalty, rule 5); <paramref name="step"/> of
        /// <paramref name="steps"/> is the planner's loop step: the last step of a work loop is a short straighten-up.
        /// <paramref name="speed"/> is the doll's ground speed (u/s) for the walk's cadence.
        /// </summary>
        /// <para><paramref name="progress"/> (0..1 through the activity), <paramref name="since"/> (real seconds into it) and
        /// <paramref name="count"/> drive the moves that tell a story once rather than loop (#92): the lens look (look, lean
        /// back startled, laugh) and the tap-back's knocks (exactly <paramref name="count"/> of them, then still). <paramref name="stride"/>: the walk's
        /// own phase in radians, for a doll that adds it up (<see cref="Cadence"/>); without it the walk runs on <paramref name="t"/>.</para>
        public static DollPose Evaluate(DollStyle style, float t, float pace, int step, int steps, PropSlot slot, bool hasProp, float speed = 0.25f,
                                        float progress = 0f, float since = 0f, int count = 0, float stride = float.NaN)
        {
            var p = DollPose.Rest;
            pace = Mathf.Clamp(pace <= 0f ? 1f : pace, 0.5f, 1.5f);
            float tau = Mathf.PI * 2f;
            bool handTool = hasProp && slot == PropSlot.Hand;
            if (handTool) p.armR = HoldArm;
            // The last step of a multi-step work loop: straighten up a moment (a breather between rows).
            bool pause = steps > 2 && step == steps - 1 && style is DollStyle.Pick or DollStyle.Hoe or DollStyle.Lift or DollStyle.Scatter;

            switch (style)
            {
                case DollStyle.Hidden:
                    p.hidden = true;
                    break;

                case DollStyle.Walk:
                case DollStyle.Run:
                {
                    bool run = style == DollStyle.Run;
                    float w = Mathf.Sin(float.IsNaN(stride) ? t * Cadence(style, speed) * Mathf.PI : stride);
                    p.offset.y = Mathf.Abs(w) * (run ? 0.022f : 0.011f);
                    p.roll = w * (run ? 3f : 4.5f);
                    p.lean = run ? 12f : 3f;
                    float swing = w * (run ? 40f : 26f);
                    p.armL = new Vector3(swing, 0, -14f);
                    p.armR = new Vector3(-swing, 0, 14f);
                    Carry(ref p, slot, hasProp, swing);
                    break;
                }

                case DollStyle.Lie:
                    p.lying = true;
                    p.offset.y = 0.035f;
                    p.armL = new Vector3(0, 0, -40f); p.armR = new Vector3(0, 0, 40f);
                    break;

                case DollStyle.Sit:
                case DollStyle.SitStrike:
                case DollStyle.SitWeave:
                {
                    p.offset.y = -0.03f;
                    p.squash = 0.78f;
                    p.lean = 6f + Mathf.Sin(t * 0.7f) * 1.5f;
                    p.armL = new Vector3(35f, 0, -10f); p.armR = new Vector3(35f, 0, 10f);
                    if (style == DollStyle.SitStrike)
                    {
                        float u = Frac(t * 1.6f * pace);
                        p.armR = new Vector3(u < 0.7f ? Smooth(40f, 85f, u / 0.7f) : Smooth(85f, 40f, (u - 0.7f) / 0.3f), 0, 8f);
                        p.hit = u > 0.92f ? 1f : 0f;
                        p.lean = 14f;
                        p.extend = handTool; // batch 5 (the user: "when they craft, they have the hammer upside down"): the hammerstone out along the arm, head first (it rode at its carry angle and turned head-back as the arm rose)
                    }
                    else if (style == DollStyle.SitWeave)
                    {
                        float w = Mathf.Sin(t * 1.4f * tau * 0.5f * pace);
                        p.armL = new Vector3(55f + w * 15f, 0, -10f); p.armR = new Vector3(55f - w * 15f, 0, 10f);
                    }
                    if (handTool && style == DollStyle.Sit) p.armR = HoldArm;
                    break;
                }

                case DollStyle.Crouch:
                    p.squash = 0.72f;
                    p.lean = 18f;
                    p.offset.z = -Mathf.Sin(t * 0.4f) * 0.01f; // edging forward, very slowly
                    if (handTool) p.armR = new Vector3(40f, 0, 10f);
                    break;

                case DollStyle.Chop:
                case DollStyle.Hammer:
                {
                    // Wind up over the head, strike fast down in front, a dip on the hit.
                    bool hammer = style == DollStyle.Hammer;
                    float period = (hammer ? 0.75f : 1.15f) / pace;
                    float u = Frac(t / period);
                    float top = hammer ? 120f : 165f, low = hammer ? 50f : ChopLow; // #684: the axe bites the trunk at ChopHeight, not the ground
                    float a = u < 0.62f ? Smooth(low + 5f, top, u / 0.62f) : u < 0.76f ? Mathf.Lerp(top, low, (u - 0.62f) / 0.14f) : Mathf.Lerp(low, low + 5f, (u - 0.76f) / 0.24f);
                    p.armR = new Vector3(a, 0, 8f);
                    p.armL = new Vector3(hammer ? 45f : 30f, 0, -12f);
                    p.extend = hasProp;
                    bool hitNow = u >= 0.74f && u < 0.86f;
                    p.hit = hitNow ? 1f : 0f;
                    p.lean = (hammer ? 12f : 6f) + (hitNow ? 10f : 0f);
                    p.offset.y = hitNow ? -0.006f : 0f;
                    break;
                }

                case DollStyle.Hoe:
                {
                    float period = 1.5f / pace;
                    float u = Frac(t / period);
                    float a = u < 0.6f ? Smooth(40f, 140f, u / 0.6f) : Smooth(140f, 40f, (u - 0.6f) / 0.25f);
                    p.armR = new Vector3(a, 0, 6f);
                    p.armL = new Vector3(a * 0.8f, 0, -6f);
                    p.extend = hasProp;
                    p.lean = 22f;
                    p.hit = u > 0.82f && u < 0.92f ? 1f : 0f;
                    if (pause) { p.lean = 4f; p.armR = new Vector3(20f, 0, 8f); p.armL = new Vector3(20f, 0, -10f); }
                    break;
                }

                case DollStyle.Pick:
                {
                    // Crouched, reaching down and up again; the basket stays in the left hand.
                    float w = Mathf.Sin(t * tau / (0.95f / pace));
                    p.squash = 0.76f;
                    p.lean = 32f;
                    p.armR = new Vector3(55f + w * 25f, 0, 8f);
                    p.armL = new Vector3(30f, 0, -12f);
                    if (pause) { p.squash = 1f; p.lean = 0f; p.armR = new Vector3(0, 0, 14f); p.roll = Mathf.Sin(t * 2f) * 3f; }
                    break;
                }

                case DollStyle.PickBerry: // #361
                case DollStyle.DigRoot:
                case DollStyle.TasteBerry:
                case DollStyle.TipBasket:
                    BerryMotion.Evaluate(style, ref p, t, progress, since);
                    break;

                case DollStyle.Scatter:
                {
                    // Sowing: a slow walk-on-the-spot bob, the right arm flings out to the side.
                    float u = Frac(t / (1.25f / pace));
                    p.armR = new Vector3(30f, 0, u < 0.5f ? Smooth(14f, 85f, u / 0.5f) : Smooth(85f, 14f, (u - 0.5f) / 0.5f));
                    p.armL = new Vector3(45f, 0, -10f);
                    p.offset.y = Mathf.Abs(Mathf.Sin(u * tau)) * 0.006f;
                    p.lean = 8f;
                    break;
                }

                case DollStyle.Fish:
                {
                    // The rod held out over the water, a slow bob. #364: the tugs, bites and the end beat are FishBeats.Apply's (PeopleView and AnimBench call it).
                    p.armR = new Vector3(118f + Mathf.Sin(t * 1.1f) * 3f, 0, 6f);
                    p.armL = new Vector3(70f, 0, -6f);
                    p.extend = hasProp;
                    p.lean = -2f;
                    break;
                }

                // sign-off 2026-11-14 (#651/#677): the camp's hand work, told on what you can see (ChoreBeats)
                case DollStyle.HangWash: LaundryBeats.Hang(ref p, since, count); break; // #705: count = the line's cloths
                case DollStyle.TakeInWash: LaundryBeats.TakeIn(ref p, since, count); break;
                case DollStyle.FeedFire: ChoreBeats.Feed(ref p, ChoreBeats.Clock(ChoreBeats.FeedBeat, t, pace)); break;
                case DollStyle.ScrapeHide: ChoreBeats.Scrape(ref p, ChoreBeats.Clock(ChoreBeats.ScrapeBeat, t, pace)); break;
                case DollStyle.SortBasket: ChoreBeats.Sort(ref p, ChoreBeats.Clock(ChoreBeats.SortBeat, t, pace)); break;
                case DollStyle.Mend: ChoreBeats.Mend(ref p, ChoreBeats.Clock(ChoreBeats.MendBeat, t, pace)); break;
                case DollStyle.RackMove: break; // #700: RackMoveBeats.Apply lays the beat over a rest pose (it needs the plan)

                case DollStyle.Stir:
                    p.extend = hasProp;
                    MealBeats.Stir(ref p, t, pace); // #365 B9.d: the stir, and a taste every fourth stir (the paddle comes out of the pot: upright in the fist)
                    break;

                case DollStyle.EatMeal:
                    // #365 B9.a: seated, the bowl in the left hand, the right hand to the mouth now and then, a lean back full at the end
                    MealBeats.Eat(ref p, t, progress > 0.03f ? since * (1f - progress) / progress : 99f);
                    break;

                case DollStyle.Sweep:
                {
                    float w = Mathf.Sin(t * tau / (1.0f / pace));
                    p.armR = new Vector3(HoldArm.x + 15f, w * 18f, 14f + w * 28f);
                    p.armL = new Vector3(40f, 0, -10f);
                    p.lean = 18f;
                    p.yaw = w * 12f;
                    break;
                }

                case DollStyle.Saw:
                {
                    float w = Mathf.Sin(t * tau / (0.9f / pace));
                    p.armR = new Vector3(50f + w * 28f, 0, 6f);
                    p.armL = new Vector3(50f + w * 28f, 0, -6f);
                    p.lean = 12f + w * 8f;
                    break;
                }

                case DollStyle.Lift:
                {
                    // Bend to pick something up, straighten with it, set it down: a slow lift.
                    float u = Frac(t / (2.4f / pace));
                    float down = 0.5f - 0.5f * Mathf.Cos(u * tau);
                    p.lean = Mathf.Lerp(2f, 34f, down);
                    p.armL = new Vector3(Mathf.Lerp(80f, 40f, down), 0, -8f);
                    p.armR = new Vector3(Mathf.Lerp(80f, 40f, down), 0, 8f);
                    if (handTool) p.armR = HoldArm + new Vector3(down * 30f, 0, 0);
                    if (pause) { p.lean = 2f; p.armL = new Vector3(0, 0, -14f); p.armR = handTool ? HoldArm : new Vector3(0, 0, 14f); }
                    break;
                }

                case DollStyle.Talk:
                case DollStyle.Argue:
                case DollStyle.Haggle:
                {
                    bool argue = style == DollStyle.Argue;
                    float period = argue ? 0.55f : 1.3f;
                    float w = Mathf.Sin(t * tau / period);
                    // Two people facing each other take turns: odd steps talk, even steps listen (the partner's step is opposite).
                    bool talking = argue || (step & 1) == 0;
                    p.offset.y = talking ? Mathf.Max(0f, w) * (argue ? 0.013f : 0.006f) : 0f;
                    p.lean = argue ? 12f + Mathf.Max(0f, w) * 6f : 4f;
                    if (argue) p.armR = new Vector3(150f + w * 20f, 0, 14f);
                    else if (talking) p.armR = new Vector3(30f + Mathf.Max(0f, w) * 35f, 0, 14f);
                    if (style == DollStyle.Haggle) p.armL = new Vector3(30f - Mathf.Min(0f, w) * 35f, 0, -14f);
                    if (handTool && !argue) p.armR = HoldArm;
                    break;
                }

                case DollStyle.Speech:
                {
                    float w = Mathf.Sin(t * tau / 2.2f);
                    p.armR = new Vector3(95f + w * 40f, 0, 30f);
                    p.armL = new Vector3(35f - w * 15f, 0, -22f);
                    p.offset.y = Mathf.Max(0f, Mathf.Sin(t * tau / 1.1f)) * 0.007f;
                    p.lean = -5f;
                    break;
                }

                case DollStyle.Wave:
                    p.armR = new Vector3(0, 0, 155f + Mathf.Sin(t * 14f) * 20f);
                    p.lean = -6f;
                    break;

                case DollStyle.Cheer:
                {
                    float w = Mathf.Abs(Mathf.Sin(t * 5f));
                    p.offset.y = w * 0.035f;
                    p.armL = new Vector3(0, 0, -160f); p.armR = new Vector3(0, 0, 160f);
                    p.lean = -6f;
                    break;
                }

                case DollStyle.Point:
                    p.armR = new Vector3(88f + Mathf.Sin(t * 1.3f) * 6f, 0, 12f);
                    p.lean = 5f;
                    if (handTool) p.armR = HoldArm + new Vector3(60f, 0, 0);
                    break;

                case DollStyle.LookUp:
                    p.lean = -20f + Mathf.Sin(t * 0.8f) * 3f;
                    break;

                case DollStyle.Hop:
                {
                    // Kids at play: hopping round a little circle, faster than a walk (the circle is in the offset).
                    float a = t * 2.4f;
                    p.offset.x = Mathf.Cos(a) * 0.1f;
                    p.offset.z = Mathf.Sin(a) * 0.1f;
                    p.yaw = 180f - a * Mathf.Rad2Deg; // face along the circle (the front is local -z)
                    p.offset.y = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.03f;
                    float sw = Mathf.Sin(t * 9f) * 40f;
                    p.armL = new Vector3(sw, 0, -20f); p.armR = new Vector3(-sw, 0, 20f);
                    p.lean = 10f;
                    break;
                }

                case DollStyle.Toddle:
                case DollStyle.RingDance:
                    KidPlayPoses.Loop(style, ref p, t); // #358
                    break;

                case DollStyle.Mourn:
                    p.lean = 16f;
                    p.armL = new Vector3(15f, 0, -6f); p.armR = new Vector3(15f, 0, 6f);
                    break;

                case DollStyle.Stomp:
                {
                    // Stamping in place: a foot-to-foot bounce, arms out for balance, a little splash of a lean.
                    float s = Mathf.Sin(t * 7f);
                    p.offset.y = Mathf.Abs(s) * 0.022f;
                    p.roll = s * 6f;
                    p.armL = new Vector3(10f, 0, -50f - s * 18f); p.armR = new Vector3(10f, 0, 50f - s * 18f);
                    p.hit = Mathf.Abs(s) < 0.15f ? 1f : 0f; // #359 (B1.d): each stamp lands (every 0.45 s): droplets and a ring in a puddle, dust on dry ground (HitFx)
                    break;
                }

                case DollStyle.Swim:
                {
                    float w = Mathf.Sin(t * 3f);
                    p.offset.y = -0.1f + w * 0.006f;
                    p.armL = new Vector3(0, 0, -90f + w * 40f); p.armR = new Vector3(0, 0, 90f + w * 40f);
                    break;
                }

                case DollStyle.Bell:
                {
                    float u = Frac(t / 1.4f);
                    p.armR = new Vector3(170f - Mathf.Sin(u * Mathf.PI) * 60f, 0, 8f);
                    p.armL = new Vector3(170f - Mathf.Sin(u * Mathf.PI) * 60f, 0, -8f);
                    p.offset.y = -Mathf.Sin(u * Mathf.PI) * 0.008f;
                    break;
                }

                case DollStyle.Bless:
                    p.armL = new Vector3(110f, 0, -28f); p.armR = new Vector3(110f, 0, 28f);
                    p.lean = -3f + Mathf.Sin(t * 0.9f) * 2f;
                    break;

                case DollStyle.Reach:
                    p.armR = new Vector3(165f + Mathf.Sin(t * 2f) * 6f, 0, 10f);
                    p.lean = -8f;
                    break;

                case DollStyle.Stretch:
                {
                    float w = 0.5f + 0.5f * Mathf.Sin(t * 1.2f);
                    p.armL = new Vector3(0, 0, -Mathf.Lerp(30f, 170f, w)); p.armR = new Vector3(0, 0, Mathf.Lerp(30f, 170f, w));
                    p.lean = -6f * w;
                    break;
                }

                case DollStyle.Hang:
                {
                    float w = Mathf.Sin(t * tau / 1.6f);
                    p.armL = new Vector3(140f + w * 25f, 0, -12f); p.armR = new Vector3(140f - w * 25f, 0, 12f);
                    p.lean = -4f;
                    break;
                }

                case DollStyle.Look:
                    p.yaw = Mathf.Sin(t * 0.9f) * 35f;
                    p.armR = new Vector3(0, 0, 150f); // a hand over the eyes, roughly
                    break;

                // ---------------- #92: the glass and the relic moments ----------------
                case DollStyle.LookUpWary:
                    // A step back, arms close, looking up: the camp is a bit scared of the edge of the sky.
                    p.offset.z = 0.03f;
                    p.lean = -14f + Mathf.Sin(t * 0.7f) * 2f;
                    p.armL = new Vector3(18f, 0, -6f); p.armR = new Vector3(18f, 0, 6f);
                    p.squash = 0.96f;
                    break;

                case DollStyle.PressHands:
                {
                    // Both hands flat on the glass, nose close, a little bob on the toes.
                    float w = Mathf.Max(0f, Mathf.Sin(t * 2.2f));
                    p.armL = new Vector3(95f, 0, -18f); p.armR = new Vector3(95f + Mathf.Sin(t * 1.3f) * 8f, 0, 18f);
                    p.lean = 8f;
                    p.offset.y = w * 0.012f;
                    break;
                }

                case DollStyle.WaveSmall:
                    p.offset.z = 0.03f;
                    p.armR = new Vector3(0, 0, 115f + Mathf.Sin(t * 10f) * 15f);
                    p.armL = new Vector3(18f, 0, -6f);
                    p.lean = -4f;
                    break;

                case DollStyle.Flinch:
                {
                    // A jolt back, arms up to the chest, then a held, hunched stillness.
                    float j = Mathf.Clamp01(since / 0.25f);
                    p.offset.z = Mathf.Lerp(0f, 0.05f, j);
                    p.squash = Mathf.Lerp(1f, 0.9f, j);
                    p.lean = -10f * j;
                    p.armL = new Vector3(70f, 0, -30f); p.armR = new Vector3(70f, 0, 30f);
                    break;
                }

                case DollStyle.Peek:
                    p.offset.z = 0.04f;
                    p.squash = 0.86f;
                    p.lean = -14f + Mathf.Sin(t * 1.4f) * 4f;
                    p.armR = new Vector3(150f, 0, 20f); // a hand over the brow, peeking up
                    p.armL = new Vector3(40f, 0, -20f);
                    break;

                case DollStyle.HopBack:
                {
                    float u = Frac(t * 1.6f);
                    p.offset.y = Mathf.Sin(u * Mathf.PI) * 0.03f;
                    p.offset.z = 0.02f + Mathf.Sin(u * Mathf.PI) * 0.02f;
                    p.armL = new Vector3(-20f, 0, -40f); p.armR = new Vector3(-20f, 0, 40f);
                    p.lean = -8f;
                    break;
                }

                case DollStyle.Laugh:
                {
                    // Pointing at the spot, shaking with laughter.
                    float w = Mathf.Abs(Mathf.Sin(t * 9f));
                    p.armR = new Vector3(110f, 0, 12f);
                    p.armL = new Vector3(30f, 0, -40f);
                    p.offset.y = w * 0.012f;
                    p.roll = Mathf.Sin(t * 9f) * 4f;
                    p.lean = -6f;
                    break;
                }

                case DollStyle.Measure:
                    // The rod held up against the glass, the other hand counting along it, slowly sweeping.
                    p.armR = HoldArm + new Vector3(30f, 0, 0);
                    p.armL = new Vector3(120f + Mathf.Sin(t * 1.1f) * 25f, 0, -12f);
                    p.lean = -8f;
                    p.yaw = Mathf.Sin(t * 0.5f) * 10f;
                    break;

                case DollStyle.Knock:
                {
                    // Exactly count knocks, one every half second, then the fist rests at the glass.
                    const float period = 0.5f;
                    float u = since / period;
                    int k = Mathf.FloorToInt(u);
                    bool knocking = since >= 0f && k < Mathf.Max(1, count);
                    float f = Frac(u);
                    float a = knocking ? (f < 0.5f ? Smooth(80f, 105f, f / 0.5f) : Smooth(105f, 80f, (f - 0.5f) / 0.5f)) : 85f;
                    p.armR = new Vector3(a, 0, 8f);
                    p.armL = new Vector3(20f, 0, -10f);
                    p.lean = 6f;
                    p.hit = knocking && f > 0.45f && f < 0.6f ? 1f : 0f;
                    break;
                }

                case DollStyle.Write:
                {
                    // The slate hugged in front, the right hand scribbling.
                    float w = Mathf.Sin(t * 12f);
                    p.armL = new Vector3(70f, 0, -6f);
                    p.armR = new Vector3(65f + w * 6f, w * 10f, 6f);
                    p.lean = 14f;
                    break;
                }

                case DollStyle.Freeze:
                    // The thud: rigid, arms out, no breathing.
                    p.armL = new Vector3(10f, 0, -45f); p.armR = new Vector3(10f, 0, 45f);
                    p.lean = -4f;
                    break;

                case DollStyle.Pray:
                {
                    // fb4 #566: kneeling (the doll sunk, as the pickers crouch), hands together in front, and a clear slow bow: down over two
                    // seconds, held, up a little, a breath, down again (a 6 s round). The head goes with the torso.
                    float k = Frac(t / 6f);
                    float bow = k < 0.3f ? Mathf.SmoothStep(0f, 1f, k / 0.3f) : k < 0.55f ? 1f : k < 0.75f ? Mathf.SmoothStep(1f, 0.2f, (k - 0.55f) / 0.2f) : k < 0.85f ? 0.2f : Mathf.SmoothStep(0.2f, 0f, (k - 0.85f) / 0.15f);
                    p.squash = 0.74f - bow * 0.03f;
                    p.lean = 8f + bow * 30f;
                    p.offset.z = bow * 0.012f;
                    p.armL = new Vector3(70f + bow * 12f, 0, -3f); p.armR = new Vector3(70f + bow * 12f, 0, 3f);
                    break;
                }

                case DollStyle.Bow:
                    p.lean = 32f + Mathf.Sin(t * 0.6f) * 2f;
                    p.armL = new Vector3(10f, 0, -8f); p.armR = new Vector3(10f, 0, 8f);
                    break;

                case DollStyle.PoseBig:
                    // The Keeper Doll's pose, copied by the kids: one hand raised, very big.
                    p.armR = new Vector3(0, 0, 170f);
                    p.armL = new Vector3(0, 0, -60f);
                    p.offset.y = Mathf.Abs(Mathf.Sin(t * 4f)) * 0.01f;
                    p.lean = -5f;
                    break;

                case DollStyle.Lopsided:
                {
                    // A lopsided little dance: hop on one side, tilt, turn.
                    float u = t * 5f;
                    p.offset.y = Mathf.Max(0f, Mathf.Sin(u)) * 0.025f;
                    p.roll = 9f + Mathf.Sin(u) * 6f;
                    p.yaw = Mathf.Sin(t * 1.5f) * 40f;
                    p.armL = new Vector3(0, 0, -100f + Mathf.Sin(u) * 20f); p.armR = new Vector3(0, 0, 60f);
                    break;
                }

                case DollStyle.Taste:
                {
                    // A hand to the mouth and back: chewing, considering.
                    float u = Frac(t / 1.4f);
                    p.armR = new Vector3(u < 0.5f ? Smooth(40f, 135f, u / 0.5f) : 135f - Mathf.Sin((u - 0.5f) * 12f) * 6f, 0, 18f);
                    p.offset.y = u > 0.5f ? Mathf.Abs(Mathf.Sin(t * 8f)) * 0.004f : 0f;
                    p.lean = -3f;
                    break;
                }

                case DollStyle.HoldUp:
                    // Holding the find up high, to the glass.
                    p.armR = new Vector3(160f + Mathf.Sin(t * 3f) * 6f, 0, 10f);
                    p.armL = new Vector3(0, 0, -30f);
                    p.lean = -10f;
                    p.offset.y = Mathf.Abs(Mathf.Sin(t * 3f)) * 0.006f;
                    break;

                default: // Stand: breathing, a slow weight shift
                    p.offset.y = Mathf.Sin(t * 1.6f) * 0.0015f;
                    p.roll = Mathf.Sin(t * 0.5f) * 1.5f;
                    Carry(ref p, slot, hasProp, 0f);
                    break;
            }
            return p;
        }

        /// <summary>The hunt's pose on top of the style's (#283; moved from PeopleView for AnimBench, #352). #362: the overlay is
        /// <see cref="HuntBeats"/> (the creeping stalk, the thrown spear, the shrug, the bend), laid on the pose underneath so it eases in
        /// and out. <paramref name="since"/> is real seconds into the hunt step; <paramref name="stalk"/> the stalk's rhythm.</summary>
        public static void Hunt(ref DollPose pose, HuntPhase phase, float progress, float since = 0f, HuntStalk.Now stalk = default)
        {
            HuntBeats.Apply(ref pose, phase, since, stalk);
        }

        /// <summary>Arms that hold a load: a hand on the head load, both arms round what's hugged, both pushing a barrel.</summary>
        static void Carry(ref DollPose p, PropSlot slot, bool hasProp, float swing)
        {
            if (!hasProp) return;
            switch (slot)
            {
                case PropSlot.Hand: p.armR = HoldArm + new Vector3(swing * 0.3f, 0, 0); break;
                case PropSlot.Head: p.armR = new Vector3(0, 0, 160f); break;
                case PropSlot.Shoulder: p.armR = new Vector3(0, 0, 150f); break;
                case PropSlot.Arms: p.armL = new Vector3(62f, 0, -4f); p.armR = new Vector3(62f, 0, 4f); break;
                case PropSlot.Front: p.armL = new Vector3(48f, 0, -6f); p.armR = new Vector3(48f, 0, 6f); p.lean += 8f; break;
                case PropSlot.Back: p.armL.x *= 0.5f; p.armR.x *= 0.5f; break;
            }
        }
    }
}
