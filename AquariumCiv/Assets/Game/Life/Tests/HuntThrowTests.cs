using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#362 B6: the hunt made watchable. The stalk's rhythm (seven creeping steps, the freezes the rabbit sits up on), the throw
    /// geometry (throw point 0.4 u from the rabbit, landing on it for a catch and past or beside it for a miss), the beats' lengths in real
    /// seconds, the spear's aftermath steps, and the rabbit standing still for the throw.</summary>
    public class HuntThrowTests
    {
        static readonly (float dx, float dz)[] Spots = { (0.9f, 0f), (-1.2f, 0.8f), (1.6f, -0.9f), (-0.4f, -1.3f), (2.2f, 0.6f), (0.2f, 1.4f), (-2f, -0.3f), (1f, 1.2f) };

        static (SimCore sim, RabbitHerd.Field field, LifePlanner planner) Herd(int seed = 7, int rabbits = 8)
        {
            var cfg = new SimConfig { ecology = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int i = 0; i < 12; i++) { var s = Spots[i % Spots.Length]; sim.DebugMistBig(sim.EcoGround.campX + s.dx, sim.EcoGround.campZ + s.dz); sim.Advance(1.0 / 12); }
            sim.DebugAddRabbits(rabbits);
            foreach (var n in sim.State.notables.Where(x => x.alive && x.age >= 16f && x.age < sim.Config.retireAge && x.job != JobType.Toolmaker))
                sim.DebugSetJob(n, JobType.Hunter);
            var field = new RabbitHerd.Field();
            sim.EcoRabbitsRefresh(field);
            field.Sync(sim.EcoRabbitsShown());
            return (sim, field, new LifePlanner(sim) { Rabbits = field });
        }

        static List<HuntPlan> Plans((SimCore sim, RabbitHerd.Field field, LifePlanner planner) s, int days = 40)
        {
            var all = new List<HuntPlan>();
            for (int i = 0; i < days; i++) all.AddRange(s.planner.HuntsOn(s.sim.State.month + i));
            return all;
        }

        [Test]
        public void Stalk_IsSevenCreepingSteps_AndFreezesWhenTheRabbitSitsUp()
        {
            const float a = 1.1f, b = 0.9f;
            float total = HuntStalk.Duration(a, b);
            Assert.AreEqual(7 * 1.2f + 2.0f, total, 1e-4f);
            Assert.AreEqual(0f, HuntStalk.Sample(0f, a, b).fraction, 1e-5f);
            Assert.AreEqual(1f, HuntStalk.Sample(total, a, b).fraction, 1e-5f);
            Assert.AreEqual(1f, HuntStalk.Sample(total + 5f, a, b).fraction, 1e-5f, "past the end it waits at the throw point");
            float prev = 0f; int stepsSeen = 0, freezeFrames = 0;
            for (float s = 0f; s <= total; s += 0.05f)
            {
                var n = HuntStalk.Sample(s, a, b);
                Assert.GreaterOrEqual(n.fraction, prev - 1e-5f, "never backs up");
                if (n.move == HuntStalk.Move.Freeze) { freezeFrames++; Assert.AreEqual(prev, n.fraction, 1e-5f, "frozen: not a step"); }
                prev = n.fraction;
                if (n.move == HuntStalk.Move.Step) stepsSeen = Math.Max(stepsSeen, n.step + 1);
            }
            Assert.AreEqual(7, stepsSeen);
            Assert.AreEqual((a + b) / 0.05f, freezeFrames, 4f, "the two freezes, as long as planned");
            Assert.IsTrue(HuntStalk.RabbitUp(3.6f + 0.5f, a, b), "the rabbit sits up in the first freeze (after the third step's still)");
            Assert.IsFalse(HuntStalk.RabbitUp(0.2f, a, b));
        }

        static HuntPlan FirstThrow((SimCore sim, RabbitHerd.Field field, LifePlanner planner) s) => Plans(s).First(p => p.TryStep(HuntPhase.Strike, out _));
        static LifePlanner.SeenRabbit Seen(int id, float x, float z, bool hopping = false) => new() { id = id, x = x, z = z, hopping = hopping };

        [Test] // #1078
        public void LateAim_TakesTheClosestRabbit_WhereItIsDrawn_AndThenKeepsIt()
        {
            var s = Herd(); var plan = FirstThrow(s); bool hit = plan.catches;
            float sx = plan.stalkX, sz = plan.stalkZ;
            Assert.IsTrue(s.planner.AimHunt(plan, 0, new[] { Seen(901, sx + 1.1f, sz), Seen(902, sx, sz + 0.8f) }));
            Assert.AreEqual(902, plan.rabbitId, "the stalk goes for the closest");
            float strike = plan.strikeStart;
            Assert.IsTrue(s.planner.AimHunt(plan, 1, new[] { Seen(901, plan.lungeX + 0.3f, plan.lungeZ), Seen(902, plan.lungeX, plan.lungeZ + 0.6f) }));
            Assert.AreEqual(901, plan.rabbitId, "the throw goes for the closest");
            Assert.AreEqual(plan.lungeX + 0.3f, plan.targetX, 1e-4f); Assert.AreEqual(plan.lungeZ, plan.targetZ, 1e-4f);
            Assert.AreEqual(strike, plan.strikeStart, 1e-4f, "the moment stays the plan's");
            Assert.AreEqual(hit, plan.catches, "and so does the hit or the miss");
            Assert.AreEqual(hit ? 0f : 0.2f, Dist(plan.landX, plan.landZ, plan.targetX, plan.targetZ), hit ? 0.02f : 0.15f, "the spear comes down at it");
            Assert.IsFalse(s.planner.AimHunt(plan, 1, new[] { Seen(903, plan.lungeX + 0.1f, plan.lungeZ) }), "no switching once the wind-up has started");
            Assert.AreEqual(901, plan.rabbitId);
        }

        [Test] // #1078
        public void LateAim_NobodyInReach_NoThrow_AndHeWalksHome()
        {
            var s = Herd(); var plan = FirstThrow(s);
            s.planner.AimHunt(plan, 0, new LifePlanner.SeenRabbit[0]);
            Assert.IsFalse(s.planner.AimHunt(plan, 1, new[] { Seen(901, plan.lungeX + LifePlanner.ThrowReach + 0.1f, plan.lungeZ) }));
            Assert.IsTrue(plan.gaveUp); Assert.IsFalse(plan.catches); Assert.IsNull(plan.retry);
            Assert.IsFalse(plan.TryStep(HuntPhase.Strike, out _), "no throw");
            Assert.IsTrue(plan.TryStep(HuntPhase.WalkBack, out _), "he walks home");
            for (int i = 1; i < plan.steps.Count; i++) Assert.AreEqual(plan.steps[i - 1].end, plan.steps[i].start, 1e-3f, "no gap between the beats");
        }

        [Test] // #1078
        public void LateAim_PassesOverAHiddenHopOnlyForOneAboutAsNear()
        {
            var s = Herd(); var plan = FirstThrow(s);
            s.planner.AimHunt(plan, 0, new LifePlanner.SeenRabbit[0]);
            s.planner.AimHunt(plan, 1, new[] { Seen(901, plan.lungeX + 0.30f, plan.lungeZ, true), Seen(902, plan.lungeX + 0.36f, plan.lungeZ) });
            Assert.AreEqual(902, plan.rabbitId, "the one that is still, about as near");
        }

        /// <summary>#1092 (owner: "when it's too close, poke it instead of throwing"): the spear stays in his hand to the end, a catch is lifted from it,
        /// and after a miss there is no spear to fetch.</summary>
        [Test]
        public void TooNearForAThrow_HeStabs_AndKeepsTheSpear()
        {
            var s = Herd(); bool sawCatch = false, sawMiss = false, sawRetry = false;
            for (int i0 = 0; i0 < 40; i0++) // day by day: the planner keeps only the last days
            foreach (var plan in s.planner.HuntsOn(s.sim.State.month + i0).Where(p => !p.IsRetry && p.TryStep(HuntPhase.Strike, out _)).ToList())
            {
                bool hit = plan.catches;
                s.planner.AimHunt(plan, 0, new LifePlanner.SeenRabbit[0]);
                Assert.IsTrue(s.planner.AimHunt(plan, 1, new[] { Seen(901 + plan.index, plan.lungeX + 0.18f, plan.lungeZ) }));
                Assert.IsTrue(plan.pokes);
                Assert.IsTrue(plan.TryStep(HuntPhase.Strike, out var strike));
                Assert.AreEqual(HuntTiming.PokeSeconds, LifeClock.RealSecondsBetween(strike.start, strike.end), 0.08f);
                Assert.AreEqual(HuntTiming.PokeAt, LifeClock.RealSecondsBetween(strike.start, plan.resolveHour), 0.08f, "settled as the point goes in");
                Assert.AreEqual(hit ? 0f : HuntTiming.PokeMissSide, Dist(plan.landX, plan.landZ, plan.targetX, plan.targetZ), 1e-3f);
                var after = plan.steps.Select(x => x.phase).ToList(); after = after.Skip(after.IndexOf(HuntPhase.Strike) + 1).ToList();
                Assert.IsFalse(after.Contains(HuntPhase.FetchSpear) || after.Contains(HuntPhase.PullSpear), "no spear to fetch");
                if (hit) { sawCatch = true; Assert.AreEqual(HuntPhase.ToCatch, after[0]); Assert.AreEqual(HuntPhase.PickUp, after[1]); }
                else
                {
                    sawMiss = true;
                    Assert.IsTrue(plan.TryStep(HuntPhase.Bolt, out var bolt)); Assert.AreEqual(Prop.Spear, bolt.prop);
                    if (plan.retry != null)
                    {
                        sawRetry = true;
                        Assert.AreEqual(bolt.end, plan.retry.start, 1e-4f, "the second try goes on from there");
                        Assert.AreEqual(plan.lungeX, plan.retry.steps[0].x0, 1e-4f); Assert.AreEqual(plan.lungeZ, plan.retry.steps[0].z0, 1e-4f);
                    }
                    else Assert.IsTrue(after.Contains(HuntPhase.WalkBack), "he walks home with it");
                }
                for (int i = 1; i < plan.steps.Count; i++) Assert.AreEqual(plan.steps[i - 1].end, plan.steps[i].start, 1e-3f, "no gap between the beats");
            }
            Assert.IsTrue(sawCatch && sawMiss, "both ends"); TestContext.WriteLine("a second try after a poke: " + sawRetry);
        }

        [Test]
        public void Throw_TimingsAddUp()
        {
            Assert.AreEqual(HuntTiming.RiseSeconds + HuntTiming.AimSeconds + 0.05f, HuntTiming.ReleaseAt, 1e-5f);
            Assert.AreEqual(HuntTiming.ReleaseAt + HuntTiming.FlightSeconds, HuntTiming.LandAt, 1e-5f);
            Assert.GreaterOrEqual(HuntTiming.AimSeconds, 0.3f, "the aim is held (P8)");
            Assert.AreEqual(0.45f, HuntTiming.FlightSeconds, 1e-5f, "slower than real, so the eye can follow");
            Assert.Greater(HuntTiming.StrikeSeconds, HuntTiming.LandAt + 0.1f, "a hold follows the landing");
        }

        [Test]
        public void EveryHunt_ThrowsFromThePointAndLandsWhereTheCatchOrMissSays()
        {
            var s = Herd();
            var plans = Plans(s);
            Assert.GreaterOrEqual(plans.Count, 6, "enough hunts to look at");
            int catches = 0, misses = 0;
            foreach (var p in plans)
            {
                float stalkLen = Dist(p.stalkX, p.stalkZ, p.targetX, p.targetZ), throwLen = Dist(p.lungeX, p.lungeZ, p.targetX, p.targetZ);
                Assert.LessOrEqual(stalkLen, HuntTiming.StalkRange + 1e-3f);
                Assert.Less(throwLen, stalkLen, "the throw point is nearer the rabbit than the stalk's start");
                if (stalkLen > HuntTiming.StalkRange - 0.01f) Assert.AreEqual(HuntTiming.ThrowRange, throwLen, 0.02f, "0.4 u from the rabbit, not the old 0.125 lunge");
                float land = Dist(p.landX, p.landZ, p.targetX, p.targetZ);
                if (p.catches) { catches++; Assert.AreEqual(0f, land, 1e-4f, "a catch: the spear lands in the rabbit"); }
                else { misses++; Assert.GreaterOrEqual(land, 0.1f, "a miss lands clear of the rabbit"); Assert.LessOrEqual(land, 0.3f); }
                Assert.AreEqual(HuntTiming.StandOff, Dist(p.standX, p.standZ, p.landX, p.landZ), 1e-3f, "the hunter stands a step short of the spear or the catch");
            }
            Assert.Greater(catches, 0); Assert.Greater(misses, 0);
        }

        [Test]
        public void TheStrike_LastsItsBeatInRealSeconds_AndResolvesAtTheLanding()
        {
            var s = Herd();
            foreach (var p in Plans(s))
            {
                var strike = p.steps.First(x => x.phase == HuntPhase.Strike);
                Assert.AreEqual(HuntTiming.StrikeSeconds, LifeClock.RealSecondsBetween(strike.start, strike.end), 0.08f, "the beat fits its step at any hour");
                Assert.AreEqual(HuntTiming.LandAt, LifeClock.RealSecondsBetween(strike.start, p.resolveHour), 0.08f, "the sim settles as the spear comes down");
                Assert.AreEqual(HuntTiming.ReleaseAt, LifeClock.RealSecondsBetween(strike.start, p.releaseHour), 0.08f);
                var stalk = p.steps.First(x => x.phase == HuntPhase.Stalk);
                Assert.AreEqual(p.StalkSeconds, LifeClock.RealSecondsBetween(stalk.start, stalk.end), 0.1f);
                Assert.AreEqual(p.strikeStart, strike.start, 1e-4f);
            }
        }

        [Test]
        public void TheRabbit_StandsStillThroughTheThrow()
        {
            var s = Herd();
            foreach (var p in Plans(s))
            {
                double t0 = HuntClock.FieldSeconds(p.day, p.strikeStart);
                for (float dt = 0f; dt <= HuntTiming.StrikeSeconds; dt += 0.25f)
                    Assert.AreNotEqual(RabbitAct.Hop, s.field.Sample(p.rabbitId, t0 + dt).act, $"hunt {p.index}: the rabbit hops {dt:0.00} s into the strike");
                s.field.PositionOf(p.rabbitId, t0, out float x, out float z);
                Assert.AreEqual(p.targetX, x, 1e-3f); Assert.AreEqual(p.targetZ, z, 1e-3f);
            }
        }

        [Test]
        public void AfterTheThrow_ACatchIsLiftedAndHeldUp_AMissPullsItsSpearOut()
        {
            var s = Herd();
            bool sawCatch = false, sawMiss = false;
            foreach (var p in Plans(s))
            {
                var ph = p.steps.Select(x => x.phase).ToList();
                int strike = ph.IndexOf(HuntPhase.Strike);
                if (p.catches)
                {
                    sawCatch = true;
                    // t3-hunt: a short CarryBack walk to the hold-up spot comes before the HoldUp (repeats collapse)
                    var after = ph.Skip(strike + 1).Take(7).ToList();
                    if (after.Count > 2 && after[2] == HuntPhase.CarryBack) after.RemoveAt(2);   // the walk to the hold-up spot (absent when the rabbit fell by the camp)
                    CollectionAssert.AreEqual(new[] { HuntPhase.ToCatch, HuntPhase.PickUp, HuntPhase.HoldUp, HuntPhase.CarryBack, HuntPhase.Skin, HuntPhase.Cook }, after.Take(6).ToList());
                    var hold = p.steps.First(x => x.phase == HuntPhase.HoldUp);
                    Assert.AreEqual((ActivityKind.HoldUp, Prop.Rabbit), (hold.kind, hold.prop));
                    Assert.AreEqual(HuntTiming.HoldUpSeconds, LifeClock.RealSecondsBetween(hold.start, hold.end), 0.1f);
                    var carry = p.steps.Where(x => x.phase == HuntPhase.CarryBack).OrderByDescending(x => Dist(x.x0, x.z0, x.x1, x.z1)).First();   // t3-hunt: the long walk home
                    float speed = Dist(carry.x0, carry.z0, carry.x1, carry.z1) / LifeClock.RealSecondsBetween(carry.start, carry.end);
                    float walk = LifePlanner.WalkSpeed / LifeClock.RealSecondsPerViewHour(carry.start);
                    Assert.Less(speed, walk * 0.95f, "a slow proud walk home, slower than a plain one");
                    // #574: parents hunt now, which adds plans; a walk home that crosses into the evening changes clock rate mid-walk (the pace is measured at its start), so the lower bound holds only where the rate is the same at both ends
                    if (Math.Abs(LifeClock.RealSecondsPerViewHour(carry.start) - LifeClock.RealSecondsPerViewHour(carry.end - 0.001f)) < 0.01f) Assert.Greater(speed, walk * 0.6f);
                    Assert.Greater(p.takeHour, p.steps.First(x => x.phase == HuntPhase.PickUp).start);
                }
                else
                {
                    sawMiss = true;
                    if (p.retry != null)   // #680: a missed throw that tries again ends at the pulled spear; the try walks home
                        CollectionAssert.AreEqual(new[] { HuntPhase.Bolt, HuntPhase.FetchSpear, HuntPhase.PullSpear }, ph.Skip(strike + 1).ToList());
                    else
                        CollectionAssert.AreEqual(new[] { HuntPhase.Bolt, HuntPhase.FetchSpear, HuntPhase.PullSpear, HuntPhase.WalkBack }, ph.Skip(strike + 1).Take(4).ToList());
                    var pull = p.steps.First(x => x.phase == HuntPhase.PullSpear);
                    Assert.IsTrue(pull.faceSpear, "he faces the spear");
                    Assert.Less(p.takeHour, pull.end);
                    Assert.Greater(p.takeHour, pull.start);
                }
                if (p.HasKid)
                {
                    Assert.AreEqual(p.catches, p.kidSteps.Any(x => x.phase == HuntPhase.KidCheer));
                    Assert.AreEqual(p.catches, p.kidSteps.Any(x => x.phase == HuntPhase.KidEscort), "the kid walks home beside the hunter after a catch");
                }
            }
            Assert.IsTrue(sawCatch && sawMiss);
        }

        /// <summary>#680: a hunter who misses tries once more before walking home: the miss is followed by a second walk-out, stalk and
        /// strike from where the spear was pulled out, before any walk back; the second try never tries a third time; the catches still
        /// keep to the day's allowance (half the surplus), and the kid who followed stays through the try.</summary>
        [Test]
        public void AMissedHunt_TriesOnceMore_BeforeWalkingHome_NeverAThirdTime()
        {
            var s = Herd(7, 12);
            int retries = 0, withKid = 0;
            for (int i = 0; i < 60; i++)
            {
                long day = s.sim.State.month + i;
                var plans = s.planner.HuntsOn(day);
                int allowed = (s.sim.HuntSurplus + 1) / 2;
                Assert.LessOrEqual(plans.Count(p => p.catches && !p.forced), Math.Max(allowed, 0) + 0, $"day {day}: the try counts against the day's catches");
                foreach (var p in plans)
                {
                    if (p.IsRetry)
                    {
                        Assert.IsNull(p.retry, "never a third throw");
                        Assert.AreSame(p, p.retryOf.retry);
                        Assert.IsFalse(p.retryOf.catches, "only after a miss");
                        continue;
                    }
                    if (p.retry == null) continue;
                    retries++;
                    var r = p.retry;
                    // the whole outing, the first throw then the try, in order
                    var all = p.steps.Concat(r.steps).Select(x => x.phase).ToList();
                    int s1 = all.IndexOf(HuntPhase.Strike), s2 = all.LastIndexOf(HuntPhase.Strike), back = all.IndexOf(HuntPhase.WalkBack);
                    Assert.AreEqual(2, all.Count(x => x == HuntPhase.Strike), "two throws, not three");
                    Assert.AreEqual(2, all.Count(x => x == HuntPhase.Stalk), "a second stalk");
                    Assert.Less(s1, s2);
                    Assert.Less(all.IndexOf(HuntPhase.PullSpear), all.LastIndexOf(HuntPhase.Stalk), "the spear is pulled out before the second stalk");
                    if (!r.catches) Assert.Greater(back, s2, "the walk home comes after the second throw"); else Assert.AreEqual(-1, back, "a catch is carried home");
                    Assert.IsFalse(p.steps.Any(x => x.phase is HuntPhase.WalkBack or HuntPhase.Return), "the first throw has no walk home");
                    Assert.AreEqual(p.end, r.start, 1e-4f, "the try follows the pulled spear without a gap");
                    Assert.AreEqual(HuntPhase.WalkOut, r.steps[0].phase, "the try starts with the spear in hand, from where it was pulled out");
                    Assert.AreEqual(p.standX, r.steps[0].x0, 1e-4f); Assert.AreEqual(p.standZ, r.steps[0].z0, 1e-4f);
                    Assert.AreEqual(Prop.Spear, r.steps[0].prop);
                    Assert.AreNotEqual(p.rabbitId, r.rabbitId, "after another rabbit (the first one bolted)");
                    Assert.Greater(r.resolveHour, p.resolveHour);
                    Assert.LessOrEqual(r.end, LifeClock.AfternoonEnd(LifeClock.SeasonOf(day)) + 0.5f + 1e-3f, "the afternoon had time");
                    if (p.HasKid)
                    {
                        withKid++;
                        Assert.AreEqual(p.kid, r.kid, "the kid stays with them");
                        Assert.IsFalse(p.kidSteps.Any(x => x.phase == HuntPhase.KidBack), "the kid doesn't go home after the miss");
                        Assert.AreEqual(p.end, p.kidSteps[p.kidSteps.Count - 1].end, 1e-4f, "the kid waits for the spear");
                        Assert.AreEqual(r.start, r.kidSteps[0].start, 1e-4f, "and goes on with the try");
                        Assert.IsTrue(r.kidSteps[0].hasXZ, "from where they stood");
                    }
                }
            }
            Assert.Greater(retries, 0, "some misses try again");
            TestContext.WriteLine($"retries {retries}, with a kid {withKid}");
        }

        [Test]
        public void NoSecondTry_WhenNoRabbitIsLeft_OrTheAfternoonIsOver()
        {
            for (int rabbits = 3; rabbits <= 12; rabbits += 3)
            {
                var s = Herd(7, rabbits);
                for (int i = 0; i < 60; i++)
                {
                    long day = s.sim.State.month + i;
                    var plans = s.planner.HuntsOn(day);
                    var ids = plans.Select(p => p.rabbitId).ToList();
                    Assert.AreEqual(ids.Count, ids.Distinct().Count(), $"day {day}: a rabbit is after one hunter at a time, tries included");
                    Assert.LessOrEqual(ids.Count, s.field.Alive.Count, $"day {day}: no more throws than rabbits on the field");
                    float limit = LifeClock.AfternoonEnd(LifeClock.SeasonOf(day)) + 0.5f;
                    foreach (var p in plans.Where(p => p.IsRetry))
                        Assert.LessOrEqual(p.end, limit + 1e-3f, $"day {day}: no second try that runs past the afternoon");
                }
            }
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void TheSecondTry_KeepsTheYearsCatchesNearTheBase()
        {
            int baseCatches = 0, withCatches = 0, baseThrows = 0, withThrows = 0;
            for (int seed = 1; seed <= 5; seed++)
                foreach (bool on in new[] { false, true })
                {
                    var s = Herd(seed, 12);
                    s.planner.HuntRetryOn = on;
                    int catches = 0, throws = 0;
                    for (int i = 0; i < 120; i++)
                    {
                        long day = s.sim.State.month + i;
                        int allowed = (s.sim.HuntSurplus + 1) / 2;
                        var plans = s.planner.HuntsOn(day);
                        int c = plans.Count(p => p.catches);
                        Assert.LessOrEqual(c, Math.Max(allowed, 0), $"seed {seed} day {day}: never more than the allowed catches, tries included");
                        catches += c; throws += plans.Count;
                    }
                    if (on) { withCatches += catches; withThrows += throws; } else { baseCatches += catches; baseThrows += throws; }
                }
            TestContext.WriteLine($"catches base {baseCatches} / with the try {withCatches}; throws base {baseThrows} / with {withThrows}");
            Assert.Greater(baseCatches, 0);
            Assert.GreaterOrEqual(withCatches, baseCatches * 0.9, "the try does not take food away");
            Assert.LessOrEqual(withCatches, baseCatches * 1.25 + 2, "and adds only a little: the day's allowed catches still cap it");
        }

        static float Dist(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return (float)Math.Sqrt(dx * dx + dz * dz); }
    }
}
