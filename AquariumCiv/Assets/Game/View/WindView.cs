using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #202: the mills' sails turn with the wind (<see cref="WindDrift"/>): some spells they stand still, some they drift round, some they go. Only
    /// sails are wind-driven in this box: the watermill's wheel is the stream's, and the festival's bunting is built into the chunks and hangs still.
    /// Each mill's sails are a mesh of their own, one draw call a mill, turned about the hub; <see cref="BoxView"/> leaves them out of its chunks.
    /// Debug: <see cref="DebugNext"/> holds the wind still, gentle or brisk.
    /// </summary>
    /// <remarks><see cref="BoxView"/> adds this itself, so every box that leaves its sails out has one. Runs after it, so sails go up in the frame their chunk does.</remarks>
    [RequireComponent(typeof(BoxView))]
    [DefaultExecutionOrder(100)]
    public class WindView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WindView Instance { get; private set; }

        /// <summary>The debug panel's held wind, negative when it blows by itself.</summary>
        public static float Held = -1f;

        const float SyncSeconds = 0.5f;

        sealed class Mill { public GameObject go; public float x, z, yaw, baseAngle, grow; public Era era; public int seed; public AquariumCiv.Sim.Settle.HouseSet set; }

        BoxView box;
        Transform root;
        readonly List<Mill> mills = new();
        readonly List<PieceData> found = new();
        /// <summary>#924: one sails mesh per era and lean (the C smock's sail frames are white), made once.</summary>
        readonly Mesh[] sailMeshes = new Mesh[4];
        float angle, nextSync;
        int builtAt = -1;

        /// <summary>The wind now (0 still, 1 brisk), how far the sails have gone (degrees), and how many mills have sails (tests, the debug panel).</summary>
        public float Wind { get; private set; }
        public float Angle => angle;
        public int Mills => mills.Count;

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (root != null) Destroy(root.gameObject);
            root = null;
            mills.Clear();
            for (int i = 0; i < sailMeshes.Length; i++) { if (sailMeshes[i] != null) Destroy(sailMeshes[i]); sailMeshes[i] = null; }
        }

        void LateUpdate()
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
            int seed = sim != null ? sim.State.seed : 1;
            Wind = Held >= 0f ? Held : WindDrift.At(seed, Time.unscaledTimeAsDouble);
            angle = Mathf.Repeat(angle + WindDrift.Degrees(Wind) * Time.unscaledDeltaTime, 360f);
            if (Time.unscaledTime >= nextSync || builtAt != box.ChunkBuilds)
            {
                nextSync = Time.unscaledTime + SyncSeconds;
                builtAt = box.ChunkBuilds;
                Sync();
            }
            foreach (var m in mills)
                if (m.go != null) Pose(m);
        }

        void Pose(Mill m)
        {
            var yaw = Quaternion.Euler(0f, m.yaw, 0f);
            var hub = m.era == Era.Town ? Pieces.TowerHub : Pieces.WindmillHub;
            m.go.transform.SetLocalPositionAndRotation(box.land.OnGround(m.x, m.z) + yaw * (hub * m.grow), yaw * Quaternion.Euler(0f, 0f, m.baseAngle - angle));
            m.go.transform.localScale = Vector3.one * m.grow;
        }

        /// <summary>The mills in the layout now: they come and go with the box, the years and the time-lapse.</summary>
        void Sync()
        {
            if (box == null || box.layout == null) return;
            found.Clear();
            foreach (var p in box.layout.pieces)
                if (p.kind == PieceKind.Windmill && p.era != Era.Camp) found.Add(p);
            while (mills.Count > found.Count)
            {
                var last = mills[mills.Count - 1];
                if (last.go != null) Destroy(last.go);
                mills.RemoveAt(mills.Count - 1);
            }
            for (int i = 0; i < found.Count; i++)
            {
                var p = found[i];
                if (i == mills.Count) mills.Add(new Mill());
                var m = mills[i];
                bool same = m.go != null && m.era == p.era && m.seed == p.seed && m.set == p.houseSet;
                m.x = p.x; m.z = p.z; m.yaw = p.yaw; m.era = p.era; m.seed = p.seed; m.set = p.houseSet;
                m.grow = Mathf.Max(0.02f, p.grow);
                m.baseAngle = p.seed * 37f * 0.13f;
                if (same) continue;
                if (m.go != null) Destroy(m.go);
                Make(m);
                Pose(m);
            }
        }

        void Make(Mill m)
        {
            if (root == null)
            {
                root = new GameObject("Sails") { hideFlags = HideFlags.DontSave }.transform;
                root.SetParent(transform, false);
            }
            m.go = new GameObject("Mill sails") { hideFlags = HideFlags.DontSave };
            m.go.transform.SetParent(root, false);
            m.go.AddComponent<MeshFilter>().sharedMesh = SailsFor(m.era == Era.Town, m.set);
            m.go.AddComponent<MeshRenderer>().sharedMaterial = box.SolidMaterial;
        }

        Mesh SailsFor(bool town, AquariumCiv.Sim.Settle.HouseSet set)
        {
            int i = (town ? 2 : 0) + (set == AquariumCiv.Sim.Settle.HouseSet.C ? 1 : 0);
            if (sailMeshes[i] != null) return sailMeshes[i];
            var mb = new MeshBuilder(7) { jitter = 0f };
            Pieces.MillSails(mb, town, set); // #924: about the hub (the origin), at rest; Pose turns it about its local z
            var mesh = mb.ToMesh((town ? "SmockSails" : "PostSails") + set);
            mesh.hideFlags = HideFlags.DontSave;
            return sailMeshes[i] = mesh;
        }

        // ---------------- debug ----------------
        public static string Status() => Instance == null ? "wind: off" : $"wind: {Instance.Wind:0.00}{(Held >= 0f ? " (held)" : "")}, {Instance.Mills} mills, sails {WindDrift.Degrees(Instance.Wind):0} deg/s";

        /// <summary>Debug: round the winds: by itself, still, gentle, brisk.</summary>
        public static string DebugNext()
        {
            Held = Held < 0f ? 0f : Held < WindDrift.Gentle ? WindDrift.Gentle : Held < WindDrift.Brisk ? WindDrift.Brisk : -1f;
            return Status();
        }
    }
}
