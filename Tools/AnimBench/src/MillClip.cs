// #930 AnimBench (B89.11): a clip-level "millScene" block builds the dolls and the mill from the game's own B89 builders
// (View/Beats/MillScenes.cs), so the bench plays exactly the CampScene and the MillPlan the box plays (WindView turns the body, holds the
// sails, sets the cloths from the same plan). The parts become 0.1 s segments the way PeopleView drives a CampPart (the doll walks toward
// the part's spot at min(0.75, pace x 1.1 + distance x 1.5), as PeopleView.Drive; a Hidden part hides the doll and puts it on its spot).
//
//   "millScene": { "use": "IntoTheWind" | "CapRound" | "Cloths" | "Ladder",
//                  "post": [x, z], "lotYaw": 0, "turn0": 0,            the mill: its post, its lot's yaw, its body's turn so far
//                  "by": 40, "slip": true,                              IntoTheWind / CapRound: the turn (degrees), a kid slips
//                  "set": true,                                         Cloths: set at dawn (true) or furl at dusk (false)
//                  "climb": true, "sitFor": 10,                         Ladder
//                  "miller": [x, z], "kids": [[x, z], ...],             who starts where
//                  "wind": 40, "spin0": 0, "base": 0 }                  the sails: degrees a second, their spin at the start, base angle
//
// Object made: "mill" (kind "mill", drawn by render.py: the trestle and post or the smock and stage, the body or cap at its yaw, the
// tail pole, the ladder, the four sails at their spin with each cloth set or furled). State channels: bodyYaw, lotYaw, spin, base,
// cloth0..cloth3, squash, town, held.
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using AquariumCiv.Life;
using AquariumCiv.View;
using UnityEngine;

namespace AnimBench
{
    public struct MillFrame
    {
        public float bodyYaw, lotYaw, spin, baseAngle, squash;
        public bool town, held;
        public float c0, c1, c2, c3;
    }

    public static class MillClip
    {
        const float Sample = 0.1f;

        /// <summary>The last expanded scene and plan (the tests read them).</summary>
        public static CampScene LastScene;
        public static MillPlan LastPlan;

        public static void Expand(Clip c, JsonObject o, bool setDuration)
        {
            string use = Clip.Str(o, "use") ?? "IntoTheWind";
            var post = o["post"] != null ? Clip.XZ(o["post"], "millScene.post") : Vector2.zero;
            float lotYaw = Clip.Num(o, "lotYaw", 0f), turn0 = Clip.Num(o, "turn0", 0f);
            float wind = Clip.Num(o, "wind", 40f), spin0 = Clip.Num(o, "spin0", 0f), baseAngle = Clip.Num(o, "base", 0f);
            var miller = o["miller"] != null ? Clip.XZ(o["miller"], "millScene.miller") : post + new Vector2(0.5f, -0.6f);
            var kidsAt = new List<Vector2>();
            if (o["kids"] is JsonArray ks) foreach (var k in ks) kidsAt.Add(Clip.XZ(k, "millScene.kids[]"));
            var kidKeys = new List<int>(); for (int i = 0; i < kidsAt.Count; i++) kidKeys.Add(10 + i);
            CampScene s; MillPlan plan;
            bool town;
            var roles = new List<(string id, Vector2 at, bool kid)>();
            switch (use)
            {
                case "IntoTheWind":
                    town = false;
                    s = MillScenes.IntoTheWind(1, miller, kidKeys, kidsAt, post, lotYaw + turn0, turn0, Clip.Num(o, "by", 40f), Clip.Bool(o, "slip", true), 0f, out plan);
                    roles.Add(("miller", miller, false)); for (int i = 0; i < kidsAt.Count && i < 2; i++) roles.Add(("kid" + (i + 1), kidsAt[i], true));
                    break;
                case "CapRound":
                    town = true;
                    s = MillScenes.CapRound(1, miller, post, lotYaw, turn0, Clip.Num(o, "by", 30f), 0f, out plan);
                    roles.Add(("miller", miller, false));
                    break;
                case "Cloths":
                    town = Clip.Bool(o, "town", false);
                    s = MillScenes.Cloths(1, miller, post, lotYaw, lotYaw + turn0, town, Clip.Bool(o, "set", true), 0f, out plan);
                    roles.Add(("miller", miller, false));
                    break;
                case "Ladder":
                    town = false;
                    s = MillScenes.Ladder(kidKeys, kidsAt, post, lotYaw + turn0, wind, Clip.Num(o, "sitFor", 10f), Clip.Bool(o, "climb", false), 0f);
                    plan = new MillPlan { turn0 = turn0, turn1 = turn0 };
                    for (int i = 0; i < kidsAt.Count && i < 2; i++) roles.Add(("kid" + (i + 1), kidsAt[i], true));
                    break;
                default: throw new ClipException("millScene.use: '" + use + "' is not IntoTheWind, CapRound, Cloths or Ladder");
            }
            plan.town = town;
            LastScene = s; LastPlan = plan;
            if (setDuration) c.Duration = s.Length + 0.5f;
            float down = MillGeo.DownPhase(baseAngle, town);
            bool setStart = use != "Cloths" || !Clip.Bool(o, "set", true);
            float before = setStart ? 1f : 0f;
            var pl = plan;
            c.Objects.Add(new ObjectSpec
            {
                Id = "mill", Kind = "mill", Radius = 0.18f, Pos = new Vector3(post.x, 0f, post.y), Yaw = lotYaw,
                Mill = t => new MillFrame
                {
                    bodyYaw = lotYaw + pl.TurnAt(t), lotYaw = lotYaw, spin = pl.SpinAt(t, spin0, wind, down), baseAngle = baseAngle,
                    squash = pl.SquashAt(t), town = town, held = pl.Held(t),
                    c0 = pl.ClothAt(0, t, before, spin0, wind, down), c1 = pl.ClothAt(1, t, before, spin0, wind, down),
                    c2 = pl.ClothAt(2, t, before, spin0, wind, down), c3 = pl.ClothAt(3, t, before, spin0, wind, down),
                },
            });
            for (int m = 0; m < s.Count; m++)
            {
                var (id, at, kid) = roles[m];
                var d = new DollSpec { Id = id, Role = id, Kid = kid, Seed = 930 * 7 + m * 13 };
                d.Phase = Bench.Hash01(d.Seed, 5) * 37f;
                Fill(c, s, m, at, d);
                c.Dolls.Add(d);
            }
        }

        /// <summary>The member's parts as 0.1 s segments (cut on every part's edge): PeopleView walks the doll toward each part's spot.</summary>
        public static void Fill(Clip c, CampScene s, int m, Vector2 start, DollSpec d)
        {
            var pos = start;
            float end = Math.Max(c.Duration, s.Length) + 1f;
            var parts = s.parts[m];
            CampPart last = null;
            var cuts = new List<float>();
            for (float t = 0f; t < end - 1e-4f; t += Sample) cuts.Add(t);
            foreach (var p in parts) { cuts.Add(p.from); cuts.Add(p.to); }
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
                if (part.style == DollStyle.Hidden)
                {   // #930: hidden (inside the mill): on its spot at once, not drawn (PeopleView.Drive)
                    pos = part.pos;
                    d.Segments.Add(new Segment { T0 = t, T1 = b, From = pos, To = pos, Activity = ActivityKind.Watch, Style = DollStyle.Hidden, Hidden = true, Steps = 1, StepSeconds = 4f });
                    continue;
                }
                float dist = (part.pos - pos).magnitude;
                float speed = Mathf.Min(0.75f, part.speed * 1.1f + dist * 1.5f); // PeopleView.Drive's catch-up
                var to = Vector2.MoveTowards(pos, part.pos, speed * (b - t));
                bool moving = (to - pos).sqrMagnitude > 1e-10f;
                var seg = new Segment { T0 = t, T1 = b, From = pos, To = to, Steps = 1, StepSeconds = 4f, Prop = part.prop, Slot = part.slot };
                seg.Activity = moving && part.style != DollStyle.Sit ? (part.run ? ActivityKind.RunOver : ActivityKind.Walk) : ActivityKind.Watch;
                seg.Style = part.style; // walking or not is the speed's (Bench, as PeopleView.Drive)
                seg.Face = new FaceSpec { Kind = FaceKind.Point, Point = part.face };
                if (part.pose != null && (!moving || part.poseWalking))
                {
                    var fn = part.pose; float off = t - part.from, len = part.Len;
                    seg.Pose = (ref DollPose p, float into, float l) => fn(ref p, into + off, len);
                }
                if (Math.Abs(part.from - t) < 1e-3f) seg.Label = (MillScenes.NameOf(part.pose) ?? part.style.ToString());
                d.Segments.Add(seg);
                pos = to;
            }
            if (d.Segments.Count > 0) d.Segments[d.Segments.Count - 1].EndBeat = true;
        }

        static Segment Still(float a, float b, Vector2 at) => new Segment { T0 = a, T1 = b, From = at, To = at, Activity = ActivityKind.Watch, Style = DollStyle.Stand, Steps = 1, StepSeconds = 4f };
    }
}
