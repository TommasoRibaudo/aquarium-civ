using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #443 (animation-specs B23.a): on a deer hunt (B13.a, LifePlanner's <see cref="DeerHuntPlan"/>, played by the people and DeerHuntStage)
    /// while the pack is bold (<see cref="SimCore.WolfTrailsHunters"/>), a wolf follows the hunters far behind: it walks their own way
    /// (<see cref="WolfScraps.TrailPoint"/>) at <see cref="SimCore.WolfTrailDistance"/> behind the last of them (1.0 u; on the scraps path it
    /// closes to 0.6 u over the year, never nearer), so it stops when they stop. After a hit the hunters leave a <b>leftovers bundle</b> (small,
    /// wrapped, brown; no blood) where the deer lay; once they have gone with the pole the wolf trots up, sniffs, takes it and trots off to the
    /// wood. After a miss it turns back to the trees. The wolf is lent from WolfView (<see cref="WolfView.HuntLent"/>: hidden there). The
    /// rules are counted every frame (<see cref="RuleBreaks"/>: inside the tent ring, within 0.3 u of anyone, or nearer a hunter than the
    /// trail's distance): must stay 0.
    /// </summary>
    [DefaultExecutionOrder(9)]
    public class WolfTrailView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WolfTrailView Instance { get; private set; }

        enum Phase { None, Wait, Trail, Hold, ToBundle, Sniff, Away, Gone }

        BoxView box;
        Transform holder, rootSeen, bundleT;
        QuadDoll wolf;
        int lent = -1;
        DeerHuntPlan hunt;
        Phase phase;
        float phaseT, appear;
        Vector2 pos, bundleAt, awayTo, asideAt; float yaw, blocked, endedAt = -1f, stuckT, stuckBest; bool bundleDown, bundleHeld, placed, aside;
        // polish-p9 Pass 4 (#443): the walk itself (a low-passed aim, a capped turn, giving way off the hunters' line): WolfScraps.TrailWalk
        readonly WolfScraps.TrailWalk walk = new();
        readonly List<float> trace = new();
        readonly List<float> hunters = new(), others = new();
        readonly List<PersonRef> whoBuf = new(); readonly List<float> xs = new(), zs = new();
        bool forceNext;
        float lastT = -1f;
        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        // ---------------------------------------------------------------- tests and the panel
        public int Trails { get; private set; }
        public int BundlesTaken { get; private set; }
        public int TrailFrames { get; private set; }
        /// <summary>Frames the wolf stood where the rules forbid. Must stay 0.</summary>
        public int RuleBreaks { get; private set; }
        /// <summary>The nearest the wolf came to a hunter while it trailed (box units).</summary>
        public float MinToHunters { get; private set; } = float.MaxValue;
        public bool Trailing => phase != Phase.None && phase != Phase.Gone;
        public bool BundleShown => bundleT != null && bundleT.gameObject.activeSelf;
        public Vector2 WolfAt => pos;
        public string LastWhy { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        public static WolfTrailView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<WolfTrailView>();
            return v != null ? v : b.gameObject.AddComponent<WolfTrailView>();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Stop();
            wolf?.Destroy(); wolf = null;
            if (holder != null) Destroy(holder.gameObject);
            holder = null; bundleT = null;
        }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Wolf trail") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        void Stop()
        {
            if (lent >= 0) WolfView.HuntLent.Remove(lent);
            lent = -1; hunt = null; phase = Phase.None; trace.Clear(); bundleDown = bundleHeld = placed = aside = false; endedAt = -1f;
            if (wolf != null && wolf.go != null) wolf.SetActive(false);
            if (bundleT != null) bundleT.gameObject.SetActive(false);
        }

        void Update()
        {
            var sim = Sim; var pv = PeopleView.Find(); var wv = WolfView.Instance;
            if (box != null && box.Root != null && rootSeen != box.Root) { Stop(); wolf?.Destroy(); wolf = null; holder = null; bundleT = null; rootSeen = box.Root; }
            if (sim == null || !sim.EcologyOn || !sim.WolvesPlaced || pv == null || pv.Planner == null || wv == null || box == null || box.Root == null) { if (phase != Phase.None) Stop(); return; }
            float now = Time.unscaledTime, dt = lastT < 0f ? 0f : Mathf.Min(0.1f, now - lastT); lastT = now;
            float hour = pv.Now.hour;
            if (hunt == null)
            {
                // clipfix5 (#443): the cheat's own hunt first (a day's planned hunt on at the same hour took the cheat's forced trail)
                DeerHuntPlan pick = null;
                foreach (var h in pv.Planner.DeerHuntsOn(pv.Now.day))
                    if (h.HasScene && hour >= h.start && hour < h.end && !h.white && (pick == null || forceNext && h.debugStarted && !pick.debugStarted)) pick = h;
                if (pick != null) TryStart(sim, wv, pick);
                if (hunt == null) return;
            }
            // Pass 4 (#443): on its way to the bundle, or sniffing it, the wolf is given the time it needs (the live check: the hunt ended with
            // it 0.14 u short): up to BundleGrace real seconds past the hunt's end, the same day
            bool forBundle = phase is Phase.ToBundle or Phase.Sniff && hunt.day == pv.Now.day;
            if (forBundle && hour > hunt.end + 0.6f && endedAt < 0f) endedAt = now;
            if (forBundle && endedAt >= 0f && now - endedAt > BundleGrace) { LastWhy = "the bundle took too long: the wolf goes"; var g1 = sim.WolfGroundNow(); Leave(sim.WolfDen >= 0 ? new Vector2(SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen)) : new Vector2(g1.fireX, g1.fireZ) + Vector2.up * 2f); forBundle = false; }
            if (!forBundle && (hunt.day != pv.Now.day || hour > hunt.end + 0.6f))
            {   // Pass 2 (#443): a wolf in view trots off to the wood rather than vanishing where it stands
                if (phase == Phase.Away && endedAt >= 0f && now - endedAt < BundleGrace + 10f && hunt.day == pv.Now.day) { /* it is trotting off with (or without) the bundle */ }
                else if (!placed || phase == Phase.Gone || hunt.day != pv.Now.day || hour > hunt.end + 1.2f) { if (phase != Phase.Gone) LastWhy = "the hunt is over"; Stop(); return; }
                if (phase != Phase.Away) { LastWhy = "the hunt is over: the wolf goes"; var g0 = sim.WolfGroundNow(); Leave(sim.WolfDen >= 0 ? new Vector2(SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen)) : new Vector2(g0.fireX, g0.fireZ) + Vector2.up * 2f); }
            }
            Step(sim, pv, hour, dt);
        }

        void TryStart(SimCore sim, WolfView wv, DeerHuntPlan h)
        {
            if (seen == h) return;
            seen = h;
            if (!forceNext && !sim.WolfTrailsHunters) { LastWhy = "the pack is not bold enough to trail"; return; }
            forceNext = false;
            int adults = wv.Field.Count - wv.Field.Pups;
            int id = -1;
            for (int i = 1; i < adults; i++) if (i != WolfView.LentId && !WolfView.HuntLent.Contains(i)) { id = i; break; }
            if (id < 0) { LastWhy = "no grown wolf free to trail"; return; }
            lent = id; WolfView.HuntLent.Add(id);
            hunt = h; phase = Phase.Wait; phaseT = 0f; trace.Clear(); bundleDown = bundleHeld = placed = aside = false; bundleAt = default; endedAt = -1f;
            Trails++;
            LastWhy = $"wolf {id} trails the hunters ({sim.WolfTrailDistance:0.00} u behind)";
        }
        DeerHuntPlan seen;
        /// <summary>Pass 4 (#443): how long past the hunt's end (real seconds) the wolf may still go on to the bundle and take it.</summary>
        public const float BundleGrace = 20f;

        void Step(SimCore sim, PeopleView pv, float hour, float dt)
        {
            var g = sim.WolfGroundNow();
            var fire = new Vector2(g.fireX, g.fireZ);
            var den = sim.WolfDen >= 0 ? new Vector2(SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen)) : fire + Vector2.up * 2f;
            float behind = WolfScraps.TrailBehind(sim.WolfTrailDistance);
            // the hunters as drawn, and the last of them (the one nearest the fire on the way out)
            hunters.Clear();
            Vector2 last = default; float lastD = float.MaxValue; bool any = false;
            foreach (var w in hunt.hunters)
            {
                if (!(pv.DrawnAt(w.Key) is Vector2 p)) continue;
                hunters.Add(p.x); hunters.Add(p.y); any = true;
                float d = (p - fire).magnitude;
                if (d < lastD) { lastD = d; last = p; }
            }
            pv.StandingNow(whoBuf, xs, zs);
            others.Clear();
            for (int i = 0; i < whoBuf.Count; i++) { bool h = false; foreach (var w in hunt.hunters) if (w.Key == whoBuf[i].Key) h = true; if (!h) { others.Add(xs[i]); others.Add(zs[i]); } }
            if (any && phase is Phase.Wait or Phase.Trail or Phase.Hold)
            {   // Pass 2 (#443): the trace is the hunters' middle, a point every 0.03 u (it was the hunter nearest the fire, which swapped
                // between hunters every few frames, so the trace zigzagged and "1 u back along it" stayed among them)
                var mid = Vector2.zero; for (int k = 0; k + 1 < hunters.Count; k += 2) mid += new Vector2(hunters[k], hunters[k + 1]);
                mid /= hunters.Count / 2;
                int n = trace.Count / 2;
                if (n == 0 || (new Vector2(trace[(n - 1) * 2], trace[(n - 1) * 2 + 1]) - mid).magnitude > 0.03f) { trace.Add(mid.x); trace.Add(mid.y); }
            }
            // the bundle: where the deer lay, from when it goes up on the pole
            var stage = DeerHuntStage.Instance;
            // polish-p9 Pass 3: only where it lay at the kill. After the carry the deer is set down by the fire, off the pole again, and the
            // bundle moved into the firelight, so the wolf gave it up every time ("the bundle lay where a wolf may not go")
            if (hunt.playsHit && !bundleDown && stage != null && stage.TryGetCarcass(out var c, out bool onPole) && !onPole) bundleAt = new Vector2(c.x, c.z);
            if (hunt.playsHit && !bundleDown && hunt.takeHour > 0f && hour >= hunt.takeHour)
            {
                bundleDown = true;
                if (bundleAt == default) bundleAt = new Vector2(hunt.targetX, hunt.targetZ);
            }
            phaseT += dt;
            float scale = Mathf.Max(1f, pv.timeScale); // the hunters walk at the view clock's pace: so does the wolf
            Vector2 target = pos; bool hasAim = false; float speed = WolfScraps.TrailTrot * scale, smooth = WolfScraps.TrailSmooth; bool look = true;
            switch (phase)
            {
                case Phase.Wait:
                {   // it waits at the wood's edge until a point of the hunters' way is clear (behind every hunter, out of the camp), then falls in
                    if (WolfScraps.TrailSpot(trace, g, hunters, behind, others, out float tx, out float tz))
                    {
                        if (!placed)
                        {   // out of the trees beside the way, on the den's side
                            var tp = new Vector2(tx, tz);
                            var side = tp + Rot(Dir(fire, tp), 90f * Mathf.Sign(Cross(Dir(fire, tp), den - fire) + 1e-4f)) * 0.35f;
                            pos = WolfScraps.TrailOk(side.x, side.y, g, hunters, behind, others) ? side : tp;
                            placed = true; appear = 0f;
                            var mid0 = Middle();
                            walk.Place(pos.x, pos.y, mid0.x, mid0.y);
                            yaw = walk.heading * Mathf.Rad2Deg;
                        }
                        phase = Phase.Trail; phaseT = 0f;
                    }
                    else if (!placed && any && WaitSpot(den, g, behind, out var waitAt))
                    {   // clipfix5 (#443, live: the cheat's trail was never drawn): the hunters' way is not yet clear 1 u back (out of the firelight,
                        // behind every hunter: on a short hunt it never is), so the wolf comes out of the trees on the den's side and stands at the
                        // nearest lawful point toward the hunters, watching them; it falls in on their way once a point of it clears
                        pos = waitAt; placed = true; appear = 0f;
                        var mid0 = Middle();
                        walk.Place(pos.x, pos.y, mid0.x, mid0.y);
                        yaw = walk.heading * Mathf.Rad2Deg;
                        phase = Phase.Trail; phaseT = 0f;
                        LastWhy = $"wolf {lent} watches the hunters from the wood's edge";
                    }
                    else if (hour > hunt.end) { LastWhy = "the hunters' way never cleared: the wolf stayed in the trees"; phase = Phase.Gone; }
                    break;
                }
                case Phase.Trail:
                case Phase.Hold:
                {
                    // Pass 4 (#443): after a hit it goes aside, off the kill and off the way home (the pole runner's run, the carry), and waits
                    // there; before that, the lawful point on the hunters' way. The walk low-passes either, so the aim never jumps.
                    if (hunt.playsHit && hunt.resolved && hour >= hunt.resolveHour && !aside)
                    {
                        if (WolfScraps.TrailAside(g, HuntKill().x, HuntKill().y, fire.x, fire.y, pos.x, pos.y, behind, hunters, others, out float ax, out float az))
                        { aside = true; asideAt = new Vector2(ax, az); }
                    }
                    if (aside) { target = asideAt; hasAim = true; }
                    else if (WolfScraps.TrailSpot(trace, g, hunters, behind, others, out float tx, out float tz)) { target = new Vector2(tx, tz); hasAim = true; }
                    phase = walk.Moved || walk.Fleeing ? Phase.Trail : Phase.Hold;
                    // after the shot: a hit, once the carry has gone on past the bundle, it goes for it; a miss, it turns back
                    if (hunt.playsHit && bundleDown && FarFrom(bundleAt, behind + 0.25f)) { phase = Phase.ToBundle; phaseT = 0f; blocked = 0f; stuckT = 0f; stuckBest = float.MaxValue; }
                    else if (!hunt.playsHit && hunt.resolved && hour > hunt.resolveHour + 0.4f) { Leave(den); }
                    break;
                }
                case Phase.ToBundle:
                {
                    if (phaseT < WolfScraps.BundleWait) break;
                    smooth = 0.3f; behind = WolfRules.PersonGap;
                    // its spot by the bundle (its own side, else round it): none lawful (people round it, the firelight) and it gives it up
                    if (!WolfScraps.BundleSpot(g, bundleAt.x, bundleAt.y, pos.x, pos.y, hunters, others, out float bx, out float bz)) { blocked += dt; }
                    else
                    {
                        blocked = 0f; target = new Vector2(bx, bz); hasAim = true;
                        float d = (target - pos).magnitude;
                        if (d < WolfScraps.BundleArrive) { phase = Phase.Sniff; phaseT = 0f; hasAim = false; break; }
                        // no nearer for 6 s (walled off): it gives it up rather than pace about the camp
                        if (d < stuckBest - 0.02f) { stuckBest = d; stuckT = 0f; } else stuckT += dt;
                    }
                    if (blocked > 3f) { LastWhy = "the bundle lay where a wolf may not go: it left it"; Leave(den); }
                    else if (stuckT > 6f) { LastWhy = "no way to the bundle: it left it"; Leave(den); }
                    break;
                }
                case Phase.Sniff:
                    if (phaseT > WolfScraps.BundleSniff && !bundleHeld) { bundleHeld = true; BundlesTaken++; LastWhy = "the wolf took the bundle"; }
                    if (phaseT > WolfScraps.BundleSniff + 0.4f) Leave(den);
                    break;
                case Phase.Away:
                    target = awayTo; hasAim = true; smooth = 0.2f; speed = WolfScraps.TrailTrot * 1.3f * scale; look = false; behind = WolfRules.PersonGap;
                    if ((awayTo - pos).magnitude < 0.03f || phaseT > 8f) { phase = Phase.Gone; }
                    break;
                case Phase.Gone:
                    if (wolf != null && wolf.go != null) wolf.SetActive(false);
                    if (lent >= 0) { WolfView.HuntLent.Remove(lent); lent = -1; }
                    DrawBundle(bundleDown && !bundleHeld);
                    return;
            }
            DrawBundle(bundleDown && !bundleHeld);
            if (!placed) { if (wolf != null && wolf.go != null) wolf.SetActive(false); return; }
            // the walk (Pass 4, #443): one smooth way, giving way off the hunters' line, every step inside the rules (WolfScraps.TrailWalk)
            bool trailing = phase is Phase.Trail or Phase.Hold;
            if (phase is Phase.Sniff) hasAim = false;
            walk.x = pos.x; walk.z = pos.y;
            walk.Step(dt, hasAim, target.x, target.y, speed, trailing ? behind : WolfRules.PersonGap, g, hunters, others, smooth);
            pos = new Vector2(walk.x, walk.z);
            bool moving = walk.Moved && walk.speed > 0.01f;
            // what it faces: its way, or the hunters' middle (turned at a capped rate)
            if (moving) yaw = walk.heading * Mathf.Rad2Deg;
            else if (look && hunters.Count >= 2)
            {
                var face = Middle() - pos;
                if (face.sqrMagnitude > 1e-6f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg, WolfScraps.TrailTurn * Mathf.Max(dt, 0.016f));
                walk.heading = yaw * Mathf.Deg2Rad;
            }
            appear = Mathf.MoveTowards(appear, phase == Phase.Away ? Mathf.Clamp01((awayTo - pos).magnitude / 0.4f) : 1f, dt / 0.6f);
            DrawWolf(moving, walk.speed, hour);
            // the rules, every frame it is drawn
            TrailFrames++;
            if (WolfRules.InTentRing(pos.x, pos.y, g.ring) || WolfRules.NearPerson(pos.x, pos.y, others) || WolfRules.NearPerson(pos.x, pos.y, hunters)) RuleBreaks++;
            for (int k = 0; k + 1 < hunters.Count; k += 2) { float d = (new Vector2(hunters[k], hunters[k + 1]) - pos).magnitude; if (phase is Phase.Trail or Phase.Hold) MinToHunters = Mathf.Min(MinToHunters, d); }
        }

        /// <summary>clipfix5 (#443): where the wolf waits in view before the hunters' way clears: along the line from the den to the hunters'
        /// middle, the last lawful point (<see cref="WolfScraps.TrailOk"/>: on the land, out of the firelight and the tents, <paramref name="behind"/>
        /// from every hunter, 0.3 u from everyone else) before the line stops being lawful. False when no point of it is.</summary>
        bool WaitSpot(Vector2 den, WolfGround g, float behind, out Vector2 at)
        {
            at = default;
            var mid = Middle(); var d = mid - den; float len = d.magnitude;
            if (len < 1e-4f) return false;
            bool ok = false;
            for (float s = 0f; s <= len; s += 0.05f)
            {
                var q = den + d * (s / len);
                if (WolfScraps.TrailOk(q.x, q.y, g, hunters, behind, others)) { at = q; ok = true; }
                else if (ok) break;
            }
            return ok;
        }

        Vector2 Middle()
        {
            var m = Vector2.zero; int n = 0;
            for (int k = 0; k + 1 < hunters.Count; k += 2) { m += new Vector2(hunters[k], hunters[k + 1]); n++; }
            return n > 0 ? m / n : pos;
        }

        /// <summary>Where the deer lay (the bundle's spot once known, else the plan's target).</summary>
        Vector2 HuntKill() => bundleAt != default ? bundleAt : new Vector2(hunt.targetX, hunt.targetZ);

        bool FarFrom(Vector2 p, float d)
        {
            for (int k = 0; k + 1 < hunters.Count; k += 2) if ((new Vector2(hunters[k], hunters[k + 1]) - p).magnitude < d) return false;
            return true;
        }

        void Leave(Vector2 den)
        {
            phase = Phase.Away; phaseT = 0f; blocked = 0f;
            var d = Dir(pos, den);
            awayTo = pos + d * 1.0f;
            for (int t = 0; t < 10 && !WolfRules.OnLand(awayTo.x, awayTo.y); t++) awayTo -= d * 0.08f;
        }

        static Vector2 Dir(Vector2 a, Vector2 b) { var d = b - a; return d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.up; }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static Vector2 Rot(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        void DrawWolf(bool moving, float speed, float hour)
        {
            if (wolf == null || wolf.go == null)
            {
                var lk = QuadLook.Of(QuadKind.Wolf, Mathf.Max(1, lent));
                wolf = new QuadDoll(lk, Holder(), box.SolidMaterial); wolf.go.name = "Trailing wolf";
            }
            var at = box.land.OnGround(pos.x, pos.y);
            var p = QuadPose.Stand(at, yaw);
            float t = Time.unscaledTime;
            if (moving) { if (speed < 0.16f) QuadMotion.Walk(ref p, t); else QuadMotion.Trot(ref p, t); p.tail = -8f; p.neck += 8f; }
            else if (phase == Phase.Sniff) QuadMotion.Sniff(ref p, phaseT);
            else { p.neck = 14f; p.head = 6f; p.tail = -10f; p.earSwivel = 20f; } // still, head low, ears on the hunters
            p.scale = Mathf.SmoothStep(0f, 1f, appear);
            wolf.Apply(p); wolf.SetActive(p.scale > 0.02f);
            // the bundle in its mouth once taken
            if (bundleHeld && phase != Phase.Gone)
            {
                var b = Bundle();
                b.position = wolf.MuzzleWorld + Vector3.down * 0.008f * box.Root.lossyScale.y;
                b.rotation = box.Root.rotation * Quaternion.Euler(0f, yaw + 90f, 0f);
                b.gameObject.SetActive(p.scale > 0.02f);
            }
        }

        void DrawBundle(bool onGround)
        {
            if (bundleHeld) return;
            if (!onGround) { if (bundleT != null) bundleT.gameObject.SetActive(false); return; }
            var b = Bundle();
            b.localPosition = box.land.OnGround(bundleAt.x, bundleAt.y) + Vector3.up * 0.01f;
            b.localRotation = Quaternion.Euler(0f, 30f, 0f);
            b.gameObject.SetActive(true);
        }

        Transform Bundle()
        {
            if (bundleT != null) return bundleT;
            var mb = new MeshBuilder(4431);
            mb.Ico(Vector3.zero, 0.016f, new Vector3(1.35f, 0.8f, 1f), new Color(0.5f, 0.36f, 0.24f), 0.1f); // a small wrapped brown bundle
            mb.Box(Vector3.zero, new Vector3(0.004f, 0.026f, 0.028f), new Color(0.33f, 0.25f, 0.17f)); // its tie
            var m = mb.ToMesh("LeftoversBundle"); m.hideFlags = HideFlags.DontSave;
            var go = new GameObject("Leftovers bundle") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Holder(), false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = box.SolidMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bundleT = go.transform;
            return bundleT;
        }

        // ================================================================== the cheat (SimDebugPanel's #443 block)
        /// <summary>"Trail the hunters now": the wolves placed and bold enough, and a deer hunt (a hit) from now with a wolf trailing it.</summary>
        public string DebugTrailNow()
        {
            var sim = Sim;
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (!sim.WolvesPlaced) { sim.DebugReadyWolves(); if (sim.DebugPlaceWolves() < 0) return "no den spot for the wolves"; }
            sim.DebugTrailReady();
            forceNext = true; seen = null;
            if (hunt != null) Stop();
            string said = DeerHuntStage.DebugHuntNow(true);
            // polish-p9 (#443): say so when no hunt started (it read "no deer to stalk ...; a wolf trails them", and a test took that for a trail)
            if (!said.Contains(" hunters go after ")) { forceNext = false; return said + "; no hunt, so no wolf trails"; }
            return said + "; a wolf trails them";
        }

        public string Status() => $"wolf trail (#443): trails {Trails}, phase {phase}, bundles taken {BundlesTaken}, frames {TrailFrames}, rule breaks {RuleBreaks}, " +
                                  $"nearest a hunter {(MinToHunters < 99f ? MinToHunters.ToString("0.00") : "-")}; {LastWhy}";
    }
}
