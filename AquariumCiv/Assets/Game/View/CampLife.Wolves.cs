// #442 / #443 (docs/design/animation-specs.md B22, B23.b): the wolves at the rack, the bone spot and the ravens' kill in the people's day,
// on #694's kit (the visiting wolf lent by WolfView, drawn by DrawVisitor, its rules counted every frame: VisitorRuleBreaks must stay 0).
// B22.a the meat thief at dusk (the sim's theft: SimCore.WolfTheftScenePending), only at a rack that stands (camp and village: the town's
// racks go, owner 2026-12-01, #878). B22.b the answers (the thorn ring and the torch stake lit nightly, or the bone pile). B22.c the grey
// wolf at the bone spot at dusk. B23.b the answers to the ravens' kill (the drive-off and the carry home, or the walk home). The staged
// choices themselves are LifePlanner.WolfChoice's. B23.a (the trailing wolf) is WolfTrailView's.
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
        static bool IsWolfUse(CampUse u) => u >= CampUse.MeatThief && u <= CampUse.KillLeave;
        /// <summary>The wolf scenes that draw the visiting wolf (DrawVisitor).</summary>
        static bool WolfVisitUse(CampUse u) => u is CampUse.MeatThief or CampUse.GreyWolfScraps or CampUse.KillTake or CampUse.KillLeave;

        int thiefAnswersSeen = -1, killAnswersSeen = -1;
        long greyDay = long.MinValue;
        Transform wolfThings; readonly List<Transform> thornT = new(); Transform stakeT, flameT, bonesT, meatT;
        static Mesh thornMesh, stakeMesh, flameMesh, bonesMesh, meatMesh;

        // ---------------------------------------------------------------- tests and the readout
        public int Thefts { get; private set; }
        public int ThornRings { get; private set; }
        public int BonePiles { get; private set; }
        public int GreyVisits { get; private set; }
        public int KillTakes { get; private set; }
        public int KillLeaves { get; private set; }
        /// <summary>Thorn bundles drawn round the rack now; the torch stake drawn, and lit; the bone pile drawn.</summary>
        public int ThornsShown { get { int n = 0; foreach (var t in thornT) if (t != null && t.gameObject.activeSelf) n++; return n; } }
        public bool StakeShown => stakeT != null && stakeT.gameObject.activeSelf;
        public bool StakeLit => flameT != null && flameT.gameObject.activeSelf;
        public bool BonesShown => bonesT != null && bonesT.gameObject.activeSelf;
        public string WolvesWhy { get; private set; } = "";

        void ResetWolves() { thiefAnswersSeen = killAnswersSeen = -1; greyDay = long.MinValue; }

        void DestroyWolves()
        {
            if (wolfThings != null) Kill(wolfThings.gameObject);
            wolfThings = null; thornT.Clear(); stakeT = flameT = bonesT = meatT = null;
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
            if (thiefAnswersSeen < 0) thiefAnswersSeen = sim.ThiefAnswers;
            if (killAnswersSeen < 0) killAnswersSeen = sim.KillAnswers;
            // B22.b / B23.b: the answers play as soon as they are given (the choice scene's reaction first)
            if (sim.ThiefAnswers != thiefAnswersSeen && !ChoiceReacting())
            {
                thiefAnswersSeen = sim.ThiefAnswers;
                WolvesWhy = sim.WolfWayTaken == WolfWay.Chase ? TryThornRing(acts, time, false) ?? "the thorn ring" : TryBonePile(acts, time, false) ?? "the bone pile";
            }
            if (sim.KillAnswers != killAnswersSeen && !ChoiceReacting())
            {
                killAnswersSeen = sim.KillAnswers;
                WolvesWhy = TryKill(acts, time, false, sim.KillAnswerTaken) ?? (sim.KillAnswerTaken ? "the hunters drive the wolves off the kill" : "the hunters leave the kill");
            }
            if (OnlyCheats || WolfScenePlaying() || WolfView.HuntLent.Count > 0) return;
            float h = Hour;
            // B22.a: the theft plays at dusk (the sim made it while the Keeper watched)
            if (sim.WolfTheftScenePending && h >= 17.4f && h < 20.5f && !doneToday.Contains(CampUse.MeatThief))
            {
                doneToday.Add(CampUse.MeatThief);
                string r = TryThief(acts, time, false);
                WolvesWhy = r ?? "the meat thief";
                if (r == null) sim.AckWolfTheft();
            }
            // B22.c: the grey wolf at the bone spot at dusk, most evenings
            if (sim.GreyWolfAtBoneSpot && h >= WolfScraps.DuskFrom && h < WolfScraps.DuskTo && greyDay != now.day && Roll(CampUse.GreyWolfScraps) < Often)
            {
                greyDay = now.day;
                WolvesWhy = TryGreyWolf(acts, time, false) ?? "the grey wolf at the bones";
            }
        }

        bool ChoiceReacting() { var cv = ChoiceSceneView.Instance; return cv != null && cv.State == ChoiceSceneView.Phase.Reacting; }

        /// <summary>The rack the thief goes to: the fish rack as drawn (the camp's and the village's), else the hide frame. False in a town
        /// (the racks go, #878) or when no rack stands.</summary>
        bool ThiefRack(out Vector2 rack)
        {
            rack = default;
            if (sim == null || !sim.RackStands) return false;
            if (FishRackAt(out var mid, out _, out _)) { rack = mid; return true; }
            if (HideRackAt(out var hm, out _)) { rack = hm; return true; }
            return false;
        }

        List<float> AllPeople(IReadOnlyList<PersonActivity> acts) => PeoplePairs(acts, null);

        // ================================================================== B22.a the meat thief
        string TryThief(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!ThiefRack(out var rack)) return sim.RackStands ? "no rack drawn" : "a town: no rack (#878)";
            var g = sim.WolfGroundNow(); var fire = FireNow();
            var people = Pick(acts, fire, a => IsGrown(a), 3, force);
            if (people.Count == 0) return "nobody at the fire";
            // the hunter first (the one who sees it)
            people.Sort((x, y) => (JobOfKey(acts, y) == JobType.Hunter ? 1 : 0).CompareTo(JobOfKey(acts, x) == JobType.Hunter ? 1 : 0));
            var at = AtAll(people);
            if (force)
                for (int i = 0; i < at.Count; i++) if ((at[i] - fire).magnitude > 0.5f) at[i] = fire + Rotate(ToCam(fire), (i - 1) * 40f) * 0.32f; // the cheat: they sit by the fire first [est]
            var path = WolfScraps.Thief(g, rack.x, rack.y, DenNow().x, DenNow().y, PeoplePairs(acts, null));
            if (!path.ok) return path.why;
            if (meatStrips == 0) { meatStrips = CampGeo5.MaxStrips; meatDay = now.day; } // the strips the sim says were drying
            Add(WolfScenes.MeatThief(people, at, path, rack, fire, ToCam(fire), time, sim.WolfTheftWasHide));
            Thefts++;
            return null;
        }

        string JobOfKey(IReadOnlyList<PersonActivity> acts, int key) { foreach (var a in acts) if (a.who.Key == key) return planner.JobOf(a.who); return null; }

        // ================================================================== B22.b the answers
        string TryThornRing(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!ThiefRack(out var rack)) return "no rack to ring";
            var fire = FireNow();
            var who = Pick(acts, rack, a => IsGrown(a), 2, true);
            if (who.Count == 0) return "no grown-up to lay the thorns";
            var ringXZ = WolfScraps.ThornRing(fire.x, fire.y, rack.x, rack.y);
            var ring = new List<Vector2>(); foreach (var (x, z) in ringXZ) ring.Add(new Vector2(x, z));
            var st = WolfScraps.TorchStake(fire.x, fire.y, rack.x, rack.y);
            Add(WolfScenes.ThornRing(who, AtAll(who), rack, ring, new Vector2(st.x, st.z), fire, time));
            ThornRings++;
            return null;
        }

        string TryBonePile(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!sim.WolfBoneSpot(out float bx, out float bz)) return "no bone spot";
            var fire = FireNow();
            int elder = Nobody; float best = float.MaxValue;
            foreach (var a in acts)
                if (planner.StageOf(a.who) == LifeStage.Elder && !byKey.ContainsKey(a.who.Key) && At(a.who.Key) is Vector2 p && (p - fire).sqrMagnitude < best) { best = (p - fire).sqrMagnitude; elder = a.who.Key; }
            if (elder == Nobody) elder = Grown1(acts, fire, true);
            if (elder == Nobody) return "nobody to carry the scraps";
            Add(WolfScenes.BonePile(elder, At(elder).Value, new Vector2(bx, bz), fire, DenNow(), time));
            BonePiles++;
            return null;
        }

        // ================================================================== B22.c the grey wolf at the bone spot
        string TryGreyWolf(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!sim.WolfBoneSpot(out float px, out float pz)) return "no bone spot";
            var g = sim.WolfGroundNow(); var fire = FireNow(); var den = DenNow();
            var people = AllPeople(acts);
            if (!sim.GreyWolfSpot(people, out float lx, out float lz)) return "the grey wolf stays in the trees (no safe spot)";
            if (!WolfScraps.LieSpot(g, px, pz, lx, lz, den.x, den.y, people, out float x, out float z)) return "the grey wolf stays in the trees (no safe spot by the pile)";
            var lie = new Vector2(x, z); var pile = new Vector2(px, pz);
            var from = pile + Dir2(fire, pile) * 0.9f;
            if (!WolfRules.OnLand(g, from.x, from.y)) from = Vector2.Lerp(pile, den, 0.6f); // tester p9: not out of the pond
            // the watchers: those sitting at the fire (the cheat sits them there, on the wolf's side)
            var watchers = Pick(acts, fire, a => IsGrown(a), 3, force);
            int kid = Kid1(acts, fire, force, watchers);
            var at = AtAll(watchers);
            var way = Dir2(fire, lie);
            for (int i = 0; i < at.Count; i++) if (force || (at[i] - fire).magnitude > 0.5f) at[i] = fire + Rotate(way, (i - 1) * 45f + 20f) * 0.32f;
            Vector2 kidAt = default; int grown = Nobody; Vector2 grownAt = default;
            if (kid != Nobody)
            {
                kidAt = force || (At(kid).Value - fire).magnitude > 0.5f ? fire + Rotate(way, -12f) * 0.3f : At(kid).Value;
                float bd = 0.6f;
                for (int i = 0; i < watchers.Count; i++) { float d = (at[i] - kidAt).magnitude; if (d < bd) { bd = d; grown = watchers[i]; grownAt = at[i]; } }
                if (grown != Nobody) { int gi = watchers.IndexOf(grown); watchers.RemoveAt(gi); at.RemoveAt(gi); }
            }
            float year = Mathf.Clamp01((sim.State.month - sim.State.eco.wolfWayMonth) / 12f);
            float stay = force ? 14f : WolfScraps.StaySeconds(year);
            var s = WolfScenes.GreyWolf(from, pile, lie, watchers, at, kid, kidAt, grown, grownAt, stay, fire, time);
            Add(s);
            GreyVisits++;
            return null;
        }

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

        // ================================================================== during the scenes
        /// <summary>The thief's snap takes a strip off the rack; the grey wolf's watchers murmur.</summary>
        void StepWolfMoments(float time)
        {
            foreach (var s in scenes)
            {
                float u = time - s.t0;
                if (s.use == CampUse.MeatThief && s.kind == 0 && u >= s.a) { s.kind = 1; if (meatStrips > 0 && !sim.WolfTheftWasHide) meatStrips--; }
                if (s.use == CampUse.GreyWolfScraps && u >= 0f) ChatterView.Murmur(0.5f);
            }
        }

        // ================================================================== drawing: the thorn ring, the torch stake, the bone pile, the carried meat
        void DrawWolves(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            if (sim == null || planner == null) return;
            StepWolfMoments(time);
            if (wolfThings == null || wolfThings.parent != root)
            {
                if (wolfThings != null) Kill(wolfThings.gameObject);
                wolfThings = new GameObject("Wolf things") { hideFlags = HideFlags.DontSave }.transform;
                wolfThings.SetParent(root, false);
                thornT.Clear(); stakeT = flameT = bonesT = meatT = null;
            }
            bool eco = sim.EcologyOn && sim.WolvesPlaced;
            // the thorn ring and the stake: the chase path, round the rack as it stands (none in a town)
            int thorns = 0; bool stake = false; Vector2 rack = default;
            CampScene ringScene = null; foreach (var s in scenes) if (s.use == CampUse.ThornRing) ringScene = s;
            if (eco && ThiefRack(out rack) && (sim.WolfWayTaken == WolfWay.Chase || ringScene != null))
            {
                thorns = WolfScraps.ThornBundles; stake = true;
                if (ringScene != null)
                {
                    float u = time - ringScene.t0;
                    thorns = Mathf.Clamp(Mathf.FloorToInt((u - ringScene.a) / ringScene.b) + 1, 0, WolfScraps.ThornBundles);
                    stake = u >= ringScene.c;
                    rack = ringScene.p0;
                }
            }
            var fire = FireNow();
            var ringXZ = WolfScraps.ThornRing(fire.x, fire.y, rack.x, rack.y);
            while (thornT.Count < WolfScraps.ThornBundles) thornT.Add(MkThing("Thorn bundle", ThornMesh(), material));
            for (int i = 0; i < thornT.Count; i++)
            {
                bool on = i < thorns;
                thornT[i].gameObject.SetActive(on);
                if (!on) continue;
                var p = new Vector2(ringXZ[i].x, ringXZ[i].z);
                thornT[i].localPosition = new Vector3(p.x, groundAt(p.x, p.y), p.y);
                thornT[i].localRotation = Quaternion.Euler(0f, Mathf.Atan2(p.x - rack.x, p.y - rack.y) * Mathf.Rad2Deg + 90f, 0f);
            }
            if (stakeT == null) stakeT = MkThing("Torch stake", StakeMesh(), material);
            if (flameT == null) { flameT = MkThing("Torch flame", FlameMesh(), material); flameT.SetParent(stakeT, false); flameT.localPosition = new Vector3(0f, 0.105f, 0f); }
            stakeT.gameObject.SetActive(stake);
            if (stake)
            {
                var st = WolfScraps.TorchStake(fire.x, fire.y, rack.x, rack.y);
                stakeT.localPosition = new Vector3(st.x, groundAt(st.x, st.z), st.z);
                bool lit = WolfScraps.TorchLit(Hour);
                flameT.gameObject.SetActive(lit);
                if (lit) flameT.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(time * 11f) + 0.08f * Mathf.Sin(time * 17f));
            }
            // the bone pile: the scraps path (it shows from the tip of the bowl)
            CampScene pileScene = null; foreach (var s in scenes) if (s.use == CampUse.BonePile) pileScene = s;
            bool bones = eco && sim.WolfWayTaken == WolfWay.Scraps && (pileScene == null || time - pileScene.t0 >= pileScene.a);
            if (bonesT == null) bonesT = MkThing("Bone pile", BonesMesh(), material);
            bonesT.gameObject.SetActive(bones && sim.WolfBoneSpot(out _, out _));
            if (bonesT.gameObject.activeSelf && sim.WolfBoneSpot(out float bx, out float bz)) bonesT.localPosition = new Vector3(bx, groundAt(bx, bz), bz);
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

        /// <summary>The torch stake's warm light on the ground at night (the Glow shader's ground pool, as the drive-off's torch).</summary>
        void WolfGlows(System.Func<float, float, float> groundAt)
        {
            if (!StakeLit || stakeT == null) return;
            var p = stakeT.localPosition;
            GlowQuad(new Vector3(p.x, groundAt(p.x, p.z) + 0.004f, p.z), 0.45f, 4f, new Vector2(0.37f, 1f), new Color(1f, 0.62f, 0.3f) * 0.85f);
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

        /// <summary>A bundle of thorny branches lying on the ground (dark brown sticks crossed, a few spiky tips) [est].</summary>
        static Mesh ThornMesh()
        {
            if (thornMesh != null) return thornMesh;
            var mb = new MeshBuilder(4420);
            var bark = new Color(0.36f, 0.26f, 0.18f); var dark = new Color(0.26f, 0.2f, 0.14f);
            for (int i = 0; i < 4; i++)
                mb.Box(new Vector3(0f, 0.008f + i * 0.004f, 0f), new Vector3(0.1f, 0.006f, 0.006f), i % 2 == 0 ? bark : dark, Quaternion.Euler(0f, -30f + i * 20f, 6f * (i - 1.5f)));
            for (int i = 0; i < 6; i++)
                mb.Box(new Vector3(-0.04f + i * 0.016f, 0.02f, (i % 2 == 0 ? 0.01f : -0.01f)), new Vector3(0.003f, 0.016f, 0.003f), dark, Quaternion.Euler(i % 2 == 0 ? 30f : -30f, 0f, 0f));
            return thornMesh = Done(mb, "ThornBundle");
        }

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

        /// <summary>A small pile of pale bones [est: 0.07 u across].</summary>
        static Mesh BonesMesh()
        {
            if (bonesMesh != null) return bonesMesh;
            var mb = new MeshBuilder(4423);
            var bone = new Color(0.9f, 0.87f, 0.78f); var shade = new Color(0.8f, 0.76f, 0.66f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 67f;
                mb.Box(new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.014f, 0.005f + (i % 3) * 0.004f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.014f), new Vector3(0.045f, 0.006f, 0.006f), i % 2 == 0 ? bone : shade, Quaternion.Euler(0f, a, 8f * (i % 3 - 1)));
            }
            return bonesMesh = Done(mb, "BonePile");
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

        // ================================================================== the visiting wolf: the grey one's look, what it carries
        /// <summary>The wolf a scene lends: the grey wolf (id 0) for B22.c, else an adult of the pack.</summary>
        int LendFor(CampScene s) => s != null && s.kind == WolfScenes.GreyKind ? WolfPack.GreyWolf : LendId();

        static readonly Dictionary<QuadHeld, Mesh> wolfHeldMeshes = new();
        Transform wolfHeldT;
        static Mesh WolfHeldMesh(QuadHeld k)
        {
            if (k is QuadHeld.Stick or QuadHeld.Fish or QuadHeld.Hide) return HeldMesh(k);
            if (wolfHeldMeshes.TryGetValue(k, out var m) && m != null) return m;
            var mb = new MeshBuilder(4430 + (int)k);
            switch (k)
            {
                case QuadHeld.Strip: mb.Box(Vector3.zero, new Vector3(0.05f, 0.004f, 0.014f), new Color(0.45f, 0.24f, 0.16f), Quaternion.Euler(0f, 0f, -20f)); break; // a strip of dried meat hanging from the mouth
                case QuadHeld.Bone: mb.Box(Vector3.zero, new Vector3(0.045f, 0.006f, 0.006f), new Color(0.9f, 0.87f, 0.78f)); mb.Box(new Vector3(0.022f, 0f, 0f), new Vector3(0.008f, 0.01f, 0.01f), new Color(0.9f, 0.87f, 0.78f)); break;
                default: mb.Ico(Vector3.zero, 0.016f, new Vector3(1.3f, 0.8f, 1f), new Color(0.5f, 0.36f, 0.24f), 0.1f); break; // the leftovers bundle
            }
            m = mb.ToMesh("Wolf_Held_" + k); m.hideFlags = HideFlags.DontSave;
            return wolfHeldMeshes[k] = m;
        }

        /// <summary>DrawVisitor's: what the visiting wolf carries (the strip, a hide, the bone), at its muzzle.</summary>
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

        // ================================================================== cheats (SimDebugPanel's #442 / #443 blocks)
        string ForceWolf(CampUse use)
        {
            if (sim == null || planner == null) return "no camp yet";
            string ready = EnsureWolves();
            if (ready != null) return ready;
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.MeatThief: return TryThief(acts, time, true) ?? "a wolf slinks to the rack";
                case CampUse.GreyWolfScraps: return TryGreyWolf(acts, time, true) ?? "the grey wolf at the bone spot";
                case CampUse.ThornRing: return TryThornRing(acts, time, true) ?? "the thorn ring round the rack";
                case CampUse.BonePile: return TryBonePile(acts, time, true) ?? "the bone pile at the camp's edge";
            }
            return "not a wolf use: " + use;
        }

        /// <summary>#442 "Meat thief now": at dusk (the clock skips there), a theft in the sim and the scene at the rack.</summary>
        internal string CheatThief(SimCore sim)
        {
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (!sim.RackStands) return "a town: the racks are gone (#878), no thief";
            if (this.sim == null) this.sim = sim;
            string ready = EnsureWolves();
            if (ready != null) return ready;
            if (sim.MeatThiefStopped) return "the thief is stopped (the thorns, or a dog on guard)";
            bool skip = pv.ViewHour < 17.4f || pv.ViewHour >= 20f;
            if (skip) PeopleView.DebugSetHour(18f);
            if (!sim.DebugMeatThiefNow()) return "no theft (no wolves)";
            sim.AckWolfTheft();
            doneToday.Add(CampUse.MeatThief);
            Later(skip ? 3f : 0.2f, () => Force(CampUse.MeatThief));
            return "a theft: the wolf comes to the rack" + (skip ? " in a few seconds (skipped to dusk)" : "");
        }

        /// <summary>#442 "Grey wolf at the scraps now": the scraps path taken (the bone pile laid), at dusk, and the grey wolf comes.</summary>
        internal string CheatGreyWolf(SimCore sim)
        {
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (this.sim == null) this.sim = sim;
            string ready = EnsureWolves();
            if (ready != null) return ready;
            if (!sim.DebugScrapsPath()) return "no scraps path (no wolves)";
            thiefAnswersSeen = sim.ThiefAnswers; // no bone-pile scene: the pile is just there
            bool skip = pv.ViewHour < WolfScraps.DuskFrom || pv.ViewHour >= WolfScraps.DuskTo - 0.4f;
            if (skip) PeopleView.DebugSetHour(WolfScraps.DuskFrom + 0.3f);
            greyDay = pv.Now.day; // the cheat's visit is today's
            Later(skip ? 3f : 0.2f, () => Force(CampUse.GreyWolfScraps));
            return "the grey wolf comes to the bones" + (skip ? " in a few seconds (skipped to dusk)" : "");
        }

        public string WolvesStatus() => $"wolves at the camp (#442/#443): thefts {Thefts}, thorn rings {ThornRings}, bone piles {BonePiles}, grey visits {GreyVisits}, " +
                                        $"kill taken {KillTakes} / left {KillLeaves}; thorns {ThornsShown}, stake {(StakeShown ? StakeLit ? "lit" : "out" : "-")}, bones {(BonesShown ? "yes" : "-")}; " +
                                        $"visitor rule breaks {VisitorRuleBreaks}; {WolvesWhy}";
    }

    public static partial class CampCheats
    {
        static AquariumCiv.Sim.SimCore WolfSim => AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
        /// <summary>#442 "Meat thief now".</summary>
        public static string MeatThiefNow() => Camp == null ? "no PeopleView" : Camp.CheatThief(WolfSim);
        /// <summary>#442 "Grey wolf at the scraps now".</summary>
        public static string GreyWolfNow() => Camp == null ? "no PeopleView" : Camp.CheatGreyWolf(WolfSim);

        /// <summary>#442 "Thief choice now": dilemmas on, a theft first if none, and the thief's choice asked again now: staged in the box
        /// (the hunters with the torch and the thorns by the rack, the elder with the bowl at the bone spot).</summary>
        public static string ThiefChoiceNow()
        {
            var sim = WolfSim;
            if (sim == null || !sim.EcologyOn) return "no living land";
            if (!sim.RackStands) return "a town: the racks are gone (#878), no thief";
            if (!sim.WolvesPlaced) { sim.DebugReadyWolves(); if (sim.DebugPlaceWolves() < 0) return "no den spot for the wolves"; }
            if (!sim.Config.dilemmas) DilemmaCheats.Toggle(true);
            var d = sim.DebugThiefChoiceNow();
            return d != null ? "the thief's choice: chase them off, or leave them the scraps? (staged in the box)" : "the choice could not be raised (dilemmas off?)";
        }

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
