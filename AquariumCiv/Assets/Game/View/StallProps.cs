using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AquariumCiv.View
{
    /// <summary>
    /// #154: what's on the town's stalls: produce, goods and loaves, from <see cref="TownStalls"/> (what the sim already has, no new
    /// economy). A set of its own like <see cref="StashProps"/>: the stall in the layout is the bare counter, and this draws the goods on
    /// it, one shared mesh per stock, so a change of stock doesn't rebuild the land. Stalls are taken in a stable order (their seeds).
    /// </summary>
    public class StallProps : MonoBehaviour
    {
        /// <summary>Real seconds between looks at the stock: it changes by the game month.</summary>
        const float CheckSeconds = 0.5f;

        BoxView box;
        Transform root;
        float nextCheck;
        readonly List<PieceData> stalls = new();
        readonly List<(MeshFilter f, MeshRenderer r)> shown = new();
        readonly Dictionary<int, Mesh> meshes = new();

        /// <summary>How many stalls stand, how many carry anything, and the fullest one's level (tests).</summary>
        public int StallCount => stalls.Count;
        /// <summary>#862: is stall i's counter bare now (CampLife.StallBare: before the stallholder sets out, after the packing up)?</summary>
        public static System.Func<int, bool> Bare;
        /// <summary>#862: the "Stalls" stock cheat shows the stock whatever the hour (its counters are never bare after it).</summary>
        public static bool ShowStock;
        public int Stocked { get; private set; }
        public int FullestLevel { get; private set; }
        /// <summary>The level of each stall, in order (tests, the debug panel).</summary>
        public readonly List<int> Levels = new();

        void OnEnable() => box = GetComponent<BoxView>();

        void OnDisable()
        {
            if (root != null) Kill(root.gameObject);
            foreach (var m in meshes.Values) Kill(m);
            meshes.Clear();
            shown.Clear();
            root = null;
        }

        static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        public void Sync(SimCore sim)
        {
            if (box == null || box.Root == null || sim == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckSeconds;
            Refresh(sim);
        }

        /// <summary>Reads the stock and the stalls now.</summary>
        public void Refresh(SimCore sim)
        {
            if (box == null || box.layout == null) return;
            stalls.Clear();
            foreach (var p in box.layout.pieces) if (p.kind == PieceKind.Stall && p.era >= Era.Town) stalls.Add(p);
            stalls.Sort((a, b) => a.seed.CompareTo(b.seed));
            if (root == null)
            {
                root = new GameObject("Stalls") { hideFlags = HideFlags.DontSave }.transform;
                root.SetParent(transform, false);
            }
            while (shown.Count < stalls.Count)
            {
                var go = new GameObject("StallGoods") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root, false);
                var f = go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = box.SolidMaterial;
                r.shadowCastingMode = ShadowCastingMode.On;
                shown.Add((f, r));
            }
            Stocked = FullestLevel = 0;
            Levels.Clear();
            for (int i = 0; i < shown.Count; i++)
            {
                var (f, r) = shown[i];
                bool on = i < stalls.Count;
                var stock = on ? TownStalls.StockFor(sim, i, stalls.Count) : default;
                on = on && !stock.Empty && !(Bare != null && !ShowStock && Bare(i)); // #862: bare before the setting out and after the packing up
                if (i < stalls.Count) Levels.Add(stock.Level);
                if (f.gameObject.activeSelf != on) f.gameObject.SetActive(on);
                if (!on) continue;
                Stocked++;
                FullestLevel = Mathf.Max(FullestLevel, stock.Level);
                var p = stalls[i];
                f.transform.SetLocalPositionAndRotation(box.land.OnGround(p.x, p.z), Quaternion.Euler(0f, p.yaw, 0f));
                f.transform.localScale = Vector3.one * Mathf.Max(0.02f, p.grow);
                f.sharedMesh = MeshFor(stock);
            }
        }

        Mesh MeshFor(StallStock s)
        {
            int key = s.produce + s.goods * 4 + s.bread * 16;
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(154 + key) { jitter = 0.01f };
            Goods(mb, s);
            m = mb.ToMesh("StallGoods");
            m.hideFlags = HideFlags.DontSave;
            return meshes[key] = m;
        }

        /// <summary>What's on the counter by the stock (#154), drawn by <see cref="Pieces.StallGoods"/> (#922: the level crates at the
        /// front corners, clear of the shopper's spot).</summary>
        static void Goods(MeshBuilder mb, StallStock s) => Pieces.StallGoods(mb, s.produce, s.goods, s.bread);

        static int debugStep;

        /// <summary>Debug (#154): the stalls round empty, half and full, by setting food and wood.</summary>
        public static string DebugStock(string how = null)
        {
            var sim = Game.GameClock.Instance != null ? Game.GameClock.Instance.ActiveSim : null;
            var v = FindAnyObjectByType<StallProps>();
            if (sim == null || v == null) return "no stalls";
            how ??= new[] { "empty", "half", "full" }[debugStep++ % 3];
            TownStalls.DebugStock(how, sim.State.population, out float food, out float wood);
            sim.State.food = food;
            sim.State.wood = wood;
            ShowStock = true; // #862
            v.Refresh(sim);
            return $"stalls {how}: {string.Join(" ", v.Levels)}";
        }
    }
}
