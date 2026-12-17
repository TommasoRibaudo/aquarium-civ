using AquariumCiv.Life;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1008, the day clock (people-and-narrator §B1): the village keeps its own time, and no day plays twice.</summary>
    public class DayClockTests
    {
        const double Month = 1.0 / 12.0; // StepHours at one game year a real hour

        [Test]
        public void ANewBoxOpensInTheMorning()
        {
            var t = LifeClock.VillageTime(0, Month);
            Assert.AreEqual(0, t.day);
            Assert.AreEqual(LifeClock.NewBoxHour, t.hour, 1e-3f);
        }

        [Test]
        public void EachMonthStartsAtTheSameHour_OnItsOwnDay()
        {
            for (int m = 1; m < 40; m++)
            {
                var t = LifeClock.VillageTime(m * Month, Month);
                Assert.AreEqual(m, t.day, "month " + m + " is view day " + m + " (seasons read the day as the month)");
                Assert.AreEqual(LifeClock.NewBoxHour, t.hour, 2e-3f, "month " + m);
            }
        }

        [Test]
        public void TheClockRunsAtTheViewsPace_NightIncluded()
        {
            // A third of a month on: 100 real seconds after 09:00 on the uneven clock.
            var t = LifeClock.VillageTime(Month / 3.0, Month);
            var want = LifeClock.Advance(new ViewTime(0, LifeClock.NewBoxHour), LifeClock.RealSecondsPerDay / 3f);
            Assert.AreEqual(want.day, t.day);
            Assert.AreEqual(want.hour, t.hour, 2e-3f);
            // The last stretch of a month is that night, on the next day's number.
            var night = LifeClock.VillageTime(Month * 0.8, Month); // 240 s + 77 s: 17 s past midnight
            Assert.AreEqual(1, night.day);
            Assert.Less(night.hour, LifeClock.Dawn);
        }

        [Test]
        public void TheVillagesClockNeverGoesBack()
        {
            double last = -1;
            for (int i = 0; i < 2000; i++)
            {
                double s = LifeClock.SecondsOf(LifeClock.VillageTime(i * Month / 97.0, Month));
                Assert.Greater(s, last, "step " + i);
                last = s;
            }
        }

        [Test]
        public void ADayIsNeverPlayedTwice()
        {
            // The view's own midnights against a sim that lags (held by a moment), keeps pace, or jumps.
            long day = 10;
            long[] sim = { 10, 10, 10, 11, 12, 12, 30, 30, 31 };
            foreach (var m in sim)
            {
                long next = LifeClock.NextViewDay(day, 1, m);
                Assert.Greater(next, day, "midnight after day " + day + " with the sim on " + m);
                day = next;
            }
        }
    }
}
