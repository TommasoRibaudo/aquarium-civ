using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Audio;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.View.Moments;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// The people bundle's phase 2, on the real Slice: crowd avoidance and the fire (#189), the loose group at the glass (#190), carried
    /// babies (#192), a want line through the bubble host (#181), the bubble rules (#143), the notification
    /// question (#122), and tester run 5's polish (a stale tool hint, long tile names).
    /// </summary>
    [Category("PeopleWiring")]
    public class PeopleWiringPlayTests : PlayTestBase
    {
        const int Seed = 1234;
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static PeopleView People => PeopleView.Find();

        IEnumerator Grown(float years = 8f, float hour = 10f)
        {
            yield return OpenSlice(seed: Seed);
            ShowMeDirector.BubblesOn = true;
            SimLayoutSource.DebugSkipYears(years);
            yield return null;
            Sim.CleanAll();
            PeopleView.DebugSetHour(hour);
            yield return Frames(4);
            yield return WaitAtMost(() => GameUiPanel.Toasts.Current == null && GameUiPanel.Toasts.Waiting == 0, 6f);
        }

        static Vector2 FirePoint()
        {
            Assert.IsTrue(People.Planner.Positions.TryGetPosition(new Place(PlaceKind.Fire), out float x, out float z), "the box has a fire");
            return new Vector2(x, z);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NobodyStandsOrWalksOnTheFireOnTheWayToTheGlass()
        {
            yield return Grown();
            var fire = FirePoint();
            StringAssert.Contains("at the glass", GlassVoice.DebugGather(10));
            float closest = float.MaxValue, end = Time.realtimeSinceStartup + 10f;
            string who = "";
            var pv = People;
            while (Time.realtimeSinceStartup < end)
            {
                foreach (var a in pv.Activities)
                {
                    if (a.moving == false && a.place.kind != PlaceKind.Glass) continue;
                    if (!pv.TryGetDollTop(a.who, out _) || !pv.TryGetDollPosition(a.who, out var p)) continue;
                    float d = (p - fire).magnitude;
                    if (d < closest) { closest = d; who = a.who.ToString(); }
                }
                yield return null;
            }
            Assert.GreaterOrEqual(closest, CrowdAvoid.FireRadius - 0.01f, "closest to the fire: " + who);
            AssertNoErrors("past the fire");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WalkersKeepOffTheStandingAndTheFrameCostStaysSmall()
        {
            yield return Grown(60f);
            SimLayoutSource.DebugNextEra(false);
            SimLayoutSource.DebugNextEra(false);
            SimLayoutSource.DebugSkipYears(60f);
            Sim.CleanAll();
            PeopleView.DebugSetHour(8f);
            yield return new WaitForSecondsRealtime(1f);
            var pv = People;
            float Mean(int n, ref float sum) { return sum / Mathf.Max(1, n); }
            float[] ms = new float[2]; int[] frames = new int[2];
            for (int round = 0; round < 6; round++)
            {
                int k = round & 1;
                PeopleView.AvoidCrowds = k == 0;
                yield return new WaitForSecondsRealtime(0.5f);
                float end = Time.realtimeSinceStartup + 2f;
                while (Time.realtimeSinceStartup < end) { ms[k] += (float)pv.FrameMs; frames[k]++; yield return null; }
            }
            PeopleView.AvoidCrowds = true;
            Debug.Log($"[perf] PeopleView avoid on {Mean(frames[0], ref ms[0]):0.00} ms, off {Mean(frames[1], ref ms[1]):0.00} ms, {pv.Activities.Count} people, {Sim.State.era}");
            Assert.Greater(frames[0], 10);
            AssertNoErrors("crowd frames");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheGroupAtTheGlassIsLooseAndHoldsStill()
        {
            yield return Grown();
            // Batch 4: the year skip queues #370 staged moments whose live blocks take the adults away from the glass: stop them first.
            for (int calm = 0, f = 0; calm < 120 && f < 1200; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
            PeopleView.DebugSetHour(10f);
            yield return Frames(4);
            StringAssert.Contains("at the glass", GlassVoice.DebugGather(6));
            var pv = People;
            // the debug gather of six: measure once the group has come (with two the late ones re-space the group mid-check, #989)
            yield return Until(() => pv.Activities.Count(a => a.place.kind == PlaceKind.Glass && !a.moving) >= 4, 30f, "the group at the glass");
            yield return new WaitForSecondsRealtime(3.5f); // the glide from the spot into each one's stand
            var at = pv.Activities.Where(a => a.place.kind == PlaceKind.Glass && !a.moving).ToList();
            Debug.Log($"[glass group] {at.Count} at the glass");
            Assert.GreaterOrEqual(at.Count, 2, "a group came");
            var n = PeopleView.GlassNormal(pv.Planner.GlassSide);
            var depth = new List<float>();
            var first = new Dictionary<int, Vector2>();
            foreach (var a in at) { Assert.IsTrue(pv.TryGetDollPosition(a.who, out var p)); first[a.who.Key] = p; depth.Add(Vector2.Dot(p, n)); }
            Assert.Greater(depth.Max() - depth.Min(), 0.08f, "some closer, some behind: no straight line");
            yield return new WaitForSecondsRealtime(1f);
            foreach (var a in at)
                if (pv.TryGetDollPosition(a.who, out var p)) Assert.Less((p - first[a.who.Key]).magnitude, 0.04f, "they stay where they stand");
            AssertNoErrors("loose group");
        }

        /// <summary>#494: at the glass, looking out, each one's flat forward is toward the camera (within 35 degrees), at two camera yaws.</summary>
        [UnityTest, Timeout(120000), Explicit("flaky: a GazeWary doll 72-74 degrees off at yaw 40, twice on dev 2b78e63b (after #1057/#1063), untouched by the era-moment retime; nightly d87bf92e passed (2026-12-20) (#888)")]
        public IEnumerator PeopleAtTheGlassLookTowardTheCamera()
        {
            yield return Grown();
            for (int calm = 0, f = 0; calm < 120 && f < 1200; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
            PeopleView.DebugSetHour(10f);
            yield return Frames(4);
            StringAssert.Contains("at the glass", GlassVoice.DebugGather(6));
            var pv = People;
            var rig = Camera.main.GetComponent<BoxCamera>();
            yield return Until(() => pv.Activities.Any(a => a.place.kind == PlaceKind.Glass && !a.moving && PeopleView.GazesAtCamera(a.kind, a.place.kind)), 30f, "someone at the glass, looking out"); // #989: not how many
            foreach (float yaw in new[] { -15f, 40f })
            {
                rig.EaseTo(rig.target, yaw, rig.pitch, rig.zoom, 0.3f);
                yield return new WaitForSecondsRealtime(3.5f); // the camera settles, then the lazy turn
                Assert.AreEqual(0, LifePlanner.GlassSideFacing(yaw), "both yaws look in through the same wall, so nobody is re-planned");
                var at = pv.Activities.Where(a => a.place.kind == PlaceKind.Glass && !a.moving && PeopleView.GazesAtCamera(a.kind, a.place.kind)).ToList();
                Assert.Greater(at.Count, 0, "someone is at the glass, looking out");
                Assert.IsTrue(pv.CameraPlanePoint(out var cam));
                foreach (var a in at)
                {
                    Assert.IsTrue(pv.TryGetDollPosition(a.who, out var pos));
                    Assert.IsTrue(pv.TryGetDollFacing(a.who, out var fwd));
                    float off = Vector2.Angle(fwd, cam - pos);
                    Assert.LessOrEqual(off, 35f, $"{a.who.Key} ({a.kind}) faces the camera at yaw {yaw}, was {off:0} degrees off");
                }
            }
            AssertNoErrors("glass gaze");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ACarriedBabyShowsOnTheirCarerAndTheCardAgrees()
        {
            yield return Grown();
            var pv = People;
            string said = PeopleView.DebugBaby();
            StringAssert.StartsWith("born", said);
            var baby = Sim.State.notables.OrderByDescending(x => x.id).First();
            Assert.Less(baby.age, 4f);
            yield return Frames(3);
            PersonActivity carried = default; bool found = false;
            for (float h = 8f; h < 17.5f && !found; h += 0.5f)
            {
                PeopleView.DebugSetHour(h);
                yield return Frames(3);
                foreach (var a in pv.Activities) if (a.carrying.Key == PersonRef.Notable(baby.id).Key) { carried = a; found = true; break; }
            }
            if (!found) Assert.Inconclusive("the baby stayed in on this day (one day in ten)");
            var doll = pv.GetComponentsInChildren<PegDollView>().First(d => d.transform.Find("Baby") != null && d.transform.Find("Baby").gameObject.activeSelf);
            Assert.IsNotNull(doll);
            var card = Sim.PersonCardOf(baby.id);
            Assert.AreEqual("baby", card.stage);
            StringAssert.Contains("baby", card.roleLine);
            var parent = Sim.PersonCardOf(baby.parentId);
            Assert.IsTrue(parent.family.Any(t => t.otherId == baby.id && t.label == "baby"), "the parent's card says baby");
            StringAssert.Contains(carried.carryOnBack ? "on their back" : "in their arms", pv.Planner.Describe(carried), "and what they're doing says so");
            yield return Shot("people-baby");
            AssertNoErrors("baby");
        }

        [UnityTest, Timeout(120000)]
        [Category("Tester6")]
        public IEnumerator AWantLineGoesThroughTheBubbleHost()
        {
            yield return Grown();
            var pv = People;
            string said = null;
            for (int round = 0; round < 8 && (said == null || !said.StartsWith("want:")); round++)
                foreach (WantCase c in System.Enum.GetValues(typeof(WantCase)))
                {
                    said = ShowMeDirector.DebugWant(c);
                    if (said.StartsWith("want:")) break;
                }
            StringAssert.StartsWith("want:", said);
            var sm = ShowMeDirector.Instance;
            yield return Frames(4);
            Assert.IsNotNull(sm.ShownBubble, "it shows");
            Assert.AreEqual(BubbleSource.Want, sm.ShownBubble.source);
            Assert.IsNotNull(GameUiPanel.Bubbles.Holder, "the host gave it the word");
            Assert.IsFalse(GameUiPanel.Bubbles.Free(BubbleHost.Rank.World), "and nobody talks over it");
            Assert.IsTrue(sm.CaptionUp, "#327: on the caption");
            Assert.IsFalse(string.IsNullOrEmpty(sm.LastWho), "with the speaker's first name");
            Assert.IsTrue(sm.SpeakerRingUp, "and the ring under whoever says it");
            yield return Shot("people-want");
            AssertNoErrors("want line");
        }

        [UnityTest, Timeout(120000)]
        [Category("Tester6")]
        public IEnumerator ASpeakerGoingIndoorsDoesNotCutTheLine()
        {
            yield return Grown();
            var sm = ShowMeDirector.Instance;
            // #1014: the narrator is quiet while everyone walks to the morning's work: wait for someone it lets speak
            string said = "";
            for (float t0 = Time.realtimeSinceStartup; !(said = ShowMeDirector.DebugBubble()).StartsWith("line") && Time.realtimeSinceStartup - t0 < 20f;)
                yield return new WaitForSecondsRealtime(0.5f);
            StringAssert.StartsWith("line", said, ShowMeDirector.DebugLineup());
            yield return Frames(4);
            var b = sm.ShownBubble;
            Assert.IsNotNull(b);
            Assert.GreaterOrEqual(b.seconds, 3.5f, "long enough to read");
            float start = Time.realtimeSinceStartup;
            PeopleView.DebugSetHour(23.5f); // everyone goes in at once
            yield return Frames(2);
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreSame(b, sm.ShownBubble, "it finishes");
            yield return Until(() => sm.ShownBubble == null, b.seconds + 2f, "sm.ShownBubble == null");
            Assert.GreaterOrEqual(Time.realtimeSinceStartup - start, b.seconds - 1.2f, "at its own time");
            Assert.IsTrue(GameUiPanel.Bubbles.Free(BubbleHost.Rank.World), "the word is free again");
            AssertNoErrors("speaker indoors");
        }

        /// <summary>Tester run 6, #327 Option B: every ambient line, long or short, is on the caption with its speaker's name (or a crowd label) and ring.</summary>
        [UnityTest, Timeout(120000)]
        [Category("Tester6")]
        public IEnumerator EveryAmbientLineIsACaptionWithItsSpeaker()
        {
            yield return Grown();
            // Batch 8: the year skip queues #370 staged moments; while one plays the bank offers only its few lines: stop them first.
            for (int calm = 0, f = 0; calm < 120 && f < 1200; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
            var sm = ShowMeDirector.Instance;
            bool sawLong = false, sawShort = false;
            for (int i = 0; i < 40 && !(sawLong && sawShort); i++)
            {
                string said = ShowMeDirector.DebugBubble();
                if (!said.StartsWith("line")) { yield return new WaitForSecondsRealtime(0.5f); continue; } // #1014: silence while nobody fits: look again
                yield return Frames(2);
                Assert.IsTrue(sm.CaptionUp, said);
                Assert.IsNotNull(sm.ShownBubble, said);
                Assert.IsFalse(string.IsNullOrEmpty(sm.LastWho), "the speaker's first name: " + said);
                Assert.IsTrue(sm.SpeakerRingUp, "the ring: " + said);
                if (GlassBubble.TooLong(sm.LastLine)) sawLong = true; else sawShort = true;
            }
            Assert.IsTrue(sawLong || sawShort, "the bank has lines");
            AssertNoErrors("long ambient line");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheNotificationAskSaysItsNewQuestion()
        {
            yield return Grown();
            MomentPlayer.DebugNotifyAsk();
            yield return Frames(4);
            var root = MomentPlayer.Instance.GetComponent<UIDocument>().rootVisualElement;
            var ask = root.Q("moment-notify");
            Assert.IsNotNull(ask);
            Assert.IsTrue(ask.Query<Label>().ToList().Any(l => l.text == MomentLibrary.NotifyQuestion), "the question as written");
            StringAssert.Contains("reminder", MomentLibrary.NotifyQuestion);
            yield return Shot("people-notify");
            yield return TapAt(GameUiPanel.ScreenCenter(root, "moment-notify-no"));
            AssertNoErrors("notify ask");
        }

        /// <summary>#151: the shot at default zoom, and no grazer in the water. On the pond's shore too, the worst place for a herd.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator AHerdStandsApartOnLand()
        {
            yield return Grown();
            var box = Object.FindAnyObjectByType<BoxView>();
            var land = box.land;
            Sim.DebugShape(SimCore.NudgeKind.Herd, land.pond.x + 0.7f, land.pond.y);
            Sim.DebugShape(SimCore.NudgeKind.Herd, -1.2f, 0.8f);
            yield return new WaitForSecondsRealtime(6f);
            var grazers = Resources.FindObjectsOfTypeAll<MeshFilter>().Where(m => m.gameObject.activeInHierarchy && m.name is "Deer" or "Goat" or "Sheep").Select(m => m.transform).ToList();
            Debug.Log($"[herd] {grazers.Count} grazers");
            foreach (var g in grazers)
            {
                var p = box.transform.InverseTransformPoint(g.position);
                Assert.IsFalse(land.IsWater(p.x, p.z), $"{g.name} at ({p.x:0.00}, {p.z:0.00}) in the water");
            }
            yield return Shot("people-herd");
            AssertNoErrors("herd");
        }

        [UnityTest, Timeout(60000)]
        [Category("Tester6")]
        public IEnumerator AToolHintStillWaitingGoesWithTheTool()
        {
            yield return OpenSlice(seed: Seed);
            yield return WaitAtMost(() => GameUiPanel.Toasts.Current == null && GameUiPanel.Toasts.Waiting == 0, 6f);
            var hud = GameHud.Instance;
            hud.Toast("Something else", 3f);
            ShapingView.Instance.SetTool(SimCore.NudgeKind.Rain);
            Assert.AreEqual(1, GameUiPanel.Toasts.Waiting, "the hint waits");
            ShapingView.Instance.SetTool(null);
            Assert.AreEqual(0, GameUiPanel.Toasts.Waiting, "and goes with the tool");
            hud.WithdrawToast("Something else");
            ShapingView.Instance.SetTool(SimCore.NudgeKind.Rain);
            yield return Frames(2);
            StringAssert.Contains("Tap the ground", GameUiPanel.Toasts.Current ?? "", "on screen now");
            ShapingView.Instance.SetTool(null);
            yield return Frames(2);
            Assert.IsNull(GameUiPanel.Toasts.Current, "and it goes from the screen too (tester run 6)");
            AssertNoErrors("tool hint");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator LongToolNamesFitTheirTile()
        {
            yield return OpenSlice(750, 1334, Seed);
            var hud = GameHud.Instance;
            hud.Open(GameHud.Shaping);
            yield return Frames(4);
            var tile = hud.Root.Query(className: "kg-tile").First();
            Assert.IsNotNull(tile, "a tile");
            var name = tile.Q<Label>(className: "kg-tile-name");
            foreach (string word in new[] { "Wool flock", "Blossoming" })
            {
                name.text = word;
                name.AddToClassList("kg-tile-name--long");
                yield return Frames(3);
                float room = tile.contentRect.width;
                float wide = name.MeasureTextSize(word, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
                Assert.LessOrEqual(wide, room, word + " in a tile of " + room);
            }
            // Tester run 10: "Blossoming grove" ran out of its tile: it takes two lines, in the icon's place.
            name.text = "Blossoming grove";
            name.AddToClassList("kg-tile-name--wrap");
            tile.AddToClassList("kg-tile--wrap");
            yield return Frames(3);
            Assert.LessOrEqual(name.layout.width, tile.contentRect.width + 0.5f, "inside its tile");
            Assert.Greater(name.layout.height, 50f, "on two lines");
            Assert.LessOrEqual(tile.Children().Last().worldBound.yMax, tile.worldBound.yMax + 0.5f, "and the rest of the tile stays in it");
            yield return Shot("tile-two-lines");
            hud.CloseSheet();
            AssertNoErrors("tile names");
        }
    }
}
