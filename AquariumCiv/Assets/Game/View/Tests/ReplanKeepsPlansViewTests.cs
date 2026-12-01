using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #696 (the tent at night: people come out before the last sleeper goes in) and #697 (everyone sets off together and turns back), on
    /// the people's view of a live box (EditMode, #823: was ReplanKeepsPlansPlayTests on the scene): each replan trigger is forced at night
    /// and by day (<see cref="LifePlanner.DebugTrigger"/>, what the debug panel's "Replans" section calls), and across the frames after it
    /// the sleepers' dolls stay hidden in their tents and nobody's walk turns round. The planner-only twin is
    /// AquariumCiv.Life.Tests.ReplanKeepsPlansTests; this one checks what the dolls do.
    /// </summary>
    [Category("ReplanKeepsPlans")]
    public class ReplanKeepsPlansViewTests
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

        void Forget()
        {
            pv.Planner.ClearLive();
            foreach (var bd in sim.State.buildings) pv.Planner.ForgetTent(bd.id);
        }

        void Grown()
        {
            go = HeadlessBox.Slice(Seed, true, out sim, out _, out pv); // the camp of tents round the fire, as in the playtest
            HeadlessBox.SkipYears(go, 8f);
            HeadlessBox.Frames(pv, 1);
            sim.CleanAll();
            Forget(); // a staged moment left over from the skipped years would pull a sleeper out at night: not what these tests are about
            HeadlessBox.Frames(pv, 2);
        }

        static bool Asleep(PersonActivity a) => a.kind == ActivityKind.Sleep && !a.moving;

        public static IEnumerable<string> Triggers => LifePlanner.ReplanTriggers.Concat(new[] { "none" }); // "none" is the control: no replan

        [Test]
        public void EveryReplanTriggerAtNightLeavesTheSleepersHiddenInTheirTents([ValueSource(nameof(Triggers))] string trigger)
        {
            Grown();
            foreach (float hour in new[] { 20.4f, 21.6f, 23.2f })
            {
                Forget(); // the clean-up reaction from before the jump would still hold the people who walked then
                pv.SetHour(hour);
                HeadlessBox.Frames(pv, 4);
                pv.timeScale = 0f; // the clock stands still: the question is what the replan does, not what the clock does
                HeadlessBox.Frames(pv, 3);
                var asleep = pv.Activities.Where(Asleep).Select(a => a.who).ToList(); var sleptAt = pv.Now;
                if (hour > 21f) Assert.IsNotEmpty(asleep, $"somebody is asleep at {hour:0.0}");
                foreach (var who in asleep) Assert.IsFalse(pv.TryGetDollTop(who, out _), $"{who} is asleep, so their doll is hidden, before the replan");
                StringAssert.Contains(trigger, pv.Planner.DebugTrigger(trigger));
                for (int f = 0; f < 40; f++)
                {
                    HeadlessBox.Frames(pv, 1);
                    foreach (var who in asleep)
                    {
                        var a = pv.Activities.First(x => x.who.Equals(who));
                        if (!Asleep(a) && !(a.moving && a.place.kind == PlaceKind.Home)) { var segs = new List<PersonActivity>(); pv.Planner.DaySchedule(who, pv.Now.day, segs); Debug.Log($"{who} day plan around now: " + string.Join(" | ", segs.Where(x => x.end > pv.Now.hour - 0.5f && x.start < pv.Now.hour + 1f).Select(x => $"{x.start:0.00}-{x.end:0.00} {x.kind}{(x.moving ? '>' : '=')}{x.place.kind} src {x.source}")) + " ; " + pv.Planner.DebugLiveScenes() + $" ; live activity: src {a.source} start {a.start:0.00} end {a.end:0.00} carrying {a.carrying} tent {a.tent} enRoute {a.enRoute} prop {a.prop} chronicle {a.chronicleId} partner {a.partner}"); }
                        Assert.IsTrue(Asleep(a) || (a.moving && a.place.kind == PlaceKind.Home), $"{trigger} at {hour:0.0}, frame {f}: {who} got up (now {a.kind}, moving {a.moving}, to {a.place.kind}, view time {pv.Now}, was asleep at {sleptAt})");
                        Assert.IsFalse(pv.TryGetDollTop(who, out _), $"{trigger} at {hour:0.0}, frame {f}: {who} came out of the tent");
                    }
                }
            }
        }

        [Test]
        public void EveryReplanTriggerByDayLeavesTheWalkersWalking([ValueSource(nameof(Triggers))] string trigger)
        {
            // 17:20 and 6:30 are when the camp is on its way to supper / to work: the most walkers at once
            Grown();
            foreach (float hour in new[] { 6.5f, 17.3f })
            {
                Forget(); // the clean-up reaction from before the jump would still hold the people who walked then
                pv.SetHour(hour);
                pv.timeScale = 0f; // the clock stands still: the question is what the replan does
                HeadlessBox.Frames(pv, 4);
                var walking = pv.Activities.Where(a => a.moving && a.end > pv.Now.hour + 0.05f).ToDictionary(a => a.who.Key, a => (place: a.place, end: a.end));
                StringAssert.Contains(trigger, pv.Planner.DebugTrigger(trigger));
                for (int f = 0; f < 30; f++)
                {
                    HeadlessBox.Frames(pv, 1);
                    foreach (var a in pv.Activities)
                        if (walking.TryGetValue(a.who.Key, out var w) && w.end > pv.Now.hour + 0.02f)
                            Assert.IsTrue(a.moving && a.place == w.place, $"{trigger} at {hour:0.0}, frame {f}: person {a.who.Key} was walking to {w.place.kind} and is now {a.kind}{(a.moving ? '>' : '=')}{a.place.kind}");
                }
            }
        }
    }
}
