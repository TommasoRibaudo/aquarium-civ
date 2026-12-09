// #431 (docs/design/animation-specs.md B18): CampLife's side of the duck pen and the fish pond. When the sim has built one and its build
// scene has not played yet (SimCore.PenBuildSeen), the first daytime chance in a village or a town plays it: B18.a the stakes and the weave
// (2-3 grown-ups), B18.b the dig, the stones and the fish carried over (1-2). The box draws the pen's stakes only (the pond's hole only)
// until the scene ends; then the sim is told (AckPenBuild) and the box is refreshed with the finished piece. A place built while the box
// was closed for a season or more is simply there (no scene). The everyday life (the keeper's round, the egg, the scoop, the evening
// herding) is the planner's (Life/LifePlanner.Pens.cs); the ducks and the fish are drawn by View/PenLife.cs. Cheats: the "#431" block in
// SimDebugPanel.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsPensUse(CampUse u) => u is CampUse.PenBuild or CampUse.PondDig;
        const int ThingDuckPen = ThingVillageBase + 431, ThingFishPond = ThingVillageBase + 432;
        /// <summary>[est] A place built this many sim months before the box is seen again is just there: its build scene is not played.</summary>
        public const int PenSceneMonths = 3;

        CampScene penBuild, pondDig;
        /// <summary>Tests: the build scenes started, and those that ended and told the sim.</summary>
        public int PenBuildsStarted { get; private set; }
        public int PenBuildsDone { get; private set; }

        // ================================================================== each frame in a village or a town (called from StepVillage)
        void StepPens(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (sim == null || !sim.EcologyOn || sim.Settlement == null) return;
            FinishPenScene(ref penBuild, LotKind.DuckPen);
            FinishPenScene(ref pondDig, LotKind.FishPond);
            ShowPenProgress();
            // built long ago, while away: no scene
            if (sim.DuckPenStands && !sim.PenBuildSeen(LotKind.DuckPen) && sim.State.month - sim.DuckPenMonth > PenSceneMonths) { sim.AckPenBuild(LotKind.DuckPen); RefreshBox(); }
            if (sim.FishPondStands && !sim.PenBuildSeen(LotKind.FishPond) && sim.State.month - sim.FishPondMonth > PenSceneMonths) { sim.AckPenBuild(LotKind.FishPond); RefreshBox(); }
            if (OnlyCheats || meals == null || meals.Eaters > 0) return;
            float h = Hour;
            if (h < 8f || h >= 16f || planner.WeatherOn(now.day) is Weather.KeeperRain or Weather.Storm or Weather.Snow) return;
            if (penBuild == null && sim.DuckPenStands && !sim.PenBuildSeen(LotKind.DuckPen) && !ThingBusy(ThingDuckPen)) TryPenBuild(acts, time, false);
            else if (pondDig == null && sim.FishPondStands && !sim.PenBuildSeen(LotKind.FishPond) && !ThingBusy(ThingFishPond)) TryPondDig(acts, time, false);
        }

        /// <summary>Sign-off 2026-12-03 (owner: "I did not see the weaved rail, just the sticks"; "the fish pond does not read"): while
        /// the build scenes play, the box shows the work as it is done: each span of the pen's weave once it is woven (refreshed at most
        /// every <see cref="PenShowEvery"/> s, and at once for the last), the pond's water once the cut is closed.</summary>
        void ShowPenProgress()
        {
            int mask = penBuild != null && scenes.Contains(penBuild) ? PenScenes.WovenSpans(penBuild, clock - penBuild.t0) : 0;
            bool all = mask == (1 << PenScenes.Stakes) - 1;
            if (mask != SimLayout.PenWovenShown && (mask == 0 || all || clock - penShownAt >= PenShowEvery))
            {
                SimLayout.PenWovenShown = mask; penShownAt = clock; PenWeaveShows++;
                RefreshBox();
            }
            bool water = pondDig != null && scenes.Contains(pondDig) && clock - pondDig.t0 >= pondDig.b;
            if (water != SimLayout.PondWaterShown) { SimLayout.PondWaterShown = water; RefreshBox(); }
        }
        /// <summary>[est] The pen's weave is redrawn at most this often while it is woven (each redraw rebuilds the box's changed chunks).</summary>
        public const float PenShowEvery = 1.2f;
        float penShownAt = float.MinValue;
        /// <summary>Tests: how often the weave in progress was redrawn.</summary>
        public int PenWeaveShows { get; private set; }

        /// <summary>A build scene that has left the stage (played out, or cut): the sim is told, the box shows the finished piece.</summary>
        void FinishPenScene(ref CampScene s, LotKind kind)
        {
            if (s == null || scenes.Contains(s)) return;
            s = null;
            if (kind == LotKind.DuckPen) SimLayout.PenWovenShown = 0; else SimLayout.PondWaterShown = false;
            sim.AckPenBuild(kind);
            PenBuildsDone++;
            RefreshBox();
        }

        static Vector2 FrontOf(Lot l) { l.Front(out float fx, out float fz); return new Vector2(fx, fz); }

        string TryPenBuild(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var pen = sim.Settlement.DuckPen();
            if (pen == null) return "no duck pen lot ('Duck pen now' first)";
            var centre = new Vector2(pen.x, pen.z);
            var who = VPick(acts, centre, a => IsGrown(a), 3, force);
            if (who.Count < (force ? 1 : 2)) return "two grown-ups needed";
            var at = new List<Vector2>(); foreach (int k in who) at.Add(At(k).Value);
            var s = PenScenes.PenBuild(who, at, centre, FrontOf(pen), time);
            Add(Thing(s, ThingDuckPen));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            penBuild = s; PenBuildsStarted++;
            return null;
        }

        string TryPondDig(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var lot = sim.Settlement.FishPondLot();
            if (lot == null) return "no fish pond lot ('Fish pond now' first)";
            var front = FrontOf(lot);
            var pool = new Vector2(lot.x, lot.z) - front * Pieces.PoolBack;
            var cut = pool + front * (Pieces.PoolRZ + Pieces.CutLen * 0.5f);
            // the pond's water: the shore nearest the cut (the planner's pond place), and a step out into it
            var shore = cut + front * 0.15f; var water = shore + front * 0.2f;
            if (PlannerPos(AquariumCiv.Life.Place.Land(PlaceKind.Pond), out var sh)) { shore = sh; water = sh + (sh - pool).normalized * 0.2f; }
            var who = VPick(acts, pool, a => IsGrown(a), 2, force);
            if (who.Count == 0) return "no grown-up free";
            int carrier = who.Count > 1 ? who[1] : Nobody;
            var s = PenScenes.PondDig(who[0], At(who[0]).Value, carrier, carrier != Nobody ? At(carrier).Value : default, pool, cut, shore, water, time);
            Add(Thing(s, ThingFishPond));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            pondDig = s; PenBuildsStarted++;
            return null;
        }

        bool PlannerPos(AquariumCiv.Life.Place p, out Vector2 at)
        {
            at = default;
            if (planner == null || planner.Positions == null || !planner.Positions.TryGetPosition(p, out float x, out float z)) return false;
            at = new Vector2(x, z);
            return true;
        }

        string ForcePens(CampUse use)
        {
            if (sim == null || planner == null) return "no box yet";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.PenBuild:
                    if (!sim.DuckPenStands) sim.DebugDuckPenNow();
                    sim.DebugReplayPenBuilds(); RefreshBox();
                    return TryPenBuild(acts, time, true) ?? "the duck pen's stakes and weave (B18.a)";
                case CampUse.PondDig:
                    if (!sim.FishPondStands) sim.DebugFishPondNow();
                    sim.DebugReplayPenBuilds(); RefreshBox();
                    return TryPondDig(acts, time, true) ?? "the fish pond dug, closed and stocked (B18.b)";
            }
            return "not a pen use: " + use;
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#431 "Pen build scene": the duck pen (built now if needed) is staked and woven in front of you.</summary>
        public static string PenBuild() => Do(CampUse.PenBuild);
        /// <summary>#431 "Fish pond dig scene": the fish pond (dug now if needed) is dug, closed and stocked in front of you.</summary>
        public static string PondDig() => Do(CampUse.PondDig);
    }
}
