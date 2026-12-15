using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #708 (B70) and #709 (B71) on the real scene at 750x1334: the fish as shadows and at the glass, their dart; the nest built in three
    /// trips, its eggs over a spring day as played (#989: the gatherer and the kids are watched, not sent), the chicks, the fly-off and the
    /// empty nest through the year. Phone shots go to Temp/agent/708/ and Temp/agent/709/.
    /// </summary>
    [Category("FishNest")]
    public class FishNestPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;
        static bool InSeason(Season s) => LifeClock.SeasonOf(Sim.State.month) == s;
        static void ToSeasonSim(Season s) { for (int i = 0; i < 8 && !InSeason(s); i++) EcoDebug.SkipSeasons(1); }

        /// <summary>The sim's season, then the view's day over midnight so the view (the kids' water, the HUD) has it too.</summary>
        static IEnumerator ToSeason(Season s, float hour)
        {
            ToSeasonSim(s);
            var pv = PeopleView.Find();
            long d0 = pv.Now.day;
            PeopleView.DebugSetHour(23.8f);
            pv.timeScale = 20f;
            float t = Time.realtimeSinceStartup;
            while (pv.Now.day == d0 && Time.realtimeSinceStartup - t < 20f) yield return null;
            pv.timeScale = 1f;
            PeopleView.DebugSetHour(hour);
            yield return Frames(20);
            Debug.Log($"[FishNest] season: sim month {Sim.State.month} ({LifeClock.SeasonOf(Sim.State.month)}), view day {pv.Now.day} ({LifeClock.SeasonOf(pv.Now.day)}), was day {d0}");
        }

        /// <summary>Two kids join (a fresh living land has five grown-ups only).</summary>
        static IEnumerator Grown()
        {
            Debug.Log("[FishNest] kids: " + Sim.DebugAddKids(2));
            yield return Frames(30);
        }

        [TearDown]
        public void Close() => CloseSlice();

        static void Budget(FishView fv)
        {
            var sc = fv.School;
            Assert.LessOrEqual(sc.fish.Count, AnimalBudget.Fish, "drawn fish within the budget");
            Assert.LessOrEqual(sc.fish.Count, Sim.EcoFish, "never more than the stock");
            Assert.LessOrEqual(fv.SidesShown, FishSchool.MaxOnWalls, "at most two at the glass");
            foreach (var f in sc.fish)
            {
                if (f.mode == FishSchool.Mode.Shadow) Assert.AreEqual(0f, f.sideScale);
                if (f.mode == FishSchool.Mode.Wall) Assert.AreEqual(0f, f.shadowScale);
                if (f.SideDrawn) Assert.IsTrue(sc.WallFits(f.side, f.along), "a side fish inside a wall 0.06 u deep");
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fish_Shadows_Glass_Dart_KidsByHand()
        {
            UseLivingLand();
            yield return OpenSlice(750, 1334, seed: 4242);
            Assert.IsTrue(Sim.EcologyOn);
            var fv = FishView.Instance;
            Assert.IsNotNull(fv, "the fish view is on the box");
            yield return Grown();
            if (Sim.EcoFish == 0) Assert.AreEqual(0, fv.Wanted, "no fish before they are placed");
            string r = FishView.DebugShadows(); // the water first (it passes seasons), the fish placed
            yield return ToSeason(Season.Summer, 11f);
            Debug.Log("[FishNest] shadows: " + r);
            Assert.Greater(Sim.EcoFish, 0, r);
            yield return Until(() => fv.ShadowsShown > 0, 20f, "fv.ShadowsShown > 0");
            Assert.Greater(fv.ShadowsShown, 0, "shadows on the water after the arrival");
            for (int i = 0; i < 60; i++) { Budget(fv); yield return null; }
            FishView.DebugShadows();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("708/pond-shadows");

            int darts = fv.School.Darts;
            Debug.Log("[FishNest] startle: " + FishView.DebugStartle());
            Assert.Greater(fv.School.Darts, darts, "they dart from a ring");
            yield return new WaitForSecondsRealtime(0.12f);
            yield return Shot("708/pond-dart");

            string g = FishView.DebugGlass();
            Debug.Log("[FishNest] glass: " + g);
            if (g.Contains("pane"))
            {
                yield return new WaitForSecondsRealtime(1.5f);
                Assert.Greater(fv.SidesShown, 0, "a fish at the glass");
                for (int i = 0; i < 90; i++) { Budget(fv); yield return null; }
                yield return Shot("708/glass-fish");
            }
            else Debug.LogWarning("[FishNest] no wall for side fish on this land: " + g);

            // #989: the kids' forced grab by hand (KidPlayDirector.Debug(FishGrab) + a 25 s deadline) is gone: a cheat's frequency is not a
            // test, and "they never catch one" is the sim's (EditMode)

            ToSeasonSim(Season.Winter);
            yield return Frames(20);
            Assert.IsTrue(fv.School.winter, "winter: slower and low");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        /// <summary>#989 (tests watch life): the nest's year, with nobody sent. The nest is placed and the eggs laid (sim state, not people),
        /// then a spring view day lives as played: the nest is built and drawn, and the drawn eggs follow the sim's. Whether a gatherer took
        /// an egg or the kids looked in is logged. Then the chicks hatch and fly off (sim state) and the empty nest stays through the year.
        /// The counts (one egg taken, never the last; two chicks) are the sim's: EditMode.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Nest_ASpringDayAsPlayed_DrawnAsTheSim_TheEmptyNestStays()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed: 4242, w: 750, h: 1334);
            var nv = NestView.Instance;
            Assert.IsNotNull(nv, "the nest view is on the box");
            yield return Grown();
            yield return ToSeason(Season.Spring, 8f);
            if (!Sim.NestStands) Assert.IsFalse(nv.NestShown, "no nest before one is built");
            int bush = Sim.DebugNestPlace();
            Assert.GreaterOrEqual(bush, 0, "a nest in a thicket");
            // the new thicket's bird sign plays first (BushView, 12.6 s) and the nest bird waits for it, then builds in three trips
            yield return Until(() => nv.TripsDone >= NestView.Trips && nv.Bird == NestView.BirdState.Perch, 40f + BushView.SignSeconds, "the nest built (three trips)");
            Assert.That(nv.NestGrowth, Is.EqualTo(1f).Within(0.01f), "the nest is whole");
            Assert.Greater(Sim.DebugNestLay(), 0, "eggs laid");
            yield return Until(() => nv.EggsShown == Sim.NestEggs, 10f, "the drawn eggs follow the sim");
            NestView.DebugLook();
            yield return Shot("709/nest-eggs-sitting");

            int looks = Sim.NestLooks, mismatch = 0, longest = 0;
            yield return WatchDays(1f, pv =>
            {
                mismatch = nv.EggsShown != Sim.NestEggs || nv.ChicksShown != Sim.NestChicks ? mismatch + 1 : 0;
                longest = Mathf.Max(longest, mismatch);
                return true;
            });
            yield return Frames(30);
            Debug.Log($"[FishNest] a spring day as played: eggs taken {Sim.NestEggsTakenThisSpring}, kids' looks {Sim.NestLooks - looks}, eggs {Sim.NestEggs}, scolds {nv.Scolds}, longest drawn-vs-sim gap {longest} frames");
            Assert.IsTrue(nv.NestShown, "the nest is drawn");
            Assert.AreEqual(Sim.NestEggs, nv.EggsShown, "the drawn eggs follow the sim");

            if (Sim.NestEggs > 0)
            {
                Assert.Greater(Sim.DebugNestHatch(), 0);
                yield return Until(() => nv.ChicksShown == Sim.NestChicks, 5f, "the drawn chicks follow the sim");
                Assert.AreEqual(0, nv.EggsShown);
                yield return Shot("709/nest-chicks");
                Assert.IsTrue(Sim.DebugNestFlyOff());
                yield return Until(() => nv.Bird == NestView.BirdState.Away && nv.ChicksShown == 0, 10f, "the chicks flew off");
            }
            Assert.IsTrue(nv.NestShown, "the empty nest stays");
            ToSeasonSim(Season.Summer); yield return Frames(20);
            Assert.IsTrue(nv.NestShown, "summer: the empty nest");
            ToSeasonSim(Season.Winter); yield return Frames(20);
            Assert.AreEqual(Sim.NestStands, nv.NestShown, "winter: as the sim has it (it keeps the empty nest)");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
