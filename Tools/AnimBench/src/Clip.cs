// #352 AnimBench: a clip = a little staged scene (dolls with a timeline, objects) to simulate frame by frame.
// The JSON schema is in Tools/AnimBench/README.md; T2 AnimLab (the Editor) reads the same files, so keep it engine-neutral.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using AquariumCiv.Life;
using AquariumCiv.View;
using UnityEngine;
using PropSlot = AquariumCiv.View.PropSlot;

namespace AnimBench
{
    public sealed class Clip
    {
        public string Name = "clip";
        public string Notes = "";
        public float Duration = 6f, Fps = 30f, Warmup = 1f, Clock;
        /// <summary>Real seconds per view hour for "hours" durations (the morning: 80 s for 5 h, LifeClock).</summary>
        public float SecondsPerViewHour = 16f;
        public CameraSpec Camera = new CameraSpec();
        public SheetSpec Sheet = new SheetSpec();
        public readonly List<DollSpec> Dolls = new List<DollSpec>();
        public readonly List<ObjectSpec> Objects = new List<ObjectSpec>();
        /// <summary>#935: the doors and roofs of the place (CampScene.roofs): a doll under one is fitted to it where it stands (Headroom.FitAt).</summary>
        public readonly List<AquariumCiv.View.CampRoof> Roofs = new List<AquariumCiv.View.CampRoof>();
        public ExpectSpec Expect = new ExpectSpec();
        /// <summary>Principles this clip is known to fail today (research 17 §4): the tests report them as gaps, not failures.</summary>
        public readonly HashSet<string> KnownGaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string SourcePath;
        /// <summary>#358: a kids' play group (src/Play.cs).</summary>
        public PlaySpec Play;
        /// <summary>#363: a pair moment (src/Pair.cs).</summary>
        public PairSpec Pair;
        /// <summary>2026-11-06: a toddler following its real carer (Toddle.cs).</summary>
        public ToddleSpec Toddle;
        /// <summary>#365: the meal and the fire (src/Meal.cs).</summary>
        public MealSpec Meal;
        /// <summary>#370: the staged moment the dolls were built from (null for a hand-made clip).</summary>
        public AquariumCiv.Life.MomentStagePlan Moment;
        /// <summary>#897: hand-to-hand passes a block made (each checked by the arcs principle, as a play group's throws are).</summary>
        public readonly List<ArcEvent> ArcEvents = new List<ArcEvent>();
        /// <summary>#897: a roofScene clip's plan (the game's own HouseUpgradeScenes output), for the clip tests.</summary>
        public AquariumCiv.View.RoofPlan Roof;

        public int FrameCount => Math.Max(1, (int)Math.Round(Duration * Fps) + 1);
        public float Dt => 1f / Fps;

        public DollSpec Doll(string id) => Dolls.Find(d => d.Id == id);
        public ObjectSpec Object(string id) => Objects.Find(o => o.Id == id);

        // ------------------------------------------------------------------ loading

        static readonly JsonDocumentOptions DocOptions = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

        /// <summary>#935: a roof: {"mid": [x, z], "out": [x, z], "half", "inside", "depth", "lead", "roomWall", "roomEdge", "floor"}.</summary>
        static AquariumCiv.View.CampRoof ParseRoof(JsonObject o)
        {
            UnityEngine.Vector2 V2(string k) => o[k] is JsonArray a && a.Count >= 2 ? new UnityEngine.Vector2((float)a[0].GetValue<double>(), (float)a[1].GetValue<double>()) : UnityEngine.Vector2.zero;
            var outward = V2("out");
            return new AquariumCiv.View.CampRoof
            {
                mid = V2("mid"), outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : UnityEngine.Vector2.down,
                half = Num(o, "half", 0.05f), inside = Num(o, "inside", 0f), depth = Num(o, "depth", 0f), lead = Num(o, "lead", 0f),
                roomWall = Num(o, "roomWall", 0f), roomEdge = Num(o, "roomEdge", Num(o, "roomWall", 0f)), floor = Num(o, "floor", 0f),
            };
        }

        public static Clip Load(string path)
        {
            var c = Parse(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
            c.SourcePath = Path.GetFullPath(path);
            return c;
        }

        public static Clip Parse(string json, string fallbackName = "clip")
        {
            var root = JsonNode.Parse(json, null, DocOptions) as JsonObject ?? throw new ClipException("the clip must be a JSON object");
            var c = new Clip { Name = Str(root, "name") ?? fallbackName };
            c.Notes = Str(root, "notes") ?? "";
            c.Duration = Num(root, "duration", 6f);
            c.Fps = Num(root, "fps", 30f);
            c.Warmup = Num(root, "warmup", 1f);
            c.Clock = Num(root, "clock", 0f);
            c.SecondsPerViewHour = Num(root, "secondsPerViewHour", 16f);
            if (c.Duration <= 0f || c.Fps <= 0f) throw new ClipException("duration and fps must be > 0");
            if (root["camera"] is JsonObject cam) c.Camera = CameraSpec.Parse(cam);
            else if (root["camera"] is JsonValue cv) c.Camera.View = cv.GetValue<string>();
            if (root["sheet"] is JsonObject sh) c.Sheet = SheetSpec.Parse(sh, c);
            if (root["expect"] is JsonObject ex) c.Expect = ExpectSpec.Parse(ex);
            if (root["knownGaps"] is JsonArray gaps) foreach (var g in gaps) c.KnownGaps.Add(g.GetValue<string>());
            if (root["objects"] is JsonArray objs) foreach (var o in objs) c.Objects.Add(ObjectSpec.Parse((JsonObject)o, c));
            if (root["roofs"] is JsonArray roofs) foreach (var r in roofs) c.Roofs.Add(ParseRoof((JsonObject)r)); // #935
            if (root["dolls"] is JsonArray dolls)
            {
                int i = 0;
                foreach (var d in dolls) c.Dolls.Add(DollSpec.Parse((JsonObject)d, c, i++));
            }
            if (root["play"] is JsonObject pl) c.Play = PlaySpec.Parse(pl); // #358
            if (root["pair"] is JsonObject pr) c.Pair = PairSpec.Parse(pr); // #363
            if (root["toddle"] is JsonObject td) c.Toddle = ToddleSpec.Parse(td); // 2026-11-06
            if (root["meal"] is JsonObject ml) c.Meal = MealSpec.Parse(ml); // #365
            if (root["moment"] is JsonObject mo) c.Moment = MomentClip.Expand(c, mo, root["duration"] == null); // #370: the dolls from the game's staged-moment plan
            if (root["duckScene"] is JsonObject dk) DuckClip.Expand(c, dk, root["duration"] == null); // #428: the dolls and the ducks from the game's B15 timelines
            if (root["roofScene"] is JsonObject rf) RoofClip.Expand(c, rf, root["duration"] == null); // #897: the house upgrade beats from the game's B85 builders
            if (root["soupScene"] is JsonObject so) SoupClip.Expand(c, so, root["duration"] == null); // #1101: the pot over the fire from the game's B98 builders
            if (root["millScene"] is JsonObject mk) MillClip.Expand(c, mk, root["duration"] == null); // #930: the dolls and the mill from the game's B89 builders
            if (c.Dolls.Count == 0 && c.Objects.Count == 0) throw new ClipException("a clip needs at least one doll or object");
            var ids = new HashSet<string>();
            foreach (var d in c.Dolls) if (!ids.Add(d.Id)) throw new ClipException($"duplicate id '{d.Id}'");
            foreach (var o in c.Objects) if (!ids.Add(o.Id)) throw new ClipException($"duplicate id '{o.Id}'");
            return c;
        }

        // ------------------------------------------------------------------ JSON helpers

        internal static string Str(JsonObject o, string key) => o[key] is JsonValue v ? v.ToString() : null;
        internal static float Num(JsonObject o, string key, float def)
        {
            if (o[key] is not JsonValue v) return def;
            try { return (float)v.GetValue<double>(); }
            catch (Exception) { throw new ClipException($"'{key}' must be a number, got {v.ToJsonString()}"); }
        }
        internal static float? NumOpt(JsonObject o, string key) => o[key] is JsonValue ? Num(o, key, 0f) : (float?)null;
        internal static bool Bool(JsonObject o, string key, bool def) => o[key] is JsonValue v ? v.GetValue<bool>() : def;
        internal static int Int(JsonObject o, string key, int def) => o[key] is JsonValue ? (int)Math.Round(Num(o, key, def)) : def;

        internal static Vector2 XZ(JsonNode n, string what)
        {
            if (n is JsonArray a && a.Count >= 2) return new Vector2((float)a[0].GetValue<double>(), (float)a[a.Count == 3 ? 2 : 1].GetValue<double>());
            throw new ClipException($"{what} must be [x, z] (or [x, y, z])");
        }

        internal static Vector3 XYZ(JsonNode n, string what)
        {
            if (n is JsonArray a && a.Count == 3) return new Vector3((float)a[0].GetValue<double>(), (float)a[1].GetValue<double>(), (float)a[2].GetValue<double>());
            if (n is JsonArray b && b.Count == 2) return new Vector3((float)b[0].GetValue<double>(), 0f, (float)b[1].GetValue<double>());
            throw new ClipException($"{what} must be [x, y, z] or [x, z]");
        }

        internal static T Enum<T>(string s, string what) where T : struct
        {
            if (System.Enum.TryParse<T>(s, true, out var v) && System.Enum.IsDefined(typeof(T), v)) return v;
            throw new ClipException($"{what}: '{s}' is not a {typeof(T).Name} (one of: {string.Join(", ", System.Enum.GetNames(typeof(T)))})");
        }

        internal static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public sealed class ClipException : Exception { public ClipException(string m) : base(m) { } }

    public sealed class CameraSpec
    {
        /// <summary>default (BoxCamera's yaw 28, pitch 34), side (level, from the side), close (default angles, tight on the dolls).</summary>
        public string View = "default";
        /// <summary>Optional: the world point the frame centres on, and the world width it shows (else fitted to the whole clip).</summary>
        public Vector2? Focus;
        public float Span;
        public float Yaw = 28f, Pitch = 34f;

        public static CameraSpec Parse(JsonObject o)
        {
            var c = new CameraSpec { View = Clip.Str(o, "view") ?? "default" };
            if (o["focus"] != null) c.Focus = Clip.XZ(o["focus"], "camera.focus");
            c.Span = Clip.Num(o, "span", 0f);
            c.Yaw = Clip.Num(o, "yaw", 28f);
            c.Pitch = Clip.Num(o, "pitch", 34f);
            return c;
        }
    }

    public sealed class SheetSpec
    {
        public float From, To = -1f;
        public int Frames = 24, Columns = 6;

        public static SheetSpec Parse(JsonObject o, Clip c) => new SheetSpec
        {
            From = Clip.Num(o, "from", 0f), To = Clip.Num(o, "to", -1f), Frames = Clip.Int(o, "frames", 24), Columns = Clip.Int(o, "columns", 6),
        };
    }

    /// <summary>What a clip promises to show (research 17 §4), for the principle checks.</summary>
    public sealed class ExpectSpec
    {
        /// <summary>A thrown or flying thing: object <see cref="Object"/> (kind ball, spear, berry, fish) leaves <see cref="By"/>'s hand and lands on <see cref="Target"/>.</summary>
        public sealed class Arc { public string Kind, By, Target; }
        public readonly List<Arc> Arcs = new List<Arc>();
        /// <summary>Neighbours for "no 3+ neighbours in the same move": dolls closer than this (box units).</summary>
        public float NeighbourRadius = 0.6f;
        /// <summary>How soon the target must answer a hit (seconds).</summary>
        public float ReactSeconds = 0.2f;
        /// <summary>#358: how close a hit's hand must be to its target's surface (default one doll-width). The rabbit chase's contact
        /// is the kid coming inside the rabbits' alert radius (0.55 u), not a touch.</summary>
        public float? HitReach;
        /// <summary>#364: how far from the thrower's hand or tool tip an arc may start (default one doll-width). The fisher's fish leaves the
        /// water at the line's end, a line's length from the rod's tip.</summary>
        public float? ArcReach;

        public static ExpectSpec Parse(JsonObject o)
        {
            var e = new ExpectSpec
            {
                ArcReach = Clip.NumOpt(o, "arcReach"),
                NeighbourRadius = Clip.Num(o, "neighbourRadius", 0.6f),
                ReactSeconds = Clip.Num(o, "reactSeconds", 0.2f),
                HitReach = Clip.NumOpt(o, "hitReach"),
            };
            if (o["arcs"] is JsonArray arcs)
                foreach (JsonObject a in arcs)
                    e.Arcs.Add(new Arc { Kind = Clip.Str(a, "kind"), By = Clip.Str(a, "by"), Target = Clip.Str(a, "target") });
            return e;
        }
    }

    public enum FaceKind { None, Point, Angle, Ref }

    public struct FaceSpec
    {
        public FaceKind Kind;
        public Vector2 Point;
        public float Angle;
        public string Ref;

        public static FaceSpec Parse(JsonNode n, string what)
        {
            if (n == null) return default;
            if (n is JsonArray) return new FaceSpec { Kind = FaceKind.Point, Point = Clip.XZ(n, what) };
            var v = (JsonValue)n;
            if (v.TryGetValue<double>(out var deg)) return new FaceSpec { Kind = FaceKind.Angle, Angle = (float)deg };
            return new FaceSpec { Kind = FaceKind.Ref, Ref = v.GetValue<string>() };
        }
    }

    /// <summary>One stretch of a doll's life: an activity (or a raw style) at a place or along a walk, from <see cref="T0"/> to <see cref="T1"/> (clip seconds).</summary>
    public sealed class Segment
    {
        public float T0, T1;
        /// <summary>Batch 2: the whole activity this segment is a slice of (a staged step cut into 0.1 s samples), as PeopleView's a.start/a.end:
        /// the loop's clock and progress run over it, not over the slice (the feast's eaters flicked to the end pose every 0.1 s).</summary>
        public float? ActT0, ActT1;
        public ActivityKind? Activity;
        public DollStyle Style = DollStyle.Stand;
        public HuntPhase Hunt;
        /// <summary>#1092: the Strike is the poke (HuntBeats.PokePose): the spear stays in the hand.</summary>
        public bool Poke;
        public Vector2 From, To;
        public FaceSpec Face;
        public PropKind Prop;
        /// <summary>#365: the eater holds the meal's bowl once it is served (PeopleView gives every served eater one).</summary>
        public bool Bowl;
        public PropSlot Slot = PropSlot.Hand;
        public float Pace = 1f;
        /// <summary>#429: the fish's bite rate for a Fish segment (FishBites; 1 = a full pond, 0 = at the floor).</summary>
        public float Rate = 1f;
        public int? Step;
        public int Steps;
        public int Count;
        /// <summary>#700: stands as the <see cref="AquariumCiv.Life.RackMovePlan"/> of this "rackmove" object says for <see cref="Role"/> (Lifter or Carrier).</summary>
        public string AtRack, Role;
        /// <summary>#705: stands at this "line" object (a washing line) on the cloth the beat is at, as PeopleView.LaundryStand does.</summary>
        public string AtLine;
        public float StepSeconds;
        public bool CopiesPartner, Hidden, EndBeat;
        /// <summary>#360: the bucket is drawn from muddy water (the full bucket is the brown one).</summary>
        public bool Muddy;
        /// <summary>#360: the place in the queue at the bank (PersonActivity.slot): sets the draw's start delay.</summary>
        public int Queue;
        /// <summary>#362: a Stalk segment's two freezes (seconds; the rabbit sits up and the hunter stops), as the hunt plan has them.</summary>
        public float FreezeA, FreezeB;
        public string Partner, Target, Label;
        /// <summary>#370: this stretch is step <see cref="StepIndex"/> of a staged moment (MomentBeats lays its beat on the pose).</summary>
        public AquariumCiv.Life.MomentStagePlan Plan;
        public AquariumCiv.Life.MomentMember Member;
        public int StepIndex = -1;
        /// <summary>#789: a camp scene's pose laid over the move, by name (<c>"pose"</c>: LastEveningScenes.PoseOf), on the segment's own clock.</summary>
        public CampPoseFn Pose;
        public string PoseName;
        /// <summary>B90 fix (CampPart.fit): drawn no taller than this (box units, feet to hat), 0: its own size.</summary>
        public float Fit;
        /// <summary>B90 / #935: <see cref="Fit"/> is a keeper's inside a shop's opening (no PegDoll.MinFitSize floor).</summary>
        public bool FitDeep;
        /// <summary>#917: a camp part's glide (CampPart.glide): from -> to over the first <see cref="Glide"/> seconds at a steady pace, then
        /// still; never walking legs, the face kept (PeopleView: the side step between the weir's stakes, knee-deep). 0: a plain move.</summary>
        public float Glide;

        public float Length => Math.Max(1e-4f, T1 - T0);
        public bool Moves => (To - From).sqrMagnitude > 1e-10f;
        /// <summary>B86 (CampPart.step): a beat's own little move: no walking legs, no turn to the way it goes (faces <see cref="Face"/>).</summary>
        public bool BeatStep;
    }

    public sealed class DollSpec
    {
        public string Id, Role;
        public bool Kid, Camp = true;
        public int Seed;
        /// <summary>The doll's own pose-clock offset (PeopleView: Hash01(key, 5) * 37 seconds), unless the clip sets it.</summary>
        public float Phase;
        public readonly List<Segment> Segments = new List<Segment>();

        public float Scale => Kid ? 0.68f : 1f;

        public Segment At(float t)
        {
            for (int i = Segments.Count - 1; i >= 0; i--) if (t >= Segments[i].T0) return Segments[i];
            return Segments[0];
        }

        public int IndexAt(float t)
        {
            for (int i = Segments.Count - 1; i >= 0; i--) if (t >= Segments[i].T0) return i;
            return 0;
        }

        public static DollSpec Parse(JsonObject o, Clip clip, int index)
        {
            var d = new DollSpec
            {
                Id = Clip.Str(o, "id") ?? $"doll{index}",
                Kid = Clip.Bool(o, "kid", false),
                Camp = Clip.Bool(o, "camp", true),
                Role = Clip.Str(o, "role") ?? "",
            };
            d.Seed = Clip.Int(o, "seed", StableHash(d.Id));
            d.Phase = Clip.NumOpt(o, "phase") ?? Bench.Hash01(d.Seed, 5) * 37f;
            string where = $"doll '{d.Id}'";

            // A ring slot as PeopleView.SlotSpot places it at the fire / green / market: angle h + slot * 2pi / max(count, 8), facing the middle.
            Vector2? ringPos = null; Vector2? ringCentre = null;
            if (o["ring"] is JsonObject ring)
            {
                var centre = Clip.XZ(ring["center"] ?? ring["centre"], where + " ring.center");
                float r = Clip.Num(ring, "r", 0.3f);
                int slot = Clip.Int(ring, "slot", 0), count = Clip.Int(ring, "count", 1);
                float h = Clip.Num(ring, "h", 0f) * Mathf.Deg2Rad;
                r += Math.Max(0, count - 8) * 0.015f;
                float ang = h + slot * Mathf.PI * 2f / Math.Max(count, 8);
                ringPos = centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                ringCentre = centre;
            }

            var defaults = new JsonObject();
            foreach (var kv in o) if (kv.Key != "timeline" && kv.Key != "ring") defaults[kv.Key] = kv.Value?.DeepClone();
            if (ringPos.HasValue)
            {
                if (defaults["pos"] == null) defaults["pos"] = new JsonArray((double)ringPos.Value.x, (double)ringPos.Value.y);
                if (defaults["face"] == null && defaults["facing"] == null) defaults["face"] = new JsonArray((double)ringCentre.Value.x, (double)ringCentre.Value.y);
            }

            var list = o["timeline"] as JsonArray;
            if (list == null || list.Count == 0) list = new JsonArray(new JsonObject());
            float t = 0f;
            Vector2 at = defaults["pos"] != null ? Clip.XZ(defaults["pos"], where + " pos") : Vector2.zero;
            for (int i = 0; i < list.Count; i++)
            {
                var so = (JsonObject)list[i];
                string sw = $"{where} timeline[{i}]";
                JsonNode Get(string key) => so[key] ?? defaults[key];
                var seg = new Segment();
                seg.T0 = so["t"] != null ? Clip.Num(so, "t", t) : t;
                float? dur = Clip.NumOpt(so, "dur");
                float? hours = Clip.NumOpt(so, "hours");
                float? until = Clip.NumOpt(so, "until");
                seg.T1 = until ?? (dur.HasValue ? seg.T0 + dur.Value : hours.HasValue ? seg.T0 + hours.Value * clip.SecondsPerViewHour
                    : i + 1 < list.Count && list[i + 1]["t"] != null ? Clip.Num((JsonObject)list[i + 1], "t", 0f) : clip.Duration + 1e3f);
                if (seg.T1 < seg.T0) throw new ClipException($"{sw}: ends before it starts");

                string act = Get("activity")?.ToString();
                string style = Get("style")?.ToString();
                if (act != null)
                {
                    seg.Activity = Clip.Enum<ActivityKind>(act, sw + " activity");
                    seg.Style = DollMotion.StyleOf(seg.Activity.Value);
                    seg.Steps = ActivityInfo.LoopSteps(seg.Activity.Value);
                }
                if (style != null) seg.Style = Clip.Enum<DollStyle>(style, sw + " style");
                if (so["steps"] != null) seg.Steps = Clip.Int(so, "steps", 0);
                if (Get("poke") != null) seg.Poke = Get("poke").ToString() is "true" or "True"; // #1092: the Strike is a jab, the spear stays in the hand
                if (Get("hunt") != null) seg.Hunt = Clip.Enum<HuntPhase>(Get("hunt").ToString(), sw + " hunt");
                if (so["freezeA"] != null) seg.FreezeA = Clip.Num(so, "freezeA", 0f);
                if (so["freezeB"] != null) seg.FreezeB = Clip.Num(so, "freezeB", 0f);
                seg.From = so["from"] != null ? Clip.XZ(so["from"], sw + " from") : so["pos"] != null ? Clip.XZ(so["pos"], sw + " pos") : at;
                seg.To = so["to"] != null ? Clip.XZ(so["to"], sw + " to") : seg.From;
                at = seg.To;
                if (Get("face") != null) seg.Face = FaceSpec.Parse(Get("face"), sw + " face");
                else if (Get("facing") != null) seg.Face = FaceSpec.Parse(Get("facing"), sw + " facing");
                if (Get("prop") != null) seg.Prop = Clip.Enum<PropKind>(Get("prop").ToString(), sw + " prop");
                if (Get("bowl") != null) seg.Bowl = bool.Parse(Get("bowl").ToString().ToLowerInvariant()); // #365
                if (Get("slot") != null) seg.Slot = Clip.Enum<PropSlot>(Get("slot").ToString(), sw + " slot");
                seg.Pace = Get("pace") is JsonValue pv ? (float)pv.GetValue<double>() : 1f;
                seg.Rate = Get("rate") is JsonValue rv ? (float)rv.GetValue<double>() : 1f; // #429
                if (so["step"] != null) seg.Step = Clip.Int(so, "step", 0);
                if (so["beatStep"] is JsonNode bs) seg.BeatStep = bs.GetValue<bool>();
                seg.Count = Get("count") is JsonValue cv ? (int)cv.GetValue<double>() : 0;
                seg.AtRack = Get("atRack")?.ToString(); seg.Role = Get("role")?.ToString();
                seg.AtLine = Get("atLine") is JsonValue al ? al.GetValue<string>() : null;
                seg.StepSeconds = Get("stepSeconds") is JsonValue ss ? (float)ss.GetValue<double>() : 0.25f * clip.SecondsPerViewHour; // LifePlanner.StepHours
                seg.CopiesPartner = Get("copiesPartner") is JsonValue cp && cp.GetValue<bool>();
                seg.Hidden = Get("hidden") is JsonValue hv && hv.GetValue<bool>();
                seg.Fit = so["fit"] is JsonValue fv ? (float)fv.GetValue<double>() : 0f; // B90 fix
                seg.FitDeep = so["fitDeep"] is JsonValue fd && fd.GetValue<bool>(); // B90: a keeper inside a shop's opening (no #935 floor)
                seg.EndBeat = so["endBeat"] is JsonValue eb && eb.GetValue<bool>();
                seg.Queue = Clip.Int(so, "queue", 0);
                seg.Muddy = Get("water")?.ToString() == "muddy";
                seg.Partner = Get("partner")?.ToString();
                seg.Target = Get("target")?.ToString();
                seg.Label = Clip.Str(so, "label");
                seg.Glide = Clip.Num(so, "glide", 0f); // #917
                if (Get("pose") is JsonValue pn) // #789
                {
                    seg.PoseName = pn.GetValue<string>();
                    seg.Pose = (seg.PoseName.StartsWith("BerryRabbit.") ? BerryRabbitScenes.PoseOf(seg.PoseName.Substring(12)) : null) /* #430: Scoop, SetDown and Nod are also #431's and #862's names */ ?? LastEveningScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.MarketScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.ChurchScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.PenScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.WeirScenes.PoseOf(seg.PoseName) ?? HowlBeats.PoseOf(seg.PoseName) ?? WolfScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.PenWolfScenes.PoseOf(seg.PoseName) ?? BerryRabbitScenes.PoseOf(seg.PoseName) /* #430 */ ?? AquariumCiv.View.VillageScenes.PoseOf(seg.PoseName) /* hammer grip: WallTap, PostTap, PenMendTap */ ?? AquariumCiv.View.HousePieceScenes.PoseOf(seg.PoseName) /* B86 the house pieces */ ?? AquariumCiv.View.MarketPartScenes.PoseOf(seg.PoseName) /* B87 the market's parts */ ?? AquariumCiv.View.ShopCounterScenes.PoseOf(seg.PoseName) /* B90 the shop counter */ ?? AquariumCiv.View.ChurchBellScenes.PoseOf(seg.PoseName) /* #926 B88.c the bell rope */ ?? AquariumCiv.View.SmokehouseScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.TanneryScenes.PoseOf(seg.PoseName) ?? AquariumCiv.View.RackGoScenes.PoseOf(seg.PoseName) /* #878 B91 */ ?? AquariumCiv.View.SupperTableScenes.PoseOf(seg.PoseName) /* B93 (#986): View/Beats/SupperTableScenes.cs */ ?? AquariumCiv.View.GoatScenes.PoseOf(seg.PoseName) /* B95 (#1034): the goat pen */ ?? throw new ClipException($"{sw} pose: '{seg.PoseName}' is not a known camp pose"); // #862: the market's too; #861 the church's; #431 the pen's and the fish pond's; #432 the weir's; #441/#442 the wolves'; #446 the pen's tracks; #430 the berries' and rabbits'
                }
                d.Segments.Add(seg);
                t = seg.T1;
            }
            return d;
        }

        /// <summary>A stable small hash of an id (FNV-1a), so a doll without a seed keeps the same look and phase.</summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char ch in s) { h ^= ch; h *= 16777619u; }
                return (int)(h & 0x7FFFFFFF) % 100000 + 1;
            }
        }
    }

    public sealed class ArcSpec
    {
        /// <summary>Where it leaves from: "dollId.hand", "dollId.tip" (the hand tool's tip), an object id, or a point [x, y, z].</summary>
        public string From, To;
        public Vector3? FromPoint, ToPoint;
        /// <summary>#364: who throws it when it leaves from a point (the fisher's fish leaves the water at the line's end); else the doll in <see cref="From"/>.</summary>
        public string By;
        public string Thrower => By ?? (From ?? "").Split('.')[0];
        public float T0, T1, Height = 0.15f;
        /// <summary>Before the throw it rides on its "from" anchor (true) or is not there yet (false).</summary>
        public bool HeldBefore = true;
        /// <summary>#362: from this clip time the object is gone (a spear pulled out of the ground, a berry eaten).</summary>
        public float HideAt = float.MaxValue;
        /// <summary>#429: not drawn before this (a fish that comes up on the spear at the strike's contact).</summary>
        public float ShowAt = float.MinValue;
        /// <summary>#429: shown from <see cref="ShowAt"/> riding its anchor (a fish on the spear): not a throw, the arcs principle skips it.</summary>
        public bool Rides => ShowAt > float.MinValue;
    }

    /// <summary>B86: one step of a carried thing's path (a mug, the ale bush, a log): from <see cref="T"/> it is at <see cref="At"/> ("dollId.hand",
    /// "dollId.handL", "dollId.hands" between both hands, "dollId.front" rolled on the ground before them, "dollId.back", "a.hand|b.handL" between
    /// two people, or "gone") or at the point <see cref="Point"/>; it gets there over <see cref="Move"/> s along an arc <see cref="Arc"/> high,
    /// turning to <see cref="Tilt"/> deg from upright (a barrel: 0 standing, 90 lying).</summary>
    public sealed class CarryStep
    {
        public float T, Move, Arc, Tilt;
        public string At;
        public Vector3? Point;
    }

    public sealed class ObjectSpec
    {
        /// <summary>B86: a carried thing's path (null: not one).</summary>
        public List<CarryStep> Carry;
        public string Id, Kind;
        public Vector3 Pos;
        /// <summary>#432: drawn only from <see cref="ShowAt"/> until <see cref="HideAt"/> (clip seconds; any kind).</summary>
        public float ShowAt = float.MinValue, HideAt = float.MaxValue;
        public float Radius, Yaw;
        public Vector2 Size;
        public readonly Dictionary<string, float> State = new Dictionary<string, float>();
        /// <summary>Rabbit: the stalked one minds nobody until <see cref="HuntedUntil"/> (RabbitView: the hunt's resolve hour), only sits up when the hunter is within 0.8.</summary>
        public string HuntedBy;
        public float HuntedUntil;
        /// <summary>#362 rabbit: windows (clip seconds) in which the hunted rabbit sits up (the plan's stalk freezes).</summary>
        public readonly List<Vector2> SitUp = new List<Vector2>();
        /// <summary>#362 rabbit: at <see cref="StartleAt"/> it freezes (flinch, ears up, 0.45 s) and bolts to <see cref="StartleTo"/>, away from <see cref="StartleFrom"/>
        /// (RabbitView's Scare.Hold, as the knock and the hunt use it). Negative = never.</summary>
        public float StartleAt = -1f;
        public Vector2 StartleFrom, StartleTo;
        /// <summary>#362 rabbit: hit by the spear at this time: jumps 0.05 u and falls on its side (0.25 s). Negative = never.</summary>
        public float FallAt = -1f;
        /// <summary>Look-fix: the fallen rabbit is lifted into the hunter's hand at this time and leaves the ground (RabbitView hides it at the
        /// plan's takeHour, when PeopleView.HuntProp puts the prop in the hand). Negative = never.</summary>
        public float TakenAt = -1f;
        /// <summary>Rabbit: false = never scared (a prop rabbit).</summary>
        public bool Scared = true;
        public ArcSpec Arc;
        /// <summary>Bush: who picks it (a berry drops every <see cref="DropEvery"/> s while they work it, BushView).</summary>
        public string PickedBy;
        public float DropEvery = 5f;
        /// <summary>#370: a "bundle" (the newborn) rides between this doll's hands.</summary>
        public string Follows;
        /// <summary>#430 (B17.b): a "songbird" flies <see cref="BerryRabbitScenes.BirdAt"/> from its perch at <see cref="Pos"/>, its clock zero at this clip time.</summary>
        public float BirdT0;
        /// <summary>#428: a "duck" or "duckling" posed by the game's B15 timeline (DuckClip).</summary>
        public Func<float, AquariumCiv.View.DuckFrame> Duck;
        /// <summary>#897: state set per frame from a game plan (the house's strips and panels, the ladder's raise, the pile's count); false hides it.</summary>
        public Func<float, Dictionary<string, float>, bool> Drive;
        /// <summary>#897: where a carried bundle is, leg by leg (on the pile, in hands, passed, laid).</summary>
        public List<CarryLeg> Legs;
        /// <summary>#897: colours by palette name for render.py (the old and new roof, the walls, the items).</summary>
        public readonly Dictionary<string, string> Look = new Dictionary<string, string>();
        /// <summary>#930: a "mill" posed by the game's B89 plan (MillClip): its body's yaw, the sails' spin, the cloths.</summary>
        public Func<float, MillFrame> Mill;
        /// <summary>#1101: a "soup" (the pot, its poles, the ladle) posed by the game's B98 plan (SoupClip); it asks for a doll's hands by id.</summary>
        public Action<float, Func<string, Vector3>, Dictionary<string, float>> Soup;

        static float DefaultRadius(string kind) => kind switch
        {
            "rabbit" => 0.04f, "bush" => 0.13f, "tree" => 0.12f, "fire" => 0.1f, "ball" => 0.025f, "basket" => 0.04f,
            "spear" => 0.02f, "berry" => 0.012f, "fish" => 0.025f, "tent" => 0.18f, "stash" => 0.1f, "pot" => 0.06f, _ => 0.05f,
        };

        public static ObjectSpec Parse(JsonObject o, Clip clip)
        {
            var s = new ObjectSpec { Kind = (Clip.Str(o, "kind") ?? "thing").ToLowerInvariant() };
            s.Id = Clip.Str(o, "id") ?? s.Kind + clip.Objects.Count;
            string w = $"object '{s.Id}'";
            s.Pos = o["pos"] != null ? Clip.XYZ(o["pos"], w + " pos") : Vector3.zero;
            s.Radius = Clip.Num(o, "radius", DefaultRadius(s.Kind));
            s.Yaw = Clip.Num(o, "yaw", 0f);
            if (o["size"] != null) s.Size = Clip.XZ(o["size"], w + " size");
            if (o["state"] is JsonObject st) foreach (var kv in st) s.State[kv.Key] = (float)kv.Value.GetValue<double>();
            if (o["berries"] != null) s.State["berries"] = Clip.Num(o, "berries", 0f);
            if (o["hunted"] is JsonObject h) { s.HuntedBy = Clip.Str(h, "by"); s.HuntedUntil = Clip.Num(h, "until", 0f); }
            if (o["sitUp"] is JsonArray su) foreach (var w2 in su) s.SitUp.Add(Clip.XZ(w2, w + " sitUp"));
            if (o["startle"] is JsonObject sl) { s.StartleAt = Clip.Num(sl, "at", 0f); s.StartleFrom = Clip.XZ(sl["from"], w + " startle.from"); s.StartleTo = Clip.XZ(sl["to"], w + " startle.to"); }
            s.FallAt = Clip.Num(o, "fallAt", -1f);
            s.TakenAt = Clip.Num(o, "takenAt", -1f);
            s.Scared = Clip.Bool(o, "scared", true);
            s.PickedBy = Clip.Str(o, "pickedBy");
            s.Follows = Clip.Str(o, "follows");
            s.ShowAt = Clip.Num(o, "showAt", float.MinValue); // #432
            s.HideAt = Clip.Num(o, "hideAt", float.MaxValue);
            s.BirdT0 = Clip.Num(o, "birdT0", 0f); // #430
            s.DropEvery = Clip.Num(o, "dropEvery", 5f);
            if (o["carry"] is JsonArray ca)
            {
                s.Carry = new List<CarryStep>();
                foreach (var n in ca)
                {
                    if (n is not JsonObject c) throw new ClipException($"{w} carry: each step is an object");
                    var step = new CarryStep { T = Clip.Num(c, "t", 0f), Move = Clip.Num(c, "move", 0f), Arc = Clip.Num(c, "arc", 0f), Tilt = Clip.Num(c, "tilt", 0f) };
                    if (c["at"] is JsonArray) step.Point = Clip.XYZ(c["at"], w + " carry.at"); else step.At = Clip.Str(c, "at") ?? throw new ClipException($"{w} carry: a step needs \"at\"");
                    s.Carry.Add(step);
                }
                s.Carry.Sort((x, y) => x.T.CompareTo(y.T));
            }
            if (o["arc"] is JsonObject a)
            {
                var arc = new ArcSpec { T0 = Clip.Num(a, "t0", 0f), T1 = Clip.Num(a, "t1", 1f), Height = Clip.Num(a, "height", 0.15f), HeldBefore = Clip.Bool(a, "heldBefore", true), HideAt = Clip.Num(a, "hideAt", float.MaxValue), ShowAt = Clip.Num(a, "showAt", float.MinValue), By = Clip.Str(a, "by") };
                if (a["from"] is JsonArray) arc.FromPoint = Clip.XYZ(a["from"], w + " arc.from"); else arc.From = Clip.Str(a, "from");
                if (a["to"] is JsonArray) arc.ToPoint = Clip.XYZ(a["to"], w + " arc.to"); else arc.To = Clip.Str(a, "to");
                if (arc.T1 <= arc.T0) throw new ClipException($"{w} arc: t1 must be after t0");
                s.Arc = arc;
            }
            return s;
        }
    }
}
