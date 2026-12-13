using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>P8 polish item 18 on a live box (EditMode, #823: was in OldPolishPlayTests on the scene, which stepped the people by hand
    /// too): #208 the dawn lane at 06:30 with staggered chores, and the verify run's kindling split in the open. The dawn knot as seen
    /// (a measurement and a shot) and #209's leader lines (UI) stay in OldPolishPlayTests.</summary>
    [Category("OldPolish")]
    public class OldPolishViewTests
    {
        const int Seed = 1234;
        GameObject go;
        SimCore sim;
        BoxView box;
        PeopleView pv;

        [TearDown]
        public void TearDown()
        {
            if (pv != null) pv.HandDriven = false;
            if (go != null) Object.DestroyImmediate(go);
            go = null; sim = null; box = null; pv = null;
        }

        void Village(float years, bool livingLand = false)
        {
            go = HeadlessBox.Slice(Seed, livingLand, out sim, out box, out pv);
            HeadlessBox.GrowVillage(go, years);
            HeadlessBox.Frames(pv, 3);
            sim.CleanAll();
            pv.SetHour(10f);
            HeadlessBox.Wait(pv, 0.5f);
        }

        void Town()
        {
            Village(14f);
            HeadlessBox.GrowVillage(go, 30f);
            HeadlessBox.Frames(pv, 3);
            HeadlessBox.NextEra(go);
            HeadlessBox.Frames(pv, 3);
            HeadlessBox.SkipYears(go, 10f);
            HeadlessBox.Frames(pv, 6);
            sim.CleanAll();
        }

        // ---------------- #208: the dawn lane ----------------

        /// <summary>Near enough to a door to count as standing at it, and the reach of a knot in the lane (box units).</summary>
        const float AtDoor = 0.2f, KnotReach = 0.25f;
        /// <summary>The worst knot by the homes at 05:54-07:36, measured in the Editor on the scene's version of this test with the chores as
        /// they were before #208 (LifePlanner.Day.cs at 1802801^, the same seeds and samples): Village 7 (mean of the daily worst 6.7), Town 7
        /// (6.7). Hidden dolls (indoors, asleep) do not count.</summary>
        const int KnotBeforeVillage = 9, KnotBeforeTown = 8; // #979: 9 and 8 (were 7, 7): the new centre moved the homes; the knots seen now are 8 and 7 (same stagger)

        /// <summary>Everyone out of doors by the homes now: the biggest bunch within <see cref="KnotReach"/> of one of them, and the most standing at one door.</summary>
        static (int knot, int door, string who) CountLane(PeopleView pv)
        {
            for (int f = 0; f < 75; f++) pv.Tick(1f / 30f);
            var was = new Dictionary<int, Vector2>();
            foreach (var a in pv.Activities) if (pv.TryGetDollPosition(a.who, out var w)) was[a.who.Key] = w;
            pv.Tick(1f / 30f);
            var lane = new List<Vector2>();
            var what = new List<string>();
            var doors = new Dictionary<Place, int>();
            foreach (var a in pv.Activities)
            {
                if (DollMotion.StyleOf(a.kind) == DollStyle.Hidden || !pv.TryGetDollTop(a.who, out _) || !pv.TryGetDollPosition(a.who, out var p)) continue; // indoors or asleep: not seen
                bool byHome = a.place.kind == PlaceKind.Home;
                if (byHome || a.moving) { lane.Add(p); what.Add($"{a.kind}{(a.moving ? "(walking)" : "")}@{a.place.kind}{a.place.buildingId}"); }
                if (!byHome || a.moving) continue;
                bool standing = was.TryGetValue(a.who.Key, out var then) && (p - then).magnitude < 0.0005f;
                if (standing && pv.Planner.Positions.TryGetPosition(a.place, out float dx, out float dz) && (p - new Vector2(dx, dz)).magnitude < AtDoor)
                {
                    doors.TryGetValue(a.place, out int n);
                    doors[a.place] = n + 1;
                }
            }
            int knot = 0; string who = "";
            for (int i = 0; i < lane.Count; i++)
            {
                var p = lane[i];
                int n = lane.Count(o => (o - p).magnitude < KnotReach);
                if (n <= knot) continue;
                knot = n;
                who = string.Join(", ", Enumerable.Range(0, lane.Count).Where(j => (lane[j] - p).magnitude < KnotReach).Select(j => what[j]));
            }
            return (knot, doors.Count == 0 ? 0 : doors.Values.Max(), who);
        }

        /// <summary>(The scene version also shot 06:30; shots are not tests, #817.)</summary>
        [Test]
        public void TheDawnLaneIsLooserAndTwoStillHoldTheDoor([Values(false, true)] bool town)
        {
            if (town) Town(); else Village(30f);
            pv.HandDriven = true;
            int knot = 0, door = 0, samples = 0;
            float knotSum = 0f;
            string worstAt = "";
            for (int day = 0; day < 3; day++)
            {
                int dayWorst = 0;
                for (float h = 5.9f; h <= 7.65f; h += 0.1f)
                {
                    pv.SetHour(h);
                    var c = CountLane(pv);
                    samples++;
                    if (c.knot > knot) { knot = c.knot; worstAt = $"day {day} {h:0.0}h: {c.who}"; }
                    dayWorst = Mathf.Max(dayWorst, c.knot);
                    door = Mathf.Max(door, c.door);
                }
                knotSum += dayWorst;
                HeadlessBox.SkipYears(go, 0.09f);
                pv.Tick(1f / 30f);
            }
            string say = $"[208] {(town ? "Town" : "Village")} dawn: {samples} samples, worst knot by the homes {knot} ({worstAt}), mean of each day's worst {knotSum / 3f:0.0}, most at one door {door}";
            Debug.Log(say);
            Assert.LessOrEqual(door, 2, "the door cap of 2 holds: " + say);
            int before = town ? KnotBeforeTown : KnotBeforeVillage;
            if (before > 0) Assert.Less(knot, before, "a smaller worst knot than before the stagger: " + say);
        }

        // ---------------- verify run 2026-11-07: kindling split in the open ----------------

        /// <summary>Kindling was split in the gap between two houses, under their roofs. Every doll chopping kindling (or stacking wood) at
        /// home, over the mornings of a winter and a spring week, stands clear of every other building's lot by the eaves' reach.</summary>
        [Test]
        public void KindlingIsSplitInTheOpen()
        {
            Village(30f, livingLand: true);
            // #651: no kindling is chopped before the land has a grown wild wood (the chore sits out), and the wild trees come only from the
            // Keeper's seeds (decisions 2026-11-14, #677 and #724): this box has none after 30 years, so the panel's "Wild tree away"
            // (EcoDebug.WildTrees(false), which needs a GameClock) plants one: the same call on this box.
            string planted = sim.DebugWildTrees(false, 1, (x, z, r) => box.FreeForProp(new Vector2(x, z), r));
            box.Refresh();
            StringAssert.Contains("away from the Keeper's tree", planted, "a grown wild tree for the kindling");
            Assert.IsTrue(sim.TreesGrow && sim.WoodsExist, "the land has a wood now");
            HeadlessBox.Frames(pv, 3);
            pv.HandDriven = true;
            int seen = 0, under = 0;
            string first = "";
            var lots = sim.Settlement.Lots.Where(l => !l.retired && !l.open && l.kind != LotKind.Farm && l.kind != LotKind.Pasture && l.kind != LotKind.Orchard).ToList();
            for (int day = 0; day < 8; day++)
            {
                for (float h = 6f; h <= 11f; h += 0.25f)
                {
                    pv.SetHour(h);
                    for (int f = 0; f < 45; f++) pv.Tick(1f / 30f);
                    foreach (var a in pv.Activities)
                    {
                        if (a.moving || a.place.kind != PlaceKind.Home || (a.kind != ActivityKind.ChopKindling && a.kind != ActivityKind.StackWood)) continue;
                        if (!pv.TryGetDollPosition(a.who, out var p)) continue;
                        if (pv.Camp != null && pv.Camp.Busy(a.who.Key)) continue; // #986: a camp scene has them elsewhere (BarnChores took a chopper to the barn beside their hut)
                        seen++;
                        foreach (var l in lots)
                        {
                            if (l.buildingId == a.place.buildingId) continue;
                            float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r);
                            float lx = p.x - l.x, lz = p.y - l.z, u = lx * c - lz * sn, v = lx * sn + lz * c;
                            if (Mathf.Abs(u) < l.w * 0.5f + 0.1f && Mathf.Abs(v) < l.d * 0.5f + 0.1f)
                            {
                                under++;
                                if (first == "") { var own = sim.Settlement.Lots.FirstOrDefault(o => o.buildingId == a.place.buildingId && !o.retired); pv.Planner.Positions.TryGetPosition(a.place, out float sx, out float sz); first = $"day {day} {h:0.00} h: {a.kind} at home {a.place.buildingId} ({p.x:0.00}, {p.y:0.00}) under lot {l.id} ({l.kind}, building {l.buildingId}, at ({l.x:0.00}, {l.z:0.00}) {l.w:0.00}x{l.d:0.00} yaw {l.yaw:0}); own lot " + (own == null ? "none" : $"{own.id} {own.kind} at ({own.x:0.00}, {own.z:0.00}) {own.w:0.00}x{own.d:0.00} yaw {own.yaw:0} open {own.open}") + $"; door spot ({sx:0.00}, {sz:0.00}); view: {pv.DebugSpotOf(a.who)}"; }
                                break;
                            }
                        }
                    }
                }
                HeadlessBox.SkipYears(go, day == 3 ? 0.25f : 0.03f); // a winter week, then a spring one
                pv.Tick(1f / 30f);
            }
            Debug.Log($"[kindling] {seen} chopper samples, {under} under another building's eaves. {first}");
            Assert.Greater(seen, 10, "somebody split kindling at home");
            Assert.AreEqual(0, under, first);
        }
    }
}
