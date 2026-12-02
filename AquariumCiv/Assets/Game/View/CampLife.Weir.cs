// #432 (docs/design/animation-specs.md B19): CampLife's side of the weir. When the sim has built it and its build scene has not played yet
// (SimCore.WeirBuildSeen), the first daytime chance in a village or a town plays it (WeirScenes.WeirBuild: two villagers drive the stakes
// across the canal's mouth); the box shows the bundle of stakes on the bank until the stakes are in, then the fence. A weir built while the
// box was closed for a season or more is simply there. Each morning from view hour 7 (SimCore.WeirLiftDue) two grown-ups lift the trap
// (WeirScenes.WeirLift); the day's catch is settled by SimCore.WeirLift (the fish stock, its floor) as the scene starts, and the scene shows
// what came up. The trap, the fish in it and the bank basket are drawn by View/WeirLife.cs. Cheats: the "#432" block in SimDebugPanel.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsWeirUse(CampUse u) => u is CampUse.WeirBuild or CampUse.WeirLift;
        const int ThingWeir = ThingVillageBase + 433;

        CampScene weirBuild, weirLift;
        bool weirFenceShown;
        /// <summary>Tests: the weir's build scenes started and ended, the lifts started, and the last lift's catch (-1 none yet).</summary>
        public int WeirBuildsStarted { get; private set; }
        public int WeirBuildsDone { get; private set; }
        public int WeirLiftsStarted { get; private set; }
        public int LastWeirCatch { get; private set; } = -1;
        /// <summary>The view hour the last lift started (tests: the morning's).</summary>
        public float LastWeirLiftHour { get; private set; } = -1f;
        /// <summary>The weir's lift scene playing now, or null (View/WeirLife.cs draws the trap and the fish from it).</summary>
        public CampScene WeirLiftScene => weirLift != null && scenes.Contains(weirLift) ? weirLift : null;
        /// <summary>The scenes' clock now (the pose clock: a scene's second u is <c>Clock - t0</c>).</summary>
        public float Clock => clock;
        /// <summary>The weir's build scene playing now, or null.</summary>
        public CampScene WeirBuildScene => weirBuild != null && scenes.Contains(weirBuild) ? weirBuild : null;

        // ================================================================== each frame in a village or a town (called from StepVillage)
        void StepWeir(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (sim == null || !sim.EcologyOn || sim.Settlement == null || !sim.WeirStands) return;
            if (weirBuild != null)
            {
                // the fence stands once the last stake is in: the box swaps the bundle for it then
                if (!weirFenceShown && clock - weirBuild.t0 >= weirBuild.a) { weirFenceShown = true; sim.AckWeirBuild(); RefreshBox(); }
                if (!scenes.Contains(weirBuild))
                {
                    weirBuild = null; WeirBuildsDone++;
                    if (!sim.WeirBuildSeen) { sim.AckWeirBuild(); RefreshBox(); }
                }
            }
            if (weirLift != null && !scenes.Contains(weirLift)) weirLift = null;
            // built long ago, while away: no scene
            if (weirBuild == null && !sim.WeirBuildSeen && sim.State.month - sim.WeirMonth > PenSceneMonths) { sim.AckWeirBuild(); RefreshBox(); }
            if (OnlyCheats || meals == null || meals.Eaters > 0 || weirBuild != null || weirLift != null || ThingBusy(ThingWeir)) return;
            float h = Hour;
            var weather = planner.WeatherOn(now.day);
            if (weather is Weather.Storm) return;
            if (!sim.WeirBuildSeen)
            {
                if (h >= 8f && h < 16f && weather is not (Weather.KeeperRain or Weather.Snow)) TryWeirBuild(acts, time, false);
                return;
            }
            if (sim.WeirLiftDue(now.day, h)) TryWeirLift(acts, time, false);
        }

        static Vector2 WeirDown(Lot l) { l.Front(out float fx, out float fz); return new Vector2(fx, fz); }

        string TryWeirBuild(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var lot = sim.Settlement.Weir();
            if (lot == null) return "no weir lot ('Build the weir now' first)";
            var centre = new Vector2(lot.x, lot.z); var bank = new Vector2(lot.doorX, lot.doorZ);
            var who = VPick(acts, bank, a => IsGrown(a), 2, force);
            if (who.Count < (force ? 1 : 2)) return "two grown-ups needed";
            var at = new List<Vector2>(); foreach (int k in who) at.Add(At(k).Value);
            var s = WeirScenes.WeirBuild(who, at, centre, WeirDown(lot), bank, time);
            Add(Thing(s, ThingWeir));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            weirBuild = s; weirFenceShown = false; WeirBuildsStarted++;
            return null;
        }

        /// <summary>The morning lift: two grown-ups nearest the weir (a morning chore: anyone not in a scene, a hunt or a tent), the day's catch
        /// settled by the sim as the scene starts.</summary>
        string TryWeirLift(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var lot = sim.Settlement.Weir();
            if (lot == null) return "no weir lot ('Build the weir now' first)";
            var centre = new Vector2(lot.x, lot.z); var bank = new Vector2(lot.doorX, lot.doorZ);
            var who = VPick(acts, bank, a => IsGrown(a), 2, true);
            if (who.Count < 2) return "two grown-ups needed";
            // what comes up: the day's luck, as much as the stock spares (SimCore.WeirLift takes exactly this through the fishers' catch)
            int fish = sim.FishingWater ? Mathf.Min(SimCore.WeirLiftPlan(sim.State.seed, now.day), sim.FishSurplus) : 0;
            var s = WeirScenes.WeirLift(who[0], At(who[0]).Value, who[1], At(who[1]).Value, centre, WeirDown(lot), bank, fish, time);
            Add(Thing(s, ThingWeir));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            int caught = sim.WeirLift(now.day);
            if (caught >= 0 && caught != fish) s.kind = caught; // (the stock moved since: the trap shows what was really taken)
            weirLift = s; WeirLiftsStarted++; LastWeirCatch = System.Math.Max(0, caught); LastWeirLiftHour = Hour;
            return null;
        }

        string ForceWeir(CampUse use)
        {
            if (sim == null || planner == null) return "no box yet";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.WeirBuild:
                {
                    string made = sim.DebugWeirNow(); RefreshBox(); planner.Invalidate();
                    if (sim.Settlement.Weir() == null) return made; // refused: say why (it used to read "'Build the weir now' first")
                    return TryWeirBuild(acts, time, true) ?? "the weir's stakes driven in across the canal (B19): " + made;
                }
                case CampUse.WeirLift:
                    if (!sim.WeirStands) { string made = sim.DebugWeirNow(); RefreshBox(); planner.Invalidate(); if (sim.Settlement.Weir() == null) return made; }
                    if (!sim.WeirBuildSeen) { sim.AckWeirBuild(); RefreshBox(); }
                    sim.DebugWeirLiftAgain();
                    return TryWeirLift(acts, time, true) ?? $"the morning lift (B19): {(LastWeirCatch > 0 ? LastWeirCatch + " fish" : "empty")}";
            }
            return "not a weir use: " + use;
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#432 "Build the weir now": the weir (a canal dug and fish placed if needed) is staked across the canal's mouth in front of you.</summary>
        public static string WeirBuild() => Do(CampUse.WeirBuild);
        /// <summary>#432 "Weir lift now": two villagers lift the trap now (the day's catch, from the fish stock).</summary>
        public static string WeirLift() => Do(CampUse.WeirLift);
    }
}
