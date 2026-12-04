// #430 (B17.b-d): the small berry and rabbit scenes' timelines (pure builders, BerryRabbitScenes) against the spec rows (EditMode, no scene).
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using static AquariumCiv.View.Tests.CampScenesTests;

namespace AquariumCiv.View.Tests
{
    public class BerryRabbitScenesTests
    {
        static readonly Vector2 Spot = new Vector2(0.4f, 0.9f), ToCam = Vector2.down, Far = Spot + new Vector2(0.9f, 0.3f);
        static void Ok(CampScene s) { Sane(s); PoseRuns(s); Assert.Greater(s.Length, 1f, s.use + " has a length"); }

        [Test]
        public void B17b_TheSongbird_ShooedCirclesOnceAndLandsBack()
        {
            var s = BerryRabbitScenes.Songbird(1, Far, Spot + Vector2.right * 0.18f, Spot, 0.1f, ToCam, 2.5f, 0f);
            Ok(s);
            Assert.AreEqual(CampUse.SongbirdShoo, s.use);
            // the bird answers the first flap within 0.2 s (P2), flies up 0.15 u, and is back on the bush at s.b
            float hit = s.a - s.c;
            BerryRabbitScenes.BirdAt(hit - 0.05f, ToCam, out bool before, out _);
            BerryRabbitScenes.BirdAt(hit + 0.15f, ToCam, out bool after, out _);
            Assert.IsFalse(before, "still on the bush at the flap");
            Assert.IsTrue(after, "up within 0.2 s of the flap");
            float top = 0f;
            for (float u = hit; u < s.b - s.c; u += 0.02f) top = Mathf.Max(top, BerryRabbitScenes.BirdAt(u, ToCam, out _, out _).y);
            Assert.That(top, Is.InRange(0.14f, 0.18f), "flies up 0.15 u");
            Assert.Less(BerryRabbitScenes.BirdAt(s.b - s.c + 0.05f, ToCam, out bool fl, out _).magnitude, 0.01f, "lands back on the bush");
            Assert.IsFalse(fl);
            Assert.AreEqual(BerryRabbitScenes.ShooLen, s.parts[0].First(p => p.pose == (CampPoseFn)BerryRabbitScenes.ShooPose).Len, 1e-4f, "two flaps in 0.5 s");
            var slump = s.parts[0].First(p => p.pose == (CampPoseFn)BerryRabbitScenes.SlumpPose);
            Assert.AreEqual(s.b, slump.from, 1e-4f, "the slump as the bird lands back");
            Assert.AreEqual(2, s.fx.Count(f => f.kind == CampFxKind.BushSway), "the bush shakes as it leaves and lands");
        }

        [Test]
        public void B17c_TheMat_SpreadAndSack()
        {
            var spread = BerryRabbitScenes.DryingSpread(1, Far, Spot, ToCam, 0f);
            Ok(spread);
            Assert.AreEqual(0, spread.kind);
            Assert.IsTrue(spread.parts[0].Any(p => p.prop == PropKind.Basket), "carries the basket in");
            Assert.Greater(spread.b, spread.a, "the patch: tipped, then spread");
            var sp = spread.parts[0].First(p => p.pose == (CampPoseFn)BerryRabbitScenes.SpreadPose);
            Assert.AreEqual(BerryRabbitScenes.SpreadLen, sp.Len, 1e-4f, "a 2 s spread");
            var pose = DollPose.Rest; sp.pose(ref pose, 1f, sp.Len);
            Assert.Less(pose.squash, 0.8f, "kneeling");
            var pile = Spot + new Vector2(-0.6f, 0.2f);
            var sack = BerryRabbitScenes.DryingSack(1, Far, Spot, pile, ToCam, 0f);
            Ok(sack);
            Assert.AreEqual(1, sack.kind);
            Assert.IsTrue(sack.parts[0].Any(p => p.prop == PropKind.Sack && p.slot == PropSlot.Shoulder), "the sack on the shoulder");
            Assert.Less((sack.parts[0].Last(p => p.prop == PropKind.Sack).pos - pile).magnitude, 0.2f, "set down at the stash");
            Assert.Greater(sack.c, sack.b, "the patch is gone before the sack reaches the stash");
        }

        [Test]
        public void B17d_TheSnare_SetEmptyAndCaught()
        {
            var set = BerryRabbitScenes.SnareSet(1, Far, Spot, Far, ToCam, 0f);
            Ok(set);
            Assert.AreEqual(BerryRabbitScenes.FiddleLen, set.parts[0].First(p => p.pose == (CampPoseFn)BerryRabbitScenes.FiddlePose).Len, 1e-4f, "a 1.5 s fiddle");
            var empty = BerryRabbitScenes.SnareCheck(1, Far, Spot, Far, false, ToCam, 0f);
            Ok(empty);
            Assert.AreEqual(0, empty.kind);
            Assert.IsTrue(empty.parts[0].Any(p => p.pose == (CampPoseFn)BerryRabbitScenes.KneelShrugPose), "a shrug");
            Assert.IsFalse(empty.parts[0].Any(p => p.prop == PropKind.Rabbit));
            var caught = BerryRabbitScenes.SnareCheck(1, Far, Spot, Far, true, ToCam, 0f);
            Ok(caught);
            Assert.AreEqual(1, caught.kind);
            var hold = caught.parts[0].First(p => p.pose == (CampPoseFn)BerryRabbitScenes.HoldUpPose);
            Assert.AreEqual(BerryRabbitScenes.HoldUpLen, hold.Len, 1e-4f, "held up 1.2 s");
            Assert.AreEqual(PropKind.Rabbit, hold.prop);
            Assert.IsTrue(caught.parts[0].Any(p => p.prop == PropKind.Rabbit && p.slot == PropSlot.Shoulder), "home on the shoulder (B6)");
        }
    }
}
