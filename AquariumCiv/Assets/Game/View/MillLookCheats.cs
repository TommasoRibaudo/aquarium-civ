// #924 (the mill looks): the debug panel's "#924 Mill looks" row. The windmill's look follows its lot's era and the box's lean; these
// hold it at the village's post mill or the town's smock mill, set A or C (SimLayout.DebugMillEra / DebugMillSet), then refresh the box
// (BoxView's piece hash has the era and the set, so only the mill's chunk is rebuilt, and WindView swaps its sails).
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class CampCheats
    {
        static string AfterMill(string what)
        {
            var sim = LookSim();
            if (sim != null && sim.Settlement != null && !sim.Settlement.Has(LotKind.Windmill))
                return what + " (no windmill in this box yet: 'Jump: a village box' has one at 12 people)";
            return AfterLook(what);
        }

        static string MillNow() =>
            $"mill: {(SimLayout.DebugMillEra.HasValue ? (SimLayout.DebugMillEra == Era.Town ? "smock mill (town)" : "post mill (village)") : "the lot's era")}, " +
            $"{(SimLayout.DebugMillSet.HasValue ? "set " + SimLayout.DebugMillSet : "the box's lean")}";

        /// <summary>"Mill: post mill" (village) / "Mill: smock mill" (town); null: back to the lot's era.</summary>
        public static string MillLookEra(Era? era)
        {
            SimLayout.DebugMillEra = era == Era.Camp ? null : era;
            return AfterMill(MillNow());
        }

        /// <summary>"Mill: set A / C" (its colours); null: back to the box's lean.</summary>
        public static string MillLookSet(HouseSet? set)
        {
            SimLayout.DebugMillSet = set;
            return AfterMill(MillNow());
        }

        /// <summary>"Mill: as the box" (both holds off).</summary>
        public static string MillLookReset()
        {
            SimLayout.DebugMillEra = null;
            SimLayout.DebugMillSet = null;
            return AfterMill(MillNow());
        }
    }
}
