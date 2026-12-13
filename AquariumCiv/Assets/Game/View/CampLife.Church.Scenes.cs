// #861 (docs/design/animation-specs.md B83.a-d): the church day's people beats, started and drawn. The beats are pure builders in
// View/Beats/ChurchScenes.cs (AnimBench clips Tools/AnimBench/clips/861-*); this file picks the people (the D rules: free time; the cheats
// take anyone drawn), works out the spots from the church and its square, and draws what the beats' effects put up (the dressing as far as it
// is up, the door, the garland and the table halves in the hands, the notes, the petals). Natural starts: the dressing on the morning of a church day
// (8 h, B83.a; a wedding or the feast/offering due), the long table carried out on a feast day (9 h, B83.c), the rest-day service (10.3 h,
// B83.b, the kid slipping out 1 service in 2) and the dressing taken down the next morning. The waiting row and the wedding rows start from
// the cheats (the "#861" block in SliceDebugPanel); the staged wedding itself plays on the church square.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsChurchUse(CampUse u) => u >= CampUse.ChurchDress && u <= CampUse.ChurchWedding || IsChurchBenchUse(u); // owner 2026-12-02: the benches
        const int ThingChurch = ThingVillageBase + 430;
        /// <summary>B83.b [est]: the share of services a kid slips out of; the view hour the going in is played; the most who go in on screen.</summary>
        public const float KidSlipsShare = 0.5f, ServiceHour = 10.3f;
        const int MaxService = 10, MaxGuests = 12;
        /// <summary>#861: the view day the long table was carried out to the church square (it stays there until the next morning).</summary>
        public static long TableOutDay = long.MinValue;
        long serviceDay = long.MinValue, undressDay = long.MinValue, dressTried = long.MinValue, tableTried = long.MinValue;
        /// <summary>B83.c [est]: the view hour the long table is carried out on a feast day at the church (after the dressing at 8 h).</summary>
        public const float TableHour = 9f;

        IEnumerable<CampScene> ChurchScenesNow() { foreach (var s in scenes) if (IsChurchUse(s.use) && !IsChurchBenchUse(s.use)) yield return s; }

        static float FxTime(CampScene s, ChurchFx k, float value = -1f)
        {
            foreach (var f in s.fx) if (ChurchScenes.FxOf(f) == k && (value < 0f || Mathf.Abs(f.scale - value) < 0.01f)) return f.time;
            return float.MaxValue;
        }

        int ChurchSceneInside(float time)
        {
            int n = 0;
            foreach (var s in ChurchScenesNow())
            {
                if (s.use != CampUse.ChurchService && s.use != CampUse.ChurchWedding) continue;
                float u = time - s.t0;
                if (u >= FxTime(s, ChurchFx.DoorOpen) + 1f && u < FxTime(s, ChurchFx.DoorShut)) n++;
            }
            return n;
        }

        bool ChurchSceneDoorOpen(float time)
        {
            foreach (var s in ChurchScenesNow())
            {
                float u = time - s.t0;
                if (u >= FxTime(s, ChurchFx.DoorOpen) && u < FxTime(s, ChurchFx.DoorShut)) return true;
            }
            return false;
        }

        bool ChurchTableCarriedOut(float time)
        {
            if (TableOutDay == now.day || TableOutDay == now.day - 1 && Hour < UndressHour)
            {
                foreach (var s in ChurchScenesNow())
                    if (s.use == CampUse.ChurchTableOut) return time - s.t0 >= Mathf.Max(FxTime(s, ChurchFx.HalfDown, 0f), FxTime(s, ChurchFx.HalfDown, 1f));
                return true;
            }
            return false;
        }

        /// <summary>The dressing as the beats have it: a dressing beat puts it up piece by piece, a taking-down beat takes it down.</summary>
        void ChurchSceneDress(float time, ref DressStage d)
        {
            foreach (var s in ChurchScenesNow())
            {
                float u = time - s.t0;
                if (s.use == CampUse.ChurchDress)
                {
                    d.garland = u >= FxTime(s, ChurchFx.GarlandUp); d.flowers = u >= FxTime(s, ChurchFx.FlowersTucked); d.lanterns = u >= FxTime(s, ChurchFx.LanternsUp);
                    d.poleL = u >= FxTime(s, ChurchFx.PoleUp, 0f) ? 1f : 0f; d.poleR = u >= FxTime(s, ChurchFx.PoleUp, 1f) ? 1f : 0f;
                    d.buntL = Mathf.Clamp01((u - FxTime(s, ChurchFx.BuntingOut, 0f)) / ChurchGeo.BuntingSeconds);
                    d.buntR = Mathf.Clamp01((u - FxTime(s, ChurchFx.BuntingOut, 1f)) / ChurchGeo.BuntingSeconds);
                }
                else if (s.use == CampUse.ChurchUndress)
                {
                    d.garland = u < FxTime(s, ChurchFx.GarlandDown); d.flowers = d.garland; d.lanterns = u < FxTime(s, ChurchFx.LanternsDown);
                    d.poleL = u < FxTime(s, ChurchFx.PoleDown, 0f) ? 1f : 0f; d.poleR = u < FxTime(s, ChurchFx.PoleDown, 1f) ? 1f : 0f;
                    d.buntL = 1f - Mathf.Clamp01((u - FxTime(s, ChurchFx.BuntingIn, 0f)) / ChurchGeo.BuntingSeconds);
                    d.buntR = 1f - Mathf.Clamp01((u - FxTime(s, ChurchFx.BuntingIn, 1f)) / ChurchGeo.BuntingSeconds);
                }
            }
        }

        // ================================================================== natural starts (StepVillage)
        bool TryChurch(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            if (!ChurchNow(out var church, out var door, out var front) || ThingBusy(ThingChurch)) return false;
            // B83.a: the next morning, one grown-up takes the dressing down into a basket
            if (DressedDay == now.day - 1 && h >= UndressHour && h < 11f && undressDay != now.day)
            {
                undressDay = now.day;
                int g = VGrown(acts, door, false);
                if (g != Nobody && At(g) is Vector2 pg) { DressedDay = long.MinValue; PoleSpots(out var pl, out var pr); Add(Thing(ChurchScenes.Undress(g, pg, door, front, time, pl, pr), ThingChurch)); return true; }
            }
            // B83.a: the morning of a church day (a wedding or the feast/offering due), two grown-ups and a kid dress the church
            if (h >= DressHour && h < DressHour + 1.5f && DressedDay != now.day && dressTried != now.day && planner.ChurchDayDue(out _))
            {
                dressTried = now.day;
                if (StartDress(acts, door, front, time, false) == null) return true;
            }
            // B83.c's setting up: on a feast day, once dressed, four carry the long table out (it stays until the next morning)
            if (h >= TableHour && h < TableHour + 1.5f && TableOutDay != now.day && tableTried != now.day && !SupperTableNow(out _) /* #986 (owner 2026-12-13): where the supper table has its place, its own hours carry it out for the feast (CampLife.SupperTable) */ && planner.ChurchDayDue(out bool feast) && feast)
            {
                tableTried = now.day;
                if (StartTableOut(acts, door, front, time, false) == null) return true;
            }
            // B83.b: the rest-day service, the going in seen: those on their way to the church
            if (planner.IsRestDay(now.day) && h >= ServiceHour && h < ServiceHour + 0.25f && serviceDay != now.day)
            {
                serviceDay = now.day;
                if (TryService(acts, time, false, door, front, church) == null) return true;
            }
            return false;
        }

        string TryService(IReadOnlyList<PersonActivity> acts, float time, bool force, Vector2 door, Vector2 front, Lot church)
        {
            var keys = new List<int>(); var at = new List<Vector2>();
            foreach (var a in acts)
            {
                if (keys.Count >= MaxService) break;
                bool goer = a.kind == ActivityKind.Listen && a.place.kind == PlaceKind.Shrine && a.place.buildingId == church.buildingId;
                if (!force && !goer) continue;
                if (byKey.ContainsKey(a.who.Key) || HeldElsewhere(a) || !(At(a.who.Key) is Vector2 p)) continue;
                if (force && !goer && (p - door).magnitude > 2.5f) continue;
                keys.Add(a.who.Key); at.Add(p);
            }
            if (force && keys.Count < 3)
                foreach (int k in VPick(acts, door, a => IsGrown(a) || IsKid(a), MaxService - keys.Count, true, keys)) { keys.Add(k); at.Add(At(k).Value); }
            if (keys.Count < 2) return "too few going in";
            int kid = Nobody, parent = Nobody;
            foreach (int k in keys)
            {
                var n = sim.FindNotable(k);
                if (n == null || !n.alive || n.age >= SimCore.AdultAge) continue;
                if (keys.Contains(n.parentId)) { kid = k; parent = n.parentId; break; }
            }
            if (kid == Nobody) foreach (int k in keys) if (planner.StageOf(PersonRefOf(k)) == LifeStage.Kid) { kid = k; break; }
            if (kid != Nobody && parent == Nobody) foreach (int k in keys) if (k != kid && planner.StageOf(PersonRefOf(k)) == LifeStage.Adult) { parent = k; break; }
            bool slips = kid != Nobody && parent != Nobody && (force || BeatHash.U01((int)(now.day & 0x7fffffff), 861, 8611) < KidSlipsShare);
            var s = ChurchScenes.Service(keys, at, slips ? kid : Nobody, slips ? parent : Nobody, door, front, slips, time);
            Add(Thing(s, ThingChurch));
            return null;
        }

        static PersonRef PersonRefOf(int key) => key >= 0 ? PersonRef.Notable(key) : PersonRef.Crowd(-key - 1);

        // ================================================================== the cheats' starts
        string ForceChurch(CampUse use)
        {
            if (IsChurchBenchUse(use)) return ForceChurchBench(use); // the benches keep the church day's beats going
            if (!ChurchNow(out var church, out var door, out var front)) return "no church ('Jump: a town box' first)";
            var acts = pv.Activities; float time = clock;
            foreach (var s in new List<CampScene>(ChurchScenesNow())) { foreach (int k in s.keys) byKey.Remove(k); scenes.Remove(s); }
            Index();
            switch (use)
            {
                case CampUse.ChurchDress:
                    return StartDress(acts, door, front, time, true);
                case CampUse.ChurchUndress:
                {
                    int g = VGrown(acts, door, true);
                    if (g == Nobody) return "no grown-up";
                    DressedDay = long.MinValue; TableOutDay = long.MinValue;
                    PoleSpots(out var pl, out var pr); Add(Thing(ChurchScenes.Undress(g, At(g).Value, door, front, time, pl, pr), ThingChurch));
                    return null;
                }
                case CampUse.ChurchService:
                    return TryService(acts, time, true, door, front, church);
                case CampUse.ChurchTableOut:
                    if (SupperTableNow(out _)) return ForceSupperCarryPublic(); // #986: the long table is carried out to its own place
                    return StartTableOut(acts, door, front, time, true);
                case CampUse.ChurchWait:
                {
                    var some = VPick(acts, door, a => IsGrown(a) || IsKid(a), 5, true);
                    if (some.Count < 2) return "too few";
                    var at = new List<Vector2>(); foreach (int k in some) at.Add(At(k).Value);
                    int swing = Nobody; foreach (int k in some) if (planner.StageOf(PersonRefOf(k)) == LifeStage.Kid) { swing = k; break; }
                    Add(Thing(ChurchScenes.WaitOutside(some, at, door, front, 12f, time, Nobody, swing), ThingChurch));
                    return null;
                }
                case CampUse.ChurchWedding:
                {
                    // the couple: a married pair, else two grown-ups; the priest before them; the guests in two rows, the kids first
                    int a = Nobody, b = Nobody;
                    foreach (var n in sim.State.notables)
                        if (n.alive && n.partnerId > n.id && At(n.id).HasValue && At(n.partnerId).HasValue) { a = n.id; b = n.partnerId; }
                    if (a == Nobody) { var two = VPick(acts, door, x => IsGrown(x), 2, true); if (two.Count < 2) return "no couple"; a = two[0]; b = two[1]; }
                    var taken = new List<int> { a, b };
                    var priest = sim.HolderOf(RoleType.Priest);
                    int pk = priest != null && priest.alive && !taken.Contains(priest.id) && At(priest.id).HasValue ? priest.id : Nobody;
                    if (pk != Nobody) taken.Add(pk);
                    var kids = VKids(acts, door, 3, true, taken); taken.AddRange(kids);
                    var grown = VPick(acts, door, x => IsGrown(x), MaxGuests - kids.Count, true, taken);
                    var guests = new List<int>(kids); guests.AddRange(grown);
                    var gAt = new List<Vector2>(); foreach (int k in guests) gAt.Add(At(k).Value);
                    var s = ChurchScenes.WeddingRows(a, b, pk, guests, gAt, door, front, time, kids.Count, At(a).Value, pk != Nobody ? At(pk).Value : default);
                    Add(Thing(s, ThingChurch));
                    DressedDay = now.day;
                    return null;
                }
            }
            return "not a church use: " + use;
        }

        /// <summary>B83.a: two grown-ups and a kid dress the church, the priest watching from the door; it stays dressed until the next morning.
        /// <paramref name="force"/> (the cheat): anyone drawn; else only those free (the D rules).</summary>
        string StartDress(IReadOnlyList<PersonActivity> acts, Vector2 door, Vector2 front, float time, bool force)
        {
            var two = VPick(acts, door, a => IsGrown(a), 2, force);
            if (two.Count < 2) return "two grown-ups needed";
            int kid = VKid(acts, door, force, two);
            var priest = sim.HolderOf(RoleType.Priest);
            int pk = priest != null && priest.alive && !two.Contains(priest.id) && At(priest.id).HasValue && (force || !byKey.ContainsKey(priest.id)) ? priest.id : Nobody;
            PoleSpots(out var poleL, out var poleR);
            var s = ChurchScenes.Dress(two[0], At(two[0]).Value, two[1], At(two[1]).Value, kid, kid != Nobody ? At(kid).Value : door, pk, door, front, time, pk != Nobody ? At(pk).Value : default, poleL, poleR);
            Add(Thing(s, ThingChurch));
            DressedDay = Hour >= DressHour ? now.day : now.day - 1;
            return null;
        }

        /// <summary>B83.c's setting up: four grown-ups carry the long table out in two halves, the benches after, the kids the bowls; it stands on
        /// the church square (or the town square) until the next morning.</summary>
        string StartTableOut(IReadOnlyList<PersonActivity> acts, Vector2 door, Vector2 front, float time, bool force)
        {
            if (!ChurchDayGround(out var ground, out _, out _)) return "no ground for the table";
            var four = VPick(acts, door, a => IsGrown(a), 4, force);
            if (four.Count < 4) return "four grown-ups needed";
            var kids = VKids(acts, door, 2, force, four);
            var kidAt = new List<Vector2>(); foreach (int k in kids) kidAt.Add(At(k).Value);
            var grownAt = new List<Vector2>(); foreach (int k in four) grownAt.Add(At(k).Value);
            var mid = ground + front * ChurchTableOut;
            var along = new Vector2(-front.y, front.x);
            var s = ChurchScenes.TableOut(four[0], four[1], four[2], four[3], kids, kidAt, door, front, mid, along, TableLength(TableBoards(sim, false)), time, grownAt);
            Add(Thing(s, ThingChurch));
            TableOutDay = now.day;
            return null;
        }

        // ================================================================== drawn: what the beats hold
        Mesh ChurchUseMesh(int which)
        {
            int key = 8612_000 + which;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8620 + which) { jitter = 0f };
            switch (which)
            {
                case 0: // a table half (the long table, half its length), carried
                    mb.Box(Vector3.zero, new Vector3(0.3f, 0.014f, 0.1f), Palette.WoodLight);
                    foreach (int sx in new[] { -1, 1 }) mb.Box(new Vector3(sx * 0.12f, -0.03f, 0f), new Vector3(0.012f, 0.064f, 0.08f), Palette.Timber);
                    break;
                case 1: // a note (a dot on a stem)
                    mb.Ico(Vector3.zero, 0.009f, new Vector3(1.2f, 0.9f, 0.6f), Palette.Frame, 0.02f);
                    mb.Box(new Vector3(0.007f, 0.018f, 0f), new Vector3(0.003f, 0.036f, 0.003f), Palette.Frame);
                    break;
                case 2: // the garland in the hands (a green rope with flowers)
                    mb.Box(Vector3.zero, new Vector3(0.15f, 0.016f, 0.016f), Palette.LeafB);
                    for (int k = 0; k < 3; k++) mb.Ico(new Vector3((k - 1) * 0.05f, 0.006f, -0.008f), 0.008f, Vector3.one, Palette.Flowers[k], 0.05f);
                    break;
                default: // a petal
                    mb.Box(Vector3.zero, new Vector3(0.012f, 0.003f, 0.008f), Palette.Flowers[2]);
                    break;
            }
            m = mb.ToMesh("Church_Use_" + which); m.hideFlags = HideFlags.DontSave;
            return villageMeshes[key] = m;
        }

        /// <summary>What a church beat holds: the garland between the dressers, a table half between its pair, the notes rising from the door
        /// while people are inside, the petals over the pair.</summary>
        void DrawChurchUse(Transform root, Material material, ref int used, CampScene s, float u, System.Func<Vector2, float, Vector3> g3, System.Func<CampScene, int, PegDollView> v, System.Func<PegDollView, Vector3> hand)
        {
            Transform P(int mesh, Vector3 at, Quaternion r, ref int n, float scale = 1f) { var t = VPiece(root, material, n++, ChurchUseMesh(mesh)); t.localPosition = at; t.localRotation = r; t.localScale = Vector3.one * scale; return t; }
            foreach (var f in s.fx)
            {
                switch (ChurchScenes.FxOf(f))
                {
                    case ChurchFx.GarlandCarry:
                        if (u >= f.time && u < FxTime(s, ChurchFx.GarlandUp) && v(s, 0) is PegDollView ga && v(s, 1) is PegDollView gb)
                        {
                            var ha = hand(ga); var hb = hand(gb); var d = hb - ha;
                            var t = P(2, (ha + hb) * 0.5f + Vector3.down * 0.02f, Quaternion.FromToRotation(Vector3.right, d.sqrMagnitude > 1e-6f ? d : Vector3.right), ref used);
                            t.localScale = new Vector3(Mathf.Max(0.3f, d.magnitude / 0.15f), 1f, 1f);
                        }
                        break;
                    case ChurchFx.HalfLift:
                    {
                        float down = FxTime(s, ChurchFx.HalfDown, f.scale);
                        int m0 = f.member, m1 = PairOf(s, f);
                        if (u >= f.time && u < down && v(s, m0) is PegDollView ta && v(s, m1) is PegDollView tb)
                        {
                            var ha = hand(ta); var hb = hand(tb); var d = hb - ha;
                            P(0, (ha + hb) * 0.5f, Quaternion.FromToRotation(Vector3.right, new Vector3(d.x, 0f, d.z).sqrMagnitude > 1e-6f ? new Vector3(d.x, 0f, d.z) : Vector3.right), ref used);
                        }
                        break;
                    }
                    case ChurchFx.Notes:
                        if (u >= f.time && u < f.time + 4f)
                            for (int i = 0; i < 3; i++)
                            {
                                float age = Mathf.Repeat(u - f.time + i * 0.7f, 2f);
                                var at = g3(new Vector2(f.at.x, f.at.z), 0.2f + age * 0.15f) + new Vector3(Mathf.Sin(age * 3f + i) * 0.03f, 0f, 0f);
                                P(1, at, Quaternion.identity, ref used, 1f - age * 0.3f);
                            }
                        break;
                    case ChurchFx.Petals:
                        if (u >= f.time && u < f.time + 2f)
                            for (int i = 0; i < 8; i++)
                            {
                                float age = u - f.time, ang = i * 0.785f;
                                var at = g3(new Vector2(f.at.x, f.at.z) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (0.05f + age * 0.06f), 0.25f - age * 0.1f);
                                P(3, at, Quaternion.Euler(age * 200f + i * 40f, i * 45f, 0f), ref used);
                            }
                        break;
                }
            }
        }

        /// <summary>A table half's other carrier: the member who lifts the same half (the HalfLift effect's value) other than the effect's own.</summary>
        static int PairOf(CampScene s, CampFx f)
        {
            foreach (var g in s.fx)
                if (ChurchScenes.FxOf(g) == ChurchFx.HalfLift && Mathf.Abs(g.scale - f.scale) < 0.01f && g.member != f.member) return g.member;
            return f.member + 1;
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#861 "Church: dress it now" (B83.a): two grown-ups and a kid dress the church; it stays dressed until the next morning.</summary>
        public static string ChurchDressNow() => Do(CampUse.ChurchDress);
        /// <summary>#861 "Church: undress" (B83.a): one grown-up takes the dressing down into a basket.</summary>
        public static string ChurchUndress() => Do(CampUse.ChurchUndress);
        /// <summary>#861 "Church: service now" (B83.b): people go in, the door open and the windows lit, a kid slips out and is fetched, the stream out.</summary>
        public static string ChurchServiceNow() => Do(CampUse.ChurchService);
        /// <summary>#861 "Church: table out" (B83.c's setting up): four carry the long table out in two halves, the benches after, the kids the bowls.</summary>
        public static string ChurchTableOut() => Do(CampUse.ChurchTableOut);
        /// <summary>#861 "Church: wait outside" (B83.c): a loose row by the door, shifting their weight, a kid swinging on a hand.</summary>
        public static string ChurchWaitOutside() => Do(CampUse.ChurchWait);

        /// <summary>#861 "Ritual at the church now" (B83.c): the church dressed, the long table carried out, then the box's own ritual (the feast,
        /// or the offering when it keeps that and not the feast) held at the church square.</summary>
        public static string RitualAtChurchNow()
        {
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            if (sim == null) return "no sim";
            var pv = PeopleView.Find();
            if (pv == null || pv.Planner == null) return "no PeopleView";
            if (!pv.Planner.ChurchDays) return "not a town with a church ('Jump: a town box' first)";
            string ritual = !sim.RitualStarted(RitualKind.Feast) && sim.RitualStarted(RitualKind.Offering) ? RitualKind.Offering : RitualKind.Feast;
            CampLife.DressedDay = pv.Now.day;
            string table = ritual == RitualKind.Feast ? ChurchTableOut() : "";
            Later(ritual == RitualKind.Feast ? 16f : 0.5f, () => StagedMoments.DebugPlayRitualNow(ritual));
            return (ritual == RitualKind.Feast ? $"the table carried out ({table}); " : "") + $"the {ritual} at the church in a moment"
                + (pv.Planner.HasChurchSquare ? "" : " (no church square: on the town square)");
        }

        /// <summary>#861 "Wedding at the church now" (B83.d): the church dressed, the guests in two rows at the door, the pair in and out, petals, the dance.</summary>
        public static string WeddingAtChurchNow()
        {
            var pv = PeopleView.Find();
            if (pv == null || pv.Planner == null) return "no PeopleView";
            if (!pv.Planner.ChurchDays) return "not a town with a church ('Jump: a town box' first)";
            return Do(CampUse.ChurchWedding);
        }
    }
}
