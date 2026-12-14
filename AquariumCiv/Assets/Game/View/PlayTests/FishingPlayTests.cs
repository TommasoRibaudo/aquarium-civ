using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #364 B8 fishing pays off: a camp with a stocked pond fishes by itself and a catch lands in the basket beside the fisher (watched, #989);
    /// the yank's splash sends a nearby frog hopping. Screenshots go to Temp/agent/fish_*.png.
    /// </summary>
    [Category("Fishing")]
    public class FishingPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;

        /// <summary>#989 (tests watch life): a camp as played with its pond stocked lives up to two view days, nothing forced (no
        /// DebugBiteNow, no ClearLive). The fishing is the camp's routine food work: a catch lands, and the basket beside the fisher shows
        /// it. Who fished and when is logged.</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator AStockedPond_ACatchLandsInTheBasket()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed: 4242);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            Debug.Log("[fishing] " + EcoDebug.WaterBreaksNow());
            // P9 (#421): no fishing before fish are placed: a pond deep enough, then the ducks and the fish, stocked to its cap
            EcoDebug.Table(0.3f);
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(AquariumCiv.Sim.Eco.LifeSpecies.Ducks), 0, "the ducks placed");
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(AquariumCiv.Sim.Eco.LifeSpecies.Fish), 0, "the fish placed");
            Assert.Greater(Sim.DebugFishFull(), 6, "the pond stocked to its cap");
            PeopleView.DebugSetHour(7.5f);
            yield return Frames(10);
            var fv = FishingView.Ensure();
            Assert.IsNotNull(fv, "the fishing view is on the box");
            int mostFishers = 0, basket = 0;
            yield return WatchDays(2f, pv =>
            {
                mostFishers = Mathf.Max(mostFishers, fv.FishersShown);
                if (fv.Landed == 0) return true;
                var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
                pv.StandingNow(who, xs, zs);
                foreach (var w in who) basket = Mathf.Max(basket, fv.BasketCount(w));
                return basket == 0; // stop once a landed fish shows in a basket
            });
            Debug.Log($"[fishing] watched: most fishers at once {mostFishers}, catches launched {fv.CatchesLaunched}, landed {fv.Landed}, basket {basket}; {fv.DebugStatus()}; pond cells {Sim.EcoPondCells}, fish {Sim.EcoFish}, open {Sim.FishingOpen}");
            Assert.Greater(fv.Landed, 0, "the camp fished its stocked pond: a catch landed");
            Assert.GreaterOrEqual(basket, 1, "the basket beside the fisher shows the fish");
            yield return Shot("fish_basket");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheSplash_SendsAFrogHopping()
        {
            UseLivingLand();
            yield return OpenSlice(seed: 4242);
            StringAssert.Contains("broke the surface", EcoDebug.WaterBreaksNow());
            PeopleView.DebugSetHour(21f); // a night: frogs sit out
            yield return Frames(20);
            EcoDebug.FrogsNow();
            var pl = PondLife.Instance;
            Assert.IsNotNull(pl);
            yield return Until(() => pl.FrogsSitting > 0, 20f, "pl.FrogsSitting > 0");
            var spots = new List<Vector3>();
            pl.FrogSpots(spots);
            Assert.IsNotEmpty(spots, "a frog sits on the bank");
            var box = Object.FindAnyObjectByType<BoxView>();
            int hops = pl.FrogHops;
            int moved = pl.Startle(box.Root.TransformPoint(spots[0]));
            Assert.Greater(moved, 0, "the splash startled the frog");
            Assert.Greater(pl.FrogHops, hops, "it hopped into the water");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
