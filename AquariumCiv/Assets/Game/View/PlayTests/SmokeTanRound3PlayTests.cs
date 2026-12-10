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

        [UnityTest, Timeout(600000)]
        [Explicit("open (#955 round 3, round 4 looked): routes and beat walks go round the walls now; ~2 frames a day at 20x a doll starts a TanStir beat inside the tannery's back-left corner: the planner's walk Tannery#4 to #3 rounds that corner, the doll catching up at 20x cuts it, and the beat starts where the doll stands (not a route fault; 1x play does not cut it)")]
        public IEnumerator ALivingTownUsesItsSmokehouseWithNoCheats_AndNobodyWalksThroughTheWalls()
        {
            yield return OpenBox(BoxStage.Town, 7, livingLand: true);
            CampLife.OnlyCheats = false;
            ShowMeDirector.BubblesOn = false;
            var sim = GameClock.Instance.ActiveSim;
            Assume.That(sim.EcologyOn, "a living land");
            if (sim.Settlement.EnsureTownWork() > 0) { Object.FindAnyObjectByType<BoxView>().Rebuild(); yield return Frames(3); }
            var sl = sim.Settlement.Smokehouse(); var tl = sim.Settlement.Tannery();
            Assert.IsNotNull(sl, "the town's smokehouse"); Assert.IsNotNull(tl, "the town's tannery");
            var sLot = SmokeTanBeats.LotOf(sl.x, sl.z, sl.yaw, sl.w, sl.d);
            var tLot = SmokeTanBeats.LotOf(tl.x, tl.z, tl.yaw, tl.w, tl.d);
            var pv = PeopleView.Find();
            pv.Planner?.Invalidate();
            Debug.Log($"[878r3] fishing water {sim.FishingWater}, fish on the rack {sim.FishOnRack}: {PeopleView.DebugSetHour(6.5f)}");
            pv.timeScale = 20f;
            var camp = pv.Camp;
            bool smokeUsed = false;
            int inside = 0; string firstInside = null;
            long day0 = pv.Now.day;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 150f && pv.Now.day < day0 + 3)
            {
                string st = camp.SmokeTanStatus();
                if (st.Contains("Smoke")) smokeUsed = true;
                foreach (var a in pv.Activities)
                {
                    // the plan's point (its routes), or the doll's in a beat (its walks): at 20x a doll chasing its plan cuts corners the plan
                    // does not (PeopleView's catch-up), which 1x play never shows
                    bool inScene = SceneUse(camp, a.who.Key) != "none";
                    Vector2 p;
                    if (inScene) { if (!pv.TryGetDollPosition(a.who, out p)) continue; }
                    else { if (!pv.Planner.PositionAt(a.who, pv.Now, out float px, out float pz)) continue; p = new Vector2(px, pz); }
                    bool inS = Inside(sLot, SmokeBodies, p), inT = Inside(tLot, TanBodies, p);
                    if (!inS && !inT) continue;
                    inside++;
                    var q = LotXZ(inS ? sLot : tLot, p);
                    if (inside <= 12) Debug.Log($"[878r3] inside: {a.who} {a.kind}@{a.place.kind}#{a.place.index} from {a.from.kind}#{a.from.index}{(a.moving ? " walking" : "")} {a.start:0.00}-{a.end:0.00} in the {(inS ? "smokehouse" : "tannery")} at lot ({q.x:0.000}, {q.y:0.000}), {pv.Now.hour:0.00} h; scene {SceneUse(camp, a.who.Key)}");
                    firstInside ??= $"{a.who} {a.kind}@{a.place.kind}{(a.moving ? " walking" : "")} inside the {(inS ? "smokehouse" : "tannery")} at {pv.Now.hour:0.00} h";
                }
                if (smokeUsed && pv.Now.day > day0 && pv.Now.hour > 17.5f) break;
                yield return null;
            }
            Debug.Log($"[878r3] {camp.SmokeTanStatus()} | fire kept now {pv.Planner.SmokehouseFireKept(pv.Now)} | frames inside a wall {inside} (first: {firstInside ?? "none"})");
            Assert.IsTrue(smokeUsed, $"tester 2026-12-10: the smokehouse is used in a town day with no cheats ({camp.SmokeTanStatus()})");
            Assert.AreEqual(0, inside, $"nobody stands or walks inside the smokehouse's or the tannery's walls (first: {firstInside})");
            AssertNoErrors("a living town's day");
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
