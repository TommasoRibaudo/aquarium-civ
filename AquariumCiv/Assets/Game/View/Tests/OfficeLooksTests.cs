using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>#1069 the office looks (docs/design/office-looks.md): every role has its own look and colour, the tall headwear raises the
    /// fit-under top, the held things are the signed-off ones, and an office adds a modest number of triangles.</summary>
    public class OfficeLooksTests
    {
        static readonly string[] Roles =
        {
            RoleType.Chief, RoleType.Headman, RoleType.Lord, RoleType.Priest, RoleType.Miller, RoleType.Innkeeper,
            RoleType.Guildmaster, RoleType.MasterBuilder, RoleType.Merchant, RoleType.Captain,
        };

        [Test]
        public void EveryRoleHasItsOwnOffice_AndBack()
        {
            var seen = new System.Collections.Generic.HashSet<Office>();
            foreach (var r in Roles)
            {
                var o = PegDoll.OfficeOf(r);
                Assert.AreNotEqual(Office.None, o, r);
                Assert.IsTrue(seen.Add(o), $"{r}: shares its office");
                Assert.AreEqual(r, PegDoll.RoleOf(o), $"{o}: back to its role");
            }
            Assert.AreEqual(Office.None, PegDoll.OfficeOf(null));
            Assert.AreEqual(Office.None, PegDoll.OfficeOf("nobody"));
        }

        [Test]
        public void TallHeadwearRaisesTheFitTop_OthersKeepTheHatCrown()
        {
            var look = new PegDoll.Look();
            Assert.AreEqual(PegDoll.DressedTop, PegDoll.DressedTopOf(look), 1e-5f, "no office: the straw hat's top");
            foreach (var o in new[] { Office.Chief, Office.Headman, Office.Lord, Office.Merchant, Office.Guildmaster })
            {
                look.office = o;
                Assert.Greater(PegDoll.DressedTopOf(look), PegDoll.DressedTop, $"{o}: its headwear rises above the hat crown");
            }
            look.office = Office.Miller;
            Assert.AreEqual(PegDoll.DressedTop, PegDoll.DressedTopOf(look), 1e-5f);
            Assert.Less(PegDoll.SizeToFit(0.25f, 1f, false, PegDoll.DressedTopOf(new PegDoll.Look { office = Office.Chief })),
                PegDoll.SizeToFit(0.25f, 1f), "the chief's feathers fit under a lower lintel by drawing smaller");
        }

        [Test]
        public void TheHeldThingsAreTheSignedOffOnes()
        {
            Assert.AreEqual(PropKind.ChiefStaff, PegDoll.OfficeProp(Office.Chief).kind);
            Assert.AreEqual(PropKind.HeadmanStaff, PegDoll.OfficeProp(Office.Headman).kind);
            Assert.AreEqual(PropKind.PriestStaff, PegDoll.OfficeProp(Office.Priest).kind);
            Assert.AreEqual((PropKind.Sack, PropSlot.Shoulder), PegDoll.OfficeProp(Office.Miller));
            Assert.AreEqual(PropKind.Mug, PegDoll.OfficeProp(Office.Innkeeper).kind);
            Assert.AreEqual(PropKind.Mallet, PegDoll.OfficeProp(Office.Builder).kind);
            Assert.AreEqual(PropKind.Scales, PegDoll.OfficeProp(Office.Merchant).kind);
            Assert.AreEqual(PropKind.Spear, PegDoll.OfficeProp(Office.Captain).kind);
            Assert.AreEqual(PropKind.None, PegDoll.OfficeProp(Office.Lord).kind, "the lord's look is the crown and cloak alone");
            Assert.AreEqual(PropKind.None, PegDoll.OfficeProp(Office.Guildmaster).kind);
            foreach (var k in new[] { PropKind.ChiefStaff, PropKind.HeadmanStaff, PropKind.PriestStaff, PropKind.Scales, PropKind.Mallet })
                Assert.Greater(PegDoll.PropMesh(k).vertexCount, 0, $"{k} has a mesh");
        }

        [Test]
        public void AnOfficeAddsAModestNumberOfTriangles()
        {
            var plain = new PegDoll.Look { tunic = Color.gray, skin = Color.white, hair = Color.black, role = true, accent = Color.red };
            int Tris(PegDoll.Look l) { var mb = new MeshBuilder(1); PegDoll.Body(mb, l, 1f); var m = mb.ToMesh("t"); int n = m.triangles.Length / 3; Object.DestroyImmediate(m); return n; }
            int baseTris = Tris(plain);
            for (var o = Office.Chief; o <= Office.Captain; o++)
            {
                var l = plain; l.office = o;
                int extra = Tris(l) - baseTris;
                Assert.Less(extra, 260, $"{o}: {extra} extra triangles");
            }
        }
    }
}
