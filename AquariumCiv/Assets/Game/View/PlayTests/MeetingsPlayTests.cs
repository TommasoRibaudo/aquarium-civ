// #1011 (people-and-narrator B5/B6, households and meetings): "with" in the real box (PlayMode; the ticket tier:
// bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.MeetingsPlayTests||meetings").
// - AMealTogether_TheTwoSitWithinReach (watched, as played): at lunch someone eats with someone; the two dolls are within reach of
//   each other (side by side at the table, the door or the field), not across the ring. Shots of the pair go to Temp/agent.
// - AnEveningSitTogether_TheTwoSitWithinReach: the same for a sit together on the green in the evening.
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
    [Category("MeetingsB6")]
    public class MeetingsPlayTests : PlayTestBase
    {
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        const float Reach = 0.4f; // the watch's "within reach" (Tools/lifewatch/lenses.py NEAR)

        [UnityTest, Timeout(600000)]
        public IEnumerator AMealTogether_TheTwoSitWithinReach() => Pair(11.7f, ActivityKind.Eat, "b1011_meal");

        [UnityTest, Timeout(600000)]
        public IEnumerator AnEveningSitTogether_TheTwoSitWithinReach() => Pair(18.9f, ActivityKind.SitTogether, "b1011_evening");

        IEnumerator Pair(float hour, ActivityKind kind, string shot)
        {
            yield return OpenBoxAsPlayed(BoxStage.Village);
            var pv = PeopleView.Find();
            PeopleView.DebugSetHour(hour);
            yield return Frames(10);
            PersonRef a = PersonRef.None, b = PersonRef.None;
            yield return Until(() =>
            {
                foreach (var x in pv.Activities)
                {
                    if (x.kind != kind || x.moving || x.partner.IsNone) continue;
                    var y = pv.Activities.FirstOrDefault(q => q.who.Key == x.partner.Key);
                    if (y.moving || y.place != x.place || !pv.TryGetDollPosition(x.who, out _) || !pv.TryGetDollPosition(y.who, out _)) continue;
                    a = x.who; b = y.who; return true;
                }
                return false;
            }, 40f, $"two at {kind} together");
            Debug.Log($"[#1011] {kind}: {a.Key} with {b.Key} ({pv.Planner.JobOf(a)}, {pv.Planner.JobOf(b)})");
            var d = new List<float>();
            float watch = 0f;
            bool shotTaken = false;
            while (watch < 8f)
            {
                var x = pv.Activities.FirstOrDefault(q => q.who.Key == a.Key);
                if (x.kind != kind || x.moving || x.partner.Key != b.Key) break; // the meeting is over
                pv.TryGetDollPosition(a, out var pa);
                pv.TryGetDollPosition(b, out var pb);
                d.Add((pa - pb).magnitude);
                if (pv.TryGetDollTransform(a, out var tr)) { Rig.CancelFlight(); Rig.zoom = 0.4f; Rig.target = tr.position; Rig.Apply(); }
                if (!shotTaken && watch > 1.5f) { shotTaken = true; yield return Shot(shot); }
                watch += Time.deltaTime;
                yield return null;
            }
            d.Sort();
            Assert.Greater(d.Count, 10, "watched them together a while");
            float median = d[d.Count / 2];
            Debug.Log($"[#1011] {kind}: {d.Count} frames, distance median {median:0.000}, max {d[d.Count - 1]:0.000}");
            Assert.Less(median, Reach, $"the two at {kind} are within reach of each other (median {median:0.00})");
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float t = 0f;
            while (!done()) { if ((t += Time.unscaledDeltaTime) > seconds) Assert.Fail("never: " + what); yield return null; }
        }
    }
}
