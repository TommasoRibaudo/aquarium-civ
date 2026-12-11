// #894 (#893's cheats on SimCore, the house looks): the debug panel's "#894 House looks" row; #923's church look. Each cheat changes the sim, then refreshes the
// box (a look change rebuilds only the chunks whose homes changed: BoxView's piece hash has the house set and look).
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class CampCheats
    {
        static SimCore LookSim() => AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;

        static string AfterLook(string what)
        {
            var box = Object.FindAnyObjectByType<BoxView>();
            if (box != null) box.Refresh();
            return what;
        }

        /// <summary>"Next house upgrades now": the next home in line takes its next look at once (no beat).</summary>
        public static string HouseUpgradeNow() { var s = LookSim(); return s == null ? "no sim" : AfterLook(s.DebugHouseUpgradeNow()); }

        /// <summary>"Next house in line now": the next home becomes pending (its pile by the door; the beat plays it).</summary>
        public static string HousePendingNow() { var s = LookSim(); return s == null ? "no sim" : AfterLook(s.DebugHousePendingNow()); }

        /// <summary>#897 (B85.7) "Stage the first upgrade": the era's first new roof again (catch-ups finished, the home nearest the green
        /// pending as the staged first). The beat (S.a / S.b) plays it once the CampLife director lands (EDITOR-PHASE-897).</summary>
        public static string StageFirstUpgrade() { var s = LookSim(); return s == null ? "no sim" : AfterLook(s.DebugStageEraFirst()); }

        /// <summary>"All homes: look 0 / look 1": every home to the box era's first or second look (the shots: a whole village or town).</summary>
        public static string AllHomesToLook(int look) { var s = LookSim(); return s == null ? "no sim" : AfterLook(s.DebugAllHomesToLook(look)); }

        /// <summary>"Flip the lean": the box leans to the other set, every home rolls its set again.</summary>
        public static string FlipHouseLean() { var s = LookSim(); return s == null ? "no sim" : AfterLook(s.DebugFlipHouseLean()); }

        /// <summary>"This house: A / C": the home nearest the middle of the screen switches set.</summary>
        public static string FlipHouseSetHere()
        {
            var s = LookSim();
            if (s == null || s.Settlement == null) return "no sim";
            var box = Object.FindAnyObjectByType<BoxView>();
            var cam = Camera.main;
            if (box == null || cam == null) return "no box or camera";
            var ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));
            var ground = new Plane(box.transform.up, box.transform.position);
            if (!ground.Raycast(ray, out float t)) return "the middle of the screen is not on the box";
            var at = box.transform.InverseTransformPoint(ray.GetPoint(t));
            Lot best = null; float bestD = float.MaxValue;
            foreach (var l in s.Settlement.Lots)
            {
                if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                float d = (new Vector2(l.x, l.z) - new Vector2(at.x, at.z)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = l; }
            }
            if (best == null) return "no home with a look";
            return AfterLook(s.DebugSetHouseSet(best.id, HouseLooks.Other(best.houseSet)));
        }

        /// <summary>#923 "Church look: ...": draw the church in one look (0 A village, 1 A town, 2 C village, 3 C town) whatever the box's lean and
        /// era, or -1: the box's own again. View-only (<see cref="ChurchLooks.DebugOverride"/>, never saved); the church's chunk rebuilds (its look is
        /// in the piece hash) and the dressing follows.</summary>
        public static string SetChurchLook(int look)
        {
            ChurchLooks.DebugOverride = look >= 0 && look < ChurchLooks.Count ? look : -1;
            var s = LookSim();
            string what = ChurchLooks.DebugOverride < 0 ? "the church in the box's own look" : $"the church drawn as {(ChurchLook)look}";
            if (s == null || s.Settlement == null || s.Settlement.Church() == null) return what + " (no church in this box: 'Jump: a village box' or 'a town box' first)";
            return AfterLook(what);
        }
    }
}
