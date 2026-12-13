// #986 (B93) look-first shots, 750×1334: the cooking stand alone from above (the table is in on a plain day), the long table carried out
// (the placement: the forecourt, the door lane, the green, the well) from above and at the camera's own angle, and a pot night at
// 18.95 h (the benches full, the embers glowing).
//   bash Tools/shot.sh SupperTableShots.Looks
// Files: Temp/agent/b93/<stage>-<what>.png (the shots folder under the project).
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: bash Tools/shot.sh SupperTableShots.Looks")]
    public class SupperTableShots : PlayTestBase
    {
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();
        static string Dir => Application.dataPath + "/../Temp/agent/b93/";

        public override void Setup() { base.Setup(); ShowMeDirector.BubblesOn = false; }
        public override void TearDown() { CampLife.OnlyCheats = false; base.TearDown(); }

        /// <summary>Pot-night eaters sitting at the long table now (arrived, not walking).</summary>
        static int SettledAtTable()
        {
            int n = 0;
            foreach (var a in PeopleView.Find().Activities)
                if (a.kind == ActivityKind.Eat && a.place.kind == PlaceKind.SupperTable && !a.moving && !a.enRoute) n++;
            return n;
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Looks()
        {
            foreach (var stage in new[] { BoxStage.Village, BoxStage.Town })
            {
                yield return OpenBox(stage, w: 750, h: 1334);
                var sim = GameClock.Instance.Sim;
                string tag = stage.ToString().ToLowerInvariant();
                if (!SupperTable.For(sim, out var t)) { Debug.Log($"[B93 shot] {tag}: no room for the table"); continue; }
                Debug.Log($"[B93 shot] {tag}: {CampCheats.SupperShowSpot()}");
                var cam = Camera.main.GetComponent<BoxCamera>();
                var pivot = Box.Root.TransformPoint(new Vector3(t.x, 0f, t.z));
                // the placement from above: the stand alone (the table is in on a plain day), then the table carried out, then the camera's angle
                PeopleView.DebugSetHour(11f);
                cam.DebugFlyIn(pivot, 0.45f, 28f, 85f);
                yield return WaitAtMost(() => !cam.IsFlying, 4f); yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(Dir + tag + "-above-in");
                Debug.Log($"[B93 shot] {tag}: {CampCheats.SupperCarryOut()}");
                var camp = PeopleView.Find().Camp;
                yield return Until(() => camp.SupperTableStandingNow && !System.Linq.Enumerable.Any(camp.Scenes, x => x.use == CampUse.ChurchTableOut), 90f, "the table carried out");
                cam.DebugFlyIn(pivot, 0.45f, 28f, 85f);
                yield return WaitAtMost(() => !cam.IsFlying, 4f); yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(Dir + tag + "-above-day");
                cam.DebugFlyIn(pivot, 0.3f, 28f, 40f);
                yield return WaitAtMost(() => !cam.IsFlying, 4f); yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(Dir + tag + "-day");
                // the pot night
                sim.DebugSupper(SupperPick.Pot);
                PeopleView.DebugSetHour(18.95f);
                PeopleView.Find().timeScale = 0.25f; // a slow clock at supper: at x1 it ran on to 20.30 h in the wait (all asleep); at x0.05 the walkers never arrived (arrival goes by the clock)
                yield return WaitAtMost(() => SettledAtTable() >= 3, 30f); // they walk in and sit
                cam.DebugFlyIn(pivot, 0.3f, 28f, 40f);
                yield return WaitAtMost(() => !cam.IsFlying, 4f); yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(Dir + tag + "-potnight");
                Debug.Log($"[B93 shot] {tag}: embers {PeopleView.Find().Camp.SupperEmbers:0.00}");
            }
            CloseSlice();
        }
    }
}
