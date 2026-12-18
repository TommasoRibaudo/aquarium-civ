// #1010 (people-and-narrator B4, tasks): a task's steps in the real box (PlayMode; the ticket tier:
// bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.TaskStepsPlayTests||tasks").
// - AFieldTask_EachStepIsTheNextRow (watched, as played): a village worker out in a field; each new step of their task they walk a
//   short way to the next row (the doll moves), and the task ends for a reason. Shots of one person's morning go to Temp/agent.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("TaskStepsB4")]
    public class TaskStepsPlayTests : PlayTestBase
    {
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();

        static bool OutInTheField(in PersonActivity a) =>
            !a.moving && a.source == ActivitySource.Schedule && a.Group is ActivityGroup.Work or ActivityGroup.Chore &&
            a.place.kind is PlaceKind.Field or PlaceKind.Pasture or PlaceKind.Meadow or PlaceKind.Woods or PlaceKind.ForestEdge or PlaceKind.Bushes;

        [UnityTest, Timeout(600000), Explicit("since #1033 the worker it follows, once the camera is on them, starts a story that calls the village to the green for ~50 s; rewrite to follow someone without a story waiting (#888, #1043)")]
        public IEnumerator AFieldTask_EachStepIsTheNextRow()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village);
            var pv = PeopleView.Find();
            PeopleView.DebugSetHour(7.6f);
            yield return Frames(10);
            // #1043: a gathering due on the green (since couples court, #1033, a wedding can fall on this morning) pulls its folk in within a
            // second: let it form, then follow someone it left at work
            yield return WaitAtMost(() => pv.Activities.Any(x => x.source == ActivitySource.Scene), 2f);
            PersonRef who = PersonRef.None;
            yield return Until(() =>
            {
                foreach (var a in pv.Activities) if (OutInTheField(a) && a.Group == ActivityGroup.Work && pv.Now.hour < 10.5f) { who = a.who; return true; }
                return false;
            }, 20f, "someone at work out in a field");
            Debug.Log($"[#1010] following {who.Key} ({pv.Planner.JobOf(who)})");
            int lastStep = -1, changes = 0, moved = 0, shots = 0;
            var log = new List<string>();
            float watch = 0f, changeAt = -1f; Vector2 atChange = default; ActivityKind kindAt = default;
            TaskEnd lastWhy = TaskEnd.None;
            int seenStep = -2; ActivityKind seenKind = default; var seen = new List<string>();
            while (watch < 75f)
            {
                var a = pv.Activities.FirstOrDefault(x => x.who.Key == who.Key);
                if (pv.TryGetDollTransform(who, out var tr)) { Rig.CancelFlight(); Rig.zoom = 0.45f; Rig.target = tr.position; Rig.Apply(); }
                pv.TryGetDollPosition(who, out var pos);
                if (a.taskEnd != TaskEnd.None) lastWhy = a.taskEnd;
                if (a.taskStep != seenStep || a.kind != seenKind) { seenStep = a.taskStep; seenKind = a.kind; seen.Add($"{watch:0.0}s [{a.taskStep}] {a.kind} {a.source} {a.place.kind}{(a.moving ? " moving" : "")}"); } // #1043: what they did between the logged steps
                if (OutInTheField(a) && a.taskStep != lastStep)
                {
                    if (lastStep >= 0 && a.taskStep > lastStep) { changes++; changeAt = watch; atChange = pos; kindAt = a.kind; }
                    lastStep = a.taskStep;
                    log.Add($"{watch:0.0}s step {a.taskStep} {a.kind} at ({pos.x:0.00},{pos.y:0.00}) {a.taskEnd}");
                }
                if (changeAt >= 0f && watch - changeAt >= 4f)
                {
                    float d = (pos - atChange).magnitude;
                    log.Add($"  4 s after: moved {d:0.000}");
                    if (d >= 0.04f) moved++;
                    changeAt = -1f;
                    if (shots < 4) { yield return Shot($"b1010_row_{shots++}"); }
                }
                watch += Time.deltaTime;
                yield return null;
                if (!OutInTheField(a) && lastStep >= 0 && a.kind != ActivityKind.None && changes >= 2 && changeAt < 0f) break; // the task is over
            }
            Debug.Log("[#1010] " + string.Join("\n", log) + $"\nlast reason seen: {lastWhy}");
            Assert.GreaterOrEqual(changes, 2, "the task has steps (seconds each), not one long pose: " + string.Join(" | ", log) + " || all they did: " + string.Join(" | ", seen));
            Assert.GreaterOrEqual(moved, changes - 1, "each new step out in the field is the next row: they walk a short way over: " + string.Join(" | ", log));
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float t = 0f;
            while (!done()) { if ((t += Time.unscaledDeltaTime) > seconds) Assert.Fail("never: " + what); yield return null; }
        }
    }
}
