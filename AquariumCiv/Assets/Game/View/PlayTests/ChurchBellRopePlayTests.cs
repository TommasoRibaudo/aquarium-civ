// #926 (animation-specs B88.c, signed off 2026-12-08): the town church's bell rope in the real box (PlayMode; the ticket tier:
// PROJ=... bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.ChurchBellRopePlayTests||b88c").
// - EachTownLook_RopeRises_BellSwings_KeeperOutside: the Norman and the tiered stave church, the cheat (kid along): the rope's end goes down
//   and up again (the pulls), the bell swings past 30 deg, the keeper pulls in front of the door's face (outside the walls), and everyone is
//   free once it ends.
// - VillageLooks_KeepTheHandBell: the village churches have no rope (the cheat says so; nothing plays).
using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("ChurchBellRopeB88c")]
    public class ChurchBellRopePlayTests : PlayTestBase
    {
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        public override void TearDown() { CampLife.OnlyCheats = false; CampCheats.SetChurchLook(-1); base.TearDown(); }

        IEnumerator Town()
        {
            yield return OpenBox(BoxStage.Town);
            if (GameClock.Instance.Sim.Settlement.Church() == null) Assert.Inconclusive("the town box has no church");
            CampLife.OnlyCheats = true;
            PeopleView.DebugSetHour(10f);
            yield return Frames(3);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EachTownLook_RopeRises_BellSwings_KeeperOutside()
        {
            yield return Town();
            var pv = PeopleView.Find();
            var camp = pv.Camp;
            foreach (var look in new[] { ChurchLook.ATown, ChurchLook.CTown })
            {
                Debug.Log("[B88c] " + CampCheats.SetChurchLook((int)look));
                yield return Frames(5);
                Assert.IsTrue(camp.BellRopeGeo(out var rope), $"{look}: the town church has a rope");
                string r = CampCheats.ChurchBellRopeKid();
                Debug.Log($"[B88c] {look}: {r} | {CampCheats.ChurchBellRopeStatus()}");
                var sc = camp.BellRopeScene;
                Assert.IsNotNull(sc, $"{look}: the bell rope plays ({r})");
                var keys = sc.keys.ToList();
                int keeper = keys[0];
                float lo = float.MaxValue, hi = float.MinValue, tilt = 0f, minFront = float.MaxValue; int seen = 0;
                var rest = rope.rest.y;
                while (camp.Scenes.Contains(sc))
                {
                    yield return null;
                    if (camp.BellDrawnAt < 0f) continue;
                    lo = Mathf.Min(lo, camp.BellRopeEndY); hi = Mathf.Max(hi, camp.BellRopeEndY);
                    tilt = Mathf.Max(tilt, Mathf.Abs(camp.BellTiltNow));
                    var a = pv.Activities.FirstOrDefault(x => x.who.Key == keeper);
                    if (pv.Camp.UseOf(keeper) == CampUse.ChurchBellRope.ToString() && camp.BellTiltNow != 0f && pv.TryGetDollFeet(a.who, out var w))
                    {
                        var l = Box.Root.InverseTransformPoint(w);
                        minFront = Mathf.Min(minFront, Vector2.Dot(new Vector2(l.x, l.z) - rope.door, rope.outward));
                        seen++;
                    }
                }
                yield return Frames(3);
                Debug.Log($"[B88c] {look}: rope end {lo:0.000}..{hi:0.000} (rest {rest:0.000}), bell {tilt:0.0} deg, keeper {minFront:0.000} out of the door's face over {seen} frames, kid {(keys.Count > 1)}");
                Assert.Greater(hi - lo, 0.04f, $"{look}: the rope's end rises and falls with the pulls");
                Assert.Greater(tilt, 30f, $"{look}: the bell swings");
                Assert.Greater(seen, 0, $"{look}: the keeper was seen ringing");
                Assert.Greater(minFront, 0f, $"{look}: the keeper pulls outside the walls (in front of the door's face)");
                foreach (int k in keys) Assert.AreNotEqual(CampUse.ChurchBellRope.ToString(), camp.UseOf(k), $"{look}: person {k} is free after the bell");
                Assert.IsNull(camp.BellRopeScene, $"{look}: the beat ended");
            }
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator VillageLooks_KeepTheHandBell()
        {
            yield return Town();
            var camp = PeopleView.Find().Camp;
            foreach (var look in new[] { ChurchLook.AVillage, ChurchLook.CVillage })
            {
                CampCheats.SetChurchLook((int)look);
                yield return Frames(3);
                Assert.IsFalse(camp.BellRopeGeo(out _), $"{look}: no rope");
                string r = CampCheats.ChurchBellRopeNow();
                Debug.Log($"[B88c] {look}: {r}");
                StringAssert.Contains("no rope", r, $"{look}: the cheat says why");
                Assert.IsNull(camp.BellRopeScene, $"{look}: nothing plays");
                Assert.IsFalse(CampLife.BellByRope && camp.BellRopeGeo(out _), $"{look}: RingBell keeps the hand bell");
            }
            CloseSlice();
        }
    }
}
