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
                // somebody stands fishing, 10 frames running (they settle on their spots); #867: a fisher may come from the far woods (3.6 u,
                // ~15 s), so the wait is on the condition, up to 40 s (it was 900 frames)
                for (float waited = 0f; waited < 40f && steady < 10; waited += Time.unscaledDeltaTime)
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
                    // #429 (B16.b): a camp spearer wades knee-deep into the shallows by design (SpearFishingView.WadeStand, 0.14 u out), and
                    // walks out of them when the next block is the line: the dry-ground rule is the line fisher's, standing at the line
                    if (!InTheShallowsAt(pv, f)) Assert.IsFalse(PondShore.IsWet(Sim, f.x, f.y), $"step {step}: the fisher at ({f.x:0.00},{f.y:0.00}) stands on dry ground ({WhoStandsAt(pv, f)})");
                    Assert.LessOrEqual(NearestWater(Sim, f.x, f.y), 0.3f, $"step {step}: within 0.3 u of open water ({WhoStandsAt(pv, f)}; pond cells {Sim.EcoPondCells})"); // #867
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
