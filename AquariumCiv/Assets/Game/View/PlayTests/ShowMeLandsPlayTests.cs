// #688 option A (owner 2026-12-09: Show me landed on nothing happening): Show me on a wedding card, at phone portrait, through the real
// button. The echo is staged before the flight, the camera lands where it plays and keeps the couple in frame while it plays, then the
// card comes back by itself. The shot method is for the eye:
//   bash Tools/shot.sh ShowMeLandsPlayTests.Shots
// Files: Temp/agent/688/*.png (the wedding as it lands, a second into the echo, and a storm card with no Show me).
using System.Collections;
using System.Collections.Generic;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    [Category("ShowMePlay")]
    public class ShowMeLandsPlayTests : PlayTestBase
    {
        static CardStackView View => CardStackView.Instance;
        static ShowMeDirector Director => ShowMeDirector.Instance;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        public override void Setup() { base.Setup(); ShowMeDirector.BubblesOn = false; } // the people's own talk stays out of the frame

        static bool Shown(VisualElement e)
        {
            if (e == null) return false;
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>A village at 10:30, the stack open on a wedding card made by the #688 cheat.</summary>
        IEnumerator WeddingCard(int w, int h)
        {
            yield return OpenBox(BoxStage.Village, 7, w: w, h: h);
            PeopleView.DebugSetHour(10.5f);
            yield return Frames(30); // the dolls stand where 10:30 has them
            Assert.IsNotNull(View, "the card stack");
            string r = CardStackView.DebugStory("wedding");
            Assert.That(r, Does.StartWith("wedding card open"), r);
            Assert.That(r, Does.Contain("Show me shown"), r);
            yield return Until(() => Shown(View.Root.Q("cards-sheet")), 3f, "the wedding card up");
            yield return Frames(6);
        }

        IEnumerator PressShowMe()
        {
            var b = View.Root.Q("cards-showme");
            Assert.IsTrue(Shown(b), "Show me on the wedding card");
            yield return TapAt(GameUiPanel.ScreenCenter(b));
            yield return Frames(2);
            Assert.IsTrue(Director.Busy, "the tap started Show me");
        }

        /// <summary>Where each of the echo's cast stands on screen now (viewport, feet), with their name for the message.</summary>
        static List<(string who, Vector3 v)> CastOnScreen()
        {
            var list = new List<(string, Vector3)>();
            var pv = PeopleView.Find();
            var echo = Director.CurrentEcho;
            var box = Box;
            var c = Camera.main;
            if (pv == null || echo == null || box == null || c == null) return list;
            foreach (var (who, role) in echo.cast)
            {
                if (!pv.TryGetDollPosition(who, out var p)) continue;
                var world = box.Root.TransformPoint(new Vector3(p.x, box.SurfaceHeight(p.x, p.y), p.y));
                list.Add(($"{who} {role}", c.WorldToViewportPoint(world)));
            }
            return list;
        }

        static bool OnScreen(Vector3 v) => v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;

        [UnityTest, Timeout(240000)]
        public IEnumerator AWeddingsShowMeKeepsTheCoupleOnScreenWhileTheEchoPlays()
        {
            yield return WeddingCard(1179, 2556);
            yield return PressShowMe();
            var d = Director;
            Assert.IsNotNull(d.CurrentEcho, "#688: the echo is staged before the flight");
            Assert.IsNotNull(d.Shot, "the flight goes where the echo plays");
            // The lead always plays it; the spouse joins only if they can walk to the bench in half a beat (LifePlanner.StageEcho:
            // "too far away: they don't join"), which depends on where the seed's day has them. Everyone cast is checked below.
            Assert.GreaterOrEqual(d.CurrentEcho.cast.Count, 1, "the lead is its cast");
            TestContext.WriteLine($"wedding echo cast: {d.CurrentEcho.cast.Count}");
            yield return Until(() => d.State == ShowMeDirector.Phase.Echo, 4f, "the flight lands on the echo");

            int samples = 0, inBand = 0;
            string worst = null;
            while (d.State == ShowMeDirector.Phase.Echo)
            {
                var cast = CastOnScreen();
                Assert.IsNotEmpty(cast, "the echo's people have dolls");
                bool all = true;
                foreach (var (who, v) in cast)
                {
                    Assert.IsTrue(OnScreen(v), $"#688: {who} is on screen during the echo (viewport {v.x:0.00}, {v.y:0.00}; sample {samples}; {d.Shot})");
                    if (!ShowMeFrame.InBand((v.x, v.y, v.z > 0f), 0.05f)) { all = false; worst = $"{who} at ({v.x:0.00}, {v.y:0.00})"; }
                }
                samples++;
                if (all) inBand++;
                if (samples > 2000) Assert.Fail("the echo never ended");
                yield return null;
            }
            TestContext.WriteLine($"{samples} frames of echo, {inBand} with everyone between the caption and the bar; re-aims {d.Reaims}; last off-band {worst ?? "none"}");
            Assert.GreaterOrEqual(samples, 20, "the echo played for a while after landing");
            Assert.GreaterOrEqual(inBand, samples * 0.8f, $"the couple stand between the caption and the bar most of the echo (last off: {worst})");
            yield return Until(() => Shown(View.Root.Q("cards-sheet")), 4f, "the card comes back by itself after the echo");
            AssertNoErrors("show me on a wedding");
            CloseSlice();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AStormCardHasNoShowMe()
        {
            yield return OpenBox(BoxStage.Village, 7);
            yield return Frames(10);
            string r = CardStackView.DebugStory("storm");
            Assert.That(r, Does.StartWith("storm card open"), r);
            yield return Until(() => Shown(View.Root.Q("cards-sheet")), 3f, "the storm card up");
            yield return Frames(4);
            Assert.IsFalse(Shown(View.Root.Q("cards-showme")), "#688: no Show me on a story with no echo");
            Assert.IsTrue(Shown(View.Root.Q("cards-next")) || Shown(View.Root.Q("cards-action")) || Shown(View.Root.Q("cards-skip")), "the row still has its other buttons");
            AssertNoErrors("a storm card");
            CloseSlice();
        }

        /// <summary>For the eye, 1179 x 2556: the wedding as Show me lands, a second into the echo (the couple at the bench, the
        /// caption, the bar), and a storm card without Show me.</summary>
        [UnityTest, Timeout(240000), Explicit("shots: bash Tools/shot.sh ShowMeLandsPlayTests.Shots")]
        public IEnumerator Shots()
        {
            yield return WeddingCard(1179, 2556);
            yield return Shot("688/0-wedding-card");
            yield return PressShowMe();
            var d = Director;
            yield return Until(() => d.State == ShowMeDirector.Phase.Echo, 4f, "the flight lands on the echo");
            foreach (var (who, v) in CastOnScreen()) Debug.Log($"[688 shot] landed: {who} at ({v.x:0.00}, {v.y:0.00}); {d.Shot}");
            yield return Shot("688/1-wedding-landed");
            yield return WaitAtMost(() => d.State != ShowMeDirector.Phase.Echo, 1f);
            foreach (var (who, v) in CastOnScreen()) Debug.Log($"[688 shot] a second in: {who} at ({v.x:0.00}, {v.y:0.00}); re-aims {d.Reaims}");
            yield return Shot("688/2-wedding-echo");
            yield return Until(() => Shown(View.Root.Q("cards-sheet")), 6f, "the card comes back by itself");
            yield return Frames(45); // the sheet's slide-in, so the shot shows the card up
            yield return Shot("688/3-wedding-card-back");
            View.Model.Close();
            yield return Frames(30);
            Assert.That(CardStackView.DebugStory("storm"), Does.StartWith("storm card open"));
            yield return Frames(20);
            yield return Shot("688/4-storm-card-no-showme");
            CloseSlice();
        }
    }
}
