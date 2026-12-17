// #897 (docs/design/animation-specs.md B85): the house upgrade beat in the real box (PlayMode; one box per test:
// PROJ=... bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.HouseUpgradePlayTests||b85").
// - Roofing_VillageA / _TownC: "Play the roofing beat" plays R.a on a pending home: the roofer climbs (a doll stands near the eave: the motion),
//   the done mark completes the look once (the home's next look, one log entry), the ladder stays as a trace and goes at dusk.
// - OffCameraTrace_Village: a home finished with no beat leaves the trace (ladder and loose material) until dusk.
// - CatchUp_Village / _Town: R.b (tent to hut) and R.d (up a storey) play and leave the home in the box's era.
// - StagedFirst_Village: S.a plays (the neighbours' line) and writes the era's one chronicle line.
// #989: natural life stays on while the beats play (no CampLife.OnlyCheats) and the front-yard push-out is no longer asserted.
using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("HouseUpgradeB85")]
    public class HouseUpgradePlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;
        static CampLife Camp => PeopleView.Find().Camp;

        [TearDown]
        public void Restore() { DayLightDriver.DebugPauseClock(false); }

        IEnumerator Staged(BoxStage stage, HouseSet set)
        {
            yield return OpenBox(stage);
            // #989: natural life stays on (no CampLife.OnlyCheats): the beat plays among the village's own day
            DayLightDriver.DebugPauseClock(true);
            Debug.Log("[897] " + CampCheats.HouseSetAll(set == HouseSet.A ? 0 : 1, 2));
            Debug.Log("[897] " + CampCheats.AllHomesToLook(0));
            PeopleView.DebugSetHour(11f);
            yield return Frames(3);
        }

        /// <summary>Plays <paramref name="cheat"/>'s beat to its end; returns through <paramref name="done"/> the lot it played on.</summary>
        IEnumerator Play(System.Func<string> cheat, RoofStep want, System.Action<Lot, RoofPlan> done, bool orFirst = false)
        {
            string r = cheat();
            Debug.Log("[897] " + r);
            var plan = Camp.UpgradePlanNow(out _, out var scene);
            Assert.IsNotNull(plan, "the beat plays: " + r);
            if (!(orFirst && plan.step == RoofStep.FirstRoof)) Assert.AreEqual(want, plan.step, "the beat: " + r); // the box's era may still owe its staged first (S.a)
            var lot = Sim.Settlement.LookPending;
            Assert.IsNotNull(lot, "its home is pending while it plays");
            // #989: the old "nobody outside the cast in the front yard" check is gone: it tested the camera-staging push-out
            // (CampLife.KeepUpgradeClear), and neighbours may stand and watch a roof go on
            yield return Until(() => Camp.UpgradePlanNow(out _, out _) == null, scene.Length + 15f, $"{want} ends");
            yield return Frames(3);
            Debug.Log("[897] " + Camp.UpgradeStatus() + $"; lift {Camp.UpgradeLiftMax:0.000}");
            done(lot, plan);
        }

        IEnumerator RoofingOnce(BoxStage stage, HouseSet set)
        {
            yield return Staged(stage, set);
            int logs = Sim.State.settle.houseLooks.Count;
            int done0 = Camp.UpgradesCompleted;
            Era era0 = default; int look0 = -1;
            Lot played = null; RoofPlan plan = null;
            yield return Play(() =>
            {
                string r = CampCheats.PlayRoofing();
                var l = Sim.Settlement.LookPending; if (l != null) { era0 = l.lookEra; look0 = l.look; }
                return r;
            }, RoofStep.Roofing, (l, p) => { played = l; plan = p; }, true);
            Assert.AreEqual(done0 + 1, Camp.UpgradesCompleted, "the done mark completed the look once");
            Assert.IsTrue(played.lookEra > era0 || played.look > look0, $"the home took its next look ({era0} {look0} -> {played.lookEra} {played.look})");
            Assert.AreEqual(logs + 1, Sim.State.settle.houseLooks.Count, "one look change logged");
            Assert.IsNull(Sim.Settlement.LookPending, "nothing pending after the beat");
            Assert.That(Camp.UpgradeLiftMax, Is.GreaterThan(plan.house.eave * 0.5f), "the roofer climbed toward the eave (the beat moved)");
            Assert.AreEqual(1, Camp.TracesNow, "the ladder stays leaning after the beat");
            PeopleView.DebugSetHour(18.5f);
            yield return Until(() => Camp.TracesNow == 0, 3f, "the trace goes at dusk");
            AssertNoErrors("roofing");
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Roofing_VillageA() { yield return RoofingOnce(BoxStage.Village, HouseSet.A); }

        [UnityTest, Timeout(600000)]
        public IEnumerator Roofing_TownC() { yield return RoofingOnce(BoxStage.Town, HouseSet.C); }

        [UnityTest, Timeout(600000)]
        public IEnumerator OffCameraTrace_Village()
        {
            yield return Staged(BoxStage.Village, HouseSet.C);
            int left = Camp.TracesLeft;
            Debug.Log("[897] " + CampCheats.RoofingOffCamera());
            yield return Until(() => Camp.TracesLeft == left + 1, 2f, "the off-camera trace is left");
            Assert.AreEqual(1, Camp.TracesNow);
            Assert.AreEqual(0, Camp.UpgradesStarted, "no beat played");
            PeopleView.DebugSetHour(18.5f);
            yield return Until(() => Camp.TracesNow == 0, 3f, "the trace goes at dusk");
            AssertNoErrors("off camera");
            CloseSlice();
        }

        IEnumerator CatchUp(BoxStage stage, HouseSet set, RoofStep want, Era box)
        {
            yield return Staged(stage, set);
            Lot played = null;
            yield return Play(CampCheats.RoofingCatchUp, want, (l, p) => played = l);
            Assert.AreEqual(box, played.lookEra, "the home is in the box's era after its catch-up");
            Assert.AreEqual(0, BoxView.HiddenPieces.Count, "the house is back in the box's chunks");
            AssertNoErrors(want.ToString());
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator CatchUp_Village() { yield return CatchUp(BoxStage.Village, HouseSet.A, RoofStep.TentToHut, Era.Village); }

        [UnityTest, Timeout(600000)]
        public IEnumerator CatchUp_Town() { yield return CatchUp(BoxStage.Town, HouseSet.C, RoofStep.UpAStorey, Era.Town); }

        [UnityTest, Timeout(600000)]
        public IEnumerator StagedFirst_Village()
        {
            yield return Staged(BoxStage.Village, HouseSet.A);
            Lot played = null;
            yield return Play(CampCheats.StageAndPlayFirst, RoofStep.FirstRoof, (l, p) => played = l);
            int id = SimCore.HouseLookLineIdBase + (int)Era.Village;
            Assert.AreEqual(1, Sim.State.chronicle.Count(e => e.id == id), "the era's first writes one chronicle line");
            Assert.AreEqual(1, played.look, "the staged home took its second look");
            AssertNoErrors("staged first");
            CloseSlice();
        }
    }
}
