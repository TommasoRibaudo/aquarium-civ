// B86 (docs/design/animation-specs.md B86, approved 2026-12-04): the house pieces people use, in the real box (PlayMode; one box per test:
// PROJ=... bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.HousePiecePlayTests||b86").
// #989 (tests watch life): each test opens its box as played (natural life on, no CampLife.OnlyCheats) with the house set's pieces, and
// - lives a view day: every house-piece scene that ends frees its people (nobody stays held); which uses ran is logged, not asserted;
// - then the debug panel's "House pieces (B86)" cheats play as a smoke: each says what it did, and a cheat whose piece is in the box
//   starts its scene, which ends and frees its people. The trestle may refuse: no table on a path (B86.a.5).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("HousePiecesB86")]
    public class HousePiecePlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;
        static PeopleView Pv => PeopleView.Find();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        IEnumerator Staged(BoxStage stage, HouseSet set)
        {
            yield return OpenBoxAsPlayed(stage);
            Debug.Log("[B86] " + CampCheats.HouseSetAll(set == HouseSet.A ? 0 : 1, 0));
            Debug.Log($"[B86] {Sim.DebugAddKids(2)} kids came");
            PeopleView.DebugSetHour(8f);
            yield return Until(() => CampCheats.HouseStatus().Contains("pieces;") && !CampCheats.HouseStatus().StartsWith("B86: 0 "), 5f, "the house pieces are found");
            Debug.Log("[B86] " + CampCheats.HouseStatus());
        }

        static readonly (CampUse use, string variant)[] Cheats =
        {
            (CampUse.TavernBench, null), (CampUse.TavernMugs, "clear"), (CampUse.TavernTrestle, null),
            (CampUse.PorchSweep, null), (CampUse.PorchLean, null), (CampUse.PorchShelter, null), (CampUse.PorchKids, null),
            (CampUse.BrewDay, null), (CampUse.BushJump, null),
            (CampUse.BarrelIn, null), (CampUse.BarrelOut, null), (CampUse.BarrelPerch, null), (CampUse.BarrelHide, null),
            (CampUse.WoodFetch, null), (CampUse.WoodStackHome, null),
            (CampUse.HurdleMend, null), (CampUse.HurdlePanel, null), (CampUse.HurdleChat, null), (CampUse.HurdleClimb, null),
            (CampUse.GalleryAir, null), (CampUse.GalleryLean, "friend"), (CampUse.GalleryKids, null),
        };

        /// <summary>A person still held by <paramref name="use"/> though no scene of that use holds them any more.</summary>
        static bool Held(CampLife camp, int key, CampUse use) => camp.UseOf(key) == use.ToString() && !camp.Scenes.Any(s => s.use == use && s.keys.Contains(key));

        /// <summary>#989: a view day as played; every house-piece scene that ends frees its people. The uses that ran are logged.</summary>
        static IEnumerator WatchADay()
        {
            var camp = Pv.Camp;
            var uses = new HashSet<CampUse>(Cheats.Select(c => c.use));
            var live = new List<(CampScene sc, int[] keys)>(); var ended = new List<(CampUse use, int[] keys, int frame)>();
            var started = new Dictionary<CampUse, int>(); var held = new List<string>();
            int frame = 0;
            yield return WatchDays(1f, v =>
            {
                frame++;
                foreach (var sc in camp.Scenes)
                    if (uses.Contains(sc.use) && !live.Any(l => l.sc == sc)) { live.Add((sc, sc.keys.ToArray())); started[sc.use] = started.TryGetValue(sc.use, out int n) ? n + 1 : 1; }
                for (int i = live.Count - 1; i >= 0; i--)
                    if (!camp.Scenes.Contains(live[i].sc)) { ended.Add((live[i].sc.use, live[i].keys, frame)); live.RemoveAt(i); }
                for (int i = ended.Count - 1; i >= 0; i--)
                {
                    if (frame - ended[i].frame < 3) continue; // two frames to hand them back
                    foreach (int k in ended[i].keys) if (Held(camp, k, ended[i].use) && held.Count < 8) held.Add($"{ended[i].use}: person {k} still held at {v.Now}");
                    ended.RemoveAt(i);
                }
                return true;
            });
            Debug.Log("[B86] a day as played, house-piece uses started: " + (started.Count == 0 ? "none (logged)" : string.Join(", ", started.Select(kv => $"{kv.Key} x{kv.Value}"))));
            Assert.That(held, Is.Empty, "a house-piece scene ended and left its people held: " + string.Join(" | ", held));
        }

        IEnumerator EachCheat(HashSet<CampUse> mustPlay)
        {
            var camp = Pv.Camp;
            PeopleView.DebugSetHour(10f);
            yield return Frames(3);
            var played = new List<string>(); var fails = new List<string>();
            foreach (var (use, variant) in Cheats)
            {
                string r = CampCheats.HousePiece(use, variant);
                Debug.Log($"[B86] {use}/{variant}: {r}");
                Assert.IsFalse(string.IsNullOrEmpty(r), $"{use}: the cheat says what it did");
                var sc = camp.Scenes.LastOrDefault(s => s.use == use);
                if (sc == null) { if (mustPlay.Contains(use)) fails.Add($"{use}: did not start ({r})"); continue; }
                var keys = sc.keys.ToList();
                yield return Until(() => !camp.Scenes.Contains(sc), sc.Length + 15f, $"{use} ends");
                yield return null; yield return null;
                foreach (int k in keys) if (Held(camp, k, use)) fails.Add($"{use}: person {k} still held");
                played.Add(use.ToString());
            }
            Debug.Log("[B86] played: " + string.Join(", ", played));
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
            AssertNoErrors("house-piece cheats");
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_SetA()
        {
            yield return Staged(BoxStage.Village, HouseSet.A);
            yield return WatchADay();
            yield return EachCheat(new HashSet<CampUse> { CampUse.TavernBench, CampUse.TavernMugs, CampUse.BrewDay, CampUse.BushJump,
                CampUse.BarrelIn, CampUse.BarrelOut, CampUse.BarrelPerch, CampUse.WoodFetch });
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_SetC()
        {
            yield return Staged(BoxStage.Village, HouseSet.C);
            yield return WatchADay();
            yield return EachCheat(new HashSet<CampUse> { CampUse.TavernBench, CampUse.PorchSweep, CampUse.PorchLean, CampUse.PorchShelter, CampUse.BrewDay,
                CampUse.WoodFetch });
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_TownInn()
        {
            yield return Staged(BoxStage.Town, HouseSet.C);
            yield return WatchADay();
            yield return EachCheat(new HashSet<CampUse> { CampUse.GalleryAir, CampUse.GalleryLean, CampUse.GalleryKids });
            CloseSlice();
        }
    }
}
