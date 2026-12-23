using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1077: the tweezers and the spade show what they can take as soon as they are in hand, only that, and say so when there is
    /// nothing. The looks for the owner: <c>bash Tools/shot.sh ToolMarksPlayTests.Looks</c> (Temp/agent/marks-*.png).</summary>
    [Category("ToolMarks")]
    public class ToolMarksPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        [UnityTest, Timeout(300000)]
        public IEnumerator EachTool_MarksWhatItTakes_AndOnlyWhileInHand()
        {
            UseLivingLand(true);
            yield return OpenSlice(seed: 4242);
            PeopleView.DebugSetHour(10f);
            var hud = GameHud.Instance; var mv = ToolMarksView.Instance; var box = Object.FindAnyObjectByType<BoxView>();
            Assert.IsNotNull(mv, "the marks' view (its bootstrap)");
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z);
            Sim.DebugLandscapeArea(0f, 0f, 20f);
            Sim.Prune(1f);
            hud.SetHand(GameHud.KitTool.None);
            box.Refresh();
            var props = Object.FindAnyObjectByType<MessProps>();
            yield return Until(() => props.AllPieces.All(p => p.leaving), 10f, "the weeds are gone");
            Assert.AreEqual(0, mv.Marked, "no tool, no marks");

            hud.SetHand(GameHud.KitTool.Tweezers); yield return Frames(20);
            Assert.AreEqual(0, mv.Marked, "nothing to pull");
            Assert.AreEqual(GameHud.NoWeeds, hud.LastHandHint);
            hud.SetHand(GameHud.KitTool.Landscape); yield return Frames(20);
            Assert.AreEqual(0, mv.Marked, "nothing to lift");
            Assert.AreEqual(GameHud.NothingToLift, hud.LastHandHint);
            hud.SetHand(GameHud.KitTool.Mister); yield return Frames(3);
            Assert.AreNotEqual(GameHud.NothingToLift, GameUiPanel.Toasts.Current, "the spade's line goes with the spade");
            Assert.AreNotEqual(GameHud.NoWeeds, GameUiPanel.Toasts.Current, "and so did the tweezers'");
            hud.SetHand(GameHud.KitTool.None);

            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(LifeSpecies.Thicket), 0, "bushes to lift");
            Sim.State.overgrowth = 0.7f;
            box.Refresh();
            yield return Until(() => props.AllPieces.Any(p => !p.leaving), 10f, "weeds to pull");
            yield return Frames(20);

            hud.SetHand(GameHud.KitTool.Landscape); yield return Frames(20);
            Assert.AreEqual(GameHud.LandscapeHint, hud.LastHandHint);
            var can = Enumerable.Range(0, SiteMap.N).Where(c => Sim.EcoCanLandscape(c)).ToList();
            Assert.AreEqual(Mathf.Min(can.Count, ToolMarksView.Most), mv.Marked, "every bush and seedling, up to the limit");
            if (can.Count <= ToolMarksView.Most) foreach (int c in can) Assert.IsTrue(mv.MarkedAt(SiteMap.CXc(c), SiteMap.CZc(c)), "a mark on it");
            hud.SetHand(GameHud.KitTool.Tweezers); yield return Frames(20);
            Assert.AreEqual(GameHud.TweezersHint, hud.LastHandHint);
            var weeds = props.AllPieces.Where(p => !p.leaving && p.t != null).ToList();
            Assert.AreEqual(Mathf.Min(weeds.Count, ToolMarksView.Most), mv.Marked, "the weeds, not the bushes");
            int was = mv.Marked;
            Assert.IsTrue(CareView.Instance.PluckPiece(Sim, weeds[0]), "one weed pulled");
            yield return Frames(30);
            if (was < ToolMarksView.Most) Assert.Less(mv.Marked, was, "its mark goes with it");
            hud.SetHand(GameHud.KitTool.Mister); yield return Frames(5);
            Assert.AreEqual(0, mv.Marked, "another tool in hand: no marks");
            CloseSlice();
            AssertNoErrors("tool marks");
        }

        [UnityTest, Timeout(900000), Explicit("Shots for the owner's pick (#1077)")]
        public IEnumerator Looks()
        {
            foreach (var (stage, seed) in new[] { (BoxStage.Camp, 7), (BoxStage.Village, 7) })
            {
                yield return OpenBox(stage, seed, livingLand: true);
                DayLightDriver.DebugPauseClock(true);
                PeopleView.DebugSetHour(11f);
                Sim.State.overgrowth = 0.6f;
                var hud = GameHud.Instance; var box = Object.FindAnyObjectByType<BoxView>();
                var rig = Camera.main.GetComponent<BoxCamera>();
                foreach (bool snow in new[] { false, true })
                {
                    yield return Fb5SeasonShots.ToSeason(snow ? 3 : 1);
                    Sim.State.overgrowth = 0.6f;
                    box.Refresh();
                    yield return Until(() => Object.FindAnyObjectByType<MessProps>().AllPieces.Any(q => !q.leaving && q.t != null), 10f, "weeds to mark");
                    yield return new WaitForSecondsRealtime(1f);
                    foreach (var tool in new[] { GameHud.KitTool.Tweezers, GameHud.KitTool.Landscape })
                        foreach (var look in new[] { ToolMarksView.Look.Off, ToolMarksView.Look.Glow, ToolMarksView.Look.Rim, ToolMarksView.Look.Pip })
                        {
                            ToolMarksView.Style = look;
                            hud.SetHand(GameHud.KitTool.None); hud.SetHand(tool);
                            yield return new WaitForSecondsRealtime(0.7f);
                            Debug.Log($"[1077] {stage} snow {snow} {tool} {look}: {ToolMarksView.Instance.Marked} marked");
                            yield return Shot($"marks-{stage}-{(snow ? "snow" : "summer")}-{tool}-{look}");
                            var keep = (rig.target, rig.zoom);
                            var g = Sim.EcoGround; float cx = g.campX, cz = g.campZ, best = 99f;
                            if (tool == GameHud.KitTool.Landscape) { for (int c = 0; c < SiteMap.N; c++) if (Sim.EcoCanLandscape(c)) { float d = new Vector2(SiteMap.CXc(c) - g.campX, SiteMap.CZc(c) - g.campZ).magnitude; if (d < best) { best = d; cx = SiteMap.CXc(c); cz = SiteMap.CZc(c); } } }
                            else foreach (var q in Object.FindAnyObjectByType<MessProps>().AllPieces) if (!q.leaving && q.t != null) { var l = box.transform.InverseTransformPoint(q.t.position); float d = new Vector2(l.x - g.campX, l.z - g.campZ).magnitude; if (d < best) { best = d; cx = l.x; cz = l.z; } }
                            rig.target = box.transform.TransformPoint(box.land.OnGround(cx, cz)); rig.zoom = 0.4f; rig.Apply();
                            yield return new WaitForSecondsRealtime(0.6f);
                            yield return Shot($"marksnear-{stage}-{(snow ? "snow" : "summer")}-{tool}-{look}");
                            rig.target = keep.target; rig.zoom = keep.zoom; rig.Apply();
                        }
                }
                CloseSlice();
            }
            ToolMarksView.Style = ToolMarksView.Look.Glow;
        }
    }
}
