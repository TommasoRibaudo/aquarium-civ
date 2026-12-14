// #722 (B78.a-c, B80.a-h): the story events in a lived-in camp box, for sign-off. StoryEventShots (Explicit): each test opens a fresh box at
// phone size (750x1334): the camp era, a fire, tents, 7 grown-ups and 4 kids, grass grown over the land, the Keeper's tree grown (a pond where a
// scene needs one). Then the SimDebugPanel "Stories (#722)" cheat the user presses on a phone (it sets the season, frees the cast, ends what
// plays), and the scene filmed: the camera follows the scene's people (CampLife.FocusNow, the AnimLab "camp" follow), close enough that a
// person is about 80 px tall, one frame every 0.5 s of the whole scene to Temp/agent/722/<event>/f###.png (for a GIF), then one "after" still
// of what stays. Each test asserts the scene started, its cast has the people the line names, and the caption said the line.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    // #779: the three scenes the people-inside-each-other check watches (B78b_TwoMarks, B80c_TinkererBucket, KeeperChildWed) run in CI with the
    // rest. #989: the #722 films (signed off) and the #784 cheat checks are gone; the lean checks are in StoryEventShots.Lean.cs.
    [Category("StoryEventShots")]
    public partial class StoryEventShots : PlayTestBase
    {
        const int W = 750, H = 1334;
        /// <summary>Seconds of game time between two frames, and the person's height on screen the camera eases to (px).</summary>
        const float FrameEvery = 0.5f, DollPx = 80f, MinPx = 60f, MaxPx = 100f, Pitch = 36f;
        /// <summary>The longest any scene is filmed (s): B78.c, the longest story scene, is ~45 s.</summary>
        const float MaxScene = 100f;

        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;
        static PeopleView Pv => PeopleView.Find();

        [TearDown]
        public void Restore()
        {
            CampLife.CheatFruit = false;
            CampLife.OnlyCheats = false;
            var pv = Pv;
            if (pv != null && pv.Planner != null) pv.Planner.ForcedWeather = null;
            var rig = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (rig != null) rig.minZoom = CameraReach.MinZoom;
        }

        // ================================================================== the box

        /// <summary>A lived-in camp: the camp era with its fire, tents and stock; grass misted over the land and grown (four seasons); grown-ups
        /// to <paramref name="grownUps"/> and <paramref name="kids"/> kids; the far wood; the Keeper's tree grown; a pond if
        /// <paramref name="pond"/>. No natural camp use starts (CampLife.OnlyCheats), the staged moments the skips left are ended, the view
        /// at <paramref name="hour"/>. The recipe of Fb5PassShots.Stage and CampCheats.StageCamp.</summary>
        IEnumerator LivedCamp(float hour, bool pond = false, int grownUps = 7, int kids = 4, int w = W, int h = H)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenSlice(w, h, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            var sim = Sim;
            Assert.IsNotNull(sim, "a living box");
            PeopleView.DebugSetHour(hour);
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) EcoDebug.MistBig(x, z);
            EcoDebug.SkipSeasons(1);
            EcoDebug.OpenCampGate();
            for (int i = 0; i < 12 && sim.State.era != Era.Camp; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
            for (int k = 0; k < 6; k++)
                foreach (var (x, z) in new[] { (-2.4f, 1.2f), (0f, 1.4f), (2.4f, -1f), (0.5f, -1.6f), (-0.5f, 0.2f), (2f, 1.5f) }) EcoDebug.MistBig(x, z);
            int adults = sim.State.notables.Count(n => n.alive && n.age >= SimCore.AdultAge);
            if (adults < grownUps) sim.DebugAddKids(grownUps - adults, 21f); // grown-ups who join a family (a fresh land has five)
            EcoDebug.SkipSeasons(4); // the grass grows in, the newcomers find work
            if (pond) Debug.Log("[722 shots] " + EcoDebug.WaterBreaksNow());
            sim.DebugGrowFarWood();
            if (!sim.WoodpileStands) Debug.Log("[722 shots] " + NewStartView.DebugFirstWildWoodNow()); // a lived camp has reached its first wild wood
            sim.MarkFirstWildWoodSeen();
            if (!sim.StockSetDown) sim.SetDownStock();
            sim.DebugFireStage(2);
            UnityEngine.Object.FindAnyObjectByType<BoxView>().Rebuild();
            Debug.Log("[722 shots] " + CampCheats.GrowTree());
            if (kids > 0) sim.DebugAddKids(kids, 7f);
            sim.State.food = Mathf.Max(sim.State.food, 4f * sim.State.notables.Count(n => n.alive)); // a lived camp eats (a hungry one says the new start's hunger line)
            CampLife.OnlyCheats = true; // a clip shows its one scene: no natural use starts over it
            // the skips leave staged moments (a wedding, a new chief, the newborns) holding people: end them until none comes for 2 s
            for (int calm = 0, f = 0; calm < 120 && f < 1500; f++) { calm = HeldMomentStage.DebugEndPlaying() == 0 ? calm + 1 : 0; yield return null; }
            if (pond) yield return WaitAtMost(() => FirstWaterView.Instance == null || !FirstWaterView.Instance.Playing, 60f);
            PeopleView.DebugSetHour(hour);
            yield return new WaitForSecondsRealtime(2f);
            int people = sim.State.notables.Count(n => n.alive);
            Debug.Log($"[722 shots] box: era {sim.State.era}, {LifeClock.SeasonOf(sim.State.month)}, people {people} (counted {sim.State.population}), food {sim.State.food:0}, bare {sim.EcoBareShare:0.00}, meadow {sim.EcoMeadowShare:0.00}, pond cells {sim.EcoPondCells}, tree stage {sim.EcoTree.stage}");
            Assert.GreaterOrEqual(people, 8, "a lived-in camp (8-12 people)");
            if (sim.State.population < people) { Debug.Log($"[722 shots] the count was {sim.State.population} (the season skips' crowd deaths): {people}"); sim.State.population = people; }
            Assert.IsNull(NewStartView.HungerLineFor(sim), "a lived camp isn't hungry");
            Assert.AreEqual(Era.Camp, sim.State.era);
        }

        // ================================================================== the camera and the frames

        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => UnityEngine.Object.FindAnyObjectByType<BoxView>();

        /// <summary>A standing person's height on screen at box spot <paramref name="at"/> (px), with the doll's own growth with the zoom.</summary>
        static float PersonPx(BoxCamera rig, BoxView box, Vector2 at)
        {
            var cam = Camera.main;
            float h = CampFrame.DollHeight * CameraReach.DollScale(rig.zoom, PeopleView.DollScaleAmount);
            float y = box.SurfaceHeight(at.x, at.y);
            var a = cam.WorldToScreenPoint(box.Root.TransformPoint(new Vector3(at.x, y, at.y)));
            var b = cam.WorldToScreenPoint(box.Root.TransformPoint(new Vector3(at.x, y + h, at.y)));
            return Mathf.Abs(b.y - a.y);
        }

        /// <summary>One frame of the framing: the camera's target eases to the middle of <paramref name="pts"/> (a snap on the first), and the
        /// zoom to the one that holds them all with a margin (inside the middle 80 % across, 70 % up and down), a person ~<see cref="DollPx"/>
        /// tall when they are close together, never under <see cref="MinPx"/> or over <see cref="MaxPx"/>. Returns the person's height now.</summary>
        static float Frame(IReadOnlyList<Vector2> pts, bool snap)
        {
            var rig = Rig; var box = Box; var cam = Camera.main;
            rig.CancelFlight();
            rig.minZoom = 0.03f;
            var c = Vector2.zero; foreach (var p in pts) c += p; c /= Mathf.Max(1, pts.Count);
            var w = box.Root.TransformPoint(new Vector3(c.x, box.SurfaceHeight(c.x, c.y) + 0.06f, c.y));
            rig.target = snap ? w : Vector3.Lerp(rig.target, w, 0.1f);
            rig.pitch = Pitch;
            rig.Apply();
            float px = PersonPx(rig, box, c);
            if (px <= 1f) return px;
            float h = CampFrame.DollHeight * CameraReach.DollScale(rig.zoom, PeopleView.DollScaleAmount);
            float ex = 0f, ey = 0f;
            foreach (var p in pts)
            {
                float y = box.SurfaceHeight(p.x, p.y);
                foreach (float up in new[] { 0f, h })
                {
                    var v = cam.WorldToViewportPoint(box.Root.TransformPoint(new Vector3(p.x, y + up, p.y)));
                    ex = Mathf.Max(ex, Mathf.Abs(v.x - 0.5f) * 2f); ey = Mathf.Max(ey, Mathf.Abs(v.y - 0.5f) * 2f);
                }
            }
            float z = rig.zoom;
            float fit = z * Mathf.Max(ex / 0.8f, ey / 0.7f), near = z * px / DollPx; // a zoom further out holds more, a person smaller
            float want = Mathf.Clamp(Mathf.Max(fit, near), z * px / MaxPx, z * px / MinPx);
            rig.zoom = Mathf.Clamp(snap ? want : Mathf.Lerp(z, want, 0.12f), 0.03f, rig.maxZoom);
            rig.Apply();
            return PersonPx(rig, box, c);
        }

        static float Aim(Vector2 at, bool snap) => Frame(new[] { at }, snap);

        /// <summary>Where the drawn ones of <paramref name="keys"/> stand now.</summary>
        static List<Vector2> Spots(IEnumerable<int> keys)
        {
            var r = new List<Vector2>();
            if (keys == null) return r;
            foreach (int k in keys.Distinct()) if (Where(k, out var p)) r.Add(p);
            return r;
        }

        /// <summary>A camp scene's cast to frame: its members a part holds now (the ones still in it), else all its members.</summary>
        static Func<IEnumerable<int>> CastOf(CampScene sc) => () =>
        {
            var pv = Pv;
            var on = sc.keys.Where(k => pv != null && pv.Camp.Cued(k)).ToList();
            return on.Count > 0 ? on : sc.keys;
        };

        /// <summary>A staged moment's cast: its plan's members, the named ones (the couple, the leader) first.</summary>
        static Func<IEnumerable<int>> CastOf(HeldMomentScene sc, params int[] named) => () =>
            named.Length > 0 ? named.Where(k => k >= 0) : sc.plan.members.Select(m => m.key);

        static string Dir(string ev) => $"722/{ev}";

        /// <summary>Clears the event's folder (a GIF from a stale run must not mix in).</summary>
        static void Fresh(string ev)
        {
            string d = Shots + Dir(ev);
            try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception e) { Debug.LogWarning("[722 shots] " + e.Message); }
        }

        /// <summary>Films while <paramref name="playing"/>: the camera frames <paramref name="cast"/> (their middle, all of them in the frame; the
        /// <paramref name="fallback"/> spot when none is drawn), a frame every <see cref="FrameEvery"/> s of game time (f000, f001, ...), at most
        /// <paramref name="max"/> s. The frames filmed.</summary>
        /// <summary>How far from a held scene's thing its staged spots still count for the still frame [est].</summary>
        const float HoldReach = 0.7f;

        /// <summary>
        /// #779: nobody stands inside anybody. Each frame, everyone drawn within <see cref="Near"/> of the cast who has stood still for a moment
        /// (under 0.03 u over the last 0.4 s) is checked against every other such person: the closest pair over the clip is
        /// <see cref="Closest"/> (it must be at least <see cref="Least"/>, a body width less what a pose leans).
        /// </summary>
        sealed class BodyWatch
        {
            public const float Near = 1.2f, Area = 0.4f, Fused = 0.05f, Least = BodySpots.BodyW - 0.02f;
            readonly Dictionary<int, List<(float t, Vector2 at)>> hist = new Dictionary<int, List<(float, Vector2)>>();
            /// <summary>People who may stand close on purpose (a couple at their vow's hug).</summary>
            public readonly HashSet<int> Together = new HashSet<int>();
            public float Slack = float.MaxValue, Closest = float.MaxValue, Bystanders = float.MaxValue; public string ByWhere = "none"; public string Where = "nobody close";

            /// <summary>#779: who, for the log: the key, whether the scene's cast, the camp use drawing them, whether a scene part holds them now.</summary>
            /// <summary>The scene (a camp use's part, or a staged moment's plan) holds this person now.</summary>
            /// <summary>The scene's own person: the cast (the couple, the teller, the two at the tree) or one a camp use's part holds now.</summary>
            static bool Mine(int key, HashSet<int> cast) => cast.Contains(key) || Pv.Camp.Cued(key);
            static bool Held(PersonRef r) => Pv.Camp.Cued(r.Key) || Pv.Planner != null && Pv.Planner.HeldMomentAt(r, Pv.Now, out _, out _, out _, out _);
            static string Who(PersonRef r, HashSet<int> cast) { int k = r.Key; return $"{k}[{(cast.Contains(k) ? "cast" : "NOT cast")}, use {Pv.Camp.UseOf(k)}, {(Held(r) ? "held" : "free")}, {(Pv.TryGetActivityOf(r, out var act) ? act.kind + (act.moving ? " moving" : "") + (act.enRoute ? " enRoute" : "") + " tent " + act.tent + " at " + act.place.kind : "?")}, {Pv.DebugSpotOf(r)}, plan {(Pv.Planner.PositionAt(r, Pv.Now, out float qx, out float qz) ? $"({qx:0.00},{qz:0.00})" : "none")}]"; }

            public void Sample(float now, IEnumerable<int> cast)
            {
                var pv = Pv; if (pv == null) return;
                var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
                pv.StandingNow(who, xs, zs);
                var keys = new HashSet<int>(cast); var mid = Vector2.zero; int n = 0;
                for (int i = 0; i < who.Count; i++) if (keys.Contains(who[i].Key)) { mid += new Vector2(xs[i], zs[i]); n++; }
                if (n == 0) return;
                mid /= n;
                var still = new List<(int key, Vector2 at)>(); var refOf = new Dictionary<int, PersonRef>(); foreach (var r in who) refOf[r.Key] = r;
                for (int i = 0; i < who.Count; i++)
                {
                    var at = new Vector2(xs[i], zs[i]); int k = who[i].Key;
                    if (!hist.TryGetValue(k, out var h)) hist[k] = h = new List<(float, Vector2)>();
                    h.Add((now, at)); h.RemoveAll(x => now - x.t > 0.4f);
                    bool stood = h[0].t <= now - 0.35f && (h[0].at - at).magnitude < 0.03f;
                    if (stood && (at - mid).magnitude < Near) still.Add((k, at));
                }
                // the scene's area: its own people (the cast, a camp use's part, a staged moment's plan: the wedding's guests) and a margin round each
                var sceneAt = new List<Vector2>();
                for (int i = 0; i < who.Count; i++) if (Mine(who[i].Key, keys) || Held(who[i])) sceneAt.Add(new Vector2(xs[i], zs[i]));
                bool InArea(Vector2 p) { foreach (var q in sceneAt) if ((q - p).magnitude < Area) return true; return false; }
                for (int i = 0; i < still.Count; i++)
                    for (int j = i + 1; j < still.Count; j++)
                    {
                        float d = (still[i].at - still[j].at).magnitude;
                        if (Together.Contains(still[i].key) && Together.Contains(still[j].key)) continue;
                        // every pair standing in the scene's area counts (cast or not); pairs elsewhere in the box are camp life: logged only
                        if (!(InArea(still[i].at) || InArea(still[j].at))) { if (d < Bystanders) { Bystanders = d; ByWhere = $"{Who(refOf[still[i].key], keys)} and {Who(refOf[still[j].key], keys)} {d:0.000} u apart, {now:0.0} s in"; } continue; }
                        // two of the scene's own people keep a body's width (Least); anyone else in its area at least the box's one-doll-per-spot rule (Fused)
                        bool own = (Mine(still[i].key, keys) || Held(refOf[still[i].key])) && (Mine(still[j].key, keys) || Held(refOf[still[j].key]));
                        float over = d - (own ? Least : Fused);
                        if (over >= Slack) continue;
                        Slack = over; Closest = d; Where = $"{Who(refOf[still[i].key], keys)} and {Who(refOf[still[j].key], keys)} {d:0.000} u apart at ({still[i].at.x:0.00}, {still[i].at.y:0.00}) / ({still[j].at.x:0.00}, {still[j].at.y:0.00}), {now:0.0} s in";
                    }
            }
        }

        IEnumerator Film(string ev, Func<bool> playing, Func<IEnumerable<int>> cast, Func<Vector2?> fallback, float max, List<int> frames, List<Vector2> hold = null, bool bodies = false, params int[] together)
        {
            var watch = bodies ? new BodyWatch() : null;
            if (watch != null) foreach (int k in together) watch.Together.Add(k);
            int f = 0; float t = 0f, next = 0f, px = 0f, lo = float.MaxValue, hi = 0f;
            List<Vector2> Pts() { if (hold != null) return hold; var p = Spots(cast()); if (p.Count == 0 && fallback() is Vector2 fb) p.Add(fb); return p; }
            var last = Pts();
            for (int settle = 0; settle < 10 && last.Count > 0; settle++) { px = Frame(last, settle == 0); yield return null; } // the zoom lands first
            while (t < max && playing())
            {
                var now = Pts();
                watch?.Sample(t, cast());
                if (now.Count > 0) last = now;
                if (last.Count > 0) px = Frame(last, false);
                if (t >= next - 1e-4f)
                {
                    yield return Shot($"{Dir(ev)}/f{f:000}");
                    f++; next += every; lo = Mathf.Min(lo, px); hi = Mathf.Max(hi, px);
                }
                else yield return null;
                t += Time.deltaTime;
            }
            frames.Add(f); every = FrameEvery;
            Debug.Log($"[722 shots] {ev}: {f} frames over {t:0.0} s, a person {lo:0}-{hi:0} px tall, framing {last.Count}");
            if (watch != null) { Debug.Log($"[722 shots] {ev}: closest two standing: {watch.Where}; closest two outside the scene's area (camp life, not asserted): {watch.ByWhere}"); Assert.GreaterOrEqual(watch.Slack, 0f, $"{ev}: nobody stands inside anybody ({watch.Where})"); }
        }

        /// <summary>The "after" still: the camera on <paramref name="spot"/> (eased in over ~1.5 s), then the shot.</summary>
        IEnumerator After(string ev, Vector2? spot)
        {
            if (!(spot is Vector2 at)) { Debug.Log($"[722 shots] {ev}: no spot for the after still"); yield break; }
            float px = 0f;
            for (int i = 0; i < 45; i++) { px = Aim(at, i == 0); yield return null; }
            yield return Shot($"{Dir(ev)}/after");
            Debug.Log($"[722 shots] {ev}: after still at ({at.x:0.00}, {at.y:0.00}), a person {px:0} px tall");
        }

        static bool Where(int key, out Vector2 at)
        {
            at = default;
            var pv = Pv;
            if (pv == null || key < 0) return false;
            var who = new List<PersonRef>(); var xs = new List<float>(); var zs = new List<float>();
            pv.StandingNow(who, xs, zs);
            for (int i = 0; i < who.Count; i++) if (who[i].Key == key) { at = new Vector2(xs[i], zs[i]); return true; }
            return false;
        }

        /// <summary>The middle of the people drawn of <paramref name="keys"/>, or null.</summary>
        static Vector2? Middle(params int[] keys)
        {
            var sum = Vector2.zero; int n = 0;
            foreach (int k in keys) if (Where(k, out var p)) { sum += p; n++; }
            return n == 0 ? (Vector2?)null : sum / n;
        }

        static Vector2? Fire()
        {
            var pv = Pv; var l = new List<Vector2>();
            pv?.FireMiddles(l);
            return l.Count > 0 ? l[0] : TreeSpot();
        }

        static Vector2? TreeSpot() { var s = Sim; if (s == null || !s.EcologyOn) return null; var t = s.EcoTree; return new Vector2(t.x, t.z); }
        static Vector2? Person(int id) => Where(id, out var at) ? at : (Vector2?)null;

        /// <summary>The setup's thing (a choice's prop of <paramref name="kind"/>) is drawn in the box, so a scene at it can be cast (bounded).</summary>
        static IEnumerator UntilThing(string kind)
        {
            var sim = Sim; var pv = Pv;
            var p = sim.State.consequenceProps?.FirstOrDefault(x => x.kind == kind && x.placed);
            Assert.IsNotNull(p, kind + " is placed");
            yield return Until(() => pv.Camp.PropStands(p.id), 8f, "pv.Camp.PropStands(p.id)");
            Assert.IsTrue(pv.Camp.PropStands(p.id), kind + " stands in the box");
        }

        static ChronicleEntry LineOf(string id) => Sim.State.chronicle.LastOrDefault(x => x.kind == StoryEvent.Kind(id));

        static CampScene SceneOf(CampUse use) => Pv.Camp.Scenes.LastOrDefault(s => s.use == use);

        // ================================================================== a story event: its cheat, its scene filmed, what stays

        /// <summary>
        /// A lived-in camp at <paramref name="hour"/>, the <paramref name="setup"/>, then the event's cheat (StoryMoment.DebugPlayNow, the panel's
        /// button); the scene must start, cast <paramref name="named"/>(its line) and say the line on the caption; it is filmed to its end, then
        /// <paramref name="before"/> (what stays, for the still) and the after still at <paramref name="left"/>.
        /// </summary>
        IEnumerator Story(string ev, string id, CampUse use, float hour, Action setup, Func<ChronicleEntry, int[]> named, Func<Vector2?> left,
            bool pond = false, Action before = null, string thing = null, bool bodies = false)
        {
            Fresh(ev);
            yield return LivedCamp(hour, pond);
            setup?.Invoke();
            if (thing != null) yield return UntilThing(thing);
            yield return new WaitForSecondsRealtime(1.5f);
            int started = StoryMoment.Started;
            string r = StoryMoment.DebugPlayNow(id);
            Debug.Log($"[722 shots] {ev}: {r}");
            var pv = Pv;
            yield return Until(() => pv.Camp.Playing(use), 15f, "pv.Camp.Playing(use)"); // the stage looks every second (a welcome greeting, 10 s, goes first)
            Assert.IsTrue(pv.Camp.Playing(use), $"{ev}: the scene plays ({r}; {StoryMoment.LastWhy})");
            Assert.Greater(StoryMoment.Started, started, ev + ": its held moment started");
            var e = LineOf(id);
            Assert.IsNotNull(e, ev + ": its line");
            var sc = SceneOf(use);
            Debug.Log($"[722 shots] {ev}: beats a {sc.a:0.0} b {sc.b:0.0} c {sc.c:0.0} d {sc.d:0.0} of {sc.Length:0.0} s; starts " + string.Join(" ", System.Linq.Enumerable.Select(sc.parts, l => l.Count > 0 ? $"{l[0].from:0.0}-{l[0].to:0.0}" : "-")));
            Debug.Log($"[779] {ev}: first spots " + string.Join(" ", System.Linq.Enumerable.Select(sc.parts, (l, i) => l.Count > 0 ? $"{sc.keys[i]}:({l[0].pos.x:0.00},{l[0].pos.y:0.00}) from ({(Where(sc.keys[i], out var w0) ? w0.x : 9f):0.00},{(Where(sc.keys[i], out var w1) ? w1.y : 9f):0.00})" : "-")));
            Debug.Log($"[722 shots] {ev}: line \"{e.text}\"; cast {string.Join(",", sc.keys)}; season {LifeClock.SeasonOf(pv.Now.day)}, snow {SeasonLook.Snow:0.00}");
            foreach (int k in named(e)) Assert.Contains(k, sc.keys, $"{ev}: {Sim.FindNotable(k)?.name ?? k.ToString()}, whom the line names, is in the scene");
            Assert.AreEqual(e.text, StoryMoment.LastCaption, ev + ": the caption says the line");
            var frames = new List<int>();
            // a scene that holds the game's camera on its thing (holdFocus) is filmed the same way: one still frame round the spots it stages
            // near the thing, not chasing whoever walks in from across the camp (the user: the stone's camera wandered)
            List<Vector2> hold = null;
            if (sc.holdFocus)
            {
                hold = new List<Vector2> { sc.focus };
                foreach (var l in sc.parts) foreach (var pt in l) if ((pt.pos - sc.focus).magnitude < HoldReach) hold.Add(pt.pos);
            }
            yield return Film(ev, () => pv.Camp.Playing(use), CastOf(sc), () => pv.Camp.FocusNow(), MaxScene, frames, hold, bodies);
            Assert.IsFalse(pv.Camp.Playing(use), ev + ": the scene ends");
            Assert.Greater(frames[0], 4, ev + ": frames of the scene");
            yield return new WaitForSecondsRealtime(1f);
            before?.Invoke();
            yield return After(ev, left());
            Debug.Log($"[722 shots] {ev}: fruit {pv.Camp.FruitDrawn}, marks {pv.Camp.MarksDrawn}, flowers {pv.Camp.FlowersDrawn}, figure {pv.Camp.FigureDrawn}; {pv.Camp.PropMarks()}");
            CloseSlice();
        }

        static int[] Named(ChronicleEntry e) => new[] { e.notableId };
        static int[] Both(ChronicleEntry e) => new[] { e.notableId, e.otherNotableId };

        /// <summary>The frame interval of the next clip (the fruit's fall is 0.45 s: those clips film every 0.15 s); back to
        /// <see cref="FrameEvery"/> after each clip.</summary>
        static float every = FrameEvery;
        /// <summary>B78.b toward dusk: the couple cut their marks. After: the two notches on the trunk.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator B78b_TwoMarks() => Story("b78b-two-marks", StoryEvent.TwoMarks, CampUse.TwoMarks, 16.5f, null, Both, TreeSpot, bodies: true);

        /// <summary>B80.c at the pond: the spout pours to the left. After: the tinkerer with the crooked bucket.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator B80c_TinkererBucket()
        {
            int who = -1;
            yield return Story("b80c-tinkerer", StoryEvent.TinkererBucket, CampUse.TinkererBucket, 10f, null,
                e => { who = e.notableId; return Named(e); }, () => Person(who), pond: true, bodies: true);
        }

        // ================================================================== batch 2: the asks, the song, the Keeper's child's wedding

        /// <summary>5.2: the Keeper's child's wedding: the wedding moment plays now with its line on the caption; filmed on the couple.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator KeeperChildWed()
        {
            const string ev = "keeper-child-wed";
            Fresh(ev);
            yield return LivedCamp(10f);
            string r = StoryMoment.DebugKeeperChildWed();
            Debug.Log("[722 shots] keeper-child-wed: " + r + " | caption: " + StagedMoments.LastCaption);
            Assert.IsTrue(r.StartsWith("playing"), r);
            var e = Sim.State.chronicle.LastOrDefault(x => x.kind == "wedding");
            Assert.IsNotNull(e);
            StringAssert.Contains("named by the Keeper, married", e.text);
            Assert.IsNull(StagedMoments.LastCaption, "#764: the line waits for the vows, not the queue");
            var sc = StagedMoments.LastScene;
            Assert.IsNotNull(sc, "the wedding is staged");
            Assert.AreEqual(MomentKind.Wedding, sc.kind);
            Assert.IsNotNull(sc.plan.Member(e.notableId), "the Keeper's child is in the wedding");
            Assert.IsNotNull(sc.plan.Member(e.otherNotableId), "and the one they marry");
            var frames = new List<int>();
            yield return Film(ev, () => StagedMoments.Playing > 0, CastOf(sc, e.notableId, e.otherNotableId), Fire, MaxScene, frames, null, true, e.notableId, e.otherNotableId);
            Assert.Greater(frames[0], 4, "frames of the wedding");
            Assert.AreEqual(e.text, StagedMoments.LastCaption, "the line on the wedding's caption (said once the vows began)");
            CloseSlice();
        }
    }
}
