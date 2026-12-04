using System;
using System.Collections.Generic;
using System.Linq;
using ExpeditionLab;
using NUnit.Framework;

namespace ExpeditionLab.Tests
{
    /// <summary>#451's balance targets as checks on the recommended knobs (Knobs defaults).</summary>
    public class ExpeditionLabTests
    {
        const int N = 150;
        static readonly Dictionary<string, Batch> cache = new Dictionary<string, Batch>();

        static Batch Get(Profile p)
        {
            lock (cache)
            {
                if (!cache.TryGetValue(p.name, out var b)) cache[p.name] = b = Batch.Run(new Knobs(), p, N);
                return b;
            }
        }

        [Test]
        public void SameSeed_SameBox()
        {
            var k = new Knobs();
            var a = Box.Run(k, Profile.Regular, 42);
            var b = Box.Run(k, Profile.Regular, 42);
            Assert.That(b.trips.Count, Is.EqualTo(a.trips.Count));
            Assert.That(b.trips.Select(t => string.Join("+", t.items)), Is.EqualTo(a.trips.Select(t => string.Join("+", t.items))));
            var c = Box.Run(k, Profile.Regular, 43);
            Assert.That(c.trips.Select(t => string.Join("+", t.items)), Is.Not.EqualTo(a.trips.Select(t => string.Join("+", t.items))));
        }

        [Test]
        public void NobodyIsLost_EveryTripComesHome()
        {
            foreach (var p in Profile.All)
                foreach (var box in Get(p).boxes)
                {
                    Assert.That(box.notablesLost, Is.EqualTo(0));
                    foreach (var t in box.trips)
                    {
                        Assert.That(t.ret, Is.GreaterThan(t.send));
                        Assert.That(t.ret, Is.LessThanOrEqualTo(t.send + t.len + 1e-9), "an early return is never later than the planned one");
                    }
                }
        }

        [Test]
        public void EveryUniqueFind_ComesHomeOnce()
        {
            foreach (var box in Get(Profile.Hourly).boxes)
            {
                var uniques = box.trips.SelectMany(t => t.items).Where(i => i.Unique).ToList();
                Assert.That(uniques.Distinct().Count(), Is.EqualTo(uniques.Count));
            }
        }

        [Test]
        public void GearBonus_Diminishes_AndNeverPassesTheCap()
        {
            var k = new Knobs();
            double prev = 0, prevStep = double.MaxValue;
            for (int p = 1; p <= 30; p++)
            {
                double b = k.Bonus(p);
                Assert.That(b, Is.LessThan(k.bonusMax));
                Assert.That(b - prev, Is.LessThan(prevStep + 1e-12), "each point adds less than the last");
                prevStep = b - prev; prev = b;
            }
        }

        [Test]
        public void CheckingInMore_BarelyPays()
        {
            double ratio = Get(Profile.Hourly).FindsPerDay / Get(Profile.Regular).FindsPerDay;
            Assert.That(ratio, Is.LessThan(1.5), "an every-waking-hour player gets under 1.5× a 3-4 a day player");
            double keen = Get(Profile.Keen).FindsPerDay / Get(Profile.Regular).FindsPerDay;
            Assert.That(keen, Is.LessThan(1.15), "5 a day is about the same as 3-4 a day");
        }

        [Test]
        public void TwoCheckInsADay_IsNotPunished()
        {
            Assert.That(Get(Profile.Light).FindsPerDay / Get(Profile.Regular).FindsPerDay, Is.GreaterThan(0.65));
            Assert.That(Get(Profile.Light).Completion, Is.GreaterThan(0.6));
        }

        [Test]
        public void EarlyReturns_InTheBand()
        {
            foreach (var p in new[] { Profile.Light, Profile.Regular, Profile.Keen })
                Assert.That(Get(p).EarlyShare, Is.InRange(0.03, 0.15), p.name);
        }

        [Test]
        public void Rooms_OpenInOrder_AndAllBeforeThePeak()
        {
            var k = new Knobs();
            var reg = Get(Profile.Regular);
            foreach (var box in reg.boxes)
            {
                for (int r = 1; r < 8; r++)
                {
                    if (r == 4 || box.roomOpenH[r] < 0) continue;
                    Assert.That(box.roomOpenH[r], Is.GreaterThanOrEqualTo(box.roomOpenH[r - 1]), $"room {r} after room {r - 1}");
                }
            }
            for (int r = 0; r < 8; r++)
                Assert.That(reg.boxes.Count(b => b.roomOpenH[r] >= 0 && b.roomOpenH[r] < k.peakDay * 24) / (double)reg.boxes.Count, Is.GreaterThan(0.95), $"room {r}");
        }

        [Test]
        public void TheDoll_ComesHomeInTheVillage()
        {
            var k = new Knobs();
            var reg = Get(Profile.Regular);
            Assert.That(reg.boxes.Count(b => b.dollH >= 0 && b.dollH < k.townDay * 24) / (double)reg.boxes.Count, Is.GreaterThan(0.85));
        }

        [Test]
        public void NoRunaway_FindsPerTripDoNotClimbLate()
        {
            var (early, late) = Get(Profile.Keen).FindsEarlyLate();
            Assert.That(late, Is.LessThan(early * 1.3));
        }

        [Test]
        public void RegularPlayer_FindsMostButNotAll()
        {
            Assert.That(Get(Profile.Regular).Completion, Is.InRange(0.75, 0.97), "box 2 still has things to find");
        }
    
        // ---- research 34: party size is not the driver (owner, 2026-12-04); the hold is the upgrade

        static double TownFindsPerTrip(Batch b) => b.Trips.Where(t => t.send >= b.knobs.townDay * 24).Average(t => (double)t.Finds);

        [Test]
        public void PartySize_DoesNotDriveFinds()
        {
            var k1 = new Knobs { partyTown = 1 };
            var k3 = new Knobs { partyTown = 3 };
            foreach (var p in new[] { Profile.Light, Profile.Regular })
            {
                var b1 = Batch.Run(k1, p, N, 4000); var b3 = Batch.Run(k3, p, N, 4000);
                Assert.That(Math.Abs(b3.Completion - b1.Completion), Is.LessThan(0.04), $"{p.name}: a party of 3 finds about what one notable finds");
                Assert.That(TownFindsPerTrip(b3) / TownFindsPerTrip(b1), Is.LessThan(1.08), $"{p.name}: town finds per trip");
            }
        }

        [Test]
        public void Party_OnlyAddsALittleSafety_AndNoBagOrHealth()
        {
            var k = new Knobs();
            Assert.That(k.carryPerMember, Is.EqualTo(0));
            Assert.That(k.healthPerMember, Is.EqualTo(0));
            var lead = new Notable { trait = "clever" };
            var mate = new Notable { trait = "brave", hand = new Item { fg = 2 } };
            var solo = Party.Of(new[] { lead }, new Item[0], k.partyNeutral, k.partySafety);
            var three = Party.Of(new[] { lead, mate, mate }, new Item[0], k.partyNeutral, k.partySafety);
            Assert.That(three.fg + three.fi + three.sp, Is.EqualTo(solo.fg + solo.fi + solo.sp), "companions' traits and gear don't count on the rolls");
            Assert.That(three.saX - solo.saX, Is.EqualTo(k.partySafety), "a party adds one flat safety bonus, not per member");
            var e1 = Batch.Run(new Knobs { partyTown = 1 }, Profile.Regular, N, 4000).EarlyShare;
            var e3 = Batch.Run(new Knobs { partyTown = 3 }, Profile.Regular, N, 4000).EarlyShare;
            Assert.That(e3, Is.LessThanOrEqualTo(e1 + 0.005), "a party is a little safer");
            Assert.That(e1 - e3, Is.LessThan(0.03), "but only a little");
        }

        [Test]
        public void TheHold_IsThePowerJump()
        {
            var k = new Knobs();
            var none = k.NoUpgrades();
            foreach (var p in new[] { Profile.Light, Profile.Regular })
            {
                var up = Get(p); var flat = Batch.Run(none, p, N);
                Assert.That(up.Completion - flat.Completion, Is.GreaterThan(0.05), $"{p.name}: the hold lifts the box's finds");
                Assert.That(up.boxes.Average(b => (double)b.holdStepH.Count), Is.GreaterThan(k.holdCosts.Length - 0.2), $"{p.name}: the hold is built before the peak");
                foreach (var b in up.boxes)
                    foreach (var t in b.trips)
                        Assert.That(t.carry, Is.LessThanOrEqualTo(k.carryBase + k.holdCarryPerStep * k.holdCosts.Length + 1), "the bag grows only by the hold's steps (+1 twist tie)");
            }
        }

        [Test]
        public void TheHold_IsBuiltByTheHourOut_NotByTheTrip()
        {
            double Step1(Batch b) => Stat.Pct(b.boxes.Where(x => x.holdStepH.Count > 0).Select(x => x.holdStepH[0] / 24).ToList(), 0.5);
            double light = Step1(Get(Profile.Light)), reg = Step1(Get(Profile.Regular)), hourly = Step1(Get(Profile.Hourly));
            Assert.That(light - reg, Is.LessThan(1.0), "the 2-a-day player builds the first step within a day of the 3-4 a day player");
            Assert.That(reg - hourly, Is.LessThan(1.0), "checking in every hour doesn't build it much sooner");
        }

        [Test]
        public void Upgrades_DoNotRunAway_EvenStacked()
        {
            var k = new Knobs { townShipCarry = 2, townShipHealth = 1, mapPerHour = 0.1, mapMax = 3 };
            var reg = Batch.Run(k, Profile.Regular, N); var hr = Batch.Run(k, Profile.Hourly, N); var keen = Batch.Run(k, Profile.Keen, N);
            Assert.That(hr.FindsPerDay / reg.FindsPerDay, Is.LessThan(1.5), "chore");
            var (e, l) = keen.FindsEarlyLate();
            Assert.That(l, Is.LessThan(e * 1.3), "late trips don't outgrow early ones");
            Assert.That(reg.Completion, Is.LessThan(0.98), "box 2 still has things to find");
        }
}
}
