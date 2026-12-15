using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>The user's 2026-11-06 calls on the real Slice: hugs on, toddlers walk after their carer (both watched on a village day as
    /// played, #989), a kid tumbles in the rabbit chase (the cheat).</summary>
    public class HugsToddlersPlayTests : PlayTestBase
    {
        const int Seed = 1234;
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static PeopleView People => PeopleView.Find();

        /// <summary>Batch 4: who is in the box and what they do, for an Inconclusive/fail message (stage:age, then activity kinds).</summary>
        static string Census()
        {
            var pv = People;
            if (pv == null || pv.Planner == null) return "no people";
            var pl = pv.Planner;
            string stages = string.Join(" ", pl.People.GroupBy(w => pl.StageOf(w)).Select(g => $"{g.Key}:{g.Count()}"));
            string babies = string.Join(",", pl.People.Where(w => pl.StageOf(w) == LifeStage.Baby).Select(w => pl.AgeOf(w).ToString("0.0")));
            string kinds = string.Join(" ", pv.Activities.GroupBy(a => a.kind).Select(g => $"{g.Key}:{g.Count()}"));
            string carry = string.Join(" | ", pv.Activities.Where(a => pl.StageOf(a.who) == LifeStage.Baby).Select(a =>
                $"{a.who} {pl.AgeOf(a.who):0.0}y {a.kind} by {a.carriedBy} foot {a.carryOnFoot} back {a.carryOnBack}"
                + (a.carriedBy.IsNone ? "" : $" carer {pv.Activities.FirstOrDefault(c => c.who.Key == a.carriedBy.Key).kind}")
                + $" parent {pl.ParentOf(a.who)} ({pv.Activities.FirstOrDefault(c => c.who.Key == pl.ParentOf(a.who).Key).kind})"));
            return $"carry: {carry}; [{Sim.State.era}, eco {Sim.EcologyOn}, h {pv.ViewHour:0.0}, moments {StagedMoments.Playing}] stages {stages}; baby ages {babies}; acts {kinds}";
        }

        IEnumerator Grown(float years = 8f, float hour = 10f, int kids = 0, bool toddler = false)
        {
            yield return OpenSlice(seed: Seed);
            SimLayoutSource.DebugSkipYears(years);
            yield return null;
            // Batch 4: the Slice box stays a Camp of five grown-ups through the skip (no kids; its one walking-age baby had no carer in
            // the play test), so the test brings its own family: births aged on to a walker (2) or a kid (7). Each birth queues a
            // newborn moment; the calm loop below stops those.
            var born = new System.Collections.Generic.List<Notable>();
            for (int i = 0; i < kids + (toddler ? 1 : 0); i++) { var n = Sim.DebugBirth(); Assert.IsNotNull(n, "a grown-up to be a parent"); born.Add(n); }
            if (born.Count > 0)
            {
                SimLayoutSource.DebugSkipYears(0.1f); // past the births' own day (a birth's scene has every grown-up cheering for hours)
                yield return null;
                for (int i = 0; i < born.Count; i++) born[i].age = i < kids ? 7f : 2f;
                People.Planner.Invalidate();
            }
            Sim.CleanAll();
            PeopleView.DebugSetHour(hour);
            yield return Frames(4);
            yield return WaitAtMost(() => GameUiPanel.Toasts.Current == null && GameUiPanel.Toasts.Waiting == 0, 6f);
            // Batch 4: the year skips queue #370 staged moments (a wedding, a new chief) whose live blocks take every adult, so no carer
            // has free hands and no parent is free to hug. Stop them until none starts for 2 s (docs/tooling.md, batch-2 trap 4).
            for (int calm = 0, f = 0; calm < 120 && f < 1200; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
            PeopleView.DebugSetHour(hour);
            yield return Frames(4);
        }

        /// <summary>#989: a village day as played, nothing forced. Whenever a toddler walks after its carer, it is drawn and near them (a
        /// player sees the pair together); hugs are on and how many played is logged, not asserted.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator AVillageDay_ToddlersWalkNearTheirCarer_HugsAreLogged()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, Seed);
            Assert.IsTrue(BeatFlags.Hugs, "hugs are on (the user, 2026-11-06)");
            Assert.IsNotNull(HugDirector.Instance, "the hug director runs on the Slice");
            var since = new System.Collections.Generic.Dictionary<int, float>();
            var hugs = new System.Collections.Generic.HashSet<PairEvent>();
            int toddles = 0, checkedFrames = 0;
            string far = null;
            yield return WatchDays(1f, pv =>
            {
                foreach (var e in PairStage.Events) if (e.kind == PairKind.Hug && hugs.Add(e)) Debug.Log($"[family day] hug at {pv.Now}");
                var now = new System.Collections.Generic.HashSet<int>();
                foreach (var a in pv.Activities)
                {
                    if (!a.carryOnFoot || a.carriedBy.IsNone) continue;
                    now.Add(a.who.Key);
                    if (!since.ContainsKey(a.who.Key)) { since[a.who.Key] = Time.realtimeSinceStartup; toddles++; Debug.Log($"[family day] {a.who} toddles after {a.carriedBy} at {pv.Now}"); }
                    if (Time.realtimeSinceStartup - since[a.who.Key] < 2f) continue; // the first steps catch up
                    if (!pv.TryGetDollPose(a.who, out var pose) || pose.hidden) { far ??= $"{a.who} toddles after {a.carriedBy} but isn't drawn ({pv.Now})"; continue; }
                    if (pv.TryGetDollPosition(a.who, out var bp) && pv.TryGetDollPosition(a.carriedBy, out var cp))
                    {
                        checkedFrames++;
                        if ((bp - cp).magnitude > 1f) far ??= $"{a.who} is {(bp - cp).magnitude:0.00} u from its carer {a.carriedBy} ({pv.Now})";
                    }
                }
                foreach (var k in since.Keys.Where(k => !now.Contains(k)).ToList()) since.Remove(k);
                return true;
            });
            Debug.Log($"[family day] census: {toddles} toddling walks ({checkedFrames} frames checked), {hugs.Count} hugs");
            Assert.IsNull(far, "a toddling kid stays drawn by its carer");
            AssertNoErrors("a village day");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AKidTumblesInTheRabbitChase()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true; // batch 4: rabbits live only in a living-land box (the Slice default was off, so this was always Inconclusive)
            try
            {
            yield return Grown(hour: 14f, kids: 4);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            var rv = RabbitView.Instance;
            Assert.IsNotNull(rv, "the rabbit view runs on a living-land Slice");
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z); // green for them to live on
            Debug.Log("[tumble] " + EcoDebug.AddRabbits(6));
            PeopleView.DebugSetHour(14f);
            yield return Until(() => !rv.SignPlaying && rv.Shown >= 1, 15f, "!rv.SignPlaying && rv.Shown >= 1");
            Assert.GreaterOrEqual(rv.Shown, 1, "rabbits on view to chase");
            string said = KidPlayDirector.DebugTumble();
            Debug.Log("[tumble] " + said);
            StringAssert.Contains("trips", said, "the cheat starts a chase with a tumble " + Census());
            var pv = People;
            float flat = 0f, end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end && flat < 70f)
            {
                yield return null;
                foreach (var a in pv.Activities)
                    if (pv.Planner.StageOf(a.who) == LifeStage.Kid && pv.TryGetDollPose(a.who, out var p) && !p.hidden) flat = Mathf.Max(flat, p.lean);
            }
            Assert.Greater(flat, 70f, "a kid went flat on its front");
            yield return Shot("kid-tumble");
            AssertNoErrors("tumble");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }
    }
}
