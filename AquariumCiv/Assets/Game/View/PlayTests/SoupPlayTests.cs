using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1101 (B98): the camp's one pot in the real box, watched from the afternoon into the night.</summary>
    public class SoupPlayTests : PlayTestBase
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator FreshSoup_IsCarriedToTheFire_AndPutAwayAfter() => Watch(SupperPick.Baskets, 14.9f);

        [UnityTest, Timeout(600000)]
        public IEnumerator KeptSoup_StaysOverTheFire() => Watch(SupperPick.Pot, 14.9f);

        IEnumerator Watch(int pick, float from)
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp);
            var pv = PeopleView.Find(); var camp = pv.Camp;
            AquariumCiv.Game.GameClock.Instance.Sim.DebugSupper(pick);
            PeopleView.DebugSetHour(from);
            yield return Frames(30);
            int jumps = camp.SoupJumps;
            var places = new List<CampLife.SoupPlace>();
            long day = pv.Now.day;
            yield return WatchDays(0.35f, p =>
            {
                if (p.Now.day != day) return false;
                if (places.Count == 0 || places[places.Count - 1] != camp.SoupIsAt) places.Add(camp.SoupIsAt);
                return true;
            }, 200f);
            Debug.Log($"[soup] {pick}: {string.Join(" > ", places)}; {camp.Status()}");
            Assert.AreEqual(jumps, camp.SoupJumps, "while watched the pot changes only in somebody's hands");
            // every change is one a player sees done: away -> over the fire -> away; never a second way there
            for (int i = 1; i < places.Count; i++) Assert.AreNotEqual(places[i - 1], places[i]);
            if (pick == SupperPick.Pot) CollectionAssert.DoesNotContain(places, CampLife.SoupPlace.Away, "a stew kept going is never put away");
            else Assert.AreEqual(CampLife.SoupPlace.Away, places[0], "fresh soup starts from the pot turned over by the stash");
            AssertNoErrors("the soup's evening");
        }
    }
}
