// #430 (docs/design/animation-specs.md B17, signed off 2026-12-01): CampLife's side of the small scenes for berries and rabbits. Which
// scene starts and when (B17.b the songbird at a bush being picked, by day; B17.c the drying mat's spread in late summer and its sack in
// autumn, the camp and the village only: owner 2026-12-01, no mat in the town, #878; B17.d the snare set at dusk where the Keeper has
// placed rabbits and checked the next morning), the cheats, and what they leave, drawn here: the songbird, the hide mat and its purple
// patch (darker by the day), the stake and loop. The rules: Life/BerryRabbitLife.cs; the timelines: View/Beats/BerryRabbitScenes.cs.
// View-only and not saved [est] (a reload clears the stake and the mat's cheat state); a snare's catch is settled in the sim at once
// (SimCore.HuntCatch: the floor, a hide, the catch day).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsBerryUse(CampUse u) => u >= CampUse.SongbirdShoo && u <= CampUse.SnareCheck;
        const int ThingMat = 4301, ThingSnare = 4302, ThingBushBase = 43000;
        /// <summary>B17.c: under the cheat the patch darkens over this many seconds (the days it takes, shown at once) [est].</summary>
        public const float CheatDrySeconds = 40f;

        // ---- B17.c the mat
        Vector2? matAt; long matAtDay = long.MinValue, matSackedDay = long.MinValue;
        bool matCheat; float matCheatAt; float matDark;
        // ---- B17.d the snare
        Vector2? snareAt; bool snareArmed; long snareArmedDay = long.MinValue, snareCheckedDay = long.MinValue;
        /// <summary>The next "Check the snare now" finds a rabbit (it alternates, so the cheat shows both; the floor still holds).</summary>
        public static bool ForceSnareCatch = true;
        readonly List<Transform> berryPool = new();
        readonly Dictionary<int, Mesh> berryMeshes = new();

        void ResetBerries()
        {
            matAt = null; matAtDay = matSackedDay = long.MinValue; matCheat = false; matDark = 0f;
            snareAt = null; snareArmed = false; snareArmedDay = snareCheckedDay = long.MinValue;
        }

        // ================================================================== what the box offers
        Vector2 BerryMiddle => sim != null && sim.State.era == Era.Camp && meals != null && meals.HasFire ? meals.Fire : VillageMiddle();

        /// <summary>B17.c: where the mat lies today: by the tent nearest the stash (camp), or the shown home nearest the middle (village).</summary>
        bool MatSpotNow(out Vector2 at)
        {
            at = default;
            if (sim == null || !BerryRabbitLife.MatEra(sim.State.era)) return false;
            if (matAt.HasValue && matAtDay == today) { at = matAt.Value; return true; }
            var toCam = CampGeo5.HomeToCam;
            bool found = false;
            if (sim.State.era == Era.Camp)
            {
                var near = PileAt(out var pile) ? pile : BerryMiddle; float bd = float.MaxValue;
                foreach (var t in Tents())
                {
                    float d = (t.centre - near).sqrMagnitude;
                    if (d < bd) { bd = d; at = BerryRabbitScenes.MatSpot(t.centre, t.r, toCam); found = true; }
                }
            }
            else
            {
                var homes = ShownHomes(VillageMiddle(), 0.35f);
                if (homes.Count > 0) { HouseDoor(homes[0], out var door, out var outward, out _); at = door + BerryRabbitScenes.Rot(outward, 40f) * 0.17f; found = true; }
            }
            if (!found || !ClearOfGlass(at)) return false;
            matAt = at; matAtDay = today;
            return true;
        }

        /// <summary>B17.b: the berry bush nearest <paramref name="near"/> (its middle, its spot radius, its cell).</summary>
        bool BerryBush(Vector2 near, float reach, out Vector2 bush, out float r, out int cell)
        {
            bush = default; r = 0.1f; cell = -1;
            var box = LandBox;
            if (box == null || !box.layout.eco.on) return false;
            float bd = reach;
            lock (box.BushSpots)
                foreach (var kv in box.BushSpots)
                {
                    if (box.layout.eco.At(kv.Key) != EcoLayer.Bush) continue;
                    var p = new Vector2(kv.Value.pos.x, kv.Value.pos.z);
                    float d = (p - near).magnitude;
                    if (d >= bd || !ClearOfGlass(p)) continue;
                    bd = d; bush = p; r = kv.Value.r; cell = kv.Key;
                }
            return cell >= 0;
        }

        /// <summary>B17.d: the rabbit run at the meadow's edge: just out from the thicket's edge toward the rabbits' meadow.</summary>
        bool RabbitRun(out Vector2 run)
        {
            run = default;
            if (snareAt.HasValue) { run = snareAt.Value; return true; }
            if (!ThicketEdge(BerryMiddle, 4f, false, out var edge, out _, out var toMeadow)) return false;
            run = edge + toMeadow * 0.12f;
            return ClearOfGlass(run);
        }

        bool IsHunter(in PersonActivity a) => IsGrown(a) && sim.FindNotable(a.who.Key) is Notable n && n.job == JobType.Hunter;
        bool IsGatherer(in PersonActivity a) => IsGrown(a) && sim.FindNotable(a.who.Key) is Notable n && n.job == JobType.Gatherer;

        /// <summary>The free grown-up near <paramref name="near"/> who does this work (<paramref name="job"/>), else (the cheat) any grown-up.</summary>
        int Worker(IReadOnlyList<PersonActivity> acts, Vector2 near, bool hunter, bool force)
        {
            var w = Pick(acts, near, a => hunter ? IsHunter(a) : IsGatherer(a), 1, force);
            if (w.Count > 0) return w[0];
            return force ? Grown1(acts, near, true) : Nobody;
        }

        // ================================================================== the triggers (every era: the mat only in the camp and the village)
        void StepBerries(IReadOnlyList<PersonActivity> acts, float time)
        {
            foreach (var s in scenes)
                if (s.use == CampUse.DryingMat && s.kind == 1 && clock - s.t0 >= s.b) { matCheat = false; matSackedDay = today; }
            if (!BerryRabbitLife.MatEra(sim.State.era)) { matCheat = false; matAt = null; } // the town: the mat is taken down (#878's smokehouse)
            if (OnlyCheats || !sim.EcologyOn || meals == null || meals.Eaters > 0) return;
            float h = Hour;
            int month = SeasonCalendar.OfMonth(now.day);
            bool Go(CampUse u, float chance, int thing) => !doneToday.Contains(u) && Roll(u) < chance && LifeOk(u) && !ThingBusy(thing);
            // B17.d: the snare checked in the morning, set at dusk
            if (h >= BerryRabbitLife.CheckFrom && h < BerryRabbitLife.CheckTo && snareArmed && snareArmedDay < today && snareCheckedDay != today && !ThingBusy(ThingSnare))
                TryCheckSnare(acts, time, false);
            if (h >= BerryRabbitLife.SetFrom && h < BerryRabbitLife.SetTo && !snareArmed && Go(CampUse.SnareSet, Sometimes, ThingSnare))
                TrySetSnare(acts, time, false);
            // B17.c: the spread (late summer), the sack (autumn)
            if (BerryRabbitLife.SpreadDue(sim.State.era, month, h, sim.BerriesGrow) && !doneToday.Contains(CampUse.DryingMat) && !ThingBusy(ThingMat))
                TrySpread(acts, time, false);
            if (BerryRabbitLife.SackDue(sim.State.era, month, h, sim.BerriesGrow) && matSackedDay != today && !ThingBusy(ThingMat))
                TrySack(acts, time, false);
            // B17.b: a songbird at a bush being picked (by day, sometimes)
            if (h >= 7f && h < 17f && Go(CampUse.SongbirdShoo, Sometimes, 0)) TrySongbird(acts, time, false);
        }

        // ================================================================== starting each scene; null = started, else why not
        string TrySongbird(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            int g = Nobody; Vector2 bush = default; float r = 0.1f; int cell = -1;
            if (!force)
                foreach (var a in acts)
                {   // a gatherer standing at a bush, picking (a work use: inside the pick's own block)
                    if (a.moving || a.place.kind != PlaceKind.BushCell || a.kind != ActivityKind.Gather || byKey.ContainsKey(a.who.Key) || !IsGrown(a)) continue;
                    if (!(At(a.who.Key) is Vector2) || !BerryBush(At(a.who.Key).Value, 0.4f, out bush, out r, out cell) || ThingBusy(ThingBushBase + cell)) continue;
                    g = a.who.Key; break;
                }
            if (g == Nobody && !force) return "nobody picking at a bush";
            var toCam = ToCam(BerryMiddle);
            Vector2 stand;
            float lead = 0f;
            if (force)
            {
                if (!BerryBush(BerryMiddle, 9f, out bush, out r, out cell))
                {
                    int tc = sim.DebugPlaceThicketNearCamp();
                    return tc >= 0 ? "a thicket placed by the camp: press again in a moment" : "no berry bush and no ground for one";
                }
                g = Worker(acts, bush, false, true);
                if (g == Nobody) return "no grown-up on view";
                toCam = ToCam(bush);
                stand = bush + BerryRabbitScenes.Rot(toCam, 90f) * (r * 0.6f + 0.1f); // beside the bush, side on to the camera (the shoo reads in profile), an arm's reach off
                lead = 2.5f;
            }
            else { toCam = ToCam(bush); stand = At(g).Value; }
            var s = BerryRabbitScenes.Songbird(g, At(g).Value, stand, bush, Mathf.Max(0.05f, r * 0.8f), toCam, lead, time);
            Add(Thing(s, ThingBushBase + cell));
            doneToday.Add(CampUse.SongbirdShoo);
            return null;
        }

        string TrySpread(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!BerryRabbitLife.MatEra(sim.State.era)) return "no mat in the town (the smokehouse dries the berries, #878)";
            if (!MatSpotNow(out var mat)) return sim.State.era == Era.Camp ? "no tent for the mat" : "no home on view for the mat";
            int g = Worker(acts, mat, false, force);
            if (g == Nobody) return "no gatherer free";
            Add(Thing(BerryRabbitScenes.DryingSpread(g, At(g).Value, mat, ToCam(mat), time), ThingMat));
            doneToday.Add(CampUse.DryingMat);
            if (force) { matCheat = true; matCheatAt = time; }
            return null;
        }

        string TrySack(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!BerryRabbitLife.MatEra(sim.State.era)) return "no mat in the town";
            if (!MatSpotNow(out var mat)) return "no mat";
            var pile = PileAt(out var p) ? p : BerryMiddle;
            int g = Worker(acts, mat, false, force);
            if (g == Nobody) return "no gatherer free";
            Add(Thing(BerryRabbitScenes.DryingSack(g, At(g).Value, mat, pile, ToCam(mat), time), ThingMat));
            matSackedDay = today; // the patch is taken up by the scene; the rule's patch stays away for the rest of the day
            return null;
        }

        string TrySetSnare(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!BerryRabbitLife.CanSet(sim)) return "no rabbits placed: no snare ('+ rabbits' or the Keeper's jar first)";
            if (!RabbitRun(out var run))
            {
                if (!force) return "no rabbit run at the meadow's edge";
                int tc = sim.DebugPlaceThicketNearCamp();
                return tc >= 0 ? "a thicket placed by the camp (the rabbits' run): press again in a moment" : "no thicket edge for a rabbit run";
            }
            int h = Worker(acts, run, true, force);
            if (h == Nobody) return "no hunter free";
            Add(Thing(BerryRabbitScenes.SnareSet(h, At(h).Value, run, BerryMiddle, ToCam(run), time), ThingSnare));
            snareAt = run; snareArmed = true; snareArmedDay = today;
            doneToday.Add(CampUse.SnareSet);
            return null;
        }

        string TryCheckSnare(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!snareAt.HasValue || !snareArmed) return "no snare set ('Set a snare now' first)";
            int h = Worker(acts, snareAt.Value, true, force);
            if (h == Nobody) return "no hunter free";
            // settled now, in sim time: a catch is a hunt's catch (the floor, the spring rule, a hide, the catch day)
            bool caught = BerryRabbitLife.Check(sim, snareArmedDay, force ? ForceSnareCatch : (bool?)null);
            Add(Thing(BerryRabbitScenes.SnareCheck(h, At(h).Value, snareAt.Value, BerryMiddle, caught, ToCam(snareAt.Value), time), ThingSnare));
            snareCheckedDay = today;
            if (caught) snareArmed = false; // the stake stays; it is set again at a dusk
            else snareArmedDay = today;     // the loop reset: checked again the next morning
            doneToday.Add(CampUse.SnareCheck);
            SnareChecks++; if (caught) SnareCatches++;
            return caught ? null : "";
        }

        // ================================================================== cheats
        string ForceBerries(CampUse use)
        {
            if (sim == null || planner == null) return "no camp yet";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.SongbirdShoo: return TrySongbird(acts, time, true) ?? "a songbird on the bush, shooed";
                case CampUse.DryingMat:
                {
                    if (!BerryRabbitLife.MatEra(sim.State.era)) return "no mat in the town (owner 2026-12-01: the smokehouse dries the berries, #878)";
                    if (matCheat || Playing(CampUse.DryingMat)) return TrySack(acts, time, true) ?? "the dried berries sacked to the stash";
                    return TrySpread(acts, time, true) ?? $"berries spread on the mat (they darken over {CheatDrySeconds:0} s; press again to sack them)";
                }
                case CampUse.SnareSet: return TrySetSnare(acts, time, true) ?? "a snare set at the rabbit run";
                case CampUse.SnareCheck:
                {
                    if (!snareArmed && snareAt.HasValue) snareArmed = true; // the cheat re-arms a stake left after a catch
                    bool want = ForceSnareCatch;
                    var r = TryCheckSnare(acts, time, true);
                    if (r == null || r == "") ForceSnareCatch = !ForceSnareCatch;
                    return r == null ? "the snare: a rabbit (home on the shoulder)" : r == "" ? (want ? "the snare: empty (the rabbits are at their floor)" : "the snare: empty, a shrug, the loop reset") : r;
                }
            }
            return "not a #430 use: " + use;
        }

        // ================================================================== drawn: the songbird, the mat and its patch, the stake and loop
        const int BMat = 1, BStake = 2, BLoop = 3, BPatch = 10; // BPatch + 0..5: the patch's darkness steps

        void DrawBerries(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            int used = 0;
            Transform Next(Mesh mesh)
            {
                while (used < berryPool.Count && berryPool[used] == null) berryPool.RemoveAt(used);
                while (berryPool.Count <= used)
                {
                    var go = new GameObject("#430 berry thing") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>();
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    berryPool.Add(go.transform);
                }
                var t = berryPool[used++];
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.SetActive(true);
                t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                return t;
            }
            Vector3 On(Vector2 p, float h = 0f) => new Vector3(p.x, groundAt(p.x, p.y) + h, p.y);

            // ---- B17.b the songbird (the village's songbird: CampLife.Village's mesh 13)
            foreach (var s in scenes)
            {
                if (s.use != CampUse.SongbirdShoo) continue;
                var off = BerryRabbitScenes.BirdAt(time - s.t0 - s.c, ToCam(s.focus), out bool flying, out bool shown);
                if (!shown) continue;
                var t = Next(VMesh(13));
                var prev = BerryRabbitScenes.BirdAt(time - 1f / 30f - s.t0 - s.c, ToCam(s.focus), out _, out _);
                t.localPosition = On(s.p0, s.d) + off;
                var d = off - prev; d.y = 0f;
                var face = d.sqrMagnitude > 1e-8f ? d : new Vector3(ToCam(s.focus).y, 0f, -ToCam(s.focus).x); // side-on when still: its profile reads
                t.localRotation = Quaternion.LookRotation(face.normalized) * Quaternion.Euler(0f, -90f, flying ? 10f * Mathf.Sin(time * 50f) : 0f); // the mesh's beak is +x
                t.localScale = Vector3.one * (flying ? 2f * (1f + 0.15f * Mathf.Sin(time * 60f)) : 2f); // [est] the wingbeat as a flutter of the body (the mesh has no wings)
            }

            // ---- B17.c the mat and its patch
            if (MatLook(time, out var mat, out float patch, out float dark))
            {
                var yaw = Quaternion.LookRotation(new Vector3(ToCam(mat).x, 0f, ToCam(mat).y));
                var m = Next(BMesh(BMat)); m.localPosition = On(mat, 0.002f); m.localRotation = yaw;
                if (patch > 0.01f)
                {
                    int step = Mathf.Clamp(Mathf.RoundToInt(dark * 5f), 0, 5);
                    var pt = Next(BMesh(BPatch + step)); pt.localPosition = On(mat, 0.005f); pt.localRotation = yaw; pt.localScale = new Vector3(patch, 1f, patch);
                }
            }

            // ---- B17.d the stake and loop (the loop is in the hands while it is lifted)
            if (snareAt is Vector2 sn)
            {
                var st = Next(BMesh(BStake)); st.localPosition = On(sn);
                bool inHands = false;
                foreach (var s in scenes) if ((s.use == CampUse.SnareCheck || s.use == CampUse.SnareSet) && time - s.t0 >= (s.use == CampUse.SnareSet ? -1f : s.a) && time - s.t0 < (s.use == CampUse.SnareSet ? s.a : s.b)) inHands = true;
                if (!inHands) { var lp = Next(BMesh(BLoop)); lp.localPosition = On(sn + ToCam(sn) * 0.015f, 0.003f); }
            }

            for (int i = used; i < berryPool.Count; i++) if (berryPool[i] != null) berryPool[i].gameObject.SetActive(false);
        }

        /// <summary>B17.c: whether the mat is drawn now, where, how much of the patch (0..1 of its size) and how dark.</summary>
        bool MatLook(float time, out Vector2 mat, out float patch, out float dark)
        {
            mat = default; patch = 0f; dark = matDark;
            if (sim == null || !BerryRabbitLife.MatEra(sim.State.era)) return false;
            foreach (var s in scenes)
            {
                if (s.use != CampUse.DryingMat) continue;
                float u = time - s.t0; mat = s.focus;
                if (s.kind == 1) { patch = u < s.a ? 1f : 1f - Mathf.Clamp01((u - s.a) / Mathf.Max(0.1f, s.b - s.a)); return u < s.b + 1.5f; }
                patch = u < s.a ? 0f : Mathf.Lerp(0.35f, 1f, Mathf.Clamp01((u - s.a) / Mathf.Max(0.1f, s.b - s.a)));
                dark = matDark = 0f;
                return true;
            }
            if (!MatSpotNow(out mat)) return false;
            if (matCheat) { patch = 1f; dark = matDark = Mathf.Clamp01((time - matCheatAt) / CheatDrySeconds); return true; }
            if (matSackedDay == today) return false;
            int month = SeasonCalendar.OfMonth(now.day);
            var stage = BerryRabbitLife.StageAt(sim.State.era, month, Hour, sim.BerriesGrow);
            if (stage == BerryRabbitLife.MatStage.None) return false;
            patch = stage == BerryRabbitLife.MatStage.Drying ? 1f : 0f;
            dark = matDark = BerryRabbitLife.Darkness(BerryRabbitLife.HoursDrying(month, Hour));
            return true;
        }

        Mesh BMesh(int key)
        {
            if (berryMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(4300 + key);
            switch (key)
            {
                case BMat: // a hide mat, long side across the camera's view (local x), a darker rim
                    mb.Box(Vector3.zero, new Vector3(BerryRabbitScenes.MatW, 0.003f, BerryRabbitScenes.MatD), Palette.Hide);
                    mb.Box(new Vector3(0f, -0.0005f, 0f), new Vector3(BerryRabbitScenes.MatW + 0.008f, 0.002f, BerryRabbitScenes.MatD + 0.008f), Color.Lerp(Palette.Hide, Palette.Bark, 0.5f));
                    break;
                case BStake: // a small stake (0.03 u)
                    mb.Box(new Vector3(0f, BerryRabbitScenes.StakeH * 0.5f, 0f), new Vector3(0.005f, BerryRabbitScenes.StakeH, 0.005f), Palette.WoodLight);
                    break;
                case BLoop: // the loop of cord on the ground before it
                    for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; mb.Box(new Vector3(Mathf.Cos(a) * 0.012f, 0f, Mathf.Sin(a) * 0.012f), new Vector3(0.007f, 0.002f, 0.002f), Palette.Straw, Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f)); }
                    break;
                default:
                    if (key >= BPatch && key <= BPatch + 5)
                    {   // the berries: a flat purple patch of dots, fresh red-purple to dried near-black
                        var col = Color.Lerp(new Color(0.55f, 0.12f, 0.38f), new Color(0.17f, 0.05f, 0.13f), (key - BPatch) / 5f);
                        mb.Ico(Vector3.zero, 1f, new Vector3(BerryRabbitScenes.MatW * 0.38f, 0.004f, BerryRabbitScenes.MatD * 0.36f), col, 0.05f);
                        for (int i = 0; i < 9; i++) { float a = i * 2.4f, rr = 0.012f + 0.02f * ((i * 37) % 10) / 10f; mb.Ico(new Vector3(Mathf.Cos(a) * rr * 2f, 0.003f, Mathf.Sin(a) * rr), 0.005f, Vector3.one, Color.Lerp(col, Color.black, 0.15f), 0.05f); }
                    }
                    break;
            }
            m = mb.ToMesh("Berry430_" + key); m.hideFlags = HideFlags.DontSave;
            return berryMeshes[key] = m;
        }

        void DestroyBerries()
        {
            foreach (var t in berryPool) if (t != null) UnityEngine.Object.Destroy(t.gameObject);
            berryPool.Clear();
        }

        // ================================================================== tests and the readout
        public int SnareChecks { get; private set; }
        public int SnareCatches { get; private set; }
        public bool SnareStands => snareAt.HasValue;
        public bool SnareArmed => snareArmed;
        /// <summary>Tests: the mat is drawn now (and its patch's size and darkness).</summary>
        public bool MatShown(out float patch, out float dark) => MatLook(clock, out _, out patch, out dark);
        public string BerryMarks() => $"mat {(MatLook(clock, out _, out float p, out float d) ? $"shown (patch {p:0.00}, dark {d:0.00})" : "none")}, snare {(snareAt.HasValue ? snareArmed ? "set" : "stake" : "none")}, checks {SnareChecks} (catches {SnareCatches})";
    }
}

namespace AquariumCiv.View
{
    /// <summary>#430 cheats (SliceDebugPanel's "#430" block).</summary>
    public static partial class CampCheats
    {
        public static string SongbirdAtBush() => Do(CampUse.SongbirdShoo);
        /// <summary>"Drying mat now": the berries spread now (they darken over <see cref="CampLife.CheatDrySeconds"/>); pressed again, sacked to the stash.</summary>
        public static string DryingMat() => Do(CampUse.DryingMat);
        public static string SetSnare() => Do(CampUse.SnareSet);
        /// <summary>"Check the snare now": a rabbit and an empty loop by turns (the floor still holds).</summary>
        public static string CheckSnare() => Do(CampUse.SnareCheck);
        public static string BerryMarks() { var c = Camp; return c == null ? "no PeopleView" : c.BerryMarks(); }
    }
}
