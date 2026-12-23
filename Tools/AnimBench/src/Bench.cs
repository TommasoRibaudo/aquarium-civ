// #352 AnimBench: steps a clip frame by frame the way PeopleView.Drive does (walking from the speed, facing, the pose clock and
// phase, loop step, progress and since, the blend on a change of move, the hunt overlay), then places the doll's parts the way
// PegDollView builds them. Objects answer through the real pure models where there are any (rabbits: Sim.Eco.RabbitHerd.Scare).
//
// What is NOT PeopleView (an approximation, say so when you report): the doll stands exactly on its planned point (no crowd
// easing, no catch-up glide, no slot search: the clip gives the spot), the ground is flat (y = 0), and a rabbit's day is a fixed
// grazing spot (no RabbitHerd.Field wandering).
using System;
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View;
using UnityEngine;
using PropSlot = AquariumCiv.View.PropSlot;

namespace AnimBench
{
    /// <summary>An affine frame: an origin and three axis vectors (columns), scale included. World = O + X*x + Y*y + Z*z.</summary>
    public struct Frame
    {
        public Vector3 O, X, Y, Z;
        public Vector3 Point(Vector3 p) => O + X * p.x + Y * p.y + Z * p.z;
        public Vector3 Dir(Vector3 d) => X * d.x + Y * d.y + Z * d.z;
        /// <summary>A child at local position <paramref name="pos"/>, rotation <paramref name="rot"/>, scale <paramref name="scale"/> (Unity's parent/child TRS).</summary>
        public Frame Child(Vector3 pos, Quaternion rot, Vector3 scale) => new Frame
        {
            O = Point(pos),
            X = Dir(rot * new Vector3(scale.x, 0, 0)),
            Y = Dir(rot * new Vector3(0, scale.y, 0)),
            Z = Dir(rot * new Vector3(0, 0, scale.z)),
        };
        public float[] ToArray() => new[] { O.x, O.y, O.z, X.x, X.y, X.z, Y.x, Y.y, Y.z, Z.x, Z.y, Z.z };
    }

    /// <summary>What one doll is at one frame (everything the track, the renderer and the principle checks need).</summary>
    public struct DollFrame
    {
        public DollPose Pose;
        public DollStyle Style;
        public Vector2 Pos;
        /// <summary>d.yaw (the body's facing, PeopleView) and the drawn yaw (d.yaw + pose.yaw).</summary>
        public float BodyYaw, Yaw;
        public bool Walking;
        public float Speed, Progress, Since;
        public int Segment, Step;
        public HuntPhase Hunt;
        public PropKind Prop;
        public PropSlot Slot;
        /// <summary>#429: the spear's point, degrees above level (PegDollView.AimSpear: SpearBeats.SpearUp), or null for the carry/aim of SpearAim.</summary>
        public float? SpearUp;
        public Frame Body, ArmL, ArmR;
        public Frame? PropFrame;
        public Vector3 HandL, HandR, Head;
        /// <summary>B90 fix: the top of the dressed doll (PegDoll.DressedTop: the hat's crown), as placed.</summary>
        public Vector3 Top;
        /// <summary>B90 fix: the drawn size over the doll's own (PeopleView's d.size: a CampPart's fit; 0 = 1).</summary>
        public float Size;
        /// <summary>The working end of a hand tool (spear point, axe head), else the right hand.</summary>
        public Vector3 Tip;
        /// <summary>#358 play groups: whom this frame's hit lands on (a doll or object id; <see cref="HitEvent.ReleaseTarget"/> for a throw), the round's
        /// payoff (P5), moving in step on purpose (the ring dance: exempt from P6), and driven by a play group at all.</summary>
        public string HitTarget;
        public bool EndBeat, InStep, Playing;
    }

    public struct ObjectFrame
    {
        public Vector3 Pos;
        public float Yaw;
        public string Act;
        public bool Visible;
        public float Phase;
        public Dictionary<string, float> State;
    }

    public static class Bench
    {
        // PeopleView's tuning (copied: PeopleView is a MonoBehaviour, these are its private consts).
        public const float BlendSeconds = 0.16f, WalkStops = 0.03f, WalkStarts = 0.05f;
        public const float FaceFrom = 0.2f, SlowTurn = 110f, VelocityRate = 10f, TurnRate = 9f, MostTurn = 300f;

        /// <summary>PeopleView.Hash01 (a doll's phase is Hash01(key, 5) * 37).</summary>
        public static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>PeopleView.Yaw: the yaw (degrees) that faces from one point to another (the doll's front is local -z).</summary>
        public static float Yaw(Vector2 from, Vector2 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 180f;
        }

        // ---------------------------------------------------------------- the doll's build (PegDoll / PegDollView)
        public const float BodyH = 0.13f, ShoulderX = 0.046f, ArmLen = 0.075f, HeadR = 0.043f, BodyR = 0.055f;
        public static float HeadY => BodyH + 0.04f;
        /// <summary>One doll-width (the tunic's hem across), adult units.</summary>
        public const float DollWidth = 2f * BodyR;
        public const float ToolTilt = 22f;

        /// <summary>PegDoll.SlotPose (copied; PegDoll.cs builds meshes, so it stays out of the bench).</summary>
        public static (Vector3 pos, Quaternion rot) SlotPose(PropSlot slot) => slot switch
        {
            PropSlot.Head => (new Vector3(0, HeadY + HeadR + 0.008f, 0), Quaternion.identity),
            PropSlot.Back => (new Vector3(0, BodyH * 0.75f, 0.062f), Quaternion.identity),
            PropSlot.Shoulder => (new Vector3(ShoulderX * 0.6f, BodyH + 0.008f, 0), Quaternion.Euler(0, 90f, 0)),
            PropSlot.Arms => (new Vector3(0, BodyH * 0.6f, -0.058f), Quaternion.identity),
            PropSlot.Front => (new Vector3(0, 0f, -0.11f), Quaternion.identity),
            _ => (new Vector3(0, -ArmLen, 0), Quaternion.identity),
        };

        /// <summary>The working end of a hand prop in its own frame (from PegDoll.BuildProp's geometry).</summary>
        /// <summary>PegDollView.SpearAim (batch 2): the spear's point leads forward in the doll's frame, whatever the arm does.</summary>
        static Quaternion SpearAim(bool aiming, float lean)
        {
            float e = (aiming ? 12f : 30f) + lean;
            return Quaternion.Euler(e - 90f, 0f, 0f) /* +y (the point) to forward (-z), tipped up e */;
        }

        public static Vector3 ToolTip(PropKind k) => k switch
        {
            PropKind.Spear => new Vector3(0, 0.205f, 0),
            PropKind.Axe => new Vector3(0, 0.115f, -0.056f),
            PropKind.Hoe => new Vector3(0, 0.17f, -0.045f),
            PropKind.Rod => new Vector3(0, 0.29f, 0),
            PropKind.MeasuringRod => new Vector3(0, 0.29f, 0),
            PropKind.Hammer => new Vector3(0, 0.1f, -0.03f),
            PropKind.Broom => new Vector3(0, -0.09f, 0),
            PropKind.Stick => new Vector3(0, 0.18f, 0),
            PropKind.Twig => new Vector3(0, 0.13f, 0), // #359 batch 2: the duel's twig (PegDoll.PropMesh)
            PropKind.Fish => new Vector3(0, -0.01f, -0.012f),
            PropKind.Bucket or PropKind.BucketEmpty or PropKind.BucketMuddy => new Vector3(0, -0.085f, 0), // #360: the bucket's bottom (PegDoll.PropMesh)
            _ => Vector3.zero,
        };

        public static bool IsTool(PropKind k) => k is PropKind.Axe or PropKind.Hoe or PropKind.Spear or PropKind.Fish;

        /// <summary>Places the parts of a doll for a pose (PeopleView.Drive's transform, PegDollView.ApplyArms/SetProp/SetGrip).</summary>
        public static void Place(ref DollFrame f, float s)
        {
            var pose = f.Pose;
            var yawQ = Quaternion.Euler(0, f.BodyYaw + pose.yaw, 0);
            var ground = new Vector3(f.Pos.x, 0f, f.Pos.y);
            var tilt = pose.lying ? Quaternion.Euler(90f, 0, 0) : Quaternion.Euler(-pose.lean, 0, pose.roll);
            var root = new Frame { O = ground + yawQ * (pose.offset * s) + Vector3.up * pose.lift, X = Vector3.right, Y = Vector3.up, Z = Vector3.forward };
            var body = root.Child(Vector3.zero, yawQ * tilt, new Vector3(1f, pose.squash, 1f));
            f.Body = body;
            float sy = BodyH * 0.92f * s, sx = ShoulderX * s;
            f.ArmL = body.Child(new Vector3(-sx, sy, 0), Quaternion.Euler(pose.armL), Vector3.one);
            f.ArmR = body.Child(new Vector3(sx, sy, 0), Quaternion.Euler(pose.armR), Vector3.one);
            f.HandL = f.ArmL.Point(new Vector3(0, -ArmLen * s, 0));
            f.HandR = f.ArmR.Point(new Vector3(0, -ArmLen * s, 0));
            f.Head = body.Point(new Vector3(0, HeadY * s, 0));
            f.Top = body.Point(new Vector3(0, AquariumCiv.View.PegDoll.DressedTop * s, 0));
            f.Tip = f.HandR;
            f.PropFrame = null;
            if (f.Prop == PropKind.None) return;
            var (pos, rot) = SlotPose(f.Slot);
            float ps = Mathf.Lerp(1f, s, 0.5f);
            if (f.Slot == PropSlot.Hand && ((f.Prop == PropKind.Basket && BerryMotion.BasketInLeft(f.Style)) || f.Prop == PropKind.Bowl)) // #365: the meal's bowl rides in the left hand too
            {
                // #361: the basket in the left hand, upright for the arm pose it is held at (PegDollView.HoldInLeft)
                float roll = f.Style == DollStyle.TipBasket ? BerryMotion.TipRoll(f.Since) : 0f, lift = f.Style == DollStyle.TipBasket ? BerryMotion.TipLift(f.Since) * BerryMotion.TipLiftHeight * s : 0f; // #361: rolled over the pile (BerryPickView)
                f.PropFrame = f.ArmL.Child(new Vector3(-pos.x, pos.y, pos.z) * s + new Vector3(0f, lift, 0f), Quaternion.Euler(-roll, 0f, 0f) * Quaternion.Inverse(Quaternion.Euler(f.Pose.armL)) * rot, Vector3.one * ps);
            }
            else if (f.Slot == PropSlot.Hand && f.Prop == PropKind.Rabbit)
            {
                // look-fix (PegDollView.HangRabbit): the catch hangs from the fist by its scruff, head up, turned with the doll only
                var hang = yawQ * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                var scruff = new Vector3(0f, -0.004f, 0.078f) * 0.64f; // PegDoll.RabbitScruff
                var fist = f.ArmR.Point(pos * s);
                f.PropFrame = new Frame { O = fist - hang * (scruff * ps), X = hang * new Vector3(ps, 0, 0), Y = hang * new Vector3(0, ps, 0), Z = hang * new Vector3(0, 0, ps) };
            }
            else if (f.Slot == PropSlot.Hand)
            {
                var rest = Quaternion.Inverse(Quaternion.Euler(-35f, 0, 10f)) * Quaternion.Euler(0, 0, IsTool(f.Prop) ? -ToolTilt : 0f) * rot;
                var grip = f.Prop == PropKind.Spear ? Quaternion.Inverse(Quaternion.Euler(f.Pose.armR)) * (f.SpearUp.HasValue ? Quaternion.Euler(f.SpearUp.Value + pose.lean - 90f, 0f, 0f) : SpearAim(pose.extend, pose.lean)) /* #429: PegDollView.SpearAt */ : f.Prop == PropKind.Pot ? Quaternion.Inverse(Quaternion.Euler(f.Pose.armR)) * rot : DollMotion.GripRotation(rest, f.Prop, DollMotion.StrikeGrip(pose, f.Prop)); // batch 2: PegDollView.SpearAim; batch 5: a pot stays upright in the hand
                var pr = f.ArmR.Child(pos * s, grip, Vector3.one * ps);
                f.PropFrame = pr;
                if (ToolTip(f.Prop) != Vector3.zero) f.Tip = pr.Point(ToolTip(f.Prop));
            }
            else if (f.Style == DollStyle.TipBasket && f.Prop == PropKind.Basket)
            {
                // #361: the tip at the stash: the basket lifts off the chest and rolls forward (PegDollView's prop, turned by BerryPickView)
                float lift = BerryMotion.TipLift(f.Since) * BerryMotion.TipLiftHeight * s, roll = BerryMotion.TipRoll(f.Since);
                f.PropFrame = body.Child(pos * s + new Vector3(0f, lift, 0f), Quaternion.Euler(-roll, 0f, 0f) * rot, Vector3.one * ps);
            }
            else if (f.Slot == PropSlot.Shoulder && f.Prop == PropKind.Rabbit) // look-fix (PegDollView.SetProp): over one shoulder, head down the back
                f.PropFrame = body.Child(new Vector3(ShoulderX * 0.9f, BodyH + 0.012f, 0.01f) * s, Quaternion.Euler(-12f, 0f, 0f), Vector3.one * ps);
            else f.PropFrame = body.Child(pos * s, rot, Vector3.one * ps);
        }
    }

    /// <summary>One doll's running state between frames (PeopleView.Doll).</summary>
    sealed class DollState
    {
        public DollSpec Spec;
        public Vector2 Pos;
        public float Yaw, Speed, Stride;
        public Vector2 Velocity;
        public bool Walking, Placed;
        public DollPose Pose, BlendFrom;
        public DollStyle Drew;
        public float BlendT = Bench.BlendSeconds;
        public DollFrame Last;
        /// <summary>#361: when the doll stood still at the pile and began tipping (PeopleView.Doll.tipStart).</summary>
        public float TipStart;
        /// <summary>B90 fix: the drawn size (PeopleView's d.size), eased toward the segment's fit.</summary>
        public float Size = 1f;
    }

    /// <summary>One object's running state (a rabbit's scare, a bush's berries).</summary>
    sealed class ObjectState
    {
        public ObjectSpec Spec;
        public RabbitHerd.Scare Scare;
        public float Berries, DropClock;
        public bool PickerHit;
        public ObjectFrame Last;
        public Vector3 ArcFrom, ArcTo;
        /// <summary>#365: the pot's last stir count (steam on each new one).</summary>
        public int LastStir = int.MinValue;
        public bool ArcLaunched, Startled;
        public float RippleT = -1f; public int Ripples; // #360
        /// <summary>#897: the pass being flown and where it left the giver's hands.</summary>
        public CarryLeg Leg; public Vector3 LegFrom;
        /// <summary>B86: a carried thing's current place and tilt, and the step it is moving to.</summary>
        public Vector3 CarryPos; public float CarryTilt; public int CarryStep = -1; public Vector3 CarryFrom; public float CarryTiltFrom; public bool CarryPlaced;
        /// <summary>B86 d: a rolled barrel: how far it has rolled (u), where it was last frame, the yaw it lies at.</summary>
        public float CarryRoll, CarryYaw; public Vector3? CarryRollLast; public bool CarryRolledOnce;
    }

    public sealed partial class Simulator
    {
        readonly Clip clip;
        readonly List<DollState> dolls = new List<DollState>();
        readonly List<ObjectState> objects = new List<ObjectState>();
        readonly RabbitHerd.Field field;
        readonly List<float> px = new List<float>(), pz = new List<float>(), none = new List<float>();

        public Simulator(Clip clip)
        {
            this.clip = clip;
            foreach (var d in clip.Dolls) dolls.Add(new DollState { Spec = d });
            foreach (var o in clip.Objects)
            {
                var st = new ObjectState { Spec = o };
                if (o.Kind == "rabbit") st.Scare = new RabbitHerd.Scare();
                if (o.State.TryGetValue("berries", out var b)) st.Berries = b;
                objects.Add(st);
            }
            // The rabbits' field: all green, so a scared rabbit may bound anywhere in the box.
            field = new RabbitHerd.Field();
            var cover = new byte[EcoLand.N];
            for (int i = 0; i < cover.Length; i++) cover[i] = (byte)EcoCover.Grass;
            field.Refresh(cover, new bool[EcoLand.N], 352, -1);
            SetUpPlay(); // #358
            SetUpPair(); // #363
            SetUpMeal(); // #365
        }

        /// <summary>Runs the clip: the warm-up (not recorded), then every frame.</summary>
        public Track Run()
        {
            var track = new Track(clip);
            float dt = clip.Dt;
            int warm = (int)Math.Round(clip.Warmup * clip.Fps);
            bool first = true;
            for (int i = -warm; i < clip.FrameCount; i++)
            {
                float t = i * dt;
                Step(t, first ? 0f : dt);
                first = false;
                if (i >= 0) track.Record(i, t, dolls.ConvertAll(d => d.Last), objects.ConvertAll(o => o.Last));
            }
            track.ArcEvents.AddRange(ArcEvents); // #358
            track.ArcEvents.AddRange(clip.ArcEvents); // #897
            track.Finish();
            return track;
        }

        void Step(float t, float dt)
        {
            float tc = Mathf.Max(0f, t); // during the warm-up the timeline holds its first moment, while the doll's own clock runs
            foreach (var d in dolls) StepDoll(d, t, tc, dt);
            StepPlayFx(t); // #359
            foreach (var o in objects) StepObject(o, tc, dt, t >= 0f);
        }

        DollState DollById(string id) => dolls.Find(d => d.Spec.Id == id);
        ObjectState ObjectById(string id) => objects.Find(o => o.Spec.Id == id);

        Vector2? Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var d = DollById(id);
            if (d != null) return d.Placed ? d.Pos : d.Spec.At(0f).From;
            var o = ObjectById(id);
            if (o != null) { var p = o.Last.State != null ? o.Last.Pos : o.Spec.Pos; return new Vector2(p.x, p.z); }
            throw new ClipException($"face/target '{id}' is neither a doll nor an object");
        }

        readonly Dictionary<ObjectSpec, AquariumCiv.Life.RackMovePlan> rackPlans = new Dictionary<ObjectSpec, AquariumCiv.Life.RackMovePlan>();

        /// <summary>#700: the "rackmove" object's plan: state kind (0 fish, 1 hide), fx, fz, oldAngle, newAngle, cargo, fresh, start (clip seconds).</summary>
        AquariumCiv.Life.RackMovePlan RackPlanOf(ObjectSpec o)
        {
            if (rackPlans.TryGetValue(o, out var p)) return p;
            var st = o.State;
            p = AquariumCiv.Life.RackMovePlan.Make((AquariumCiv.Life.RackKind)(int)st["kind"], st["fx"], st["fz"], st["oldAngle"], st["newAngle"], (int)st["cargo"], (int)st["fresh"]);
            rackPlans[o] = p;
            return p;
        }

        void StepDoll(DollState d, float t, float tc, float dt)
        {
            if (StepPlayDoll(d, t, dt)) return; // #358: a play group drives this doll
            if (StepPairDoll(d, t, dt)) return; // #363: a pair moment drives this doll
            if (StepToddleDoll(d, t, dt)) return; // 2026-11-06: a toddler after its carer
            var spec = d.Spec;
            int si = spec.IndexAt(tc);
            var seg = spec.Segments[si];
            float since = Mathf.Max(0f, tc - seg.T0);
            float progress = Mathf.Clamp01(since / seg.Length);
            bool hunting = seg.Hunt != HuntPhase.None;
            var stalkNow = default(HuntStalk.Now);
            if (seg.Hunt == HuntPhase.Stalk) stalkNow = HuntStalk.Sample(since, seg.FreezeA, seg.FreezeB);
            var plan = seg.Moves ? Vector2.Lerp(seg.From, seg.To, seg.Hunt == HuntPhase.Stalk ? stalkNow.fraction : seg.Glide > 0f ? Mathf.Clamp01(since / seg.Glide) /* #917: the glide's steady side step, then still */ : progress) : seg.From;   // #362: seven creeping steps

            // #700 (B27): at a rack move: where the plan says the person stands (PeopleView.Drive's rackNow), and what they face
            AquariumCiv.Life.RackMovePlan rackPlan = null; var rackRole = AquariumCiv.Life.RackRole.Lifter; float rackSince = 0f; Vector2? rackFace = null;
            if (seg.AtRack != null && ObjectById(seg.AtRack) is ObjectState rackObj)
            {
                rackPlan = RackPlanOf(rackObj.Spec);
                rackRole = string.Equals(seg.Role, "Carrier", StringComparison.OrdinalIgnoreCase) ? AquariumCiv.Life.RackRole.Carrier : AquariumCiv.Life.RackRole.Lifter;
                rackSince = Mathf.Clamp(tc - rackObj.Spec.State["start"], 0f, rackPlan.total - 0.001f);
                rackPlan.Stand(rackRole, rackSince, out float rsx, out float rsz, out float rmx, out float rmz, out _);
                plan = new Vector2(rsx, rsz); rackFace = new Vector2(rmx, rmz);
            }
            // #705: at a washing line: on its out side at the cloth the beat is at (PeopleView.LaundryStand), facing the cord; the side step is part of the beat
            Vector2? lineFace = null;
            if (seg.AtLine != null && ObjectById(seg.AtLine) is ObjectState lo)
            {
                float yawL = lo.Spec.Yaw * Mathf.Deg2Rad;
                var along = new Vector2(Mathf.Cos(yawL), Mathf.Sin(yawL)); var outD = new Vector2(along.y, -along.x);
                int n = Mathf.Max(1, seg.Count);
                float at = seg.Activity == ActivityKind.TakeInWashing
                    ? AquariumCiv.Life.Laundry.SlotAlong(AquariumCiv.View.LaundryBeats.PluckingCloth(since, n), n)
                    : AquariumCiv.View.LaundryBeats.HangAlong(since, n, 1f);
                var c = new Vector2(lo.Spec.Pos.x, lo.Spec.Pos.z);
                plan = c + along * at + outD * AquariumCiv.Life.Laundry.StandOut;
                lineFace = plan - outD;
            }
            var prev = d.Pos;
            bool jump = !d.Placed || dt <= 0f;
            d.Pos = plan;
            float inst = !jump ? (d.Pos - prev).magnitude / dt : 0f;
            d.Speed = Mathf.Lerp(d.Speed, inst, dt > 0f ? 1f - Mathf.Exp(-dt * 10f) : 1f);
            d.Placed = true;
            if (d.Speed > Bench.WalkStarts) d.Walking = true; else if (d.Speed < Bench.WalkStops) d.Walking = false;
            bool walking = d.Walking && rackPlan == null && !lineFace.HasValue && !seg.BeatStep && seg.Glide <= 0f; // #700 carry legs; #705 side step: part of the beat; #917 a camp glide

            var style = seg.Style;
            var kind = seg.Activity ?? ActivityKind.None;
            bool keepsHunch = hunting && seg.Hunt is HuntPhase.Stalk or HuntPhase.Strike or HuntPhase.Bolt or HuntPhase.PullSpear or HuntPhase.PickUp or HuntPhase.HoldUp;   // PeopleView.keepsHunchStyle
            if (walking && style != DollStyle.Hop && !keepsHunch) style = kind == ActivityKind.RunOver || (spec.Kid && kind == ActivityKind.Play) ? DollStyle.Run : DollStyle.Walk;
            if (seg.Hidden) style = DollStyle.Hidden;

            // Facing: along the walk, else the partner, else what the clip says to face.
            Vector2? face = null;
            float? faceAngle = null;
            switch (seg.Face.Kind)
            {
                case FaceKind.Point: face = seg.Face.Point; break;
                case FaceKind.Angle: faceAngle = seg.Face.Angle; break;
                case FaceKind.Ref: face = Resolve(seg.Face.Ref); break;
            }
            if (rackFace.HasValue) face = rackFace;
            if (lineFace.HasValue) face = lineFace;
            float want = d.Yaw;
            if (jump) d.Velocity = Vector2.zero;
            else d.Velocity = Vector2.Lerp(d.Velocity, (d.Pos - prev) / dt, 1f - Mathf.Exp(-dt * Bench.VelocityRate));
            if (walking && !(hunting && face.HasValue)) { if (d.Velocity.sqrMagnitude > 0.05f * 0.05f) want = Bench.Yaw(Vector2.zero, d.Velocity); }
            else
            {
                var partner = seg.Partner != null ? DollById(seg.Partner) : null;
                if (partner != null && partner.Placed && (partner.Pos - d.Pos).sqrMagnitude < 0.6f * 0.6f && partner.Pos != d.Pos) want = Bench.Yaw(d.Pos, partner.Pos);
                else if (face.HasValue && (face.Value - d.Pos).sqrMagnitude > 1e-5f) want = Bench.Yaw(d.Pos, face.Value);
                else if (faceAngle.HasValue) want = faceAngle.Value;
            }
            var bendTo = ToddleBendTo(d, walking, style, clip.Clock + t); // 2026-11-06, as PeopleView: a carer turns to its plopped toddler
            if (bendTo.HasValue && (bendTo.Value - d.Pos).sqrMagnitude > 1e-5f) want = Bench.Yaw(d.Pos, bendTo.Value);
            float most = walking || seg.Moves ? Mathf.Lerp(Bench.SlowTurn, Bench.MostTurn, d.Speed / Bench.FaceFrom) : Bench.MostTurn;
            d.Yaw = dt > 0f ? d.Yaw + Mathf.Clamp(Mathf.DeltaAngle(d.Yaw, want) * (1f - Mathf.Exp(-dt * Bench.TurnRate)), -most * dt, most * dt) : want;

            // Pose (PeopleView.Drive: phase, loop step, since, stride).
            float time = clip.Clock + t;
            float phase = time + spec.Phase - (seg.CopiesPartner ? 0.35f : 0f);
            if (seg.Partner != null && !seg.CopiesPartner && kind is ActivityKind.Chat or ActivityKind.Argue)
            {
                var p = clip.Doll(seg.Partner);
                if (p != null) phase += spec.Seed < p.Seed ? 0f : 0.65f;
            }
            int steps = seg.Steps;
            int step = seg.Step ?? (steps <= 1 ? 0 : (int)(since / Mathf.Max(1e-3f, seg.StepSeconds)) % steps);
            // PeopleView.HuntProp: the spear leaves the hand at the release and is back after the pull; the catch is lifted into the hand
            var propKind = seg.Prop; var propSlot = seg.Slot;
            // #365, as PeopleView.Drive: a seated eater waits for its bowl (Sit), then eats from it; someone at the fire gets up to poke it with a stick
            if (style == DollStyle.EatMeal && !walking)
            {
                if (MealWaiting(d, t)) style = DollStyle.Sit;
                else if (seg.Prop == PropKind.None && seg.Bowl) { propKind = PropKind.Bowl; propSlot = PropSlot.Hand; }
            }
            bool poking = MealPoking(d, t, out float pokeSince);
            if (poking) { propKind = PropKind.Stick; propSlot = PropSlot.Hand; }
            if (hunting)
                switch (seg.Hunt)
                {
                    case HuntPhase.Strike: if (!seg.Poke && since >= HuntTiming.ReleaseAt) propKind = PropKind.None; break;
                    case HuntPhase.PullSpear: if (since < HuntTiming.PullSeconds * HuntTiming.PullTakeAt) propKind = PropKind.None; break;
                    case HuntPhase.PickUp: if (since >= HuntTiming.PickUpSeconds * HuntTiming.PickTakeAt) { propKind = PropKind.Rabbit; propSlot = PropSlot.Hand; } break;
                    case HuntPhase.HoldUp: propKind = PropKind.Rabbit; propSlot = PropSlot.Hand; break;
                }
            if (propKind == PropKind.BucketEmpty && style == DollStyle.DrawWater && WaterBeats.Full(since, spec.Seed, seg.Queue)) // #360: full from the start of the lift
                propKind = seg.Muddy ? PropKind.BucketMuddy : PropKind.Bucket;
            // #364, as PeopleView.Drive: the fishing runs on the block's seconds (consecutive Fish segments are one block); in the end beat the catch is on the stick
            float fishS = 0f, fishLeft = 99f;
            bool fishing = kind == ActivityKind.Fish && style == DollStyle.Fish;
            bool spearing = fishing && seg.Prop == PropKind.Spear; // #429 (B16.b), as PeopleView.Drive: a Fish block with the spear is spearing
            if (spearing) fishing = false;
            float? spearUp = null;
            if (fishing || spearing)
            {
                FishBlock(spec, si, out float blockStart, out float blockEnd);
                fishS = Mathf.Max(0f, tc - blockStart); fishLeft = blockEnd - tc;
                if (spearing ? SpearBeats.HoldsFish(spec.Seed, fishS, fishLeft, seg.Rate) : FishBeats.HoldsFish(spec.Seed, fishS, fishLeft, seg.Rate)) { propKind = PropKind.Fish; propSlot = PropSlot.Hand; }
                if (spearing) spearUp = SpearBeats.SpearUp(fishS, spec.Seed, fishLeft, seg.Rate);
            }
            bool holds = propKind != PropKind.None && propKind != PropKind.Mask;
            d.Stride = Mathf.Repeat(d.Stride + DollMotion.Cadence(style, d.Speed) * Mathf.PI * dt, Mathf.PI * 2f);
            if (style == DollStyle.TipBasket) // #361, as PeopleView.Drive: the tip runs from the first frame the doll stands still
            {
                if (d.Drew != DollStyle.TipBasket) d.TipStart = time;
                since = time - d.TipStart;
            }
            float actSince = seg.ActT0.HasValue ? Mathf.Max(0f, tc - seg.ActT0.Value) : since; // batch 2: a sliced step runs one clock
            float actProgress = seg.ActT0.HasValue && seg.ActT1.Value > seg.ActT0.Value ? Mathf.Clamp01(actSince / (seg.ActT1.Value - seg.ActT0.Value)) : progress;
            var pose = DollMotion.Evaluate(style, phase, seg.Pace, step, steps, propSlot, holds, d.Speed, actProgress, actSince, seg.Count, d.Stride);
            if (rackPlan != null) AquariumCiv.View.RackMoveBeats.Apply(ref pose, rackPlan, rackRole, rackSince, d.Stride, holds); // #700 (B27)
            if (style != d.Drew)
            {
                d.BlendFrom = d.Pose;
                d.BlendT = pose.hidden || pose.lying || d.Pose.hidden || d.Pose.lying || jump ? Bench.BlendSeconds : 0f;
                d.Drew = style;
            }
            if (d.BlendT < Bench.BlendSeconds)
            {
                d.BlendT += dt;
                pose = DollMotion.Blend(d.BlendFrom, pose, Mathf.SmoothStep(0f, 1f, d.BlendT / Bench.BlendSeconds));
            }
            if (hunting && seg.Poke && seg.Hunt == HuntPhase.Strike) // #1092, as PeopleView.Drive
            {
                float far = (face.HasValue ? (face.Value - d.Pos).magnitude : HuntBeats.PokeFar) / spec.Scale;
                HuntBeats.PokePose(ref pose, since, far);
                spearUp = HuntBeats.PokeSpearUp(since, far);
            }
            else if (hunting) DollMotion.Hunt(ref pose, seg.Hunt, progress, since, stalkNow);
            // #363, as PeopleView.Drive: the chat on the pair's shared clock (listener nods, open hand, shared laugh)
            var chatMate = style == DollStyle.Talk && seg.Partner != null && (kind is ActivityKind.Chat or ActivityKind.Court or ActivityKind.Visit) ? clip.Doll(seg.Partner) : null;
            if (chatMate != null)
                PairBeats.Talk(ref pose, PairBeats.TalkAt(spec.Seed, chatMate.Seed, clip.Clock + t, Mathf.Max(0f, ChatEnd(spec, si) - tc)), Desync.Of(spec.Seed, 363).amp, holds);
            if (seg.Plan != null) MomentBeats.Apply(ref pose, seg.Plan, seg.Member, seg.StepIndex, tc, out _); // #370, as PeopleView's StagedPose hook
            if (seg.Pose != null) seg.Pose(ref pose, Mathf.Max(0f, tc - seg.T0), seg.Length); // #789: a camp scene's pose, as PeopleView lays a CampPart's (walking too: poseWalking)
            if (poking) MealBeats.Poke.Apply(ref pose, pokeSince); // #365 B9.c
            if (kind == ActivityKind.FetchWater) // #360, as PeopleView.Drive
            {
                if (style == DollStyle.DrawWater) WaterBeats.Apply(ref pose, since, spec.Seed, seg.Queue);
                else if (style == DollStyle.Walk && seg.Moves) WaterBeats.Heavy(ref pose, d.Stride);
            }
            if (fishing) FishBeats.Apply(ref pose, fishS, spec.Seed, fishLeft, seg.Rate); // #364
            else if (spearing) SpearBeats.Apply(ref pose, fishS, spec.Seed, fishLeft, seg.Rate); // #429
            if (kind == ActivityKind.HangFish && style == DollStyle.Hang && !walking) RackSmokeBeats.HangAndFan(ref pose, since); // #429 (B16.c), as PeopleView.Drive
            if (bendTo.HasValue) ToddleFollow.CarerPose(ref pose, DollById(clip.Toddle.Toddler).Spec.Seed, clip.Clock + t); // 2026-11-06
            d.Pose = pose;
            // B90 fix, as PeopleView.Drive: a fit (inside a shop's opening) eases the drawn size while seen, sets it at once out of view
            // #935, as PeopleView.Drive: and under a door or roof of the place (the clip's "roofs"), fitted to it where the doll stands
            float fitNow = seg.FitDeep ? seg.Fit : AquariumCiv.View.Headroom.Min(seg.Fit, AquariumCiv.View.Headroom.FitAt(clip.Roofs, d.Pos, pose.lift));
            d.Size = PegDoll.EaseSize(d.Size, PegDoll.SizeToFit(fitNow, spec.Scale, seg.FitDeep), pose.hidden || jump, dt);

            var f = new DollFrame
            {
                Pose = pose, Style = style, Pos = d.Pos, BodyYaw = d.Yaw, Yaw = d.Yaw + pose.yaw, Walking = walking, Speed = d.Speed,
                Progress = progress, Since = since, Segment = si, Step = step, Hunt = seg.Hunt, Prop = propKind, Slot = propSlot, SpearUp = spearUp,
                Size = d.Size,
            };
            Bench.Place(ref f, spec.Scale * d.Size);
            d.Last = f;
        }

        /// <summary>#364: a fishing block is the run of consecutive segments with the Fish activity (the loop, then the end beat's own segment for the principles).</summary>
        static void FishBlock(DollSpec spec, int si, out float start, out float end)
        {
            int a = si, b = si;
            while (a > 0 && spec.Segments[a - 1].Activity == ActivityKind.Fish) a--;
            while (b + 1 < spec.Segments.Count && spec.Segments[b + 1].Activity == ActivityKind.Fish) b++;
            start = spec.Segments[a].T0; end = spec.Segments[b].T1;
        }

        /// <summary>#363: when the chat ends (the planner's one activity may be several segments in a clip: an end-beat segment follows it).</summary>
        static float ChatEnd(DollSpec spec, int si)
        {
            var seg = spec.Segments[si];
            while (si + 1 < spec.Segments.Count && spec.Segments[si + 1].Activity == seg.Activity && spec.Segments[si + 1].Partner == seg.Partner) si++;
            return spec.Segments[si].T1;
        }

        void StepObject(ObjectState o, float t, float dt, bool live)
        {
            var s = o.Spec;
            var f = new ObjectFrame { Pos = s.Pos, Yaw = s.Yaw, Act = "", Visible = true, State = new Dictionary<string, float>(s.State) };
            switch (s.Kind)
            {
                case "rabbit": StepRabbit(o, ref f, t, dt); break;
                case "water": case "pond": case "puddle":
                {
                    // #360: the ripple ring answers a dip on the contact frame (HitFx draws it in the game): act "ripple" for 0.9 s after a hit aimed at it
                    foreach (var dd in dolls) if (dd.Placed && dd.Last.Pose.hit > 0.5f && (dd.Last.Playing ? dd.Last.HitTarget == s.Id : dd.Spec.Segments[dd.Last.Segment].Target == s.Id)) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; } // #359: a play group's splash too
                    f.Act = live && o.RippleT >= 0f && t - o.RippleT < 0.9f ? "ripple " + o.Ripples : ""; // a new ring is a new answer
                    break;
                }
                case "tree": // #359: a slap on the trunk sways the crown (HitFx's tree shake) for 0.5 s
                    if (PlayHitOn(s.Id)) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; }
                    f.Act = live && o.RippleT >= 0f && t - o.RippleT < 0.5f ? "sway " + o.Ripples : "";
                    break;
                case "stash":
                {
                    // #361: the pile squashes (0.88 -> 1, StashProps.Bump) on each hit aimed at it: act "squash n" for 0.6 s, state squash = the scale
                    foreach (var dd in dolls) if (dd.Placed && dd.Last.Pose.hit > 0.5f && dd.Spec.Segments[dd.Last.Segment].Target == s.Id) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; }
                    float age = o.RippleT >= 0f ? t - o.RippleT : 99f;
                    f.Act = live && age < 0.6f ? "squash " + o.Ripples : "";
                    f.State["squash"] = live && age < 0.6f ? 1f - 0.12f * Mathf.Exp(-age / 0.12f) * Mathf.Cos(age * Mathf.PI * 4f) : 1f;
                    break;
                }
                case "pot":
                {
                    // #365: steam (2 blobs) at the top of each stir of the cook it follows: act "steam n" for 1.2 s
                    var cook = s.Follows != null ? DollById(s.Follows) : null;
                    if (cook != null && cook.Placed && cook.Last.Style == DollStyle.Stir)
                    {
                        int idx = MealBeats.StirIndex(clip.Clock + t + cook.Spec.Phase, cook.Spec.At(Mathf.Max(0f, t)).Pace, out _, out _);
                        if (o.LastStir != int.MinValue && idx > o.LastStir && live) { o.Ripples++; o.RippleT = t; }
                        o.LastStir = idx;
                    }
                    f.Act = live && o.RippleT >= 0f && t - o.RippleT < 1.2f ? "steam " + o.Ripples : "";
                    break;
                }
                case "fire":
                {
                    // #370: the fire flares on a hit aimed at it (HitFx and the fire's look draw it in the game): act "flare" for 0.4 s
                    foreach (var dd in dolls) if (dd.Placed && dd.Last.Pose.hit > 0.5f && dd.Spec.Segments[dd.Last.Segment].Target == s.Id) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; }
                    f.Act = live && o.RippleT >= 0f && t - o.RippleT < 0.4f ? "flare " + o.Ripples : "";
                    break;
                }
                case "bundle":
                {
                    // #370: the newborn between its parent's hands (held in the arms, then lifted high)
                    var holder = s.Follows != null ? DollById(s.Follows) : null;
                    if (holder != null && holder.Placed) f.Pos = (holder.Last.HandL + holder.Last.HandR) * 0.5f + new Vector3(0f, 0.012f, 0f);
                    break;
                }
                case "mark":
                {
                    // #370: the new chief's gold mark over the head: it pops on a hit aimed at it (act "pop" for 0.4 s)
                    var holder = s.Follows != null ? DollById(s.Follows) : null;
                    if (holder != null && holder.Placed) f.Pos = new Vector3(holder.Last.Pos.x, 0.26f * holder.Spec.Scale, holder.Last.Pos.y); // over the head, steady (the band, not the bob)
                    foreach (var dd in dolls) if (dd.Placed && dd.Last.Pose.hit > 0.5f && dd.Spec.Segments[dd.Last.Segment].Target == s.Id) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; }
                    f.Act = live && o.RippleT >= 0f && t - o.RippleT < 0.4f ? "pop " + o.Ripples : "";
                    break;
                }
                case "songbird": // #430 B17.b: the game's own flight (in, the hops, up and round once after the shoo, back, off)
                {
                    var off = BerryRabbitScenes.BirdAt(t - s.BirdT0, CampGeo5.HomeToCam, out bool flying, out bool shown);
                    f.Pos = s.Pos + off; f.Visible = shown; f.Act = flying ? "fly" : "perch";
                    break;
                }
                case "mill": // #930: the game's B89 plan (the body's yaw, the sails' spin, each cloth)
                {
                    if (s.Mill == null) break;
                    var m = s.Mill(Mathf.Max(0f, t));
                    f.Yaw = m.bodyYaw; f.Act = m.held ? "held" : "";
                    f.State["bodyYaw"] = m.bodyYaw; f.State["lotYaw"] = m.lotYaw; f.State["spin"] = m.spin; f.State["base"] = m.baseAngle;
                    f.State["squash"] = m.squash; f.State["town"] = m.town ? 1f : 0f; f.State["held"] = m.held ? 1f : 0f;
                    f.State["cloth0"] = m.c0; f.State["cloth1"] = m.c1; f.State["cloth2"] = m.c2; f.State["cloth3"] = m.c3;
                    break;
                }
                case "duck": case "duckling":
                {
                    // #428: the game's DuckFrame: where, the hop, the facing, the act, the wings, the neck, the tail
                    if (s.Duck == null) break;
                    var fr = s.Duck(Mathf.Max(0f, t));
                    f.Pos = new Vector3(fr.pos.x, fr.hop, fr.pos.y); f.Yaw = fr.yaw; f.Act = fr.act.ToString();
                    f.State["wing"] = fr.wing; f.State["neck"] = fr.neck; f.State["tail"] = fr.tail; f.State["land"] = fr.onLand ? 1f : 0f;
                    break;
                }
                case "bush":
                case "root": // #361: a spot of dry ground that gives up a root on each of the digger's hits
                {
                    var picker = s.PickedBy != null ? DollById(s.PickedBy) : null;
                    if (live && picker != null && s.State.ContainsKey("dropOnHit"))
                    {
                        // #361: the view takes a dot on each of the picker's hits (BerryPickView)
                        bool h = picker.Last.Pose.hit > 0.5f;
                        if (h && !o.PickerHit && o.Berries > 0f) o.Berries -= 1f;
                        o.PickerHit = h;
                    }
                    else if (live && picker != null && picker.Last.Style is DollStyle.Pick or DollStyle.PickBerry && o.Berries > 0f)
                    {
                        o.DropClock += dt;
                        if (o.DropClock >= s.DropEvery) { o.DropClock -= s.DropEvery; o.Berries -= 1f; }
                    }
                    f.State["berries"] = o.Berries;
                    break;
                }
            }
            if (s.Drive != null && !s.Drive(t, f.State)) f.Visible = false; // #897
            if (s.Soup != null) s.Soup(t, id => id != null && DollById(id) is { } dh && dh.Placed ? (dh.Last.HandL + dh.Last.HandR) * 0.5f : Vector3.zero, f.State); // #1101
            if (s.Legs != null) StepLegs(o, ref f, t); // #897
            if (s.Carry != null) StepCarry(o, ref f, t);
            if ((JoltKinds.Contains(s.Kind) || (s.State != null && s.State.ContainsKey("jolt"))) && f.Visible)
            {
                // B86: a house piece (or a thing on it) jolts on a hit aimed at it: act "jolt n" over the contact (and a frame after) (the view's small wobble)
                foreach (var dd in dolls) if (dd.Placed && dd.Last.Pose.hit > 0.5f && dd.Spec.Segments[dd.Last.Segment].Target == s.Id) { if (o.RippleT < 0f || t - o.RippleT > 0.15f) o.Ripples++; o.RippleT = t; }
                if (live && o.RippleT >= 0f && t - o.RippleT < 0.03f) f.Act = "jolt " + o.Ripples;
            }
            if (s.Arc != null) StepArc(o, ref f, t);
            StepBall(o, ref f, t); // #358
            StepSpray(o, ref f, t); // #359
            if (t < s.ShowAt || t >= s.HideAt) f.Visible = false; // #432: an object shown only for a while
            o.Last = f;
        }

        /// <summary>#897: between a doll's hands (a bundle held at the chest, overhead on the ladder).</summary>
        Vector3 Hands(string id)
        {
            var d = DollById(id);
            if (d == null || !d.Placed) return Vector3.zero;
            return (d.Last.HandL + d.Last.HandR) * 0.5f + new Vector3(0f, 0.012f, 0f);
        }

        /// <summary>#897: a carried bundle rides its plan's legs: hidden on the pile (the pile draws it), in the holder's hands, along an arc from
        /// the giver's hands to the taker's (the taker's hands followed live), laid on the roof until its strip swaps.</summary>
        void StepLegs(ObjectState o, ref ObjectFrame f, float t)
        {
            CarryLeg leg = null;
            foreach (var l in o.Spec.Legs) if (t >= l.T0 && t < l.T1) { leg = l; break; }
            if (leg == null) { f.Visible = false; f.Act = "gone"; return; }
            switch (leg.Kind)
            {
                case RoofLegKind.Pile: f.Visible = false; f.Pos = leg.Point; f.Act = "pile"; break;
                case RoofLegKind.Laid: f.Pos = leg.Point; f.Act = "laid"; break;
                case RoofLegKind.Held: f.Pos = Hands(leg.Doll); f.Act = "held " + leg.Doll; break;
                case RoofLegKind.Pass:
                {
                    if (o.Leg != leg) { o.Leg = leg; o.LegFrom = Hands(leg.Doll); }
                    float u = Mathf.Clamp01((t - leg.T0) / Mathf.Max(1e-3f, leg.T1 - leg.T0));
                    f.Pos = Vector3.Lerp(o.LegFrom, leg.To != null ? Hands(leg.To) : leg.Point, u) + Vector3.up * (leg.Height * 4f * u * (1f - u)); // to a doll's hands, or thrown onto a point
                    f.Act = "passed"; f.Phase = u;
                    break;
                }
            }
        }

        void StepRabbit(ObjectState o, ref ObjectFrame f, float t, float dt)
        {
            var s = o.Spec;
            var basePose = new RabbitPose { x = s.Pos.x, z = s.Pos.z, yaw = s.Yaw * Mathf.Deg2Rad, act = RabbitAct.Graze };
            px.Clear(); pz.Clear();
            foreach (var d in dolls) if (d.Placed && d.Last.Style != DollStyle.Hidden) { px.Add(d.Pos.x); pz.Add(d.Pos.y); }
            RabbitPose p;
            if (!s.Scared) p = basePose;
            else if (s.TakenAt >= 0f && t >= s.TakenAt) { f.Visible = false; f.Act = "taken"; f.Pos = new Vector3(s.Pos.x, 0f, s.Pos.z); return; } // look-fix: in the hunter's hand now
            else if (s.FallAt >= 0f && t >= s.FallAt)
            {   // #362 RabbitView.ShowFallen: it jumps 0.05 u and falls on its side
                float u = Mathf.Clamp01((t - s.FallAt) / HuntTiming.FallSeconds), e = u * u * (3f - 2f * u);
                p = basePose; p.y = 0.05f * 4f * u * (1f - u) + 0.018f * e; p.act = RabbitAct.Flee;
                f.State["roll"] = 90f * e;
                f.Act = "Fallen";
                f.Pos = new Vector3(p.x, p.y, p.z); f.Yaw = p.yaw * Mathf.Rad2Deg; f.Phase = 0.5f;
                return;
            }
            else if (s.StartleAt >= 0f && t >= s.StartleAt)
            {   // #362 RabbitView.ScatterTarget / Scatter: Scare.Hold (flinch, ears up 0.45 s), then the bolt away
                if (!o.Startled) { o.Startled = true; o.Scare.Hold(s.Pos.x, s.Pos.z, s.StartleFrom.x, s.StartleFrom.y, s.StartleAt, RabbitHerd.Scare.NoticeSeconds, s.StartleTo.x, s.StartleTo.y); }
                p = o.Scare.Step(dt, basePose, px, pz, field, t); // look-fix: a bolting rabbit still minds the people (it never runs through the hunter)
            }
            else if (s.HuntedBy != null && t < s.HuntedUntil)
            {
                // RabbitView #283/#362: the stalked rabbit minds nobody until the spear comes down; it sits up when the plan says (the stalk's freezes).
                p = o.Scare.Step(dt, basePose, none, none, field, t);
                bool up = false; foreach (var w in s.SitUp) if (t >= w.x && t < w.y) up = true;
                if (p.act == RabbitAct.Graze && up) p.act = RabbitAct.SitUp;
            }
            else p = o.Scare.Step(dt, basePose, px, pz, field, t);
            f.Pos = new Vector3(p.x, p.y, p.z);
            f.Yaw = p.yaw * Mathf.Rad2Deg;
            f.Act = p.act.ToString();
            f.Phase = p.phase;
        }

        /// <summary>B86: the kinds that answer a hit aimed at them with a jolt (the house pieces and the things set on them); any other object
        /// does with <c>"state": {"jolt": 1}</c> (the B86 benches: older clips' benches, stakes and tables keep their own answers).</summary>
        static readonly HashSet<string> JoltKinds = new HashSet<string> { "barrel", "post", "rail", "pile", "alestake", "bushball", "gallery", "house", "spigot", "mug", "log", "puff" };

        /// <summary>B86: a carried thing (<see cref="ObjectSpec.Carry"/>): at the step it is in, eased there from where it was over the step's move (and arc).</summary>
        void StepCarry(ObjectState o, ref ObjectFrame f, float t)
        {
            var c = o.Spec.Carry;
            int i = -1;
            for (int k = 0; k < c.Count; k++) if (c[k].T <= t + 1e-4f) i = k;
            if (i < 0) { f.Visible = false; f.Act = ""; return; }
            var st = c[i];
            if (st.At == "gone") { f.Visible = false; f.Act = "gone"; o.CarryStep = i; return; }
            var target = st.Point ?? Anchor(st.At, null);
            if (i != o.CarryStep)
            {
                o.CarryFrom = o.CarryPlaced ? o.CarryPos : target; o.CarryTiltFrom = o.CarryPlaced ? o.CarryTilt : st.Tilt; o.CarryStep = i;
            }
            float u = st.Move > 1e-4f ? Mathf.Clamp01((t - st.T) / st.Move) : 1f;
            float e = u * u * (3f - 2f * u);
            var p = Vector3.LerpUnclamped(o.CarryFrom, target, e) + Vector3.up * (st.Arc * 4f * u * (1f - u));
            o.CarryPos = p; o.CarryTilt = Mathf.Lerp(o.CarryTiltFrom, st.Tilt, e); o.CarryPlaced = true;
            f.Pos = p; f.State["tilt"] = o.CarryTilt;
            f.Act = u < 1f ? "moving" : st.Point.HasValue ? "set" : "held";
            int dot = st.At != null ? st.At.IndexOf('.') : -1;
            // owner 2026-12-07: rolled ahead of them on its side, the axis across the way they go (yaw: the axis is the object's right,
            // render.py), turning as it goes ("roll": u rolled along their facing, HousePieceGeo.BarrelRot)
            if (o.Spec.Kind == "barrel")
            {
                if (dot > 0 && st.At.EndsWith(".front") && DollById(st.At.Substring(0, dot)) is DollState fd)
                {
                    f.Yaw = fd.Last.BodyYaw;
                    float yr = fd.Last.BodyYaw * Mathf.Deg2Rad; var fw = -new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr));
                    if (o.CarryRollLast.HasValue) o.CarryRoll += Vector3.Dot(p - o.CarryRollLast.Value, fw);
                    o.CarryYaw = f.Yaw; o.CarryRolledOnce = true;
                }
                else if (o.CarryRolledOnce) f.Yaw = o.CarryYaw; // set down: it keeps the way it lay
                o.CarryRollLast = p;
                f.State["roll"] = o.CarryRoll;
            }
            // in the hands of someone indoors (hidden): indoors with them
            if (st.Point == null && dot > 0 && DollById(st.At.Substring(0, st.At.IndexOf('.'))) is DollState hd && hd.Last.Style == DollStyle.Hidden) f.Visible = false;
        }

        Vector3 Anchor(string a, Vector3? point)
        {
            if (point.HasValue) return point.Value;
            if (string.IsNullOrEmpty(a)) return Vector3.zero;
            int bar = a.IndexOf('|');
            if (bar > 0) return (Anchor(a.Substring(0, bar), null) + Anchor(a.Substring(bar + 1), null)) * 0.5f; // B86: between two people's hands
            int dot = a.LastIndexOf('.');
            string id = dot > 0 ? a.Substring(0, dot) : a, part = dot > 0 ? a.Substring(dot + 1) : "";
            var d = DollById(id);
            if (d != null)
            {
                if (part == "basket" && d.Last.PropFrame.HasValue) return d.Last.PropFrame.Value.Point(new Vector3(0f, 0.04f, 0f)); // #361: the basket's rim (BerryPickView.BasketTop)
                if (part == "hands") return (d.Last.HandL + d.Last.HandR) * 0.5f; // B86: hugged between both hands
                if (part == "front" || part == "back") // B86: rolled on the ground before them (a barrel's radius up); on the back
                {
                    float yr = d.Last.BodyYaw * Mathf.Deg2Rad; var fw = -new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr)); // the doll's front is local -z
                    return part == "front" ? HousePieceGeo.RolledAt(new Vector3(d.Pos.x, 0f, d.Pos.y), fw) : new Vector3(d.Pos.x, 0.12f * d.Spec.Scale, d.Pos.y) - fw * 0.05f; // front: the ground point under it
                }
                return part switch { "tip" => d.Last.Tip, "handL" => d.Last.HandL, "head" => d.Last.Head, _ => d.Last.HandR };
            }
            var o = ObjectById(id) ?? throw new ClipException($"arc anchor '{a}' is neither a doll nor an object");
            return o.Last.State != null ? o.Last.Pos + new Vector3(0, o.Spec.Radius * 0.5f, 0) : o.Spec.Pos;
        }

        /// <summary>A pooled thing on a parametric arc (research 17 §6.4): start, end, height, time; fixed when it leaves the hand.</summary>
        void StepArc(ObjectState o, ref ObjectFrame f, float t)
        {
            var a = o.Spec.Arc;
            if (t >= a.HideAt) { f.Visible = false; f.Act = "gone"; return; }
            if (t < a.ShowAt) { f.Visible = false; f.Pos = Anchor(a.From, a.FromPoint); f.Act = ""; return; } // #429
            if (t < a.T0)
            {
                f.Visible = a.HeldBefore;
                f.Pos = Anchor(a.From, a.FromPoint);
                f.Act = "held";
                return;
            }
            if (!o.ArcLaunched) { o.ArcFrom = Anchor(a.From, a.FromPoint); o.ArcTo = Anchor(a.To, a.ToPoint); o.ArcLaunched = true; }
            float u = Mathf.Clamp01((t - a.T0) / (a.T1 - a.T0));
            var p = Vector3.LerpUnclamped(o.ArcFrom, o.ArcTo, u) + Vector3.up * (a.Height * 4f * u * (1f - u));
            f.Pos = p;
            var v = (o.ArcTo - o.ArcFrom) + Vector3.up * (a.Height * 4f * (1f - 2f * u));
            f.Yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            f.Phase = u;
            f.Act = u < 1f ? "flying" : "landed";
        }
    }
}
