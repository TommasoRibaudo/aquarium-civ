// #1013 (people-and-narrator B7): the clip of the debug panel's troubles in a grown town, captions off: a lean winter (the grown-ups
// out at the forest edge before dark, the basket home, supper from the one pot) and a crowded town (the crowded homes out on their
// doorsteps on a summer evening). Explicit: a film for the owner (Temp/agent/722/b97-*/f###.png), not a CI check; the rules are tested in
// HarvestYearTests, TroubleLineTests and the planner's own tests.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    public partial class StoryEventShots
    {
        IEnumerator GrownTownIn(Season season)
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false; // captions off
            yield return OpenBox(BoxStage.Town, 7, livingLand: true, w: W, h: H);
            ShowMeDirector.BubblesOn = false;
            CampLife.OnlyCheats = false; // life plays as it does
            var sim = Sim; var pv = Pv;
            for (int i = 0; i < 14 && LifeClock.SeasonOf(pv.Now.day) != season; i++)
            {
                PeopleView.DebugSkipHours(24f);
                if (sim.State.month < pv.Now.day) GameClock.DebugSkipHours(1.0 / 12.0 + 0.001); // the sim's month keeps pace with the view day
                yield return Frames(5);
            }
            Assert.AreEqual(season, LifeClock.SeasonOf(pv.Now.day), "the season asked for");
        }

        /// <summary>Films [<paramref name="from"/>, <paramref name="to"/>) framing the people <paramref name="who"/> picks: the
        /// <paramref name="most"/> nearest the middle of them, or (<paramref name="byPlace"/>) the ones at the place most of them were at first.</summary>
        IEnumerator FilmWhile(string ev, float from, float to, System.Func<PersonActivity, bool> who, int most = 8, bool byPlace = false)
        {
            var pv = Pv;
            PeopleView.DebugSetHour(from);
            yield return Frames(20);
            Fresh(ev);
            var seen = new Dictionary<ActivityKind, int>();
            Place? place = null;
            var lastOn = new List<PersonRef>();
            Vector2? Seated() // the framing's spots are the standing ones: a sit at the door is framed from where the dolls are drawn
            {
                var sum = Vector2.zero; int n = 0;
                foreach (var w in lastOn) if (pv.TryGetDollPosition(w, out var p)) { sum += p; n++; }
                return n == 0 ? (Vector2?)null : sum / n;
            }
            IEnumerable<int> Cast()
            {
                var on = pv.Activities.Where(who).ToList();
                if (byPlace)
                {
                    if (place == null && on.Count > 0) place = on.GroupBy(a => a.place).OrderByDescending(g => g.Count()).First().Key;
                    on = on.Where(a => place.HasValue && a.place.Equals(place.Value)).ToList();
                }
                else if (on.Count > most) // the biggest bunch: the ones nearest the middle of where they are
                {
                    var at = on.Select(a => Where(a.who.Key, out var p) ? p : (Vector2?)null).ToList();
                    var drawn = at.Where(p => p.HasValue).Select(p => p.Value).ToList();
                    var mid = drawn.Count > 0 ? drawn.Aggregate(Vector2.zero, (x, y) => x + y) / drawn.Count : Vector2.zero;
                    on = on.Select((a, i) => (a, d: at[i].HasValue ? (at[i].Value - mid).magnitude : 99f)).OrderBy(x => x.d).Take(most).Select(x => x.a).ToList();
                }
                foreach (var a in on) seen[a.kind] = seen.TryGetValue(a.kind, out int n) ? n + 1 : 1;
                lastOn = on.Select(a => a.who).ToList();
                return on.Select(a => a.who.Key);
            }
            var frames = new List<int>();
            yield return Film(ev, () => pv.Now.hour >= from - 0.01f && pv.Now.hour < to, Cast, Seated, 120f, frames);
            Debug.Log($"[b97] {ev}: {frames[0]} frames; framed {string.Join(", ", seen.Select(kv => kv.Key + " " + kv.Value))}");
            Assert.Greater(seen.Count, 0, ev + ": somebody living it was framed");
        }

        [UnityTest, Timeout(900000), Explicit("film: the #1013 lean winter clip for the owner")]
        public IEnumerator B97_ALeanWinter()
        {
            yield return GrownTownIn(Season.Winter);
            Debug.Log("[b97] " + TroubleCheats.Lean());
            // two parts, so the camera holds what is going on: the forest edge before dark, then the one pot at supper
            yield return FilmWhile("b97-lean", 15.9f, 17.1f, a => a.kind == ActivityKind.Gather || (a.kind == ActivityKind.Carry && a.prop == Prop.Basket));
            yield return FilmWhile("b97-lean-supper", 17.6f, 19.2f, a => a.kind == ActivityKind.Eat, 6);
            Debug.Log("[b97] after: " + TroubleCheats.Show());
        }

        [UnityTest, Timeout(900000), Explicit("film: the #1013 crowded town clip for the owner")]
        public IEnumerator B97_ACrowdedTown()
        {
            yield return GrownTownIn(Season.Summer); // a winter evening's sit is by the hearth, indoors: summer, out at the door
            Debug.Log("[b97] " + TroubleCheats.Crowded());
            var pv = Pv;
            // one crowded home, the one with the most people out at its door when the evening starts
            yield return FilmWhile("b97-crowded", 16.6f, 20f, a => a.kind == ActivityKind.SitOut && pv.Planner.InCrowdedHome(a.who), 12, byPlace: true);
        }
    }
}
