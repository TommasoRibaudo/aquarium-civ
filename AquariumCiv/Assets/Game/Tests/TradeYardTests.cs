using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>Tester 2026-12-07: the town workshop's drawn yard (its trade props, 1.25x, reaching past the lot) stood in the town fountain's
    /// basin (living-land town, seed 7: 0.034 u). Every grown town keeps each workshop's yard clear of every fountain, the church square's
    /// furniture and the plaza's stall counters (<see cref="TradeYards"/>).</summary>
    public class TradeYardTests
    {
        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A box lived <paramref name="years"/> years with its building slots open (the old slice's ground), with two workshops and a
        /// bakery raised by hand once it is a town, so every seed has a yard to measure.</summary>
        static SimCore Grown(int seed, int years)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            bool added = false;
            while (sim.State.month < years * 12L)
            {
                Month(sim);
                if (!added && sim.State.era == Era.Town) { added = true; AddTrades(sim); }
            }
            return sim;
        }

        /// <summary>A living land staged to a town the way the debug panel's "Jump: a town box" does (CampCheats.StageVillage: the village
        /// forced, fed and given wood for five three-year skips, the town forced and four more, a bakery), then two workshops.</summary>
        static SimCore Staged(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, ecology = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            void Grow(int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    sim.State.population = System.Math.Max(sim.State.population, 26);
                    sim.State.wood = 2000f; sim.State.food = System.Math.Max(sim.State.food, 200f);
                    for (int y = 0; y < 3; y++)
                    {
                        sim.Advance(sim.Config.StepHours * SimConfig.MonthsPerYear);
                        if (sim.State.eraReady) sim.AdvanceEra();
                    }
                }
            }
            sim.ForceNextEra(); Grow(5);
            sim.ForceNextEra(); Grow(4);
            AddTrades(sim);
            for (int m = 0; m < 24; m++) Month(sim);
            return sim;
        }

        static void AddTrades(SimCore sim)
        {
            foreach (var t in new[] { BuildingType.Bakery, BuildingType.Workshop, BuildingType.Workshop })
                sim.DebugBuild(t);
        }

        /// <summary>Each workshop yard that comes within <see cref="TradeYards.FurnitureClear"/> of a fountain or square furniture, with its gap.</summary>
        static List<string> Clashes(Settlement st)
        {
            var bad = new List<string>();
            var fs = new List<(float x, float z)>();
            var fu = new List<(float x, float z, float yaw, float w, float d)>();
            TradeYards.Fountains(st, fs);
            TradeYards.Furniture(st, fu);
            foreach (var l in st.Lots)
            {
                if (l.retired || !TradeYards.Yard(l, out float yx, out float yz, out float yw, out float yd)) continue;
                foreach (var (fx, fz) in fs)
                {
                    float g = TradeYards.GapToFountain(yx, yz, l.yaw, yw, yd, fx, fz);
                    if (g < TradeYards.FurnitureClear) bad.Add($"{l.kind} #{l.id} yard {g:0.000} from the fountain at ({fx:0.00}, {fz:0.00})");
                }
                foreach (var t in fu)
                {
                    float g = SiteMap.RectGap(yx, yz, l.yaw, yw, yd, t.x, t.z, t.yaw, t.w, t.d);
                    if (g < TradeYards.FurnitureClear) bad.Add($"{l.kind} #{l.id} yard {g:0.000} from furniture at ({t.x:0.00}, {t.z:0.00})");
                }
            }
            return bad;
        }

        static int Yards(Settlement st)
        {
            int n = 0;
            foreach (var l in st.Lots) if (!l.retired && TradeYards.HasYard(l.kind)) n++;
            return n;
        }

        static void Check(SimCore sim, string what)
        {
            // Ignore, not Assume: Unity's Mono grows some seeds differently from .NET, and an inconclusive fails CI
            if (sim.State.era != Era.Town) Assert.Ignore(what + ": no town on this runtime");
            var st = sim.Settlement;
            Assert.That(Yards(st), Is.GreaterThan(0), what + ": a workshop stands");
            var bad = Clashes(st);
            Assert.That(bad, Is.Empty, $"{what}: {Yards(st)} yards\n" + string.Join("\n", bad));
        }

        /// <summary>The tester's box ("Jump: a town box" on a living land) and others like it.</summary>
        [TestCase(7), TestCase(1), TestCase(3), TestCase(5), TestCase(9), TestCase(11), TestCase(13), TestCase(15)]
        public void LivingLandTownYardsKeepOffTheFountainAndTheSquares(int seed) => Check(Staged(seed), $"living land, seed {seed}");

        /// <summary>The old slice's towns, grown for 60 years.</summary>
        [TestCase(7), TestCase(3), TestCase(11)]
        public void OldSliceTownYardsKeepOffTheFountainAndTheSquares(int seed) => Check(Grown(seed, 60), $"old slice, seed {seed}");

        /// <summary>The shape the placer measures is the drawn one: the yard rect holds the workshop's props (PiecesTown.TradeWorkshop) and
        /// reaches past the lot's right side and front, as the screenshot showed.</summary>
        [Test]
        public void TheYardReachesPastTheLot()
        {
            float w = 0.4f, d = 0.42f;
            Assert.That(TradeYards.Yard(LotKind.Workshop, 0f, 0f, 0f, w, d, out float yx, out float yz, out float yw, out float yd), Is.True);
            Assert.That(yx + yw / 2f, Is.GreaterThan(w / 2f + 0.05f), "the cloth line's far post stands past the lot's right side");
            Assert.That(yz - yd / 2f, Is.LessThan(-d / 2f - 0.05f), "the props stand out in front of the lot");
            Assert.That(TradeYards.Yard(LotKind.Bakery, 0f, 0f, 0f, w, d, out _, out _, out _, out _), Is.False, "the bakery keeps inside its lot");
        }

        [Test]
        public void AFountainBesideAYardIsAClash()
        {
            // a workshop facing −z at the origin; a fountain just right of its yard
            TradeYards.Yard(LotKind.Workshop, 0f, 0f, 0f, 0.4f, 0.42f, out float yx, out float yz, out float yw, out float yd);
            float fx = yx + yw / 2f + TradeYards.FountainR + 0.01f;
            Assert.That(TradeYards.GapToFountain(yx, yz, 0f, yw, yd, fx, yz), Is.LessThan(TradeYards.FurnitureClear));
            Assert.That(TradeYards.GapToFountain(yx, yz, 0f, yw, yd, fx + 0.05f, yz), Is.GreaterThanOrEqualTo(TradeYards.FurnitureClear));
        }
    }
}
