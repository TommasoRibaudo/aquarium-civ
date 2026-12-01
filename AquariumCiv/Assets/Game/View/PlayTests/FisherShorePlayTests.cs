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
    /// cheat), and nobody fishes while there is no open water.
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

        static int Fishers(PeopleView pv, List<Vector2> feet)
        {
            var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
            pv.StandingNow(who, xs, zs);
            feet.Clear();
            foreach (var a in pv.Activities)
            {
                if (a.kind != ActivityKind.Fish || a.moving || a.enRoute) continue;
                int i = who.FindIndex(w => w.Key == a.who.Key);
                if (i >= 0) feet.Add(new Vector2(xs[i], zs[i]));
            }
            return feet.Count;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheFisherFollowsTheGrowingPond_OnDryGround_AndNoneWithoutWater()
        {
            UseLivingLand();
            yield return OpenSlice(seed: 4242);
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
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 20f);
            PeopleView.DebugSetHour(10f);
            // the first-water moment sends everyone to look ("Inspect") for ~40 s and outranks the cheat's fishers (fb5 pass: all five Inspect at 10.4 h)
            yield return WaitAtMost(() => FirstWaterView.Instance == null || !FirstWaterView.Instance.Playing, 90f);
            PeopleView.DebugSetHour(10f);
            Assert.IsTrue(Sim.FishingWater);

            int prev = 0, checks = 0;
            for (int step = 0; step < 4; step++)
            {
                if (step > 0) StringAssert.Contains("pond grew", EcoDebug.PondStep());
                yield return Frames(20);
                pv.Planner.ClearLive();
                FishingView.DebugBiteNow(); // sends fishers if none are free
                int steady = 0;
                for (int fr = 0; fr < 900 && steady < 10; fr++) // somebody stands fishing, 10 frames running (they settle on their spots)
                {
                    yield return null;
                    steady = Fishers(pv, feet) > 0 && feet.TrueForAll(f => NearestWater(Sim, f.x, f.y) <= 0.3f) ? steady + 1 : 0;
                }
                var doing = string.Join(" ", System.Linq.Enumerable.Select(pv.Activities, q => q.kind.ToString() + (q.moving ? ">" : "") + (q.enRoute ? "r" : "")));
                var settled = new List<Vector2>(feet); // the feet that stood fishing steadily: a fisher who starts this very frame may still be walking over
                Assert.Greater(Fishers(pv, feet), 0, "step " + step + ": somebody fishes (" + Sim.EcoPondCells + " cells; hour " + pv.Now.hour.ToString("0.0") + "; FishingWater " + Sim.FishingWater + "; doing: " + doing + ")");
                // #858 (feedback: a fisher faced away from the pond): every fisher on the shore faces the water (within 90 degrees of it)
                foreach (var a in pv.Activities)
                {
                    if (a.kind != ActivityKind.Fish || a.moving || a.enRoute || pv.IsWalking(a.who) || !pv.TryGetDollPosition(a.who, out var at) || !pv.TryGetDollFacing(a.who, out var fwd)) continue;
                    if (NearestWater(Sim, at.x, at.y) > 0.3f) continue; // still on the way over: only a fisher on the shore is judged
                    var toWater = NearestWaterPoint(Sim, at.x, at.y) - at;
                    if (toWater.sqrMagnitude < 1e-6f) continue;
                    float ang = Vector2.Angle(fwd, toWater);
                    Assert.Less(ang, 90f, $"step {step}: {a.who} fishing at ({at.x:0.00},{at.y:0.00}) faces {ang:0} degrees off the water ({DebugFacingOf(pv, a.who)})");
                }
                foreach (var f in settled)
                {
                    Assert.IsFalse(PondShore.IsWet(Sim, f.x, f.y), $"step {step}: the fisher at ({f.x:0.00},{f.y:0.00}) stands on dry ground");
                    Assert.LessOrEqual(NearestWater(Sim, f.x, f.y), 0.3f, $"step {step}: within 0.3 u of open water");
                    checks++;
                }
                Assert.GreaterOrEqual(Sim.EcoPondCells, prev, "the pond never shrinks");
                prev = Sim.EcoPondCells;
                yield return Shot($"fisher_shore_{step}");
            }
            Assert.Greater(checks, 0);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
