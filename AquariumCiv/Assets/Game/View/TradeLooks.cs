// #925 (building looks wave 2, the trades; decisions.md 2026-12-07 "Trades looks"): which look a trade building shows. View only: the Sim is
// not touched (the economy never shifts). A shop or bakery takes one of its set's two designs, one look per building, no upgrade; the
// set follows the house rule (the box's lean, about 70/30: HouseLooks.RollSet, the homes' own roll). The guildhall (town), the smithy and
// the town workshops' yards are shared by both sets; the village guildhall and every workshop's house follow the set too.
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static class TradeLooks
    {
        /// <summary>The salt of the option roll (A1 or A2, C1 or C2), apart from the set's (HouseLooks' 894).</summary>
        public const int OptionSalt = 925;

        /// <summary>The kinds drawn by <see cref="Pieces.DrawTradeLook"/>.</summary>
        public static bool IsTrade(PieceKind k) => k == PieceKind.Shop || k == PieceKind.Bakery || k == PieceKind.Guildhall || k == PieceKind.Smithy || k == PieceKind.Workshop;

        /// <summary>The set of the trade building on lot <paramref name="lotId"/>: the box's lean <see cref="HouseLooks.LeanShare"/> of the
        /// time, like a home's (the same hash: a home rebuilt on the lot would roll the same set).</summary>
        public static HouseSet SetOf(int seed, int lotId, HouseSet lean) => HouseLooks.RollSet(seed, lotId, lean);

        /// <summary>The building's option within its set (0: A1 / C1, 1: A2 / C2), half and half, fixed for the lot.</summary>
        public static int OptionOf(int seed, int lotId) => AquariumCiv.Sim.Settle.Terrain.Hash3(seed, lotId, OptionSalt) < 0.5f ? 0 : 1;

        /// <summary>The debug panel's choices (<see cref="CampCheats.TradeLookHere"/>): lot id to set and option, for this box's seed only.</summary>
        static readonly Dictionary<(int seed, int lot), (HouseSet set, int option)> overrides = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => overrides.Clear();

        /// <summary>The look of the trade building on <paramref name="lotId"/>: a cheat's choice if any, else the rolls.</summary>
        public static void Pick(int seed, int lotId, HouseSet lean, out HouseSet set, out int option)
        {
            if (overrides.TryGetValue((seed, lotId), out var o)) { set = o.set; option = o.option; return; }
            set = SetOf(seed, lotId, lean); option = OptionOf(seed, lotId);
        }

        public static void Override(int seed, int lotId, HouseSet set, int option) => overrides[(seed, lotId)] = (set, Mathf.Clamp(option, 0, 1));
        public static void ClearOverrides() => overrides.Clear();
        public static int OverrideCount => overrides.Count;
    }
}
