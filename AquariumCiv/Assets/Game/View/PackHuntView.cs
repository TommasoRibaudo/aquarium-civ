using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.View
{
    /// <summary>
    /// #440 (animation-specs B20, signed off 2026-12-01): the pack's hunt you watch, played from the sim's own chase (SimCore.Wolves:
    /// <see cref="SimCore.WolfChases"/>, <see cref="SimCore.WolfChaseCaught"/>, the kill log) by day, through the pure plan
    /// <see cref="PackHuntPlan"/>:
    /// <list type="bullet">
    /// <item>2-3 wolves (lent from <see cref="WolfView"/>, drawn here meanwhile) trot in a line toward the herd at the wood's edge; at 1.2 u the
    /// deer look up (<see cref="DeerView.PackStartle"/>), the wolves stop heads low, then rush 0.6 u and the herd bolts.</item>
    /// <item>A miss (the sim's dice, 3 in 4): they slow, stop and pant (a 4 Hz head bob, a small red tongue), then trot back into the trees.</item>
    /// <item>A catch: the lagging old doe or fawn (drawn here: the sim already took it from the herd) runs for the trees and goes down behind a
    /// bush or a tree crown that hides it from the default camera (<see cref="PackSight"/>; with no such cover the catch plays as a miss).
    /// The cover sways once (the shader's shake centre, <see cref="HitFx.Shake"/>). The wolves stand round it, heads down, and lie down after
    /// 20 s. No blood, ever: the deer just lies still.</item>
    /// <item>The ravens (<see cref="RavenDoll"/>, 2-3) come within 5 s, circle, land and hop round; they stay while the sim's kill is open
    /// (<see cref="SimCore.RavensKill"/>), roosting at night, and fly off when it closes.</item>
    /// <item>People within 2.5 u turn to the chase (<see cref="PeopleView.LookAt"/>); a hunter points at the ravens
    /// (<see cref="PeopleView.LifePose"/>).</item>
    /// </list>
    /// Every wolf point the plan draws is outside the tent ring and past the firelight (tested on the plan; <see cref="RuleBreaks"/> counts
    /// any frame that isn't, and frames a hunting wolf came within 0.3 u of a person).
    /// </summary>
    [DefaultExecutionOrder(9)]
    public class PackHuntView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static PackHuntView Instance { get; private set; }

        /// <summary>A hunt plays by day only (B20 "by day, so it can be seen"); a chase in the night waits for the morning.</summary>
        public const float DayFrom = 7f, DayTo = 18f;
        /// <summary>The ravens roost at night (hidden), and are back at first light.</summary>
        public const float RavensFrom = 5.5f, RavensTo = 20.5f;
        /// <summary>#447: while the ravens are on a kill, one call every this many seconds or so (jittered up to <see cref="RavenCallJitter"/> more)
        /// [est]; the first as they come. Quiet while they roost.</summary>
        public const float RavenCallEvery = 4f, RavenCallJitter = 3f;
        const float GrowIn = 0.6f;

        BoxView box;
        Transform holder, rootSeen;
        readonly List<QuadDoll> wolves = new();
        readonly List<Transform> tongues = new();
        readonly List<RavenDoll> ravens = new();
        QuadDoll prey;
        Mesh tongueMesh;

        // the hunt now
        PackHuntPlan plan;
        float planStart;
        WolfKill planKill, planSimKill, planSimKillWas;
        readonly List<int> lentIds = new();
        bool anticDone, rushDone, downDone, ravensDone, turnDone, turnCleared;
        // the sim's chases seen, and the one waiting for the day
        int seenChases = -1;
        bool pending, pendingCatch, forced;
        WolfKill pendingKill;
        // the ravens
        WolfKill ravenKill;
        float ravenStart, ravenLeave = -1f, ravenCallAt = -1f;
        int ravenCalls;
        Vector2 ravenAt;
        readonly Dictionary<WolfKill, (bool hidden, float x, float z, float yaw, int cover)> spots = new();
        // people
        readonly List<PersonRef> whoBuf = new(), turned = new();
        readonly List<float> xs = new(), zs = new(), people = new();
        PersonRef pointer; bool hasPointer;
        readonly List<PackCover> covers = new();

        // ---------------------------------------------------------------- tests and the panel
        public bool Playing => plan != null;
        public PackHuntPlan PlanNow => plan;
        public float PlanSeconds => plan != null ? Time.unscaledTime - planStart : -1f;
        public int Hunts { get; private set; }
        public int Catches { get; private set; }
        public int Misses { get; private set; }
        /// <summary>Catches the sim made that played as a miss: no cover near the kill hides it from the default camera.</summary>
        public int CatchesNoCover { get; private set; }
        public int CoverSways { get; private set; }
        public int RavenArrivals { get; private set; }
        /// <summary>#447: the ravens' calls played (<see cref="WolfSounds.Ravens"/>).</summary>
        public int RavenCalls => ravenCalls;
        public int Points { get; private set; }
        public int Turned { get; private set; }
        /// <summary>Frames a hunting wolf stood inside the tent ring, inside the firelight, or within 0.3 u of a person. Must stay 0.</summary>
        public int RuleBreaks { get; private set; }
        public string LastWhy { get; private set; } = "";
        public int RavensShown { get { int n = 0; foreach (var r in ravens) if (r.go.activeSelf) n++; return n; } }
        public bool PreyShown => prey != null && prey.go.activeSelf;
        public Vector3 PreyAt => prey != null ? prey.go.transform.localPosition : default;
        public void WolfPositions(List<Vector3> into) { into.Clear(); foreach (var w in wolves) if (w.go.activeSelf) into.Add(w.go.transform.localPosition); }
        public void RavenPositions(List<Vector3> into) { into.Clear(); foreach (var r in ravens) if (r.go.activeSelf) into.Add(r.go.transform.localPosition); }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static PackHuntView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<PackHuntView>();
            return v != null ? v : b.gameObject.AddComponent<PackHuntView>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
            PeopleView.LifePose += PoseHook;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            PeopleView.LifePose -= PoseHook;
            EndHunt(PeopleView.Find());
            foreach (var r in ravens) r.Destroy();
            ravens.Clear();
            if (holder != null) Destroy(holder.gameObject);
            holder = null; wolves.Clear(); tongues.Clear(); prey = null;
        }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Pack hunt") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        void Update()
        {
            var sim = Sim;
            var pv = PeopleView.Find();
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || !sim.WolvesPlaced)
            {
                if (plan != null) EndHunt(pv);
                HideRavens(); seenChases = -1; pending = false;
                return;
            }
            if (rootSeen != box.Root)
            {   // the box was rebuilt: the dolls went with the old root
                if (plan != null) EndHunt(pv);
                holder = null; wolves.Clear(); tongues.Clear(); prey = null; ravens.Clear(); ravenKill = null;
                rootSeen = box.Root;
            }
            float hour = pv != null ? pv.ViewHour : 12f;
            // a chase the sim made: plays by day (a miss, or the catch with its kill)
            if (seenChases < 0) seenChases = sim.WolfChases;
            else if (sim.WolfChases > seenChases)
            {
                seenChases = sim.WolfChases;
                pending = true; pendingCatch = sim.WolfChaseCaught;
                var last = sim.LastWolfKill;
                pendingKill = pendingCatch && last != null && last.month == sim.WolfChaseMonth ? last : null;
            }
            if (plan == null && pending) TryStart(sim, pv, hour);
            if (plan != null) Play(sim, pv);
            Ravens(sim, hour);
        }

        // ---------------------------------------------------------------- the start
        void TryStart(SimCore sim, PeopleView pv, float hour)
        {
            if (!forced && (hour < DayFrom || hour >= DayTo)) return; // waits for the day
            if (!forced && pv != null && pv.Planner != null)
                foreach (var h in pv.Planner.DeerHuntsOn(pv.Now.day))
                    if (h.HasScene && pv.Now.hour >= h.start && pv.Now.hour < h.end) return; // B13: never with the people's deer hunt
            pending = false; bool wasForced = forced; forced = false;
            if (pendingKill != null && pendingKill.Prey != LifeSpecies.Deer) { LastWhy = $"the wolves took {pendingKill.Prey}: only the ravens show"; return; }
            var wv = WolfView.Instance; var dv = DeerView.Instance;
            if (wv == null || dv == null) { LastWhy = "no wolf or deer view"; return; }
            int adults = wv.Field.Count - wv.Field.Pups;
            if (WolfView.LentId >= 0 && WolfView.LentId < adults) adults--; // one is at the camp's edge in a camp scene
            if (adults < 2) { LastWhy = "fewer than two grown wolves"; return; }
            float denX = SiteMap.CXc(Mathf.Max(0, sim.WolfDen)), denZ = SiteMap.CZc(Mathf.Max(0, sim.WolfDen));
            if (!dv.HerdNear(new Vector2(denX, denZ), 8f, out _, out var herd)) { LastWhy = "no herd grazing on view"; return; }
            var g = sim.WolfGroundNow();
            people.Clear();
            if (pv != null && pv.Planner != null) { pv.StandingNow(whoBuf, xs, zs); for (int i = 0; i < xs.Count; i++) { people.Add(xs[i]); people.Add(zs[i]); } }
            bool hasKill = false; float kx = 0f, kz = 0f, kyaw = 0f;
            if (pendingCatch && pendingKill != null)
            {
                var s = SpotFor(sim, pendingKill);
                hasKill = s.hidden; kx = s.x; kz = s.z; kyaw = s.yaw;
                if (!hasKill) CatchesNoCover++;
            }
            plan = PackHuntPlan.Make(herd.x, herd.y, denX, denZ, pendingCatch, hasKill, kx, kz, kyaw, adults, g, sim.State.eco.seed + seenChases, out string why, people);
            if (plan == null) { LastWhy = "no hunt: " + why; return; }
            planStart = Time.unscaledTime;
            planKill = plan.catches ? pendingKill : null;
            planSimKill = pendingKill;
            anticDone = rushDone = downDone = ravensDone = turnDone = turnCleared = false;
            Hunts++;
            if (plan.catches) Catches++; else Misses++;
            lentIds.Clear();
            for (int id = 0, all = wv.Field.Count - wv.Field.Pups; id < all && lentIds.Count < plan.wolves; id++) { if (id == WolfView.LentId) continue; lentIds.Add(id); WolfView.HuntLent.Add(id); } // #694's lent wolf stays CampLife's
            EnsureDolls();
            LastWhy = (plan.catches ? "a catch" : pendingCatch ? "a catch with no cover near the kill: plays as a miss" : "a miss") +
                      $" ({plan.wolves} wolves{(wasForced ? ", the panel's" : "")})";
        }

        void EnsureDolls()
        {
            while (wolves.Count < lentIds.Count)
            {
                int id = lentIds[wolves.Count];
                var look = QuadLook.Of(QuadKind.Wolf, id);
                look.paleFace = id == WolfPack.GreyWolf;
                var d = new QuadDoll(look, Holder(), box.SolidMaterial); d.go.name = "Hunting wolf " + id;
                wolves.Add(d);
                tongues.Add(Tongue());
            }
            for (int i = 0; i < wolves.Count; i++) { wolves[i].SetActive(false); tongues[i].gameObject.SetActive(false); }
            if (prey != null) { prey.Destroy(); prey = null; }
            if (plan.catches)
            {
                prey = new QuadDoll(QuadLook.Of(planKill != null && planKill.fawn ? QuadKind.Fawn : QuadKind.Doe, 900 + seenChases), Holder(), box.SolidMaterial);
                prey.go.name = planKill != null && planKill.fawn ? "Hunted fawn" : "Hunted doe";
                prey.SetActive(false);
            }
        }

        Transform Tongue()
        {
            if (tongueMesh == null)
            {
                var mb = new MeshBuilder(442) { jitter = 0f };
                mb.Box(Vector3.zero, new Vector3(0.006f, 0.002f, 0.01f), Palette.Ember);
                tongueMesh = mb.ToMesh("WolfTongue");
            }
            var g = new GameObject("Tongue") { hideFlags = HideFlags.DontSave };
            g.transform.SetParent(Holder(), false);
            g.AddComponent<MeshFilter>().sharedMesh = tongueMesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = box.SolidMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(false);
            return g.transform;
        }

        // ---------------------------------------------------------------- the play
        void Play(SimCore sim, PeopleView pv)
        {
            float t = Time.unscaledTime - planStart;
            if (t > plan.tEnd) { EndHunt(pv); return; }
            var dv = DeerView.Instance;
            var herd = new Vector2(plan.herdX, plan.herdZ);
            var lead = plan.Wolf(0, Mathf.Max(t, plan.tAntic));
            if (!anticDone && t >= plan.tAntic) { anticDone = true; dv?.PackStartle(new Vector2(lead.x, lead.z), herd, false); }
            if (!rushDone && t >= plan.tRush) { rushDone = true; dv?.PackStartle(new Vector2(lead.x, lead.z), herd, true); }
            if (!turnDone && t >= plan.TurnFrom) { turnDone = true; TurnPeople(pv); }
            if (!turnCleared && t >= plan.TurnUntil && !(plan.catches && t < plan.PointUntil)) { turnCleared = true; ClearPeople(pv); }
            if (plan.catches && !downDone && t >= plan.tDown) { downDone = true; SwayCover(sim); }
            if (plan.catches && !ravensDone && t >= plan.tRavens) { ravensDone = true; RavenArrivals++; }
            if (plan.catches && hasPointer && t >= plan.PointUntil) ClearPeople(pv);

            // the people the wolves keep clear of
            people.Clear();
            if (pv != null && pv.Planner != null) { pv.StandingNow(whoBuf, xs, zs); for (int i = 0; i < xs.Count; i++) { people.Add(xs[i]); people.Add(zs[i]); } }
            var g = sim.WolfGroundNow();
            for (int i = 0; i < wolves.Count; i++)
            {
                var w = plan.Wolf(i, t);
                var d = wolves[i];
                if (w.act == PackAct.Gone || i >= plan.wolves) { d.SetActive(false); tongues[i].gameObject.SetActive(false); continue; }
                var at = box.land.OnGround(w.x, w.z);
                if (WolfRules.InTentRing(at.x, at.z, g.ring) || Terrain.Dist(at.x, at.z, g.fireX, g.fireZ) < WolfRules.FirelightEdge - 1e-3f
                    || WolfRules.NearPerson(at.x, at.z, people)) RuleBreaks++;
                var p = QuadPose.Stand(at, w.yaw * Mathf.Rad2Deg);
                p.scale = Mathf.SmoothStep(0f, 1f, Mathf.Min(w.fade, t / GrowIn)); // out of the trees, and back into them
                float tt = t + i * 0.23f;
                bool pant = false;
                switch (w.act)
                {
                    case PackAct.Trot: case PackAct.Slow: case PackAct.TrotBack:
                        QuadMotion.Trot(ref p, tt); p.tail = -6f; break;
                    case PackAct.Rush: QuadMotion.Bolt(ref p, tt, false); break;
                    case PackAct.Stand: p.neck = 22f; p.head = 8f; p.tail = -10f; p.earSwivel = 20f; break; // heads low, still, ears on the herd
                    case PackAct.Pant:
                        pant = true;
                        p.neck = 6f; p.head = 4f + 6f * Mathf.Sin(tt * 4f * Mathf.PI * 2f); p.tail = -12f; // the 4 Hz bob
                        p.lift = -0.002f + 0.002f * Mathf.Sin(tt * 4f * Mathf.PI * 2f);
                        break;
                    case PackAct.HeadsDown:
                        p.neck = 38f; p.head = 18f + 5f * Mathf.Sin(tt * 1.3f * Mathf.PI * 2f); p.tail = -4f; break;
                    case PackAct.Lie: QuadMotion.LieDown(ref p, w.since); break;
                }
                d.Apply(p);
                d.SetActive(true);
                var tg = tongues[i];
                if (pant)
                {   // a small red tongue under the muzzle (0.01 u)
                    tg.position = d.MuzzleWorld - box.Root.up * 0.006f;
                    tg.rotation = d.go.transform.rotation * Quaternion.Euler(25f, 0f, 0f);
                    tg.gameObject.SetActive(true);
                }
                else tg.gameObject.SetActive(false);
            }
            // the lagging deer
            if (prey != null && plan.Prey(t, out var q))
            {
                var at = box.land.OnGround(q.x, q.z);
                var p = QuadPose.Stand(at, q.yaw * Mathf.Rad2Deg);
                float yawToWolves = Mathf.DeltaAngle(q.yaw * Mathf.Rad2Deg, Mathf.Atan2(lead.x - q.x, lead.z - q.z) * Mathf.Rad2Deg);
                switch (q.act)
                {
                    case PreyAct.Graze: QuadMotion.Graze(ref p, t, q.since, 900); break;
                    case PreyAct.Alert: QuadMotion.Alert(ref p, q.since, yawToWolves, true); break;
                    case PreyAct.Bolt: QuadMotion.Bolt(ref p, t * 0.85f, true); break; // a heavier, lagging bound
                    case PreyAct.Down:
                        QuadMotion.LieDown(ref p, q.since + 0.6f, 1f);
                        p.roll = 90f * Mathf.SmoothStep(0f, 1f, q.since / 0.3f); // lies on its side, still: no blood
                        break;
                }
                p.scale = Mathf.SmoothStep(0f, 1f, t / GrowIn);
                prey.Apply(p);
                prey.SetActive(true);
            }
        }

        void EndHunt(PeopleView pv)
        {
            if (plan != null) planSimKillWas = planSimKill;
            planSimKill = null;
            foreach (int id in lentIds) WolfView.HuntLent.Remove(id);
            lentIds.Clear();
            for (int i = 0; i < wolves.Count; i++) { wolves[i].SetActive(false); if (i < tongues.Count) tongues[i].gameObject.SetActive(false); }
            if (prey != null) prey.SetActive(false);
            ClearPeople(pv);
            plan = null;
        }

        /// <summary>The cover the deer went down behind sways once (the shader's shake centre; a berry bush through BushView, its dots too).</summary>
        void SwayCover(SimCore sim)
        {
            if (planKill == null || !spots.TryGetValue(planKill, out var s) || s.cover < 0 || s.cover >= covers.Count) return;
            var c = covers[s.cover];
            var away = box.Root.TransformDirection(new Vector3(Mathf.Sin(plan.killYaw), 0f, Mathf.Cos(plan.killYaw)));
            bool ok;
            if (!c.tree && BushView.Instance != null && box.BushSpots.ContainsKey(c.cell)) ok = BushView.Instance.Shake(c.cell, away);
            else ok = HitFx.Shake(c.tree ? ShakeTarget.Tree : ShakeTarget.Bush, box.Root.TransformPoint(new Vector3(c.x, c.groundY, c.z)), away);
            if (ok) CoverSways++;
        }

        /// <summary>#443: where a kill lies as drawn (hidden behind its cover when one could hide it; the ravens circle there), box x, z.</summary>
        public Vector2 KillSpot(SimCore sim, WolfKill k) { var s = SpotFor(sim, k); return new Vector2(s.x, s.z); }

        // ---------------------------------------------------------------- the hidden spot
        /// <summary>Where a kill lies, hidden from the default camera if any bush or crown near the sim's kill cell can hide it (cached per
        /// kill; the ravens circle there either way).</summary>
        (bool hidden, float x, float z, float yaw, int cover) SpotFor(SimCore sim, WolfKill k)
        {
            if (spots.TryGetValue(k, out var s)) return s;
            float cx = SiteMap.CXc(k.cell), cz = SiteMap.CZc(k.cell);
            Covers(sim, cx, cz, 1.6f);
            var g = sim.WolfGroundNow();
            float minFire = sim.Config.eco.wolfKillFromFire;
            bool found = false; float x = cx, z = cz, yaw = 0f; int by = -1;
            if (EyeLocal(out var eye))
                found = PackSight.FindKillSpot(eye.x, eye.y, eye.z, cx, cz, PackHuntPlan.KillReach, covers,
                    (px, pz) => WolfRules.OnLand(px, pz) && !WolfRules.InTentRing(px, pz, g.ring) && Terrain.Dist(px, pz, g.fireX, g.fireZ) >= minFire
                                && sim.EcoCoverAt(SiteMap.CellAt(px, pz)) != EcoCover.Water,
                    out x, out z, out yaw, out by);
            if (!found) { x = cx; z = cz; }
            s = (found, x, z, yaw, by);
            spots[k] = s;
            return s;
        }

        void Covers(SimCore sim, float x, float z, float reach)
        {
            covers.Clear();
            lock (box.BushSpots)
                foreach (var kv in box.BushSpots)
                    if (!box.HiddenBushes.Contains(kv.Key) && Terrain.Dist(kv.Value.pos.x, kv.Value.pos.z, x, z) < reach)
                        covers.Add(PackCover.Bush(kv.Value.pos.x, kv.Value.pos.y, kv.Value.pos.z, kv.Value.r, kv.Key));
            lock (box.TreeSpots)
                foreach (var kv in box.TreeSpots)
                    if (sim.EcoCoverAt(kv.Key) == EcoCover.Tree && Terrain.Dist(kv.Value.pos.x, kv.Value.pos.z, x, z) < reach)
                        covers.Add(PackCover.Tree(kv.Value.pos.x, kv.Value.pos.y, kv.Value.pos.z, kv.Value.r, kv.Key));
            covers.Sort((a, b) => a.cell != b.cell ? a.cell.CompareTo(b.cell) : a.tree.CompareTo(b.tree)); // the dictionaries' order is not ours
        }

        /// <summary>The default camera's eye (the camp frame, BoxCamera's home), box-local; the camera as it stands if no home is known.</summary>
        bool EyeLocal(out Vector3 eye)
        {
            eye = default;
            var cam = Camera.main;
            var bc = cam != null ? cam.GetComponent<BoxCamera>() : null;
            if (bc == null) bc = FindAnyObjectByType<BoxCamera>();
            Vector3 w;
            if (bc != null && bc.Home.zoom > 0f)
            {
                var h = bc.Home;
                w = h.target + Quaternion.Euler(h.pitch, h.yaw, 0f) * Vector3.back * (bc.FitDistance() * h.zoom);
            }
            else if (cam != null) w = cam.transform.position;
            else return false;
            eye = box.Root.InverseTransformPoint(w);
            return true;
        }

        // ---------------------------------------------------------------- the ravens
        void Ravens(SimCore sim, float hour)
        {
            var k = sim.RavensKill;
            if (k == null || k.Prey == LifeSpecies.Fish)
            {
                if (ravenKill != null && ravenLeave < 0f) ravenLeave = Time.unscaledTime;
                if (ravenLeave >= 0f) FlyOff();
                return;
            }
            if (hour < RavensFrom || hour >= RavensTo) { HideRavens(); return; } // they roost
            bool ours = plan != null && planKill == k;
            if (ours && !ravensDone) { HideRavens(); return; } // they come within 5 s of the kill
            if ((plan != null && planSimKill == k && !ours) || (pending && pendingKill == k)) { HideRavens(); return; } // after the chase plays
            if (ravenKill != k)
            {
                ravenKill = k; ravenLeave = -1f; ravenCallAt = -1f;
                var s = SpotFor(sim, k);
                ravenAt = new Vector2(s.x, s.z);
                // the hunt's own ravens keep its clock; a kill whose chase just played as a miss: they glide in now; found already there: hopping
                ravenStart = ours ? planStart + plan.tRavens : k == planSimKillWas ? Time.unscaledTime : Time.unscaledTime - 1000f;
            }
            int n = 2 + (int)(((uint)k.cell * 2654435761u) >> 31); // 2-3 ravens
            while (ravens.Count < n) ravens.Add(new RavenDoll(Holder(), box.SolidMaterial));
            float u = Time.unscaledTime - ravenStart;
            int seed = sim.State.eco.seed + k.cell;
            bool shown = false;
            for (int i = 0; i < ravens.Count; i++)
            {
                if (i >= n) { ravens[i].SetActive(false); continue; }
                var r = PackHuntPlan.Raven(i, n, u, ravenAt.x, ravenAt.y, seed);
                if (!r.visible) { ravens[i].SetActive(false); continue; }
                var at = box.land.OnGround(r.x, r.z) + Vector3.up * r.y;
                float peck = r.flying || r.y > 0.001f ? 0f : Mathf.Max(0f, Mathf.Sin(u * 5f + i * 1.7f)) * (Mathf.Sin(u * 0.9f + i) > 0.2f ? 1f : 0f);
                ravens[i].Apply(at, r.yaw * Mathf.Rad2Deg, r.flying, r.wing, r.flying ? -14f : 0f, peck);
                shown = true;
            }
            // #447: a call as they come, then one every few seconds while they are on the kill (not every frame)
            if (shown && Time.unscaledTime >= ravenCallAt)
            {
                WolfSounds.Ravens(box.Root.TransformPoint(box.land.OnGround(ravenAt.x, ravenAt.y)));
                ravenCalls++;
                float jitter = (((uint)(ravenCalls * 2654435761u + (uint)k.cell) >> 8) & 0xFFFF) / 65535f;
                ravenCallAt = Time.unscaledTime + RavenCallEvery + RavenCallJitter * jitter;
            }
        }

        void FlyOff()
        {
            float u = Time.unscaledTime - ravenLeave;
            if (u > 2.5f) { HideRavens(); ravenKill = null; ravenLeave = -1f; return; }
            for (int i = 0; i < ravens.Count; i++)
            {
                var r = ravens[i];
                if (!r.go.activeSelf) continue;
                var at = r.go.transform.localPosition + new Vector3(Mathf.Cos(i * 2.1f), 1.2f, Mathf.Sin(i * 2.1f)) * (0.4f * Time.unscaledDeltaTime);
                r.Apply(at, r.go.transform.localEulerAngles.y, true, u * 2.4f + i * 0.3f);
            }
        }

        void HideRavens() { foreach (var r in ravens) r.SetActive(false); }

        // ---------------------------------------------------------------- the people
        void TurnPeople(PeopleView pv)
        {
            if (pv == null || pv.Planner == null) return;
            pv.StandingNow(whoBuf, xs, zs);
            var look = new Vector2(plan.LookX, plan.LookZ);
            float best = float.MaxValue; hasPointer = false;
            for (int i = 0; i < whoBuf.Count; i++)
            {
                float d = (new Vector2(xs[i], zs[i]) - look).magnitude;
                if (d > PackHuntPlan.PeopleReach) continue;
                pv.LookAt(whoBuf[i], look); turned.Add(whoBuf[i]); Turned++;
                if (!plan.catches || pv.Planner.StageOf(whoBuf[i]) == LifeStage.Kid) continue;
                // the hunter nearest the kill points at the ravens (any grown-up if no hunter watches)
                float score = d + (pv.Planner.JobOf(whoBuf[i]) == JobType.Hunter ? 0f : 10f);
                if (score < best) { best = score; pointer = whoBuf[i]; hasPointer = true; }
            }
            if (hasPointer) Points++;
        }

        void ClearPeople(PeopleView pv)
        {
            if (pv != null) foreach (var w in turned) pv.ClearLookAt(w);
            turned.Clear(); hasPointer = false;
        }

        /// <summary>The hunter's point at the ravens: the right arm up toward them while they circle (the sign for B23.b).</summary>
        void PoseHook(in PersonActivity a, PegDollView view, ref DollPose pose)
        {
            if (plan == null || !hasPointer || a.who.Key != pointer.Key || a.moving) return;
            float t = Time.unscaledTime - planStart;
            if (t < plan.PointFrom || t > plan.PointUntil) return;
            float k = Mathf.Clamp01(Mathf.Min(t - plan.PointFrom, plan.PointUntil - t) / 0.3f);
            pose.armR = Vector3.Lerp(pose.armR, new Vector3(118f, 0f, 8f), k);
        }

        // ---------------------------------------------------------------- the cheat (the debug panel, #440)
        /// <summary>"Pack hunt now (catch / miss)": a chase of the deer now in the sim (a catch takes one through the floor) and the view plays
        /// it at once, whatever the hour. Says why not when it can't.</summary>
        public string DebugHuntNow(bool catches)
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn) return "no ecology";
            if (!sim.WolvesPlaced) return "no wolves (place them first)";
            if (plan != null) return "a hunt is playing";
            if (!sim.DeerToSpareForWolves) return "the herd is at its floor: no chase (B20)";
            if (!sim.DebugPackHuntNow(catches, out var k)) return "no chase: no spot for the kill";
            forced = true;
            return catches ? (k != null ? $"the pack hunts: a catch at cell {k.cell}{(k.fawn ? " (a fawn)" : "")}" : "the pack hunts: the catch failed, a miss") : "the pack hunts: a miss";
        }

        public string Status()
        {
            string now = plan != null ? $"playing {(plan.catches ? "catch" : "miss")} {Time.unscaledTime - planStart:0.0}/{plan.tEnd:0} s" : pending ? "a chase waits for the day" : "idle";
            return $"pack hunt: {now}; hunts {Hunts} (catch {Catches}, miss {Misses}, no cover {CatchesNoCover}), sways {CoverSways}, ravens {RavensShown}, " +
                   $"turned {Turned}, points {Points}, rule breaks {RuleBreaks}; {LastWhy}";
        }
    }
}
