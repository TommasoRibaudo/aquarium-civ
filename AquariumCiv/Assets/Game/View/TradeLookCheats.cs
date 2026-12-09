// #925: the debug panel's "#925 Trade looks" row (HouseLookCheats' pattern). A trade building's look is a view pick (TradeLooks), so these
// cheats set the pick per lot and refresh the box (BoxView's piece hash has the set and the look: only the changed chunks rebuild).
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class CampCheats
    {
        static bool IsTradeLot(LotKind k) => k == LotKind.Shop || k == LotKind.Bakery || k == LotKind.Guildhall || k == LotKind.Smithy || k == LotKind.Workshop;

        /// <summary>The trade building nearest the middle of the screen (null when none, with why).</summary>
        static Lot TradeLotHere(SimCore s, out string why)
        {
            why = null;
            var box = Object.FindAnyObjectByType<BoxView>();
            var cam = Camera.main;
            if (box == null || cam == null) { why = "no box or camera"; return null; }
            var ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));
            var ground = new Plane(box.transform.up, box.transform.position);
            if (!ground.Raycast(ray, out float t)) { why = "the middle of the screen is not on the box"; return null; }
            var at = box.transform.InverseTransformPoint(ray.GetPoint(t));
            Lot best = null; float bestD = float.MaxValue;
            foreach (var l in s.Settlement.Lots)
            {
                if (l.retired || !IsTradeLot(l.kind)) continue;
                float d = (new Vector2(l.x, l.z) - new Vector2(at.x, at.z)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = l; }
            }
            if (best == null) why = "no trade building";
            return best;
        }

        static string LookName(LotKind k, HouseSet set, int option) =>
            k == LotKind.Shop || k == LotKind.Bakery ? $"{set}{option + 1}" : $"set {set}";

        /// <summary>"This trade: next look": the shop or bakery nearest the middle of the screen steps A1, A2, C1, C2 (a guildhall, smithy or
        /// workshop flips its set: the village guildhall and the workshops' houses differ by set).</summary>
        public static string TradeLookHere()
        {
            var s = LookSim();
            if (s == null || s.Settlement == null) return "no sim";
            var l = TradeLotHere(s, out var why);
            if (l == null) return why;
            var st = s.Settlement;
            TradeLooks.Pick(st.Seed, l.id, st.Lean, out var set, out int option);
            if (l.kind == LotKind.Shop || l.kind == LotKind.Bakery)
            {
                int i = ((set == HouseSet.C ? 2 : 0) + option + 1) % 4;
                set = i >= 2 ? HouseSet.C : HouseSet.A; option = i % 2;
            }
            else set = HouseLooks.Other(set);
            TradeLooks.Override(st.Seed, l.id, set, option);
            return AfterLook($"{l.kind} {l.id}: {LookName(l.kind, set, option)}");
        }

        /// <summary>"All trades: A1 / A2 / C1 / C2": every trade building in the box to one design (the shots: a whole street in one look).</summary>
        public static string AllTradesToLook(HouseSet set, int option)
        {
            var s = LookSim();
            if (s == null || s.Settlement == null) return "no sim";
            int n = 0;
            foreach (var l in s.Settlement.Lots)
                if (!l.retired && IsTradeLot(l.kind)) { TradeLooks.Override(s.Settlement.Seed, l.id, set, option); n++; }
            return AfterLook($"{n} trade buildings: {set}{option + 1}");
        }

        /// <summary>The panel's "All trades: A1 / A2 / C1 / C2" (0..3).</summary>
        public static string TradeAllTo(int design) => AllTradesToLook(design >= 2 ? HouseSet.C : HouseSet.A, design % 2);

        /// <summary>"Trades: as rolled": every cheat's choice dropped (each building back to its own roll).</summary>
        public static string TradeLooksAsRolled() { int n = TradeLooks.OverrideCount; TradeLooks.ClearOverrides(); return AfterLook($"{n} choices dropped"); }
    }
}
