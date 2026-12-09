using AquariumCiv.Life;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>B86.c: brew day comes once a season (the season's second view day); the ale bush browns from fresh to the season's end.</summary>
    public class BrewDaysTests
    {
        [Test]
        public void OneBrewDayEachSeason()
        {
            for (long start = 0; start < 48; start += 3)
            {
                int n = 0;
                for (long d = start; d < start + 3; d++) if (BrewDays.IsBrewDay(d)) n++;
                Assert.That(n, Is.EqualTo(1), $"days {start}..{start + 2}");
            }
            int year = 0;
            for (long d = 0; d < 12; d++) if (BrewDays.IsBrewDay(d)) year++;
            Assert.That(year, Is.EqualTo(4));
        }

        [Test]
        public void TheBushBrownsSinceBrewDay()
        {
            long b = BrewDays.LastOnOrBefore(30);
            Assert.That(BrewDays.IsBrewDay(b), Is.True);
            Assert.That(b, Is.LessThanOrEqualTo(30).And.GreaterThan(26));
            Assert.That(BrewDays.Brown(b, 17.5f, b, 17.4f), Is.LessThan(0.01f), "fresh at the hanging");
            float prev = 0f;
            for (int i = 0; i < 8; i++)
            {
                float br = BrewDays.Brown(b + 1 + i / 4, 2f + (i % 4) * 6f, b, 17.4f);
                Assert.That(br, Is.GreaterThanOrEqualTo(prev - 1e-4f));
                prev = br;
            }
            Assert.That(BrewDays.Brown(b + 2, 23f, b, 17.4f), Is.GreaterThan(0.6f), "near the season's end it is brown");
            Assert.That(BrewDays.Brown(b, 10f, b, 17.4f), Is.GreaterThan(0.85f), "brew day's morning: still last season's bush");
        }
    }
}
