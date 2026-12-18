// 2026-11-16 "Bring a pen back" (decisions.md Q7; docs/design/animation-specs.md B54.v, B54.w, B58.d): the pond family's goat pen in the
// view. One goat (QuadDoll, QuadKind.Goat) stands in the pen while SimCore.PenGoat: it grazes, wanders inside the rails and now and then
// gnaws at the gnawed corner. It is drawn here, not by any herd view, so it is in no drawn-animal count and no wolf, dog or hunter list
// (the sim keeps it out of every herd, cap and budget). The uses: the rail mended (work), kids on the rails and one through the gap
// (life), a kid pets the goat over the rail (life). The mended corner holds for a season [est: 3 view days], then it is gnawed again.
// #1034 (B95, signed off 2026-12-18): the nanny's kid (QuadKind.GoatKid) follows her, hops, suckles and rears on the rail; the family
// milk her at dawn, feed them over the rail, and now and then a kid leads her out to a stake to graze (the goat kid loose behind) and back
// in the late afternoon; kids chase the goat kid while they graze. The out-to-graze state is the view's own (the sim keeps the goats in
// the pen; they are back in by nightfall).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsPenUse(CampUse u) => u is CampUse.PenMend or CampUse.PenRails or CampUse.PenPet or CampUse.GoatMilk or CampUse.GoatFeed or CampUse.GoatLeadOut or CampUse.GoatLeadIn or CampUse.GoatKidChase;
        /// <summary>[est] a mend holds this many view days (a season), then the goat has the corner again.</summary>
        public const int MendHolds = 3;
        /// <summary>The goat's walk inside the pen (box units a second) and how often it goes to gnaw the corner (s, real).</summary>
        public const float GoatWalk = 0.06f, NibbleEvery = 22f, NibbleFor = 3.5f;

        QuadDoll goat;
        Vector2 gPos; float gYaw, gLast = -1f, gSince, gNibbleAt = -1f, gNibbleUntil = -1f, gChipAt;
        Vector2 gTarget; bool gHasTarget; int gPenId = -1;
        long mendedDay = long.MinValue;
        /// <summary>Tests: the goat is drawn now, and how many times it gnawed the corner.</summary>
        public bool GoatDrawn => goat != null && goat.go != null && goat.go.activeSelf;
        public int GoatNibbles { get; private set; }
        public Transform GoatTransform => goat?.go != null ? goat.go.transform : null;
        public Vector2 GoatAt => gPos;
        public bool PenMended => mendedDay != long.MinValue && now.day - mendedDay < MendHolds;

        // ---- #1034 (B95): the goat kid, the goats out on the stake, the rope
        /// <summary>[est] the goat kid's trot (box units a second), how far behind its mother it keeps, how often it hops and suckles (s, real).</summary>
        public const float KidTrot = 0.11f, KidBehind = 0.07f, KidHopEvery = 25f, SuckleEvery = 30f, SuckleFor = 3.5f;
        /// <summary>[est] the stake: this far out from the pen's middle (toward the camera), and the rope's reach round it.</summary>
        public const float StakeOut = 0.36f, Tether = 0.05f;
        QuadDoll goatKid;
        Vector2 kPos; float kYaw, kHopAt = -1f, kHopFrom = -9f, kSuckleAt = -1f, kSuckleFrom = -9f; bool kPlaced;
        bool goatsOut; long outDay = long.MinValue; Vector2 stakeAt;
        Transform rope, stake; Mesh goatRopeMesh, goatStakeMesh;
        /// <summary>Tests and the readout: the goat kid is drawn now; its hops, suckles and rear-ups so far; the goats are out on the stake.</summary>
        public bool GoatKidDrawn => goatKid != null && goatKid.go != null && goatKid.go.activeSelf;
        public Transform GoatKidTransform => goatKid?.go != null ? goatKid.go.transform : null;
        public Vector2 GoatKidAt => kPos;
        public int GoatKidHops { get; private set; }
        public int GoatKidSuckles { get; private set; }
        public int GoatKidRears { get; private set; }
        public bool GoatsOut => goatsOut;
        public Vector2 GoatStake => stakeAt;
        public bool GoatRopeDrawn => rope != null && rope.gameObject.activeSelf;

        void ResetGoat()
        {
            gLast = -1f; gNibbleAt = -1f; gNibbleUntil = -1f; gHasTarget = false; gPenId = -1; mendedDay = long.MinValue; GoatNibbles = 0;
            kPlaced = false; kHopAt = -1f; kSuckleAt = -1f; goatsOut = false; outDay = long.MinValue; GoatKidHops = GoatKidSuckles = GoatKidRears = 0;
        }
        void DestroyGoat()
        {
            goat?.Destroy(); goat = null; goatKid?.Destroy(); goatKid = null;
            if (rope != null) UnityEngine.Object.Destroy(rope.gameObject); rope = null;
            if (stake != null) UnityEngine.Object.Destroy(stake.gameObject); stake = null;
        }

        /// <summary>#1034 (B95.1): one of the family who brought the goats (the one the pen is about, their partner, their children).</summary>
        bool OfPenFamily(in PersonActivity a)
        {
            int head = sim.GoatPenProp?.personId ?? -1;
            if (head < 0 || !(sim.FindNotable(a.who.Key) is Notable n)) return false;
            if (n.id == head || n.partnerId == head || n.parentId == head) return true;
            var h = sim.FindNotable(head);
            return h != null && h.partnerId >= 0 && n.parentId == h.partnerId;
        }

        /// <summary>B95.1: the family first (a free kid or grown-up of theirs near the pen), else anyone free, as before.</summary>
        int PenFolk(IReadOnlyList<PersonActivity> acts, Vector2 near, bool force, bool kid)
        {
            var f = Pick(acts, near, a => (kid ? IsKid(a) : IsGrown(a)) && OfPenFamily(a), 1, false);
            if (f.Count > 0) return f[0];
            return kid ? Kid1(acts, near, force) : Grown1(acts, near, force);
        }

        Vector2 StakeSpot(in PropSpot p)
        {
            var toCam = ToCam(p.at); var along = new Vector2(-toCam.y, toCam.x);
            return p.at + toCam * StakeOut + along * 0.08f;
        }
        Vector2 GapOut(in PropSpot p) => PenGapAt(p) + PenOut(p) * 0.06f;
        Vector2 GapIn(in PropSpot p) => PenGapAt(p) - PenOut(p) * 0.065f;
        /// <summary>A point kept inside the pen's rails (<paramref name="inner"/> from its middle along each side).</summary>
        Vector2 InPen(in PropSpot p, Vector2 at, float inner)
        {
            var ax = Local(p, 1f, 0f).normalized; var az = Local(p, 0f, 1f).normalized; var d = at - p.at;
            return p.at + ax * Mathf.Clamp(Vector2.Dot(d, ax), -inner, inner) + az * Mathf.Clamp(Vector2.Dot(d, az), -inner, inner);
        }

        // ---- the pen's geometry (its own frame: the gnawed corner at +x +z, PenGap)
        Vector2 PenPoint(in PropSpot p, float lx, float lz) => p.at + Local(p, lx, lz);
        Vector2 PenGapAt(in PropSpot p) => PenPoint(p, CampScenes6.PenHalf, ConsequenceMeshes.PenGap.z * PropGeo.S);
        Vector2 PenOut(in PropSpot p) => Local(p, 1f, 0f).normalized;
        /// <summary>The pen's side nearest the camera: its rail's middle, and the way into the pen from it.</summary>
        void PenNearRail(in PropSpot p, out Vector2 rail, out Vector2 inward, out Vector2 along)
        {
            var toCam = ToCam(p.at); float best = -9f; rail = p.at; inward = Vector2.up; along = Vector2.right;
            foreach (var (lx, lz) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
            {
                var n = Local(p, lx, lz).normalized; float d = Vector2.Dot(n, toCam);
                if (d > best) { best = d; rail = p.at + n * CampScenes6.PenHalf; inward = -n; along = new Vector2(-n.y, n.x); }
            }
        }

        // ================================================================== each frame: the pen's look, the natural uses
        void StepGoat(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (sim == null || !PropOf(ConsequenceKind.GoatPen, out var pen)) return;
            if (!ThingBusy(ThingOf(pen))) ConsequencePropsView.SetLook(pen.id, PenMended ? 1 : 0);
            if (goatsOut && (outDay != now.day || Hour >= 18.5f) && !ThingBusy(ThingOf(pen))) GoatsBackAtNight(pen); // nobody brought them in
            if (OnlyCheats || meals == null || meals.Eaters > 0 || planner == null) return;
            float h = Hour; var wx = planner.WeatherOn(now.day);
            bool wet = wx is Weather.KeeperRain or Weather.Storm or Weather.Snow;
            // #1034 (B95.b-d): milking most dawns, feeding over the rail on days they stay in, back in from the stake in the late afternoon
            if (sim.PenGoat && !goatsOut && h >= 6.5f && h < 8.75f && wx != Weather.Storm && GoatGo(CampUse.GoatMilk, Often, pen) && TryGoatMilk(acts, time, false, pen) == null) return;
            if (sim.PenGoat && goatsOut && h >= 15.75f && h < 18.5f && GoatGo(CampUse.GoatLeadIn, 1.1f, pen) && TryGoatLeadIn(acts, time, false, pen) == null) return;
            if (sim.PenGoat && !goatsOut && h >= 15.5f && h < 17.25f && !doneToday.Contains(CampUse.GoatLeadOut) && GoatGo(CampUse.GoatFeed, Often, pen) && TryGoatFeed(acts, time, false, pen) == null) return;
            if (h < 9f || h >= 16.5f || wx is Weather.KeeperRain or Weather.Storm) return;
            // B95.d: out to graze now and then (owner), dry days from spring to autumn; B95.e: kids chase the goat kid while they graze
            if (sim.PenGoat && !goatsOut && h < 11f && !wet && LifeClock.SeasonOf(now.day) != Season.Winter && GoatGo(CampUse.GoatLeadOut, Sometimes, pen) && TryGoatLeadOut(acts, time, false, pen) == null) return;
            if (goatsOut && sim.PenKid && GoatGo(CampUse.GoatKidChase, Sometimes, pen) && TryGoatKidChase(acts, time, false, pen) == null) return;
            bool Go(CampUse u, float chance)
            {
                if (doneToday.Contains(u) || Roll(u) >= chance || !LifeOk(u) || ThingBusy(ThingOf(pen))) return false;
                if (TryWait(u)) return false;
                TryMark(u); return true;
            }
            if (!PenMended && h < 11.5f && Go(CampUse.PenMend, Sometimes) && TryPenMend(acts, time, false, pen) == null) return;
            if (sim.PenGoat && !goatsOut && Go(CampUse.PenPet, Sometimes) && TryPenPet(acts, time, false, pen) == null) return;
            if (Go(CampUse.PenRails, Sometimes) && TryPenRails(acts, time, false, pen) == null) return;
        }

        /// <summary>The natural uses' gate (the same as the pen's own Go: once a day, the day's roll, the gap between uses, the pen free).</summary>
        bool GoatGo(CampUse u, float chance, in PropSpot pen)
        {
            if (doneToday.Contains(u) || Roll(u) >= chance || !LifeOk(u) || ThingBusy(ThingOf(pen))) return false;
            if (TryWait(u)) return false;
            TryMark(u); return true;
        }

        // ---- #1034 (B95): the care scenes started (null = started, else why not)
        string TryGoatMilk(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!sim.PenGoat) return "no goat in the pen";
            if (goatsOut) return "the goats are out grazing ('Goats back in' first)";
            int who = PenFolk(acts, p.at, force, false);
            if (who == Nobody) return "no grown-up free";
            // the pen is small (owner): she kneels in the gap's opening, the nanny side-on just inside it
            var outw = PenOut(p); var kneel = PenGapAt(p) - outw * 0.02f;
            var goatAt = kneel - outw * 0.07f;
            return Start(GoatScenes.Milk(who, At(who).Value, GapOut(p), kneel, goatAt, outw, ToCam(p.at), time), p, CampUse.GoatMilk);
        }

        string TryGoatFeed(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!sim.PenGoat) return "no goat in the pen";
            if (goatsOut) return "the goats are out grazing ('Goats back in' first)";
            int who = PenFolk(acts, p.at, false, true); bool kid = who != Nobody;
            if (!kid) who = PenFolk(acts, p.at, force, false);
            if (who == Nobody) return "nobody free";
            PenNearRail(p, out var rail, out var inward, out _);
            return Start(GoatScenes.Feed(who, kid, At(who).Value, rail, inward, ToCam(p.at), time), p, CampUse.GoatFeed);
        }

        string TryGoatLeadOut(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!sim.PenGoat) return "no goat in the pen";
            if (goatsOut) return "the goats are already out";
            int kid = PenFolk(acts, p.at, force, true);
            if (kid == Nobody) return "no kid free ('Two kids join the camp' first)";
            return Start(GoatScenes.LeadOut(kid, At(kid).Value, GapOut(p), StakeSpot(p), ToCam(p.at), time), p, CampUse.GoatLeadOut);
        }

        string TryGoatLeadIn(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!goatsOut) return "the goats are in the pen";
            int kid = PenFolk(acts, stakeAt, force, true);
            if (kid == Nobody) kid = PenFolk(acts, stakeAt, force, false); // the evening: a grown-up brings them if no kid is free
            if (kid == Nobody) return "nobody free";
            return Start(GoatScenes.LeadIn(kid, At(kid).Value, stakeAt, GapOut(p), ToCam(p.at), time), p, CampUse.GoatLeadIn);
        }

        string TryGoatKidChase(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!sim.PenKid) return "no goat kid in the pen";
            if (!goatsOut) return "the goats are in the pen ('Goats out to graze' first)";
            var kids = Kids(acts, kPos, 2, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            var toCam = ToCam(kPos);
            float sideSign = BeatHash.U01((int)now.day, p.id, 6995) < 0.5f ? 1f : -1f;
            var away = (Vector2)(Quaternion.Euler(0f, 0f, 55f * sideSign) * (-toCam));
            return Start(GoatScenes.KidChase(kids[0], kids[1], At(kids[0]).Value, At(kids[1]).Value, kPos, away, toCam, time), p, CampUse.GoatKidChase);
        }

        /// <summary>Out on the stake at nightfall with nobody to bring them: they are back in the pen (unseen, at night).</summary>
        void GoatsBackAtNight(in PropSpot pen) { goatsOut = false; gPos = pen.at; gHasTarget = false; kPlaced = false; }

        string TryPenMend(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            int who = Grown1(acts, p.at, force);
            if (who == Nobody) return "no grown-up free";
            mendedDay = now.day;
            return Start(CampScenes6.PenMend(who, At(who).Value, PenGapAt(p), PenOut(p), ToCam(p.at), time), p, CampUse.PenMend);
        }

        string TryPenRails(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            var kids = Kids(acts, p.at, 3, force);
            if (kids.Count < 2) return "two kids needed ('Two kids join the camp' first)";
            PenNearRail(p, out var rail, out _, out var along);
            int c = kids.Count > 2 ? kids[2] : Nobody;
            return Start(CampScenes6.PenRails(kids[0], kids[1], At(kids[0]).Value, At(kids[1]).Value, c, c != Nobody ? At(c).Value : default, rail, along, PenGapAt(p), PenOut(p), !PenMended, ToCam(p.at), 6f, time), p, CampUse.PenRails);
        }

        string TryPenPet(IReadOnlyList<PersonActivity> acts, float time, bool force, in PropSpot p)
        {
            if (!sim.PenGoat) return "no goat in the pen";
            if (goatsOut) return "the goats are out grazing ('Goats back in' first)";
            int kid = Kid1(acts, p.at, force);
            if (kid == Nobody) return "no kid free ('Two kids join the camp' first)";
            PenNearRail(p, out var rail, out var inward, out _);
            return Start(CampScenes6.PenPet(kid, At(kid).Value, rail, inward, ToCam(p.at), time), p, CampUse.PenPet);
        }

        string ForcePen(CampUse use)
        {
            if (sim == null || planner == null || meals == null) return "no camp yet";
            if (!PropOf(ConsequenceKind.GoatPen, out var p)) return "no goat pen in the box ('Goat pen with its goat' first)";
            var acts = pv.Activities; float time = clock;
            switch (use)
            {
                case CampUse.PenMend: mendedDay = long.MinValue; ConsequencePropsView.SetLook(p.id, 0); return TryPenMend(acts, time, true, p) ?? "the goat pen's rail mended";
                case CampUse.PenRails: mendedDay = long.MinValue; return TryPenRails(acts, time, true, p) ?? "kids on the goat pen's rails";
                case CampUse.PenPet: return TryPenPet(acts, time, true, p) ?? "a kid pets the goat";
                case CampUse.GoatMilk: return TryGoatMilk(acts, time, true, p) ?? "the nanny milked";
                case CampUse.GoatFeed: return TryGoatFeed(acts, time, true, p) ?? "the goats fed over the rail";
                case CampUse.GoatLeadOut: return TryGoatLeadOut(acts, time, true, p) ?? "the goats led out to graze";
                case CampUse.GoatLeadIn: return TryGoatLeadIn(acts, time, true, p) ?? "the goats led back in";
                case CampUse.GoatKidChase:
                    if (!goatsOut && sim.PenKid) { goatsOut = true; outDay = now.day; stakeAt = StakeSpot(p); gPos = stakeAt; kPos = stakeAt - ToCam(p.at) * 0.04f; gHasTarget = false; } // the cheat: out on the stake at once
                    return TryGoatKidChase(acts, time, true, p) ?? "kids chase the goat kid";
            }
            return "not a goat pen use: " + use;
        }

        /// <summary>The goat gnaws the corner now (the cheat: it walks there at once).</summary>
        public string GoatNibbleNow()
        {
            if (sim == null || !sim.PenGoat || !PropOf(ConsequenceKind.GoatPen, out var pen)) return "no goat in the pen";
            gNibbleAt = 0f; gNibbleUntil = -1f; gHasTarget = false;
            // a cast-less scene that only holds the camera on the pen for 12 s (AnimLab's "camp" follow, the readout)
            var s = new CampScene(CampUse.None, clock, pen.at) { holdFocus = true, a = 3f };
            s.Fx(12f, CampFxKind.Chime, Vector3.zero);
            Add(s); forced = s;
            return "the goat goes to gnaw the corner";
        }

        // ================================================================== the goats, drawn
        void DrawGoat(Transform root, Material material, float time, System.Func<float, float, float> groundAt)
        {
            if (sim == null || !sim.PenGoat || !PropOf(ConsequenceKind.GoatPen, out var pen)) { goat?.SetActive(false); goatKid?.SetActive(false); ShowRope(false); ShowStake(false); return; }
            if (goat == null || goat.go == null)
            {
                goat = new QuadDoll(QuadLook.Of(QuadKind.Goat, 7), root, material);
                goat.go.name = "Pen goat";
            }
            if (gPenId != pen.id) { gPenId = pen.id; gPos = pen.at; gYaw = pen.yaw; gLast = -1f; gNibbleAt = time + 8f; kPlaced = false; }
            float dt = gLast < 0f ? 0f : Mathf.Clamp(time - gLast, 0f, 0.1f); gLast = time;
            float inner = CampScenes6.PenHalf - 0.085f; // kept to the middle: by the rails it hid behind them
            var gapIn = PenGapAt(pen) - PenOut(pen) * 0.065f;
            var toCam = ToCam(pen.at);
            CampScene pet = null, mend = null, milk = null, feed = null, lead = null, chase = null;
            foreach (var sc in scenes)
                if (sc.thing == ThingOf(pen))
                    switch (sc.use)
                    {
                        case CampUse.PenPet: pet = sc; break;
                        case CampUse.PenMend: mend = sc; break;
                        case CampUse.GoatMilk: milk = sc; break;
                        case CampUse.GoatFeed: feed = sc; break;
                        case CampUse.GoatLeadOut: case CampUse.GoatLeadIn: lead = sc; break;
                        case CampUse.GoatKidChase: chase = sc; break;
                    }
            float tl(CampScene sc) => time - sc.t0;
            // #1034 (B95.d): the lead's two moments move the goats out and in
            if (lead != null && lead.use == CampUse.GoatLeadOut && tl(lead) >= lead.b && !goatsOut) { goatsOut = true; outDay = now.day; stakeAt = lead.p1; gHasTarget = false; }
            if (lead != null && lead.use == CampUse.GoatLeadIn && tl(lead) >= lead.b && goatsOut) { goatsOut = false; gHasTarget = false; }
            bool led = lead != null && tl(lead) >= lead.a && tl(lead) < lead.b;
            Vector2? leaderAt = led ? At(lead.keys[0]) : null;
            // where she wants to be
            Vector2 want; bool nibble = false, chew = false, eat = false; Vector2? face = null; float walk = GoatWalk;
            if (led && leaderAt.HasValue)
            {
                var off = gPos - leaderAt.Value; want = leaderAt.Value + (off.sqrMagnitude > 1e-6f ? off.normalized : -toCam) * GoatScenes.RopeLength;
                walk = 0.18f; face = leaderAt;
            }
            else if (lead != null && lead.use == CampUse.GoatLeadOut && tl(lead) < lead.a) { want = gapIn; face = PenGapAt(pen); } // she waits by the gap for the rope
            else if (milk != null) { var fl = milk.p1 - milk.p0; want = milk.p0; face = milk.p0 + new Vector2(-fl.y, fl.x); chew = tl(milk) >= milk.a - 0.5f && tl(milk) < milk.b + 0.6f; }
            else if (feed != null && tl(feed) >= feed.a - 0.4f) { want = feed.p0 + (feed.p0 - feed.focus).normalized * 0.05f; face = feed.p0; eat = tl(feed) >= feed.a + 0.6f; walk = 0.09f; }
            else if (pet != null) { want = pet.p0; face = pet.focus; }
            else if (mend != null && !goatsOut) { want = PenPoint(pen, -inner, -inner); face = mend.focus; }
            else
            {
                float span = goatsOut ? Tether : inner; var mid = goatsOut ? stakeAt : pen.at;
                if (!goatsOut && gNibbleAt >= 0f && time >= gNibbleAt && gNibbleUntil < time) { gNibbleUntil = float.MaxValue; gHasTarget = false; }
                if (!goatsOut && gNibbleUntil > time) { want = gapIn; nibble = true; face = PenGapAt(pen); }
                else
                {
                    if (!gHasTarget || (gPos - gTarget).magnitude < 0.01f && time - gSince > 5f)
                    {
                        float ra = BeatHash.U01((int)(time * 0.2f), pen.id, 6990), rb = BeatHash.U01((int)(time * 0.2f), pen.id, 6991);
                        gTarget = goatsOut ? mid + new Vector2(Mathf.Lerp(-span, span, ra), Mathf.Lerp(-span, span, rb)) : PenPoint(pen, Mathf.Lerp(-inner, inner, ra), Mathf.Lerp(-inner, inner, rb));
                        gHasTarget = true; gSince = time;
                    }
                    want = gTarget;
                }
            }
            var d = want - gPos; bool moving = d.magnitude > 0.008f;
            if (moving) { gPos += d.normalized * Mathf.Min(d.magnitude, walk * dt); gSince = time; }
            else if (nibble && gNibbleUntil == float.MaxValue) { gNibbleUntil = time + NibbleFor; GoatNibbles++; }
            if (!moving && nibble && gNibbleUntil < float.MaxValue && time > gNibbleUntil - 0.05f) { gNibbleAt = time + NibbleEvery; nibble = false; }
            var look = moving ? d : face.HasValue ? face.Value - gPos : Vector2.zero;
            if (look.sqrMagnitude > 1e-6f) gYaw = Mathf.MoveTowardsAngle(gYaw, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 220f * Mathf.Max(dt, 0.016f));
            var pos = gPos;
            float lunge = pet != null ? CampPose.Bump(time - pet.t0, pet.c - 0.1f, 0.4f) : 0f; // the gentle butt
            if (lunge > 0f && face.HasValue) pos += (face.Value - gPos).normalized * 0.03f * lunge;
            var p = QuadPose.Stand(new Vector3(pos.x, groundAt(pos.x, pos.y), pos.y), gYaw);
            if (moving) QuadMotion.Walk(ref p, time * (walk > GoatWalk ? 2.2f : 1.2f));
            else if (pet != null) { p.neck = -10f * lunge; p.bodyPitch = 8f * lunge; } // head up to the hand, then down in the butt
            else if (chew) QuadMotion.StandChew(ref p, time, 0f); // B95.b: she stands for the milking
            else QuadMotion.Graze(ref p, time, eat ? 9f : time - gSince, 7);
            if (nibble && !moving)
            {
                p.bodyPitch += 4f; p.headYaw = 6f * Mathf.Sin(time * 9f); // chewing at the rail
                if (time > gChipAt) { gChipAt = time + 0.9f; HitFx.Puff(PuffKind.Chips, root.TransformPoint(new Vector3(gapIn.x, groundAt(gapIn.x, gapIn.y) + 0.05f, gapIn.y)), Vector3.up, 0.22f, PuffOptions.Default); }
            }
            goat.Apply(p); goat.SetActive(true);

            // #1034 (B95.d): the rope (the leader's fist to her neck while led, the stake to her neck while tethered) and the stake
            var fwd = new Vector2(Mathf.Sin(gYaw * Mathf.Deg2Rad), Mathf.Cos(gYaw * Mathf.Deg2Rad));
            var neck = new Vector3(pos.x + fwd.x * 0.06f, groundAt(pos.x, pos.y) + 0.075f, pos.y + fwd.y * 0.06f);
            bool tethered = goatsOut && !led;
            if (led && leaderAt.HasValue) { var l = leaderAt.Value + (gPos - leaderAt.Value).normalized * 0.012f; DrawRope(root, material, new Vector3(l.x, groundAt(l.x, l.y) + 0.035f, l.y), neck); }
            else if (tethered) DrawRope(root, material, new Vector3(stakeAt.x, groundAt(stakeAt.x, stakeAt.y) + 0.02f, stakeAt.y), neck);
            else ShowRope(false);
            bool stakeIn = goatsOut || lead != null && lead.use == CampUse.GoatLeadOut && tl(lead) >= lead.b - 1.8f || lead != null && lead.use == CampUse.GoatLeadIn && tl(lead) < lead.a;
            if (stakeIn) DrawStake(root, material, lead != null ? lead.p1 : stakeAt, groundAt); else ShowStake(false);

            DrawGoatKid(root, material, time, dt, groundAt, pen, inner, toCam, milk, feed, chase, lead != null);
        }

        /// <summary>#1034 (B95.a, c, e): the nanny's kid: a body length behind her, a hop now and then, a suckle one rest in three, and its
        /// own parts in the care scenes (pushes in at the milking, rears on the rail at the feeding, hops away from the kids).</summary>
        void DrawGoatKid(Transform root, Material material, float time, float dt, System.Func<float, float, float> groundAt, in PropSpot pen, float inner, Vector2 toCam,
            CampScene milk, CampScene feed, CampScene chase, bool leading)
        {
            if (!sim.PenKid) { goatKid?.SetActive(false); return; }
            if (goatKid == null || goatKid.go == null)
            {
                goatKid = new QuadDoll(QuadLook.Of(QuadKind.GoatKid, 7), root, material);
                goatKid.go.name = "Pen goat kid";
            }
            var gFwd = new Vector2(Mathf.Sin(gYaw * Mathf.Deg2Rad), Mathf.Cos(gYaw * Mathf.Deg2Rad)); var gRight = new Vector2(gFwd.y, -gFwd.x);
            if (!kPlaced) { kPlaced = true; kPos = gPos - gFwd * KidBehind + gRight * 0.03f; kYaw = gYaw; kHopAt = time + KidHopEvery * 0.4f; kSuckleAt = time + SuckleEvery * 0.5f; }
            Vector2 want; Vector2? face = null; float speed = KidTrot; bool suckle = false, rear = false; float rearSince = 0f;
            float tl(CampScene sc) => time - sc.t0;
            if (chase != null && tl(chase) >= chase.a && tl(chase) < chase.b)
            {
                want = chase.p0; speed = 0.22f;
                if (kHopFrom < chase.t0 + chase.a) { kHopFrom = chase.t0 + chase.a; GoatKidHops++; } // the hop sideways away
            }
            else if (milk != null && tl(milk) >= milk.c - 0.6f && tl(milk) < milk.c + 0.8f) { want = Vector2.Lerp(milk.p0, milk.p1, 0.5f) - toCam * 0.03f; face = milk.p0; } // pushes in
            else if (milk != null && tl(milk) >= milk.c + 0.8f && tl(milk) < milk.b) { want = milk.p0 - (milk.p1 - milk.p0); face = milk.p0; } // moved aside: the other flank
            else if (feed != null && tl(feed) >= feed.a - 0.4f)
            {
                var into = (feed.p0 - feed.focus).normalized; var along = new Vector2(-into.y, into.x);
                bool up = tl(feed) >= feed.c && tl(feed) < feed.c + 1.6f;
                want = up ? feed.focus + into * 0.05f + along * 0.04f : feed.p0 + into * 0.04f + along * 0.05f;
                face = up ? feed.focus + along * 0.04f - into * 0.1f : feed.p0;
                if (up) { rear = true; rearSince = tl(feed) - feed.c; if (kHopFrom < feed.t0 + feed.c) { kHopFrom = feed.t0 + feed.c; GoatKidRears++; } }
            }
            else
            {
                bool still = time - gSince > 1.5f;
                if (still && kSuckleFrom + SuckleFor < time && time >= kSuckleAt && !goatsOut || still && kSuckleFrom + SuckleFor > time)
                {   // under her flank, in front of the hind legs, facing her way
                    if (kSuckleFrom + SuckleFor < time) { kSuckleFrom = time; kSuckleAt = time + SuckleEvery * (0.7f + 0.6f * BeatHash.U01((int)time, pen.id, 6996)); GoatKidSuckles++; }
                    want = gPos + gRight * 0.035f - gFwd * 0.01f; face = gPos + gFwd; suckle = true; speed = 0.06f;
                }
                else { want = gPos - gFwd * KidBehind + gRight * 0.03f; if ((kPos - want).magnitude < 0.03f) want = kPos; }
            }
            if (!goatsOut && !leading && chase == null) want = InPen(pen, want, inner + 0.03f);
            var d = want - kPos; bool moving = d.magnitude > 0.006f;
            if (moving) kPos += d.normalized * Mathf.Min(d.magnitude, speed * dt);
            var look = moving && !suckle ? d : face.HasValue ? face.Value - kPos : gPos - kPos;
            if (look.sqrMagnitude > 1e-6f) kYaw = Mathf.MoveTowardsAngle(kYaw, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 300f * Mathf.Max(dt, 0.016f));
            var p = QuadPose.Stand(new Vector3(kPos.x, groundAt(kPos.x, kPos.y), kPos.y), kYaw);
            if (rear) QuadMotion.RearUp(ref p, rearSince, 1.2f);
            else if (suckle && !moving) QuadMotion.Suckle(ref p, time, time - kSuckleFrom);
            else if (moving) QuadMotion.Walk(ref p, time * 2.6f);
            else QuadMotion.Graze(ref p, time, time - kHopFrom, 11);
            if (!moving && !suckle && !rear && time >= kHopAt) { kHopFrom = time; kHopAt = time + KidHopEvery * (0.7f + 0.6f * BeatHash.U01((int)time, pen.id, 6997)); GoatKidHops++; }
            QuadMotion.KidHop(ref p, time - kHopFrom);
            goatKid.Apply(p); goatKid.SetActive(true);
        }

        void DrawRope(Transform root, Material material, Vector3 a, Vector3 b)
        {
            if (rope == null)
            {
                if (goatRopeMesh == null) { var mb = new MeshBuilder(9341); mb.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.004f, 1f, 0.004f), new Color(0.55f, 0.43f, 0.27f)); goatRopeMesh = mb.ToMesh("Goat rope"); }
                rope = Piece(root, material, goatRopeMesh, "Goat rope");
            }
            var v = b - a; rope.localPosition = a; rope.localRotation = Quaternion.FromToRotation(Vector3.up, v.sqrMagnitude > 1e-8f ? v : Vector3.up); rope.localScale = new Vector3(1f, v.magnitude, 1f);
            ShowRope(true);
        }
        void DrawStake(Transform root, Material material, Vector2 at, System.Func<float, float, float> groundAt)
        {
            if (stake == null)
            {
                if (goatStakeMesh == null) { var mb = new MeshBuilder(9342); mb.Box(new Vector3(0f, 0.012f, 0f), new Vector3(0.007f, 0.03f, 0.007f), Palette.Timber); goatStakeMesh = mb.ToMesh("Goat stake"); }
                stake = Piece(root, material, goatStakeMesh, "Goat stake");
            }
            stake.localPosition = new Vector3(at.x, groundAt(at.x, at.y), at.y); stake.localRotation = Quaternion.identity; stake.localScale = Vector3.one;
            ShowStake(true);
        }
        static Transform Piece(Transform root, Material material, Mesh mesh, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }
        void ShowRope(bool on) { if (rope != null && rope.gameObject.activeSelf != on) rope.gameObject.SetActive(on); }
        void ShowStake(bool on) { if (stake != null && stake.gameObject.activeSelf != on) stake.gameObject.SetActive(on); }
    }

    public static partial class CampCheats
    {
        /// <summary>"Goat pen with its goats": the pond family's pen stands with its nanny and her kid (#1034) (the box keeps only it and the feather pole when
        /// <paramref name="only"/>), as after the "a home here" answer.</summary>
        public static string GoatPen(bool only = false) => only ? OnlyThing(AquariumCiv.Sim.ConsequenceKind.GoatPen) : EveryThing();
        public static string PenMend() => Do(CampUse.PenMend);
        public static string PenRails() => Do(CampUse.PenRails);
        public static string PenPet() => Do(CampUse.PenPet);
        // #1034 (B95.5)
        public static string GoatMilk() => Do(CampUse.GoatMilk);
        public static string GoatFeed() => Do(CampUse.GoatFeed);
        public static string GoatsOut() => Do(CampUse.GoatLeadOut);
        public static string GoatsIn() => Do(CampUse.GoatLeadIn);
        public static string GoatKidChase() => Do(CampUse.GoatKidChase);
        public static string GoatNibble() { var c = Camp; return c == null ? "no PeopleView" : c.GoatNibbleNow(); }
    }
}
