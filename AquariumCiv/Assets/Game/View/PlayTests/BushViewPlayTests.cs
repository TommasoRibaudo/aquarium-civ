using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #288 phase 2: the berry bushes at a phone size. Flowers in spring, berries in summer, bare in winter; the first bush's
    /// sign (a bird lands, one points, one walks to look) plays once; pickers sent by the debug cheat walk to a real bush cell,
    /// reach and pick (berries drop on that bush). "+N bushes" only reaches the state; the seasons come by the time-advance
    /// cheat. Screenshots go to Temp/agent/bush_*.png.
    /// <para>#888: the pick waited for a gatherer's natural day (up to 120 s at 6x), which in a fresh camp is the grass fire's tinder
    /// run at the meadow (LifePlanner.TinderWork), not the bushes. Who goes to a bush is a plan check (EcoBushesTests
    /// .GatherersGoToBushCellsThatGrew), the basket carried to the pile too (StashTipTests); here the cheat sends the pickers.</para>
    /// </summary>
    [Category("BushView")]
    public class BushViewPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;

        static bool Is(Season s) => LifeClock.SeasonOf(Sim.State.month) == s;

        static void ToSeason(Season s)
        {
            for (int i = 0; i < 8 && !Is(s); i++) EcoDebug.SkipSeasons(1);
        }

        IEnumerator Fly(BoxView box, float x, float z, float zoom)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            rig.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig.minZoom * zoom, 0.25f), 0.4f);
            for (int i = 0; i < 200 && rig.IsFlying; i++) yield return null;
            yield return Frames(10);
        }

        /// <summary>The view day turns at midnight, not when the sim's month ticks: run the clock over midnight so the view shows the new season.</summary>
        static IEnumerator TurnDay(PeopleView pv)
        {
            long d0 = pv.Now.day;
            PeopleView.DebugSetHour(23.7f);
            pv.timeScale = 20f;
            yield return Until(() => pv.Now.day != d0, 20f, "the view day turned at midnight");
            pv.timeScale = 1f;
            yield return Frames(40);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Seasons_FirstBushSign_Picking()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            PeopleView pv = null;
            try
            {
                yield return OpenSlice(seed: 4242);
                Assert.IsTrue(Sim.EcologyOn, "a living-land box");
                var box = Object.FindAnyObjectByType<BoxView>();
                var bv = BushView.Instance;
                Assert.IsNotNull(bv, "the bush view is on the box");
                pv = PeopleView.Find();
                ToSeason(Season.Spring);
PeopleView.DebugSetHour(7.5f);
                yield return Frames(30);
                Assert.AreEqual(0, bv.DotsShown, "no bushes, no berries");

                // ---- the first bush: bird, a person pointing, another walking over to look
                StringAssert.DoesNotContain("no bush", EcoDebug.FirstBushNow());
                int first = Sim.FirstBushCell;
                Assert.GreaterOrEqual(first, 0, "the first bush stands");
                pv.timeScale = 3f;
                yield return Until(() => bv.SignsPlayed > 0, 10f, "bv.SignsPlayed > 0");
                Assert.AreEqual(1, bv.SignsPlayed, "the sign started");
                Assert.AreEqual(first, bv.BirdCell);
                Assert.IsFalse(bv.LastPointer.IsNone, "someone near enough to point");
                bool looked = false, pointed = false, landed = false, shot = false;
                float t0 = Time.realtimeSinceStartup;
                while (bv.SignPlaying && Time.realtimeSinceStartup - t0 < 30f)
                {
                    foreach (var a in pv.Activities)
                    {
                        if (a.kind == ActivityKind.Inspect && a.place.kind == PlaceKind.BushCell && a.place.index == first) looked = true;
                        if (a.who.Equals(bv.LastPointer) && a.kind == ActivityKind.Point) pointed = true;
                    }
                    if (bv.BirdLanded) landed = true;
                    if (landed && !shot && Time.realtimeSinceStartup - t0 > 4f)
                    {
                        shot = true;
                        yield return Fly(box, SiteMap.CXc(first), SiteMap.CZc(first), 1.3f);
                        yield return Shot("bush_01_first_bush_bird_close");
                        Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                        yield return Frames(15);
                        yield return Shot("bush_02_first_bush_bird_default");
                    }
                    yield return null;
                }
                Debug.Log($"[bush] sign: landed {landed}, pointed {pointed}, looked {looked}");
                Assert.IsTrue(landed, "the bird landed on the bush");
                Assert.IsTrue(pointed, "the one nearest pointed (Point activity)");
                Assert.IsFalse(bv.SignPlaying, "and the bird flew off");
                pv.timeScale = 1f;
                yield return Frames(60);
                Assert.AreEqual(1, bv.SignsPlayed, "once");

                // ---- spring: flowers
                Assert.Greater(bv.DotsShown, 0, "flowers on the first bush in spring");

                // ---- summer: berries; more bushes; a gatherer picks
                EcoDebug.OpenCampGate(); // before the camp everyone digs roots in the hollow (#285): the bushes are for the camp's gatherers
                EcoDebug.AddBushes(8);
                ToSeason(Season.Summer);
                PeopleView.DebugSetHour(8.5f);
                yield return Frames(40);
                Assert.Greater(bv.BushesWithBerries, 1, "berries on the bushes in summer");
                Assert.Greater(bv.DotsShown, 6);
                var cells = new List<int>(); Sim.BushCells(cells);
                yield return Fly(box, SiteMap.CXc(cells[0]), SiteMap.CZc(cells[0]), 1.6f);
                yield return Shot("bush_03_summer_berries_close");
                Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                yield return Frames(15);
                yield return Shot("bush_04_summer_berries_default");

                // the pickers: the cheat's planner call sends three grown-ups and a kid to the bush nearest the camp. #888: the panel's
                // cheat gives them 0.8 view hours (12.8 s of a morning), and the walk out plus the shots below used it up before a pick
                // landed (the test then waited 40 s at 6x for nobody). Here they get 3 hours, and the pick is awaited before any shot.
                int sentTo = pv.Planner.DebugPickersNow(pv.Now, 3, 3f);
                Debug.Log("[bush] pickers to bush " + sentTo);
                Assert.GreaterOrEqual(sentTo, 0, "pickers sent to a bush");
                int picks0 = bv.PicksDone, pickCell = -1;
                yield return Until(() =>
                {
                    foreach (var a in pv.Activities)
                        if (!a.moving && a.kind == ActivityKind.Gather && a.place.kind == PlaceKind.BushCell) { pickCell = a.place.index; return true; }
                    return false;
                }, 30f, "a picker stands at a bush cell and reaches");
                Assert.IsTrue(cells.Contains(pickCell), "it is a bush the land grew");
                yield return WaitAtMost(() => bv.PicksDone > picks0, 15f); // a visible pick every 2.5 s, the basket's every 5 s
                if (bv.PicksDone == picks0) Debug.Log($"[bush] no pick yet: pickers {bv.PickersNow}, hour {pv.Now.hour:0.00}, berries at {pickCell} {Sim.BerriesAt(pickCell, pv.Now.day, (int)LifeClock.SeasonOf(pv.Now.day)):0.00}, hits {(BerryPickView.Instance != null ? BerryPickView.Instance.HitsSeen : -1)}");
                yield return Until(() => bv.PicksDone > picks0, 0.5f, "the picker picked the bush");
                yield return Fly(box, SiteMap.CXc(pickCell), SiteMap.CZc(pickCell), 1.2f);
                yield return Shot("bush_05_picker_close");
                Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                yield return Frames(10);
                yield return Shot("bush_06_picker_default");
                Debug.Log($"[bush] pick: cell {pickCell}, last pick {bv.LastPickCell}, picks {bv.PicksDone - picks0}");
                Assert.IsTrue(cells.Contains(bv.LastPickCell), "the picked bush is one the land grew");
                Assert.Less(Sim.BerriesAt(bv.LastPickCell, pv.Now.day, (int)LifeClock.SeasonOf(pv.Now.day)), 1f, "berries dropped on that bush");

                // ---- winter: bare; next spring: flowers again
                ToSeason(Season.Winter);
                yield return TurnDay(pv);
                yield return Until(() => bv.DotsShown == 0, 3f, "bv.DotsShown == 0");
                Assert.AreEqual(0, bv.DotsShown, $"bare in winter (month {Sim.State.month}, sim season {LifeClock.SeasonOf(Sim.State.month)}, view day {pv.Now.day}, state {Sim.BerryStateOf((int)LifeClock.SeasonOf(Sim.State.month))})");
                ToSeason(Season.Spring);
                yield return TurnDay(pv);
                yield return Until(() => bv.DotsShown > 0, 3f, "bv.DotsShown > 0");
                Assert.Greater(bv.DotsShown, 0, "flowers in spring");
            }
            finally { if (pv != null) pv.timeScale = 1f; GameClock.EcologyPref = prefWas; }
        }
    }
}
