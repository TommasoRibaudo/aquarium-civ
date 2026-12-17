// #1012 (B94, people-and-narrator B5): the clip of the debug panel's "Ties: a friend dies" cheat in a lived-in camp, and the survivor's next
// three evenings: the graves the first evening after the death and every other one, the evening sit alone at the shared spot, or the one
// close who comes to sit with them. Explicit: a film for the owner (Temp/agent/722/b94-loss-eN/f###.png), not a CI check; the rules
// themselves are tested in Life/Tests/TieTests.cs.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    public partial class StoryEventShots
    {
        [UnityTest, Timeout(900000), Explicit("film: the #1012 loss clip for the owner")]
        public IEnumerator B94_AFriendDies_TheNextEvenings()
        {
            yield return LivedCamp(15f);
            CampLife.OnlyCheats = false; // life plays as it does (the evening sits and visits are the day's own plan, not camp uses)
            var sim = Sim; var pv = Pv;
            var who = sim.DebugFriendDies(out var dead, out string why); // the panel's "Ties: a friend dies" (TieCheats.FriendDies)
            Assert.IsNotNull(who, "a friend died: " + why);
            Debug.Log($"[b94] {dead.FullName} died; {who.FullName} misses them");
            int key = who.id;
            var seen = new Dictionary<ActivityKind, int>();
            var with = new HashSet<string>();
            bool mourned = false;
            for (int e = 1; e <= 2; e++) // the first evening after (the graves) and the next (the sit): the season's two kinds of evening
            {
                PeopleView.DebugSkipHours(24f - pv.Now.hour + 16.9f); // the next evening, before the day's last stay ends
                if (sim.State.month < pv.Now.day) GameClock.DebugSkipHours(1.0 / 12.0 + 0.001); // the sim's month keeps pace with the view day
                yield return Frames(20);
                string ev = $"b94-loss-e{e}";
                Fresh(ev);
                float ts = pv.timeScale; pv.timeScale = 1.5f;
                seen.Clear(); with.Clear();
                var frames = new List<int>();
                IEnumerable<int> Cast()
                {
                    var l = new List<int> { key };
                    if (pv.TryGetActivityOf(PersonRef.Notable(key), out var a))
                    {
                        seen[a.kind] = seen.TryGetValue(a.kind, out int n) ? n + 1 : 1;
                        if (!a.partner.IsNone) { l.Add(a.partner.Key); with.Add(sim.FindNotable(a.partner.Key)?.name ?? a.partner.ToString()); }
                    }
                    return l;
                }
                yield return Film(ev, () => pv.Now.hour < 20.2f && pv.Now.hour >= 16f, Cast, () => null, 120f, frames);
                pv.timeScale = ts;
                mourned |= seen.ContainsKey(ActivityKind.Mourn);
                Debug.Log($"[b94] evening {e} (day {pv.Now.day}, {sim.State.month - dead.diedMonth} months after): {frames[0]} frames; {who.name} did {string.Join(", ", seen.Select(kv => kv.Key + " " + kv.Value))}; with {string.Join("/", with)}");
            }
            Assert.IsTrue(mourned, $"{who.name} went to the graves on one of the evenings");
        }
    }
}
