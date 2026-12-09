// #930 (B89.1): the mill's turning part (the post mill's body, ladder and tail pole; the smock's cap) on its own mesh, and where it reaches when
// turned. The post mill's tail pole and ladder foot sweep a circle of r ~0.2 about the post: at some yaws they stand up to ~0.03 past the lot's
// square sides (the lot is 0.36, the pole's end 0.18 from the post), never past the circle through its corners (0.255), so never onto a
// neighbour's lot corner; the people's spots round it (the push, the ladder) are on that circle too. The same numbers run offline in
// Tools/HouseBench (`mills`: "turning part").
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    public class MillTurnTests
    {
        const float Lot = 0.36f, Corners = 0.255f;

        static MeshBuilder Draw(bool town, HouseSet set, bool sails, Pieces.MillPart part)
        {
            var mb = new MeshBuilder(1);
            Pieces.DrawMill(mb, town, set, 11, sails, part);
            return mb;
        }

        [Test]
        public void TheBaseAndTheTurningPart_MakeTheWholeMill([Values(false, true)] bool town, [Values(HouseSet.A, HouseSet.C)] HouseSet set)
        {
            var whole = Draw(town, set, false, Pieces.MillPart.Whole);
            var bas = Draw(town, set, false, Pieces.MillPart.Base);
            var body = Draw(town, set, false, Pieces.MillPart.Body);
            Assert.AreEqual(whole.verts.Count, bas.verts.Count + body.verts.Count, "base + body = the whole mill");
            Assert.Greater(body.verts.Count, 100, "the turning part is drawn");
            var sails = new MeshBuilder(7); Pieces.MillSails(sails, town, set);
            Assert.AreEqual(sails.verts.Count, Draw(town, set, true, Pieces.MillPart.Body).verts.Count - body.verts.Count, "the sails ride on the turning part");
            Assert.AreEqual(0, Draw(town, set, true, Pieces.MillPart.Base).verts.Count - bas.verts.Count, "and never on the base");
        }

        [Test]
        public void TheTurnedMill_StaysInsideTheLotsCorners_AtAnyYaw([Values(false, true)] bool town)
        {
            var body = Draw(town, HouseSet.A, false, Pieces.MillPart.Body);
            float worstSide = -1f, worstR = 0f;
            for (int yaw = 0; yaw < 360; yaw += 5)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                foreach (var v0 in body.verts)
                {
                    if (v0.y < 0.001f) continue;
                    var v = q * v0;
                    worstSide = Mathf.Max(worstSide, Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) - Lot / 2f);
                    worstR = Mathf.Max(worstR, new Vector2(v.x, v.z).magnitude);
                }
            }
            Assert.Less(worstR, Corners, "never past the circle through the lot's corners");
            if (town) Assert.Less(worstSide, 0.005f, "the smock's cap stays over its stage, inside the lot");
            else Assert.Less(worstSide, 0.035f, "the post mill's pole and ladder foot stand at most ~0.03 past the lot's sides at some yaws");
        }

        [Test]
        public void ThePlan_TurnsTheMillOnceAndHoldsIt()
        {
            var s = MillScenes.IntoTheWind(1, new Vector2(0.5f, 0.6f), new[] { 2 }, new[] { new Vector2(-0.4f, 0.6f) }, Vector2.zero, 10f, 10f, -35f, true, 0f, out var plan);
            Assert.AreEqual(10f, plan.TurnAt(0f), 1e-4f);
            Assert.AreEqual(-25f, plan.TurnAt(s.Length + 5f), 1e-4f, "turned 35 the other way and stays turned");
            Assert.Greater(plan.turnFrom, s.a - 0.01f); Assert.LessOrEqual(plan.turnTo, s.b + 0.5f);
            Assert.AreEqual(-40f, MillGeo.TurnFor(-50f), 1e-4f, "a turn is 20-40 degrees: 50 off clamps to 40");
            Assert.AreEqual(20f, MillGeo.TurnFor(5f), 1e-4f);
            Assert.AreEqual(40f, MillGeo.TurnFor(70f), 1e-4f);
        }

        [Test]
        public void ThePushSpots_AreOutsideTheBodyAndInsideTheShadowRace()
        {
            foreach (float sign in new[] { 1f, -1f })
                for (int who = 0; who < 3; who++)
                {
                    var g = MillGeo.Pusher(who, sign);
                    bool clear = g.spot.y > Pieces.PostBodyD * 0.5f + 0.02f || Mathf.Abs(g.spot.x) > Pieces.PostBodyW * 0.5f + 0.02f;
                    Assert.IsTrue(clear, $"pusher {who} not under the body (B89.1)");
                    Assert.Less(g.spot.magnitude, VillageGeo.ShadowMinR, "inside the kids' shadow race");
                }
        }
    }
}
