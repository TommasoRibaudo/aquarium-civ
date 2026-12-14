using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#367 B11, watched (#989, owner 2026-12-14: "calm counts"; the old tests pinned a story in view within 20 s and forced the
    /// director's starts). A village as played lives a view day with the background-life director on: it never starts a story on top of a
    /// full view (calm, sitting, chatting count), and how often the view held a story or calm is logged, not asserted. Off starts nothing.</summary>
    [Category("StoryDirector")]
    public class StoryDirectorPlayTests : PlayTestBase
    {
        public override void TearDown()
        {
            StoryDirectorView.Density = StoryDensity.Normal;
            base.TearDown();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator AVillageDay_TheDirectorNeverStartsAStoryOnTopOfCalm_AndOffStartsNothing()
        {
            StoryDirectorView.Density = StoryDensity.Normal;
            yield return OpenBoxAsPlayed(BoxStage.Village, 7);
            var d = StoryDirectorView.Instance;
            Assert.IsNotNull(d, "the director is in the scene (bootstrap)");
            var sim = GameClock.Instance.ActiveSim;
            int starts = 0, onTop = 0, dayFrames = 0, dayInView = 0, lastStarted = -1;
            string firstOnTop = null;
            yield return WatchDays(1f, pv =>
            {
                var dir = d.Director;
                if (dir == null) return true;
                if (lastStarted < 0) lastStarted = dir.Started;
                if (StoryRules.PartOf(pv.Now.hour) == StoryDayPart.Day) { dayFrames++; if (d.InViewCount > 0) dayInView++; }
                if (dir.Started > lastStarted)
                {
                    starts += dir.Started - lastStarted;
                    lastStarted = dir.Started;
                    int cap = StoryRules.Cap(sim.State.population, StoryDirectorView.Density);
                    // the look that started it counted what was in view just before (calm included): there must have been room
                    if (dir.StoriesInView >= cap) { onTop++; firstOnTop ??= $"{d.LastPlan} started with {dir.StoriesInView} in view (cap {cap}) at {pv.Now.hour:0.00} h"; }
                    Debug.Log($"[B11] {pv.Now.hour:0.00} h: started {d.LastPlan} with {dir.StoriesInView} in view (cap {cap})");
                }
                return true;
            });
            Debug.Log($"[B11] census: pop {sim.State.population}, director starts {starts}, daytime frames with a story or calm in view {dayInView}/{dayFrames} " +
                $"({100f * dayInView / Mathf.Max(1, dayFrames):0} %); {d.Status()}");
            Assert.AreEqual(0, onTop, "the director never starts a story on top of a full view (calm counts): " + firstOnTop);

            StoryDirectorView.Density = StoryDensity.Off;
            d.Look(); // the switch takes at the next look
            int started = d.Director?.Started ?? 0;
            for (float t = 0f; t < StoryRules.CheckSeconds * 3f; t += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual(started, d.Director?.Started ?? 0, "off starts nothing");
            StringAssert.Contains("Off", d.Status());
            AssertNoErrors("a village day with the director");
        }
    }
}
