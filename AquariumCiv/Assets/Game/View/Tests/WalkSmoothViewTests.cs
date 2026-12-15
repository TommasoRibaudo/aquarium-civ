using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#203 on a live box (EditMode, #823: was WalkSmoothPlayTests on the scene, which stepped the people by hand too): walkers
    /// close together and walkers alone, stepped on a fixed frame time (the phone runs at 30 fps), measured frame to frame: how much the
    /// walk's direction turns, how the facing wobbles, how the speed jerks and whether the stride's roll jumps. And tester run 9's crowds.</summary>
    [Category("WalkSmooth")]
    public class WalkSmoothViewTests
    {
        const int Seed = 1234;
        GameObject go;
        SimCore sim;
        PeopleView pv;

        [TearDown]
        public void TearDown()
        {
            if (pv != null) pv.HandDriven = false;
            if (go != null) Object.DestroyImmediate(go);
            go = null; sim = null; pv = null;
        }

        static string Shots => Application.dataPath + "/../Temp/agent/";

        sealed class Track
        {
            public Vector2 at, step, facing, accel;
            public float roll, yawRate;
            public bool has, hasStep, hasRate, hasAccel;
            public int age;
        }

        /// <summary>What one population's frames came to, in rates so 30 and 60 fps compare.</summary>
        sealed class Tally
        {
            public readonly List<float> turn = new(), yaw = new(), jerk = new(), stride = new();
            public int flips, frames, reversals;
            /// <summary>#791: the frames whose stride roll jumped, with who and what, so a failure says where.</summary>
            public readonly List<string> skips = new();
            /// <summary>The push and pull of jitter: the doll's acceleration turning back on itself from one frame to the next. A corner or a curve doesn't.</summary>
            public float ReversalsPerSecond(float dt) => frames == 0 ? 0f : reversals / (frames * dt);
            public float Seconds(float dt) => frames * dt;
            public float FlipsPerSecond(float dt) => frames == 0 ? 0f : flips / (frames * dt);
            static float P(List<float> l, float q) { if (l.Count == 0) return 0f; var s = l.OrderBy(x => x).ToList(); return s[Mathf.Min(s.Count - 1, (int)(s.Count * q))]; }
            public float TurnP95 => P(turn, 0.95f);
            public float JerkP95 => P(jerk, 0.95f);
            public float StrideMax => P(stride, 0.999f);
            public float YawP95 => P(yaw, 0.95f);
            public string Say(float dt) => $"{frames} walker-frames, turn p95 {TurnP95:0} deg/s max {P(turn, 1f):0}, yaw rate p95 {YawP95:0} deg/s, yaw flips {FlipsPerSecond(dt):0.00}/s, push reversals {ReversalsPerSecond(dt):0.00}/s, speed change p95 {JerkP95:0.00} u/s2, stride roll jump p99.9 {StrideMax:0.0} deg/s" + (skips.Count > 0 ? "\n  skips: " + string.Join("\n  ", skips) : "");
        }

        const float Close = 0.16f, Lone = 0.4f;

        /// <summary>Steps the people <paramref name="frames"/> frames and files every walker's frame under close or alone.</summary>
        static void Measure(PeopleView pv, int frames, float dt, Tally close, Tally lone)
        {
            var tracks = new Dictionary<int, Track>();
            var where = new List<(int key, Vector2 at, bool walking)>();
            for (int f = 0; f < frames; f++)
            {
                pv.Tick(dt);
                where.Clear();
                foreach (var a in pv.Activities)
                    if (pv.TryGetDollTop(a.who, out _) && pv.TryGetDollPosition(a.who, out var at)) where.Add((a.who.Key, at, a.moving));
                foreach (var a in pv.Activities)
                {
                    if (!tracks.TryGetValue(a.who.Key, out var t)) tracks[a.who.Key] = t = new Track();
                    if (!a.moving || !pv.TryGetDollTop(a.who, out _) || !pv.TryGetDollPosition(a.who, out var p)) { t.has = t.hasStep = t.hasRate = false; t.age = 0; continue; }
                    pv.TryGetDollFacing(a.who, out var face);
                    pv.TryGetDollPose(a.who, out var pose);
                    if (t.has && t.age > 3)
                    {
                        float near = float.MaxValue;
                        foreach (var o in where) if (o.key != a.who.Key) near = Mathf.Min(near, (o.at - p).magnitude);
                        var into = near < Close ? close : near > Lone ? lone : null;
                        var step = p - t.at;
                        if (into != null)
                        {
                            into.frames++;
                            if (t.hasStep && step.magnitude > 1e-4f && t.step.magnitude > 1e-4f)
                            {
                                into.turn.Add(Mathf.Abs(Vector2.SignedAngle(t.step, step)) / dt);
                                into.jerk.Add(Mathf.Abs(step.magnitude - t.step.magnitude) / dt / dt);
                                var accel = (step - t.step) / dt / dt;
                                if (t.hasAccel && accel.magnitude > 0.5f && t.accel.magnitude > 0.5f && Vector2.Dot(accel, t.accel) < 0f) into.reversals++;
                                t.accel = accel; t.hasAccel = true;
                            }
                            float rate = Vector2.SignedAngle(t.facing, face) / dt;
                            into.yaw.Add(Mathf.Abs(rate));
                            if (t.hasRate && Mathf.Sign(rate) != Mathf.Sign(t.yawRate) && Mathf.Abs(rate) > 40f && Mathf.Abs(t.yawRate) > 40f) into.flips++;
                            float jump = Mathf.Abs(pose.roll - t.roll) / dt;
                            into.stride.Add(jump);
                            if (jump > 60f && into.skips.Count < 12) into.skips.Add($"f{f} key {a.who.Key} {a.kind} to {a.place.kind} style {pv.StyleOf(a.who.Key)} hold {pv.DebugMateHold(a.who.Key):0.00} roll {t.roll:0.0}->{pose.roll:0.0}");
                            t.yawRate = rate; t.hasRate = true;
                        }
                        t.step = step; t.hasStep = true;
                    }
                    t.at = p; t.facing = face; t.roll = pose.roll; t.has = true; t.age++;
                }
            }
        }

        void Village()
        {
            go = HeadlessBox.Slice(Seed, false, out sim, out _, out pv);
            HeadlessBox.GrowVillage(go, 30f);
            HeadlessBox.Frames(pv, 3);
            sim.CleanAll();
            HeadlessBox.Frames(pv, 4);
        }

        /// <summary>GlassVoice.DebugGather(12) on this box: a group walking one way.</summary>
        void Gather() => Assert.Greater(pv.Planner.GatherAtGlass(pv.Now, true, 12), 0, "a gathering at the glass");

        void Run(float fps)
        {
            Village();
            pv.HandDriven = true;
            float dt = 1f / fps;
            var close = new Tally();
            var lone = new Tally();
            foreach (float hour in new[] { 6.6f, 12.2f, 17.4f }) // the morning, the midday and the evening walks
            {
                pv.SetHour(hour);
                Measure(pv, (int)(18f * fps), dt, close, lone);
            }
            pv.SetHour(10f);
            Gather();
            Measure(pv, (int)(20f * fps), dt, close, lone);
            string report = $"[#203] {fps:0} fps close {close.Say(dt)}\n[#203] {fps:0} fps alone {lone.Say(dt)}";
            Debug.Log(report);
            Assert.Greater(close.frames, (int)(4f * fps), "walkers really did walk close together");
            Assert.Greater(lone.frames, (int)(4f * fps), "and alone");
            Assert.Less(close.ReversalsPerSecond(dt), 1.5f, "close walkers don't shake: " + report);
            Assert.Less(close.FlipsPerSecond(dt), 0.3f, "their facing doesn't flip from side to side: " + report);
            Assert.Less(close.StrideMax, 60f, "their stride doesn't skip: " + report);
            Assert.Less(lone.StrideMax, 60f, "nor does a lone walker's: " + report);
            Assert.Less(lone.ReversalsPerSecond(dt), 1.5f, "a lone walker doesn't shake: " + report);
        }

        [Test]
        public void WalkersStaySmoothAt30Fps() => Run(30f);

        [Test]
        public void WalkersStaySmoothAt60Fps() => Run(60f);

        /// <summary>Every walker's drawn point, frame by frame at 30 fps, for a plot to look at (Temp/agent/track.csv).</summary>
        [Test, Explicit]
        public void TheTrackOfAGroupWalking()
        {
            Village();
            pv.HandDriven = true;
            var sb = new StringBuilder("frame,who,x,z,yaw,walking\n");
            pv.SetHour(10f);
            Gather();
            for (int f = 0; f < 600; f++)
            {
                pv.Tick(1f / 30f);
                foreach (var a in pv.Activities)
                    if (a.moving && pv.TryGetDollTop(a.who, out _) && pv.TryGetDollPosition(a.who, out var p) && pv.TryGetDollFacing(a.who, out var face))
                        sb.Append(f).Append(',').Append(a.who.Key).Append(',').Append(p.x.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString(System.Globalization.CultureInfo.InvariantCulture))
                            .Append(',').Append(Mathf.Atan2(face.x, face.y).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            Directory.CreateDirectory(Shots);
            File.WriteAllText(Shots + "track.csv", sb.ToString());
        }

        // ---------------- tester run 9: a Town's crowds ----------------

        /// <summary>What a crowd's walkers came to: hard brakes (a walker on their way loses 0.3 u/s or more in 0.2 s from over 0.4 while their plan still walks), the body turning at the cap while nearly stopped, and how often they stand in each other.</summary>
        sealed class Crowd
        {
            public int walkerFrames, brakes, overlap, spins;
            public readonly List<string> events = new();
            public float BrakesPerWalkerMinute(float dt) => walkerFrames == 0 ? 0f : brakes / (walkerFrames * dt / 60f);
            public float OverlapShare => walkerFrames == 0 ? 0f : 100f * overlap / walkerFrames;
            public float SpinsPerWalkerMinute(float dt) => walkerFrames == 0 ? 0f : spins / (walkerFrames * dt / 60f);
            public string Say(string name, float dt) => $"{name}: {walkerFrames} walker-frames, brakes {brakes} = {BrakesPerWalkerMinute(dt):0.0}/walker-min, overlap under 0.07 {OverlapShare:0.0} %, slow spins {SpinsPerWalkerMinute(dt):0.0}/walker-min";
        }

        const float OverlapUnder = 0.07f;

        /// <summary>#840: under this the plan has stopped (arrived or held): the doll slowing with it is no brake.</summary>
        const float ArrivedSpeed = 0.05f;

        sealed class Walked { public readonly List<float> speed = new(), plan = new(); public Vector2 at, face, planAt; public bool has; public int lastBrake = -100, moved; }

        static void MeasureCrowd(PeopleView pv, int frames, float dt, Crowd c, Crowd all)
        {
            var seen = new Dictionary<int, Walked>();
            var where = new List<(int key, Vector2 at)>();
            for (int f = 0; f < frames; f++)
            {
                pv.Tick(dt);
                where.Clear();
                foreach (var a in pv.Activities)
                    if (pv.TryGetDollTop(a.who, out _) && pv.TryGetDollPosition(a.who, out var at)) where.Add((a.who.Key, at));
                foreach (var a in pv.Activities)
                {
                    if (!seen.TryGetValue(a.who.Key, out var t)) seen[a.who.Key] = t = new Walked();
                    if (!a.moving || !pv.TryGetDollTop(a.who, out _) || !pv.TryGetDollPosition(a.who, out var p)) { t.has = false; t.speed.Clear(); t.plan.Clear(); t.moved = 0; continue; }
                    pv.TryGetDollFacing(a.who, out var face);
                    if (t.has)
                    {
                        float v = (p - t.at).magnitude / dt;
                        pv.DebugDollPlan(a.who, out var planNow, out var offNow);
                        float pvv = (planNow - t.planAt).magnitude / dt;
                        if (v > 2.5f) { t.speed.Clear(); t.plan.Clear(); } // a jump of the plan, not a walk
                        else { t.speed.Add(v); t.plan.Add(pvv); }
                        c.walkerFrames++; all.walkerFrames++; t.moved++;
                        float near = float.MaxValue; int nearKey = 0;
                        foreach (var o in where) if (o.key != a.who.Key && (o.at - p).magnitude < near) { near = (o.at - p).magnitude; nearKey = o.key; }
                        if (near < OverlapUnder) { c.overlap++; all.overlap++; }
                        float rate = Mathf.Abs(Vector2.SignedAngle(t.face, face)) / dt;
                        if (v < 0.15f && rate > 280f)
                        {
                            c.spins++; all.spins++;
                            if (c.events.Count < 40) c.events.Add($"spin f{f} key {a.who.Key} v {v:0.00} rate {rate:0} walked {t.moved} frames, near {near:0.00} ({nearKey}) {a.kind} to {a.place.kind} style {pv.StyleOf(a.who.Key)}"); // #791
                        }
                        int n = t.speed.Count;
                        // #840 (the user, 2026-11-30): a stop where the plan itself stopped is the walk arriving, not a brake
                        if (n >= 7 && t.speed[n - 7] > 0.4f && t.speed[n - 1] < t.speed[n - 7] - 0.3f && t.plan[n - 1] > ArrivedSpeed && f - t.lastBrake > 15)
                        {
                            t.lastBrake = f; c.brakes++; all.brakes++;
                            if (c.events.Count < 40) c.events.Add($"f{f} key {a.who.Key} {t.speed[n - 7]:0.00}->{t.speed[n - 1]:0.00} (plan {t.plan[n - 7]:0.00}->{t.plan[n - 1]:0.00}, offset {offNow.magnitude:0.00}) walked {t.moved} frames, near {near:0.00} ({nearKey}) {a.kind} to {a.place.kind}");
                        }
                    }
                    pv.DebugDollPlan(a.who, out t.planAt, out _);
                    t.at = p; t.face = face; t.has = true;
                }
            }
        }

        void GrownTown()
        {
            go = HeadlessBox.Slice(Seed, false, out sim, out _, out pv);
            HeadlessBox.GrowVillage(go, 14f);
            HeadlessBox.Frames(pv, 3);
            HeadlessBox.GrowVillage(go, 30f);
            HeadlessBox.Frames(pv, 3);
            HeadlessBox.NextEra(go);
            HeadlessBox.Frames(pv, 3);
            HeadlessBox.SkipYears(go, 10f);
            HeadlessBox.Frames(pv, 6);
            sim.CleanAll();
            HeadlessBox.Frames(pv, 4);
        }

        /// <summary>Tester run 9: morning, noon, evening and a gathering, by the same count, with the numbers kept. Most of the Town's walk.</summary>
        void CrowdRun(bool town)
        {
            if (town) GrownTown(); else Village();
            pv.HandDriven = true;
            float dt = 1f / 30f;
            var all = new Crowd();
            var lines = new StringBuilder();
            string where = town ? "Town" : "Village";
            foreach (var (name, hour) in new[] { ("morning", 6.6f), ("noon", 12.2f), ("evening", 17.4f) })
            {
                var c = new Crowd();
                pv.SetHour(hour);
                MeasureCrowd(pv, 540, dt, c, all);
                lines.AppendLine("[run9] " + c.Say($"{where} {name}", dt));
                foreach (var e in c.events) lines.AppendLine("    " + e);
            }
            var g = new Crowd();
            pv.SetHour(10f);
            Gather();
            MeasureCrowd(pv, 600, dt, g, all);
            lines.AppendLine("[run9] " + g.Say($"{where} gather", dt));
            foreach (var e in g.events) lines.AppendLine("    " + e);
            string report = lines + "[run9] " + all.Say(where + " all", dt);
            Debug.Log(report);
            Assert.Greater(all.walkerFrames, 300, "walkers walked");
            Assert.Less(all.BrakesPerWalkerMinute(dt), 2.5f, "no hard braking: " + report);
            Assert.Less(all.SpinsPerWalkerMinute(dt), 2f, "no spinning on the spot: " + report);
        }

        [Test]
        [Category("WalkCrowd")]
        [Explicit("fails on dev since #996: walkers brake at building walls, #994, set aside by the owner 2026-12-15 (#888)")]
        public void CrowdsEaseAroundEachOtherInTheTown() => CrowdRun(true);

        [Test]
        [Category("WalkCrowd")]
        public void CrowdsEaseAroundEachOtherInTheVillage() => CrowdRun(false);
    }
}
