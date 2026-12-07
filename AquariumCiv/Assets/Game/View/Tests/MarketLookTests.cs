using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #922 (decisions 2026-12-06, market looks wave 1): the six market-lot looks and the four stall designs ported from market.py. Each look
    /// stays inside every market lot Encyclopedia makes, its windows are dark by day; each stall (its goods at the fullest included) stays in
    /// its footprint and keeps the people's spots free: the stallholder 0.09 behind the counter, the shopper 0.12 in front (and the second
    /// row a step aside), the kids' crawl under the counter end to end (B54.s). The picks are deterministic per box, the village and town
    /// looks follow the lean, and the stalls lean 70/30 like the homes. The offline twin: <c>Tools/HouseBench market</c>.
    /// </summary>
    public class MarketLookTests
    {
        const float Margin = 0.004f;
        /// <summary>A doll's reach round its spot (about 0.045 across, research 35 §5, and a little more) and its height (CampFrame.DollHeight).</summary>
        const float DollR = 0.025f, DollH = 0.213f;

        static readonly MarketLook[] Looks = (MarketLook[])System.Enum.GetValues(typeof(MarketLook));
        static readonly StallDesign[] Designs = (StallDesign[])System.Enum.GetValues(typeof(StallDesign));

        static bool IsWindow(MeshBuilder mb, int i) => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f && Mathf.Abs(mb.uvs[i].y - MeshBuilder.DayDark) < 1e-5f;

        /// <summary>A point of some face (sampled on a grid over each triangle) inside the test: null when none.</summary>
        static Vector3? AnyFacePoint(MeshBuilder mb, System.Func<Vector3, bool> inside)
        {
            for (int t = 0; t < mb.tris.Count; t += 3)
            {
                Vector3 a = mb.verts[mb.tris[t]], b = mb.verts[mb.tris[t + 1]], c = mb.verts[mb.tris[t + 2]];
                for (int i = 0; i <= 8; i++)
                    for (int j = 0; j <= 8 - i; j++)
                    {
                        var p = a + (b - a) * (i / 8f) + (c - a) * (j / 8f);
                        if (inside(p)) return p;
                    }
            }
            return null;
        }

        static Vector3? InDoll(MeshBuilder mb, float x, float z) =>
            AnyFacePoint(mb, p => p.y > 0.005f && p.y < DollH && (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < DollR * DollR);

        [Test]
        public void EveryMarketLookStaysInsideEveryMarketLot()
        {
            var s = Encyclopedia.Of(LotKind.Market);
            var fails = new List<string>();
            foreach (var look in Looks)
                foreach (float w in new[] { s.wMin, s.wMax })
                    foreach (float d in new[] { s.dMin, s.dMax })
                    {
                        var mb = new MeshBuilder();
                        Pieces.DrawMarketLook(mb, look, w, d, 11);
                        Assert.Greater(mb.TriangleCount, 500, $"{look}: drawn");
                        foreach (var v in mb.verts)
                        {
                            float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(-d / 2f - v.z, v.z - d / 2f));
                            if (past > Margin) { fails.Add($"{look} on {w:0.00} x {d:0.00}: {past:0.000} past the lot at {v}"); break; }
                        }
                    }
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#896 for the market: every window and vent dark by day and lit at night; the booth (AV1) has no window, only its horn
        /// lantern; the town halls stay within the market's vertex allowance.</summary>
        [Test]
        public void MarketWindowsAreDarkByDay_AndLampsLight()
        {
            foreach (var look in Looks)
            {
                var mb = new MeshBuilder();
                Pieces.DrawMarketLook(mb, look, 0.56f, 0.42f, 11);
                int windows = 0, lamps = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    if (mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) lamps++;
                    if (!IsWindow(mb, i)) continue;
                    windows++;
                    Assert.Less(mb.colors[i].grayscale, 0.32f, $"{look}: a window dark by day at {mb.verts[i]}");
                }
                Assert.Greater(lamps, 0, $"{look}: lights at night");
                if (look != MarketLook.AV1) Assert.Greater(windows, 0, $"{look}: its windows or vents are #896 windows");
                Assert.LessOrEqual(mb.VertexCount, Pieces.TownMarketVertexBudget, $"{look}: within the market's allowance");
            }
        }

        [Test]
        public void EveryStallStaysInsideItsFootprint_WithItsGoods()
        {
            foreach (var design in Designs)
            {
                var mb = new MeshBuilder();
                Pieces.DrawStall(mb, design, 22167);
                Pieces.StallGoods(mb, TownStalls.MaxLevel, TownStalls.MaxLevel, TownStalls.MaxLevel);
                foreach (var v in mb.verts)
                {
                    Assert.LessOrEqual(Mathf.Abs(v.x), SimLayout.StallW / 2f + Margin, $"{design}: the stall's side at {v}");
                    Assert.LessOrEqual(v.z, SimLayout.StallD / 2f + Margin, $"{design}: the stall's back at {v}");
                    Assert.GreaterOrEqual(v.z, -SimLayout.StallFrontReach - Margin, $"{design}: the stall's front at {v}");
                }
            }
        }

        /// <summary>#922 (research 35 §5): today's stock sat on the stallholder's spot and the level crates on the shopper's. Every design
        /// keeps both free, with the goods at the fullest, and the counter's underside open end to end for the kids (B54.s); the counter top
        /// stays at <see cref="MarketGeo.CounterTop"/>.</summary>
        [Test]
        public void EveryStallKeepsTheSellerShopperAndCrawlSpotsFree()
        {
            foreach (var design in Designs)
            {
                var mb = new MeshBuilder();
                Pieces.DrawStall(mb, design, 22167);
                float top = mb.verts.Where(v => Mathf.Abs(v.x) < 0.14f && Mathf.Abs(v.z) < 0.07f && v.y < 0.12f).Max(v => v.y);
                Assert.AreEqual(MarketGeo.CounterTop, top, 0.003f, $"{design}: the counter top");
                Pieces.StallGoods(mb, TownStalls.MaxLevel, TownStalls.MaxLevel, TownStalls.MaxLevel);
                Assert.IsNull(InDoll(mb, 0f, MarketScenes.BehindCounter), $"{design}: the stallholder's spot (0.09 behind) holds a part");
                Assert.IsNull(InDoll(mb, 0f, -MarketScenes.BeforeCounter), $"{design}: the shopper's spot (0.12 in front) holds a part");
                Assert.IsNull(InDoll(mb, 0.07f, -MarketScenes.BeforeCounter - 0.06f), $"{design}: the second shopper's spot holds a part");
                Assert.IsNull(AnyFacePoint(mb, p => Mathf.Abs(p.x) < 0.2f && p.y > 0.01f && p.y < 0.075f && Mathf.Abs(p.z) < 0.03f),
                    $"{design}: the way under the counter, end to end (B54.s)");
            }
        }

        [Test]
        public void TheMarketFollowsTheLean_AndTheTownPickIsPerBox()
        {
            int[] first = new int[2];
            for (int seed = 1; seed <= 200; seed++)
            {
                Assert.AreEqual(MarketLook.AV1, MarketLooks.LotLook(HouseSet.A, Era.Village, seed));
                Assert.AreEqual(MarketLook.CV1, MarketLooks.LotLook(HouseSet.C, Era.Village, seed));
                var a = MarketLooks.LotLook(HouseSet.A, Era.Town, seed); var c = MarketLooks.LotLook(HouseSet.C, Era.Town, seed);
                Assert.That(a, Is.EqualTo(MarketLook.AT1).Or.EqualTo(MarketLook.AT2), "an A box's town market is set A's");
                Assert.That(c, Is.EqualTo(MarketLook.CT1).Or.EqualTo(MarketLook.CT2), "a C box's town market is set C's");
                Assert.AreEqual(a, MarketLooks.LotLook(HouseSet.A, Era.Town, seed), "the same box, the same pick");
                if (a == MarketLook.AT1) first[0]++;
                if (c == MarketLook.CT1) first[1]++;
            }
            Assert.That(first[0], Is.InRange(70, 130), "about half the A boxes get AT1, half AT2");
            Assert.That(first[1], Is.InRange(70, 130), "about half the C boxes get CT1, half CT2");
        }

        [Test]
        public void TheStallsLean70_30_AndUseAllFourDesigns()
        {
            foreach (var lean in new[] { HouseSet.A, HouseSet.C })
                foreach (int box in new[] { 7, 20261029, 424242 })
                {
                    var n = new int[4];
                    for (int s = 0; s < 1000; s++) n[(int)MarketLooks.StallOf(lean, box, 22000 + s * 13 + (box & 0xFF))]++;
                    float leanShare = (lean == HouseSet.A ? n[0] + n[1] : n[2] + n[3]) / 1000f;
                    Assert.That(leanShare, Is.InRange(0.65f, 0.75f), $"lean {lean} box {box}: {leanShare:0.00} of the stalls in the lean's set");
                    Assert.IsTrue(n.All(k => k > 50), $"lean {lean} box {box}: every design shows ({string.Join(" ", n)})");
                    Assert.AreEqual(MarketLooks.StallOf(lean, box, 22013), MarketLooks.StallOf(lean, box, 22013), "per stall, deterministic");
                }
        }

        /// <summary>The layout sets the market's look and every stall's design from the box (no save data): the same box twice, the same
        /// picks; the cheats force a look and reroll the stalls, and clear.</summary>
        [Test]
        public void TheLayoutSetsTheMarketAndStallLooks()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(20261029, cfg));
            SimLayoutSource.Skip(sim, 200f, true);
            Assume.That(sim.State.era == Era.Town && sim.Settlement.Has(LotKind.Market), "a town with a market");
            var st = sim.Settlement;
            try
            {
                var L = new BoxLayout(); SimLayout.Fill(L, sim);
                var market = L.pieces.Single(p => p.kind == PieceKind.Market);
                Assert.AreEqual(MarketLooks.LotLook(st.Lean, Era.Town, st.Seed), MarketLooks.LotLookOf(market));
                Assert.AreEqual(st.Lean, market.houseSet);
                var stalls = L.pieces.Where(p => p.kind == PieceKind.Stall).ToList();
                Assert.Greater(stalls.Count, 0, "the town has stalls");
                foreach (var p in stalls)
                {
                    Assert.AreEqual(MarketLooks.StallOf(st.Lean, st.Seed, p.seed), MarketLooks.StallOf(p));
                    Assert.AreEqual(MarketLooks.IsSetA(MarketLooks.StallOf(p)) ? HouseSet.A : HouseSet.C, p.houseSet);
                }
                var again = new BoxLayout(); SimLayout.Fill(again, sim);
                CollectionAssert.AreEqual(L.pieces.Where(p => p.kind is PieceKind.Market or PieceKind.Stall).Select(p => p.variant).ToList(),
                    again.pieces.Where(p => p.kind is PieceKind.Market or PieceKind.Stall).Select(p => p.variant).ToList(), "the same box, the same picks");

                MarketLooks.Forced = MarketLook.CT2;
                MarketLooks.StallReroll = 3;
                var forced = new BoxLayout(); SimLayout.Fill(forced, sim);
                Assert.AreEqual(MarketLook.CT2, MarketLooks.LotLookOf(forced.pieces.Single(p => p.kind == PieceKind.Market)), "the cheat's look");
                foreach (var p in forced.pieces.Where(p => p.kind == PieceKind.Stall))
                    Assert.AreEqual(MarketLooks.StallOf(st.Lean, st.Seed, p.seed, 3), MarketLooks.StallOf(p), "the rerolled stalls");
            }
            finally { MarketLooks.Forced = null; MarketLooks.StallReroll = 0; }
        }

        /// <summary>B84.a: the setting-out crate comes from the hall's door. CT2's door is in its right gable end (the booth row has none in
        /// front), so the fetch point moves there; every other look keeps the sim's door before the front middle.</summary>
        [Test]
        public void TheCrateIsFetchedFromTheHallsDoor()
        {
            var lot = new Lot { kind = LotKind.Market, x = 0.3f, z = -0.2f, yaw = 90f, w = 0.56f, d = 0.42f };
            lot.doorX = lot.x; lot.doorZ = lot.z; // only its use below matters: a look with a front door returns it as it is
            foreach (var look in Looks)
            {
                var door = MarketLooks.HallDoor(lot, look);
                if (look != MarketLook.CT2) { Assert.AreEqual(new Vector2(lot.doorX, lot.doorZ), door, $"{look}: the sim's door"); continue; }
                Assert.IsTrue(Pieces.MarketDoorLocal(look, lot.w, lot.d, out var local));
                Assert.AreEqual(0.3f, local.x, 0.005f, "CT2: just out of its right gable end's door");
                var wp = Quaternion.Euler(0f, lot.yaw, 0f) * new Vector3(local.x, 0f, local.y);
                Assert.AreEqual(new Vector2(lot.x + wp.x, lot.z + wp.z), door);
                // a door is drawn there: a door-coloured face on the right gable end
                var mb = new MeshBuilder();
                Pieces.DrawMarketLook(mb, look, lot.w, lot.d, 11);
                // the door leaf is one quad (corners at its sill and head), so look for a face that spans the band, not a vertex inside it;
                // the falu-red boards (green under 0.15) are gapped round the door and don't count
                var leaf = Enumerable.Range(0, mb.VertexCount).Where(i => mb.normals[i].x > 0.9f && mb.verts[i].x > 0.22f && Mathf.Abs(mb.verts[i].z) < 0.05f
                    && mb.colors[i].g > 0.18f).Select(i => mb.verts[i].y).ToList();
                Assert.IsTrue(leaf.Count > 0 && leaf.Min() <= 0.05f && leaf.Max() >= 0.18f, "CT2: a door in the right gable end");
            }
        }
    }
}
