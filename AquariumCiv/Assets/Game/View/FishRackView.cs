using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #543: the camp's fish rack by the fire, drawn from <see cref="LifePlanner.TryGetFishRack"/>: a slim rack with the fish hung from it by
    /// their tails, fresh ones silver-blue and dry ones brown, one more every moment a hanger's beat goes on and one fewer as the dry ones come
    /// down. This view also runs the chain: it calls <see cref="LifePlanner.ResolveFishChain"/> every frame (hangs and take-downs whose time has
    /// come move their fish in the sim; catches are counted by <see cref="FishingView"/>). The rack stands once the pond can be fished (or fish
    /// are already on it) and goes with the camp. Code-built in a mesh of its own (<see cref="FishRackPieces"/>), rebuilt only when what hangs
    /// on it changes. One rack: #429's smoke goes up from this one (B16.c): a small smoky fire under it (<see cref="FishRackPieces.SmokeFire"/>) and a grey
    /// <c>Steam</c> puff every <see cref="RackSmokeBeats.PuffEvery"/> s while fish hang on it (or the cheat smokes it). The rack is the camp's
    /// (<c>LifePlanner.FishRackOn</c>): a town has none, so neither the smoke nor the fan assume one there.
    /// </summary>
    [DefaultExecutionOrder(6)]
    public sealed class FishRackView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static FishRackView Instance { get; private set; }

        BoxView box;
        PeopleView people;
        Transform holder, rootSeen;
        GameObject rack;
        int key;
        Mesh mesh;

        /// <summary>#429: the smoke's clock, the cheat's smoking until (that clock), and the puffs sent up (tests).</summary>
        float smokeClock, smokeUntil = -1f;
        public int SmokePuffs { get; private set; }
        /// <summary>#429: is the rack smoking now (fish on it, or the cheat)?</summary>
        public bool Smoking { get; private set; }

        /// <summary>What the rack shows now (tests).</summary>
        public int FreshShown { get; private set; }
        public int DryShown { get; private set; }
        public bool Visible => rack != null && rack.activeSelf;
        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;
        PeopleView People => people != null ? people : people = PeopleView.Find();

        public static FishRackView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<FishRackView>();
            return v != null ? v : b.gameObject.AddComponent<FishRackView>();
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
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (holder != null) Destroy(holder.gameObject);
            if (mesh != null) Destroy(mesh);
            holder = null; rack = null; mesh = null; key = 0;
        }

        void Update()
        {
            var sim = Sim;
            var pv = People;
            if (sim == null || !sim.EcologyOn || box == null || box.Root == null || pv == null || pv.Planner == null) { Hide("no sim"); return; }
            if (rootSeen != box.Root) { holder = null; rack = null; key = 0; rootSeen = box.Root; }
            var planner = pv.Planner;
            if (!ReplayGate.Active) // #669: a replay moves nothing in the sim
            {
                planner.ResolveFishChain(pv.Now);
                planner.ResolveEggGathers(pv.Now); // #574: the egg gather's take is settled here, once per gather (same per-frame hook)
            }
            if (planner.RackMoveCovers(RackKind.Fish, pv.Now)) { Hide("rack move"); return; } // #700 (B27): the take-down and set-up beat draws it (RackMoveView)
            if (planner.SmokehouseChimney(out float chx, out float chz, out float chh)) { Hide("the smokehouse"); ChimneySmoke(sim, chx, chz, chh); return; } // #878
            if (!planner.TryGetFishRack(pv.Now, out var look)) { Hide("no rack"); return; }
            // #692 p5 retakes (the rack popped out of view while the last fish went to the pile, and back once they lay on it): a rack that has
            // stood stays standing, empty, for as long as the camp keeps it
            bool wanted = sim.FishingWater || look.Fish > 0 || sim.FishInBasket > 0 || sim.FishInPile > 0 || sim.ThingSince("rack") >= 0;
            if (!wanted) { Hide("not wanted"); return; }
            if (!ReplayGate.Shows(sim.ThingSince("rack"))) { Hide("replay"); return; } // #669: not built yet in the replayed month
            int k = 17;
            k = k * 31 + look.fresh; k = k * 31 + look.dry;
            k = k * 31 + Mathf.RoundToInt(look.x * 200f); k = k * 31 + Mathf.RoundToInt(look.z * 200f);
            if (rack == null || k != key)
            {
                if (rack != null) Destroy(rack);
                if (mesh != null) Destroy(mesh);
                rack = Build(look);
                key = k;
            }
            rack.SetActive(true);
            HideWhy = null;
            Smoke(look);
            if (!ReplayGate.Active) sim.NoteThing("rack"); // #669: the month it was first seen standing
            FreshShown = look.fresh; DryShown = look.dry;
        }

        /// <summary>#692 p5 retakes: why the rack is hidden now (null: shown), for probes.</summary>
        public string HideWhy { get; private set; }

        /// <summary>#429 (B16.c): a grey puff up from the fire under the rack every 0.8 s while fish hang on it (or the cheat's 30 s).</summary>
        void Smoke(in LifePlanner.FishRackLook look)
        {
            float was = smokeClock;
            smokeClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Smoking = look.Fish > 0 || smokeClock < smokeUntil;
            if (!Smoking) return;
            int n = RackSmokeBeats.PuffsBetween(was, smokeClock);
            if (n <= 0) return;
            var at = box.Root.TransformPoint(box.land.OnGround(look.x, look.z) + Vector3.up * FishRackPieces.SmokeFireTop);
            var o = PuffOptions.Default;
            for (int i = 0; i < Mathf.Min(n, 2); i++) { SmokePuffs++; if (HitFx.Enabled) HitFx.Puff(PuffKind.Steam, at, Vector3.up, RackSmokeBeats.PuffScale, o); }
        }

        /// <summary>#878 (B91.10): in a town with its smokehouse the fish hang inside: the same grey puffs rise from its chimney top while fish
        /// hang there (or the cheat smokes it), and no rack is drawn.</summary>
        void ChimneySmoke(SimCore sim, float x, float z, float h)
        {
            float was = smokeClock;
            smokeClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Smoking = sim.FishOnRack > 0 || smokeClock < smokeUntil || Time.unscaledTime < thickUntil || Time.unscaledTime < litUntil;
            ChimneySmoking = Smoking;
            if (Time.unscaledTime < thickUntil) smokeClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f); // B91 a.5: twice the puffs after the hearth is fed
            if (!Smoking) return;
            int n = RackSmokeBeats.PuffsBetween(was, smokeClock);
            if (n <= 0) return;
            var at = box.Root.TransformPoint(box.land.OnGround(x, z) + Vector3.up * h);
            var o = PuffOptions.Default;
            for (int i = 0; i < Mathf.Min(n, 2); i++) { SmokePuffs++; if (HitFx.Enabled) HitFx.Puff(PuffKind.Steam, at, Vector3.up, RackSmokeBeats.PuffScale, o); }
        }

        static float thickUntil = -1f, litUntil = -1f;
        /// <summary>#878 round 2: the hearth is lit for <paramref name="seconds"/> more: a smokehouse beat about the smoke (the rods hung, the
        /// hearth fed, the plume watched...) keeps the chimney smoking while it plays, even when the rack inside is empty (its cheat).</summary>
        public static void KeepChimneyLit(float seconds) => litUntil = Mathf.Max(litUntil, Time.unscaledTime + seconds);

        /// <summary>#878 (B91 a.5): the chimney's smoke thickens (twice the puffs) for <paramref name="seconds"/> after the hearth is fed.</summary>
        public static void ThickenChimney(float seconds) => thickUntil = Mathf.Max(thickUntil, Time.unscaledTime + seconds);

        /// <summary>#878: the smokehouse's chimney is smoking now (tests, the debug panel).</summary>
        public bool ChimneySmoking { get; private set; }

        void Hide(string why)
        {
            HideWhy = why;
            Smoking = false; ChimneySmoking = false;
            if (rack != null) rack.SetActive(false);
            FreshShown = DryShown = 0;
        }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Fish rack") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        GameObject Build(in LifePlanner.FishRackLook look)
        {
            var mb = new MeshBuilder(box.seed + 543) { jitter = 0f };
            float yaw = Mathf.Atan2(look.dirX, look.dirZ) * Mathf.Rad2Deg; // local +z runs along the bar
            var centre = box.land.OnGround(look.x, look.z);
            mb.M = Matrix4x4.TRS(centre, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            int n = look.Fish;
            FishRackPieces.Rack(mb, n);
            FishRackPieces.SmokeFire(mb); // #429 (B16.c): the small smoky fire under it
            for (int i = 0; i < n; i++) FishRackPieces.HangingFish(mb, FishRackPieces.HangPoint(i), i < look.dry, i + 1);
            mb.M = Matrix4x4.identity;
            mesh = mb.ToMesh("FishRack");
            mesh.hideFlags = HideFlags.DontSave;
            var go = new GameObject("FishRack") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Holder(), false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = box.SolidMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        // ---------------------------------------------------------------- debug (SliceDebugPanel's #543 block)
        /// <summary>"Fill fish basket": six fish in the basket and one grown-up walks it to the rack and hangs them up.</summary>
        public static string DebugFillBasket()
        {
            var pv = PeopleView.Find();
            if (pv == null || pv.Planner == null) return "no PeopleView";
            int n = pv.Planner.DebugFillBasketNow(pv.Now);
            return n < 0 ? "no fish rack (camp on a living land only) or nobody free" : $"{n} fish in the basket: someone hangs them on the rack";
        }

        /// <summary>"Fish on the rack": six dry fish hang on the rack and one grown-up takes them down and carries them to the pile.</summary>
        public static string DebugRack()
        {
            var pv = PeopleView.Find();
            if (pv == null || pv.Planner == null) return "no PeopleView";
            int n = pv.Planner.DebugRackNow(pv.Now);
            return n < 0 ? "no fish rack (camp on a living land only) or nobody free" : $"{n} dry fish on the rack: someone takes them down to the pile";
        }

        /// <summary>#429 (B16.c) "Smoke the rack now": the rack smokes for 30 s, and six fish in the basket go up on it: a grown-up hangs them one at
        /// a time and fans the smoke under it (the hang beat, <see cref="RackSmokeBeats.HangAndFan"/>).</summary>
        public static string DebugSmoke()
        {
            var rv = Instance;
            var pv = PeopleView.Find();
            if (rv == null || pv == null || pv.Planner == null) return "no fish rack";
            rv.smokeUntil = rv.smokeClock + 30f;
            int n = pv.Planner.DebugFillBasketNow(pv.Now);
            return n < 0 ? "no fish rack (a camp on a living land only) or nobody free" : $"the rack smokes; {n} fish to hang, then the smoke is fanned";
        }

        /// <summary>"Dried fish to pile": the pile holds nine dried fish at once.</summary>
        public static string DebugToPile()
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.Sim : null;
            if (sim == null || !sim.EcologyOn) return "no living land";
            return $"{sim.DebugFishToPile(9)} dried fish on the pile";
        }
    }
}
