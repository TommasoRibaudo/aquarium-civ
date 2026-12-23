using System.Linq;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#1101 (B98): the one pot's places, as the view draws them and as the camp's other things keep clear of them.</summary>
    public class SoupViewTests
    {
        static readonly Vector2 Fire = new Vector2(0.4f, -0.3f);
        static readonly Vector2 ToCam = new Vector2(-Mathf.Sin(28f * Mathf.Deg2Rad), -Mathf.Cos(28f * Mathf.Deg2Rad));

        [Test]
        public void TheAwayPotLiesWhereTheCampKeepsItsGroundFree()
        {
            CampStash.At(Fire.x, Fire.y, CampStash.PileRadius, out float sx, out float sz);
            var view = SoupScenes.PotAway(new Vector2(sx, sz), Fire);
            CampSpots.PotAway(Fire.x, Fire.y, out float x, out float z);
            Assert.Less(Vector2.Distance(view, new Vector2(x, z)), 1e-3f, "Life's mirror of SoupScenes.PotAway");
        }

        [Test]
        public void TheFirewoodIsNeitherUnderTheBlockNorAPole()
        {
            var heap = Fire + new Vector2(Pieces.GrassHeapAt.x, Pieces.GrassHeapAt.z);
            Assert.Greater(Vector2.Distance(heap, SoupGeo.Block(Fire, ToCam)), 0.15f, "the cook's block");
            for (int i = 0; i < 3; i++) Assert.Greater(Vector2.Distance(heap, SoupGeo.Foot(i, Fire, ToCam)), 0.09f, "pole " + i);
        }

        [Test]
        public void ACookAlreadyOnTheBlockGoesStraightOn()
        {
            var fresh = SoupScenes.Stir(1, Fire + Vector2.right, Fire, ToCam, 1f, 4f, 0f);
            var on = SoupScenes.Stir(1, SoupGeo.Block(Fire, ToCam), Fire, ToCam, 1f, 4f, 0f, true);
            Assert.Less(on.scene.Length, fresh.scene.Length - 0.5f, "no walk and no step up");
            Assert.IsTrue(on.scene.parts[0].First().pose != null, "at the ladle from the first moment");
        }
    }
}
