using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #925 (building looks wave 2, the trades): the shop, bakery, guildhall, smithy, workshops and village trade buildings in their approved
    /// looks (View/PiecesTrades.cs). They stay inside their lots, their windows are dark by day, the pick (set by the lean, option by the
    /// lot) is fixed per building and follows the lean, and the spots people use are where they were (the anvil, tub and stack, the
    /// guildhall's tower door, the workshops' yards) or where the new looks put them (the bakery's door on the front right, B58.c).
    /// The same sweeps run offline: <c>Tools/HouseBench trades fit | windows</c>.
    /// </summary>
    public class TradeLookTests
    {
        const float Margin = 0.004f;

        static readonly PieceKind[] Kinds = { PieceKind.Shop, PieceKind.Bakery, PieceKind.Guildhall, PieceKind.Smithy, PieceKind.Workshop };

        static LotKind LotOf(PieceKind k) => k switch
        {
            PieceKind.Shop => LotKind.Shop, PieceKind.Bakery => LotKind.Bakery, PieceKind.Guildhall => LotKind.Guildhall,
            PieceKind.Smithy => LotKind.Smithy, _ => LotKind.Workshop,
        };

        /// <summary>Every look: kind, era, set, option, trade (a town workshop's house differs by trade: the tanner's slate).</summary>
        static IEnumerable<(PieceKind k, Era e, HouseSet s, int opt, Pieces.Trade t)> EveryLook()
        {
            foreach (var k in Kinds)
                foreach (var e in new[] { Era.Village, Era.Town })
                    foreach (var s in new[] { HouseSet.A, HouseSet.C })
                        for (int opt = 0; opt <= 1; opt++)
                        {
                            if (opt == 1 && !(k == PieceKind.Shop || k == PieceKind.Bakery)) continue;
                            if (k == PieceKind.Workshop && e == Era.Town)
                                for (int t = 0; t < Pieces.TradeCount; t++) yield return (k, e, s, opt, (Pieces.Trade)t);
                            else yield return (k, e, s, opt, Pieces.Trade.Weaver);
                        }
        }

        static MeshBuilder Draw((PieceKind k, Era e, HouseSet s, int opt, Pieces.Trade t) it, float w, float d, int seed = 11)
        {
            var mb = new MeshBuilder();
            Pieces.DrawTradeLook(mb, it.k, it.e, it.s, it.opt, w, d, seed, it.t);
            return mb;
        }

        static string Name((PieceKind k, Era e, HouseSet s, int opt, Pieces.Trade t) it) => $"{it.k} {it.e} {it.s}{it.opt + 1}{(it.k == PieceKind.Workshop && it.e == Era.Town ? " " + it.t : "")}";

        /// <summary>Inside the lot on every corner of the kind's size range (Encyclopedia); only the guildhall's spire eave may reach over the
        /// street in front, high up (<see cref="Pieces.SpireOverStreet"/>). A town workshop's yard is TradeWorkshop's, unchanged by #925 (it
        /// already reaches past the lot's side and front): only its house is checked here.</summary>
        [Test]
        public void EveryTradeLookStaysInsideItsLot()
        {
            var fails = new List<string>();
            int drawn = 0;
            foreach (var it in EveryLook())
            {
                var s = Encyclopedia.Of(LotOf(it.k));
                foreach (float w in new[] { s.wMin, s.wMax })
                    foreach (float d in new[] { s.dMin, s.dMax })
                    {
                        var mb = Draw(it, w, d);
                        drawn++;
                        float worst = 0f; Vector3 at = default;
                        foreach (var v in mb.verts)
                        {
                            if (v.y < 0.001f) continue;
                            float front = -d / 2f - v.z;
                            if (it.k == PieceKind.Guildhall && v.y > Pieces.SpireAbove && front <= Pieces.SpireOverStreet) front = 0f; // the spire's eave
                            float past = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(front, v.z - d / 2f));
                            if (past > worst) { worst = past; at = v; }
                        }
                        if (worst > Margin) fails.Add($"{Name(it)} on {w:0.00} x {d:0.00}: {worst:0.000} u past the lot at {at}");
                    }
            }
            Assert.Greater(drawn, 100);
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#896 for the trades: every window (and the shop's opening, the forge door) is a lamp with no daytime glow and a dark day
        /// colour (set A's horn pane the one pale pane); every look has a window on its back wall (owner 2026-12-06).</summary>
        [Test]
        public void EveryTradeLooksWindowsAreDarkByDay_AndOneIsAtTheBack()
        {
            var horn = Pieces.HornPane.linear;
            foreach (var it in EveryLook())
            {
                var mb = Draw(it, 0.44f, 0.42f);
                int windows = 0, back = 0;
                for (int i = 0; i < mb.VertexCount; i++)
                {
                    if (!(mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) || mb.uvs[i].y > 0f) continue; // not a lamp, or a lantern's or fire's glow
                    windows++;
                    Assert.AreEqual(MeshBuilder.DayDark, mb.uvs[i].y, 1e-5f, $"{Name(it)}: a window has no daytime glow");
                    if (mb.normals[i].z > 0.9f && mb.verts[i].z > -0.02f) back++;
                    var c = mb.colors[i];
                    if (Mathf.Abs(c.g / c.r - horn.g / horn.r) < 0.05f && Mathf.Abs(c.b / c.r - horn.b / horn.r) < 0.05f && c.r > horn.r * 0.85f) continue;
                    Assert.Less(c.grayscale, 0.32f, $"{Name(it)}: dark by day at {mb.verts[i]}");
                }
                Assert.GreaterOrEqual(windows, 12, $"{Name(it)}: windows are lamps");
                Assert.GreaterOrEqual(back, 4, $"{Name(it)}: a window on the back wall");
            }
        }

        /// <summary>One look per building, no upgrade: the pick is a pure function of the box's seed, the lot and the lean, and the same
        /// pick draws the same mesh.</summary>
        [Test]
        public void ThePickIsFixedPerBuilding()
        {
            TradeLooks.ClearOverrides();
            for (int seed = 1; seed < 30; seed++)
                for (int lot = 1; lot < 40; lot++)
                {
                    TradeLooks.Pick(seed, lot, HouseSet.A, out var s1, out int o1);
                    TradeLooks.Pick(seed, lot, HouseSet.A, out var s2, out int o2);
                    Assert.AreEqual(s1, s2); Assert.AreEqual(o1, o2);
                    Assert.AreEqual(HouseLooks.RollSet(seed, lot, HouseSet.A), s1, "the homes' own set roll");
                    Assert.That(o1 == 0 || o1 == 1);
                }
            var a = Draw((PieceKind.Shop, Era.Town, HouseSet.C, 1, Pieces.Trade.Weaver), 0.38f, 0.36f, 5);
            var b = Draw((PieceKind.Shop, Era.Town, HouseSet.C, 1, Pieces.Trade.Weaver), 0.38f, 0.36f, 5);
            Assert.AreEqual(a.VertexCount, b.VertexCount);
            for (int i = 0; i < a.VertexCount; i += 7) Assert.AreEqual(a.verts[i], b.verts[i]);
            // the four designs differ
            var counts = new HashSet<int>();
            foreach (var s in new[] { HouseSet.A, HouseSet.C })
                for (int o = 0; o <= 1; o++) counts.Add(Draw((PieceKind.Bakery, Era.Town, s, o, Pieces.Trade.Weaver), 0.46f, 0.42f).VertexCount);
            Assert.AreEqual(4, counts.Count, "bakery A1, A2, C1, C2 are four designs");
            // a cheat's choice wins until dropped
            TradeLooks.Override(7, 3, HouseSet.C, 1);
            TradeLooks.Pick(7, 3, HouseSet.A, out var cs, out int co);
            Assert.AreEqual((HouseSet.C, 1), (cs, co));
            TradeLooks.ClearOverrides();
            TradeLooks.Pick(7, 3, HouseSet.A, out cs, out co);
            Assert.AreEqual((TradeLooks.SetOf(7, 3, HouseSet.A), TradeLooks.OptionOf(7, 3)), (cs, co));
        }

        /// <summary>The set mix follows the lean (about 70/30, the house rule), both ways; the options split about half and half.</summary>
        [Test]
        public void TheSetMixFollowsTheLean()
        {
            TradeLooks.ClearOverrides();
            foreach (var lean in new[] { HouseSet.A, HouseSet.C })
            {
                int n = 0, favoured = 0, second = 0;
                for (int seed = 1; seed <= 60; seed++)
                    for (int lot = 1; lot <= 30; lot++)
                    {
                        TradeLooks.Pick(seed, lot, lean, out var s, out int o);
                        n++; if (s == lean) favoured++; if (o == 1) second++;
                    }
                Assert.AreEqual(HouseLooks.LeanShare, favoured / (float)n, 0.04f, $"lean {lean}: share in the favoured set");
                Assert.AreEqual(0.5f, second / (float)n, 0.05f, $"lean {lean}: share of option 2");
            }
        }

        static int Near(MeshBuilder mb, Vector2 xz, float r, float y0, float y1)
        {
            int n = 0;
            foreach (var v in mb.verts) if ((new Vector2(v.x, v.z) - xz).magnitude < r && v.y >= y0 && v.y <= y1) n++;
            return n;
        }

        static void Close(Vector2 want, Vector2 got, string what)
        {
            Assert.AreEqual(want.x, got.x, 1e-5f, $"{what} x"); Assert.AreEqual(want.y, got.y, 1e-5f, $"{what} y");
        }

        /// <summary>The spots people use stay put: the smithy's anvil (-0.15 w, -0.36 d), its tub 0.12 to the right and its stack (0.28 w,
        /// 0.1) as Pieces.Smithy had them, drawn there in both looks; the guildhall's tower door where TownGuildhall had it; a town workshop's
        /// house clear of its yard (TradeWorkshop's, at (0.3 w, -0.2 d)).</summary>
        [Test]
        public void TheKeptSpotsStayPut()
        {
            foreach (var (w, d) in new[] { (0.4f, 0.38f), (0.44f, 0.42f) })
            {
                // within 1e-5: Mono's floats differ from the exact Vector2 equality in the last bits
                Close(new Vector2(-w * 0.15f, -d * 0.36f), Pieces.SmithyAnvil(w, d), "anvil");
                Close(new Vector2(-w * 0.15f + 0.12f, -d * 0.36f), Pieces.SmithyTub(w, d), "tub");
                Close(new Vector2(w * 0.28f, 0.1f), Pieces.SmithyStack(w, d), "stack");
                foreach (var e in new[] { Era.Village, Era.Town })
                {
                    var mb = Draw((PieceKind.Smithy, e, HouseSet.A, 0, Pieces.Trade.Weaver), w, d);
                    Assert.Greater(Near(mb, Pieces.SmithyAnvil(w, d), 0.04f, 0.06f, 0.08f), 8, $"{e} smithy: the anvil's face at its spot");
                    Assert.Greater(Near(mb, Pieces.SmithyTub(w, d), 0.04f, 0.04f, 0.065f), 8, $"{e} smithy: the tub at its spot");
                    Assert.Greater(Near(mb, Pieces.SmithyStack(w, d), 0.07f, 0.5f, 0.7f), 8, $"{e} smithy: the stack over the roof at its spot");
                }
            }
            foreach (var (w, d) in new[] { (0.5f, 0.44f), (0.54f, 0.5f) })
            {
                // TownGuildhall's numbers (dev before #925): the hall's depth, its front, the tower 0.05 before it
                float hd = Mathf.Min(d * 0.62f, 0.3f), hz = d / 2f - hd / 2f - 0.03f, ty = hz - hd / 2f - 0.05f;
                var door = Pieces.GuildhallTowerDoor(w, d);
                Assert.AreEqual(0f, door.x, 1e-5f); Assert.AreEqual(ty - 0.075f, door.y, 1e-5f);
                var mb = Draw((PieceKind.Guildhall, Era.Town, HouseSet.A, 0, Pieces.Trade.Weaver), w, d);
                Assert.Greater(Near(mb, door, 0.05f, 0.01f, 0.15f), 8, "the tower door drawn at its spot");
                Assert.Greater(mb.verts.Max(v => v.y), 0.9f, "the clock tower stands over the roofs");
            }
            foreach (var s in new[] { HouseSet.A, HouseSet.C })
            {
                const float w = 0.42f, d = 0.4f;
                var mb = Draw((PieceKind.Workshop, Era.Town, s, 0, Pieces.Trade.Cooper), w, d);
                float right = float.MinValue;
                foreach (var v in mb.verts) right = Mathf.Max(right, v.x);
                Assert.Less(right, w * 0.3f - 0.1f, $"set {s} workshop: its house stays left of the yard");
            }
        }

        /// <summary>The spots the new looks move (B58.c's crust-wait, B90's counter): the bakery's door on the front right in every look, the
        /// hatch counter on the left, the bench of loaves clear of the door; the shop's counter left of its door. All inside the lot.</summary>
        [Test]
        public void TheBakeryDoorIsOnTheFrontRight_TheCountersLeftOfTheDoors()
        {
            foreach (var e in new[] { Era.Village, Era.Town })
                foreach (var s in new[] { HouseSet.A, HouseSet.C })
                    for (int o = 0; o <= 1; o++)
                    {
                        const float w = 0.46f, d = 0.42f;
                        Assert.IsTrue(Pieces.TradeLookFace(PieceKind.Bakery, e, s, o, w, d, out var f));
                        string what = $"bakery {e} {s}{o + 1}";
                        Assert.Greater(f.door.x, 0f, $"{what}: the door right of the middle");
                        Assert.Less(f.door.y, -d / 2f + 0.25f, $"{what}: the door on the front");
                        Assert.GreaterOrEqual(f.door.y, -d / 2f, $"{what}: the door inside the lot");
                        Assert.IsTrue(f.hasBench, $"{what}: the bench of loaves");
                        Assert.Greater(f.door.x - f.bench.x, 0.1f, $"{what}: the bench clear of the door");
                        Assert.Less(f.bench.y, f.frontZ, $"{what}: the bench before the wall");
                        if (e == Era.Town)
                        {
                            Assert.IsTrue(f.hasCounter, $"{what}: the hatch counter");
                            Assert.Less(f.counter.x, f.door.x - 0.05f, $"{what}: the counter left of the door");
                            Assert.Greater(f.counterY, 0.03f); Assert.Less(f.counterY, 0.15f, $"{what}: the counter at a doll's chest");
                        }
                        Assert.IsTrue(Pieces.TradeLookFace(PieceKind.Shop, e, s, o, 0.38f, 0.36f, out var sf));
                        Assert.IsTrue(sf.hasCounter, $"shop {e} {s}{o + 1}: a counter");
                        Assert.Less(sf.counter.x, sf.door.x, $"shop {e} {s}{o + 1}: the counter left of the door");
                    }
        }

        /// <summary>Tester 2026-12-07 (people stood inside the town workshop's house and the guildhall): every trade look's body (each triangle
        /// that reaches above <see cref="Pieces.BodyFloor"/>: walls, roof, eaves, chimney, tower) is inside the boxes PeopleView keeps the dolls
        /// out of, on every corner of the kind's lot range, both sets, village and town, every option and trade; the guildhall's spire eave
        /// over the street (above <see cref="Pieces.SpireAbove"/>) excepted. The spots people use there stay outside: the smithy's anvil and
        /// tub, the guildhall's tower door, the lot's door. The tester's own case: the festival's walkers at the workshop's lot middle line,
        /// x 0, were inside the house; they are pushed out of it now.</summary>
        [Test]
        public void EveryTradeLooksBodyIsKeptOut()
        {
            var fails = new List<string>();
            var boxes = new List<Vector4>();
            int looks = 0;
            foreach (var it in EveryLook())
            {
                var spec = Encyclopedia.Of(LotOf(it.k));
                foreach (float w in new[] { spec.wMin, spec.wMax })
                    foreach (float d in new[] { spec.dMin, spec.dMax })
                    {
                        looks++;
                        var p = new PieceData { kind = it.k, era = it.e, houseSet = it.s, houseLook = it.opt, w = w, d = d, seed = 11, variant = (int)it.t + 1 };
                        PeopleView.TradeBodyBoxes(p, boxes);
                        if (boxes.Count == 0) { fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: no body box"); continue; }
                        bool In(float x, float z, float pad) { foreach (var b in boxes) if (Mathf.Abs(x - b.x) < b.z + pad && Mathf.Abs(z - b.y) < b.w + pad) return true; return false; }
                        var mb = Draw(it, w, d);
                        float above = Pieces.BodyFloor(mb);
                        float worst = 0f; Vector3 at = default;
                        for (int i = 0; i + 2 < mb.tris.Count; i += 3)
                        {
                            Vector3 a = mb.verts[mb.tris[i]], b = mb.verts[mb.tris[i + 1]], c = mb.verts[mb.tris[i + 2]];
                            if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= above) continue;
                            foreach (var v in new[] { a, b, c })
                            {
                                if (it.k == PieceKind.Guildhall && it.e == Era.Town && v.y > Pieces.SpireAbove) continue; // the spire, over heads
                                if (In(v.x, v.z, 1e-4f)) continue;
                                float out1 = float.MaxValue;
                                foreach (var bx in boxes) out1 = Mathf.Min(out1, Mathf.Max(Mathf.Abs(v.x - bx.x) - bx.z, Mathf.Abs(v.z - bx.y) - bx.w));
                                if (out1 > worst) { worst = out1; at = v; }
                            }
                        }
                        if (worst > 0f) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: body {worst:0.000} u outside the keep-out at {at}");
                        if (In(0f, -d / 2f - 0.07f, 0f)) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: the lot's door is kept out");
                        if (it.k == PieceKind.Smithy)
                            foreach (var sp in new[] { Pieces.SmithyAnvil(w, d), Pieces.SmithyTub(w, d) })
                                if (In(sp.x, sp.y, 0f)) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: the anvil or tub at {sp} is kept out");
                        if (it.k == PieceKind.Guildhall && it.e == Era.Town)
                        {
                            var door = Pieces.GuildhallTowerDoor(w, d) + new Vector2(0f, -0.03f);
                            if (In(door.x, door.y, 0f)) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: the tower door's step at {door} is kept out");
                            if (In(w * 0.3f, door.y + 0.03f, 0f)) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: the open ground beside the tower is kept out");
                        }
                        if (it.k == PieceKind.Workshop && it.e == Era.Town)
                            for (float z = -0.14f; z <= 0.07f; z += 0.01f)
                            {
                                float x = 0f, zz = z;
                                foreach (var b in boxes) CrowdAvoid.KeepOutBox(ref x, ref zz, b.x, b.y, b.z, b.w, 0f);
                                if (In(x, zz, -1e-4f)) fails.Add($"{Name(it)} {w:0.00}x{d:0.00}: a doll at (0, {z:0.00}) stays inside the house");
                            }
                    }
            }
            Assert.Greater(looks, 100);
            Assert.IsEmpty(fails, string.Join(System.Environment.NewLine, fails));
        }

        /// <summary>Every trade piece through Pieces.Draw (a town workshop with its yard, each trade, each set) within its vertex budget.</summary>
        [Test]
        public void EveryTradeLookIsWithinItsVertexBudget()
        {
            foreach (var k in Kinds)
                foreach (var e in new[] { Era.Village, Era.Town })
                    foreach (var s in new[] { HouseSet.A, HouseSet.C })
                        for (int o = 0; o <= 1; o++)
                            for (int v = 0; v <= (k == PieceKind.Workshop ? 3 : 0); v++)
                            {
                                var spec = Encyclopedia.Of(LotOf(k));
                                var mb = new MeshBuilder();
                                Pieces.Draw(mb, new PieceData { kind = k, era = e, w = spec.wMax, d = spec.dMax, seed = 3, variant = v, houseSet = s, houseLook = o }, q => q);
                                Assert.Greater(mb.VertexCount, 0);
                                Assert.LessOrEqual(mb.VertexCount, Pieces.VertexBudgetOf(k), $"{k} {e} {s}{o + 1} variant {v}: {mb.VertexCount} verts");
                            }
        }
    }
}
