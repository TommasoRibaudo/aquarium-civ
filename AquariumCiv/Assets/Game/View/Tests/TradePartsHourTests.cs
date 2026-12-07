using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// B87.1 / B87.b / B90.1 (#928, #932; decisions 2026-12-07): the market's and the shops' parts follow the agreed hours. The AS2 / CS1 stall
    /// shutters are up 8-16 h and down outside; the shop counters are down (open) 8-16 h and the bakery's hatch 7-14 h; CV1's rack carries
    /// the morning's catch until it is taken in at 16 h. Between the beats a part keeps what the last beat left until the next hour mark,
    /// and waits through a beat's window for the person who moves it. The pieces split into the parts and the rest
    /// (<see cref="Pieces.PartsMode"/>): in play the box's chunks leave the parts out and CampLife draws them open or shut.
    /// </summary>
    public class TradePartsHourTests
    {
        [Test]
        public void StallShuttersAreUpEightToSixteenAndDownOutside()
        {
            foreach (var (h, up) in new[] { (0f, false), (7.9f, false), (8.5f, false), (9f, true), (12f, true), (15.9f, true), (16.5f, true), (17f, false), (23.5f, false) })
                Assert.AreEqual(up, MarketPartGeo.ShutterShownUp(h, false, false, 0f), $"no beat today, {h} h");
            // the stallholder props it at 8.2 h: up from then on; lets it down at 16.3 h: down from then on
            Assert.IsTrue(MarketPartGeo.ShutterShownUp(8.5f, true, true, 8.2f), "propped at 8.2 h, seen at 8.5 h");
            Assert.IsTrue(MarketPartGeo.ShutterShownUp(16.5f, true, true, 8.2f), "propped in the morning, the evening beat not yet come");
            Assert.IsFalse(MarketPartGeo.ShutterShownUp(16.5f, true, false, 16.3f), "let down at 16.3 h");
            Assert.IsFalse(MarketPartGeo.ShutterShownUp(17.5f, true, true, 8.2f), "no evening beat: down by the hour after its window");
            // a cheat at night holds until the next hour mark
            Assert.IsTrue(MarketPartGeo.ShutterShownUp(21f, true, true, 20f), "a cheat's shutter up at 20 h stays up that evening");
        }

        [Test]
        public void ShopCountersAreDownEightToSixteenAndTheBakeryHatchSevenToFourteen()
        {
            foreach (var (h, down) in new[] { (7.9f, false), (8.3f, false), (8.6f, true), (12f, true), (15.9f, true), (16.3f, true), (16.6f, false), (22f, false) })
                Assert.AreEqual(down, ShopGeo.CounterShownDown(h, false, false, false, 0f), $"a shop, no beat today, {h} h");
            foreach (var (h, down) in new[] { (6.9f, false), (7.3f, false), (7.6f, true), (13.9f, true), (14.3f, true), (14.6f, false), (16f, false) })
                Assert.AreEqual(down, ShopGeo.CounterShownDown(h, true, false, false, 0f), $"a bakery, no beat today, {h} h");
            Assert.IsTrue(ShopGeo.CounterShownDown(8.3f, false, true, true, 8.1f), "let down at 8.1 h");
            Assert.IsFalse(ShopGeo.CounterShownDown(16.3f, false, true, false, 16.1f), "put up at 16.1 h");
            Assert.IsTrue(ShopGeo.CounterShownDown(20f, false, true, true, 19.5f), "a cheat's open at 19.5 h holds that evening");
            Assert.IsFalse(ShopGeo.CounterShownDown(12f, false, true, false, 11f), "a cheat's shut at 11 h holds until 16 h");
        }

        [Test]
        public void TheFishRackCarriesTheCatchUntilItIsTakenIn()
        {
            foreach (var (h, n) in new[] { (6f, 0), (7.5f, 0), (8f, MarketPartGeo.RackCatch), (15f, MarketPartGeo.RackCatch), (16.5f, MarketPartGeo.RackCatch), (17f, 0), (22f, 0) })
                Assert.AreEqual(n, MarketPartGeo.RackFishShown(h, false, 0, 0f), $"no beat today, {h} h");
            Assert.AreEqual(3, MarketPartGeo.RackFishShown(7.5f, true, 3, 7.2f), "hung at 7.2 h");
            Assert.AreEqual(2, MarketPartGeo.RackFishShown(12f, true, 2, 10f), "one sold at 10 h");
            Assert.AreEqual(2, MarketPartGeo.RackFishShown(16.5f, true, 2, 10f), "not yet taken in");
            Assert.AreEqual(0, MarketPartGeo.RackFishShown(16.5f, true, 0, 16.2f), "taken in at 16.2 h");
            Assert.AreEqual(0, MarketPartGeo.RackFishShown(17.5f, true, 2, 10f), "bare at night");
        }

        // ---------------- the pieces split into the parts and the rest
        static Mesh Draw(System.Action<MeshBuilder> draw, Pieces.PartsMode mode, bool shut = false, int fish = 0)
        {
            var mb = new MeshBuilder(7);
            Pieces.TradeParts = mode; Pieces.PartsShut = shut; Pieces.PartsFish = fish;
            try { draw(mb); }
            finally { Pieces.TradeParts = Pieces.PartsMode.All; Pieces.PartsShut = false; Pieces.PartsFish = 0; }
            return mb.ToMesh("test");
        }

        static IEnumerable<(string what, System.Action<MeshBuilder> draw)> PiecesWithParts()
        {
            yield return ("AS2 stall", mb => Pieces.DrawStall(mb, StallDesign.AS2, 3));
            yield return ("CS1 stall", mb => Pieces.DrawStall(mb, StallDesign.CS1, 3));
            foreach (var k in new[] { PieceKind.Shop, PieceKind.Bakery })
                foreach (var e in new[] { Era.Village, Era.Town })
                    foreach (var s in new[] { HouseSet.A, HouseSet.C })
                        for (int o = 0; o <= 1; o++)
                        {
                            if (!Pieces.TradeLookFace(k, e, s, o, 0.5f, 0.42f, out var f) || !f.hasCounter) continue; // a village bakery has no counter
                            var (kk, ee, ss, oo) = (k, e, s, o);
                            yield return ($"{k} {e} {s}{o + 1}", mb => Pieces.DrawTradeLook(mb, kk, ee, ss, oo, 0.5f, 0.42f, 11));
                        }
        }

        [Test]
        public void ThePiecesSplitIntoTheirPartsAndTheRest()
        {
            foreach (var (what, draw) in PiecesWithParts())
            {
                int all = Draw(draw, Pieces.PartsMode.All).vertexCount, rest = Draw(draw, Pieces.PartsMode.Without).vertexCount;
                var open = Draw(draw, Pieces.PartsMode.Only); var shut = Draw(draw, Pieces.PartsMode.Only, true);
                Assert.Greater(open.vertexCount, 0, $"{what}: it has parts");
                Assert.AreEqual(all, rest + open.vertexCount, $"{what}: the whole = the rest + the parts open");
                Assert.Greater(shut.vertexCount, 0, $"{what}: drawn shut");
                // open, the shutter (propped) or the counter (let down) reaches out in front (-z); shut it lies flat against the front
                Assert.Less(open.bounds.min.z, shut.bounds.min.z - 0.02f, $"{what}: open reaches out past shut");
            }
            // CV1's rack: the fish only, as many as asked
            System.Action<MeshBuilder> cv1 = mb => Pieces.DrawMarketLook(mb, MarketLook.CV1, 0.6f, 0.45f, 5);
            int whole = Draw(cv1, Pieces.PartsMode.All).vertexCount, bare = Draw(cv1, Pieces.PartsMode.Without).vertexCount;
            int five = Draw(cv1, Pieces.PartsMode.Only, fish: 5).vertexCount, three = Draw(cv1, Pieces.PartsMode.Only, fish: 3).vertexCount;
            Assert.AreEqual(whole, bare + five, "CV1: the store + five fish");
            Assert.AreEqual(0, Draw(cv1, Pieces.PartsMode.Only, fish: 0).vertexCount, "CV1: no fish, nothing");
            Assert.AreEqual(five * 3 / 5, three, "CV1: three fish");
        }
    }
}
