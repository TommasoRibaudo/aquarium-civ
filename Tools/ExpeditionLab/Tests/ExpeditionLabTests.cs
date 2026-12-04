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
    }
}
