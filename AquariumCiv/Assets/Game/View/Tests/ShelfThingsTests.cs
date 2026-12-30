using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#1118 the things on the Keeper's shelf: their size, where they stand, and how they follow the hour.</summary>
    public class ShelfThingsTests
    {
        static MeshBuilder Wall(int level) { var mb = new MeshBuilder(9); ShelfThingsMesh.Wall(mb, level); return mb; }
        static MeshBuilder Low(bool spade = true, bool tweezers = true, bool mister = true) { var mb = new MeshBuilder(9); ShelfThingsMesh.Low(mb, spade, tweezers, mister); return mb; }

        [Test]
        public void TheRoomFillsUpWithTheEras_AndStaysCheap()
        {
            int camp = Wall(1).TriangleCount, village = Wall(2).TriangleCount, town = Wall(3).TriangleCount, low = Low().TriangleCount;
            Debug.Log($"[1118] triangles: wall {camp} / {village} / {town}, shelf {low}");
            Assert.Less(camp, village); Assert.Less(village, town);
            Assert.Less(town + 2 * low, 4000, "the budget, with the shadow's copy");
        }

        [Test]
        public void EverythingStandsInItsPlace_AndClearOfTheBox()
        {
            float hull = Land.HX + BoxCameraMath.HullSide;
            foreach (var v in Low().verts)
            {
                Assert.Greater(v.x, hull, "right of the box's base");
                Assert.IsTrue(ShelfThingsMesh.LowBounds.Contains(v), $"{v} inside the shelf things' bounds");
            }
            foreach (var v in Wall(3).verts)
            {
                Assert.IsTrue(v.z > Land.ZMax + 0.08f || v.x > Land.HX + 0.08f || v.y > Land.GlassTop + 0.08f, $"{v} clear of the box's glass");
                var b = ShelfThingsMesh.WallBounds; b.Expand(0.02f);
                Assert.IsTrue(b.Contains(v), $"{v} inside the wall things' bounds");
            }
        }

        [Test]
        public void ThePlantSways_ButIsNeverTakenForTallGrass()
        {
            float most = 0f;
            foreach (var uv in Wall(3).uvs) most = Mathf.Max(most, uv.x);
            Assert.Greater(most, 0.5f); Assert.LessOrEqual(most, 1f); // the shader reads 1.5 and up as tall grass
        }

        [Test]
        public void AToolInHandIsNotOnTheShelf()
        {
            int all = Low().TriangleCount;
            Assert.Less(Low(spade: false).TriangleCount, all);
            Assert.Less(Low(tweezers: false).TriangleCount, all);
            Assert.Less(Low(mister: false).TriangleCount, all);
        }

        [Test]
        public void ALowSunNeverThrowsALongerShadow()
        {
            for (float p = 2f; p <= 60f; p += 2f)
                Assert.LessOrEqual(ShelfThings.ShadowHeight(p) / Mathf.Tan(p * Mathf.Deg2Rad), 1f / Mathf.Tan(30f * Mathf.Deg2Rad) + 0.01f, $"sun at {p}");
            Assert.AreEqual(1f, ShelfThings.ShadowHeight(42f), 1e-4f, "noon's shadow is the real one");
        }

        [Test]
        public void TheWindowFollowsTheHour()
        {
            var warm = new Color(1f, 0.62f, 0.45f);
            Color noon = ShelfThings.WindowColour(1f, 1.3f, new Color(1f, 0.95f, 0.85f)), dusk = ShelfThings.WindowColour(0.6f, 0.75f, warm), night = ShelfThings.WindowColour(0f, 0.3f, Color.blue);
            Assert.Greater(noon.a, 0.5f); Assert.Greater(dusk.r - dusk.b, 0.2f, "dusk is warm"); Assert.Greater(night.b, night.r, "night is blue");
            Assert.Less(night.a, 0.2f); Assert.Greater(night.a, 0.1f);
            Assert.Less(ShelfThings.WindowColour(0.15f, 0.06f, warm).a, 0.06f, "nothing while the sun and the moon change places");
        }

        [Test]
        public void TheThingsDuckOnlyWhenTheCameraLooksThroughThem()
        {
            Vector3 From(Vector3 to, float yaw, float pitch, float d) => to + Quaternion.Euler(pitch, yaw, 0f) * Vector3.back * d;
            var middle = new Vector3(0f, 1f, Land.CZ);
            foreach (float yaw in new[] { -30f, 0f, 28f, 55f })
                Assert.IsFalse(ShelfThings.Blocks(From(middle, yaw, 34f, 55f), middle), $"the whole box from {yaw}");
            var corner = new Vector3(2.6f, 1f, 3.4f);
            Assert.IsTrue(ShelfThings.Blocks(From(corner, -30f, 14f, 11f), corner), "the back right corner, low from the right");
        }
    }
}
