// #861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare): the move-out beat. A young household that moved out of a
// crowded family home into a terrace house on a square (Sim: Settlement.TryMoveOut) walks back to the old door, takes up its things and
// carries them to the new door: the first grown-up a bundle on the back, the second the pots on the head, the kids a basket in their arms
// (the carry poses every porter uses; no new pose). A live scene on the errands' staging (StoryDirector.Planner.cs): nothing planned ahead
// or saved, no sim dice.
using System;
using System.Collections.Generic;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    public sealed partial class LifePlanner
    {
        /// <summary>[est] the beats: a moment at the old door to take the things up, a look at the new house on arrival.</summary>
        public const float MoveOutTakeSeconds = 1.5f, MoveOutLookSeconds = 2.5f;
        /// <summary>[est] a move that would take longer than this (the old home far across the box) is still played: the walk is the beat.
        /// Past it the day would run out under it, so it isn't started.</summary>
        public const float MoveOutMaxSeconds = 120f;

        /// <summary>
        /// Start the move-out beat now for the household in <paramref name="members"/> (person keys: the grown-ups first; babies stay out):
        /// each walks to the old home's door (<paramref name="fromHome"/>, a home's building id), takes up a thing and carries it to the new
        /// door (<paramref name="toHome"/>), then stands and looks at the new house. Only people who are free (never asleep, working, in a
        /// moment), unless <paramref name="force"/> (the cheat). False (and why) when nobody could go; <paramref name="seconds"/> is the
        /// longest of their walks, beats included.
        /// </summary>
        public bool StartMoveOut(IReadOnlyList<int> members, int fromHome, int toHome, ViewTime at, bool force, out float seconds, out string why)
        {
            seconds = 0f; why = "";
            Sync();
            EnsureDay(at.day);
            PruneLive(at);
            var from = new Place(PlaceKind.Home, fromHome);
            var to = new Place(PlaceKind.Home, toHome);
            if (!IsValidPlace(from) || !IsValidPlace(to)) { why = "no old or new home"; return false; }
            var st = new Staging { glass = GlassPlace, spot = to, start = at.hour, end = at.hour };
            int grown = 0;
            foreach (int key in members)
            {
                if (!byKey.TryGetValue(key, out var p)) { why = "not in the box"; continue; }
                if (p.stage == LifeStage.Baby) continue; // carried, not walking
                if (!force && (!Free(p, at) || InLifeStory(p.who, at))) { why = "busy: " + FreeWhy(p, at); continue; }
                bool kid = p.stage == LifeStage.Kid;
                var thing = kid ? Prop.Basket : grown++ == 0 ? Prop.Goods : Prop.Pots;
                var here = StopPlace(p, at.hour);
                var list = new List<Seg>(4);
                float t = 0f;
                void Add(ActivityKind k, Place place, Place start, Prop prop, float secs, bool carries, bool still = false)
                {
                    float h0 = HourOf(at, LifeClock.Advance(at, t));
                    t += secs;
                    float h1 = HourOf(at, LifeClock.Advance(at, t));
                    if (h1 <= h0 + 1e-5f) return;
                    var s = Mk(k, h0, h1, place, prop, ActivitySource.Scene, default, start);
                    s.carries = carries;
                    s.still = still;
                    list.Add(s);
                }
                Add(ActivityKind.Watch, from, here, Prop.None, WalkSecs(WalkLen(here, from)) + StoryWalkPad, false);   // back to the old door
                Add(ActivityKind.Watch, from, from, Prop.None, MoveOutTakeSeconds, false, still: true);                   // takes the things up
                Add(ActivityKind.Carry, to, from, thing, WalkSecs(WalkLen(from, to)) + StoryWalkPad, true);              // carries them over
                Add(ActivityKind.Watch, to, to, Prop.None, MoveOutLookSeconds, false, still: true);                      // looks at the new house
                if (list.Count == 0) continue;
                if (t > MoveOutMaxSeconds) { why = $"too far ({t:0} s)"; continue; }
                st.segs[p.key] = list;
                st.roles[p.key] = st.order.Count == 0 ? RelicCast.Owner : kid ? RelicCast.Kids : RelicCast.Second;
                st.order.Add(p.key);
                st.end = Math.Max(st.end, list[list.Count - 1].end);
                seconds = Math.Max(seconds, t);
            }
            if (st.order.Count == 0) { if (why == "") why = "nobody to move"; return false; }
            if (st.end >= 24f || LifeClock.Advance(at, seconds).day != at.day) { why = "the day ends first"; return false; }
            AddLive(SceneKind.LifeStory, at, st.end, st, st.order[0]);
            return true;
        }

        /// <summary>The people of the household that made <paramref name="m"/> (its head's household: the partner, the children), the
        /// grown-ups first, as person keys; their old home's and new home's building ids. False when the move's homes are gone.</summary>
        public bool MoveOutCast(Sim.Settle.MoveOut m, List<int> members, out int fromHome, out int toHome)
        {
            members.Clear(); fromHome = toHome = -1;
            var stl = sim.Config.settle ? sim.Settlement : null;
            if (stl == null || m == null) return false;
            foreach (var l in stl.Lots)
            {
                if (l.retired) continue;
                if (l.id == m.fromLot) fromHome = l.buildingId;
                if (l.id == m.toLot) toHome = l.buildingId;
            }
            if (fromHome <= 0 || toHome <= 0) return false;
            var kids = new List<int>();
            foreach (var n in sim.State.notables)
            {
                if (!n.alive) continue;
                var head = stl.HouseholdHead(n);
                if (head.id != m.head && !(m.partner >= 0 && head.id == m.partner)) continue;
                if (n.age >= SimCore.AdultAge) members.Add(n.id); else kids.Add(n.id);
            }
            members.AddRange(kids);
            return members.Count > 0;
        }
    }
}
