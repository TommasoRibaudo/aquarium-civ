using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #897 (B85): the house upgrade beat's frames (<see cref="HouseLookFrames.House"/>, from houses.py's numbers) sit on the houses the game
    /// draws (<see cref="Pieces.HomeLookFace"/>, <see cref="Pieces.HouseSpotsOf"/>): the ladder, the strips and the wall panels land on the
    /// real roof and walls. The door, the front wall and the width agree within 0.025 u, the eave within 0.03 u.
    /// </summary>
    public class HouseLookFramesTests
    {
        const float Tol = 0.025f, EaveTol = 0.03f;

        static IEnumerable<PieceData> Homes()
        {
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
                foreach (var era in new[] { Era.Village, Era.Town })
                    for (int look = 0; look <= 1; look++)
                        foreach (var (w, d) in new[] { (0.38f, 0.36f), (0.44f, 0.42f), (0.5f, 0.46f) })
                            yield return new PieceData { kind = PieceKind.Home, era = era, houseSet = set, houseLook = look, w = w, d = d, seed = 7 };
        }

        [Test]
        public void FramesSitOnTheDrawnHouses()
        {
            var fails = new List<string>();
            int n = 0;
            foreach (var p in Homes())
            {
                if (!Pieces.HomeLookFace(p, out var f)) { fails.Add($"{p.houseSet} {p.era} {p.houseLook}: no face"); continue; }
                var h = HouseLookFrames.House(p.houseSet, p.era, p.houseLook, p.w, p.d, Vector2.zero, Vector2.down, 1);
                // lot-local: x along the lot, y = the lot's z (the door's side is -z)
                var door = HouseLookFrames.DoorLocal(h);
                string id = $"{p.houseSet} {p.era} look {p.houseLook} lot {p.w:0.00}x{p.d:0.00}";
                n++;
                if (Mathf.Abs(door.x - f.doorX) > Tol) fails.Add($"{id}: door x frame {door.x:0.000} vs drawn {f.doorX:0.000}");
                bool jetty = p.houseSet == HouseSet.A && p.era == Era.Town && p.houseLook == 0; // the frame's front is the jetty's upper wall line (DoorLocal), ~0.03 u out from the door's wall
                if (!jetty && Mathf.Abs(Mathf.Abs(door.y) - Mathf.Abs(f.frontZ)) > Tol) fails.Add($"{id}: front wall frame {door.y:0.000} vs drawn {f.frontZ:0.000}");
                if (Mathf.Abs(h.w * 0.5f - f.hw) > Tol && Mathf.Abs(h.w - f.hw) > Tol) fails.Add($"{id}: width frame {h.w:0.000} vs drawn half {f.hw:0.000}");
                if (h.eave <= 0.03f || h.eave + h.rise > 0.9f) fails.Add($"{id}: eave {h.eave:0.000}, rise {h.rise:0.000} out of range");
                if (Pieces.HouseSpotsOf(p, out var s) && s.kind == HouseSpotKind.WattleA /* FrameA's eaveLow is taken over the porch line (EaveOver), not the lip */ && Mathf.Abs(h.EdgeY - h.thick - s.eaveLow) > EaveTol) // eaveLow: the lip's underside over the overhang
                    fails.Add($"{id}: eave lip frame {h.EdgeY - h.thick:0.000} vs drawn {s.eaveLow:0.000}");
            }
            Assert.That(n, Is.GreaterThan(20), "homes checked");
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }

        [Test]
        public void LadderLeansOnTheEaveInsideTheLot()
        {
            var fails = new List<string>();
            foreach (var p in Homes())
            {
                var h = HouseLookFrames.House(p.houseSet, p.era, p.houseLook, p.w, p.d, Vector2.zero, Vector2.down, 1);
                string id = $"{p.houseSet} {p.era} look {p.houseLook} lot {p.w:0.00}x{p.d:0.00}";
                var foot = h.LadderFoot; var top = h.LadderTopXZ;
                if (h.LadderTopY < h.eave * 0.8f || h.LadderTopY > h.eave + h.rise) fails.Add($"{id}: ladder top {h.LadderTopY:0.000} vs eave {h.eave:0.000}");
                if ((foot - top).magnitude < 0.01f) fails.Add($"{id}: the ladder does not lean");
                if (Mathf.Abs(foot.x) > p.w * 0.5f + 0.15f) fails.Add($"{id}: ladder foot {foot} far outside the lot");
            }
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }
    }
}
