using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#989: the ready-jar hint's pure rules, moved out of LifeArrivalPlayTests (they were asserted in PlayMode after a box opened).
    /// The waiting hint leans only when its spot is off screen or the camera is zoomed out past 0.6 (user 2026-11-08); the hint's stage grows
    /// with the months the jar has waited.</summary>
    public class LifeHintRulesTests
    {
        [Test]
        public void TheHintLeansOnlyOffScreenOrZoomedOut()
        {
            Assert.IsTrue(LifeArrivalView.HintWantsLean(new Vector3(0.5f, 0.5f, 5f), 0.9f), "zoomed out past 0.6: lean");
            Assert.IsFalse(LifeArrivalView.HintWantsLean(new Vector3(0.5f, 0.5f, 5f), 0.5f), "framed and close: no lean");
            Assert.IsTrue(LifeArrivalView.HintWantsLean(new Vector3(1.2f, 0.5f, 5f), 0.5f), "off to the side: lean");
            Assert.IsTrue(LifeArrivalView.HintWantsLean(new Vector3(0.5f, 0.5f, -1f), 0.4f), "behind the camera: lean");
            Assert.IsTrue(LifeArrivalView.HintWantsLean(new Vector3(0.5f, 0.97f, 5f), 0.4f), "at the top edge: lean");
        }

        [Test]
        public void TheHintStageGrowsWithTheWait()
        {
            Assert.AreEqual(1, StoryRules.HintStage(0));
            Assert.AreEqual(2, StoryRules.HintStage(13));
            Assert.AreEqual(3, StoryRules.HintStage(25));
        }
    }
}
