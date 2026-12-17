// #692 part 4 (B37-B39, B15.d): the animal uses in the real box.
// - CampAnimalUses (category CampAnimals, ~4 min): the debug panel's animal cheats, one camp each (#989: split, a cheat test checks only that
//   its cheat plays): the use starts, its animal does its part (the frog rides in the hands, then hops in; the ducks come to the crumbs; the
//   kit is drawn; a doe looks up; the herd bolts), the scene ends, no console error.
using System;
using System.Collections;
using System.Linq;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("CampAnimals")]
    public class CampAnimalUses : PlayTestBase
    {
        internal static IEnumerator Stage(float hour, int kids)
        {
            Debug.Log("[692p4] " + CampCheats.StageCamp(hour, kids));
            yield return new WaitForSeconds(1f);
            Debug.Log("[692p4] " + CampCheats.PondReady());
            yield return new WaitForSeconds(3f);
            Debug.Log("[692p4] " + CampCheats.PondReady());
            yield return new WaitForSeconds(3f);
            PeopleView.DebugSetHour(hour);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Starts <paramref name="cheat"/> (a second press when the first only placed the animals).</summary>
        internal static IEnumerator Start(PeopleView pv, CampUse use, Func<string> cheat, Action<string> said)
        {
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = cheat();
            for (int i = 0; i < 8 && (pv.Camp.Started.TryGetValue(use, out int m) ? m : 0) == before; i++)
            {
                Debug.Log($"[692p4] {use}: {r} (again)");
                yield return new WaitForSeconds(2f);
                r = cheat();
            }
            Debug.Log($"[692p4] {use}: {r}");
            said(r);
        }

        IEnumerator Play(PeopleView pv, CampUse use, Func<string> cheat, Func<bool> did, string what)
        {
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = "";
            yield return Start(pv, use, cheat, x => r = x);
            int after = pv.Camp.Started.TryGetValue(use, out int m) ? m : 0;
            Assert.Greater(after, before, $"{use} started ({r})");
            var s = pv.Camp.Scenes.LastOrDefault(x => x.use == use);
            float len = s != null ? s.Length : 10f;
            float t0 = Time.time;
            bool done = false;
            // the whole scene (its kids are busy until it ends)
            while (Time.time - t0 < len + 15f && (s == null ? Time.time - t0 < len + 1f : pv.Camp.Scenes.Contains(s))) { yield return null; done |= did != null && did(); }
            Debug.Log($"[692p4] {use} after {Time.time - t0:0.0} s: {pv.Camp.AnimalMarks()}");
            if (did != null) Assert.IsTrue(done, $"{use}: {what} ({pv.Camp.AnimalMarks()})");
            Assert.IsFalse(s != null && pv.Camp.Scenes.Contains(s), $"{use}: the scene never ended ({len:0} s long)");
        }

        static readonly CampUse[] Uses = { CampUse.FrogCatch, CampUse.FeedDucks, CampUse.KitHold, CampUse.DeerWatch, CampUse.DeerCreep };

        [UnityTest, Timeout(300000)]
        public IEnumerator EachAnimalUseStartsAndItsAnimalPlaysAlong([ValueSource(nameof(Uses))] CampUse use)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            yield return Stage(10f, 3);
            var pv = PeopleView.Find();
            var pond = PondLife.Instance;
            Assert.IsNotNull(pond, "the pond's life");
            CampLife.ForceFrogMiss = false;
            switch (use)
            {
                case CampUse.FrogCatch:
                    int held = pv.Camp.FrogHeldFrames, hops = pond.FrogHops;
                    yield return Play(pv, use, CampCheats.FrogCatch, () => pv.Camp.FrogHeldFrames > held && pond.FrogHops > hops, "the frog rode in the hands, then hopped in");
                    break;
                case CampUse.FeedDucks:
                    int crumbs = pv.Camp.CrumbFrames;
                    yield return Play(pv, use, CampCheats.FeedDucks, () => pv.Camp.CrumbFrames > crumbs && pond.LuredDucks > 0, "crumbs flew and a duck came");
                    break;
                case CampUse.KitHold:
                    int kit = pv.Camp.KitFrames;
                    yield return Play(pv, use, CampCheats.KitHold, () => pv.Camp.KitFrames > kit, "the kit was drawn");
                    break;
                case CampUse.DeerWatch:
                    int looks = pv.Camp.DeerLooks;
                    yield return Play(pv, use, CampCheats.DeerWatch, () => pv.Camp.DeerLooks > looks, "a doe looked up at the watchers");
                    break;
                case CampUse.DeerCreep:
                    int bolts = pv.Camp.DeerBolts;
                    yield return Play(pv, use, CampCheats.DeerCreep, () => pv.Camp.DeerBolts > bolts, "the herd bolted");
                    break;
            }
            CloseSlice();
            AssertNoErrors(use + "'s cheat");
        }
    }
}
