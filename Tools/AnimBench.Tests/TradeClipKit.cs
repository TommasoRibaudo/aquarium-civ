// B87 / B90: the director's kit for the market-part and shop-counter clips (MarketPartClipTests, ShopCounterClipTests): a stage of HouseUses
// (View/Beats/MarketPartScenes.cs, ShopCounterScenes.cs) written as an AnimBench clip. It is HousePieceClipTests' stage → clip, with the B87/B90
// things (a hinged board turned by its tilt, a prop stick, the bell rope's end, the bell, a hanging fish, the coin, goods, loaves, the bar, an
// apple), their yaw and size, and the bell's note puffs. Hit targets "@board", "@stick", "@rope", "@fish", "@goods", "@loaf", "@coin",
// "@bar", "@apple": the use's thing of that kind that changes during the part (nearest what they face).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.View;
using UnityEngine;

namespace AnimBenchTests
{
    static class TradeClipKit
    {
        public static double R(float v) => Math.Round(v, 3);
        public static JsonArray V(Vector2 v) => new JsonArray(R(v.x), R(v.y));
        public static JsonArray V3(Vector3 v) => new JsonArray(R(v.x), R(v.y), R(v.z));
        public static float YawOf(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

        public static JsonObject Obj(string id, string kind, Vector2 at, float y, float r, float yaw = 0f, JsonObject state = null)
        {
            var o = new JsonObject { ["id"] = id, ["kind"] = kind, ["pos"] = new JsonArray(R(at.x), R(y), R(at.y)), ["radius"] = R(r) };
            if (Mathf.Abs(yaw) > 1e-3f) o["yaw"] = R(yaw);
            if (state != null) o["state"] = state;
            return o;
        }

        /// <summary>A solid piece nobody may stand inside: a box round <see cref="at"/>, <see cref="halfAlong"/> / <see cref="halfAcross"/>, <see cref="top"/> high.</summary>
        public sealed class Solid
        {
            public string Id; public Vector2 at, along; public float halfAlong, halfAcross, top;
            public bool Inside(Vector2 p, float margin) { var d = p - at; var n = new Vector2(-along.y, along.x); return Mathf.Abs(Vector2.Dot(d, along)) < halfAlong - margin && Mathf.Abs(Vector2.Dot(d, n)) < halfAcross - margin; }
        }

        public sealed class Stage
        {
            public string Name, Notes;
            public readonly List<(HouseUse use, float at)> Uses = new List<(HouseUse, float)>();
            public readonly Dictionary<int, string> Id = new Dictionary<int, string>();
            public readonly HashSet<int> Kids = new HashSet<int>();
            public readonly List<JsonObject> Objects = new List<JsonObject>();
            public readonly List<Solid> Solids = new List<Solid>();
            public Func<int, CampPart, string> Target = (k, p) => null;
            public Vector2 Focus; public float Span = 1.1f, Yaw = 28f, Pitch = 32f;
            public string[] KnownGaps = new string[0];
            public void Who(int key, string id, bool kid = false) { Id[key] = id; if (kid) Kids.Add(key); }
            public HouseUse Add(HouseUse u, float at = 0f) { Uses.Add((u, at)); return u; }
        }

        public static string NameOf(CampPoseFn fn) => MarketPartScenes.NameOf(fn) ?? ShopCounterScenes.NameOf(fn) ?? ChurchBellScenes.NameOf(fn) ?? HousePieceScenes.NameOf(fn)
            ?? SmokehouseScenes.NameOf(fn) ?? TanneryScenes.NameOf(fn) ?? RackGoScenes.NameOf(fn); // #878

        static string KindOf(HouseThingKind k) => k switch
        {
            HouseThingKind.Board => "board", HouseThingKind.Stick => "stick", HouseThingKind.Rope => "rope", HouseThingKind.Bell => "bell",
            HouseThingKind.Fish => "fishh", HouseThingKind.Coin => "coin", HouseThingKind.Goods => "goods", HouseThingKind.Loaf => "loaf",
            HouseThingKind.Bar => "bar", HouseThingKind.Apple => "apple",
            HouseThingKind.Bush => "bushball", HouseThingKind.Mug => "mug", HouseThingKind.Log => "log", HouseThingKind.Cloth => "cloth",
            HouseThingKind.Barrel => "barrel", HouseThingKind.Spigot => "spigot", HouseThingKind.Table => "table",
            // #878 (B91)
            HouseThingKind.FishFlat => "fishflat", HouseThingKind.FishOpen => "fishopen", HouseThingKind.Strip => "strip", HouseThingKind.Basket => "basketg",
            HouseThingKind.Hide => "hide", HouseThingKind.Pole => "pole", HouseThingKind.Sack => "sackg", HouseThingKind.Dog => "dogx", HouseThingKind.Mat => "mat", _ => "panel",
        };

        static JsonObject Step(Stage st, HouseUse u, float off, HouseHold h)
        {
            var o = new JsonObject { ["t"] = R(h.t + off) };
            string id(int m) => st.Id[u.scene.keys[m]];
            switch (h.grip)
            {
                case HouseGrip.Ground: o["at"] = V3(h.at); break;
                case HouseGrip.HandR: o["at"] = id(h.member) + ".hand"; break;
                case HouseGrip.HandL: o["at"] = id(h.member) + ".handL"; break;
                case HouseGrip.Hands: o["at"] = id(h.member) + ".hands"; break;
                case HouseGrip.Pair: o["at"] = id(h.member) + ".hand|" + id(h.member2) + ".handL"; break;
                case HouseGrip.Front: o["at"] = id(h.member) + ".front"; break;
                case HouseGrip.Back: o["at"] = id(h.member) + ".back"; break;
                default: o["at"] = "gone"; break;
            }
            if (h.move > 1e-4f) o["move"] = R(h.move);
            if (h.arc > 1e-4f) o["arc"] = R(h.arc);
            if (Mathf.Abs(h.tilt) > 1e-3f) o["tilt"] = R(h.tilt);
            return o;
        }

        /// <summary>The clip's objects: the stage's pieces, every use's things (one that starts on the ground where an earlier one of its kind was left
        /// joins it), a puff per Dust / Droplets / Chime effect.</summary>
        static List<JsonObject> Objects(Stage st, out List<(string id, float t, Vector3 at)> puffs, out Dictionary<HouseThing, string> thingIds)
        {
            var list = st.Objects.Select(o => (JsonObject)JsonNode.Parse(o.ToJsonString())).ToList();
            var open = new List<(JsonObject obj, Vector3 at, float t, HouseThingKind kind)>();
            thingIds = new Dictionary<HouseThing, string>();
            var count = new Dictionary<string, int>();
            int hue = 0;
            foreach (var (u, off) in st.Uses.OrderBy(x => x.at))
                foreach (var th in u.things)
                {
                    var steps = th.path.OrderBy(h => h.t).ToList();
                    JsonObject obj = null; int skip = 0;
                    if (steps.Count > 0 && steps[0].grip == HouseGrip.Ground)
                    {
                        int j = open.FindIndex(x => x.kind == th.kind && (x.at - steps[0].at).magnitude < 0.02f && x.t <= steps[0].t + off + 1e-3f);
                        if (j >= 0) { obj = open[j].obj; open.RemoveAt(j); skip = 1; }
                    }
                    if (obj == null)
                    {
                        string kind = KindOf(th.kind);
                        count[kind] = count.TryGetValue(kind, out var c) ? c + 1 : 1;
                        obj = new JsonObject { ["id"] = kind + count[kind], ["kind"] = kind, ["radius"] = R(th.kind == HouseThingKind.Board ? Mathf.Max(0.03f, th.halfWidth) : 0.012f), ["carry"] = new JsonArray() };
                        if (th.kind is HouseThingKind.Board or HouseThingKind.Stick or HouseThingKind.Bell or HouseThingKind.Fish or HouseThingKind.Bar
                            or HouseThingKind.Strip or HouseThingKind.Pole or HouseThingKind.Dog or HouseThingKind.Mat) obj["yaw"] = R(YawOf(th.outward)); // #878
                        var state = new JsonObject();
                        if (th.length > 0f) state["len"] = R(th.length);
                        if (th.halfWidth > 0f) state["half"] = R(th.halfWidth);
                        if (th.kind == HouseThingKind.Goods) state["hue"] = hue++ % 3;
                        if (th.kind == HouseThingKind.Rope && steps.Count > 0)
                        {   // #926: a rope may hang from a window off to the side of its rest (th.hangFrom), else straight above it
                            var top = th.hangFrom ?? steps[0].at + Vector3.up * th.length;
                            state["tx"] = R(top.x); state["ty"] = R(top.y); state["tz"] = R(top.z);
                        }
                        if (state.Count > 0) obj["state"] = state;
                        list.Add(obj);
                    }
                    thingIds[th] = (string)obj["id"];
                    var arr = (JsonArray)obj["carry"];
                    for (int i = skip; i < steps.Count; i++) arr.Add(Step(st, u, off, steps[i]));
                    var last = steps.Count > 0 ? steps[steps.Count - 1] : default;
                    if (steps.Count > 0 && last.grip == HouseGrip.Ground) open.Add((obj, last.at, last.t + off, th.kind));
                }
            puffs = new List<(string, float, Vector3)>();
            int n = 0;
            foreach (var (u, off) in st.Uses)
                foreach (var f in u.scene.fx)
                    if (f.kind is CampFxKind.Droplets or CampFxKind.Dust or CampFxKind.Chime && f.anchor == CampAnchor.Ground)
                    {
                        string pid = "puff" + (++n);
                        float t = f.time + off;
                        list.Add(new JsonObject { ["id"] = pid, ["kind"] = "puff", ["pos"] = V3(f.at), ["radius"] = 0.02, ["showAt"] = R(t), ["hideAt"] = R(t + 0.45f), ["state"] = new JsonObject { ["fx"] = (int)f.kind } });
                        puffs.Add((pid, t, f.at));
                    }
            return list;
        }

        public static JsonObject ToClip(Stage st)
        {
            var objs = Objects(st, out var puffs, out var thingIds);
            float dur = st.Uses.Max(x => x.at + x.use.scene.Length) + 0.8f;
            var byKey = new Dictionary<int, List<(CampPart p, float off, HouseUse u)>>();
            foreach (var (u, off) in st.Uses)
                for (int m = 0; m < u.scene.Count; m++)
                {
                    int key = u.scene.keys[m];
                    if (!byKey.TryGetValue(key, out var l)) byKey[key] = l = new List<(CampPart, float, HouseUse)>();
                    foreach (var p in u.scene.parts[m]) l.Add((p, off, u));
                }
            var dolls = new JsonArray();
            foreach (var key in st.Id.Keys.Where(byKey.ContainsKey))
            {
                var parts = byKey[key].OrderBy(x => x.p.from + x.off).ToList();
                var segs = new JsonArray();
                var first = parts[0];
                float start = first.p.from + first.off;
                var cur = first.u.starts[key];
                if (start > 1e-3f) segs.Add(new JsonObject { ["t"] = 0, ["dur"] = R(start), ["pos"] = V(cur), ["hidden"] = true });
                float lastEnd = start, lastFit = 0f; bool lastDeep = false;
                foreach (var (p, off, u) in parts)
                {
                    float from = p.from + off, len = p.to - p.from;
                    if (len <= 1e-4f) continue;
                    if (from > lastEnd + 1e-3f)
                    {   // the wait between two uses keeps the last one's fit (the keeper still in the opening)
                        var gap = new JsonObject { ["t"] = R(lastEnd), ["dur"] = R(from - lastEnd), ["pos"] = V(cur), ["style"] = "Stand" };
                        if (lastFit > 0f) { gap["fit"] = R(lastFit); if (lastDeep) gap["fitDeep"] = true; }
                        segs.Add(gap);
                    }
                    var to = p.keepSpot ? cur : p.pos;
                    string poseName = NameOf(p.pose);
                    if (p.pose != null && poseName == null) throw new InvalidOperationException($"{st.Name}: an unnamed pose on {st.Id[key]} at {from:0.00}");
                    JsonObject Seg(float t0, float d)
                    {
                        var o = new JsonObject { ["t"] = R(t0), ["dur"] = R(d) };
                        if (p.prop != PropKind.None) { o["prop"] = p.prop.ToString(); o["slot"] = p.slot.ToString(); }
                        if (p.fit > 0f) { o["fit"] = R(p.fit); if (p.fitDeep) o["fitDeep"] = true; } // B90 fix: inside a shop's opening (#935: no floor there)
                        return o;
                    }
                    if (p.style == DollStyle.Hidden) { var h = Seg(from, len); h["pos"] = V(to); h["hidden"] = true; segs.Add(h); cur = to; lastEnd = from + len; lastFit = p.fit; lastDeep = p.fitDeep; continue; }
                    float dist = (to - cur).magnitude, wt = 0f;
                    if (dist > 1e-4f)
                    {
                        wt = p.step ? len : Mathf.Min(len, dist / Mathf.Max(0.02f, p.speed));
                        var w = Seg(from, wt); w["from"] = V(cur); w["to"] = V(to); w["style"] = "Stand";
                        if (p.poseWalking && poseName != null) w["pose"] = poseName;
                        w["label"] = p.run ? "run" : p.step ? "step" : "walk";
                        if (p.step) { w["beatStep"] = true; w["face"] = V(p.face); }
                        string tgt = p.poseWalking ? TargetOf(st, key, p, from, from + wt, puffs, thingIds, u, off) : null;
                        if (tgt != null) w["target"] = tgt;
                        segs.Add(w);
                    }
                    float rest = len - wt;
                    if (rest > 1e-3f)
                    {
                        var r = Seg(from + wt, rest); r["pos"] = V(to); r["style"] = p.style.ToString();
                        if (p.step) r["beatStep"] = true;
                        if ((p.face - to).sqrMagnitude > 1e-6f && !p.keepSpot) r["face"] = V(p.face);
                        if (poseName != null) { r["pose"] = poseName; r["label"] = poseName; }
                        string tgt = TargetOf(st, key, p, from + wt, from + len, puffs, thingIds, u, off);
                        if (tgt != null) r["target"] = tgt;
                        segs.Add(r);
                    }
                    cur = to; lastEnd = from + len; lastFit = p.fit; lastDeep = p.fitDeep;
                }
                if (dur - lastEnd > 1.5f) segs.Add(new JsonObject { ["t"] = R(lastEnd + 0.4f), ["dur"] = R(dur - lastEnd - 0.4f), ["pos"] = V(cur), ["hidden"] = true });
                var d = new JsonObject { ["id"] = st.Id[key], ["seed"] = 8700 + key };
                if (st.Kids.Contains(key)) d["kid"] = true;
                d["timeline"] = segs;
                dolls.Add(d);
            }
            var o2 = new JsonArray(); foreach (var o in objs) o2.Add(o);
            var gaps = new JsonArray(); foreach (var g in st.KnownGaps) gaps.Add(g);
            var clip = new JsonObject
            {
                ["name"] = st.Name, ["notes"] = st.Notes,
                ["duration"] = R(dur), ["fps"] = 30, ["warmup"] = 0.5,
                ["camera"] = new JsonObject { ["view"] = "default", ["focus"] = V(st.Focus), ["span"] = R(st.Span), ["yaw"] = R(st.Yaw), ["pitch"] = R(st.Pitch) },
                ["sheet"] = new JsonObject { ["from"] = 0.2, ["to"] = R(dur - 0.3f), ["frames"] = 24, ["columns"] = 6 },
                ["knownGaps"] = gaps, ["objects"] = o2, ["dolls"] = dolls,
            };
            var roofs = Roofs(st.Uses.Select(x => x.use.scene));
            if (roofs.Count > 0) clip["roofs"] = roofs;
            return clip;
        }

        /// <summary>#935: the doors and roofs of the scenes' places (CampScene.roofs) as the clip's "roofs" (AnimBench fits a doll under one).</summary>
        public static JsonArray Roofs(IEnumerable<CampScene> scenes)
        {
            var list = new JsonArray(); var seen = new HashSet<string>();
            foreach (var sc in scenes)
                foreach (var r in sc.roofs)
                {
                    var o = new JsonObject { ["mid"] = V(r.mid), ["out"] = V(r.outward), ["half"] = R(r.half), ["inside"] = R(r.inside), ["depth"] = R(r.depth), ["lead"] = R(r.lead), ["roomWall"] = R(r.roomWall), ["roomEdge"] = R(r.roomEdge) };
                    if (r.floor > 0f) o["floor"] = R(r.floor);
                    if (seen.Add(o.ToJsonString())) list.Add(o);
                }
            return list;
        }

        static HouseThingKind? KindOfTarget(string t) => t switch
        {
            "@board" => HouseThingKind.Board, "@stick" => HouseThingKind.Stick, "@rope" => HouseThingKind.Rope, "@fish" => HouseThingKind.Fish,
            "@goods" => HouseThingKind.Goods, "@loaf" => HouseThingKind.Loaf, "@coin" => HouseThingKind.Coin, "@bar" => HouseThingKind.Bar,
            "@apple" => HouseThingKind.Apple, _ => null,
        };

        /// <summary>The target of a hit part: the stage's rule; "@puff": the puff in the part nearest it; "@kind": the use's thing of that kind that
        /// changes during the part (a step starts in it), nearest what they face.</summary>
        static string TargetOf(Stage st, int key, CampPart p, float a, float b, List<(string id, float t, Vector3 at)> puffs, Dictionary<HouseThing, string> things, HouseUse u, float off)
        {
            string t = st.Target(key, p);
            if (t == null || !t.StartsWith("@")) return t;
            if (t == "@puff")
            {
                var c = puffs.Where(x => x.t >= a - 0.05f && x.t <= b + 0.05f).OrderBy(x => (new Vector2(x.at.x, x.at.z) - p.pos).sqrMagnitude).ToList();
                return c.Count > 0 ? c[0].id : null;
            }
            var kind = KindOfTarget(t) ?? throw new InvalidOperationException("unknown target " + t);
            float la = a - off, lb = b - off;
            Vector2 PosOf(HouseThing x) { foreach (var h in x.path) if (h.grip == HouseGrip.Ground) return new Vector2(h.at.x, h.at.z); return p.face; }
            var best = u.things.Where(x => x.kind == kind && x.path.Any(h => h.t >= la - 0.02f && h.t <= lb + 0.02f))
                .OrderBy(x => (PosOf(x) - p.face).sqrMagnitude).FirstOrDefault();
            return best != null ? things[best] : null;
        }

        public static string Json(Stage st) => ToClip(st).ToJsonString(new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() }).Replace("\r\n", "\n") + "\n";
        public static string PathOf(string name) => Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json");
        public static Track Run(string name, out Clip c) { c = Clip.Load(PathOf(name)); return new Simulator(c).Run(); }
        public static string PoseAt(DollTrack d, int f) => d.Spec.Segments[d.Frames[f].Segment].PoseName;
        public static float Tilt(ObjectTrack o, int f) => o.Frames[f].State != null && o.Frames[f].State.TryGetValue("tilt", out var v) ? v : 0f;
    }
}
