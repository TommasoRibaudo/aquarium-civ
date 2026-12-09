// #897 (B85.2): the other ordinary upgrade beats, built on HouseUpgradeScenes.cs's pieces: R.b tent to hut, R.c the painted band, R.d up a
// storey. Every number [est] until AnimLab.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    public static partial class HouseUpgradeScenes
    {
        /// <summary>A thing thrown from the holder's hands to a ground point over [<paramref name="a"/>, <paramref name="b"/>] (R.d's old
        /// bundles onto the pile), lying there until <paramref name="gone"/>.</summary>
        static void Throw(RoofItem it, Vector3 to, float a, float b, float h, float gone)
        {
            var last = it.legs[it.legs.Count - 1]; int from = last.member; last.to = a; it.legs[it.legs.Count - 1] = last;
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Pass, from = a, to = b, member = from, toMember = -1, h = h, at = to });
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Laid, from = b, to = gone, at = to });
        }

        /// <summary>A new item in a member's hands from <paramref name="t"/> (not from the pile: the rolled tent, an old bundle pulled off).</summary>
        static RoofItem InHands(RoofPlan plan, int member, float t, int kind)
        {
            var it = new RoofItem { kind = kind };
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Held, from = t, to = 1e6f, member = member });
            plan.items.Add(it);
            return it;
        }

        static void Hit(RoofPlan plan, int member, float t, UpgradeFx what, int index, Vector3 at) =>
            plan.hits.Add(new RoofHit { member = member, time = t, len = 0.1f, what = what, index = index, at = at });

        /// <summary>A pose with the hit on for [<paramref name="at"/>, +0.1 s).</summary>
        static CampPoseFn WithHit(CampPoseFn pose, float at) => (ref DollPose p, float t, float l) => { pose(ref p, t, l); if (t >= at && t < at + 0.1f) p.hit = 1f; };

        /// <summary>R.b A: daub slapped on half <paramref name="k"/> of the front (0 left, 1 right with the side and back walls), three slaps (arm x
        /// 60 → 30, 0.5 s each, Mud flecks), from <paramref name="from"/>.</summary>
        static void Daub(CampScene s, RoofPlan plan, Doer d, RoofHouse house, int k, float from)
        {
            float u = (k == 0 ? -1f : 1f) * house.w * 0.25f;
            var wall = house.Ground(u, 0f);
            if ((d.at - house.Ground(u, 0.08f)).magnitude > 0.01f) d.WalkTo(house.Ground(u, 0.08f));
            d.Until(from, wall);
            float st = d.t;
            var at = G3(wall, house.eave * 0.5f);
            d.Do(3 * 0.5f, wall, WithHit((ref DollPose p, float t, float l) =>
            {
                float w = Mathf.Repeat(t, 0.5f);
                p.armR = new Vector3(w < 0.3f ? Mathf.Lerp(30f, 75f, Smooth(w / 0.3f)) : Mathf.Lerp(75f, 30f, Mathf.Clamp01((w - 0.3f) / 0.15f)), 0f, 10f);
                p.lean += 8f;
            }, 1.4f));
            for (int j = 0; j < 3; j++) s.Fx(st + 0.45f + j * 0.5f, CampFxKind.Droplets, at, 0.35f, 2);
            Mark(s, plan, st + 1.4f, UpgradeFx.Daub, k, at);
            Hit(plan, d.m, st + 1.4f, UpgradeFx.Daub, k, at);
        }

        // ================================================================== R.b tent to hut
        /// <summary>B85.2 R.b (~31 s): one pulls two pegs, the hide slumps, both roll it and it goes on the pile as a rolled pelt; the walls go up
        /// (A: three hurdle panels, then the daub slapped on in two halves; C: three turf courses); the ladder, R.a's three strips on the bare
        /// rafters; <see cref="UpgradeFx.Done"/>; the household's kids run in through the new door, the grown-ups follow, the last turns at the door
        /// and looks at where the tent stood. <paramref name="house"/>: the hut, where the tent stood (its centre).</summary>
        public static CampScene TentToHut(RoofCast c, RoofHouse house, bool setC, float t0, out RoofPlan plan)
        {
            var s = new CampScene(CampUse.HouseTentToHut, t0, house.centre + house.front * 0.2f) { holdFocus = true };
            plan = new RoofPlan(RoofStep.TentToHut, house) { pileAt = house.PileAt + house.front * 0.05f };
            plan.ladderLies = plan.pileAt;
            Fill(plan);
            Pile(plan, 3, setC ? 3 : 2); // the walls' hurdles or turf squares
            Pile(plan, 3, 0);            // the roof's bundles (old thatch) or turf
            var r = new Doer(s, c.roofer, c.rooferAt); var h = new Doer(s, c.hander, c.handerAt);
            plan.roofer = r.m; plan.hander = h.m;
            var watchers = new List<Doer>();
            for (int i = 0; i < c.household.Count; i++)
                watchers.Add(new Doer(s, c.household[i], house.Ground(-0.25f + 0.12f * i, 0.42f + 0.05f * (i % 2))));
            const float TentR = 0.16f;
            var front = house.front; var along = house.Along;
            // ---- 1 tent down: two pegs (crouch, a tug, Jolt), the slump, the roll, to the pile
            var peg0 = house.centre + Rot(front, 40f) * (TentR + 0.02f); var peg1 = house.centre + Rot(front, -40f) * (TentR + 0.02f);
            foreach (var peg in new[] { peg0, peg1 })
            {
                h.WalkTo(peg + (peg - house.centre).normalized * 0.06f);
                h.Do(0.6f, peg, (ref DollPose p, float u, float l) => { CrouchPose(ref p, u, l); p.squash = Mathf.Min(p.squash, 0.8f); p.armR = Lerp(new Vector3(40f, 0f, 8f), new Vector3(20f, 0f, 8f), Bump(u, 0.25f, 0.3f)); p.lean -= 8f * Bump(u, 0.3f, 0.25f); });
                s.Fx(h.t - 0.25f, CampFxKind.Jolt, G3(peg, 0.01f), 0.4f);
            }
            Mark(s, plan, h.t, UpgradeFx.TentSlump, 0, G3(house.centre, 0f));
            s.Fx(h.t + 0.4f, CampFxKind.Dust, G3(house.centre, 0.01f), 1f, 5);
            float rollAt = h.t + 0.9f;
            var rollH = house.centre + front * (TentR * 0.5f) + along * 0.06f; var rollR = house.centre + front * (TentR * 0.5f) - along * 0.06f;
            r.WalkTo(rollR + front * 0.02f);
            r.Until(rollAt, house.centre);
            h.WalkTo(rollH + front * 0.02f);
            h.Until(rollAt, house.centre);
            CampPoseFn roll = (ref DollPose p, float u, float l) => { CrouchPose(ref p, u, l); p.armL = new Vector3(50f + 12f * Mathf.Sin(u * 9f), 0f, -10f); p.armR = new Vector3(50f + 12f * Mathf.Sin(u * 9f + 1f), 0f, 10f); p.lean += 14f; };
            r.Do(1f, house.centre, roll); h.Do(1f, house.centre, roll);
            Mark(s, plan, h.t, UpgradeFx.TentGone, 0, G3(house.centre, 0f));
            var rolled = InHands(plan, h.m, h.t, 4);
            h.WalkTo(plan.pileAt + front * 0.07f, Walk * 0.85f, PropKind.None, PropSlot.Hand, false, HoldPose);
            h.Do(0.4f, plan.pileAt, (ref DollPose p, float u, float l) => { p.lean += 22f * Bump(u, 0f, l); p.armL = new Vector3(40f, 0f, -10f); p.armR = new Vector3(40f, 0f, 10f); });
            Lay(rolled, G3(plan.pileAt - along * house.side * 0.09f, 0.02f), h.t - 0.2f, 1e6f);
            s.Fx(h.t - 0.2f, CampFxKind.Dust, G3(plan.pileAt, 0.01f), 0.5f, 3);
            // ---- 2 walls: three wall parts (A hurdles at the front left, front right, then the rest; C the three turf courses). The roofer
            // the first, the hander (nearer the pile) the second and the third. A: each slaps daub on the half they stood as soon as it
            // stands (a building site: the work overlaps); the right half's colour takes the side and back walls with it.
            var who = new[] { r, h, h };
            float wallT = r.t, wallsUp = 0f;
            for (int i = 0; i < 3; i++)
            {
                var d = who[i];
                var it = NextOnPile(plan, setC ? 3 : 2);
                var itSpot = new Vector2(it.legs[0].at.x, it.legs[0].at.z);
                d.Until(i == 0 ? wallT : d.t, itSpot);
                d.WalkTo(itSpot + front * 0.07f);
                d.Do(0.6f, itSpot, LiftPose);
                Lift(s, plan, it, d.m, d.t - 0.25f);
                // A: the front left, the front right, then the side on the ladder's side (the back comes with it); C: three courses along the front
                float u = setC ? (i - 1) * 0.12f : i == 0 ? -house.w * 0.25f : i == 1 ? house.w * 0.25f : house.side * house.w * 0.5f;
                var wallAt = setC || i < 2 ? house.Ground(u, 0f) : house.centre + along * u + front * 0.05f;
                var standAt = i < 2 || setC ? house.Ground(u, 0.08f) : wallAt + along * (house.side * 0.08f);
                d.WalkTo(standAt, Walk * 0.85f, PropKind.None, PropSlot.Hand, false, HoldPose);
                const float setFor = 0.5f;
                float y = setC ? house.eave * (i + 0.5f) / 3f : house.eave * 0.5f;
                d.Do(setFor, wallAt, WithHit((ref DollPose p, float t, float l) =>
                {
                    float k = Bump(t, 0f, l);
                    p.lean += (setC ? 30f : 20f) * k; p.armL = new Vector3(70f - 30f * k, 0f, -10f); p.armR = new Vector3(70f - 30f * k, 0f, 10f);
                    if (setC) p.squash = Mathf.Min(p.squash, 1f - 0.12f * k);
                }, setFor - 0.12f));
                float setT = d.t - 0.12f;
                var at = G3(wallAt, y);
                Lay(it, at, setT, setT);
                Mark(s, plan, setT, UpgradeFx.WallPart, i, at);
                Hit(plan, d.m, setT, UpgradeFx.WallPart, i, at);
                s.Fx(setT, setC ? CampFxKind.Grass : CampFxKind.Jolt, at, 0.5f, 3);
                wallsUp = Mathf.Max(wallsUp, setT);
                if (!setC && i < 2) Daub(s, plan, d, house, i, d.t + 0.2f);
            }
            // ---- 3 the roof: the ladder, R.a's three strips on the bare rafters
            // the roofer (free first) brings the ladder as the last wall part stands and climbs; the bare rafters read a beat before
            plan.ladderLies = plan.pileAt + along * house.side * 0.06f;
            r.WalkTo(plan.ladderLies + front * 0.07f);
            r.Until(Mathf.Max(r.t, wallsUp - 0.9f), plan.ladderLies); // the ladder lands on the eave just after it stands
            float stood = SetLadder(s, plan, r, house);
            float onRoof = RooferUp(r, house, Mathf.Max(stood, wallsUp + 0.6f));
            // the short ladder makes the hand-up quick (B85.2 R.b 3: ~4 s a strip): one rung up, and the hander starts the next lift before
            // the roofer is back
            float s0 = Mathf.Max(onRoof - 2.4f, h.t);
            for (int band = 0; band < 3; band++) { Strip(s, plan, h, r, house, band, s0, band == 2, 1); s0 = Mathf.Max(h.t, r.t - 2.4f); }
            RooferDown(r, house);
            // ---- 4 in: the kids run in through the new door, the grown-ups follow; the last turns and looks where the tent stood
            float done = Mathf.Max(r.t, h.t) + 0.2f;
            Mark(s, plan, done, UpgradeFx.Done, 0, G3(house.centre, 0f));
            plan.doneAt = done;
            s.Fx(done, CampFxKind.Dust, G3(house.centre + front * house.Half, 0.01f), 1.2f, 6);
            float tIn = done + 0.6f;
            var door = house.DoorAt;
            for (int i = 0; i < watchers.Count; i++)
            {
                var d = watchers[i];
                bool kid = i < c.householdKid.Count && c.householdKid[i];
                d.Until(done, house.RoofXZ(house.StandU, 0.5f), LookUpPose);
                d.Until(tIn + 0.35f * i, door);
                d.WalkTo(door + front * 0.02f, kid ? KidRun : Walk, PropKind.None, PropSlot.Hand, kid);
                d.Do(0.3f, door - front, null, PropKind.None, DollStyle.Hidden);
            }
            float lastIn = tIn + 0.35f * watchers.Count + 0.2f;
            h.Until(lastIn, door); h.WalkTo(door + front * 0.02f); h.Do(0.3f, door - front, null, PropKind.None, DollStyle.Hidden);
            r.Until(lastIn + 0.5f, door); r.WalkTo(door + front * 0.06f); r.Until(h.t, door);
            r.Do(1f, house.centre + front * 0.1f + along * 0.4f, null, PropKind.None, DollStyle.Look);
            r.Do(0.3f, door - front, null, PropKind.None, DollStyle.Hidden);
            return s;
        }

        // ================================================================== R.c the painted band
        /// <summary>The camp tent's sizes as drawn (radius, height) and the band's height on it.</summary>
        public const float TentR = 0.16f, TentH = 0.3f, BandAt = 0.35f;

        /// <summary>B85.2 R.c (~14 s): the painter dips the brush in the ochre pot, walks round the camera side of the tent painting the band in
        /// three arcs (arm x 90, a sideways sweep, 1.2 s each; each arc appears behind the brush), hangs the rolled pelt over the door (arms x 150),
        /// stands the hurdle on the weather side, steps back and nods: <see cref="UpgradeFx.Done"/>. A kid of the household (<see cref="RoofCast.dotKid"/>)
        /// dips a finger and adds a dot.</summary>
        public static CampScene CampBand(RoofCast c, Vector2 tent, Vector2 toCam, float t0, out RoofPlan plan)
        {
            toCam = Unit(toCam, Vector2.down);
            var house = new RoofHouse { centre = tent, front = toCam, w = 2f * TentR, d = 2f * TentR, rise = TentH, side = 1 };
            var s = new CampScene(CampUse.HouseCampBand, t0, tent + toCam * 0.15f) { holdFocus = true };
            plan = new RoofPlan(RoofStep.CampBand, house);
            var along = house.Along;
            var potAt = tent + Rot(toCam, 75f) * (TentR + 0.12f);
            plan.pileAt = potAt;
            var pelt = PileItem(plan, 0, 4); var hurdle = PileItem(plan, 1, 2);
            // the pelt lies between the last arc and the door, the hurdle just past the last arc on the weather side (away from the pot), so
            // every walk is a step or two (~14 s)
            pelt.legs[0] = new RoofLeg { kind = RoofLegKind.Laid, from = -1f, to = 1e6f, at = G3(tent + Rot(toCam, -30f) * (TentR + 0.13f), 0.015f) };
            hurdle.legs[0] = new RoofLeg { kind = RoofLegKind.Laid, from = -1f, to = 1e6f, at = G3(tent + Rot(toCam, -78f) * (TentR + 0.12f), 0.015f) };
            var p0 = new Doer(s, c.roofer, c.rooferAt);
            plan.roofer = p0.m;
            // dip
            p0.WalkTo(potAt + Rot(toCam, 40f) * 0.07f, Walk, PropKind.Broom);
            p0.Do(0.4f, potAt, DipPose, PropKind.Broom);
            s.Fx(p0.t - 0.1f, CampFxKind.Droplets, G3(potAt, 0.03f), 0.4f, 2);
            // three arcs round the camera side (+55, 0, −55 deg from the camera), each 1.2 s, a side step between
            float bandY = TentH * BandAt;
            for (int k = 0; k < 3; k++)
            {
                var dir = Rot(toCam, 55f * (1 - k));
                var spot = tent + dir * (TentR + 0.07f);
                p0.WalkTo(spot, Walk, PropKind.Broom);
                var at = G3(tent + dir * (TentR * (1f - BandAt)), bandY);
                p0.Do(1.2f, tent, WithHit((ref DollPose p, float t, float l) =>
                {
                    p.armR = new Vector3(85f - 15f * Mathf.Sin(t / l * Mathf.PI), 0f, 8f);
                    p.yaw += 20f * Mathf.Sin(t / l * Mathf.PI * 2f - Mathf.PI * 0.5f);
                    p.lean += 14f; p.squash = Mathf.Min(p.squash, 0.9f);
                }, 0.55f), PropKind.Broom);
                float arcT = p0.t - 1.2f + 0.55f;
                Mark(s, plan, arcT, UpgradeFx.BandArc, k, at);
                Hit(plan, p0.m, arcT, UpgradeFx.BandArc, k, at);
                s.Fx(arcT + 0.1f, CampFxKind.Droplets, at, 0.3f, 2);
            }
            // the pelt over the door
            var peltSpot = new Vector2(pelt.legs[0].at.x, pelt.legs[0].at.z);
            p0.WalkTo(peltSpot + Rot(toCam, -30f) * 0.06f);
            p0.Do(0.6f, peltSpot, LiftPose);
            var l0 = pelt.legs[0]; l0.to = p0.t - 0.2f; pelt.legs[0] = l0;
            pelt.legs.Add(new RoofLeg { kind = RoofLegKind.Held, from = p0.t - 0.2f, to = 1e6f, member = p0.m });
            var doorStand = tent + toCam * (TentR + 0.07f);
            p0.WalkTo(doorStand, Walk, PropKind.None, PropSlot.Hand, false, HoldPose);
            var doorAt = G3(tent + toCam * (TentR * 0.6f), TentH * 0.55f);
            p0.Do(0.7f, tent, WithHit((ref DollPose p, float t, float l) => { float k = In(t, 0f, 0.35f); p.armL = new Vector3(85f + 65f * k, 0f, -8f); p.armR = new Vector3(85f + 65f * k, 0f, 8f); p.offset.y += 0.015f * k; }, 0.45f));
            float peltT = p0.t - 0.25f;
            Lay(pelt, doorAt, peltT, peltT);
            Mark(s, plan, peltT, UpgradeFx.PeltUp, 0, doorAt);
            Hit(plan, p0.m, peltT, UpgradeFx.PeltUp, 0, doorAt);
            // the hurdle on the weather side (away from the pot)
            var hSpot = new Vector2(hurdle.legs[0].at.x, hurdle.legs[0].at.z);
            p0.WalkTo(hSpot + Rot(toCam, -60f) * 0.06f);
            p0.Do(0.6f, hSpot, LiftPose);
            var h0 = hurdle.legs[0]; h0.to = p0.t - 0.2f; hurdle.legs[0] = h0;
            hurdle.legs.Add(new RoofLeg { kind = RoofLegKind.Held, from = p0.t - 0.2f, to = 1e6f, member = p0.m });
            var weatherDir = Rot(toCam, -108f);
            var weather = tent + weatherDir * (TentR + 0.07f);
            p0.WalkTo(weather + weatherDir * 0.08f, Walk * 0.85f, PropKind.None, PropSlot.Hand, false, HoldPose);
            var hAt = G3(weather, 0.04f);
            p0.Do(0.6f, weather, WithHit((ref DollPose p, float t, float l) => { float k = Bump(t, 0f, l); p.lean += 20f * k; p.squash = Mathf.Min(p.squash, 1f - 0.1f * k); p.armL = new Vector3(60f - 25f * k, 0f, -10f); p.armR = new Vector3(60f - 25f * k, 0f, 10f); }, 0.4f));
            float hT = p0.t - 0.2f;
            Lay(hurdle, hAt, hT, hT);
            Mark(s, plan, hT, UpgradeFx.HurdleUp, 0, hAt);
            Hit(plan, p0.m, hT, UpgradeFx.HurdleUp, 0, hAt);
            // the kid's dot, while the painter hangs the pelt
            if (c.dotKid != Nobody)
            {
                var k = new Doer(s, c.dotKid, c.dotKidAt);
                float from = plan.When(UpgradeFx.BandArc, 2) + 0.4f;
                k.Until(from, tent, LookRound(20f, 1.4f));
                k.WalkTo(potAt + Rot(toCam, -10f) * 0.06f, KidWalk);
                k.Do(0.4f, potAt, DipPose);
                var dotDir = Rot(toCam, -22f);
                k.WalkTo(tent + dotDir * (TentR + 0.04f), KidWalk);
                var dotAt = G3(tent + dotDir * (TentR * (1f - BandAt)), bandY + 0.005f);
                k.Do(0.6f, tent, WithHit((ref DollPose p, float t, float l) => { float q = Bump(t, 0f, l); p.armR = Lerp(p.armR, new Vector3(70f, 0f, 6f), q); p.lean += 10f * q; }, 0.3f));
                float dotT = k.t - 0.3f;
                Mark(s, plan, dotT, UpgradeFx.Dot, 0, dotAt);
                Hit(plan, k.m, dotT, UpgradeFx.Dot, 0, dotAt);
                k.Do(0.8f, tent + toCam, CheerPose);
                k.WalkTo(k.at + toCam * 0.3f + along * 0.25f, KidRun, PropKind.None, PropSlot.Hand, true);
            }
            // step back toward the camera and nod: done
            var back = p0.at + toCam * 0.1f;
            p0.WalkTo(back);
            p0.Do(0.8f, tent, (ref DollPose p, float u, float l) => { NodPose(ref p, u, l); HipsPose(ref p, u, l); });
            float done = p0.t - 0.6f;
            Mark(s, plan, done, UpgradeFx.Done, 0, G3(tent, 0f));
            plan.doneAt = done;
            p0.Do(0.6f, tent, HipsPose);
            return s;
        }

        // ================================================================== R.d up a storey
        /// <summary>R.d: the timbers are tapped home on the front wall this far along it from the ladder (toward the middle), at this height over
        /// the roofer's feet on the top rungs (where the head lands, arm x 60, held head first: AnimBench, measured).</summary>
        const float StoreyTapAlong = 0.17f, StoreyTapUp = 0.07f; // the head on the new wall plate

        /// <summary>B85.2 R.d (~44 s): the tall ladder; the roofer pulls the old roof off ridge to eave (three bands, each old bundle thrown down
        /// onto the pile); two squared timbers handed up, each set and tapped from the top rungs (the corner posts pop up, then the upper walls);
        /// R.a's three strips at the new height (tiles); R.a's walls and done beat. <paramref name="after"/>: the two-storey house it becomes (its
        /// footprint, door and ladder are the beat's); the old house is <paramref name="before"/>'s height on that footprint.</summary>
        public static CampScene UpAStorey(RoofCast c, RoofHouse before, RoofHouse after, float t0, out RoofPlan plan)
        {
            var old = after; old.eave = before.eave; old.rise = before.rise; old.over = before.over; old.thick = before.thick; old.lift = before.lift;
            var s = new CampScene(CampUse.HouseUpAStorey, t0, after.Ground(after.LadderU * 0.5f, 0.1f)) { holdFocus = true };
            plan = new RoofPlan(RoofStep.UpAStorey, old) { after = after, pileAt = after.PileAt + after.front * 0.04f };
            plan.ladderLies = plan.pileAt;
            plan.ladderFoot = after.LadderFoot; plan.ladderTop = after.LadderTopXZ; plan.ladderTopY = after.LadderTopY;
            Pile(plan, 2, 1); // two squared timbers
            Pile(plan, 3, 0); // the tiles
            var r = new Doer(s, c.roofer, c.rooferAt); var h = new Doer(s, c.hander, c.handerAt);
            plan.roofer = r.m; plan.hander = h.m;
            var hh = Household(s, c, after);
            var front = after.front;
            // ---- 1 the tall ladder; the roofer up to the old roof's edge
            float stood = SetLadder(s, plan, h, after);
            r.WalkTo(after.LadderFoot + front * 0.04f);
            r.Until(stood, after.LadderTopXZ);
            r.Move(after.OnLadder(0f), 0f, 0.15f, after.LadderTopXZ);
            float oldTop = Mathf.Round(old.EdgeY / RoofGeo.RungUp) * RoofGeo.RungUp;
            Climb(r, after, oldTop, RoofGeo.ClimbPerRung);
            // ---- 2 the old roof off, ridge to eave: stand under the band, pull (1.5 s), the band goes in a puff, its bundle thrown onto the pile
            for (int k = 0; k < 3; k++)
            {
                int band = 2 - k;
                if (k == 0) StepOnto(r, old, old.StandU, 0.42f);
                else if (k == 1) Shuffle(r, old, old.StandU, 0.1f);
                else Shuffle(r, old, old.TakeU, RoofGeo.TakeUp);
                r.Do(1.5f, old.RoofXZ(old.StandU, 1f), PullPose);
                float offT = r.t - 0.5f;
                var at = old.Roof(old.StandU, band / 3f + 1f / 6f);
                Mark(s, plan, offT, UpgradeFx.StripOff, band, at);
                s.Fx(offT, CampFxKind.Chips, at, 0.6f, 4);
                var bundle = InHands(plan, r.m, offT, 6);
                var land = G3(plan.pileAt + after.Along * (-after.side * (0.06f + 0.035f * k)) - front * 0.02f, 0.02f);
                Throw(bundle, land, offT + 0.15f, offT + 0.75f, 0.12f, 1e6f);
            }
            // back onto the ladder, up to the top rungs
            r.Move(after.OnLadder(oldTop), oldTop, 0.35f, after.LadderTopXZ, ClimbPose(0.35f));
            float topY = (after.Rungs - 1) * RoofGeo.RungUp;
            Climb(r, after, topY, RoofGeo.ClimbPerRung);
            // ---- 3 the upper storey: two timbers handed up; each set (arms x 120, Jolt) and tapped three times → the posts, then the upper walls
            float st0 = Mathf.Max(r.t - 2.8f, h.t);
            var wallFace = after.Ground(after.LadderU, -0.2f);
            for (int k = 0; k < 2; k++)
            {
                var it = NextOnPile(plan, 1);
                float up = HandUp(s, plan, h, r, after, it, st0, 3 * RoofGeo.RungUp);
                r.Until(up + 0.1f, wallFace, ClimbPose(10f));
                // owner 2026-12-04 (the head strikes): set and tapped on the wall beside the ladder, a hammer's reach off, turned to it
                var setXZ = after.Ground(after.LadderU - after.side * StoreyTapAlong, 0f);
                var setAt = G3(setXZ, r.y + StoreyTapUp);
                StrikeStand(setXZ, r.at - setXZ, (setXZ - r.at).magnitude, RoofGeo.TapSide, out wallFace);
                r.Do(0.6f, wallFace, (ref DollPose p, float u, float l) => { float q = Bump(u, 0f, l); p.armL = new Vector3(120f - 70f * q, 0f, -10f); p.armR = new Vector3(120f - 70f * q, 0f, 10f); p.lean += 10f * q; });
                r.Do(0.5f, wallFace, (ref DollPose p, float u, float l) => { p.armL = new Vector3(120f, 0f, -10f); p.armR = new Vector3(120f, 0f, 10f); p.lean += 10f * Bump(u, 0f, l); });
                float setT = r.t - 0.1f;
                Lay(it, setAt, setT, setT + 2.2f);
                s.Fx(setT, CampFxKind.Jolt, setAt, 0.5f);
                float tapsFrom = r.t;
                r.Do(3 * RoofGeo.Tap, wallFace, (ref DollPose p, float u, float l) =>
                {
                    int q = Mathf.Min(2, Mathf.FloorToInt(u / RoofGeo.Tap)); float w = u - q * RoofGeo.Tap;
                    p.armR = new Vector3(w < 0.35f ? Mathf.Lerp(RoofGeo.TapLow, RoofGeo.TapHigh, Smooth(w / 0.35f)) : w < 0.5f ? Mathf.Lerp(RoofGeo.TapHigh, RoofGeo.TapLow, (w - 0.35f) / 0.15f) : RoofGeo.TapLow, 0f, 10f);
                    p.armL = new Vector3(110f, 0f, -14f);
                    if (q == 2 && w >= 0.5f) p.hit = 1f;
                }, PropKind.Hammer);
                float pop = tapsFrom + 2 * RoofGeo.Tap + 0.5f;
                for (int i = 0; i < 3; i++) s.Fx(tapsFrom + i * RoofGeo.Tap + 0.5f, CampFxKind.Chips, setAt, 0.4f, 3);
                Mark(s, plan, pop, UpgradeFx.Storey, k, setAt);
                Hit(plan, r.m, pop, UpgradeFx.Storey, k, setAt);
                s.Fx(pop, CampFxKind.Dust, G3(after.centre + front * after.Half, after.eave * 0.5f), 0.8f, 4);
                st0 = Mathf.Max(h.t, r.t - 2.8f);
            }
            // ---- 4 the new roof: step onto the bare rafters, R.a's strips at the new height
            r.Move(after.OnLadder(after.Rungs * RoofGeo.RungUp), after.Rungs * RoofGeo.RungUp, 0.3f, after.LadderTopXZ, ClimbPose(0.3f));
            StepOnto(r, after, after.TakeU, RoofGeo.TakeUp);
            float s0 = Mathf.Max(h.t, r.t - 1.6f);
            for (int band = 0; band < 3; band++) { Strip(s, plan, h, r, after, band, s0, band == 2); s0 = Mathf.Max(h.t, r.t - 1.6f); }
            RooferDown(r, after);
            // ---- 5 walls, done
            r.WalkTo(after.Ground(after.LadderU + after.side * 0.05f, 0.26f));
            float wallsEnd = Walls(s, plan, h, after, new[] { 0, 1, 2 }, Mathf.Max(h.t, r.t - 0.5f));
            r.Until(wallsEnd, after.Ground(0f, 0f), HipsPose);
            h.WalkTo(after.Ground(after.PanelU(2) + 0.08f, 0.24f), Walk, PropKind.Broom);
            float done = wallsEnd + 0.3f;
            r.Until(done, after.RoofXZ(after.StandU, 0.5f), HipsPose);
            h.Until(done, after.RoofXZ(0f, 0.5f), null, PropKind.Broom);
            float end = Done(s, plan, after, hh, r, done);
            h.Until(end, after.RoofXZ(0f, 0.5f), LookUpPose, PropKind.Broom);
            r.Until(end, after.RoofXZ(0f, 0.5f), HipsPose);
            BackToDay(after, hh, c.householdKid, end);
            return s;
        }
    }
}
