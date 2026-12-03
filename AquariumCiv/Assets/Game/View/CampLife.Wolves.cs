// #443 (docs/design/animation-specs.md B23.b): the answers to the ravens' kill in the people's day (the drive-off and the carry home, or the
// walk home), on #694's kit (the visiting wolf lent by WolfView, drawn by DrawVisitor, its rules counted every frame: VisitorRuleBreaks must
// stay 0). The staged choice itself is LifePlanner.WolfChoice's. B23.a (the trailing wolf) is WolfTrailView's. #442's meat thief at the
// rack, its thorn ring and torch stake, the bone pile and the grey wolf at the scraps (B22) were cut 2026-12-03 (owner): the torch stake's
// and its flame's meshes stay here for #446's pen fence.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        /// <summary>The wolf scenes that draw the visiting wolf (DrawVisitor).</summary>
        static bool WolfVisitUse(CampUse u) => u is CampUse.KillTake or CampUse.KillLeave;

        int killAnswersSeen = -1;
        Transform wolfThings; Transform meatT;
        static Mesh stakeMesh, flameMesh, meatMesh;

        // ---------------------------------------------------------------- tests and the readout
        public int KillTakes { get; private set; }
        public int KillLeaves { get; private set; }
        public string WolvesWhy { get; private set; } = "";

        void ResetWolves() { killAnswersSeen = -1; }

        void DestroyWolves()
        {
            if (wolfThings != null) Kill(wolfThings.gameObject);
            wolfThings = null; meatT = null;
            if (wolfHeldT != null) Kill(wolfHeldT.gameObject);
            wolfHeldT = null;
        }

        Vector2 FireNow() => sim != null ? new Vector2(sim.WolfGroundNow().fireX, sim.WolfGroundNow().fireZ) : meals != null && meals.HasFire ? meals.Fire : Vector2.zero;
        Vector2 DenNow() => sim != null && sim.WolfDen >= 0 ? new Vector2(SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen)) : FireNow() + Vector2.up * 2f;

        // ================================================================== B21.b the stick at the eyes (#441, polish-p9 Pass 2)
        /// <summary>The thrower walks from where they stand to <paramref name="stand"/> by the fire, faces it and stands there until
        /// <see cref="StickDone"/> or <paramref name="hold"/> seconds (WolfNightView lays the throw over the pose once they are there).
        /// The clip showed the stick flying in from off screen: the thrower stood 1.01 u off, by a tent under the front glass rim.
        /// False: a scene already has them.</summary>
        public bool StickWalk(int key, Vector2 stand, Vector2 fire, float hold)
        {
            if (byKey.ContainsKey(key)) return false;
            var s = new CampScene(CampUse.StickThrow, clock, fire) { holdFocus = true };
            int m = s.Add(key);
            s.Part(m, 0f, hold, stand, fire, DollStyle.Stand, speed: 0.3f);
            forcing = true;
            try { Add(s); } finally { forcing = false; }
            return byKey.ContainsKey(key);
        }

        /// <summary>The throw is over: the thrower's scene ends now (their plan takes them back).</summary>
        public void StickDone(int key)
        {
            if (!byKey.TryGetValue(key, out var s) || s.use != CampUse.StickThrow) return;
            int m = s.IndexOf(key);
            if (m >= 0) foreach (var p in s.parts[m]) p.to = Mathf.Max(p.from, Mathf.Min(p.to, clock - s.t0));
        }

        // ================================================================== each frame (every era)
        void StepWolves(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (sim == null || planner == null || !sim.EcologyOn || !sim.WolvesPlaced) return;
            if (killAnswersSeen < 0) killAnswersSeen = sim.KillAnswers;
            // B23.b: the answer plays as soon as it is given (the choice scene's reaction first)
            if (sim.KillAnswers != killAnswersSeen && !ChoiceReacting())
            {
                killAnswersSeen = sim.KillAnswers;
                WolvesWhy = TryKill(acts, time, false, sim.KillAnswerTaken) ?? (sim.KillAnswerTaken ? "the hunters drive the wolves off the kill" : "the hunters leave the kill");
            }
        }

        bool ChoiceReacting() { var cv = ChoiceSceneView.Instance; return cv != null && cv.State == ChoiceSceneView.Phase.Reacting; }

        List<float> AllPeople(IReadOnlyList<PersonActivity> acts) => PeoplePairs(acts, null);

        // ================================================================== B23.b the ravens' kill: the answers
        string TryKill(IReadOnlyList<PersonActivity> acts, float time, bool force, bool take)
        {
            var k = sim.KillAnswered;
            var phv = PackHuntView.Instance;
            if (k == null || phv == null) return "no kill";
            var kill = phv.KillSpot(sim, k);
            var fire = FireNow(); var den = DenNow();
            var who = Pick(acts, fire, a => IsGrown(a) && planner.JobOf(a.who) == JobType.Hunter, 3, true);
            if (who.Count < 2) foreach (int x in Pick(acts, fire, a => IsGrown(a), 3 - who.Count, true, who)) who.Add(x);
            if (who.Count == 0) return "no hunters";
            var at = AtAll(who);
            var wolf = kill + Dir2(kill, den) * 0.12f;
            if (take)
            {
                var from = new List<float>(); foreach (var p in at) { from.Add(p.x); from.Add(p.y); }
                var plan = WolfScraps.TakeIt(sim.WolfGroundNow(), wolf.x, wolf.y, from, den.x, den.y);
                if (!plan.ok) return plan.why;
                var ts = WolfScenes.KillTake(who, at, plan, kill, fire, time);
                // #447: a grown dog in the camp barks at the wolf as the hunters shout it off (from where the dog is; quieter with the distance)
                var dog = FirstDog(DogStage.Grown, true);
                if (dog != null) for (int b = 0; b < 2; b++) ts.Sound(ts.a + 0.1f + b * DogGeo.BarkEvery, WildSound.Bark, DogNow(dog));
                Add(ts);
                KillTakes++;
            }
            else
            {
                var edge = kill + Dir2(kill, fire) * Mathf.Min(1.1f, (kill - fire).magnitude * 0.5f);
                Add(WolfScenes.KillLeave(who, at, edge, kill, wolf, fire, time));
                KillLeaves++;
            }
            return null;
        }

        // ================================================================== drawing: the meat on the pole
        void DrawWolves(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            if (sim == null || planner == null) return;
            if (wolfThings == null || wolfThings.parent != root)
            {
                if (wolfThings != null) Kill(wolfThings.gameObject);
                wolfThings = new GameObject("Wolf things") { hideFlags = HideFlags.DontSave }.transform;
                wolfThings.SetParent(root, false);
                meatT = null;
            }
            // B23.b: the meat on the pole between the two carriers
            CampScene take = null; foreach (var s in scenes) if (s.use == CampUse.KillTake) take = s;
            if (meatT == null) meatT = MkThing("Meat on the pole", MeatMesh(), material);
            bool meat = false;
            if (take != null && take.Count >= 2)
            {
                float u = time - take.t0;
                var v0 = pv.ViewOf(take.keys[0]); var v1 = pv.ViewOf(take.keys[1]);
                if (u >= take.c && u < take.d + 0.3f && v0 != null && v1 != null)
                {
                    var a = wolfThings.InverseTransformPoint(v0.transform.position); var b = wolfThings.InverseTransformPoint(v1.transform.position);
                    var mid = (a + b) * 0.5f;
                    meatT.localPosition = mid + Vector3.up * 0.075f;
                    meatT.localRotation = Quaternion.Euler(0f, Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg, 0f);
                    meat = true;
                }
                else if (u >= take.b && u < take.c)
                {   // being tied at the kill
                    meatT.localPosition = new Vector3(take.p0.x, groundAt(take.p0.x, take.p0.y) + 0.012f, take.p0.y);
                    meat = true;
                }
            }
            meatT.gameObject.SetActive(meat);
        }

        Transform MkThing(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(wolfThings, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
            go.SetActive(false);
            return go.transform;
        }

        static Mesh Done(MeshBuilder mb, string name) { var m = mb.ToMesh(name); m.hideFlags = HideFlags.DontSave; return m; }

        /// <summary>The torch stake (#446's pen fence; first #442's at the rack).</summary>
        static Mesh StakeMesh()
        {
            if (stakeMesh != null) return stakeMesh;
            var mb = new MeshBuilder(4421);
            mb.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.008f, 0.1f, 0.008f), new Color(0.42f, 0.3f, 0.2f));
            mb.Box(new Vector3(0f, 0.098f, 0f), new Vector3(0.014f, 0.012f, 0.014f), new Color(0.25f, 0.18f, 0.12f)); // the bound head
            return stakeMesh = Done(mb, "TorchStake");
        }

        static Mesh FlameMesh()
        {
            if (flameMesh != null) return flameMesh;
            var mb = new MeshBuilder(4422) { jitter = 0f };
            mb.Ico(new Vector3(0f, 0.008f, 0f), 0.011f, new Vector3(1f, 1.6f, 1f), Palette.Ember, 0.1f);
            mb.Ico(new Vector3(0f, 0.012f, 0f), 0.006f, new Vector3(1f, 1.5f, 1f), new Color(1f, 0.86f, 0.45f), 0.1f);
            return flameMesh = Done(mb, "TorchFlame");
        }

        /// <summary>The meat wrapped for the pole (a brown bundle; no blood) [est].</summary>
        static Mesh MeatMesh()
        {
            if (meatMesh != null) return meatMesh;
            var mb = new MeshBuilder(4424);
            mb.Ico(Vector3.zero, 0.03f, new Vector3(0.9f, 0.75f, 1.5f), new Color(0.5f, 0.36f, 0.24f), 0.1f);
            mb.Box(new Vector3(0f, 0f, 0f), new Vector3(0.062f, 0.004f, 0.004f), new Color(0.32f, 0.24f, 0.16f), Quaternion.Euler(0f, 90f, 0f)); // a tie
            return meatMesh = Done(mb, "PoleMeat");
        }

        // ================================================================== the visiting wolf: what it carries

        static readonly Dictionary<QuadHeld, Mesh> wolfHeldMeshes = new();
        Transform wolfHeldT;
        static Mesh WolfHeldMesh(QuadHeld k)
        {
            if (k is QuadHeld.Stick or QuadHeld.Fish or QuadHeld.Hide) return HeldMesh(k);
            if (wolfHeldMeshes.TryGetValue(k, out var m) && m != null) return m;
            var mb = new MeshBuilder(4430 + (int)k);
            mb.Ico(Vector3.zero, 0.016f, new Vector3(1.3f, 0.8f, 1f), new Color(0.5f, 0.36f, 0.24f), 0.1f); // the leftovers bundle
            m = mb.ToMesh("Wolf_Held_" + k); m.hideFlags = HideFlags.DontSave;
            return wolfHeldMeshes[k] = m;
        }

        /// <summary>DrawVisitor's: what the visiting wolf carries (the hunters' leftovers bundle), at its muzzle.</summary>
        void DrawVisitorHeld(Transform holder, Material material, QuadHeld held)
        {
            if (held == QuadHeld.None || wolfDoll?.go == null || !wolfDoll.go.activeSelf) { if (wolfHeldT != null) wolfHeldT.gameObject.SetActive(false); return; }
            if (wolfHeldT == null || wolfHeldT.parent != holder) wolfHeldT = MkHeld(holder, material, "Wolf's mouthful");
            wolfHeldT.GetComponent<MeshFilter>().sharedMesh = WolfHeldMesh(held);
            wolfHeldT.position = wolfDoll.MuzzleWorld + Vector3.down * 0.008f;
            wolfHeldT.rotation = Quaternion.Euler(0f, wYaw + 90f, 0f);
            wolfHeldT.localScale = Vector3.one * 1.5f; // [est] read at phone scale
            wolfHeldT.gameObject.SetActive(true);
        }

        public string WolvesStatus() => $"wolves at the camp (#443): kill taken {KillTakes} / left {KillLeaves}; visitor rule breaks {VisitorRuleBreaks}; {WolvesWhy}";
    }

    public static partial class CampCheats
    {
        static AquariumCiv.Sim.SimCore WolfSim => AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
        /// <summary>#443 "Ravens' kill now": by day, the pack's hunt plays with a kill behind the cover and the ravens (else a kill in the sim,
        /// the ravens already there), then the kill's choice is asked: staged with the hunters ready at the camp's edge.</summary>
        public static string RavensKillNow()
        {
            var sim = WolfSim; var pv = PeopleView.Find();
            if (sim == null || !sim.EcologyOn || pv == null) return "no living land";
            if (!sim.WolvesPlaced) { sim.DebugReadyWolves(); if (sim.DebugPlaceWolves() < 0) return "no den spot for the wolves"; }
            if (!sim.Config.dilemmas) DilemmaCheats.Toggle(true);
            if (!sim.DeerToSpareForWolves) sim.DebugPlaceNearCamp(AquariumCiv.Sim.Eco.LifeSpecies.Deer);
            var phv = PackHuntView.Instance;
            string hunt = phv != null ? phv.DebugHuntNow(true) : "no pack hunt view";
            float wait = 1f;
            if (phv != null && phv.Playing && phv.PlanNow != null) wait = phv.PlanNow.tRavens + 4f;
            else if (sim.DebugWolfKillNow() == null) return "no kill: " + hunt;
            Later(wait, () => sim.DebugRaiseLifeChoice(AquariumCiv.Sim.LifeChoices.Kill) != null ? "the kill's choice is open" : "the kill's choice could not be raised");
            return $"{hunt}; the kill's choice in {wait:0} s";
        }
    }
}
