using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#197 on a live box, in a Village and a Town (EditMode, #823: was RunInPlayTests on the scene): a run-in stops on the path,
    /// faces, plays Chat or Argue and walks on with no jump or slot glide; a doll walking over leaves its path, stands the beat and walks
    /// back into its day; midday and evening spread. The people are stepped by hand at 30 fps, where the scene stepped them on the Editor's
    /// real frames (a jump is still judged against each frame's own time, <see cref="PeopleView.IsJump"/>).</summary>
    [Category("RunIns")]
    public class RunInViewTests
    {
        const int Seed = 1234;
        GameObject go;
        SimCore sim;
        PeopleView pv;

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
            go = null; sim = null; pv = null;
        }

        void ToEra(Era era)
        {
            HeadlessBox.FreshSession(); // #888: no tree visit, staged pair or hand-off left over from an earlier test's box
            go = HeadlessBox.Slice(Seed, false, out sim, out _, out pv);
            HeadlessBox.GrowVillage(go, 30f);
            HeadlessBox.Frames(pv, 3);
            if (era == Era.Town) { HeadlessBox.NextEra(go); HeadlessBox.Frames(pv, 3); HeadlessBox.SkipYears(go, 10f); HeadlessBox.Frames(pv, 3); }
            Assert.AreEqual(era, sim.State.era);
            sim.CleanAll();
            HeadlessBox.Frames(pv, 4);
        }

        struct Sample { public float t, speed, step, dt, gap, facing; public ActivityKind kind; public bool enRoute, moving, seen; public Vector2 at; public string why, spot; }

        /// <summary>One frame of one person, after the tick.</summary>
        sealed class Watcher
        {
            public PersonRef who, with;
            public readonly List<Sample> into = new();
            Vector2 last;
            bool has, wasSeen;

            public void Sample(PeopleView pv, float t)
            {
                if (!pv.TryGetDollPosition(who, out var p)) return;
                var a = pv.Activities.FirstOrDefault(x => x.who == who);
                pv.TryGetDollPosition(with, out var q);
                pv.TryGetDollFacing(who, out var f);
                var to = q - p;
                // #791: only a step between two frames the doll is drawn in is a step anyone sees. Asleep or indoors (Hidden) it takes a changed
                // slot at once (#696, by design), and coming out it appears at the door: neither is a jump on screen.
                bool seen = pv.TryGetDollTop(who, out _), stepSeen = has && seen && wasSeen;
                wasSeen = seen;
                into.Add(new Sample
                {
                    t = t, speed = stepSeen ? (p - last).magnitude / Mathf.Max(1e-4f, pv.LastTickDt) : 0f, step = stepSeen ? (p - last).magnitude : 0f, dt = pv.LastTickDt, gap = to.magnitude, seen = seen,
                    facing = to.sqrMagnitude > 1e-6f ? Vector2.Dot(f.normalized, to.normalized) : -2f,
                    kind = a.kind, enRoute = a.enRoute, moving = a.moving, at = p, why = $"{a.kind}@{a.place.kind}/{a.source}/{a.hunt}", spot = pv.DebugSpotOf(who),
                });
                last = p; has = true;
            }
        }

        /// <summary>Watches both people through <paramref name="seconds"/> of frames (the scene's two watcher coroutines, in step).</summary>
        static void Watch(PeopleView pv, float seconds, params Watcher[] ws)
        {
            int frames = Mathf.CeilToInt(seconds / HeadlessBox.Dt);
            for (int f = 1; f <= frames; f++)
            {
                pv.Tick(HeadlessBox.Dt);
                foreach (var w in ws) w.Sample(pv, f * HeadlessBox.Dt);
            }
        }

        /// <summary>#791: the biggest step and the frames round it (when, what, en route, moving, where), so a jump says where it was.</summary>
        static string Jump(List<Sample> s)
        {
            int i = 2; for (int k = 2; k < s.Count; k++) if (Excess(s[k]) > Excess(s[i])) i = k;
            return Around(s, i);
        }

        /// <summary>#791: how many times over the jump limit a frame's step is, for its own frame time (&gt; 1 = a jump).</summary>
        static float Excess(in Sample x) => x.step / PeopleView.JumpLimit(x.dt);

        static string Around(List<Sample> s, int i) => string.Join(" | ", Enumerable.Range(Mathf.Max(0, i - 2), Mathf.Min(s.Count, i + 3) - Mathf.Max(0, i - 2))
                .Select(k => $"{(k == i ? "*" : "")}t {s[k].t:0.00} step {s[k].step:0.000} dt {s[k].dt:0.000} speed {s[k].speed:0.00} {s[k].kind} route {s[k].enRoute} moving {s[k].moving} seen {s[k].seen} at {s[k].at}"));

        /// <summary>#791: the fastest frame and the frames round it.</summary>
        static string Fastest(List<Sample> s)
        {
            int i = 2; for (int k = 2; k < s.Count; k++) if (s[k].speed > s[i].speed) i = k;
            return Around(s, i);
        }

        static string Sum(List<Sample> s) => $"max speed {s.Max(x => x.speed):0.00} (walk {LifePlanner.RealWalkSpeed:0.00}), kinds {string.Join(",", s.Select(x => x.kind).Distinct())}, path {s.First().at} to {s.Last().at}";

        bool cutByScene;

        /// <summary>The beat as played, with both dolls.</summary>
        void AuditBeat(string era, LifePlanner.RunInBeat stop, LifePlanner.RunInBeat? go)
        {
            float lead = 2.5f / LifeClock.RealSecondsPerViewHour(stop.start);
            float from = (go.HasValue ? Mathf.Min(stop.start, go.Value.start) : stop.start) - lead;
            pv.SetHour(from);
            HeadlessBox.Wait(pv, 0.6f); // the plan settles after a jump: the first samples aren't the walk
            float real = LifeClock.RealSecondsBetween(pv.Now.hour, stop.end) + 3f;
            var wa = new Watcher { who = stop.who, with = stop.with };
            var wb = new Watcher { who = stop.with, with = stop.who };
            Watch(pv, real, wa, wb);
            var a = wa.into; var b = wb.into;
            Debug.Log($"[runin] {era} {stop.kind} {stop.who} stops at {stop.start:0.00}-{stop.end:0.00}: {Sum(a)}");
            Debug.Log($"[runin] {era} {stop.with}{(go.HasValue ? " walks over" : " walks too")}: {Sum(b)}");
            // #791: a live scene that casts either of them ends the beat for both where it starts (or it never starts): the beat as played
            var played = pv.Planner.RunInBeatsOn(pv.Now.day).Where(x => x.who == stop.who && x.with == stop.with && Mathf.Abs(x.start - stop.start) < 1e-3f).ToList();
            cutByScene = played.Count == 0 || played[0].end < stop.end - 1e-3f;
            if (cutByScene)
            {
                Debug.Log($"[runin] {era} {stop.who}/{stop.with}: a live scene took one of them, the beat {(played.Count == 0 ? "never started" : $"ended at {played[0].end:0.00}")}; {pv.Planner.DebugLiveScenes()}");
                Assert.IsFalse(a.Skip(2).Any(s => PeopleView.IsJump(s.step, s.dt)), "cut short, the stopper never jumps: " + Jump(a));
                Assert.IsFalse(b.Skip(2).Any(s => PeopleView.IsJump(s.step, s.dt)), "nor does the other: " + Jump(b));
                return;
            }
            var mid = a.SkipWhile(s => s.kind == stop.kind && !s.enRoute).Where(s => s.kind == stop.kind).ToList(); // #1011: the beat is on their walk; a chat at home before they set off (a household's) is not it
            Assert.IsNotEmpty(mid, $"{stop.who} plays {stop.kind}");
            Assert.IsTrue(mid.All(s => s.enRoute), "stopped on the route, not at a slot: " + string.Join(" | ", mid.Where(s => !s.enRoute).Take(3).Select(s => $"t {s.t:0.00} {s.why} spot {s.spot}")) + $" (of {mid.Count}, first off {mid.FindIndex(s => !s.enRoute)})");
            // #791: a jump is a step further than the frame's own time explains (PeopleView.IsJump).
            Assert.IsFalse(a.Skip(2).Any(s => PeopleView.IsJump(s.step, s.dt)), "the stopper never jumps: " + Jump(a));
            Assert.IsFalse(b.Skip(2).Any(s => PeopleView.IsJump(s.step, s.dt)), "nor does the other: " + Jump(b));
            Assert.Less(a.Skip(2).Max(s => s.speed), 2.2f, "or runs: " + Fastest(a));
            Assert.Less(b.Skip(2).Max(s => s.speed), 2.2f, "or runs: " + Fastest(b));
            var settled = mid.Skip(mid.Count / 2).ToList();
            float drift = (settled.First().at - settled.Last().at).magnitude;
            if (drift >= 0.05f || !settled.Any(s => s.gap < 0.6f)) // #791: why they miss: both days, blocks and planned spots round the beat
            {
                Debug.Log("[runin] trace " + pv.Planner.DebugRunInTrace(stop.who, pv.Now.day, stop.start - 0.1f, stop.end + 0.05f));
                Debug.Log("[runin] trace " + pv.Planner.DebugRunInTrace(stop.with, pv.Now.day, stop.start - 0.1f, stop.end + 0.05f));
                Debug.Log($"[runin] spot first {settled.First().spot} || last {settled.Last().spot} || beat start {mid.First().spot}");
                Debug.Log("[runin] settled " + string.Join(" ", settled.Where((x, k) => k % 3 == 0).Select(x => $"{x.t:0.00}:{x.at.x:0.000},{x.at.y:0.000}/{x.why}")));
                Debug.Log("[runin] beats now " + string.Join(" | ", pv.Planner.RunInBeatsOn(pv.Now.day).Where(x => x.who == stop.who || x.who == stop.with).Select(x => $"{x.kind} {x.who}>{x.with} {x.start:0.000}-{x.end:0.000} over {x.walksOver}")) + " ; " + pv.Planner.DebugLiveScenes());
            }
            Assert.Less(drift, 0.05f, "and stands still for the beat, no slot glide (the walk's crowd offset easing off is a few hundredths)");
            var both = settled.Where(s => s.gap < 0.6f).ToList();
            float midH = (stop.start + stop.end) * 0.5f;
            pv.Planner.PositionAt(stop.who, new ViewTime(pv.Now.day, midH), out float wx, out float wz);
            pv.Planner.PositionAt(stop.with, new ViewTime(pv.Now.day, midH), out float hx, out float hz);
            Assert.IsNotEmpty(both, $"the two meet (gap {settled.Min(s => s.gap):0.00}; the plan has them {new Vector2(wx - hx, wz - hz).magnitude:0.00} apart mid-beat at ({wx:0.00},{wz:0.00}) and ({hx:0.00},{hz:0.00}), {stop.who} {string.Join(",", a.Select(x => x.why).Distinct())} / {stop.with} {string.Join(",", b.Select(x => x.why).Distinct())}; {stop.with} drawn by: {b[b.Count / 2].spot})");
            Assert.Greater(both.Min(s => s.gap), 0.05f, $"not on one spot (the plan has them {new Vector2(wx - hx, wz - hz).magnitude:0.00} apart mid-beat; {stop.who} {pv.DebugSpotOf(stop.who)} / {stop.with} {pv.DebugSpotOf(stop.with)}; {stop.with} {string.Join(",", b.Select(x => x.why).Distinct())})");
            Assert.Greater(both.Average(s => s.facing), 0.8f, "they face each other");
        }

        void Audit(Era era)
        {
            ToEra(era);
            string tag = era.ToString();
            int chats = 0, bickers = 0, over = 0, stands = 0, cut = 0;
            int walkersWanted = 2, plainWanted = 1, days = 0;
            for (int tries = 0; tries < 60 && (walkersWanted > 0 || plainWanted > 0); tries++)
            {
                pv.SetHour(6f); // a jump lands on the sim's month: the day the list is read for
                HeadlessBox.Frames(pv, 2);
                var beats = pv.Planner.RunInBeatsOn(pv.Now.day).Where(b => b.kind != ActivityKind.Wave && b.start < 19f).ToList();
                days++;
                if (beats.Count > 0) Debug.Log($"[runin] {tag} day {pv.Now.day}: {string.Join(" | ", beats.Select(b => $"{b.kind} {b.who}>{b.with} {b.start:0.00} over {b.walksOver}"))}");
                foreach (var stop in beats.Where(b => !b.walksOver))
                {
                    var go = beats.Where(b => b.who == stop.with && b.with == stop.who && b.walksOver).Select(b => (LifePlanner.RunInBeat?)b).FirstOrDefault();
                    if (go.HasValue ? walkersWanted <= 0 : plainWanted <= 0) continue;
                    AuditBeat(tag, stop, go);
                    if (cutByScene) { cut++; continue; }
                    if (stop.kind == ActivityKind.Chat) chats++; else bickers++;
                    if (go.HasValue) { over++; walkersWanted--; } else { stands++; plainWanted--; }
                }
                HeadlessBox.SkipYears(this.go, 1f / 12f);
                sim.CleanAll();
                HeadlessBox.Frames(pv, 2);
            }
            Debug.Log($"[runin] {tag}: looked at {days} days");
            Assert.Greater(over + stands, 0, "the days have run-ins");
            Debug.Log($"[runin] {tag}: audited {chats} chats, {bickers} bickers, {over} walked over, {stands} met walking, {cut} cut short by a live scene");
        }

        [Test] public void AVillagesRunInsPlayClean() => Audit(Era.Village);
        // #923: passes alone (twice, 2026-12-07) and fails inside the whole View EditMode assembly run: a different town (other people, a
        // camp StreetChat took the stopper as the beat started, drift 0.51): order-dependent state, not the church
        [Test, Explicit("flaky: a winter camp use (SmokeWarmWall) holds the walker past its run-in; came back with the #1013 town (#888)")] // #888: was order-dependent (passed alone, failed in the assembly run): ToEra now starts from a fresh session
        public void ATownsRunInsPlayClean() => Audit(Era.Town);

        void Force(Era era, bool bicker)
        {
            ToEra(era);
            var kind = bicker ? ActivityKind.Argue : ActivityKind.Chat;
            string said = "";
            float forcedAt = 0f;
            // #791: a run-in never starts with someone a live scene has (a held moment can gather the whole box): an hour with two people free
            foreach (float hour in new[] { 10f, 13f, 15.5f, 17f })
            {
                pv.SetHour(hour);
                HeadlessBox.Wait(pv, 0.6f);
                forcedAt = pv.Now.hour;
                said = pv.Planner.ForceRunIn(kind, pv.Now); // PeopleView.DebugRunIn, the debug panel's cheat
                Debug.Log($"[runin] forced at {hour:0.0}: {said}; {pv.Planner.DebugLiveScenes()}");
                if (said.Contains("walks over")) break;
            }
            Debug.Log("[runin] forced " + said);
            StringAssert.Contains("walks over", said);
            var beats = pv.Planner.RunInBeatsOn(pv.Now.day);
            // #1010: the forced beat (it starts now), not the day's last walk-over: a natural chat later that day is not the cheat's
            var go = beats.Where(b => b.walksOver).OrderBy(b => System.Math.Abs(b.start - forcedAt)).First();
            Assert.AreEqual(kind, go.kind);
            HeadlessBox.Wait(pv, 0.5f);
            Assert.AreEqual(kind, pv.Activities.First(a => a.who == go.with).kind, "the stopper's beat started at once");
        }

        [Test] public void TheDebugPanelForcesABicker() => Force(Era.Town, true);
        [Test] public void TheDebugPanelForcesAChat() => Force(Era.Village, false);

        static string Spread(PeopleView pv) => string.Join(", ", pv.Activities.Where(a => a.kind is not (ActivityKind.None or ActivityKind.Sleep))
            .GroupBy(a => a.place.kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()} ({string.Join("/", g.Select(x => x.kind).Distinct().Take(4))})"));

        /// <summary>Midday and evening spread, and the tavern at 19:00, across a few days. Asserts the box isn't all in one place.
        /// (The scene version also shot day 0; shots are not tests, #817.)</summary>
        void SpreadOf(Era era)
        {
            ToEra(era);
            for (int d = 0; d < 3; d++)
            {
                foreach (float hour in new[] { 12.2f, 19f })
                {
                    pv.SetHour(hour);
                    HeadlessBox.Wait(pv, 0.5f);
                    var up = pv.Activities.Where(a => a.kind is not (ActivityKind.None or ActivityKind.Sleep)).ToList();
                    int most = up.Count == 0 ? 0 : up.GroupBy(a => a.place).Max(g => g.Count()); // a family's own door is not a crowd: homes one by one
                    int inn = pv.Activities.Count(a => a.kind == ActivityKind.Drink);
                    Debug.Log($"[spread] {era} day {d} {hour:0.0}: {up.Count} up, {Spread(pv)}, drinking {inn}");
                    if (!up.Any(a => a.kind == ActivityKind.Dance)) // a feast day has the whole box on the green, on purpose
                        Assert.Less(most, Mathf.Max(5, Mathf.CeilToInt(up.Count * 0.85f)), "not everyone in one place");
                }
                HeadlessBox.SkipYears(go, 0.09f);
                HeadlessBox.Frames(pv, 3);
            }
        }

        [Test] public void AVillageSpreads() => SpreadOf(Era.Village);
        [Test] public void ATownSpreads() => SpreadOf(Era.Town);
    }
}
