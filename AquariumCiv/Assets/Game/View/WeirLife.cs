using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #432 (animation-specs.md B19): the weir's basket trap, the fish in it and the bank basket, posed from the scene playing now (no state of
    /// their own). The trap sits in the fence's gap (Pieces.WeirTrapAt) once the build has set it; in the morning lift it rises with the two
    /// lifters (Back), rides between them while they look in and carry it, and goes back in the gap. On a morning with fish, 1-3 flap in its
    /// mouth (each flaps 30 deg at 8 Hz), one flips out in an arc and back; at the tip they slide into the bank
    /// basket, which squashes. Every number [est].
    /// </summary>
    public class WeirLife : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WeirLife Instance { get; private set; }
        /// <summary>The fish's flap (deg, Hz), the flip's height, the bank basket's squash (share, seconds), the fish's slide into it (s).</summary>
        public const float FlapDeg = 30f, FlapHz = 8f, FlipHeight = 0.05f, SquashBy = 0.25f, SquashSeconds = 0.3f, SlideSeconds = 0.3f;

        BoxView box;
        Transform holder, rootSeen, trap, basket;
        readonly List<Transform> fish = new();
        static Mesh trapMesh, fishMesh, basketMesh;

        /// <summary>Tests: the trap shown and its height over its rest spot, the fish shown, the bank basket shown.</summary>
        public bool TrapShown { get; private set; }
        public float TrapLift { get; private set; }
        public int FishShown { get; private set; }
        public bool BasketShown { get; private set; }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static WeirLife Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<WeirLife>();
            return v != null ? v : b.gameObject.AddComponent<WeirLife>();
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
            TrapShown = BasketShown = false; FishShown = 0; TrapLift = 0f;
            var lot = sim != null && sim.EcologyOn && sim.WeirStands && sim.Settlement != null ? sim.Settlement.Weir() : null;
            if (lot == null || box == null || box.Root == null || pv == null) { Hide(); return; }
            if (rootSeen != box.Root) { holder = null; trap = basket = null; fish.Clear(); rootSeen = box.Root; }
            EnsurePool();
            var camp = pv.Camp;
            var centre = new Vector2(lot.x, lot.z);
            lot.Front(out float fx, out float fz);
            var down = new Vector2(fx, fz);
            var rest = WeirScenes.TrapAt(centre, down);
            float yaw = Mathf.Atan2(-down.x, -down.y) * Mathf.Rad2Deg; // the trap's mouth (local +z) up the canal, toward the pond
            var build = camp != null ? camp.WeirBuildScene : null;
            var lift = camp != null ? camp.WeirLiftScene : null;
            float clock = camp != null ? camp.Clock : 0f;
            bool set = build == null ? sim.WeirBuildSeen : clock - build.t0 >= build.c;
            Vector2 at = rest; float up = 0f;
            int n = 0; float u = 0f;
            if (lift != null)
            {
                u = clock - lift.t0;
                float top = lift.a + WeirScenes.BendSeconds + WeirScenes.LiftSeconds;
                float rise = lift.a + WeirScenes.BendSeconds, downAt = lift.c - WeirScenes.SetSeconds * 0.6f;
                if (u >= rise && u < downAt)
                {
                    float k = Mathf.Clamp(Easing.Apply(Ease.Back, (u - rise) / WeirScenes.LiftSeconds), 0f, 1.2f);
                    up = WeirScenes.HoldHeight * k;
                    if (u >= top && Between(pv, lift, out var mid)) at = mid;
                }
                else if (u >= downAt && u < lift.c)
                {
                    float k = 1f - Mathf.Clamp01((u - downAt) / (lift.c - downAt));
                    up = WeirScenes.HoldHeight * k;
                }
                if (lift.kind > 0 && u >= rise + WeirScenes.LiftSeconds * 0.5f && (lift.b < 0f || u < lift.b + SlideSeconds)) n = Mathf.Min(lift.kind, fish.Count);
            }
            TrapLift = up;
            // the trap
            if (set)
            {
                trap.gameObject.SetActive(true);
                trap.localPosition = new Vector3(at.x, box.GroundHeight(at.x, at.y) + 0.012f + up, at.y);
                trap.localRotation = Quaternion.Euler(up > 0.01f ? -8f : 6f, yaw, 0f);
                TrapShown = true;
            }
            else trap.gameObject.SetActive(false);
            // the bank basket (the lift's catch goes in it), and its squash at the tip
            if (lift != null && lift.kind > 0)
            {
                basket.gameObject.SetActive(true);
                var bp = lift.p1;
                float sq = lift.b >= 0f ? Bump(u - lift.b, SquashSeconds) : 0f;
                basket.localPosition = new Vector3(bp.x, box.GroundHeight(bp.x, bp.y), bp.y);
                basket.localScale = new Vector3(1f + SquashBy * 0.5f * sq, 1f - SquashBy * sq, 1f + SquashBy * 0.5f * sq);
                BasketShown = true;
            }
            else basket.gameObject.SetActive(false);
            // the fish: flapping in the trap's mouth, one flipping out and back; sliding into the basket at the tip
            var trapTop = trap.localPosition + Vector3.up * 0.02f;
            float flipFrom = lift != null ? lift.a + WeirScenes.BendSeconds + WeirScenes.LiftSeconds + WeirScenes.FlipAt : 0f;
            for (int i = 0; i < fish.Count; i++)
            {
                var f = fish[i];
                if (i >= n) { f.gameObject.SetActive(false); continue; }
                f.gameObject.SetActive(true);
                var off = new Vector3((i - (n - 1) * 0.5f) * 0.012f, 0f, (i % 2) * 0.01f - 0.005f);
                var p = trapTop + Quaternion.Euler(0f, yaw, 0f) * off;
                float flap = Mathf.Sin((Time.time + i * 0.07f) * FlapHz * Mathf.PI * 2f) * FlapDeg;
                float pitch = -60f;
                if (i == 0 && u >= flipFrom && u < flipFrom + WeirScenes.FlipSeconds)
                {
                    float k = (u - flipFrom) / WeirScenes.FlipSeconds;
                    p += Vector3.up * (Mathf.Sin(k * Mathf.PI) * FlipHeight) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(Mathf.Sin(k * Mathf.PI) * 0.03f, 0f, 0f);
                    pitch += 360f * k;
                }
                if (lift != null && lift.b >= 0f && u >= lift.b)
                {
                    float k = Mathf.Clamp01((u - lift.b) / SlideSeconds);
                    var bp = basket.localPosition + Vector3.up * 0.02f;
                    p = Vector3.Lerp(p, bp, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.03f);
                }
                f.localPosition = p;
                f.localRotation = Quaternion.Euler(pitch, yaw + i * 40f, flap);
                FishShown++;
            }
        }

        static float Bump(float t, float len) => t < 0f || t > len ? 0f : Mathf.Sin(t / len * Mathf.PI);

        /// <summary>The middle between the two lifters as drawn now (the trap rides between their hands).</summary>
        static bool Between(PeopleView pv, CampScene s, out Vector2 mid)
        {
            mid = default;
            if (s.Count < 2 || !(pv.DrawnAt(s.keys[0]) is Vector2 a) || !(pv.DrawnAt(s.keys[1]) is Vector2 b)) return false;
            mid = (a + b) * 0.5f;
            return true;
        }

        void Hide() { if (holder != null) holder.gameObject.SetActive(false); }

        void EnsurePool()
        {
            if (holder == null)
            {
                holder = new GameObject("WeirLife") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            holder.gameObject.SetActive(true);
            if (trapMesh == null)
            {
                var mb = new MeshBuilder(432);
                Pieces.WeirTrap(mb);
                trapMesh = mb.ToMesh("WeirTrap");
                mb = new MeshBuilder(4321);
                mb.Ico(Vector3.zero, 1f, new Vector3(0.007f, 0.005f, 0.018f), Palette.RockLight, 0.05f, Palette.RockDark);
                mb.Ico(new Vector3(0f, 0f, -0.018f), 1f, new Vector3(0.002f, 0.006f, 0.006f), Palette.RockDark, 0f);
                fishMesh = mb.ToMesh("WeirFish");
                mb = new MeshBuilder(4322);
                mb.Ico(new Vector3(0f, 0.016f, 0f), 1f, new Vector3(0.028f, 0.018f, 0.028f), Color.Lerp(Palette.Bark, Palette.Straw, 0.55f), 0.08f, Palette.Bark);
                mb.Ico(new Vector3(0f, 0.032f, 0f), 1f, new Vector3(0.022f, 0.003f, 0.022f), Palette.Bark, 0f);
                basketMesh = mb.ToMesh("WeirBasket");
            }
            if (trap == null) trap = Part(holder, "WeirTrap", trapMesh, box.SolidMaterial).transform;
            if (basket == null) basket = Part(holder, "WeirBasket", basketMesh, box.SolidMaterial).transform;
            if (fish.Count == 0)
                for (int i = 0; i < SimCore.WeirFishMax; i++) { var f = Part(holder, "WeirFish", fishMesh, box.SolidMaterial).transform; f.gameObject.SetActive(false); fish.Add(f); }
        }

        static GameObject Part(Transform parent, string name, Mesh m, Material mat)
        {
            var g = new GameObject(name) { hideFlags = HideFlags.DontSave };
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
    }
}
