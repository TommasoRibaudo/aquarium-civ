using System;
using AquariumCiv.Lighting;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#963: the mister's fall maths (nozzle height for a screen share, how far up the finger's ray, the fall's time).</summary>
    public class MistFallTests
    {
        const float Fov = 22f; // the slice camera
        static float Down(float pitchDeg) => (float)Math.Sin(pitchDeg * Math.PI / 180.0);

        [Test]
        public void HeightFor_SpansTheShare_WhenInsideTheClamp()
        {
            float d = 20f, down = Down(34f);
            float h = MistFall.HeightFor(d, Fov, down);
            Assert.That(h, Is.GreaterThan(MistFall.MinHeight).And.LessThan(MistFall.MaxHeight), "20 u away the height is not clamped");
            Assert.AreEqual(MistFall.ScreenShare, MistFall.ShareOf(h, d, Fov, down), 1e-4f, "the fall spans the share of the screen");
        }

        [Test]
        public void HeightFor_IsClamped_FarAndNear()
        {
            Assert.AreEqual(MistFall.MaxHeight, MistFall.HeightFor(46f, Fov, Down(34f)), 1e-5f, "the full box view: the most, under the rim");
            Assert.AreEqual(MistFall.MinHeight, MistFall.HeightFor(4f, Fov, Down(20f)), 1e-5f, "close in: the least");
            Assert.AreEqual(MistFall.MaxHeight, MistFall.HeightFor(10f, Fov, 1f), 1e-5f, "straight down: the most");
            Assert.Less(MistFall.MaxHeight, 1.95f, "the nozzle stays under the glass rim (GlassTop - G)");
        }

        [Test]
        public void HeightFor_FullBoxView_StillFallsAFewPercentOfTheScreen()
        {
            // zoom 1 on a 750x1334 phone: about 46 u from the box at 34 degrees
            float share = MistFall.ShareOf(MistFall.HeightFor(46f, Fov, Down(34f)), 46f, Fov, Down(34f));
            Assert.That(share, Is.GreaterThan(0.06f), "the fall is still clear of the fingertip at the full box view");
        }

        [Test]
        public void BackAlongRay_FlatLand_ClimbsToTheHeight()
        {
            float down = Down(34f), dx = 0.3f, dz = (float)Math.Sqrt(1 - down * down - 0.09f);
            float s = MistFall.BackAlongRay(0f, 0.8f, dx, dz, down, 0.8f, -2.95f, 2.95f, -2.15f, 3.75f);
            Assert.AreEqual(0.8f, s * down, 1e-4f, "s up the ray is the height over a flat land");
        }

        [Test]
        public void BackAlongRay_StopsAtTheGlass()
        {
            // a finger near the front glass (z low, the camera looking toward +z): the point below the nozzle stays on the land
            float down = Down(34f), dz = (float)Math.Sqrt(1 - down * down);
            float s = MistFall.BackAlongRay(0f, -1.9f, 0f, dz, down, 1.6f, -2.95f, 2.95f, -2.15f, 3.75f);
            Assert.AreEqual(-2.15f, -1.9f - dz * s, 1e-4f, "cut at the front edge");
            Assert.AreEqual(0f, MistFall.BackAlongRay(0f, -2.15f, 0f, dz, down, 1.6f, -2.95f, 2.95f, -2.15f, 3.75f), 1e-5f, "on the edge: no room");
            Assert.AreEqual(0f, MistFall.BackAlongRay(0f, 0f, 0f, 1f, 0f, 1f, -3f, 3f, -3f, 3f), "a level ray never climbs");
        }

        [Test]
        public void FallSeconds_MatchesTheOldNozzle_AndGrowsALittleFromHigher()
        {
            float g = 9.81f * 0.25f;
            float old = MistFall.FallSeconds(MistFall.BaseHeight, 1.1f, g);
            Assert.That(old, Is.InRange(0.30f, 0.36f), "the old half-unit fall at the slowest speed: about the old 0.30 s lifetime");
            float h = MistFall.MaxHeight, k = MistFall.SpeedScale(h);
            float high = MistFall.FallSeconds(h, 1.1f * k, g);
            Assert.That(high, Is.GreaterThan(old).And.LessThan(old * 2.2f), "from the top the fall lasts longer, so the eye can follow it, but not slow");
            Assert.AreEqual(1f, MistFall.SpeedScale(0.3f), "never slower than the old drops");
            Assert.AreEqual(h, 1.1f * k * high + 0.5f * g * high * high, 1e-4f, "h = v t + g t^2 / 2");
        }
    }
}
