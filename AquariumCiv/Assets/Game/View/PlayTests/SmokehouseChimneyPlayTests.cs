// #878 round 2: a smokehouse beat about the smoke shows smoke. The "Feed the smoke now" cheat in a town whose rack is empty (no fish hang
// inside): the chimney smokes and puffs go up while the feed plays (CampLife.KeepsChimneyLit → FishRackView.KeepChimneyLit).
//   PROJ=... bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.SmokehouseChimneyPlayTests||878chimney"
using System.Collections;
using AquariumCiv.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("SmokehouseChimney878")]
    public class SmokehouseChimneyPlayTests : PlayTestBase
    {
        public override void TearDown() { CampLife.OnlyCheats = false; base.TearDown(); }

        static CampScene SceneOf(CampUse use)
        {
            var pv = PeopleView.Find();
            if (pv != null && pv.Camp != null) foreach (var s in pv.Camp.Scenes) if (s.use == use) return s;
            return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FeedTheSmoke_ChimneySmokes_EvenWithAnEmptyRack()
        {
            yield return OpenBox(BoxStage.Town, 7, livingLand: true);
            CampLife.OnlyCheats = true;
            PeopleView.DebugSetHour(10.5f);
            Debug.Log("[878 chimney] " + CampCheats.SmokehouseNow());
            yield return Frames(3);
            var sim = GameClock.Instance.Sim;
            Assume.That(sim.EcologyOn, "a living land");
            Assume.That(sim.Settlement.Smokehouse(), Is.Not.Null, "the town has its smokehouse");
            var fr = FishRackView.Instance;
            Assert.IsNotNull(fr, "the rack view runs the chimney");
            yield return Until(() => fr.HideWhy == "the smokehouse", 3f, "the rack view sees the smokehouse");
            Debug.Log($"[878 chimney] before: smoking {fr.ChimneySmoking} fishOnRack {sim.FishOnRack}");
            string r = CampCheats.SmokeTanUse("Feed the smoke now");
            Debug.Log("[878 chimney] feed: " + (r ?? "started"));
            yield return Until(() => SceneOf(CampUse.SmokeFeed) != null, 5f, "the feed's scene");
            var s = SceneOf(CampUse.SmokeFeed);
            int puffs0 = fr.SmokePuffs;
            yield return Until(() => fr.ChimneySmoking, 2f, "the chimney smokes while the feed plays");
            yield return Until(() => fr.SmokePuffs >= puffs0 + 2 || SceneOf(CampUse.SmokeFeed) != s, 5f, "puffs rise");
            Assert.GreaterOrEqual(fr.SmokePuffs, puffs0 + 2, $"puffs went up from the chimney during the feed (fish on rack {sim.FishOnRack})");
            AssertNoErrors("878 chimney");
            CloseSlice();
        }
    }
}
