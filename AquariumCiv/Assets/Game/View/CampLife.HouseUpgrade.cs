// #897 (docs/design/animation-specs.md B85; spec and the 8 AnimBench clips approved by the owner 2026-12-04): CampLife's side of the house
// upgrades. The sim keeps one home pending at a time (Settlement.LookPending, #893); this director draws its material pile by the door (B85.1:
// state, sized by the wait), plays the pending home's beat when it is on screen in daylight with free people (B85.0's gates; R.a the roofing,
// R.b tent to hut, R.c the painted band, R.d up a storey, S.a the staged first: HouseUpgradeScenes.*), draws what the beat moves (the ladder, the
// carried bundles, the new roof's strips, the wall panels' wipe, the rafters over a dark inside where the house is open), and on the beat's
// done mark completes the look (Settlement.CompletePendingLook, once) and refreshes the box, so the house redraws in its new look under the
// Dust puff. A home finished off camera leaves a trace (the ladder leaning, loose straw under the eave) until dusk (B85.5).
//
// How the house is drawn during a beat: R.a and S.a lay the new roof's strips and the walls' panels over the old look (the real mesh stays);
// R.b and R.d take the house out of the box's chunks (BoxView.HiddenPieces) once the tent slumps or the old roof starts to come off, and draw
// it here from the game's own look meshes (Pieces.DrawHouseLook) cut at the wall plate, with the roof frame (dark inside, rafters, strips)
// from the beat's RoofPlan.Shell. Cheats: the "#897" row in SliceDebugPanel (CampCheats.*Roofing*).
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsHouseUpgradeUse(CampUse u) => u >= CampUse.HouseRoofing && u <= CampUse.HouseFirstRoof;
        const int ThingUpgradeBase = 89700;

        /// <summary>One beat playing on one home.</summary>
        sealed class Upgrade
        {
            public CampScene s;
            public RoofPlan plan;
            public UpgradeBeat beat;
            public int lotId, seed;
            /// <summary>The home's piece as the beat started (its lot frame; the old look it draws).</summary>
            public Vector2 pos; public float yaw, w, d; public HouseSet set; public Era era; public int look;
            public float tentR, tentH;
            public bool completed, hidden, hip, built, fence;
            public Vector2 fenceA, fenceB; public Mesh fenceMesh;
            /// <summary>Cached meshes (box-local x, z; y above the ground at the house).</summary>
            public Mesh oldBody, newBody, tent, darkOld, darkNew, floor, upperFloor, posts;
            public readonly Mesh[] stripNew = new Mesh[3], stripOld = new Mesh[3], rafters = new Mesh[3], darkBand = new Mesh[3], panels = new Mesh[3], stones = new Mesh[3], arcs = new Mesh[3];
            public Vector3[] bandCentre = new Vector3[3];
            public float panelTop, stoneTop;
        }

        readonly List<Upgrade> upgrades = new();
        /// <summary>B85.5: a ladder left leaning at an eave (and the loose material under it) until the first dusk.</summary>
        sealed class UpgradeTrace { public int lotId; public Vector2 foot, top; public float topY; public Vector2[] flecks; public Color col; public long day; public float hour; }
        readonly List<UpgradeTrace> traces = new();
        /// <summary>The lot that was pending last frame, and whether a beat completed it (else the sim did, off camera).</summary>
        int lastPendingLot; readonly HashSet<int> beatCompleted = new();
        /// <summary>The clock when the last beat started (B85.9 q3: no closer than 10 real minutes [est]).</summary>
        float lastUpgradeAt = float.NegativeInfinity;
        public const float UpgradeGap = 600f;
        readonly List<Transform> upgradePool = new();
        readonly Dictionary<int, Mesh> upgradeMeshes = new();
        /// <summary>"Roofing: material pile now": the pending home's pile at its full size (view only).</summary>
        int pileFullLot;
        /// <summary>The cheat's variant ("kids": L.a's kids watch whatever the roll).</summary>
        string upgradeVariant;
        /// <summary>Tests: beats started, done marks completed, traces left, and the last start's line.</summary>
        public int UpgradesStarted { get; private set; }
        public int UpgradesCompleted { get; private set; }
        public int TracesLeft { get; private set; }
        public int TracesNow => traces.Count;
        public string LastUpgrade { get; private set; } = "";
        /// <summary>Tests: the highest a cast member's doll stood over the ground in the beats drawn since <see cref="UpgradesStarted"/> last
        /// went up (box units; the roofer on the ladder: near the eave).</summary>
        public float UpgradeLiftMax { get; private set; }

        void DestroyUpgrades()
        {
            foreach (var t in upgradePool) if (t != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(t.gameObject); else UnityEngine.Object.DestroyImmediate(t.gameObject); }
            upgradePool.Clear();
            foreach (var u in upgrades) if (u.hidden) BoxView.HiddenPieces.Remove(u.seed);
            upgrades.Clear();
            traces.Clear();
        }

        // ================================================================== each frame (every era)
        void StepUpgrades(IReadOnlyList<PersonActivity> acts, float time)
        {
            var st = sim != null ? sim.Settlement : null;
            if (st == null) return;
            // the beats that ended: a ladder left leaning; an unfinished one gives the house back to the box
            for (int i = upgrades.Count - 1; i >= 0; i--)
            {
                var up = upgrades[i];
                bool over = !scenes.Contains(up.s) || clock - up.s.t0 >= up.s.Length;
                if (!over) { KeepHidden(up); continue; }
                if (up.hidden) { BoxView.HiddenPieces.Remove(up.seed); up.hidden = false; RefreshBox(); }
                if (up.completed && up.plan.ladderUp >= 0f) LeaveTrace(up.lotId, up.plan.ladderFoot, up.plan.ladderTop, up.plan.ladderTopY, null, default);
                upgrades.RemoveAt(i);
            }
            // B85.5: a home the sim finished off camera (its wait ran out): the trace, a Dust puff where it stands
            var pending = st.LookPending;
            int now0 = pending != null ? pending.id : 0;
            if (lastPendingLot != 0 && now0 != lastPendingLot && !beatCompleted.Contains(lastPendingLot)) OffCameraDone(lastPendingLot);
            beatCompleted.Remove(lastPendingLot);
            lastPendingLot = now0;
            // the traces go at the first dusk (unseen)
            traces.RemoveAll(t => now.day > t.day + 1 || now.day > t.day && Hour >= 18f || now.day == t.day && t.hour < 18f && Hour >= 18f);
            if (OnlyCheats || meals == null || meals.Eaters > 0 || planner == null) return;
            if (pending == null || triedAt.TryGetValue(CampUse.HouseRoofing, out float tr) && clock - tr < 3f && clock >= tr) return;
            triedAt[CampUse.HouseRoofing] = clock;
            string why = TryHouseUpgrade(acts, time, false);
            if (why != null) Why(CampUse.HouseRoofing, why);
        }


        /// <summary>The house front's work yard while a beat plays (2026-12-09 AnimLab retakes: villagers hammering at the home's slots stood
        /// at its door, between the camera and the ladder, for the whole beat): everyone but the cast steps out of a circle over the door yard
        /// (the ladder, the pile, the household's spot), as at the bakery door (CrustWait). The circle's middle is on the front wall line, so
        /// the push (out along the ray from the middle) takes people forward or to the side, never into the house; it grows over the first
        /// <see cref="UpgradeClearGrow"/> s, so whoever stood in it walks out instead of jumping to its rim.</summary>
        void KeepUpgradeClear()
        {
            foreach (var up in upgrades)
            {
                if (!scenes.Contains(up.s) || up.plan.step == RoofStep.CampBand) continue;
                var h = up.plan.house;
                if (h.w <= 0f) continue;
                float grow = Mathf.Clamp01((clock - up.s.t0) / UpgradeClearGrow);
                var c = h.Ground(0f, 0f);
                PeopleView.KeepClear.Add((new Solid(c.x, c.y, Mathf.Max(h.w * 0.5f + 0.2f, UpgradeClearR) * grow), new HashSet<int>(up.s.keys)));
            }
        }
        public const float UpgradeClearR = 0.45f, UpgradeClearGrow = 1.5f;

        /// <summary>R.b and R.d: the house leaves the box's chunks once the tent slumps or the old roof starts to come off (the beat draws it).</summary>
        void KeepHidden(Upgrade up)
        {
            if (up.completed) return;
            float u = clock - up.s.t0;
            float from = up.plan.step == RoofStep.TentToHut ? up.plan.When(UpgradeFx.TentSlump) : up.plan.step == RoofStep.UpAStorey ? up.plan.When(UpgradeFx.StripOff, 2) : -1f;
            bool want = from >= 0f && u >= from;
            if (want == up.hidden) return;
            up.hidden = want;
            if (want) BoxView.HiddenPieces.Add(up.seed); else BoxView.HiddenPieces.Remove(up.seed);
            RefreshBox();
        }

        PieceData PieceOfLot(Lot l)
        {
            var L = Layout;
            if (L == null || l == null) return null;
            foreach (var p in L.pieces) if (p.kind == PieceKind.Home && Mathf.Abs(p.x - l.x) < 1e-3f && Mathf.Abs(p.z - l.z) < 1e-3f) return p;
            return null;
        }

        /// <summary>The household of a lot (the head the home was given, their partner, their kids under 12), heads first.</summary>
        List<(int key, bool kid)> HouseholdOf(Lot l)
        {
            var r = new List<(int, bool)>();
            var hs = sim.State.settle?.homes;
            if (hs == null) return r;
            int head = -1;
            foreach (var h in hs) if (h.lot == l.id) { head = h.head; break; }
            if (head < 0) return r;
            Notable hn = null; foreach (var n in sim.State.notables) if (n.id == head) hn = n;
            if (hn == null || !hn.alive) return r;
            r.Add((hn.id, false));
            if (hn.partnerId >= 0) foreach (var n in sim.State.notables) if (n.id == hn.partnerId && n.alive) r.Add((n.id, false));
            foreach (var n in sim.State.notables) if (n.alive && n.parentId == hn.id && n.age < 12f) r.Add((n.id, true));
            return r;
        }

        /// <summary>The beat's frame of a home drawn in (set, era, look) on piece <paramref name="p"/> (box x, z).</summary>
        static RoofHouse FrameOf(PieceData p, HouseSet set, Era era, int look, float w = -1f, float d = -1f) =>
            HouseLookFrames.House(set, era, look, w > 0f ? w : p.w, d > 0f ? d : p.d, p.Pos, LotDir(p, 0f, -1f), 1);

        bool UpgradeOnScreen(Vector2 xz, float y)
        {
            var cam = Camera.main; var box = LandBox;
            if (cam == null || box == null) return false;
            var w = box.Root.TransformPoint(new Vector3(xz.x, box.SurfaceHeight(xz.x, xz.y) + y, xz.y));
            var v = cam.WorldToViewportPoint(w);
            return v.z > 0f && v.x > 0.1f && v.x < 0.9f && v.y > 0.12f && v.y < 0.88f;
        }

        // ================================================================== starting the beat (null = started, else why not)
        string TryHouseUpgrade(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            var st = sim.Settlement;
            var lot = st?.LookPending;
            if (lot == null) return "no house pending";
            foreach (var u0 in upgrades) if (u0.lotId == lot.id && scenes.Contains(u0.s)) return "its beat plays already";
            var p = PieceOfLot(lot);
            if (p == null) return "the pending home is not drawn";
            if (!st.NextLookOf(lot, out var toEra, out int toLook)) return "no next look";
            bool first = st.LookPendingIsEraFirst;
            var beat = HouseUpgradePick.Pick(lot.houseSet, lot.lookEra, lot.look, toEra, toLook, first);
            var front = LotDir(p, 0f, -1f);
            if (!force)
            {
                if (Hour < 8f || Hour >= 16f) return "not daylight (8-16 h)";
                var weather = planner.WeatherOn(now.day);
                if (weather is Weather.KeeperRain or Weather.Storm or Weather.Snow) return "wet";
                if (HeldMomentStage.BusyReason() is string busy) return "busy: " + busy;
                if (clock - lastUpgradeAt < UpgradeGap) return "a beat played less than 10 minutes ago";
                if (Vector2.Dot(front, ToCam(p.Pos)) < -0.2f) return "its door faces away from the camera";
                if (!UpgradeOnScreen(p.Pos, 0.15f)) return "the house is off screen";
            }
            if (ThingBusy(ThingUpgradeBase + lot.id % 100)) return "the house is busy";
            // the frame: the house as it stands now (R.b: the hut where the tent stands; R.d: the town house's footprint)
            RoofHouse house, after = default;
            switch (beat.step)
            {
                case RoofStep.TentToHut: house = FrameOf(p, lot.houseSet, toEra, 0, lot.w, lot.d); break;
                case RoofStep.UpAStorey: house = FrameOf(p, lot.houseSet, lot.lookEra, lot.look); after = FrameOf(p, lot.houseSet, toEra, 0, lot.w, lot.d); break;
                case RoofStep.CampBand: house = default; break;
                default: house = FrameOf(p, lot.houseSet, lot.lookEra, lot.look); break;
            }
            // the cast: the household's grown-ups first (B85.0), else the nearest free grown-ups
            var hh = HouseholdOf(lot);
            var door = beat.step == RoofStep.CampBand ? p.Pos : house.DoorAt;
            var taken = new List<int>();
            foreach (var a in acts) if (a.kind == ActivityKind.Fish) taken.Add(a.who.Key); // a fisher's doll stays at the water: the roof lift would play over the pond (town shot 2026-12-08)
            int Grown(Vector2 near)
            {
                foreach (var (k, kid) in hh)
                    if (!kid && !taken.Contains(k) && FreeFor(acts, k, near, force)) { taken.Add(k); return k; }
                int g = VGrown(acts, near, force, taken);
                if (g != Nobody) taken.Add(g);
                return g;
            }
            var c = new RoofCast { seed = lot.id };
            bool staged = beat.held && beat.step == RoofStep.FirstRoof;
            if (staged)
            {   // S.a: two neighbours roof it; the household is inside (they come out at the end)
                foreach (var (k, _) in hh) taken.Add(k);
                c.roofer = VGrown(acts, door, force, taken); if (c.roofer != Nobody) taken.Add(c.roofer);
                c.hander = VGrown(acts, door, force, taken); if (c.hander != Nobody) taken.Add(c.hander);
                taken.RemoveAll(k => hh.Exists(x => x.key == k) && !acts.Any(a => a.who.Key == k && a.kind == ActivityKind.Fish));
            }
            else
            {
                c.roofer = Grown(door);
                if (beat.step != RoofStep.CampBand) c.hander = Grown(door);
            }
            if (c.roofer == Nobody || beat.step != RoofStep.CampBand && c.hander == Nobody) return beat.step == RoofStep.CampBand ? "no grown-up free" : "two grown-ups needed";
            c.rooferAt = At(c.roofer).Value;
            if (c.hander != Nobody) c.handerAt = At(c.hander).Value;
            // the household at home (up to 3, by the door): they come out at the done beat
            foreach (var (k, kid) in hh)
            {
                if (c.household.Count >= 3 || taken.Contains(k) || k == c.roofer || k == c.hander) continue;
                if (!(At(k) is Vector2 hp) || (hp - door).magnitude > (staged ? 1.2f : 0.5f) || byKey.ContainsKey(k)) continue;
                c.household.Add(k); c.householdKid.Add(kid); taken.Add(k);
            }
            if (staged)
            {   // S.a: up to 6 neighbours in the line, 3 kids, the eldest
                foreach (int g in VPick(acts, door, a => IsGrown(a), 6, force, taken)) { c.neighbours.Add(g); c.neighboursAt.Add(At(g).Value); taken.Add(g); }
                if (c.neighbours.Count == 0) return "no neighbours free for the line";
                foreach (int k in VKids(acts, door, 3, force, taken)) { c.lineKids.Add(k); c.lineKidsAt.Add(At(k).Value); taken.Add(k); }
                int eldest = Nobody; float age = -1f;
                foreach (int g in VPick(acts, door, a => IsGrown(a), 8, force, taken))
                    foreach (var n in sim.State.notables) if (n.id == g && n.age > age) { age = n.age; eldest = g; }
                if (eldest != Nobody) { c.eldest = eldest; c.eldestAt = At(eldest).Value; taken.Add(eldest); }
            }
            else if (beat.step != RoofStep.CampBand && (force && upgradeVariant == "kids" || !force && BeatHash.U01((int)(now.day & 0x7fffffff), lot.id, 8971) < Often))
            {   // L.a: 1-2 free kids within 1.5 u watch from a short fence 0.28 u out, past the wall's end away from the ladder (the clip's fence;
                // [est] the fence is drawn for the beat: owner call)
                var kids = VKids(acts, door, 2, force, taken);
                for (int i = 0; i < kids.Count; i++)
                {
                    if (!force && (At(kids[i]).Value - door).magnitude > 1.5f) continue;
                    c.kids.Add(kids[i]); taken.Add(kids[i]);
                    c.kidSeats.Add(house.Ground(-house.side * (house.w * 0.5f + 0.1f - 0.13f * c.kidSeats.Count), 0.28f));
                }
                c.fenceFace = house.RoofXZ(house.StandU, 0.4f);
                c.fenceTop = VillageGeo.FenceTop;
            }
            if (beat.step == RoofStep.CampBand)
                foreach (var (k, kid) in hh) if (kid && !taken.Contains(k) && At(k) is Vector2 kp && (kp - p.Pos).magnitude < 1.5f && (force || FreeFor(acts, k, kp, false))) { c.dotKid = k; c.dotKidAt = kp; break; }
            // build it
            RoofPlan plan;
            CampScene s;
            switch (beat.step)
            {
                case RoofStep.TentToHut: s = HouseUpgradeScenes.TentToHut(c, house, lot.houseSet == HouseSet.C, time, out plan); break;
                case RoofStep.UpAStorey: s = HouseUpgradeScenes.UpAStorey(c, house, after, time, out plan); break;
                case RoofStep.CampBand: s = HouseUpgradeScenes.CampBand(c, p.Pos, ToCam(p.Pos), time, out plan); break;
                case RoofStep.FirstRoof: s = HouseUpgradeScenes.FirstRoof(c, house, time, out plan); break;
                default: s = HouseUpgradeScenes.Roofing(c, house, beat.stone, time, out plan); break;
            }
            s.kind = lot.id;
            var up = new Upgrade { s = s, plan = plan, beat = beat, lotId = lot.id, seed = p.seed, pos = p.Pos, yaw = p.yaw, w = p.w, d = p.d, set = lot.houseSet, era = p.era, look = p.houseLook };
            up.tentR = Mathf.Clamp(Mathf.Min(p.w, p.d) * 0.42f, 0.14f, 0.38f); up.tentH = Mathf.Clamp(Mathf.Min(p.w, p.d) * 1.1f, 0.42f, 0.66f);
            if (c.kids.Count > 0)
            {
                float u0 = -house.side * (house.w * 0.5f + 0.17f), u1 = -house.side * (house.w * 0.5f + 0.1f - 0.13f * (c.kids.Count - 1) - 0.07f);
                up.fenceA = house.Ground(u0, 0.28f); up.fenceB = house.Ground(u1, 0.28f); up.fence = true;
            }
            up.hip = lot.houseSet == HouseSet.A && p.era == Era.Village && p.houseLook == 0 && beat.step != RoofStep.TentToHut;
            Add(Thing(s, ThingUpgradeBase + lot.id % 100));
            if (!scenes.Contains(s)) return "refused (bedtime or a meal)";
            upgrades.Add(up);
            lastUpgradeAt = clock;
            UpgradeLiftMax = 0f;
            UpgradesStarted++;
            LastUpgrade = $"{beat.Name}: {s.use}, lot {lot.id}, {s.Length:0} s, roofer {c.roofer}, hander {c.hander}, household {c.household.Count}, kids {c.kids.Count}, line {c.neighbours.Count}";
            if (staged || beat.held && beat.step == RoofStep.CampBand)
            {   // B85.3: the staged first is a held moment: the #783 lean toward the house's camera side
                var sc = s;
                var stg = new MomentStaging { Focus = () => FocusNow(sc), Cast = into => CastDrawn(sc, into) };
                HeldMomentLean.BeginScene(stg, -897000 - lot.id, () => scenes.Contains(sc), force, force);
            }
            return null;
        }

        /// <summary>A household member may take their part: free (or a cheat: drawn and not in a scene) and near enough.</summary>
        bool FreeFor(IReadOnlyList<PersonActivity> acts, int key, Vector2 near, bool force)
        {
            foreach (var a in acts)
            {
                if (a.who.Key != key) continue;
                if (!(At(key) is Vector2 p) || (p - near).magnitude > (force ? 9f : BorrowReach)) return false;
                if (a.kind == ActivityKind.Fish) return false;
                return force ? !byKey.ContainsKey(key) && a.hunt == HuntPhase.None && a.tent == TentPhase.None && !HeldElsewhere(a) : VFree(a);
            }
            return false;
        }

        // ================================================================== the effects (CampFxKind.House)
        void FireHouseUpgrade(CampScene s, in CampFx f)
        {
            Upgrade up = null;
            foreach (var u in upgrades) if (u.s == s) up = u;
            if (up == null) return;
            if ((UpgradeFx)f.count == UpgradeFx.Done) CompleteUpgrade(up);
        }

        /// <summary>The done beat: CompletePendingLook once, the house back in the box (in its new look).</summary>
        void CompleteUpgrade(Upgrade up)
        {
            if (up.completed) return;
            up.completed = true;
            var st = sim != null ? sim.Settlement : null;
            if (st != null && st.LookPending != null && st.LookPending.id == up.lotId)
            {
                beatCompleted.Add(up.lotId);
                st.CompletePendingLook();
                UpgradesCompleted++;
            }
            if (up.hidden) { BoxView.HiddenPieces.Remove(up.seed); up.hidden = false; }
            if (pileFullLot == up.lotId) pileFullLot = 0;
            RefreshBox();
        }

        /// <summary>B85.5: the sim finished <paramref name="lotId"/> while nobody watched its beat: the trace (the ladder leaning, loose material
        /// in the old roof's colour under the eave) until dusk, and a Dust puff (it may be on screen).</summary>
        void OffCameraDone(int lotId)
        {
            var st = sim.Settlement;
            var l = st.LotById(lotId);
            var p = PieceOfLot(l);
            if (l == null || p == null || l.lookEra == Era.Camp || l.lookMonth != sim.State.month) return; // let go without its look (a cheat moved the pending home): no trace
            // the look it had (the trace's colour): the last change before this one
            var house = FrameOf(p, l.houseSet, l.lookEra, l.look);
            string old = l.lookEra == Era.Town ? (l.look > 0 ? "Terracotta" : l.houseSet == HouseSet.C ? "Shingle" : "Thatch") : l.look > 0 ? (l.houseSet == HouseSet.C ? "Turf" : "ThatchOld") : "Hide";
            var flecks = new Vector2[3 + Mathf.Abs(lotId) % 3];
            for (int i = 0; i < flecks.Length; i++)
            {
                float a = (i / (float)(flecks.Length - 1) - 0.5f) * 0.9f;
                flecks[i] = house.Ground(house.LadderU + house.side * 0.05f + a * 0.2f, 0.03f + 0.1f * BeatHash.U01(lotId, i, 8975));
            }
            LeaveTrace(lotId, house.LadderFoot, house.LadderTopXZ, house.LadderTopY, flecks, UpCol(old));
            var box = LandBox;
            if (box != null)
            {
                var w = box.Root.TransformPoint(new Vector3(p.x, box.SurfaceHeight(p.x, p.z) + 0.02f, p.z));
                var o = PuffOptions.Default; o.count = 6; o.groundY = w.y;
                HitFx.Puff(PuffKind.Dust, w, Vector3.up, 1.2f, o);
            }
            TracesLeft++;
        }

        void LeaveTrace(int lotId, Vector2 foot, Vector2 top, float topY, Vector2[] flecks, Color col)
        {
            traces.RemoveAll(t => t.lotId == lotId);
            traces.Add(new UpgradeTrace { lotId = lotId, foot = foot, top = top, topY = topY, flecks = flecks, col = col, day = now.day, hour = Hour });
            while (traces.Count > 3) traces.RemoveAt(0); // B85.5: at most 3 houses, the most recent
        }

        // ================================================================== colours and meshes
        /// <summary>B85.1's colours by palette name (render.py's PAL and _derived, the names AnimBench's clips use).</summary>
        static Color UpCol(string name)
        {
            static Color M(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);
            switch (name)
            {
                case "ThatchOld": return M(Palette.Thatch, Palette.Loam, 0.38f);
                case "Thatch": return Palette.Thatch;
                case "Turf": return Palette.GrassB;
                case "Shingle": return M(Palette.WoodLight, Palette.Rock, 0.45f);
                case "Terracotta": return Palette.Terracotta;
                case "Slate": return Palette.Slate;
                case "Daub": return M(Palette.PlasterWarm, Palette.Loam, 0.42f);
                case "Wattle": return M(Palette.Bark, Palette.Thatch, 0.35f);
                case "Plaster": return Palette.Plaster;
                case "PlasterWarm": return Palette.PlasterWarm;
                case "Loam": return Palette.Loam;
                case "Tar": return M(Palette.Timber, Palette.Iron, 0.45f);
                case "FaluRed": return M(Palette.Terracotta, Palette.Ember, 0.35f);
                case "Ochre": return M(Palette.Thatch, Palette.PlasterWarm, 0.35f);
                case "Stone": return Palette.Stone;
                case "Hide": return Palette.Hide;
                case "RockLight": return Palette.RockLight;
                default: return Palette.Timber;
            }
        }

        static readonly Color UpDark = new Color(0.075f, 0.062f, 0.055f);

        Mesh UpMesh(int key, System.Action<MeshBuilder> build)
        {
            if (upgradeMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(8970 + key);
            build(mb);
            m = mb.ToMesh("Upgrade_" + key); m.hideFlags = HideFlags.DontSave;
            return upgradeMeshes[key] = m;
        }

        /// <summary>A pile or carried item (centred on the origin): <paramref name="kind"/> as RoofItem.kind (0/7 the step's roofing, 1 a timber,
        /// 2 a hurdle panel, 3 a turf square, 4 the rolled tent or pelt), in <paramref name="item"/>'s material.</summary>
        Mesh ItemMesh(int kind, string item)
        {
            int key = 100 + kind * 32 + (item == null ? 0 : (Mathf.Abs(item.GetHashCode()) % 31) + 1);
            return UpMesh(key, mb =>
            {
                var col = UpCol(item);
                switch (kind == 7 ? 0 : kind)
                {
                    case 1: Pieces.Log(mb, Vector3.zero, 0.011f, 0.13f, 0f, Palette.Timber); break;
                    case 2:
                    {
                        var c = Color.Lerp(Palette.Thatch, Palette.WoodLight, 0.4f);
                        for (int r = 0; r < 3; r++) mb.Box(new Vector3(0f, -0.02f + r * 0.02f, 0f), new Vector3(0.08f, 0.013f, 0.007f), r % 2 == 1 ? c : Color.Lerp(c, Palette.Bark, 0.25f));
                        foreach (float x in new[] { -0.035f, 0f, 0.035f }) mb.Box(new Vector3(x, 0f, 0f), new Vector3(0.006f, 0.064f, 0.006f), Palette.Bark);
                        break;
                    }
                    case 3: mb.Box(new Vector3(0f, -0.004f, 0f), new Vector3(0.05f, 0.022f, 0.045f), Palette.Loam); mb.Box(new Vector3(0f, 0.009f, 0f), new Vector3(0.052f, 0.006f, 0.047f), Palette.GrassB); break;
                    case 4: Pieces.Log(mb, Vector3.zero, 0.018f, 0.08f, 0f, Palette.Hide); break;
                    default:
                        if (item == "Thatch" || item == "ThatchOld")
                        {   // a straw bundle tied with a dark band
                            Pieces.Log(mb, Vector3.zero, 0.017f, 0.075f, 0f, col);
                            mb.Box(Vector3.zero, new Vector3(0.037f, 0.037f, 0.008f), Palette.Bark);
                        }
                        else if (item == "Turf") { mb.Box(new Vector3(0f, -0.004f, 0f), new Vector3(0.05f, 0.022f, 0.045f), Palette.Loam); mb.Box(new Vector3(0f, 0.009f, 0f), new Vector3(0.052f, 0.006f, 0.047f), Palette.GrassB); }
                        else if (item == "Hide") Pieces.Log(mb, Vector3.zero, 0.018f, 0.08f, 0f, Palette.Hide);
                        else
                        {   // a stack of shingles, tiles or slates (three layers), tied
                            for (int r = 0; r < 3; r++) mb.Box(new Vector3(0f, -0.012f + r * 0.012f, 0f), new Vector3(0.06f, 0.01f, 0.04f), r % 2 == 1 ? col : Color.Lerp(col, Palette.Bark, 0.15f));
                            mb.Box(Vector3.zero, new Vector3(0.008f, 0.04f, 0.042f), Palette.Bark);
                        }
                        break;
                }
            });
        }

        /// <summary>A ladder of <paramref name="rungs"/> rungs along +z from the origin (its foot), <paramref name="len"/> long; the rails along x ±0.022.</summary>
        Mesh LadderMesh(float len, int rungs)
        {
            int key = 20000 + Mathf.RoundToInt(len * 1000f) * 16 + Mathf.Clamp(rungs, 1, 15);
            return UpMesh(key, mb =>
            {
                foreach (float x in new[] { -0.022f, 0.022f }) mb.Box(new Vector3(x, 0f, len * 0.5f), new Vector3(0.008f, 0.008f, len), Palette.WoodLight);
                for (int i = 1; i <= rungs; i++) { float z = len * i / (rungs + 1f); mb.Box(new Vector3(0f, 0f, z), new Vector3(0.044f, 0.006f, 0.006f), Palette.Timber); }
            });
        }

        // ---- the roof's pieces, in box x, z with y above the house's ground
        static float HalfAt(in RoofHouse h, bool hip, float f) => hip ? Mathf.Max((h.w - h.d) * 0.5f, h.w * 0.5f + h.over - f * h.Run) : h.w * 0.5f + h.over * 0.6f;

        static Vector3 RoofP(in RoofHouse h, float u, float f, int slope, float up)
        {
            var xz = h.centre + h.front * (slope * h.Run * (1f - f)) + h.Along * u;
            return new Vector3(xz.x, h.TopY(f) + up, xz.y);
        }

        static Vector3 Inside(in RoofHouse h) => new Vector3(h.centre.x, h.eave * 0.5f, h.centre.y);

        /// <summary>Band [f0, f1] of a roof (both slopes; a hip roof's ends too) <paramref name="up"/> over its surface, a lip at the eave.</summary>
        static void Band(MeshBuilder mb, in RoofHouse h, bool hip, float f0, float f1, float up, Color col, bool back = true)
        {
            var ins = Inside(h);
            float a0 = HalfAt(h, hip, f0), a1 = HalfAt(h, hip, f1);
            for (int sl = 1; sl >= (back ? -1 : 1); sl -= 2)
            {
                mb.QuadOut(RoofP(h, -a0, f0, sl, up), RoofP(h, a0, f0, sl, up), RoofP(h, a1, f1, sl, up), RoofP(h, -a1, f1, sl, up), ins, col);
                if (f0 <= 1e-3f)
                {
                    var dn = new Vector3(0f, -0.012f, 0f);
                    mb.QuadOut(RoofP(h, -a0, f0, sl, up) + dn, RoofP(h, a0, f0, sl, up) + dn, RoofP(h, a0, f0, sl, up), RoofP(h, -a0, f0, sl, up), ins, Color.Lerp(col, Color.black, 0.15f));
                }
            }
            if (!hip) return;
            foreach (float e in new[] { -1f, 1f }) // the hip's ends: the same band between the two slopes' corners
                mb.QuadOut(RoofP(h, e * a0, f0, 1, up), RoofP(h, e * a0, f0, -1, up), RoofP(h, e * a1, f1, -1, up), RoofP(h, e * a1, f1, 1, up), ins, col);
        }

        /// <summary>The rafters (5 across) and a batten over band [f0, f1] of the camera-facing slope.</summary>
        static void Rafters(MeshBuilder mb, in RoofHouse h, bool hip, float f0, float f1, float up)
        {
            float a = Mathf.Min(HalfAt(h, hip, f0), HalfAt(h, hip, f1)) - 0.015f;
            for (int i = 0; i < 5; i++)
            {
                float u = Mathf.Lerp(-a, a, i / 4f);
                var p0 = RoofP(h, u, f0, 1, up); var p1 = RoofP(h, u, f1, 1, up);
                mb.Box((p0 + p1) * 0.5f, new Vector3(0.009f, 0.009f, (p1 - p0).magnitude), Palette.Timber, Quaternion.LookRotation(p1 - p0));
            }
            var m = RoofP(h, 0f, (f0 + f1) * 0.5f, 1, up + 0.006f);
            var along = new Vector3(h.Along.x, 0f, h.Along.y);
            mb.Box(m, new Vector3(0.007f, 0.006f, 2f * a + 0.02f), Color.Lerp(Palette.Timber, Palette.WoodLight, 0.4f), Quaternion.LookRotation(along));
        }

        /// <summary>The dark inside under a roof frame: both slopes' undersides and (a gable roof) the gables' inner faces, just under the surface.</summary>
        static void DarkRoof(MeshBuilder mb, in RoofHouse h, bool hip)
        {
            Band(mb, h, hip, 0f, 1f, -0.004f, UpDark);
            if (hip) return;
            foreach (float e in new[] { -1f, 1f })
            {
                float u = e * h.w * 0.5f;
                var a = RoofP(h, u, h.over / h.Run, 1, -0.006f); var b = RoofP(h, u, h.over / h.Run, -1, -0.006f); var top = RoofP(h, u, 1f, 1, -0.006f);
                mb.TriOut(a, b, top, Inside(h), UpDark);
            }
        }

        /// <summary>A flat dark quad over the house's footprint at height <paramref name="y"/> (R.b's floor, R.d's upper floor boards).</summary>
        static void Floor(MeshBuilder mb, RoofHouse h, float y, Color col)
        {
            Vector3 P(float u, float o) { var xz = h.centre + h.Along * u + h.front * o; return new Vector3(xz.x, y, xz.y); }
            float a = h.w * 0.5f - 0.01f, b = h.Half - 0.01f;
            mb.QuadOut(P(-a, -b), P(a, -b), P(a, b), P(-a, b), new Vector3(h.centre.x, y - 1f, h.centre.y), col);
        }

        /// <summary>Wall panel <paramref name="i"/> of the camera-facing wall from <paramref name="y0"/> to <paramref name="y1"/>, just off the wall,
        /// with the door and the front window left open (<paramref name="holes"/>: u0, u1, y0, y1).</summary>
        static void Panel(MeshBuilder mb, RoofHouse h, int i, float y0, float y1, Color col, List<Vector4> holes)
        {
            float u0 = h.PanelU(i) - h.w / 6f, u1 = h.PanelU(i) + h.w / 6f;
            var cuts = new List<float> { u0, u1 };
            foreach (var o in holes) { if (o.x > u0 && o.x < u1) cuts.Add(o.x); if (o.y > u0 && o.y < u1) cuts.Add(o.y); }
            cuts.Sort();
            Vector3 P(float u, float y) { var xz = h.Ground(u, 0.006f); return new Vector3(xz.x, y, xz.y); }
            var ins = new Vector3(h.centre.x, (y0 + y1) * 0.5f, h.centre.y);
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float a = cuts[k], b = cuts[k + 1];
                if (b - a < 1e-4f) continue;
                float mid = (a + b) * 0.5f;
                var ys = new List<(float, float)> { (y0, y1) };
                foreach (var o in holes)
                {
                    if (mid < o.x || mid > o.y) continue;
                    var next = new List<(float, float)>();
                    foreach (var (lo, hi) in ys)
                    {
                        if (o.w <= lo || o.z >= hi) { next.Add((lo, hi)); continue; }
                        if (o.z > lo) next.Add((lo, o.z));
                        if (o.w < hi) next.Add((o.w, hi));
                    }
                    ys = next;
                }
                foreach (var (lo, hi) in ys) if (hi - lo > 1e-4f) mb.QuadOut(P(a, lo), P(b, lo), P(b, hi), P(a, hi), ins, col);
            }
        }

        /// <summary>A home look's mesh in its lot's frame (origin = the lot's middle on the ground), its roof cut off above <paramref name="clipY"/>.</summary>
        static Mesh BodyMesh(HouseSet set, Era era, int look, float w, float d, int seed, float clipY)
        {
            var mb = MeshBuilder.Rent(seed * 13 + 897);
            Pieces.DrawHouseLook(mb, set, era, look, false, w, d, seed);
            var v = mb.verts; var keep = new List<int>(mb.tris.Count);
            for (int i = 0; i + 2 < mb.tris.Count; i += 3)
            {
                int a = mb.tris[i], b = mb.tris[i + 1], c = mb.tris[i + 2];
                if ((v[a].y + v[b].y + v[c].y) / 3f <= clipY && Mathf.Max(v[a].y, Mathf.Max(v[b].y, v[c].y)) <= clipY + 0.04f) { keep.Add(a); keep.Add(b); keep.Add(c); }
            }
            mb.tris.Clear(); mb.tris.AddRange(keep);
            var m = mb.ToMesh("Upgrade_body"); m.hideFlags = HideFlags.DontSave;
            mb.Free();
            return m;
        }

        Mesh Built(System.Action<MeshBuilder> build, string name)
        {
            var mb = MeshBuilder.Rent(8977);
            build(mb);
            var m = mb.ToMesh(name); m.hideFlags = HideFlags.DontSave;
            mb.Free();
            return m;
        }

        /// <summary>The upgrade's meshes, built once on first draw.</summary>
        void BuildUpgrade(Upgrade up)
        {
            if (up.built) return;
            up.built = true;
            var plan = up.plan; var b = up.beat;
            if (plan.step == RoofStep.CampBand)
            {
                for (int i = 0; i < 3; i++) { int k = i; up.arcs[i] = Built(mb => TentBand(mb, up.pos, plan.house.front, up.tentR, up.tentH, (k - 1) * 50f - 25f, (k - 1) * 50f + 25f, UpCol(b.band ?? "Ochre")), "Upgrade_arc"); }
                return;
            }
            var roof = plan.step == RoofStep.UpAStorey ? plan.after : plan.house;
            bool hip = up.hip && plan.step != RoofStep.UpAStorey;
            var newCol = UpCol(b.roofNew); var oldCol = UpCol(b.roofOld);
            for (int k = 0; k < 3; k++)
            {
                float f0 = k / 3f, f1 = (k + 1) / 3f; int kk = k;
                up.stripNew[k] = Built(mb => Band(mb, roof, hip, f0, f1, 0.012f, newCol), "Upgrade_strip");
                up.rafters[k] = Built(mb => Rafters(mb, roof, hip, f0, f1, 0.006f), "Upgrade_rafters");
                up.darkBand[k] = Built(mb => Band(mb, roof, hip, f0, f1, 0.003f, UpDark, false), "Upgrade_dark");
                up.bandCentre[k] = RoofP(roof, 0f, (f0 + f1) * 0.5f, 1, 0.012f);
                if (plan.step == RoofStep.UpAStorey) up.stripOld[k] = Built(mb => Band(mb, plan.house, false, f0, f1, 0.012f, oldCol), "Upgrade_old");
            }
            // the wall panels (the door and the front window left open): HomeLookFace of the house as it stands (R.d: the town house)
            var face = new List<Vector4>();
            var wallH = plan.step == RoofStep.UpAStorey ? plan.after : plan.house;
            bool stepped = plan.step == RoofStep.UpAStorey || plan.step == RoofStep.TentToHut; // the walls brushed are the new house's
            var probe = new PieceData { kind = PieceKind.Home, houseSet = up.set, era = stepped ? b.toEra : up.era, houseLook = stepped ? 0 : up.look, w = up.w, d = up.d };
            if (Pieces.HomeLookFace(probe, out var hf))
            {
                // lot +x is the frame's Along: a lot x is a frame u less the roof body's middle
                float cx = Vector2.Dot(wallH.centre - up.pos, wallH.Along);
                face.Add(new Vector4(hf.doorX - cx - 0.035f, hf.doorX - cx + 0.035f, 0f, hf.doorTop + 0.01f));
                face.Add(new Vector4(hf.windowX - cx - 0.04f, hf.windowX - cx + 0.04f, hf.windowY - hf.windowH * 0.6f, hf.windowY + hf.windowH * 0.6f));
            }
            bool stone = b.stone;
            up.panelTop = wallH.eave * 0.97f; up.stoneTop = stone ? wallH.eave * 0.52f : 0f;
            var wallCol = UpCol(b.wallNew ?? "Plaster");
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                up.panels[i] = Built(mb => Panel(mb, wallH, ii, stone ? up.stoneTop : 0.02f, up.panelTop, wallCol, face), "Upgrade_panel");
                if (stone) up.stones[i] = Built(mb => Panel(mb, wallH, ii, 0.02f, up.stoneTop, UpCol(b.lowNew ?? "Stone"), face), "Upgrade_stone");
            }
            if (plan.step == RoofStep.TentToHut || plan.step == RoofStep.UpAStorey)
            {
                up.darkNew = Built(mb => DarkRoof(mb, roof, false), "Upgrade_darkroof");
                up.floor = Built(mb => Floor(mb, roof, 0.004f, UpDark), "Upgrade_floor");
            }
            if (plan.step == RoofStep.UpAStorey)
            {
                up.darkOld = Built(mb => DarkRoof(mb, plan.house, false), "Upgrade_darkold");
                up.upperFloor = Built(mb => Floor(mb, plan.after, plan.house.eave + 0.006f, Color.Lerp(UpDark, Palette.Timber, 0.35f)), "Upgrade_upper");
                up.posts = Built(mb =>
                {
                    var a = plan.after; float y0 = plan.house.eave, y1 = a.eave;
                    foreach (float su in new[] { -1f, 1f }) foreach (float so in new[] { -1f, 1f })
                    {
                        var xz = a.centre + a.Along * (su * (a.w * 0.5f - 0.012f)) + a.front * (so * (a.Half - 0.012f));
                        mb.Box(new Vector3(xz.x, (y0 + y1) * 0.5f, xz.y), new Vector3(0.022f, y1 - y0, 0.022f), Palette.Timber);
                    }
                }, "Upgrade_posts");
                up.oldBody = BodyMesh(up.set, up.era, up.look, up.w, up.d, up.seed, plan.house.eave + 0.004f);
                up.newBody = BodyMesh(up.set, b.toEra, 0, up.w, up.d, up.seed, plan.after.eave + 0.004f);
            }
            if (plan.step == RoofStep.TentToHut)
            {
                var hb = plan.house;
                up.newBody = BodyMesh(up.set, b.toEra, 0, up.w, up.d, up.seed, hb.eave + 0.004f);
                up.tent = Built(mb => Pieces.Teepee(mb, Vector3.zero, up.tentR, up.tentH, up.seed % 2 == 0 ? Palette.Hide : Palette.Canvas, 0f, up.seed), "Upgrade_tent");
            }
        }

        /// <summary>R.c: an arc of the painted band round a tent (a cone of radius <paramref name="r"/>, height <paramref name="h"/>) from angle
        /// <paramref name="a0"/> to <paramref name="a1"/> (degrees from <paramref name="toCam"/>), centred on the tent's middle (x, z) with y up.</summary>
        static void TentBand(MeshBuilder mb, Vector2 at, Vector2 toCam, float r, float h, float a0, float a1, Color col)
        {
            float y0 = h * 0.24f, y1 = h * 0.3f;
            float r0 = r * (1f - y0 / h) + 0.006f, r1 = r * (1f - y1 / h) + 0.006f;
            float baseAng = Mathf.Atan2(toCam.y, toCam.x);
            int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / 8f));
            var ins = new Vector3(at.x, (y0 + y1) * 0.5f, at.y);
            for (int i = 0; i < n; i++)
            {
                float t0 = baseAng + Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)n), t1 = baseAng + Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (i + 1) / (float)n);
                Vector3 P(float t, float rr, float y) => new Vector3(at.x + Mathf.Cos(t) * rr, y, at.y + Mathf.Sin(t) * rr);
                mb.QuadOut(P(t0, r0, y0), P(t1, r0, y0), P(t1, r1, y1), P(t0, r1, y1), ins, col);
            }
        }

        // ================================================================== drawn (AfterDolls)
        Transform UPiece(Transform root, Material material, ref int i, Mesh mesh)
        {
            while (i < upgradePool.Count && upgradePool[i] == null) upgradePool.RemoveAt(i);
            while (upgradePool.Count <= i)
            {
                var go = new GameObject("House upgrade") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                upgradePool.Add(go.transform);
            }
            var t = upgradePool[i++];
            if (t.parent != root) t.SetParent(root, false);
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().sharedMaterial = material;
            t.gameObject.SetActive(true);
            t.localRotation = Quaternion.identity; t.localScale = Vector3.one; t.localPosition = Vector3.zero;
            return t;
        }

        void DrawUpgrades(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            int used = 0;
            Vector3 G3(Vector2 p, float h = 0f) => new Vector3(p.x, groundAt(p.x, p.y) + h, p.y);
            PegDollView V(CampScene s, int m) { var v = m >= 0 && m < s.Count ? pv.ViewOf(s.keys[m]) : null; return v != null && v.gameObject.activeInHierarchy ? v : null; }
            Vector3 Hands(PegDollView v) => (root.InverseTransformPoint(v.armR.TransformPoint(new Vector3(0f, -PegDoll.ArmLen * v.scale, 0f))) + root.InverseTransformPoint(v.armL.TransformPoint(new Vector3(0f, -PegDoll.ArmLen * v.scale, 0f)))) * 0.5f;
            var st = sim != null ? sim.Settlement : null;
            // the pending home's pile (B85.1: state, sized by the wait) and its ladder lying on it, when no beat draws it
            var pending = st?.LookPending;
            if (pending != null && !upgrades.Exists(u => u.lotId == pending.id && !u.completed) && PieceOfLot(pending) is PieceData pp && st.NextLookOf(pending, out var te, out int tl))
            {
                var beat = HouseUpgradePick.Pick(pending.houseSet, pending.lookEra, pending.look, te, tl, st.LookPendingIsEraFirst);
                bool first = beat.held;
                int max = st.IsCatchUp(pending) ? HouseLooks.CatchUpPendingMaxMonths : HouseLooks.PendingMaxMonths;
                int n = pileFullLot == pending.id ? HouseUpgradePick.PileFull(first) : HouseUpgradePick.PileItems(sim.State.month - st.LookPendingSince, max, first);
                if (beat.step == RoofStep.CampBand)
                {   // the camp's pile: a pot of ochre, a rolled pelt, a short hurdle
                    var toCam = ToCam(pp.Pos);
                    var at = pp.Pos + new Vector2(toCam.x * Mathf.Cos(75f * Mathf.Deg2Rad) - toCam.y * Mathf.Sin(75f * Mathf.Deg2Rad), toCam.x * Mathf.Sin(75f * Mathf.Deg2Rad) + toCam.y * Mathf.Cos(75f * Mathf.Deg2Rad)) * (HouseUpgradeScenes.TentR + 0.12f);
                    var t0 = UPiece(root, material, ref used, ItemMesh(4, "Hide")); t0.localPosition = G3(at, 0.018f);
                    var t1 = UPiece(root, material, ref used, ItemMesh(2, null)); t1.localPosition = G3(at + toCam * 0.06f, 0.032f);
                }
                else
                {
                    var house = beat.step == RoofStep.TentToHut ? FrameOf(pp, pending.houseSet, te, 0, pending.w, pending.d) : FrameOf(pp, pending.houseSet, pending.lookEra, pending.look);
                    var pile = house.PileAt;
                    if (first)
                    {   // S.a's pile: 0.6-0.8 u out toward the line's far end (as FirstRoof places it for 6 in the line)
                        var lineDir = (house.Along * house.side * 0.8f + house.front * 0.6f).normalized;
                        pile = house.LadderFoot + lineDir * (0.26f + MomentStagePlan.PassGap * 5f);
                    }
                    var along = new Vector3(house.Along.x, 0f, house.Along.y);
                    for (int i = 0; i < n; i++)
                    {
                        int kind = beat.step == RoofStep.TentToHut && i < 2 ? (pending.houseSet == HouseSet.C ? 3 : 2) : beat.step == RoofStep.UpAStorey && i < 2 ? 1 : 0;
                        var spot = pile + house.Along * ((i % 3 - 1) * 0.03f);
                        var t = UPiece(root, material, ref used, ItemMesh(kind, beat.item));
                        t.localPosition = G3(spot, 0.04f + 0.02f * (i / 3)); t.localRotation = Quaternion.LookRotation(along);
                    }
                    if (!first && beat.step != RoofStep.TentToHut)
                    {
                        float len = house.LadderTopY / Mathf.Cos(Mathf.Atan(RoofGeo.LadderLean)) ;
                        var t = UPiece(root, material, ref used, LadderMesh(len, house.Rungs));
                        t.localPosition = G3(pile - house.Along * (len * 0.5f), 0.05f + 0.02f * ((n - 1) / 3)); t.localRotation = Quaternion.LookRotation(along);
                    }
                }
            }
            // the traces: the ladder leaning, the loose material
            foreach (var tr in traces)
            {
                var foot = G3(tr.foot); var top = G3(tr.top, tr.topY);
                var t = UPiece(root, material, ref used, LadderMesh((top - foot).magnitude, Mathf.Max(1, Mathf.RoundToInt(tr.topY / RoofGeo.RungUp))));
                var dir = top - foot; var outw = new Vector3(tr.foot.x - tr.top.x, 0f, tr.foot.y - tr.top.y);
                t.localPosition = foot; t.localRotation = Quaternion.LookRotation(dir, outw.sqrMagnitude > 1e-6f ? outw : Vector3.up);
                if (tr.flecks != null)
                    foreach (var f in tr.flecks)
                    {
                        var ft = UPiece(root, material, ref used, UpMesh(9000 + Mathf.Abs(tr.col.GetHashCode()) % 997, mb => mb.Box(Vector3.zero, new Vector3(0.02f, 0.006f, 0.012f), tr.col)));
                        ft.localPosition = G3(f, 0.003f); ft.localRotation = Quaternion.Euler(0f, Mathf.Abs(f.x * 9973f) % 180f, 0f);
                    }
            }
            // the look-1 camp tents' painted band (view only: B85.1's camp step; the tent mesh has none)
            var L = Layout;
            if (L != null && sim != null && sim.State.era == Era.Camp)
                foreach (var p in L.pieces)
                {
                    if (p.kind != PieceKind.Home || p.era != Era.Camp || p.houseLook <= 0 || p.grow < 0.95f) continue;
                    float r = Mathf.Clamp(Mathf.Min(p.w, p.d) * 0.42f, 0.14f, 0.38f), h = Mathf.Clamp(Mathf.Min(p.w, p.d) * 1.1f, 0.42f, 0.66f);
                    var t = UPiece(root, material, ref used, UpMesh(30000 + Mathf.RoundToInt(r * 1000f) * 1000 + Mathf.RoundToInt(h * 1000f), mb => TentBand(mb, Vector2.zero, Vector2.down, r, h, -180f, 180f, UpCol("Ochre"))));
                    t.localPosition = G3(p.Pos);
                }
            foreach (var up in upgrades)
            {
                if (!scenes.Contains(up.s)) continue;
                BuildUpgrade(up);
                DrawOne(up, root, material, ref used, time - up.s.t0, groundAt, G3, V, Hands);
            }
            for (int i = used; i < upgradePool.Count; i++) if (upgradePool[i] != null) upgradePool[i].gameObject.SetActive(false);
        }

        void DrawOne(Upgrade up, Transform root, Material material, ref int used, float u, System.Func<float, float, float> groundAt, System.Func<Vector2, float, Vector3> G3,
            System.Func<CampScene, int, PegDollView> V, System.Func<PegDollView, Vector3> Hands)
        {
            var plan = up.plan; var s = up.s; var b = up.beat;
            float ground = groundAt(up.pos.x, up.pos.y);
            var at0 = new Vector3(0f, ground, 0f);
            Transform Put(Mesh m, ref int n) { var t = UPiece(root, material, ref n, m); t.localPosition = at0; return t; }
            // tests: how high the cast's dolls get over the ground (the roofer up the ladder: B85's motion), and how far they walk
            for (int m = 0; m < s.Count; m++)
            {
                var v = V(s, m); if (v == null) continue;
                var lp = root.InverseTransformPoint(v.transform.position);
                UpgradeLiftMax = Mathf.Max(UpgradeLiftMax, lp.y - groundAt(lp.x, lp.z));
            }
            // ---- the carried things
            for (int i = 0; i < plan.items.Count; i++)
            {
                var it = plan.items[i];
                if (!it.At(u, out var leg)) continue;
                Vector3 pos;
                switch (leg.kind)
                {
                    case RoofLegKind.Pile: case RoofLegKind.Laid: pos = G3(new Vector2(leg.at.x, leg.at.z), leg.at.y); break;
                    case RoofLegKind.Held: { var v = V(s, leg.member); if (v == null) continue; pos = Hands(v); break; }
                    default:
                    {
                        var v0 = V(s, leg.member); if (v0 == null) continue;
                        var a = Hands(v0);
                        Vector3 z;
                        if (leg.toMember >= 0) { var v1 = V(s, leg.toMember); if (v1 == null) continue; z = Hands(v1); }
                        else z = G3(new Vector2(leg.at.x, leg.at.z), leg.at.y);
                        float k = Mathf.Clamp01((u - leg.from) / Mathf.Max(1e-3f, leg.to - leg.from));
                        pos = Vector3.Lerp(a, z, k) + Vector3.up * (leg.h * 4f * k * (1f - k));
                        break;
                    }
                }
                string item = it.kind == 4 ? "Hide" : it.kind == 3 ? "Turf" : b.item;
                var t = UPiece(root, material, ref used, ItemMesh(it.kind, item));
                t.localPosition = pos; t.localRotation = Quaternion.LookRotation(new Vector3(plan.house.Along.x, 0f, plan.house.Along.y)); t.localScale = Vector3.one * it.scale;
            }
            // ---- the ladder: on the pile, swung up, leaning (it stays)
            if (plan.ladderUp >= 0f || plan.ladderLift >= 0f)
            {
                var foot = G3(plan.ladderFoot, 0f); var top = G3(plan.ladderTop, plan.ladderTopY);
                float len = (top - foot).magnitude;
                var lean = Quaternion.LookRotation(top - foot, new Vector3(plan.house.front.x, 0f, plan.house.front.y));
                var along = new Vector3(plan.house.Along.x, 0f, plan.house.Along.y);
                var lies = G3(plan.ladderLies, 0.06f) - along * (len * 0.5f);
                var flat = Quaternion.LookRotation(along);
                float k = plan.ladderLift < 0f || u < plan.ladderLift ? 0f : plan.ladderUp <= plan.ladderLift ? 1f : Mathf.Clamp01((u - plan.ladderLift) / (plan.ladderUp - plan.ladderLift));
                var t = UPiece(root, material, ref used, LadderMesh(len, Mathf.Max(1, Mathf.RoundToInt(plan.ladderTopY / RoofGeo.RungUp))));
                k = CampPose.Smooth(k);
                t.localPosition = Vector3.Lerp(lies, foot, k); t.localRotation = Quaternion.Slerp(flat, lean, k);
            }
            if (plan.step == RoofStep.CampBand)
            {
                for (int i = 0; i < 3; i++) if (plan.Count(UpgradeFx.BandArc, u) > i && up.arcs[i] != null) { var t = Put(up.arcs[i], ref used); t.localPosition = new Vector3(0f, ground, 0f); }
                foreach (var f in s.fx)
                {
                    if (f.kind != CampFxKind.House || u < f.time) continue;
                    var what = (UpgradeFx)f.count;
                    if (what == UpgradeFx.PeltUp) { var t = UPiece(root, material, ref used, ItemMesh(4, "Hide")); t.localPosition = G3(new Vector2(f.at.x, f.at.z), Mathf.Max(0.1f, f.at.y)); t.localRotation = Quaternion.LookRotation(new Vector3(plan.house.Along.x, 0f, plan.house.Along.y)); }
                    if (what == UpgradeFx.HurdleUp) { var t = UPiece(root, material, ref used, ItemMesh(2, null)); t.localPosition = G3(new Vector2(f.at.x, f.at.z), 0.032f); t.localRotation = Quaternion.LookRotation(new Vector3(plan.house.Along.x, 0f, plan.house.Along.y)); }
                    if (what == UpgradeFx.Dot) { var t = UPiece(root, material, ref used, UpMesh(9500, mb => mb.Ico(Vector3.zero, 0.007f, Vector3.one, UpCol("Ochre"), 0.05f))); t.localPosition = G3(new Vector2(f.at.x, f.at.z), Mathf.Max(0.08f, f.at.y)); }
                }
                return;
            }
            if (up.fence)
            {   // L.a's fence: two posts and two rails, the top rail at VillageGeo.FenceTop (until the kids have run off)
                up.fenceMesh ??= Built(mb =>
                {
                    var a = new Vector3(up.fenceA.x, 0f, up.fenceA.y); var bb = new Vector3(up.fenceB.x, 0f, up.fenceB.y);
                    var q = Quaternion.LookRotation(bb - a); float len = (bb - a).magnitude;
                    foreach (var e in new[] { a, bb }) mb.Box(e + Vector3.up * (VillageGeo.FenceTop * 0.5f), new Vector3(0.016f, VillageGeo.FenceTop, 0.016f), Palette.Timber);
                    foreach (float y in new[] { VillageGeo.FenceTop - 0.006f, VillageGeo.FenceTop * 0.5f }) mb.Box((a + bb) * 0.5f + Vector3.up * y, new Vector3(0.012f, 0.012f, len + 0.02f), Palette.WoodLight, q);
                }, "Upgrade_fence");
                Put(up.fenceMesh, ref used);
            }
            if (up.completed) return; // the house is in its new look now
            var sh = plan.Shell(u);
            int strips = plan.Count(UpgradeFx.Strip, u);
            // ---- R.b: the tent slumps and goes; the walls rise course by course; the roof frame over a dark inside
            if (plan.step == RoofStep.TentToHut && up.hidden)
            {
                float slump = plan.When(UpgradeFx.TentSlump), gone = plan.When(UpgradeFx.TentGone);
                if (up.tent != null && (gone < 0f || u < gone))
                {
                    var t = UPiece(root, material, ref used, up.tent);
                    t.localPosition = new Vector3(up.pos.x, ground, up.pos.y); t.localRotation = Quaternion.Euler(0f, up.yaw, 0f);
                    t.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.15f, CampPose.Smooth(Mathf.Clamp01((u - slump) / 0.8f))), 1f);
                }
                int walls = plan.Count(UpgradeFx.WallPart, u);
                if (walls > 0 && up.newBody != null)
                {
                    float since = u - plan.When(UpgradeFx.WallPart, walls - 1);
                    var t = UPiece(root, material, ref used, up.newBody);
                    t.localPosition = new Vector3(up.pos.x, ground, up.pos.y); t.localRotation = Quaternion.Euler(0f, up.yaw, 0f);
                    t.localScale = new Vector3(1f, Mathf.Min(1f, walls / 3f * (since < RoofPlan.PopSeconds ? RoofPlan.PopScale(since) : 1f)), 1f);
                }
                if (sh.inside == HouseInside.Floor && up.floor != null) Put(up.floor, ref used);
                if (sh.roof != 0 && up.darkNew != null) Put(up.darkNew, ref used);
            }
            // ---- R.d: the old walls under the old roof's bands; the posts and the upper floor; the town house's walls under the new roof frame
            if (plan.step == RoofStep.UpAStorey && up.hidden)
            {
                if (sh.roof == 2)
                {
                    float since = u - plan.When(UpgradeFx.Storey, 1);
                    var t = UPiece(root, material, ref used, up.newBody);
                    t.localPosition = new Vector3(up.pos.x, ground, up.pos.y); t.localRotation = Quaternion.Euler(0f, up.yaw, 0f);
                    float sc = since < RoofPlan.PopSeconds ? RoofPlan.PopScale(since) : 1f; t.localScale = new Vector3(1f, sc, 1f);
                    Put(up.darkNew, ref used);
                }
                else
                {
                    var t = UPiece(root, material, ref used, up.oldBody);
                    t.localPosition = new Vector3(up.pos.x, ground, up.pos.y); t.localRotation = Quaternion.Euler(0f, up.yaw, 0f);
                    if (sh.roof == 1)
                    {
                        Put(up.darkOld, ref used);
                        int off = plan.Count(UpgradeFx.StripOff, u);
                        for (int k = 0; k < 3 - off; k++) Put(up.stripOld[k], ref used);
                    }
                    else
                    {
                        Put(up.upperFloor, ref used);
                        float since = u - plan.When(UpgradeFx.Storey, 0);
                        var pt = Put(up.posts, ref used);
                        float sc = since < RoofPlan.PopSeconds ? RoofPlan.PopScale(since) : 1f; pt.localScale = new Vector3(1f, sc, 1f); pt.localPosition = new Vector3(0f, ground + plan.house.eave * (1f - sc), 0f);
                    }
                }
            }
            // ---- the roof: bare bands (rafters over the dark), the new strips (a popping one scaled)
            bool frameOld = plan.step == RoofStep.UpAStorey && sh.roof == 1;
            for (int k = 0; k < 3; k++)
            {
                bool bare = (sh.rafters & (1 << k)) != 0;
                if (bare && !frameOld) { Put(up.darkBand[k], ref used); Put(up.rafters[k], ref used); }
                if (k < strips && !frameOld)
                {
                    var t = Put(up.stripNew[k], ref used);
                    if (sh.popBand == k)
                    {
                        float sc = sh.popScale; var c = up.bandCentre[k];
                        t.localScale = Vector3.one * sc; t.localPosition = at0 + c * (1f - sc);
                    }
                }
            }
            if (frameOld)
            {   // the old roof's bare bands (ridge first) over the dark attic
                var h = plan.house;
                for (int k = 0; k < 3; k++) if ((sh.rafters & (1 << k)) != 0)
                {
                    int key = 40000 + k + up.seed % 1000 * 4;
                    int kk = k;
                    Put(UpMesh(key, mb => Rafters(mb, h, false, kk / 3f, (kk + 1) / 3f, 0.006f)), ref used);
                }
            }
            // ---- the walls' panels, each wiping top to bottom behind the brush; town A's stones
            for (int i = 0; i < 3; i++)
            {
                float w = plan.When(UpgradeFx.Panel, i);
                if (w >= 0f && u >= w && up.panels[i] != null)
                {
                    float k = Mathf.Clamp01((u - w) / RoofGeo.Wipe);
                    var t = Put(up.panels[i], ref used);
                    t.localScale = new Vector3(1f, Mathf.Max(0.01f, k), 1f); t.localPosition = new Vector3(0f, ground + up.panelTop * (1f - k), 0f);
                }
                float sw = plan.When(UpgradeFx.Stone, i);
                if (sw >= 0f && u >= sw && up.stones[i] != null)
                {
                    float since = u - sw; float sc = since < RoofPlan.PopSeconds ? RoofPlan.PopScale(since) : 1f;
                    var t = Put(up.stones[i], ref used); t.localScale = new Vector3(1f, sc, 1f);
                }
            }
        }

        // ================================================================== cheats
        string ForceHouseUpgrade(CampUse use)
        {
            if (sim == null || planner == null) return "no box yet";
            try { string r = TryHouseUpgrade(pv.Activities, clock, true); return r ?? LastUpgrade; }
            finally { upgradeVariant = null; }
        }

        /// <summary>"Play the roofing beat" and its kin: the home to play on is the one pending, else the home nearest the middle of the view
        /// whose door faces the camera and that has a next look (made pending); <paramref name="catchUp"/>: it goes back an era first (tent to
        /// hut, up a storey). Then daylight, what plays ended, the camera to the house, the beat.</summary>
        public string CheatRoofing(string variant, bool catchUp = false, bool pileOnly = false, bool offCamera = false)
        {
            if (sim == null || planner == null || sim.Settlement == null) return "no box yet";
            var st = sim.Settlement;
            if (catchUp && sim.State.era == Era.Camp) return "a camp has no catch-up ('Jump: a village box' / 'a town box' first)";
            Lot lot = catchUp ? null : st.LookPending;
            if (lot == null)
            {
                Lot best = null; float bd = float.MaxValue;
                var mid = VillageMiddle();
                foreach (var l in st.Lots)
                {
                    if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                    if (catchUp ? l.lookEra != sim.State.era : !st.NextLookOf(l, out _, out _)) continue;
                    var p = PieceOfLot(l); if (p == null) continue;
                    float face = Vector2.Dot(LotDir(p, 0f, -1f), ToCam(p.Pos));
                    float d = (p.Pos - mid).magnitude - face * 0.5f + (face < -0.2f ? 10f : 0f); // facing the camera first (the beat's gate), then near the middle
                    if (d < bd) { bd = d; best = l; }
                }
                if (best == null) return catchUp ? "no home of the box's era" : "no home with a next look ('Jump: a village box' first)";
                if (!(catchUp ? st.DebugCatchUpPending(best.id) : st.DebugMakePending(best.id))) return "the sim refused the home";
                lot = best;
                RefreshBox();
            }
            var pp = PieceOfLot(lot);
            if (pp != null && pv != null && !LabYaw.HasValue)
            {
                var cam = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : UnityEngine.Object.FindAnyObjectByType<BoxCamera>();
                if (cam != null) cam.FlyTo(pv.transform.TransformPoint(new Vector3(pp.x, 0.15f, pp.z)), 0.35f);
            }
            if (LabYaw.HasValue && pp != null) LabCamYaw = YawFor(LotDir(pp, 0f, -1f));
            if (pileOnly) { pileFullLot = lot.id; return $"lot {lot.id} pending, its pile full by the door"; }
            if (offCamera)
            {
                lastPendingLot = lot.id; beatCompleted.Remove(lot.id); // made pending this frame: the next step sees it go unwatched
                st.CompletePendingLook(); // the sim's own off-camera path: the trace follows on the next step (StepUpgrades)
                RefreshBox();
                return $"lot {lot.id} finished off camera: the ladder and loose material stay until dusk";
            }
            int ended = HeldMomentStage.DebugEndPlaying();
            if (Hour < 9f || Hour >= 15f) PeopleView.DebugSetHour(11f);
            upgradeVariant = variant;
            var r = Force(CampUse.HouseRoofing);
            return r + (ended > 0 ? $" (ended {ended} moment{(ended == 1 ? "" : "s")})" : "");
        }

        /// <summary>Tests and the panel: the director's state.</summary>
        public string UpgradeStatus()
        {
            var st = sim?.Settlement;
            var p = st?.LookPending;
            string pend = p == null ? "none pending" : $"lot {p.id} pending ({p.houseSet} {p.lookEra} {p.look}{(st.LookPendingIsEraFirst ? ", the era's first" : "")}{(st.IsCatchUp(p) ? ", a catch-up" : "")})";
            return $"{pend}; started {UpgradesStarted}, completed {UpgradesCompleted}, traces {traces.Count}; playing {upgrades.Count}; last: {LastUpgrade}";
        }

        /// <summary>Tests: the beat playing now (its plan and seconds in), or null.</summary>
        public RoofPlan UpgradePlanNow(out float into, out CampScene scene)
        {
            into = 0f; scene = null;
            foreach (var u in upgrades) if (scenes.Contains(u.s)) { into = clock - u.s.t0; scene = u.s; return u.plan; }
            return null;
        }
    }

    public static partial class CampCheats
    {
        static string Roof(string variant = null, bool catchUp = false, bool pileOnly = false, bool offCamera = false) { var c = Camp; return c == null ? "no PeopleView" : c.CheatRoofing(variant, catchUp, pileOnly, offCamera); } // #897
        /// <summary>#897 B85.7 "Play the roofing beat": the pending home's beat (R.a, R.b, R.c, R.d; S.a or S.b for the era's first), now.</summary>
        public static string PlayRoofing() => Roof(); // #897
        /// <summary>#897 "Roofing: material pile now": a home pending, its pile at full size (no beat).</summary>
        public static string RoofingPileNow() => Roof(null, false, true); // #897
        /// <summary>#897 "Roofing: tent to hut" (a village) / "Roofing: up a storey" (a town): a home facing the camera goes back an era, then R.b / R.d.</summary>
        public static string RoofingCatchUp() => Roof(null, true); // #897
        /// <summary>#897 "Roofing: off-camera trace": the pending home finishes with no beat; the ladder and loose material stay until dusk.</summary>
        public static string RoofingOffCamera() => Roof(null, false, false, true); // #897
        /// <summary>#897 "Roofing: kids watch from the fence" (L.a): the roofing beat with 1-2 kids watching.</summary>
        public static string RoofingKidsWatch() => Roof("kids"); // #897
        /// <summary>#897 "Stage the first upgrade" and play it (S.a in a village or town, S.b in a camp).</summary>
        public static string StageAndPlayFirst() { string a = StageFirstUpgrade(); return a + " | " + PlayRoofing(); } // #897
        public static string RoofingStatus() { var c = Camp; return c == null ? "no PeopleView" : c.UpgradeStatus(); } // #897
    }
}
