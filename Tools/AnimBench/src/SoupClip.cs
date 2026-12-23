// #1101 AnimBench (B98): a clip-level "soupScene" block builds the dolls, the pot, the three poles, the carrying pole and the ladle from
// the game's own soup scenes (View/Beats/SoupScenes.cs), so the bench plays exactly the scene and the frames the box plays.
//
//   "soupScene": { "use": "Fill" | "TopUp" | "Stir" | "Serve" | "Peek" | "Sniff" | "Away" | "Aside" | "Back" | "Drum", "fire": [x, z], "stash": [x, z],
//                  "toCam": [x, z], "cook": [x, z], "helper": [x, z], "kid": [x, z], "kid2": [x, z], "takers": [[x, z], ...],
//                  "goTo": [[x, z], ...], "home": true, "level": 1, "alone": false }
//
// One object "soup" (kind "soup") carries the whole frame; render.py draws it.
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using AquariumCiv.View;
using UnityEngine;

namespace AnimBench
{
    public static class SoupClip
    {
        public static void Expand(Clip c, JsonObject o, bool setDuration)
        {
            Vector2 V(string k, Vector2 or) => o[k] != null ? Clip.XZ(o[k], "soupScene." + k) : or;
            List<Vector2> L(string k) { var l = new List<Vector2>(); if (o[k] is JsonArray a) foreach (var x in a) l.Add(Clip.XZ(x, "soupScene." + k)); return l; }
            string use = Clip.Str(o, "use") ?? "Fill";
            var fire = V("fire", Vector2.zero); var stash = V("stash", fire + new Vector2(-0.51f, -0.21f));
            float cy = 28f * Mathf.Deg2Rad; var toCam = V("toCam", new Vector2(-Mathf.Sin(cy), -Mathf.Cos(cy)));
            var cook = V("cook", fire + new Vector2(0.4f, 0f)); var helper = V("helper", fire + new Vector2(-0.3f, 0.35f)); var kid = V("kid", fire + new Vector2(-0.55f, 0.1f));
            float level = Clip.Num(o, "level", 1f);
            int none = VillageScenes.Nobody; int h = Clip.Bool(o, "alone", false) ? none : 2;
            var roles = new List<(string id, Vector2 at, bool kid)>();
            SoupScenes.Plan plan;
            var turned = SoupScenes.PotAway(stash, fire);
            switch (use)
            {
                case "Fill": case "TopUp": case "Back":
                    plan = SoupScenes.Fill(1, h, cook, helper, stash, fire, toCam, Clip.Bool(o, "fish", false), use == "TopUp", use == "Back" ? 0.6f : 0.4f, 0f, use == "Back");
                    roles.Add(("cook", cook, false)); if (h != none) roles.Add(("helper", helper, false));
                    break;
                case "Stir": plan = SoupScenes.Stir(1, cook, fire, toCam, level, Clip.Num(o, "for", 5f), 0f); roles.Add(("cook", cook, false)); break;
                case "Serve":
                {
                    var at = L("takers"); var go = L("goTo"); var keys = new List<int>(); for (int i = 0; i < at.Count; i++) keys.Add(10 + i);
                    plan = SoupScenes.Serve(1, cook, keys, at, go, Clip.Bool(o, "home", false), fire, toCam, 1f, Clip.Num(o, "to", 0.5f), 0f);
                    roles.Add(("cook", cook, false)); for (int i = 0; i < at.Count; i++) roles.Add(("taker" + (i + 1), at[i], false));
                    break;
                }
                case "Peek": plan = SoupScenes.Peek(3, 1, kid, cook, fire, toCam, level, 0f); roles.Add(("kid", kid, true)); roles.Add(("cook", SoupGeo.Block(fire, toCam), false)); break;
                case "Sniff": plan = SoupScenes.Sniff(4, cook, fire, toCam, level, 0f); roles.Add(("passer", cook, false)); break;
                case "Away": case "Aside":
                    plan = SoupScenes.Away(1, h, 3, cook, helper, kid, stash, fire, toCam, 0f, use == "Aside", use == "Aside" ? 0.6f : 0f);
                    roles.Add(("cook", cook, false)); if (h != none) roles.Add(("helper", helper, false)); if (use == "Away") roles.Add(("kid", kid, true));
                    break;
                case "Drum":
                {
                    var kid2 = V("kid2", kid + new Vector2(0.1f, -0.2f));
                    var s = CampScenes6.PotDrum(new[] { 3, 5 }, new[] { kid, kid2 }, 1, cook, turned, toCam, Clip.Num(o, "for", 4f), 0f);
                    plan = new SoupScenes.Plan { scene = s, frame = t => new SoupFrame { pot = new Vector3(turned.x, 0f, turned.y), turn = 180f, bowls = true, ladleBy = -1 } };
                    roles.Add(("kid", kid, true)); roles.Add(("kid2", kid2, true)); roles.Add(("cook", cook, false));
                    break;
                }
                default: throw new ClipException("soupScene.use: '" + use + "' is not Fill, TopUp, Stir, Serve, Peek, Sniff, Away, Aside, Back or Drum");
            }
            var sc = plan.scene;
            if (setDuration) c.Duration = sc.Length + 0.6f;
            string Role(int m) => m >= 0 && m < roles.Count ? roles[m].id : null;
            var bowls = SoupScenes.BowlsAt(turned, toCam); var block = SoupGeo.Block(fire, toCam);
            c.Objects.Add(new ObjectSpec { Id = "stash", Kind = "stash", Radius = 0.055f, Pos = new Vector3(stash.x, 0f, stash.y) });
            c.Objects.Add(new ObjectSpec
            {
                Id = "soup", Kind = "soup", Radius = 0.1f, Pos = new Vector3(fire.x, 0f, fire.y),
                Soup = (t, hands, st) =>
                {
                    var f = plan.frame(t);
                    var a = hands(Role(0)); var b = hands(Role(1));
                    var pot = f.pot; if (f.onPole) pot = (f.pole ? (a + b) * 0.5f : a + new Vector3(0f, SoupGeo.Bail - 0.09f, 0f)) - new Vector3(0f, SoupGeo.Bail, 0f);
                    st["px"] = pot.x; st["py"] = pot.y; st["pz"] = pot.z; st["turn"] = f.turn; st["level"] = f.level; st["water"] = f.water ? 1f : 0f;
                    st["hang"] = f.open > 0.5f && !f.onPole && f.pot.y > 0.06f ? 1f : 0f; st["fx"] = fire.x; st["fz"] = fire.y;
                    st["open"] = f.open; st["block"] = f.block ? 1f : 0f; st["bx"] = block.x; st["bz"] = block.y; st["bowls"] = f.bowls ? 1f : 0f; st["ox"] = bowls.x; st["oz"] = bowls.y;
                    st["pole"] = f.pole ? 1f : 0f; st["ax"] = a.x; st["ay"] = a.y; st["az"] = a.z; st["cx"] = b.x; st["cy"] = b.y; st["cz"] = b.z;
                    st["held"] = f.polesHeld ? 1f : 0f; if (f.polesHeld) { var q = hands(Role(f.polesBy)); st["qx"] = q.x; st["qy"] = q.y; st["qz"] = q.z; }
                    st["ladle"] = f.ladleBy >= 0 ? 1f : 0f; if (f.ladleBy >= 0) { var q = hands(Role(f.ladleBy)); st["lx"] = q.x; st["ly"] = q.y; st["lz"] = q.z; st["sx"] = f.scoop.x; st["sy"] = f.scoop.y; st["sz"] = f.scoop.z; }
                    for (int i = 0; i < 3; i++) { var g = SoupGeo.Foot(i, fire, toCam); st["g" + i + "x"] = g.x; st["g" + i + "z"] = g.y; }
                    // the last steam, splash, spark or dust: seconds since (the look is render.py's)
                    foreach (var k in new[] { "steam", "splash", "spark", "dust" }) st[k] = -1f;
                    foreach (var e in sc.fx)
                    {
                        float age = t - e.time; if (age < 0f || age > 1.6f) continue;
                        string k = e.kind == CampFxKind.PotSteam ? "steam" : e.kind == CampFxKind.Droplets ? "splash" : e.kind == CampFxKind.Sparks ? "spark" : e.kind == CampFxKind.Dust ? "dust" : null;
                        if (k == null) continue; if (st[k] < 0f || age < st[k]) { st[k] = age; if (k == "splash") { st["wx"] = e.at.x; st["wy"] = e.at.y; st["wz"] = e.at.z; } if (k == "dust") { st["dx"] = e.at.x; st["dz"] = e.at.z; } }
                    }
                    int n = 0;
                    foreach (var e in sc.arcs)
                    {
                        float u = (t - e.from) / e.seconds; if (u < 0f || u > 1f || n >= 6) continue;
                        var p0 = hands(Role(e.member)); var p = Vector3.Lerp(p0, e.to, u) + Vector3.up * (e.h * 4f * u * (1f - u));
                        st["t" + n + "x"] = p.x; st["t" + n + "y"] = p.y; st["t" + n + "z"] = p.z; st["t" + n + "w"] = e.water ? 1f : 0f; n++;
                    }
                    st["thrown"] = n;
                },
            });
            for (int m = 0; m < sc.Count; m++)
            {
                var (id, at, isKid) = roles[m];
                var d = new DollSpec { Id = id, Role = id, Kid = isKid, Seed = 1101 * 7 + m * 13 };
                d.Phase = Bench.Hash01(d.Seed, 5) * 37f;
                MillClip.Fill(c, sc, m, at, d);
                c.Dolls.Add(d);
            }
        }
    }
}
