using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#429 clipfix4 (live: "Spear a fish now" said someone wades in, the plan said Fish/Spear at the pond, but over 30 s the spearer
    /// was never drawn wading: SpearersShown 0). The wade point is in the water, and the view's walk into a slot falls back to the plan's
    /// point when the way to the slot is "not clear": water cells are never walkable, so the spearer walked to their own day's spot instead
    /// (the cheat's fisher had no pond point either). Now the way to the bank stand is the way in, and the cheat's fisher is at the pond.
    /// The box as the live one: camp seed 4242, the table raised 0.3 over the flood line, a season on, ducks and fish.</summary>
    public class SpearerShownTests
    {
        [Test]
        public void TheCheatsSpearer_IsDrawnWadingAtTheStand_AndSpears()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(4242, cfg));
            sim.DebugSetTable(sim.EcoFloodLine + 0.3f);
            sim.DebugSkipSeasons(1);
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Ducks), 0);
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Fish), 0);
            var go = HeadlessBox.New(sim, out var box, out var people);
            int frames = 0;
            System.Action<PersonRef, PegDollView, float, float, Vector3> onSpear = (who, v, s, left, point) => frames++;
            people.Spearing += onSpear;
            try
            {
                people.SetHour(9f);
                Assert.AreEqual(1, people.Planner.DebugSpearNow(people.Now), people.Planner.DebugSpearWhy);
                int key = people.Planner.DebugFisherKeys.First();
                var who = people.Activities.First(x => x.who.Key == key).who;
                Assert.IsTrue(people.Planner.SpearSpot(key % 3, out float sx, out float sz, out _, out _), "a stand to wade from");
                var stand = new Vector2(sx, sz);
                bool wading = false;
                Vector2 at = default;
                for (int i = 0; i < 90 * 30 && !wading; i++) // up to 90 s: the walk over and the wade in
                {
                    people.Tick(HeadlessBox.Dt);
                    foreach (var p in people.Activities)
                    {
                        if (p.who.Key != key || !people.TryGetDollPosition(p.who, out at)) continue;
                        wading = frames > 0 && !people.IsWalking(p.who) && PondShore.IsWet(sim, at.x, at.y);
                    }
                }
                TestContext.WriteLine($"spearer {key}: drawn at ({at.x:0.00},{at.y:0.00}), stand ({sx:0.00},{sz:0.00}), {frames} spearing frames, {people.DebugSpotOf(who)}");
                Assert.Greater(frames, 0, "the spearer is drawn spearing (PeopleView.Spearing: SpearFishingView's spearer)");
                Assert.IsTrue(wading, $"the spearer stands in the water at the stand, not on their day's spot: drawn ({at.x:0.00},{at.y:0.00})");
                // the wade stand is SpearBeats.WadeIn (0.14) x the doll's drawn scale out from the bank stand: 0.31 u in the headless box
                Assert.Less(Vector2.Distance(at, stand), 0.4f, "knee-deep off the bank stand");
            }
            finally { people.Spearing -= onSpear; Object.DestroyImmediate(go); }
        }
    }
}
