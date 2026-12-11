using System.Collections;
using System.Linq;
using System.Reflection;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #962 (feedback #131): pulled up to full height, the person card's tab content (Family / Friends / Story) stayed at the old 30 % height
    /// and the new room stayed empty. A tap on a face in the card (it opens that person's card, rebuilding the body under the finger) left
    /// <see cref="GlassScroll"/>'s finger count at 1, so the body never re-fit again. Now the body follows the sheet both ways and scrolls
    /// inside the tall height. Portrait phones, by real touches. Shots: Temp/agent/pc962-{collapsed,expanded}-WxH.png.
    /// </summary>
    [Category("PersonCardPlay")]
    public class PersonCardGrowsPlayTests : PlayTestBase
    {
        const int Seed = 7;
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static PersonCardView Cards => PersonCardView.Instance;

        static readonly FieldInfo FingersField = typeof(GlassScroll).GetField("fingers", BindingFlags.NonPublic | BindingFlags.Instance);

        IEnumerator TapEl(VisualElement e)
        {
            Assert.IsNotNull(e, "element exists");
            var view = e.GetFirstAncestorOfType<ScrollView>();
            if (view != null) { view.ScrollTo(e); yield return null; yield return null; }
            yield return TapAt(GameUiPanel.ScreenCenter(e));
        }

        /// <summary>The tallest row shown in the body: the view may end that much short of its room (whole rows, never a cut one).</summary>
        static float TallestRow(ScrollView body)
        {
            float tall = 0f;
            body.contentContainer.Query(className: GlassScroll.RowClass).ForEach(r =>
            {
                if (r.resolvedStyle.display != DisplayStyle.None) tall = Mathf.Max(tall, r.worldBound.height);
            });
            return tall;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PulledUpTheCardsBodyGrowsWithTheSheetAndScrollsInside()
        {
            foreach (var size in new[] { new Vector2Int(750, 1334), new Vector2Int(1170, 2532) })
            {
                string at = $" at {size.x}x{size.y}";
                yield return OpenBox(BoxStage.Village, Seed, w: size.x, h: size.y); // #821: grown once a run, then loaded
                PeopleView.DebugSetHour(11f);
                var pv = PeopleView.Find();
                if (pv != null) pv.timeScale = 0.05f;

                // someone with a living family member, who gets a long story list (more than the tall card's room)
                var sim = Sim;
                int a = -1, b = -1;
                foreach (var n in sim.State.notables.Where(x => x.alive).OrderBy(x => x.id))
                {
                    var tie = sim.PersonCardOf(n.id)?.family.FirstOrDefault(t => t.otherAlive);
                    if (tie == null) continue;
                    a = n.id; b = tie.otherId;
                    break;
                }
                Assume.That(a >= 0, "a living notable with living family in the village box" + at);
                var other = sim.FindNotable(b);
                for (int i = 0; i < 9; i++)
                    sim.Chronicle("test_962", $"{other.FullName} carried water up from the pond for the whole lane, then sat on the step and mended a basket until dark ({i + 1}).", 0.6f, b);

                Assert.IsTrue(Cards.Open(a, false), "the card opens" + at);
                var root = Cards.CardRoot;
                var sheet = root.Q<GlassSheet>("person-card");
                var body = root.Q<ScrollView>("person-card-body");
                var room = body.GetFirstAncestorOfType<GlassScroll>();
                Assert.IsNotNull(room, "the body is a GlassScroll's view");
                float H() => root.worldBound.height;
                yield return Until(() => sheet.worldBound.height > 0f && Mathf.Abs(sheet.worldBound.height - H() * PersonCardView.CardMaxShare) < H() * 0.01f, 2f, "the card up at 30 %" + at);

                // the repro: a tap on a face in the card opens their card, rebuilt under the finger
                yield return TapEl(root.Q<Button>("person-card-tie-" + b));
                yield return Until(() => Cards.OpenId == b, 2f, "the face opens their card" + at);
                yield return Frames(10);
                Debug.Log($"[962] after the face tap{at}: GlassScroll fingers {FingersField?.GetValue(room)}, Moving {room.Moving}");
                yield return Until(() => !room.Moving, 1f, "the body at rest after the tap (no finger stuck down)" + at);

                float shortSheet = sheet.worldBound.height, shortRoom = room.layout.height, shortView = body.layout.height;
                Assert.LessOrEqual(shortView, shortRoom + 1f, "the short body fits its room" + at);
                yield return Shot($"pc962-collapsed-{size.x}x{size.y}");

                // pull it up by the handle, then the Story tab (the longest)
                yield return TapAt(GameUiPanel.ScreenCenter(Cards.Grab));
                Assert.IsTrue(Cards.Expanded, "a tap on the handle grows the card" + at);
                yield return Until(() => Mathf.Abs(sheet.worldBound.height - H() * PersonCardView.ExpandedShare) < H() * 0.01f, 3f, "the sheet at 59 %" + at);
                yield return TapEl(root.Q("person-card-tab-story"));
                yield return Until(() => Cards.Tab == CardTab.Story, 1f, "the Story tab" + at);

                float tallSheet = 0f, tallRoom = 0f, tallView = 0f, slack = 0f;
                bool Follows()
                {
                    tallSheet = sheet.worldBound.height; tallRoom = room.layout.height; tallView = body.layout.height;
                    slack = TallestRow(body) + 24f; // the view ends under the last whole row: at most one row (and its margin) short
                    return tallRoom - tallView <= slack && tallView <= tallRoom + 1f;
                }
                yield return Until(Follows, 2f, "the body following the tall sheet" + at);
                Debug.Log($"[962]{at}: sheet {shortSheet:0}->{tallSheet:0}, room {shortRoom:0}->{tallRoom:0}, view {shortView:0}->{tallView:0}, slack {slack:0}");
                Assert.Greater(tallRoom, shortRoom + (tallSheet - shortSheet) * 0.7f, "the content area grows with the sheet" + at);
                Assert.Greater(tallView, shortView + (tallSheet - shortSheet) * 0.5f, $"the body takes the new room ({shortView:0} -> {tallView:0} px, sheet {shortSheet:0} -> {tallSheet:0})" + at);
                Assert.LessOrEqual(body.worldBound.yMax, sheet.worldBound.yMax + 1f, "the body stays inside the sheet" + at);

                // it scrolls inside the tall height, to the end
                float content = body.contentContainer.layout.height;
                Assert.Greater(content, tallView + 1f, $"the story list is longer than the tall card ({content:0} > {tallView:0})" + at);
                // the scroll range: an Elastic view doesn't clamp a set scrollOffset (it only springs back after a drag), so read the
                // scroller's own end instead of setting past it
                yield return Frames(3);
                Assert.AreEqual(content - tallView, body.verticalScroller.highValue, 2f, "it scrolls to the end, inside its own height" + at);
                body.scrollOffset = new Vector2(0f, body.verticalScroller.highValue);
                yield return Frames(3);
                Assert.Greater(body.scrollOffset.y, 0f, "the body scrolls" + at);
                body.scrollOffset = Vector2.zero;
                yield return Frames(3);
                yield return Shot($"pc962-expanded-{size.x}x{size.y}");

                // and back down: the body fits the short card again
                Cards.SetExpanded(false);
                yield return Until(() => Mathf.Abs(sheet.worldBound.height - H() * PersonCardView.CardMaxShare) < H() * 0.01f, 2f, "the sheet back at 30 %" + at);
                yield return Until(() => body.layout.height <= room.layout.height + 1f, 2f, "the body back inside the short room" + at);
                AssertNoErrors("#962" + at);
                Cards.Close();
                CloseSlice();
            }
        }
    }
}
