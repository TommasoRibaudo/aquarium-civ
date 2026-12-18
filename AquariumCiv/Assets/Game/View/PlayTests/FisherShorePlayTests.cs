using System.Collections;
using System.Linq;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #495: the fisher stands on dry ground at the edge of the water that is drawn, as the pond grows step by step (the "Pond +1 step"
    /// cheat), and nobody fishes while there is no open water. #989: the fishers come by themselves; whoever comes is judged.
    /// </summary>
    [Category("Fishing")]
    public class FisherShorePlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;

        static float NearestWater(SimCore sim, float x, float z)
        {
            float best = float.MaxValue;
            for (int c = 0; c < EcoLand.N; c++)
                if (sim.EcoCoverAt(c) == EcoCover.Water) best = Mathf.Min(best, AquariumCiv.Sim.Settle.Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), x, z));
            return best;
        }

        static Vector2 NearestWaterPoint(SimCore sim, float x, float z)
        {
            float best = float.MaxValue; var at = new Vector2(x, z);
            for (int c = 0; c < EcoLand.N; c++)
                if (sim.EcoCoverAt(c) == EcoCover.Water)
                {
                    float d = AquariumCiv.Sim.Settle.Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), x, z);
                    if (d < best) { best = d; at = new Vector2(SiteMap.CXc(c), SiteMap.CZc(c)); }
                }
            return at;
        }

        static string DebugFacingOf(PeopleView pv, PersonRef who) => pv.DebugSpotOf(who);

        /// <summary>#867: which fisher stands at <paramref name="at"/>, what they do and where (place, plan, stand, drawn).</summary>
        static string WhoStandsAt(PeopleView pv, Vector2 at)
        {
            foreach (var a in pv.Activities)
                if (a.kind == ActivityKind.Fish && pv.TryGetDollPosition(a.who, out var p) && (p - at).sqrMagnitude < 0.02f * 0.02f)
                    return $"{a.who} {a.kind}@{a.place.kind} from {a.from.kind} slot {a.slot} moving {a.moving} walking {pv.IsWalking(a.who)}: {pv.DebugSpotOf(a.who)}";
            return "nobody found there";
        }

        /// <summary>#429 (B16.b): is the fisher at <paramref name="at"/> in the shallows by design? A spearer wades knee-deep, and a fisher whose
        /// spear block just ended walks out of the water to the line's stand on the shore (still walking: not standing at the line yet).</summary>
        static bool InTheShallowsAt(PeopleView pv, Vector2 at)
        {
            foreach (var a in pv.Activities)
                if (a.kind == ActivityKind.Fish && pv.TryGetDollPosition(a.who, out var p) && (p - at).sqrMagnitude < 0.02f * 0.02f)
                    return a.prop == AquariumCiv.Life.Prop.Spear || pv.IsWalking(a.who);
            return false;
        }

        static int Fishers(PeopleView pv, List<Vector2> feet)
        {
            var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
            pv.StandingNow(who, xs, zs);
            feet.Clear();
            foreach (var a in pv.Activities)
            {
                if (a.kind != ActivityKind.Fish || a.moving || a.enRoute) continue;
                int i = who.FindIndex(w => w.Key == a.who.Key);
                if (i < 0) continue;
                var at = new Vector2(xs[i], zs[i]);
                if (pv.IsWalking(a.who) && NearestWater(GameClock.Instance.Sim, at.x, at.y) > 0.3f) continue; // #867: one still walking over (from the far woods: 3.6 u, ~15 s) isn't fishing yet
                feet.Add(at);
            }
            return feet.Count;
        }

        /// <summary>#989 (tests watch life): the pond grows in four steps (the "Pond +1 step" cheat: the land, not the people) and each step
        /// lives a quarter of a view day as played, nothing forced (no DebugBiteNow, no ClearLive). Whichever fishers come are judged: on dry
        /// ground (a spearer wades by design), within 0.3 u of the water, facing it. How many came at each step is logged.</summary>
        [UnityTest, Timeout(1200000), Explicit("fails on dev (#990): it judges a fisher against the nearest water cell's centre; on a notch of the shore that is the cell beside them (84 degrees off when they face the water ahead), so a little turn reads as facing away; rewrite to judge the water ahead of them (#956)")]
        public IEnumerator TheFisherFollowsTheGrowingPond_OnDryGround_AndNoneWithoutWater()
        {
            yield return OpenBoxAsPlayed(BoxStage.Fresh, seed: 4242);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            var pv = PeopleView.Find();
            var feet = new List<Vector2>();
            PeopleView.DebugSetHour(10f);
            yield return Frames(30);
            Assert.AreEqual(0, Sim.EcoPondCells, "no pond yet");
            Assert.AreEqual(0, Fishers(pv, feet), "nobody fishes with no open water");
            Assert.IsFalse(Sim.FishingWater);

            StringAssert.Contains("broke the surface", EcoDebug.WaterBreaksNow());
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(LifeSpecies.Ducks), 0, "the ducks placed");
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(LifeSpecies.Fish), 0, "the fish placed");
            Assert.IsTrue(Sim.FishingWater);

            int prev = 0, checks = 0;
            var bad = new List<string>(); var seen = new List<string>();
            for (int step = 0; step < 4; step++)
            {
                if (step > 0) StringAssert.Contains("pond grew", EcoDebug.PondStep());
                yield return Frames(20);
                int steady = 0, judged = 0, most = 0, frame = 0, st = step;
                yield return WatchDays(0.25f, v =>
                {
                    int n = Fishers(v, feet);
                    most = Mathf.Max(most, n);
                    // a fisher settles on their spot over a few frames: judge the ones that stood fishing 10 frames running, every 30th frame
                    steady = n > 0 && feet.TrueForAll(f => NearestWater(Sim, f.x, f.y) <= 0.3f) ? steady + 1 : 0;
                    if (steady < 10 || ++frame % 30 != 0) return true;
                    foreach (var f in feet)
                    {
                        // #429 (B16.b): a camp spearer wades knee-deep into the shallows by design (SpearFishingView.WadeStand)
                        if (!InTheShallowsAt(v, f) && PondShore.IsWet(Sim, f.x, f.y) && bad.Count < 8) bad.Add($"step {st}: wet feet at ({f.x:0.00},{f.y:0.00}) ({WhoStandsAt(v, f)})");
                        judged++;
                    }
                    // #858 (feedback: a fisher faced away from the pond): every fisher on the shore faces the water (within 90 degrees of it)
                    foreach (var a in v.Activities)
                    {
                        if (a.kind != ActivityKind.Fish || a.moving || a.enRoute || v.IsWalking(a.who) || !v.TryGetDollPosition(a.who, out var at) || !v.TryGetDollFacing(a.who, out var fwd)) continue;
                        if (NearestWater(Sim, at.x, at.y) > 0.3f) continue; // still on the way over: only a fisher on the shore is judged
                        var toWater = NearestWaterPoint(Sim, at.x, at.y) - at;
                        if (toWater.sqrMagnitude < 1e-6f) continue;
                        float ang = Vector2.Angle(fwd, toWater);
                        if (ang >= 90f && bad.Count < 8) bad.Add($"step {st}: {a.who} at ({at.x:0.00},{at.y:0.00}) faces {ang:0} degrees off the water ({DebugFacingOf(v, a.who)})");
                    }
                    return true;
                });
                seen.Add($"step {step}: {Sim.EcoPondCells} cells, most fishers at once {most}, judged {judged}");
                checks += judged;
                Assert.GreaterOrEqual(Sim.EcoPondCells, prev, "the pond never shrinks");
                prev = Sim.EcoPondCells;
                if (most > 0) yield return Shot($"fisher_shore_{step}");
            }
            Debug.Log("[fisher shore] " + string.Join(" | ", seen));
            Assert.IsEmpty(bad, string.Join(" | ", bad));
            Assert.Greater(checks, 0, "the camp fished its pond at some point (the routine food work): " + string.Join(" | ", seen));
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
