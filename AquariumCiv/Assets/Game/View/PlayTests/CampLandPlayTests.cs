// #692 part 3 (B33-B36): grass, saplings, rocks, fallen branches in the real box.
// - CampLandUses (category CampLand, ~3 min): the debug panel's land cheats in one lived-in camp: each starts and its scene ends with no
//   console error (#989: a cheat test checks only that its cheat plays; what a use leaves on the land, a wet patch, a ring of stones, five
//   pebbles, is logged).
using System;
using System.Collections;
using System.Linq;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("CampLand")]
    public class CampLandUses : PlayTestBase
    {
        IEnumerator Play(PeopleView pv, CampUse use, Func<string> cheat, Func<bool> left, string what)
        {
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = cheat();
            Debug.Log($"[692p3 uses] {use}: {r}");
            int after = pv.Camp.Started.TryGetValue(use, out int m) ? m : 0;
            Assert.Greater(after, before, $"{use} started ({r})");
            var s = pv.Camp.Scenes.LastOrDefault(x => x.use == use);
            float len = s != null ? s.Length : 10f;
            float t0 = Time.time; bool done = false;
            while (Time.time - t0 < len + 15f && (s == null ? Time.time - t0 < len + 1f : pv.Camp.Scenes.Contains(s))) { yield return null; done |= left != null && left(); }
            Debug.Log($"[692p3 uses] {use} after {Time.time - t0:0.0} s{(left != null ? $", {what}: {done}" : "")}: {pv.Camp.LandMarks()}");
            Assert.IsFalse(s != null && pv.Camp.Scenes.Contains(s), $"{use}: the scene never ended ({len:0} s long)");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EachUseStartsAndLeavesItsMark()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[692p3 uses] " + CampCheats.StageCamp(10f, 3));
            yield return new WaitForSeconds(2f);
            Debug.Log("[692p3 uses] " + CampCheats.LandReady());
            yield return new WaitForSeconds(3f);
            Debug.Log("[692p3 uses] " + CampCheats.LandReady());
            var pv = PeopleView.Find();
            Debug.Log($"[692p3 uses] {pv.Camp.Rocks.Count} boulders at the camp's edge");
            yield return Play(pv, CampUse.SitRock, CampCheats.SitRock, null, "");
            yield return Play(pv, CampUse.StackPebbles, CampCheats.StackPebbles, () => pv.Camp.PebblesNow == LandGeo.Pebbles, "five pebbles stacked");
            yield return Play(pv, CampUse.GrassRoll, CampCheats.GrassRoll, () => pv.Camp.WornNow > 0, "grass bits in the hair");
            yield return Play(pv, CampUse.WaterSapling, CampCheats.WaterSapling, () => pv.Camp.WetNow > 0, "a wet patch under the sapling");
            yield return Play(pv, CampUse.RingSapling, CampCheats.RingSapling, () => pv.Camp.RingStonesNow >= 4, "a ring of stones");
            yield return Play(pv, CampUse.PlantTwig, CampCheats.PlantTwig, () => pv.Camp.TwigsNow > 0, "a twig planted");
            yield return Play(pv, CampUse.StickHorse, CampCheats.StickHorse, () => pv.Camp.HorsesNow > 0, "the horse leaning");
            yield return Play(pv, CampUse.StickFight, CampCheats.StickFight, null, "");
            yield return Play(pv, CampUse.GrassWhistle, CampCheats.GrassWhistle, null, "");
            yield return Play(pv, CampUse.PickFlowers, CampCheats.PickFlowers, null, "");
            yield return Play(pv, CampUse.LieBack, CampCheats.LieBack, null, "");
            CloseSlice();
            AssertNoErrors("the land cheats");
        }
    }
}
