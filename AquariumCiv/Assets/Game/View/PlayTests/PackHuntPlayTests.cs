using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #440 (animation-specs B20): the pack's hunt in the real box, from the panel's cheats ("Pack hunt now (catch / miss)"): the wolves
    /// lent from the pack and given back, the herd's look-up and bolt, the miss's pant and trot back, the catch's deer down at a spot the
    /// default camera can't see (the plan's sight rule, PackSight), the cover's sway, the ravens within 5 s, and no rule broken (tent ring,
    /// firelight, 0.3 u from a person). The timing and the geometry are PackHuntTests' (pure; AnimBench has no quadrupeds). Shots at phone
    /// size: Temp/agent/p9-440-*.png.
    /// </summary>
    [Category("PackHunt")]
    public class PackHuntPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static BoxCamera Cam => Camera.main.GetComponent<BoxCamera>();

        IEnumerator PackLand()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            PeopleView.DebugSetHour(10f);
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) EcoDebug.MistBig(x, z);
            EcoDebug.Table(0.3f);
            Sim.DebugGrowFarWood();
            yield return Frames(20);
            Sim.DebugJarsReady();
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(LifeSpecies.Deer), 0, "deer placed");
            yield return WaitAtMost(() => !LifeArrivalView.Instance.Playing(LifeSpecies.Deer), 30f);
            Sim.DebugDeerToCap();
            Assert.GreaterOrEqual(Sim.DebugPlaceWolves(), 0, "wolves placed");
            yield return WaitAtMost(() => !LifeArrivalView.Instance.Playing(LifeSpecies.Wolves), 30f);
            yield return Until(() => DeerView.Instance != null && DeerView.Instance.Shown >= 3 && WolfView.Instance != null && WolfView.Instance.Shown >= 2, 10f, "deer and wolves drawn");
            Cam.GoHome(0f, true);
            yield return Frames(3);
        }

        /// <summary>A cheat miss plays start to end: the deer stay counted, the wolves come back to the pack, and nothing breaks the rules (the
        /// tent ring, the firelight, near a person). #989: the beats (the trot, the deer's look-up, the bolt, the pant) are logged, not timed.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Miss_TheHerdBolts_TheWolvesPantAndTrotBack()
        {
            yield return PackLand();
            var hv = PackHuntView.Instance;
            Assert.IsNotNull(hv, "the pack hunt view");
            var wv = WolfView.Instance; var dv = DeerView.Instance;
            int shown = wv.Shown, deer = Sim.EcoDeerCount;
            string said = hv.DebugHuntNow(false);
            Debug.Log("[440] miss: " + said);
            yield return Until(() => hv.Playing, 3f, "the hunt starts: " + hv.Status());
            var plan = hv.PlanNow;
            Assert.IsFalse(plan.catches);
            int alerted = 0, bolting = 0; bool shot = false;
            float t0 = Time.realtimeSinceStartup;
            while (hv.Playing && Time.realtimeSinceStartup - t0 < plan.tEnd + 10f)
            {
                alerted = Mathf.Max(alerted, dv.Alerted); bolting = Mathf.Max(bolting, dv.Bolting);
                if (!shot && dv.Bolting > 0) { shot = true; yield return Shot("p9-440-miss-bolt"); }
                yield return null;
            }
            Debug.Log($"[440] miss: deer alerted {alerted}, bolting {bolting}; {hv.Status()}");
            Assert.IsFalse(hv.Playing, "the hunt ends: " + hv.Status());
            Assert.AreEqual(1, hv.Misses);
            Assert.AreEqual(deer, Sim.EcoDeerCount, "a miss takes none");
            Assert.AreEqual(0, hv.RuleBreaks, "never in the tent ring, the firelight, or near a person: " + hv.Status());
            yield return Until(() => wv.Shown == shown, 5f, "the wolves back with the pack: " + wv.Status());
            AssertNoErrors("pack hunt miss");
        }

        /// <summary>A cheat catch: the kill counts, the deer goes down out of sight (at the hidden spot), never near people; the ravens come
        /// to it. #989: when the cover sways and how soon the ravens come are logged, not timed.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Catch_DownOutOfSight_TheCoverSways_TheRavensCome()
        {
            yield return PackLand();
            var hv = PackHuntView.Instance;
            int deer = Sim.EcoDeerCount;
            string said = hv.DebugHuntNow(true);
            Debug.Log("[440] catch: " + said);
            Assert.AreEqual(deer - 1, Sim.EcoDeerCount, "the kill counts toward the deer's floor");
            yield return Until(() => hv.Playing, 3f, "the hunt starts: " + hv.Status());
            var plan = hv.PlanNow;
            if (!plan.catches)
            {   // the land of this seed had no cover near the kill: the rule says it plays as a miss
                Assert.AreEqual(1, hv.CatchesNoCover, hv.Status());
                Assert.Inconclusive("no cover near the kill on this seed: played as a miss (" + hv.Status() + ")");
            }
            float down = -1f, ravensAt = -1f; bool shot = false;
            float t0 = Time.realtimeSinceStartup;
            while (hv.Playing && Time.realtimeSinceStartup - t0 < plan.tEnd + 10f)
            {
                if (down < 0f && hv.PlanSeconds > plan.tDown + 0.5f)
                {
                    down = hv.PlanSeconds;
                    var at = hv.PreyAt;
                    Assert.Less(new Vector2(at.x - plan.killX, at.z - plan.killZ).magnitude, 0.1f, "down at the hidden spot");
                }
                if (ravensAt < 0f && hv.RavensShown >= 1) ravensAt = hv.PlanSeconds;
                if (!shot && ravensAt >= 0f) { shot = true; yield return Shot("p9-440-ravens"); }
                yield return null;
            }
            if (ravensAt < 0f) { yield return WaitAtMost(() => hv.RavensShown >= 1, 8f); if (hv.RavensShown >= 1) ravensAt = hv.PlanSeconds; }
            Debug.Log($"[440] catch: down at {down:0.0} s, cover sways {hv.CoverSways}, ravens from {ravensAt:0.0} s (kill at {plan.tDown:0.0} s); {hv.Status()}");
            Assert.GreaterOrEqual(down, 0f, "the deer went down");
            Assert.GreaterOrEqual(ravensAt, 0f, "the ravens come to the kill");
            Assert.AreEqual(0, hv.RuleBreaks, "never in the tent ring, the firelight, or near a person: " + hv.Status());
            Assert.AreSame(Sim.LastWolfKill, Sim.RavensKill, "the ravens' kill is open");
            AssertNoErrors("pack hunt catch");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AtTheFloor_NoChase()
        {
            yield return PackLand();
            var hv = PackHuntView.Instance;
            Sim.DebugToFloor(LifeSpecies.Deer);
            int chases = Sim.WolfChases;
            string said = hv.DebugHuntNow(true);
            StringAssert.Contains("floor", said);
            yield return Frames(10);
            Assert.IsFalse(hv.Playing);
            Assert.AreEqual(chases, Sim.WolfChases, "no chase is planned at the floor");
            AssertNoErrors("pack hunt at the floor");
        }
    }
}
