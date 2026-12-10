// #878 (B91): the debug panel's "B91 Smokehouse and tannery" cheats. The buildings are staged here; every use cheat goes through BeatHook
// by the spec's name (SmokeTanBeats.UseOf: its CampUse), which plays the beat (CampLife.SmokeTanUses).
using System.Collections.Generic;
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

        /// <summary>#878: plays the named B91 use (B91.10's cheat name: SmokeTanBeats.UseOf) and returns the panel's line; null: no such name.</summary>
        public static System.Func<string, string> BeatHook = PlayBeat;

        static string PlayBeat(string name) => SmokeTanBeats.UseOf.TryGetValue(name, out var use) ? Do(use) : null;

        /// <summary>#878: a B91 use by its cheat name: its beat plays at the nearest smokehouse or tannery (BeatHook).</summary>
        public static string SmokeTanUse(string name)
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null || sim.Settlement == null) return "no sim";
            bool smoke = System.Array.IndexOf(SmokehouseUses, name) >= 0;
            if (sim.State.era != Era.Town || (smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery()) == null)
                return $"no {(smoke ? "smokehouse" : "tannery")} ('{(smoke ? "Smokehouse" : "Tannery")} now (jump to a town)' first)";
            return BeatHook?.Invoke(name) ?? $"'{name}': not a B91 use";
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
                if (rig != null && box.Root != null)
                {
                    var at = box.Root.TransformPoint(box.land.OnGround(l.x, l.z));
                    float zoom = AquariumCiv.Lighting.CameraReach.MinZoom;
                    float yaw = SeeingYaw(box, rig, pv, smoke, at, zoom, out int seen);
                    rig.DebugFlyIn(at, zoom, yaw);
                    r += $"yaw {yaw:0} ({seen}/{WorkSpots(smoke).Length} work spots in sight) | ";
                }
            }
            return r + $"the {(smoke ? "smokehouse" : "tannery")} (lot #{l.id} at {l.x:0.00},{l.z:0.00}, {l.w:0.00} x {l.d:0.00}, set {l.houseSet})";
        }

        /// <summary>The spots the work is done at: the smokehouse's hatch, its logs (the feeder's) and the table; the tannery's beam, lime pit and bench.</summary>
        static AquariumCiv.Life.Place[] WorkSpots(bool smoke) => smoke
            ? new[] { AquariumCiv.Life.Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Hatch), AquariumCiv.Life.Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Logs), AquariumCiv.Life.Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Table) }
            : new[] { AquariumCiv.Life.Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Beam), AquariumCiv.Life.Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.VatLime), AquariumCiv.Life.Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Bench) };

        /// <summary>Tester 2026-12-10 ("Smokehouse now" flew in at yaw 28, where a townhouse hid the hatch, the logs and the rods): the yaw in the
        /// camera's range (every 5 degrees) that sees the most work spots unhidden (a ray from the camera to a spot's waist height, against the box's AO colliders (the chunks: land and buildings), that hits
        /// nothing on the way), the nearest to the lot's front among equals.</summary>
        static float SeeingYaw(BoxView box, BoxCamera rig, PeopleView pv, bool smoke, Vector3 at, float zoom, out int seen)
        {
            seen = 0;
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            var l = smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery();
            var lot = SmokeTanBeats.LotOf(l.x, l.z, l.yaw, l.w, l.d);
            float front = CampLife.YawFor(lot.outward);
            var pos = pv != null && pv.Planner != null ? pv.Planner.Positions : null;
            var spots = new List<Vector3>();
            float scale = box.Root.lossyScale.x;
            if (pos != null)
                foreach (var p in WorkSpots(smoke))
                    if (pos.TryGetPosition(p, out float x, out float z)) spots.Add(box.Root.TransformPoint(box.land.OnGround(x, z) + Vector3.up * 0.05f));
            Physics.SyncTransforms();
            float best = Mathf.Clamp(front, rig.minYaw, rig.maxYaw); int bestSeen = -1; float bestOff = float.MaxValue;
            for (float yaw = rig.minYaw; yaw <= rig.maxYaw + 0.01f; yaw += 5f)
            {
                var cam = rig.PoseAt(at, yaw, rig.pitch, zoom);
                int n = 0;
                foreach (var s in spots)
                {
                    var d = s - cam;
                    float dist = d.magnitude;
                    if (!Physics.Raycast(cam, d / dist, out var hit, dist, 1 << BoxView.AoLayer, QueryTriggerInteraction.Ignore) || (hit.point - s).magnitude < 0.04f * scale) n++;
                }
                float off = Mathf.Abs(Mathf.DeltaAngle(yaw, front));
                if (off > FrontCone) n -= spots.Count + 1; // a yaw past the cone sees the back: only if no front yaw sees anything
                if (n > bestSeen || n == bestSeen && off < bestOff) { best = yaw; bestSeen = n; bestOff = off; }
            }
            seen = bestSeen < 0 ? bestSeen + spots.Count + 1 : bestSeen;
            return best;
        }

        /// <summary>Degrees off the lot's front a fly-in may turn and still count as looking at the work side (the tester's yaw-50 tannery shot
        /// saw its back: the spots were "in sight" through the yard).</summary>
        const float FrontCone = 60f;

        /// <summary>#878 B91.e "Town comes: the racks move": the next rack (the fish rack, the hide rack, the mat, in turn) carried to its building.</summary>
        public static string RacksMove() => BeatHook?.Invoke("Town comes: the racks move") ?? "no B91.e";

        /// <summary>#878: the B91 uses started today (tests, the panel).</summary>
        public static string SmokeTanStatus() => Camp == null ? "no PeopleView" : Camp.SmokeTanStatus();
    }
}
