using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.Cards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#150 on the real Slice scene: the pile by the fire follows the stock, nobody stands in it, and it goes with the camp.</summary>
    [Category("CampStashPlay")]
    public class CampStashPlayTests : PlayTestBase
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator ThePileFollowsTheStockAndGoesWithTheCamp()
        {
            yield return OpenSlice(seed: 7531);
            var sim = GameClock.Instance.ActiveSim;
            Assert.AreEqual(Era.Camp, sim.State.era);
            var props = GlassVoice.Instance.GetComponent<StashProps>();
            var pv = PeopleView.Find();
            yield return Frames(4);
            Assert.IsTrue(props.Visible, "a camp has a stash");
            Assert.IsTrue(pv.Planner.TryGetStash(out var pile));

            StashProps.DebugStock(sim, false);
            yield return Frames(3);
            int lowLogs = props.LogsShown, lowBaskets = props.BasketsShown;
            Assert.Greater(lowLogs, 0, "a low stock still shows");
            Assert.Greater(lowBaskets, 0);
            Assert.AreEqual(0, props.HidesShown, "hides join in the upper half of the food");

            StashProps.DebugStock(sim, true);
            yield return Frames(3);
            Assert.AreEqual(CampStash.MaxLogs, props.LogsShown);
            Assert.AreEqual(CampStash.MaxBaskets, props.BasketsShown);
            Assert.AreEqual(CampStash.MaxHides, props.HidesShown);
            foreach (Transform t in props.Root)
            {
                if (!t.gameObject.activeSelf) continue;
                Assert.LessOrEqual(new Vector2(t.localPosition.x - pile.x, t.localPosition.z - pile.z).magnitude, CampStash.PileExtent, t.name + " stays on the pile");
            }

            // Carriers come and go through a few days. A carry is a walk that ends at the stand, so someone stopped there is rare:
            // those stand round the pile, not in it. The walk in is measured too.
            pv.timeScale = 20f;
            int stopped = 0, walking = 0, overPile = 0;
            var centre = new Vector2(pile.x, pile.z);
            for (int i = 0; i < 1500; i++)
            {
                foreach (var a in pv.Activities.Where(a => a.place.kind == PlaceKind.Stash))
                {
                    if (!pv.TryGetDollPosition(a.who, out var at)) continue;
                    float d = (at - centre).magnitude;
                    if (a.moving || pv.IsWalking(a.who)) { walking++; if (d < CampStash.PileExtent) overPile++; continue; }
                    stopped++;
                    Assert.GreaterOrEqual(d, CampStash.PileExtent, a.who + " stands off the pile");
                }
                yield return null;
            }
            pv.timeScale = 1f;
            TestContext.WriteLine($"at the stash: {stopped} doll frames stopped; on the way {walking}, of them {overPile} over the pile");
            Assert.Greater(stopped + walking, 0, "carriers came");

            SimLayoutSource.DebugNextEra(false);
            yield return Frames(8);
            Assert.IsFalse(props.Visible, "no stash after the camp");
            AssertNoErrors("stash");
        }
    }
}
