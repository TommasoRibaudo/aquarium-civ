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

        /// <summary>The tester of 0.4.7 (2026-12-23): the soup was cooked and nobody ate it. An ordinary evening at the box's own speed: somebody gets
        /// a bowl, then the pot is carried off.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Supper_IsEaten_ThenThePotGoesAway() => Supper(7, SupperPick.Baskets);

        /// <summary>The same evening in more boxes, for a look at the numbers in the log.</summary>
        [UnityTest, Explicit("a look at several evenings"), Timeout(600000)]
        public IEnumerator Suppers([Values(7, 11, 21, 33)] int seed) => Supper(seed, 0);

        IEnumerator Supper(int seed, int pick)
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed);
            var pv = PeopleView.Find(); var camp = pv.Camp;
            if (pick != 0) AquariumCiv.Game.GameClock.Instance.Sim.DebugSupper(pick);
            PeopleView.DebugSetHour(17f);
            yield return Frames(30);
            int bowls = 0; float next = 0f;
            yield return WaitAtMost(() =>
            {
                bowls = Mathf.Max(bowls, camp.SoupBowlsToday);
                if (Time.time >= next)
                {
                    next = Time.time + 4f;
                    var who = new List<string>(); foreach (var a in pv.Activities) who.Add($"{a.kind}{(a.moving ? ">" : "")}@{a.place.kind}");
                    Debug.Log($"[supper {seed}] {pv.Now.hour:0.00} h, had {camp.SoupBowlsToday}: {camp.Status()} | {string.Join(",", who)}");
                }
                return pv.Now.hour >= 23.8f || pv.Now.hour < 16f || bowls > 0 && camp.SoupIsAt == CampLife.SoupPlace.Away;
            }, 150f);
            Debug.Log($"[supper {seed}] END {pv.Now.hour:0.00} h: {bowls} bowls among {pv.Activities.Count} people, the pot {camp.SoupIsAt}");
            Assert.Greater(bowls, 0, "somebody eats the soup");
            Assert.AreEqual(CampLife.SoupPlace.Away, camp.SoupIsAt, "and the pot is put away before the night");
            AssertNoErrors("supper");
        }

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
