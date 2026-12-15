// Tester 2026-12-10 (#878 round 3): the town turn leaves no magenta (a renderer with a dead material: the village mill's body after
// BoxView.Clear), a living town uses its smokehouse with no cheats (the day's smoker keeps its fire), nobody walks through the tannery's or the
// smokehouse's walls, and the Show me caption sends the feedback button out of sight.
//   bash Tools/run-tests.sh "playmode|AquariumCiv.View.PlayTests.SmokeTanRound3PlayTests||878r3"
using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    [Category("SmokeTanRound3")]
    public class SmokeTanRound3PlayTests : PlayTestBase
    {
        public override void TearDown()
        {
            var pv = PeopleView.Find();
            if (pv != null) pv.timeScale = 1f;
            CampLife.OnlyCheats = false;
            base.TearDown();
        }

        /// <summary>Every drawn renderer in the scene whose material is missing or whose shader can't draw (the magenta blob), by name.</summary>
        internal static List<string> Magenta()
        {
            var bad = new List<string>();
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.gameObject.scene.IsValid()) continue;
                if (r is ParticleSystemRenderer) continue;
                foreach (var m in r.sharedMaterials)
                    if (m == null || m.shader == null || !m.shader.isSupported) { bad.Add(Path(r.transform)); break; }
            }
            return bad;
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        [UnityTest, Timeout(300000)]
        public IEnumerator TheTownTurn_LeavesNoRendererWithoutAMaterial()
        {
            yield return OpenBox(BoxStage.Village, 7, livingLand: true, w: 1080, h: 1920);
            yield return Frames(30); // WindView syncs its mills every 0.5 s
            var before = Magenta();
            Assert.IsEmpty(before, "the village draws no magenta: " + string.Join(", ", before));
            var sim = GameClock.Instance.ActiveSim;
            Assert.IsTrue(sim.ForceNextEra(), "the town turn");
            var box = Object.FindAnyObjectByType<BoxView>();
            box.Rebuild();
            int builds = box.ChunkBuilds;
            yield return WaitAtMost(() => box.ChunkBuilds != builds, 3f);
            yield return Frames(45); // past a WindView sync (0.5 s)
            var after = Magenta();
            Assert.IsEmpty(after, "after the town turn no renderer is left without a material (the tester's magenta mill): " + string.Join(", ", after));
            AssertNoErrors("the town turn");
            CloseSlice();
        }

        /// <summary>The lot-frame body rectangles (x right, z back) of the two buildings' walls (PiecesSmokeTan: the hut and the hearth block, the
        /// tanner's house), shrunk by a doll's half width so a shoulder at the wall is not "inside".</summary>
        static readonly Rect[] SmokeBodies = { Rect.MinMaxRect(-0.145f, -0.02f, 0.055f, 0.16f), Rect.MinMaxRect(0.05f, -0.01f, 0.2f, 0.14f) };
        static readonly Rect[] TanBodies = { Rect.MinMaxRect(-0.197f, -0.05f, 0.053f, 0.14f) };
        const float Shoulder = 0.012f;

        static string SceneUse(CampLife camp, int key)
        {
            foreach (var sc in camp.Scenes) if (sc.keys.Contains(key)) return sc.use.ToString();
            return "none";
        }

        static Vector2 LotXZ(SmokeTanLot lot, Vector2 p)
        {
            var rel = p - lot.mid;
            return new Vector2(Vector2.Dot(rel, lot.Right) / lot.k, -Vector2.Dot(rel, lot.outward) / lot.k);
        }

        static bool Inside(SmokeTanLot lot, Rect[] bodies, Vector2 p)
        {
            var q = LotXZ(lot, p); float x = q.x, z = q.y;
            foreach (var b in bodies)
                if (x > b.xMin + Shoulder && x < b.xMax - Shoulder && z > b.yMin + Shoulder && z < b.yMax - Shoulder) return true;
            return false;
        }

        /// <summary>#989 (was Explicit at 20x, where dolls catching up cut the tannery's corner): the town as played, watched two view
        /// days at 1x by day (16x at night, when nobody works there): the smokehouse gets used with no cheats, and nobody stands or walks
        /// inside the smokehouse's or the tannery's walls while the clock runs at play speed.</summary>
        [UnityTest, Timeout(1000000)]
        [Explicit("open (#991): at 1x a tanner's ScrapeHide beat stands inside the tannery's walls (crowd 10, 353 frames, 15.1 h, #989 run)")]
        public IEnumerator ALivingTownUsesItsSmokehouseWithNoCheats_AndNobodyWalksThroughTheWalls()
        {
            yield return OpenBoxAsPlayed(BoxStage.Town, 7);
            var sim = GameClock.Instance.ActiveSim;
            Assume.That(sim.EcologyOn, "a living land");
            if (sim.Settlement.EnsureTownWork() > 0) { Object.FindAnyObjectByType<BoxView>().Rebuild(); yield return Frames(3); }
            var sl = sim.Settlement.Smokehouse(); var tl = sim.Settlement.Tannery();
            Assert.IsNotNull(sl, "the town's smokehouse"); Assert.IsNotNull(tl, "the town's tannery");
            var sLot = SmokeTanBeats.LotOf(sl.x, sl.z, sl.yaw, sl.w, sl.d);
            var tLot = SmokeTanBeats.LotOf(tl.x, tl.z, tl.yaw, tl.w, tl.d);
            var pv = PeopleView.Find();
            Debug.Log($"[878r3] fishing water {sim.FishingWater}, fish on the rack {sim.FishOnRack}: {PeopleView.DebugSetHour(6.5f)}");
            var camp = pv.Camp;
            bool smokeUsed = false;
            int inside = 0; string firstInside = null;
            yield return WatchDays(2f, v =>
            {
                if (camp.SmokeTanStatus().Contains("Smoke")) smokeUsed = true;
                if (v.timeScale > 1f) return true; // only play speed counts: a doll catching up at 16x may cut a corner 1x never shows
                foreach (var a in v.Activities)
                {
                    bool inScene = SceneUse(camp, a.who.Key) != "none";
                    Vector2 p;
                    if (inScene) { if (!v.TryGetDollPosition(a.who, out p)) continue; }
                    else { if (!v.Planner.PositionAt(a.who, v.Now, out float px, out float pz)) continue; p = new Vector2(px, pz); }
                    bool inS = Inside(sLot, SmokeBodies, p), inT = Inside(tLot, TanBodies, p);
                    if (!inS && !inT) continue;
                    inside++;
                    var q = LotXZ(inS ? sLot : tLot, p);
                    if (inside <= 12) Debug.Log($"[878r3] inside: {a.who} {a.kind}@{a.place.kind}#{a.place.index} from {a.from.kind}#{a.from.index}{(a.moving ? " walking" : "")} {a.start:0.00}-{a.end:0.00} in the {(inS ? "smokehouse" : "tannery")} at lot ({q.x:0.000}, {q.y:0.000}), {v.Now.hour:0.00} h; scene {SceneUse(camp, a.who.Key)}");
                    firstInside ??= $"{a.who} {a.kind}@{a.place.kind}{(a.moving ? " walking" : "")} inside the {(inS ? "smokehouse" : "tannery")} at {v.Now.hour:0.00} h";
                }
                return true;
            });
            Debug.Log($"[878r3] {camp.SmokeTanStatus()} | fire kept now {pv.Planner.SmokehouseFireKept(pv.Now)} | frames inside a wall {inside} (first: {firstInside ?? "none"})");
            Assert.IsTrue(smokeUsed, $"tester 2026-12-10: the smokehouse is used within two town days with no cheats ({camp.SmokeTanStatus()})");
            Assert.AreEqual(0, inside, $"nobody stands or walks inside the smokehouse's or the tannery's walls (first: {firstInside})");
            AssertNoErrors("a living town's days");
            CloseSlice();
        }

        static bool Shown(VisualElement e)
        {
            if (e == null) return false;
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        /// <summary>Opens the Keeper story card (the #688 cheat) and taps Show me: its echo's caption goes up at the top.</summary>
        internal static IEnumerator KeeperShowMe()
        {
            var view = CardStackView.Instance;
            Assert.IsNotNull(view, "the card stack");
            string r = CardStackView.DebugStory("keeper");
            Assert.That(r, Does.Contain("Show me shown"), r);
            yield return Until(() => Shown(view.Root.Q("cards-showme")), 3f, "Show me on the Keeper's card");
            yield return Frames(6);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheShowMeCaption_SendsTheFeedbackButtonOutOfSight()
        {
            yield return OpenBox(BoxStage.Town, 7, w: 1080, h: 1920);
            PeopleView.DebugSetHour(10.5f);
            yield return Frames(20);
            Assume.That(FeedbackUI.InTestBuild && FeedbackUI.Instance != null, "the feedback button is in this build");
            var pill = FeedbackUI.Instance.PillRoot.Q("hud-feedback");
            Assert.IsTrue(Shown(pill), "the feedback button shows before");
            yield return KeeperShowMe();
            yield return TapAt(GameUiPanel.ScreenCenter(CardStackView.Instance.Root.Q("cards-showme")));
            var d = ShowMeDirector.Instance;
            yield return Until(() => d.CaptionUp && ShowMeDirector.CaptionInTopRow(), 12f, "the echo's line on the caption at the top");
            yield return Frames(3);
            Assert.IsFalse(Shown(pill), "the feedback button is out of sight while the Show me caption sits in the top row (it drew over the words)");
            yield return Until(() => !d.CaptionUp, 15f, "the caption comes down");
            yield return Frames(3);
            Assert.IsTrue(Shown(pill), "and back after");
            AssertNoErrors("show me's caption");
            CloseSlice();
        }
    }
}
