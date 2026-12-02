using System;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #432 (animation-specs.md B19; research 18 §5.5): the weir and the basket trap, the sim side.
    /// <list type="bullet">
    /// <item><b>When:</b> once per box, in the village era or later, once a canal flows out of the pond and the Keeper has placed fish (B16.e:
    /// no fishing of any kind before that) and some are left (<see cref="WeirDue"/>). Checked monthly, no dice.</item>
    /// <item><b>Where:</b> where the canal leaves the pond (Settlement.CanalMouth): an open lot on the water that claims no cells, so the
    /// canal keeps flowing and no path is cut. It stands in the water itself, so the flood band's rule (#431: nothing below the flood line)
    /// has nothing to keep it from; its bank spot is on dry ground.</item>
    /// <item><b>The morning lift:</b> once a view day at <see cref="WeirLiftFrom"/> (view hour 7) two villagers lift the trap
    /// (View/CampLife.Weir.cs plays it). What is in it is hashed per day (<see cref="WeirLiftPlan"/>: 1 in 3 empty, else 1-3 fish) and
    /// settled by <see cref="WeirLift"/>: each fish through the fishers' catch (<see cref="FishCatch"/>), so the pond's floor and the spring
    /// pause hold (#422); a trap that would take the stock below the floor comes up with fewer, or empty. The fish go to the fish basket
    /// (the fish chain, #543).</item>
    /// </list>
    /// Old saves need no migration: a village with a canal and fish builds the weir by the monthly rule.
    /// </summary>
    public partial class SimCore
    {
        // ---------------------------------------------------------------- tuning [est]
        /// <summary>The morning lift's window (view hours): it starts at 7 (B19) and, if the box was busy at 7 (nobody free, a storm), up to 8.</summary>
        public const float WeirLiftFrom = 7f, WeirLiftUntil = 8f;
        /// <summary>The share of mornings the trap comes up empty (B19: 1 in 3), and the most fish in it (1-3 otherwise).</summary>
        public const float WeirEmptyShare = 1f / 3f;
        public const int WeirFishMax = 3;

        /// <summary>The weir was built (the view plays the build scene once).</summary>
        public event Action WeirBuilt;

        // ---------------------------------------------------------------- what stands
        /// <summary>The weir stands (once built it stays).</summary>
        public bool WeirStands => EcologyOn && State.eco.weirMonth >= 0;
        public long WeirMonth => EcologyOn ? State.eco.weirMonth : -1;
        /// <summary>The view day of the last lift (-1 never), how many lifts and fish so far.</summary>
        public long WeirLiftDay => EcologyOn ? State.eco.weirLiftDay : -1;
        public int WeirLifts => EcologyOn ? State.eco.weirLifts : 0;
        public int WeirFishCaught => EcologyOn ? State.eco.weirFishCaught : 0;

        /// <summary>A canal flows out of the pond (a canal cell with the pond's water beside it, Settlement.CanalMouth).</summary>
        public bool CanalFlows => Config.settle && Settlement != null && Settlement.CanalMouth(out _, out _, out _, out _, out _);

        /// <summary>The people would build the weir now: not yet built, a village or a town, fish placed and some left, a canal flowing out of
        /// the pond. Read-only, no dice.</summary>
        public bool WeirDue => EcologyOn && !WeirStands && State.era >= Era.Village && LifeIsPlaced(LifeSpecies.Fish) && EcoFish > 0 && CanalFlows;

        // ---------------------------------------------------------------- the month
        /// <summary>Monthly, after the pens (no dice): the weir is built once, when it is due and the canal's mouth is free.</summary>
        void WeirStep()
        {
            if (WeirDue) BuildWeir(false);
        }

        /// <summary>Lay out and build the weir now (once). With <paramref name="force"/> it stands without a lot when no canal flows (the cheat
        /// in a box with no canal). The lot, or null.</summary>
        Lot BuildWeir(bool force)
        {
            var e = State.eco;
            if (e.weirMonth >= 0) return Settlement?.Weir();
            Lot lot = Config.settle && Settlement != null ? Settlement.Weir() ?? Settlement.AddWeirLot() : null;
            if (lot == null && !force) return null;
            e.weirMonth = State.month; e.weirBuiltSeen = false;
            var keeper = PenKeeper();
            string who = keeper != null ? keeper.name : "The people";
            Chronicle("weir", $"{who} drove a fence of stakes across the channel where it leaves the pond and set a woven basket in the gap. Most mornings after that there was a fish in it.", 0.5f, keeper?.id ?? -1, -1);
            WeirBuilt?.Invoke();
            return lot;
        }

        // ---------------------------------------------------------------- the morning lift
        /// <summary>The trap's luck on view day <paramref name="day"/> (hashed, the same in the view and the sim): 0 = empty (1 in 3), else 1 to
        /// <see cref="WeirFishMax"/> fish. What the stock allows is <see cref="WeirLift"/>'s.</summary>
        public static int WeirLiftPlan(int seed, long day)
        {
            int d = (int)(day & 0x7fffffff);
            if (Terrain.Hash3(seed, d, 4320) < WeirEmptyShare) return 0;
            return 1 + Math.Min(WeirFishMax - 1, (int)(Terrain.Hash3(seed, d, 4321) * WeirFishMax));
        }

        /// <summary>A lift is due on view day <paramref name="day"/> at view hour <paramref name="hour"/>: the weir stands, it is the morning's
        /// window, nobody lifted it today, and there is open water.</summary>
        public bool WeirLiftDue(long day, float hour) => WeirStands && hour >= WeirLiftFrom && hour < WeirLiftUntil && State.eco.weirLiftDay != day && OpenWater;

        /// <summary>B19: the morning lift on view day <paramref name="day"/>, settled once: the day's fish (<see cref="WeirLiftPlan"/>) each through
        /// the fishers' catch (never below the floor; none while the take pauses), into the fish basket. The fish caught (0: empty), or -1 when
        /// there is no weir or it was lifted today.</summary>
        public int WeirLift(long day)
        {
            if (!WeirStands || State.eco.weirLiftDay == day) return -1;
            var e = State.eco;
            e.weirLiftDay = day; e.weirLifts++;
            int want = FishingWater ? WeirLiftPlan(State.seed, day) : 0, caught = 0;
            for (int i = 0; i < want; i++)
            {
                if (!FishCatch()) break; // the floor (#422): the trap comes up with fewer
                caught++;
                FishToBasket();
            }
            e.weirFishCaught += caught;
            return caught;
        }

        /// <summary>The view played the weir's build scene: it is not played again.</summary>
        public bool WeirBuildSeen => !EcologyOn || State.eco.weirBuiltSeen;
        public void AckWeirBuild() { if (EcologyOn) State.eco.weirBuiltSeen = true; }

        // ---------------------------------------------------------------- debug (#432 block)
        /// <summary>Debug ("Build the weir now"): the fish placed if none are (and the stock topped up above the floor), a canal dug from the
        /// pond if none flows, then the weir built now whatever the era (still once). What happened, in words.</summary>
        public string DebugWeirNow()
        {
            if (!EcologyOn) return "the ecology is off";
            if (WeirStands) { State.eco.weirBuiltSeen = false; return "the weir stands already (its build plays again)"; }
            if (EcoFish == 0 && DebugPlaceNearCamp(LifeSpecies.Fish) < 0) return "no fish, and no water to place them";
            State.eco.fish = Math.Max(State.eco.fish, (int)EcoModel.Floor(LifeSpecies.Fish) + WeirFishMax + 2);
            string dug = "";
            if (Config.settle && Settlement != null && !CanalFlows) dug = DebugDigCanalFromPond() ? "a canal dug from the pond, " : "no canal could be dug, ";
            var lot = BuildWeir(true);
            return dug + (lot != null ? $"the weir at ({lot.x:0.00}, {lot.z:0.00}), the bank at ({lot.doorX:0.00}, {lot.doorZ:0.00})" : "the weir (no canal mouth for its lot)");
        }

        /// <summary>Debug: dig a short canal out of the pond toward the green (a dry free cell about 0.5 u from the water, nearest the green).</summary>
        public bool DebugDigCanalFromPond()
        {
            var st = Settlement; var map = st.Map;
            int best = -1; float bd = float.MaxValue;
            for (int c = 0; c < SiteMap.N; c++)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                if (i < 4 || j < 4 || i >= SiteMap.NX - 4 || j >= SiteMap.NZ - 4) continue;
                if (map.Water(c) || map.lot[c] != 0 || map.Green(c) || map.Laid(c)) continue;
                float wd = map.waterDist[c];
                if (wd < 0.45f || wd > 0.65f) continue;
                float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), map.greenX, map.greenZ);
                if (d < 0.6f) continue; // off the green's middle
                if (d < bd) { bd = d; best = c; }
            }
            return best >= 0 && st.DebugDigCanal(SiteMap.CXc(best), SiteMap.CZc(best)) && CanalFlows;
        }

        /// <summary>Debug ("Weir lift now"): forget today's lift so it can be lifted again now.</summary>
        public void DebugWeirLiftAgain() { if (EcologyOn) State.eco.weirLiftDay = -1; }
    }
}
