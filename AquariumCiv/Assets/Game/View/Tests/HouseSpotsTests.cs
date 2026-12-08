using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// B86 (docs/design/animation-specs.md B86): the house pieces people use, as <see cref="Pieces.HouseSpotsOf"/> finds them on the house looks,
    /// stay inside their lot (the ale bush may hang over the street in front) and clear of the door; the inn's gallery door and the doll's mug
    /// are drawn.
    /// </summary>
    public class HouseSpotsTests
    {
        static IEnumerable<PieceData> Pieces_()
        {
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
                foreach (var era in new[] { Era.Village, Era.Town })
                {
                    foreach (var (w, d) in new[] { (0.48f, 0.42f), (0.52f, 0.46f) })
                        yield return new PieceData { kind = PieceKind.Tavern, era = era, houseSet = set, w = w, d = d, seed = 11 };
                    for (int look = 0; look <= 1; look++)
                        foreach (var (w, d) in new[] { (0.38f, 0.36f), (0.44f, 0.42f) })
                            yield return new PieceData { kind = PieceKind.Home, era = era, houseSet = set, houseLook = look, w = w, d = d, seed = 7 };
                }
        }

        [Test]
        public void SpotsStayInTheLotAndOffTheDoor()
        {
            var fails = new List<string>();
            var kinds = new HashSet<HouseSpotKind>();
            foreach (var p in Pieces_())
            {
                if (!Pieces.HouseSpotsOf(p, out var s)) continue;
                kinds.Add(s.kind);
                void In(string what, Vector2 q, float over = 0f)
                {
                    if (Mathf.Abs(q.x) > p.w * 0.5f + 0.005f || q.y > p.d * 0.5f + 0.005f || q.y < -p.d * 0.5f - 0.005f - over)
                        fails.Add($"{s.kind} {p.w:0.00}x{p.d:0.00}: {what} at {q} is past the lot");
                }
                void OffDoor(string what, Vector2 q)
                {
                    if (Mathf.Abs(q.x - s.doorX) < s.doorHalf && q.y < s.frontZ + 0.03f && q.y > s.frontZ - 0.12f)
                        fails.Add($"{s.kind}: {what} at {q} stands in the door (x {s.doorX:0.000})");
                }
                if (s.benches > 0) { In("bench", s.bench0); OffDoor("bench", s.bench0); }
                if (s.benches > 1) { In("bench 2", s.bench1); OffDoor("bench 2", s.bench1); }
                if (s.barrels > 0) { In("barrels", s.stack); OffDoor("barrels", s.stack); }
                if (s.stake) In("ale bush", s.bush, 0.08f);
                if (s.pile) { In("woodpile", s.pileMid); In("woodpile end", s.pileEnd); OffDoor("woodpile", s.pileMid); }
                if (s.hurdle) { In("hurdle back", s.hurdleBack); In("hurdle front", s.hurdleFront); }
                if (s.gallery && (s.galleryFloor < 0.12f || s.galleryFloor > 0.3f)) fails.Add($"{s.kind}: gallery floor {s.galleryFloor:0.000}");
            }
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
            foreach (var k in new[] { HouseSpotKind.WattleA, HouseSpotKind.HallA, HouseSpotKind.MeadC, HouseSpotKind.InnC, HouseSpotKind.TurfC })
                Assert.That(kinds, Does.Contain(k), $"no {k} found among the looks");
        }

        /// <summary>#935: every house piece people use declares the room of its door (and the porch's, the gallery's), so the shared
        /// fit-under rule (CampRoof, Headroom) fits a grown-up there; the doorway's room is never more than a grown-up's height, and the
        /// rule's size there is at least 85% (PegDoll.MinFitSize).</summary>
        [Test]
        public void EverySpotDeclaresItsRoom_AndADollThereIsFitted()
        {
            var fails = new List<string>();
            foreach (var p in Pieces_())
            {
                if (!Pieces.HouseSpotsOf(p, out var s)) continue;
                string n = $"{s.kind} {p.w:0.00}x{p.d:0.00}";
                if (s.doorTop <= 0.05f || s.doorTop > 0.3f) fails.Add($"{n}: door top {s.doorTop:0.000}");
                var front = new HouseFront(Vector2.zero, Vector2.down, s.doorX)
                {
                    doorTop = s.doorTop, eaveLow = s.eaveLow, doorHalf = s.doorHalf,
                    porchWall = s.porchWall, porchEdge = s.porchEdge, porchOut = s.porchOut, porchHalf = s.porchHalf,
                    galleryFloor = s.gallery ? s.galleryFloor : 0f, galleryHalf = 0.2f, galleryDeep = s.gallery ? s.frontZ - s.railZ : 0f, galleryRoom = s.galleryRoom,
                };
                var roofs = new List<CampRoof>();
                front.AddRoofs(roofs);
                float atDoor = Headroom.FitAt(roofs, front.Door(0.03f), 0f);
                if (atDoor <= 0f || atDoor > PegDoll.DressedTop) fails.Add($"{n}: a grown-up in the door is not fitted (fit {atDoor:0.000})");
                if (PegDoll.SizeToFit(atDoor, 1f) < PegDoll.MinFitSize - 1e-5f) fails.Add($"{n}: drawn under 85% in the door");
                if (s.porch && (s.porchWall <= 0f || s.porchOut <= 0f || Headroom.FitAt(roofs, front.Door(s.porchOut * 0.8f), 0f) <= 0f))
                    fails.Add($"{n}: the porch declares no room");
                if (s.gallery && (s.galleryRoom <= 0.08f || Headroom.FitAt(roofs, HousePieceScenes.RailSpot(front, 0), s.galleryFloor) <= 0f))
                    fails.Add($"{n}: a leaner at the gallery rail is not fitted (room {s.galleryRoom:0.000})");
            }
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }

        [Test]
        public void TheInnHasItsGalleryDoorAndTheMugIsDrawn()
        {
            var plain = new MeshBuilder();
            Pieces.DrawHouseLook(plain, HouseSet.C, Era.Town, 0, true, 0.5f, 0.44f, 11);
            Assert.That(plain.verts.Count, Is.GreaterThan(0));
            // the gallery door's kick panel is white-framed glass at the gallery's middle: some vertices sit at x ~ the door, above the floor
            Assert.That(Pieces.HouseSpotsOf(new PieceData { kind = PieceKind.Tavern, era = Era.Town, houseSet = HouseSet.C, w = 0.5f, d = 0.44f, seed = 11 }, out var s), Is.True);
            Assert.That(s.gallery, Is.True, "the board inn has its gallery");
            int near = 0;
            foreach (var v in plain.verts) if (Mathf.Abs(v.x - s.galleryDoorX) < 0.03f && v.y > s.galleryFloor + 0.01f && v.y < s.galleryFloor + 0.12f && v.z < s.frontZ + 0.03f) near++;
            Assert.That(near, Is.GreaterThan(16), "the gallery door is drawn above the gallery floor");
            var mug = new MeshBuilder();
            PegDoll.BuildProp(mug, PropKind.Mug);
            Assert.That(mug.verts.Count, Is.GreaterThan(30), "the mug prop has its body, band and handle");
        }
    }
}
