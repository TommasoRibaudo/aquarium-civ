// #428 (docs/design/animation-specs.md B15): CampLife's side of the ducks' scenes. Which scene starts (the egg run rides on the planner's egg
// gather: its gatherer is cast at the pick; the feathers on the day the sim's moult fletched the arrows; the ducklings' line when the mother is
// ashore with a kid near), the cheats, and the ducks' frames handed to PondLife each frame (the mother claimed and posed by the plan; the
// ducklings drawn along the line). The timelines: View/Beats/DuckBeats.cs. B15.d (feeding) is #692's (CampLife.Animals).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using Terrain = AquariumCiv.Sim.Settle.Terrain;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        const int ThingNest = 15;

        static bool IsDuckUse(CampUse u) => u is CampUse.EggRun or CampUse.FeatherPick or CampUse.DucklingLine;

        sealed class DuckTrack { public int duck = -1; public DuckBeats.EggRunPlan egg; public DuckBeats.DucklingPlan line; public bool freed; }
        readonly Dictionary<CampScene, DuckTrack> duckTracks = new();
        /// <summary>The egg gathers already staged as an egg run (day * 1000 + person key).</summary>
        readonly HashSet<long> eggRunsStaged = new();
        readonly List<DuckFrame> lineFrames = new();
        /// <summary>Tests: egg runs, feather picks and duckling lines started; frames the mother was posed by a scene.</summary>
        public int EggRuns { get; private set; }
        public int FeatherPicks { get; private set; }
        public int DucklingLines { get; private set; }

        void ResetDucks()
        {
            foreach (var kv in duckTracks) if (!kv.Value.freed) PondLife.Instance?.FreeDuck(kv.Value.duck);
            duckTracks.Clear(); eggRunsStaged.Clear();
        }

        // ================================================================== each frame (camp era)
        void StepDucks(IReadOnlyList<PersonActivity> acts, float time)
        {
            PoseDucks(time);
            if (OnlyCheats || sim == null || !sim.EcologyOn || planner == null) return;
            var pond = PondLife.Instance;
            if (pond == null || pond.DucksAway) return;
            float h = Hour;
            // B15.a: the planner's egg gather becomes the egg run at its pick (eggs only from a nest of 3+: the plan's own rule)
            foreach (var plan in planner.EggGathersOn(now.day))
            {
                long id = now.day * 1000 + plan.key;
                if (plan.resolved || eggRunsStaged.Contains(id) || h < plan.pickStart - 0.08f || h >= plan.resolveHour) continue;
                eggRunsStaged.Add(id);
                if (ThingBusy(ThingNest) || byKey.ContainsKey(plan.key)) continue;
                TryEggRun(plan.key, time, false);
            }
            if (h < 9f || h >= 16.5f || meals == null || meals.Eaters > 0) return;
            // B15.b: on the day the moult's feathers came (once)
            if (sim.ArrowsFletchedMonth == now.day && !doneToday.Contains(CampUse.FeatherPick) && LifeOk(CampUse.FeatherPick) && !ThingBusy(ThingNest))
                if (TryFeathers(acts, time, false) == null) return;
            // B15.c: the mother ashore with her ducklings and a kid within 1.5 u (sometimes, once a day)
            if (sim.EcoDucklings > 0 && pond.DucklingsShown > 0 && pond.DucksAshore > 0 && !doneToday.Contains(CampUse.DucklingLine) && LifeOk(CampUse.DucklingLine)
                && !ThingBusy(ThingNest) && Roll(CampUse.DucklingLine) < Sometimes)
                TryDucklings(acts, time, false);
        }

        /// <summary>The scenes' ducks this frame: the mother posed by the plan, the ducklings along the line; a gone scene's duck let go.</summary>
        void PoseDucks(float time)
        {
            var pond = PondLife.Instance;
            foreach (var s in scenes)
            {
                if (!IsDuckUse(s.use) || !duckTracks.TryGetValue(s, out var tr) || tr.freed || pond == null) continue;
                float u = time - s.t0;
                if (tr.egg != null)
                {
                    if (u > tr.egg.Length) { pond.FreeDuck(tr.duck); tr.freed = true; continue; }
                    pond.PoseDuck(tr.duck, tr.egg.Duck(Mathf.Max(0f, u)));
                }
                else if (tr.line != null)
                {
                    if (u > tr.line.end) { pond.FreeDuck(tr.duck); tr.freed = true; continue; }
                    float k = Mathf.Max(0f, u);
                    pond.PoseDuck(tr.duck, tr.line.Frame(0, k));
                    lineFrames.Clear();
                    for (int i = 1; i <= tr.line.count; i++) lineFrames.Add(tr.line.Frame(i, k));
                    pond.PoseDucklings(lineFrames);
                }
            }
            List<CampScene> gone = null;
            foreach (var kv in duckTracks) if (!scenes.Contains(kv.Key)) (gone ??= new List<CampScene>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { var tr = duckTracks[s]; if (!tr.freed) pond?.FreeDuck(tr.duck); duckTracks.Remove(s); }
        }

        // ================================================================== starting each; null = started, else why not
        /// <summary>B15.a: <paramref name="gatherer"/> (the egg gather's) wades out from the pond's edge nearest them; the mother is the shown duck
        /// nearest the nest; kids near the bank come to watch.</summary>
        string TryEggRun(int gatherer, float time, bool force)
        {
            var pond = PondLife.Instance;
            if (pond == null) return "no pond life";
            if (!(At(gatherer) is Vector2 from)) return "the gatherer is not drawn";
            if (!NestEdge(from, force ? 6f : 1.6f, out var bank, out var toWater)) return "no reeds with open water near the gatherer";
            var nest = bank + toWater * DuckBeats.NestOut;
            int duck = pond.ClaimDuck(nest);
            if (duck < 0 || !pond.DuckAt(duck, out var duckAt)) return "no duck on the water";
            var kids = Pick(pv.Activities, bank, a => IsKid(a), 2, force);
            var kat = new List<Vector2>(); foreach (int k in kids) kat.Add(At(k).Value);
            var s = DuckBeats.EggRunScene(gatherer, from, kids, kat, bank, toWater, duckAt, time, out var plan);
            int before = scenes.Count;
            Add(Thing(s, ThingNest));
            if (scenes.Count == before) { pond.FreeDuck(duck); return "would run into bedtime or a meal"; }
            duckTracks[s] = new DuckTrack { duck = duck, egg = plan };
            doneToday.Add(CampUse.EggRun);
            EggRuns++;
            return null;
        }

        /// <summary>B15.b: the fletcher (the toolmaker if there is one, else a free grown-up) picks up the moult's feathers on the bank.</summary>
        string TryFeathers(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var camp = meals != null ? meals.Fire : Vector2.zero;
            if (!PondEdge(camp, force ? 6f : BorrowReach, out var bank, out var toWater)) return "no pond near the camp ('water breaks the surface now' first)";
            int who = Nearest(acts, bank, 9f, a => IsGrown(a) && planner.JobOf(a.who) == JobType.Toolmaker, null, false);
            if (who == Nobody) who = Nearest(acts, bank, force ? 9f : BorrowReach, a => IsGrown(a), null, !force);
            if (who == Nobody) return "no grown-up free";
            Add(Thing(DuckBeats.FeatherScene(who, At(who).Value, bank, toWater, time), ThingNest));
            doneToday.Add(CampUse.FeatherPick);
            FeatherPicks++;
            return null;
        }

        /// <summary>B15.c: the mother leads the ducklings from the bank into the water; a kid within 1.5 u waddles after them, another laughs.</summary>
        string TryDucklings(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var pond = PondLife.Instance;
            if (pond == null) return "no pond life";
            var camp = meals != null ? meals.Fire : Vector2.zero;
            Vector2 start, bank, toWater;
            int duck;
            if (!force)
            {   // the mother is ashore: the line walks from where she stands to the nearest edge
                duck = -1; start = default;
                for (int i = 0; i < PondLife.MaxDucks; i++) if (pond.DuckAt(i, out var at) && LandBox != null && !LandBox.layout.eco.WaterCell(SiteMap.CellAt(at.x, at.y))) { duck = i; start = at; break; }
                if (duck < 0) return "no duck ashore";
                if (!PondEdge(start, 1.0f, out bank, out toWater)) return "no water's edge near the duck";
                if ((bank - start).magnitude < 0.25f) start = bank - toWater * 0.35f;
                duck = pond.ClaimDuck(start);
            }
            else
            {
                if (!PondEdge(camp, 6f, out bank, out toWater)) return "no pond near the camp ('water breaks the surface now' first)";
                start = bank - toWater * 0.55f;
                if (!Terrain.InBox(start.x, start.y, Terrain.GlassMargin + 0.1f)) start = bank - toWater * 0.3f;
                duck = pond.ClaimDuck(bank);
            }
            if (duck < 0) return "no duck to lead the line";
            var kids = Pick(acts, start, a => IsKid(a), 2, force);
            if (kids.Count == 0 || !force && (At(kids[0]).Value - start).magnitude > DuckBeats.KidReach) { pond.FreeDuck(duck); return "no kid within 1.5 u ('Two kids join the camp' first)"; }
            int n = Mathf.Clamp(sim.EcoDucklings, 3, 5);
            var s = DuckBeats.DucklingScene(kids[0], At(kids[0]).Value, kids.Count > 1 ? kids[1] : Nobody, kids.Count > 1 ? At(kids[1]).Value : default, start, bank, toWater, n, time, out var plan);
            int before = scenes.Count;
            Add(Thing(s, ThingNest));
            if (scenes.Count == before) { pond.FreeDuck(duck); return "would run into bedtime or a meal"; }
            duckTracks[s] = new DuckTrack { duck = duck, line = plan };
            doneToday.Add(CampUse.DucklingLine);
            DucklingLines++;
            return null;
        }

        /// <summary>A pond edge near <paramref name="near"/> with open water <see cref="DuckBeats.NestOut"/> out (the nest in the reeds).</summary>
        bool NestEdge(Vector2 near, float reach, out Vector2 bank, out Vector2 toWater)
        {
            bank = toWater = default;
            var box = LandBox;
            if (box == null || !PondEdge(near, reach, out bank, out toWater)) return false;
            var eco = box.layout.eco;
            var nest = bank + toWater * DuckBeats.NestOut;
            if (eco.WaterCell(SiteMap.CellAt(nest.x, nest.y))) return true;
            // a small pond: the edge whose water reaches far enough, searched round the first
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                var q = near + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.4f;
                if (PondEdge(q, reach, out var b2, out var w2) && eco.WaterCell(SiteMap.CellAt(b2.x + w2.x * DuckBeats.NestOut, b2.y + w2.y * DuckBeats.NestOut))) { bank = b2; toWater = w2; return true; }
            }
            return false;
        }

        // ================================================================== cheats
        string ForceDuck(CampUse use)
        {
            if (sim == null || planner == null || meals == null) return "no camp yet";
            if (!meals.HasFire) return "no fire in the camp";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.EggRun:
                {
                    if (EnsureDucks() is string why) return why;
                    if (sim.DebugEggsToNests(LifePlanner.EggNestMin) < LifePlanner.EggNestMin) return "no eggs: the flock is at its floor";
                    if (!planner.DebugStartEggGather(pv.Now, out var plan)) return "no gather: no water, or nobody free";
                    eggRunsStaged.Add(now.day * 1000 + plan.key);
                    return TryEggRun(plan.key, time, true) ?? "egg run: wading to the nest";
                }
                case CampUse.FeatherPick:
                {
                    long m = sim.DebugFletchNow(now.day);
                    if (m < 0) return "no ducks could be placed";
                    return (TryFeathers(acts, time, true) ?? "the fletcher picks up feathers") + $" (white arrows from day {m + 1}; today {now.day})";
                }
                case CampUse.DucklingLine:
                {
                    if (EnsureDucks() is string why) return why;
                    sim.DebugDucklingsNow(4);
                    return TryDucklings(acts, time, true) ?? "ducklings in a line, a kid behind";
                }
            }
            return "not a duck use: " + use;
        }

        /// <summary>Tests and the readout.</summary>
        public string DuckMarks()
        {
            var p = PondLife.Instance;
            return $"egg runs {EggRuns}, feather picks {FeatherPicks}, duckling lines {DucklingLines}, posed {(p != null ? p.PosedDuckFrames : 0)}, flaps {(p != null ? p.FlapFrames : 0)}, ducklings {(p != null ? p.DucklingsShown : 0)}, white arrows {PondLife.ArrowsWhite}";
        }
    }
}

namespace AquariumCiv.View
{
    /// <summary>#428 cheats (SliceDebugPanel's "#428" block).</summary>
    public static partial class CampCheats
    {
        public static string EggRun() => Do(CampUse.EggRun);
        public static string Feathers() => Do(CampUse.FeatherPick);
        public static string Ducklings() => Do(CampUse.DucklingLine);
        public static string DuckMarks() { var c = Camp; return c == null ? "no PeopleView" : c.DuckMarks(); }
    }
}
