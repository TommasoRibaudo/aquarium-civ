// B86 (docs/design/animation-specs.md B86, approved 2026-12-04): the house pieces people use, in the real box (PlayMode; one box per test:
// PROJ=... bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.HousePiecePlayTests||b86").
// - EachCheatPlays_SetA / _SetC: every "House pieces (B86)" cheat that has its piece in the box starts its scene, the scene plays out and its
//   people are free again; the cheats that lack their piece say so (no silent no-op).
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

        [TearDown]
        public void Restore() { CampLife.OnlyCheats = false; }

        IEnumerator Staged(BoxStage stage, HouseSet set)
        {
            yield return OpenBox(stage);
            CampLife.OnlyCheats = true;
            CampCheats.AllHomesToLook(0);
            foreach (var l in Sim.Settlement.Lots)
                if (!l.retired && (Encyclopedia.IsHome(l.kind) && l.lookMonth >= 0 || l.kind == LotKind.Tavern)) { if (Encyclopedia.IsHome(l.kind)) Sim.DebugSetHouseSet(l.id, set); else l.houseSet = set; }
            Box.Refresh();
            Debug.Log($"[B86] {Sim.DebugAddKids(2)} kids came");
            PeopleView.DebugSetHour(10f);
            yield return new WaitForSeconds(2f);
            Debug.Log("[B86] " + CampCheats.HouseStatus());
        }

        static readonly (CampUse use, string variant)[] Cheats =
        {
            (CampUse.TavernBench, null), (CampUse.TavernMugs, "clear"), (CampUse.TavernTrestle, null),
            (CampUse.PorchSweep, null), (CampUse.PorchLean, null), (CampUse.PorchShelter, null), (CampUse.PorchKids, null),
            (CampUse.BrewDay, null), (CampUse.BushJump, null),
            (CampUse.BarrelIn, null), (CampUse.BarrelOut, null), (CampUse.BarrelPerch, null), (CampUse.BarrelHide, null),
            (CampUse.WoodFetch, null), (CampUse.WoodStackHome, null), (CampUse.WoodSit, null), (CampUse.WoodClimb, null),
            (CampUse.HurdleMend, null), (CampUse.HurdlePanel, null), (CampUse.HurdleChat, null), (CampUse.HurdleClimb, null),
            (CampUse.GalleryAir, null), (CampUse.GalleryLean, "friend"), (CampUse.GalleryKids, null),
        };

        IEnumerator EachCheat(HashSet<CampUse> mustPlay)
        {
            var camp = Pv.Camp;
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
                foreach (int k in keys) if (camp.UseOf(k) == use.ToString()) fails.Add($"{use}: person {k} still held");
                played.Add(use.ToString());
            }
            Debug.Log("[B86] played: " + string.Join(", ", played));
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_SetA()
        {
            yield return Staged(BoxStage.Village, HouseSet.A);
            yield return EachCheat(new HashSet<CampUse> { CampUse.TavernBench, CampUse.TavernMugs, CampUse.TavernTrestle, CampUse.BrewDay, CampUse.BushJump,
                CampUse.BarrelIn, CampUse.BarrelOut, CampUse.BarrelPerch, CampUse.WoodFetch });
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_SetC()
        {
            yield return Staged(BoxStage.Village, HouseSet.C);
            yield return EachCheat(new HashSet<CampUse> { CampUse.TavernBench, CampUse.PorchSweep, CampUse.PorchLean, CampUse.PorchShelter, CampUse.BrewDay,
                CampUse.WoodFetch, CampUse.WoodSit });
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator EachCheatPlays_TownInn()
        {
            yield return Staged(BoxStage.Town, HouseSet.C);
            yield return EachCheat(new HashSet<CampUse> { CampUse.GalleryAir, CampUse.GalleryLean, CampUse.GalleryKids });
            CloseSlice();
        }
    }
}
