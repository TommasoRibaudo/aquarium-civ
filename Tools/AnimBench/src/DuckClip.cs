// #428 AnimBench: a clip-level "duckScene" block builds the dolls and the ducks from the game's own B15 timelines (View/Beats/DuckBeats.cs),
// so the bench plays exactly the CampScene the box plays. The parts become 0.1 s segments the way PeopleView drives a CampPart (the doll
// walks toward the part's spot at its pace, then shows its move; the part's pose laid on, while walking too when poseWalking says so).
//
//   "duckScene": { "use": "EggRun" | "FeatherPick" | "DucklingLine", "bank": [x, z], "toWater": [x, z],
//                  "gatherer": [x, z], "kids": [[x, z], ...], "duckStart": [x, z],      (EggRun)
//                  "fletcher": [x, z],                                                    (FeatherPick)
//                  "start": [x, z], "count": 4, "kid": [x, z], "laugher": [x, z] }       (DucklingLine)
//
// Objects made: "mother" (kind "duck") and "duckling1".."ducklingN" (kind "duckling"), drawn from the plan's DuckFrames.
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using AquariumCiv.Life;
using AquariumCiv.View;
using UnityEngine;
using PropSlot = AquariumCiv.View.PropSlot;

namespace AnimBench
{
    public static class DuckClip
    {
        const float Sample = 0.1f;

        public static void Expand(Clip c, JsonObject o, bool setDuration)
        {
            var use = Clip.Enum<CampUse>(Clip.Str(o, "use") ?? "EggRun", "duckScene.use");
            var bank = o["bank"] != null ? Clip.XZ(o["bank"], "duckScene.bank") : Vector2.zero;
            var toWater = o["toWater"] != null ? Clip.XZ(o["toWater"], "duckScene.toWater") : Vector2.up;
            CampScene s;
            var starts = new List<Vector2>();
            var roles = new List<string>();
            var kidFlags = new List<bool>();
            float length;
            switch (use)
            {
                case CampUse.EggRun:
                {
                    var g = Clip.XZ(o["gatherer"], "duckScene.gatherer");
                    var kids = new List<int>(); var kat = new List<Vector2>();
                    if (o["kids"] is JsonArray ks) foreach (var k in ks) { kids.Add(2 + kids.Count); kat.Add(Clip.XZ(k, "duckScene.kids[]")); }
                    var duckStart = o["duckStart"] != null ? Clip.XZ(o["duckStart"], "duckScene.duckStart") : bank + toWater * 0.8f;
                    s = DuckBeats.EggRunScene(1, g, kids, kat, bank, toWater, duckStart, 0f, out var plan);
                    starts.Add(g); roles.Add("gatherer"); kidFlags.Add(false);
                    for (int i = 0; i < kat.Count; i++) { starts.Add(kat[i]); roles.Add("kid" + (i + 1)); kidFlags.Add(true); }
                    c.Objects.Add(new ObjectSpec { Id = "mother", Kind = "duck", Radius = 0.03f, Pos = new Vector3(duckStart.x, 0f, duckStart.y), Duck = plan.Duck });
                    length = plan.Length;
                    // the lift is aimed at the mother on her nest (P1 the hand at the nest, P2 her answer)
                    break;
                }
                case CampUse.FeatherPick:
                {
                    var f = Clip.XZ(o["fletcher"], "duckScene.fletcher");
                    s = DuckBeats.FeatherScene(1, f, bank, toWater, 0f);
                    starts.Add(f); roles.Add("fletcher"); kidFlags.Add(false);
                    length = s.Length;
                    break;
                }
                case CampUse.DucklingLine:
                {
                    var start = Clip.XZ(o["start"], "duckScene.start");
                    var kid = Clip.XZ(o["kid"], "duckScene.kid");
                    bool laugh = o["laugher"] != null;
                    var lat = laugh ? Clip.XZ(o["laugher"], "duckScene.laugher") : default;
                    s = DuckBeats.DucklingScene(1, kid, laugh ? 2 : VillageScenes.Nobody, lat, start, bank, toWater, Clip.Int(o, "count", 4), 0f, out var plan);
                    starts.Add(kid); roles.Add("kid"); kidFlags.Add(true);
                    if (laugh) { starts.Add(lat); roles.Add("laugher"); kidFlags.Add(true); }
                    c.Objects.Add(new ObjectSpec { Id = "mother", Kind = "duck", Radius = 0.03f, Pos = new Vector3(start.x, 0f, start.y), Duck = u => plan.Frame(0, u) });
                    for (int i = 1; i <= plan.count; i++) { int k = i; c.Objects.Add(new ObjectSpec { Id = "duckling" + i, Kind = "duckling", Radius = 0.0125f, Pos = new Vector3(start.x, 0f, start.y), Duck = u => plan.Frame(k, u) }); }
                    length = plan.end;
                    break;
                }
                default: throw new ClipException("duckScene.use: " + use + " is not a #428 duck scene");
            }
            if (setDuration) c.Duration = length + 0.5f;
            for (int m = 0; m < s.Count; m++)
            {
                var d = new DollSpec { Id = roles[m], Role = roles[m], Kid = kidFlags[m], Seed = 428 * 7 + m * 13 };
                d.Phase = Bench.Hash01(d.Seed, 5) * 37f;
                Fill(c, s, m, starts[m], d, use == CampUse.EggRun && m == 0 ? "mother" : null);
                c.Dolls.Add(d);
            }
        }

        /// <summary>The member's parts as 0.1 s segments: PeopleView walks the doll toward each part's spot at its pace.</summary>
        static void Fill(Clip c, CampScene s, int m, Vector2 start, DollSpec d, string hitTarget)
        {
            var pos = start;
            float end = Math.Max(c.Duration, s.Length) + 1f;
            var parts = s.parts[m];
            CampPart last = null;
            var cuts = new List<float>();
            for (float t = 0f; t < end - 1e-4f; t += Sample) cuts.Add(t);
            foreach (var p in parts) { cuts.Add(p.from); cuts.Add(p.to); } // a part starts on its own frame (the lift's hit, P2's answer)
            cuts.Add(end);
            cuts.Sort();
            for (int ci = 0; ci + 1 < cuts.Count; ci++)
            {
                float t = cuts[ci], b = cuts[ci + 1];
                if (b - t < 1e-4f) continue;
                CampPart part = null;
                foreach (var p in parts) if (t + 1e-4f >= p.from && t + 1e-4f < p.to) { part = p; break; }
                part ??= last;
                if (part == null) { d.Segments.Add(Still(t, b, pos)); continue; }
                last = part;
                var to = Vector2.MoveTowards(pos, part.pos, part.speed * (b - t));
                bool moving = (to - pos).sqrMagnitude > 1e-10f;
                var seg = new Segment { T0 = t, T1 = b, From = pos, To = to, Steps = 1, StepSeconds = 4f, Prop = part.prop, Slot = part.slot };
                if (moving) { seg.Activity = part.run ? ActivityKind.RunOver : ActivityKind.Walk; seg.Style = DollStyle.Walk; }
                else { seg.Activity = ActivityKind.Watch; seg.Style = part.style; }
                seg.Face = new FaceSpec { Kind = FaceKind.Point, Point = part.face };
                if (part.pose != null && (!moving || part.poseWalking))
                {
                    var fn = part.pose; float off = t - part.from, len = part.Len;
                    seg.Pose = (ref DollPose p, float into, float l) => fn(ref p, into + off, len);
                }
                if (hitTarget != null && part.pose == (CampPoseFn)DuckBeats.LiftPose) seg.Target = hitTarget;
                if (Math.Abs(part.from - t) < 1e-3f) seg.Label = part.style + (part.pose != null ? "+pose" : "");
                d.Segments.Add(seg);
                pos = to;
            }
            if (d.Segments.Count > 0) d.Segments[d.Segments.Count - 1].EndBeat = true;
        }

        static Segment Still(float a, float b, Vector2 at) => new Segment { T0 = a, T1 = b, From = at, To = at, Activity = ActivityKind.Watch, Style = DollStyle.Stand, Steps = 1, StepSeconds = 4f };
    }
}
