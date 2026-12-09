using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #431 (animation-specs.md B18): the duck pen's tame ducks and the fish pond's fish, pooled and posed from the planner's day (no state
    /// of their own, so a jump or a reload shows the right place at once).
    /// <list type="bullet">
    /// <item>The pen's ducks (<see cref="SimCore.PenDucks"/>, up to <see cref="SimCore.PenDucksMax"/>): inside the ring at night; the keeper's
    /// round opens the gate (after the feed) and they waddle out in a line to the water before the gate; at evening the herding kid walks them
    /// back in a line ahead of the stick, through the gate. While the keeper reaches over the fence for the egg, one duck quacks (two head
    /// jabs) and nothing more: a tame duck never charges (B18.a).</item>
    /// <item>The fish pond's fish (<see cref="SimCore.PondFish"/>, up to <see cref="MaxFish"/> drawn): dark shapes circling under the pool's
    /// water; on a scoop morning one pops up out of the water at the scoop (B18.b).</item>
    /// </list>
    /// Nothing shows until the place's build scene has played (<see cref="SimCore.PenBuildSeen"/>). Every number [est].
    /// </summary>
    public class PenLife : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static PenLife Instance { get; private set; }
        public const int MaxFish = 6;
        /// <summary>Hours the ducks take to file out of the gate after the feed, and to file in after the herding reaches the gate.</summary>
        public const float FileOutHours = 0.3f, DuckGap = 0.055f, LineLead = 0.09f, WaterOut = 0.22f;
        /// <summary>Without a round or a herding today (no keeper), the gate opens and shuts at these hours.</summary>
        public const float OpenHour = 7.4f, ShutHour = 18.2f;

        BoxView box;
        Transform holder, rootSeen;
        readonly List<(Transform root, Transform head, Transform tail)> ducks = new();
        readonly List<Transform> fish = new();
        static Mesh fishMesh;

        /// <summary>Tests: the pen ducks and the pond fish shown now, and whether the pen's ducks are inside it.</summary>
        public int DucksShown { get; private set; }
        public int FishShown { get; private set; }
        public bool DucksInside { get; private set; }
        /// <summary>#446 (B26): how much the pen's ducks huddle in the middle now (0..1), set by CampLife while the wolves are round the pen;
        /// huddled, they quack (head jabs, each its own beat).</summary>
        public float Huddle { get; set; }
        /// <summary>Tests: frames the ducks were drawn huddled (Huddle over a half, inside the pen).</summary>
        public int HuddleFrames { get; private set; }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static PenLife Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<PenLife>();
            return v != null ? v : b.gameObject.AddComponent<PenLife>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        void OnEnable() { if (Instance != null && Instance != this) { enabled = false; return; } Instance = this; box = GetComponent<BoxView>(); }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Update()
        {
            var sim = Sim; var pv = PeopleView.Find();
            DucksShown = FishShown = 0;
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || pv == null || pv.Planner == null || sim.Settlement == null) { Hide(); return; }
            if (rootSeen != box.Root) { holder = null; ducks.Clear(); fish.Clear(); rootSeen = box.Root; }
            if (!sim.DuckPenStands && !sim.FishPondStands) { Hide(); return; }
            EnsurePool();
            var planner = pv.Planner; var now = pv.Now;
            planner.ResolvePenDuties(now); // the egg and the scoop are settled here, once each (as the egg gather's in FishRackView)
            PenDutyPlan round = null, herd = null;
            foreach (var d in planner.PenDutiesOn(now.day)) if (d.herd) herd = d; else round = d;
            DrawDucks(sim, planner, now, round, herd);
            DrawFish(sim, now, round);
        }

        void Hide() { if (holder != null) holder.gameObject.SetActive(false); }

        void EnsurePool()
        {
            if (holder == null)
            {
                holder = new GameObject("PenLife") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            holder.gameObject.SetActive(true);
            if (ducks.Count == 0)
            {
                PondLife.DuckMeshes(out var body, out var head, out var tail);
                for (int i = 0; i < SimCore.PenDucksMax; i++)
                {
                    var r = Part(holder, "PenDuck", body, box.SolidMaterial, Vector3.zero).transform;
                    var h = Part(r, "Head", head, box.SolidMaterial, PondLife.DuckHeadAt).transform;
                    var t = Part(r, "Tail", tail, box.SolidMaterial, PondLife.DuckTailAt).transform;
                    r.gameObject.SetActive(false);
                    ducks.Add((r, h, t));
                }
            }
            if (fish.Count == 0)
            {
                if (fishMesh == null)
                {
                    var mb = new MeshBuilder(431);
                    // sign-off 2026-12-03 ("the fish pond does not read"): a flat dark back with a paler side, a forked tail, seen from above
                    var back = Color.Lerp(Palette.RockDark, Palette.WaterDeep, 0.25f);
                    mb.Ico(Vector3.zero, 1f, new Vector3(0.013f, 0.003f, 0.028f), back, 0.05f, Color.Lerp(Palette.Plaster, Palette.Water, 0.5f));
                    mb.Ico(new Vector3(0.006f, -0.001f, -0.03f), 1f, new Vector3(0.007f, 0.002f, 0.007f), back, 0f);
                    mb.Ico(new Vector3(-0.006f, -0.001f, -0.03f), 1f, new Vector3(0.007f, 0.002f, 0.007f), back, 0f);
                    fishMesh = mb.ToMesh("PondFish");
                }
                for (int i = 0; i < MaxFish; i++) { var f = Part(holder, "PondFish", fishMesh, box.SolidMaterial, Vector3.zero).transform; f.gameObject.SetActive(false); fish.Add(f); }
            }
        }

        static GameObject Part(Transform parent, string name, Mesh m, Material mat, Vector3 at)
        {
            var g = new GameObject(name) { hideFlags = HideFlags.DontSave };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        Vector3 OnGround(Vector2 p) => new Vector3(p.x, Mathf.Max(box.land.Height(p.x, p.y), box.layout.eco.waterY), p.y);

        // ---------------------------------------------------------------- the pen's ducks (B18.a)
        void DrawDucks(SimCore sim, LifePlanner planner, ViewTime now, PenDutyPlan round, PenDutyPlan herd)
        {
            var pen = sim.Settlement.DuckPen();
            int n = pen == null || !sim.PenBuildSeen(LotKind.DuckPen) ? 0 : Mathf.Min(sim.PenDucks, ducks.Count);
            var centre = pen != null ? new Vector2(pen.x, pen.z) : default;
            var front = Vector2.down;
            if (pen != null) { pen.Front(out float fx, out float fz); front = new Vector2(fx, fz); }
            Settlement.PenGate(pen ?? new Lot(), out float gx, out float gz);
            var gate = new Vector2(gx, gz);
            var right = new Vector2(-front.y, front.x);
            float h = now.hour;
            float open = round != null ? round.fedAt : OpenHour;
            float herdFrom = herd != null ? herd.penAt : ShutHour - 0.4f, herdGate = herd != null ? herd.fedAt : ShutHour - 0.1f, shut = herd != null ? herd.eggAt : ShutHour;
            Vector2 kid = gate + front * 0.4f;
            if (herd != null && planner.PositionAt(herd.who, now, out float kx, out float kz)) kid = new Vector2(kx, kz);
            bool quack = round != null && round.eggAt > round.fedAt && h >= round.eggAt - LifePlanner.PenEggHours && h < round.eggAt;
            DucksInside = h < open || h >= shut;
            for (int i = 0; i < ducks.Count; i++)
            {
                var d = ducks[i];
                if (i >= n) { d.root.gameObject.SetActive(false); continue; }
                d.root.gameObject.SetActive(true);
                float a = i * 2.4f + 0.7f;
                var inside = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.05f + 0.04f * (i % 2));
                var water = gate + front * (WaterOut + 0.04f * (i % 3)) + right * ((i - (n - 1) * 0.5f) * 0.07f)
                            + new Vector2(Mathf.Sin(now.hour * 3f + i), Mathf.Cos(now.hour * 2.3f + i * 1.7f)) * 0.025f;
                var line = gate + front * (0.04f + i * DuckGap); // filing out (or in) through the gate
                Vector2 at, face; bool moving = false;
                if (h < open || h >= shut) { at = inside; face = Rot(front, a * 57f); }
                else if (h < open + FileOutHours)
                {
                    float k = Mathf.Clamp01((h - open) / FileOutHours * 1.6f - i * 0.15f);
                    at = k < 0.5f ? Vector2.Lerp(inside, gate, k * 2f) : Vector2.Lerp(gate, water, (k - 0.5f) * 2f); face = front; moving = k > 0f && k < 1f;
                }
                else if (h < herdFrom) { at = water; face = Rot(front, Mathf.Sin(now.hour * 1.3f + i) * 90f); }
                else if (h < herdGate)
                {
                    // ahead of the kid in a line, toward the gate (B18.a: the ducks waddle ahead, the kid behind with the stick out)
                    var toGate = gate - kid; float dist = toGate.magnitude; var dir = dist > 1e-4f ? toGate / dist : -front;
                    at = kid + dir * Mathf.Min(dist, LineLead + i * DuckGap); face = dir; moving = true;
                }
                else
                {
                    float k = Mathf.Clamp01((h - herdGate) / Mathf.Max(0.02f, shut - herdGate) * 1.5f - i * 0.1f);
                    at = Vector2.Lerp(line, inside, k); face = -front; moving = k < 1f;
                }
                float hud = DucksInside ? Mathf.Clamp01(Huddle) : 0f;
                if (hud > 0f)
                {   // #446: pressed together in the middle, each facing out a little, the line of them wobbling
                    var tight = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.016f + 0.006f * (i % 2));
                    at = Vector2.Lerp(at, tight, Mathf.SmoothStep(0f, 1f, hud));
                    face = Vector2.Lerp(face, (tight - centre).sqrMagnitude > 1e-6f ? (tight - centre).normalized : face, hud);
                    if (hud > 0.5f && i == 0) HuddleFrames++;
                }
                var p = OnGround(at);
                d.root.localPosition = p;
                float yaw = Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg;
                float waddle = moving ? Mathf.Sin(Time.time * 14f + i) * 9f : 0f;
                d.root.localRotation = Quaternion.Euler(0f, yaw, waddle);
                // the quack: the duck nearest the nest jabs its head twice at the reaching hand (two jabs over the reach), no more
                float jab = 0f;
                if (quack && i == 0) { float u = (h - (round.eggAt - LifePlanner.PenEggHours)) / LifePlanner.PenEggHours; jab = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)); }
                if (hud > 0f) { float c = Mathf.Repeat(Time.time * 1.7f + i * 0.37f, 1f); jab = Mathf.Max(jab, hud * (c < 0.35f ? Mathf.Sin(c / 0.35f * Mathf.PI) : 0f)); } // #446: the quacking jabs
                d.head.localPosition = PondLife.DuckHeadAt + new Vector3(0f, 0.004f * jab, 0.014f * jab);
                d.head.localRotation = Quaternion.Euler(-25f * jab, 0f, 0f);
                DucksShown++;
            }
        }

        static Vector2 Rot(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        // ---------------------------------------------------------------- the pond's fish (B18.b)
        void DrawFish(SimCore sim, ViewTime now, PenDutyPlan round)
        {
            var lot = sim.Settlement.FishPondLot();
            int n = lot == null || !sim.PenBuildSeen(LotKind.FishPond) ? 0 : Mathf.Min(sim.PondFish, fish.Count);
            Vector2 pool = default, front = Vector2.down;
            if (lot != null) { lot.Front(out float fx, out float fz); front = new Vector2(fx, fz); pool = new Vector2(lot.x, lot.z) - front * Pieces.PoolBack; }
            var right = new Vector2(-front.y, front.x);
            // on the water, not under it (the pool's water is opaque like the main pond's: the fish were drawn below its top and never showed)
            float y = lot != null ? Pieces.PoolGroundTop(q => box.land.Height(q.x, q.z), new Vector3(pool.x, 0f, pool.y), new Vector3(right.x, 0f, right.y),
                new Vector3(front.x, 0f, front.y)) + Pieces.PoolWaterTop + 0.0045f : 0f;
            // the scoop: over the scoop's last third the first fish rises out of the water in the basket and is gone after
            float pop = 0f;
            if (round != null && round.scoop && now.hour >= round.scoopAt - LifePlanner.PondScoopHours && now.hour < round.scoopAt)
                pop = Mathf.Clamp01((now.hour - (round.scoopAt - LifePlanner.PondScoopHours * 0.35f)) / (LifePlanner.PondScoopHours * 0.35f));
            for (int i = 0; i < fish.Count; i++)
            {
                var f = fish[i];
                if (i >= n) { f.gameObject.SetActive(false); continue; }
                f.gameObject.SetActive(true);
                float a = Time.time * (0.35f + 0.07f * i) + i * 1.9f;
                float rx = Pieces.PoolRX * (0.35f + 0.12f * (i % 3)), rz = Pieces.PoolRZ * (0.35f + 0.12f * (i % 3));
                var at = pool + right * (Mathf.Cos(a) * rx) + front * (Mathf.Sin(a) * rz);
                var dir = right * -Mathf.Sin(a) + front * Mathf.Cos(a);
                float up = i == 0 ? Mathf.Sin(pop * Mathf.PI) * 0.06f : 0f;
                f.localPosition = new Vector3(at.x, y + up, at.y);
                f.localRotation = Quaternion.Euler(i == 0 ? -40f * pop : 0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f);
                FishShown++;
            }
        }
    }
}
