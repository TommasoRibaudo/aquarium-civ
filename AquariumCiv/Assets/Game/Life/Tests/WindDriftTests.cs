using System;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#202: the wind holds spells of still, gentle and brisk, eases between them, and is the same for the same box.</summary>
    public class WindDriftTests
    {
        [TestCase(7), TestCase(1234), TestCase(-99)]
        public void ItBlowsStillGentleAndBrisk(int seed)
        {
            int still = 0, gentle = 0, brisk = 0, n = 0;
            for (double t = 0; t < 3600; t += 0.5, n++)
            {
                float w = WindDrift.At(seed, t);
                Assert.That(w, Is.InRange(0f, 1f));
                if (w <= 0.001f) still++;
                else if (w < 0.5f) gentle++;
                else brisk++;
            }
            Assert.Greater(still / (float)n, 0.1f, "some spells the sails stand");
            Assert.Greater(gentle / (float)n, 0.2f, "some they drift");
            Assert.Greater(brisk / (float)n, 0.1f, "some they go");
        }

        [Test]
        public void ItNeverChangesInAStep()
        {
            float last = WindDrift.At(5, 0);
            for (double t = 1.0 / 30.0; t < 900; t += 1.0 / 30.0)
            {
                float w = WindDrift.At(5, t);
                Assert.Less(Math.Abs(w - last), 0.02f, $"at {t}");
                last = w;
            }
        }

        [Test]
        public void TheSameBoxBlowsTheSameAndAnotherDoesNot()
        {
            int differ = 0;
            for (double t = 0; t < 600; t += 3)
            {
                Assert.AreEqual(WindDrift.At(11, t), WindDrift.At(11, t));
                if (Math.Abs(WindDrift.At(11, t) - WindDrift.At(12, t)) > 0.05f) differ++;
            }
            Assert.Greater(differ, 40);
        }
    
        // #930 (B89.1): where it blows from
        [TestCase(7), TestCase(1234), TestCase(-99)]
        public void ItSwingsRoundSomeDaysAndHoldsOthers(int seed)
        {
            int swings = 0, big = 0;
            for (long d = 1; d < 400; d++)
            {
                float a = WindDrift.SwingAt(seed, d, 0f), b = WindDrift.SwingAt(seed, d, 23.9f);
                Assert.That(b, Is.InRange(-WindDrift.SwingMax, WindDrift.SwingMax));
                Assert.AreEqual(a, WindDrift.SwingAt(seed, d, WindDrift.SwingFrom - 0.01f), 1e-4f, "holds through the morning");
                Assert.AreEqual(b, WindDrift.SwingAt(seed, d, WindDrift.SwingFrom + WindDrift.SwingHours), 1e-4f, "settled by the afternoon");
                Assert.AreEqual(WindDrift.SwingAt(seed, d + 1, 0f), b, 1e-4f, "the night carries the evening's wind");
                if (Math.Abs(b - a) > 0.01f) swings++;
                if (Math.Abs(b - a) >= 35f) big++;
            }
            Assert.That(swings / 399f, Is.InRange(0.25f, 0.6f), "it swings some days, not every day");
            Assert.Greater(big, 20, "now and then far enough for the miller to turn the mill (35 degrees off)");
        }

        [Test]
        public void TheSwingIsSmoothAndTheSameForTheSameBox()
        {
            float last = WindDrift.SwingAt(5, 3, 0f);
            for (float h = 0.01f; h < 24f; h += 0.01f)
            {
                float w = WindDrift.SwingAt(5, 3, h);
                Assert.Less(Math.Abs(w - last), 1f, $"at {h}");
                last = w;
            }
            Assert.AreEqual(WindDrift.SwingAt(77, 12, 13f), WindDrift.SwingAt(77, 12, 13f));
            bool differ = false;
            for (long d = 1; d < 30 && !differ; d++) differ = Math.Abs(WindDrift.SwingAt(77, d, 20f) - WindDrift.SwingAt(78, d, 20f)) > 1f;
            Assert.IsTrue(differ, "another box blows its own way");
        }
    }
}
