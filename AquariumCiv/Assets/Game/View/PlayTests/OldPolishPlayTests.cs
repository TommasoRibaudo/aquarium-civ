using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>P8 polish item 18 on the real scene: #208 the dawn knot as the player sees it (a measurement and a shot), and #209 the
    /// leader lines on a person card going round the label stack. (#718: the crumb bits' tests went with the Sky Crumb. #823: the dawn lane
    /// and the kindling tick the people by hand and moved to EditMode, AquariumCiv.View.Tests.OldPolishViewTests.)</summary>
    [Category("OldPolish")]
    public class OldPolishPlayTests : PlayTestBase
    {
        const int Seed = 1234;
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static PeopleView People => PeopleView.Find();

        IEnumerator Village(float years = 14f, int seed = Seed)
        {
            yield return OpenSlice(seed: seed);
            ShowMeDirector.BubblesOn = false;
            MomentPlayer.DebugGrowVillage(years);
            yield return Frames(3);
            Sim.CleanAll();
            PeopleView.DebugSetHour(10f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return WaitAtMost(() => GameUiPanel.Toasts.Current == null && GameUiPanel.Toasts.Waiting == 0, 6f); // #821: a calm moment for the shot, not a condition the test needs
        }

        /// <summary>Near enough to a door to count as standing at it, and the reach of a knot in the lane (box units).</summary>
        const float AtDoor = 0.2f, KnotReach = 0.25f;

        // ---------------- #208 (2026-11-07): the dawn knot as the player sees it, living land on ----------------

        /// <summary>Everyone the player can see now (not indoors, not asleep), anywhere: the biggest bunch within <see cref="KnotReach"/> of one
        /// of them, who is in it, and the most standing still at one door.</summary>
        static (int knot, int door, string who) CountSeen(PeopleView pv)
        {
            for (int f = 0; f < 75; f++) pv.Tick(1f / 30f);
            var was = new Dictionary<int, Vector2>();
            foreach (var a in pv.Activities) if (pv.TryGetDollPosition(a.who, out var w)) was[a.who.Key] = w;
            pv.Tick(1f / 30f);
            var seen = new List<Vector2>();
            var what = new List<string>();
            var doors = new Dictionary<Place, int>();
            foreach (var a in pv.Activities)
            {
                if (DollMotion.StyleOf(a.kind) == DollStyle.Hidden || !pv.TryGetDollTop(a.who, out _) || !pv.TryGetDollPosition(a.who, out var p)) continue;
                seen.Add(p);
                what.Add($"{a.kind}{(a.moving ? "(walking)" : "")}@{a.place.kind}{a.place.buildingId}");
                if (a.moving || a.place.kind != PlaceKind.Home) continue;
                bool standing = was.TryGetValue(a.who.Key, out var then) && (p - then).magnitude < 0.0005f;
                if (standing && pv.Planner.Positions.TryGetPosition(a.place, out float dx, out float dz) && (p - new Vector2(dx, dz)).magnitude < AtDoor)
                {
                    doors.TryGetValue(a.place, out int n);
                    doors[a.place] = n + 1;
                }
            }
            int knot = 0; string who = "";
            for (int i = 0; i < seen.Count; i++)
            {
                var p = seen[i];
                int n = seen.Count(o => (o - p).magnitude < KnotReach);
                if (n <= knot) continue;
                knot = n;
                who = string.Join(", ", Enumerable.Range(0, seen.Count).Where(j => (seen[j] - p).magnitude < KnotReach).Select(j => what[j]));
            }
            return (knot, doors.Count == 0 ? 0 : doors.Values.Max(), who);
        }

        /// <summary>#208 (user, 2026-11-07): at dawn 7-8 people knot up in the village and 4 at the camp's tent door. Samples 06:18-06:36 every
        /// 3 min over 5 days with the living land on, logs the worst knot and door, and shoots 06:27.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator DawnKnotAsSeen([Values(0, 1, 2)] int stage)
        {
            UseLivingLand();
            bool village = stage > 0;
            string name = stage == 0 ? "camp" : stage == 1 ? "village" : "grown";
            if (village) yield return Village(stage == 1 ? 14f : 30f);
            else
            {
                yield return OpenSlice(seed: Seed);
                ShowMeDirector.BubblesOn = false;
                Sim.CleanAll();
                yield return new WaitForSecondsRealtime(0.5f);
            }
            var pv = People;
            pv.HandDriven = true;
            int knot = 0, door = 0, samples = 0;
            float knotSum = 0f;
            string worstAt = "";
            try
            {
                for (int day = 0; day < 5; day++)
                {
                    int dayWorst = 0;
                    for (float h = 6.3f; h <= 6.601f; h += 0.05f)
                    {
                        pv.SetHour(h);
                        var c = CountSeen(pv);
                        samples++;
                        if (c.knot > knot) { knot = c.knot; worstAt = $"day {day} {h:0.00}h: {c.who}"; }
                        dayWorst = Mathf.Max(dayWorst, c.knot);
                        door = Mathf.Max(door, c.door);
                    }
                    knotSum += dayWorst;
                    SimLayoutSource.DebugSkipYears(0.09f);
                    pv.Tick(1f / 30f);
                }
                string say = $"[208b] {name} dawn 6.3-6.6 h: {samples} samples, worst knot {knot} ({worstAt}), mean of each day's worst {knotSum / 5f:0.0}, most at one door {door}, pop {Sim.State.population}, era {Sim.State.era}, year {Sim.State.Year:0.0}";
                Debug.Log(say);
                pv.SetHour(6.45f);
                for (int f = 0; f < 90; f++) pv.Tick(1f / 30f);
                pv.HandDriven = false;
                yield return Frames(2);
                yield return Shot($"208b-dawn-{name}-0627");
            }
            finally { pv.HandDriven = false; }
            AssertNoErrors("dawn knot");
        }

        // ---------------- #209: leaders round the label stack ----------------

        [UnityTest, Timeout(120000)]
        public IEnumerator NoLeaderCrossesTheLabelStack()
        {
            yield return OpenSlice(seed: 7531);
            ShowMeDirector.BubblesOn = false;
            MomentPlayer.DebugGrowVillage(30f);
            yield return Frames(3);
            SimLayoutSource.DebugSkipYears(25f);
            yield return Frames(4);
            Sim.CleanAll();
            PeopleView.DebugSetHour(19.5f);
            GlassVoice.DebugGather(10);
            yield return new WaitForSecondsRealtime(3f);
            var cards = PersonCardView.Instance;
            // Alwin first if this village has him (the user's card), then the most-tied people: the cards with the biggest stacks.
            var who = Sim.State.notables.Where(x => x.alive).OrderByDescending(x => x.name == "Alwin").ThenByDescending(x => Sim.RelationshipGraph(true, x.id).Count).Take(6).ToList();
            int leadersSeen = 0, crossed = 0, under = 0, overlap = 0, mostLeaders = -1;
            string first = null, shotOf = null;
            foreach (var n in who)
            {
                if (!cards.Open(n.id, true)) continue;
                yield return new WaitForSecondsRealtime(1.2f);
                PersonCardView.DebugRoutes = new List<string>();
                yield return null;
                yield return null;
                var routes = PersonCardView.DebugRoutes; PersonCardView.DebugRoutes = null;
                var root = cards.CardRoot.panel.visualTree;
                var shown = root.Query<GlassTag>().ToList().Where(t => t.name.StartsWith("pc-tie-") && t.resolvedStyle.display == DisplayStyle.Flex).Select(t => t.worldBound).ToList();
                var leaders = cards.Leaders.ToList();
                leadersSeen += leaders.Count;
                foreach (var l in leaders)
                {
                    var legs = new List<(Vector2 a, Vector2 b)>();
                    var pts = new List<Vector2> { new(l.ax, l.ay) };
                    if (l.bends) pts.Add(new Vector2(l.vx, l.vy));
                    if (l.twice) pts.Add(new Vector2(l.wx, l.wy));
                    if (l.thrice) pts.Add(new Vector2(l.ux, l.uy));
                    pts.Add(new Vector2(l.bx, l.by));
                    for (int i = 0; i + 1 < pts.Count; i++) legs.Add((pts[i], pts[i + 1]));
                    var start = pts[0];
                    bool ownSeen = false;
                    foreach (var r in shown)
                    {
                        bool mine = new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f).Contains(start);
                        var box = new LabelBox(r.center.x, r.center.y, r.width, r.height);
                        for (int i = 0; i < legs.Count; i++)
                        {
                            if (mine && i == 0) { if (!ownSeen) { ownSeen = true; continue; } overlap++; continue; } // the first leg leaves its own label's edge (a second label there overlaps it: a layout fault, not a route)
                            if (i == legs.Count - 1 && r.Contains(legs[i].b)) { under++; continue; } // the person stands under that label: no way round it (not a stack)
                            if (!MarkerLayout.Crosses(legs[i].a.x, legs[i].a.y, legs[i].b.x, legs[i].b.y, box, mine ? -1f : 1f)) continue;
                            crossed++;
                            first ??= $"{n.name}: leg {i} {legs[i].a} -> {legs[i].b} crosses the label at {r}";
                        }
                    }
                }
                Debug.Log($"[209] {n.name} routes: {string.Join(" || ", routes.Take(4))} ; shown {string.Join(" ", shown.Select(r => $"[{r.center.x:0},{r.center.y:0} {r.width:0}x{r.height:0}]"))} ; leaders {string.Join(" ", leaders.Select(l => $"({l.ax:0},{l.ay:0})->({l.bx:0},{l.by:0})"))}");
                Debug.Log($"[209] {n.name}: {shown.Count} labels, {leaders.Count} leaders, {string.Join("; ", leaders.Select(l => l.thrice ? "4 legs" : l.twice ? "3 legs" : l.bends ? "2 legs" : "straight"))}");
                if (leaders.Count > mostLeaders)
                {
                    mostLeaders = leaders.Count;
                    shotOf = n.name;
                    yield return Shot("209-leaders-village");
                }
            }
            Debug.Log($"[209] {who.Count} cards, {leadersSeen} leaders, {crossed} crossings, {under} ending under another label, {overlap} starting inside an overlapping label; shot of {shotOf}");
            Assert.AreEqual(0, crossed, first);
            AssertNoErrors("leaders");
        }
    }
}
