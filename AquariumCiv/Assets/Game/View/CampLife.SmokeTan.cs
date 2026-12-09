// #878 (B91): the debug panel's "B91 Smokehouse and tannery" cheats. The two buildings are built here; the uses' beats (B91.a-d) are the
// beats worker's (View/Beats/**): every use cheat goes through BeatHook by the spec's name, and answers "not built yet" until it is set.
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class CampCheats
    {
        /// <summary>#878: the B91 use cheats by the spec's names (B91.10, with B91.11's changes for the B looks: b.2 is the plume watch; c.6,
        /// d.3 and d.4 are cut), in the panel's order.</summary>
        public static readonly string[] SmokehouseUses =
        {
            "Catch to the smokehouse", "Split and salt now", "Hang the rods now", "Feed the smoke now", "Check a fish",
            "Take down the smoked fish", "Meat to the smokehouse", "Berries to the loft now", "Sack the loft",
            "Kid sneaks a fish (smokehouse)", "Kids watch the plume", "Warm wall now", "Share a smoked fish", "Sniff the smoke", "Pup at the fish table",
        };
        public static readonly string[] TanneryUses =
        {
            "Hide to the pit", "Stir the lime", "Scrape at the beam now", "Bark into the pit", "Stretch a hide", "Take down the leather",
            "Kids hold their noses", "Kids' dare at the pits", "Tanner washes up", "Break on the bark heap", "Show the leather", "Sit at the tannery",
        };

        /// <summary>#878: the beats worker's entry: plays the named B91 use (B91.10's cheat name) and returns the panel's line. Null: not built yet.</summary>
        public static System.Func<string, string> BeatHook;

        /// <summary>#878: a B91 use by its cheat name. The fish chain's own steps already run at the smokehouse's hatch (a.1 the catch's
        /// carry, a.4 the hang, a.7 the take-down: the camp's rack cheats, moved), the rest wait for the beats.</summary>
        public static string SmokeTanUse(string name)
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            bool smoke = System.Array.IndexOf(SmokehouseUses, name) >= 0;
            if (sim.State.era != Era.Town || (smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery()) == null)
                return $"no {(smoke ? "smokehouse" : "tannery")} ('{(smoke ? "Smokehouse" : "Tannery")} now (jump to a town)' first)";
            if (BeatHook != null) { var r = BeatHook(name); if (r != null) return r; }
            switch (name)
            {
                case "Catch to the smokehouse": case "Hang the rods now": return FishRackView.DebugSmoke(); // a.1/a.4: the basket to the hatch, hung there
                case "Take down the smoked fish": return FishRackView.DebugRack(); // a.7
            }
            return $"'{name}': the beat is not built yet (#878 beats, B91.{(smoke ? "a/b" : "c/d")})";
        }

        /// <summary>#878 "Smokehouse now (jump to a town)" / "Tannery now (jump to a town)": a town box (staged if this one isn't), the
        /// building laid out if it isn't yet (Settlement.EnsureTownWork), the camera flown to it.</summary>
        public static string SmokehouseNow() => TownWorkNow(true);
        public static string TanneryNow() => TownWorkNow(false);

        static string TownWorkNow(bool smoke)
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            string r = sim.State.era != Era.Town ? StageVillage(10f, true, 4, false) + " | " : "";
            var st = sim.Settlement;
            int added = st.EnsureTownWork();
            var l = smoke ? st.Smokehouse() : st.Tannery();
            if (l == null) return r + $"no ground for the {(smoke ? "smokehouse" : "tannery")} in this box";
            var pv = PeopleView.Find(); if (pv != null) pv.Planner?.Invalidate();
            var box = Object.FindAnyObjectByType<BoxView>();
            if (box != null)
            {
                if (added > 0) box.Rebuild();
                var rig = Object.FindAnyObjectByType<BoxCamera>();
                if (rig != null && box.Root != null) rig.DebugFlyIn(box.Root.TransformPoint(box.land.OnGround(l.x, l.z)), AquariumCiv.Lighting.CameraReach.MinZoom);
            }
            return r + $"the {(smoke ? "smokehouse" : "tannery")} (lot #{l.id} at {l.x:0.00},{l.z:0.00}, {l.w:0.00} x {l.d:0.00}, set {l.houseSet})";
        }

        /// <summary>#878 B91.e "Town comes: the racks move": not built yet (the beats worker's: B27's take-down, carried to the buildings).
        /// Offline it is simply so: a town with its smokehouse and tannery draws no fish rack, hide rack or drying mat.</summary>
        public static string RacksMove()
        {
            if (BeatHook != null) { var r = BeatHook("Town comes: the racks move"); if (r != null) return r; }
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            return $"B91.e not built yet (#878 beats); racks now: fish {(FishRackView.Instance != null && FishRackView.Instance.Visible ? "drawn" : "not drawn")}, "
                 + $"smokehouse {(sim.Settlement.Smokehouse() != null ? "stands" : "none")}, tannery {(sim.Settlement.Tannery() != null ? "stands" : "none")}";
        }
    }
}
