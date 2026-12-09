// #897 (B85.3 S.a): the first new roof of each era, a held moment. The neighbours stand in B73's zigzag line from a big pile to the ladder's
// foot and pass the bundles hand to hand (B73's PassLog: the turn to the giver, the take, the swing to the next; 0.65 s a hop, a new bundle
// every 1.2 s, so the arms go in a wave); the hander, two rungs up, hands each up; the roofer lays a strip every ~8 s. The kids run small
// bundles to the ladder's foot (one may drop it: a puff, a jump back, the next passer laughs); the eldest points up at each new strip. Two
// brush the walls; CompletePendingLook; everyone looks up; the household come out, look up, the head claps once and everyone claps; a kid of
// the house runs once round it; the neighbours drift off, one patting the roofer on the back. Every number [est] until AnimLab.
using System.Collections.Generic;
using AquariumCiv.Life;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    public static partial class HouseUpgradeScenes
    {
        /// <summary>S.a: the bundles per strip (eave, middle, ridge), the kids' small bundles (each kid's trips), the wall brush's panel time.</summary>
        public static readonly int[] FirstGroups = { 3, 3, 2 };
        public const int FirstKidTrips = 2;
        public const float FirstPanel = 2.3f, FirstLookApart = 0.2f, FirstHomeApart = 0.6f;

        /// <summary>B73's PassLog pose for passer <paramref name="j"/>, laid over a long part: at each of the passer's <paramref name="times"/>
        /// (scene seconds the bundle reaches them) they turn to the giver, take it (0.25 s), swing to the next (0.3 s) and hand it on; between
        /// bundles they wait turned to the giver, arms ready. <paramref name="turn"/>: the yaw sign that turns them toward the giver.
        /// <paramref name="from"/>: the part's start (scene seconds). A laugh (lean back, a bob) during [<paramref name="laughAt"/>, +0.8 s).</summary>
        static CampPoseFn PassPose(int j, IList<float> times, float turn, float from, float laughAt) => (ref DollPose p, float u, float l) =>
        {
            float t = from + u;
            p.armL = new Vector3(45f, 0f, -14f); p.armR = new Vector3(45f, 0f, 14f);
            float w = -1f;
            foreach (float x in times) if (t >= x && t - x < MomentStagePlan.HopSeconds + 0.1f) w = t - x;
            if (w >= 0f)
            {
                float take = In(w, 0f, 0.25f), swing = In(w, 0.3f, 0.3f);
                p.yaw += turn * Mathf.Lerp(-70f, 70f, swing) * (j == 0 ? 0.6f : 1f);
                p.armL = Lerp(p.armL, new Vector3(80f, 0f, -10f), take); p.armR = Lerp(p.armR, new Vector3(80f, 0f, 10f), take);
                if (j == 0) p.lean += 30f * (1f - In(w, 0f, 0.3f)); // the first lifts it off the pile
            }
            else
            {
                float since = 99f; foreach (float x in times) if (t >= x) since = Mathf.Min(since, t - x - MomentStagePlan.HopSeconds - 0.1f);
                float back = since < 99f ? 1f - In(since, 0f, 0.3f) : 0f; // swinging back to the giver after a hand-on
                p.yaw += turn * Mathf.Lerp(-45f, 70f, back);
            }
            if (laughAt >= 0f && t >= laughAt && t < laughAt + 0.8f)
            {
                float k = Bump(t, laughAt, 0.8f);
                p.lean -= 12f * k; p.offset.y += 0.008f * Mathf.Abs(Mathf.Sin((t - laughAt) * 18f)) * k;
            }
        };

        /// <summary>B85.3 S.a (~52 s). <paramref name="house"/>: the house getting its era's first second look. The cast: the roofer and hander
        /// (two neighbours), <see cref="RoofCast.neighbours"/> (up to 6, the line), <see cref="RoofCast.lineKids"/> (up to 3), the eldest, the
        /// household (inside; they come out at the end).</summary>
        public static CampScene FirstRoof(RoofCast c, RoofHouse house, float t0, out RoofPlan plan)
        {
            int n = Mathf.Clamp(c.neighbours.Count, 1, 6);
            var foot = house.LadderFoot;
            var lineDir = (house.Along * house.side * 0.8f + house.front * 0.6f).normalized;
            var perp = new Vector2(-lineDir.y, lineDir.x); if (Vector2.Dot(perp, house.front) < 0f) perp = -perp; // the camera's side of the line
            Vector2 Spot(int j) => foot + lineDir * (0.13f + MomentStagePlan.PassGap * (n - 1 - j)) + perp * ((j % 2 == 0 ? 1f : -1f) * MomentStagePlan.Zig);
            var pile = foot + lineDir * (0.13f + MomentStagePlan.PassGap * (n - 1) + 0.13f);
            var s = new CampScene(CampUse.HouseFirstRoof, t0, (house.centre + pile) * 0.5f) { holdFocus = true, followReach = 0.3f };
            plan = new RoofPlan(RoofStep.FirstRoof, house) { pileAt = pile, ladderLies = house.Ground(house.LadderU - house.side * 0.06f, 0.07f) };
            Fill(plan);
            Pile(plan, 8, 0);
            int nk = Mathf.Min(3, c.lineKids.Count);
            for (int i = 0; i < nk * FirstKidTrips; i++) { var it = PileItem(plan, 8 + i, 7); it.scale = 0.6f; }
            var heap = foot + perp * 0.24f + lineDir * 0.04f; // the kids' small heap at the ladder's foot, on the camera's side

            var r = new Doer(s, c.roofer, c.rooferAt); var h = new Doer(s, c.hander, c.handerAt);
            plan.roofer = r.m; plan.hander = h.m;
            var line = new List<Doer>(); for (int j = 0; j < n; j++) line.Add(new Doer(s, c.neighbours[j], c.neighboursAt[j]));
            var kids = new List<Doer>(); for (int i = 0; i < nk; i++) kids.Add(new Doer(s, c.lineKids[i], c.lineKidsAt[i]));
            Doer eldest = c.eldest != Nobody ? new Doer(s, c.eldest, c.eldestAt) : null;
            var hh = Household(s, c, house);

            // ---- 1 gather: the ladder, the roofer up, the line forms 0.9 s apart, the kids at the pile, the eldest at the line's head
            float stood = SetLadder(s, plan, h, house);
            float onRoof = RooferUp(r, house, stood);
            h.WalkTo(house.LadderFoot + house.front * 0.04f);
            h.Move(house.OnLadder(0f), 0f, 0.1f, house.LadderTopXZ);
            Climb(h, house, RoofGeo.HandRungs * RoofGeo.RungUp, 0.3f);
            float ready = Mathf.Max(onRoof, h.t);
            for (int j = 0; j < n; j++)
            {
                var d = line[j];
                d.Until(0.9f * j, Spot(j));
                d.WalkTo(Spot(j));
                ready = Mathf.Max(ready, d.t);
            }
            var kidWait = new Vector2[nk];
            for (int i = 0; i < nk; i++) { kidWait[i] = pile + perp * (0.2f + 0.05f * i) + lineDir * (0.05f * i); kids[i].WalkTo(kidWait[i], KidWalk); ready = Mathf.Max(ready, kids[i].t); }
            var eldSpot = pile + perp * 0.14f - lineDir * 0.05f;
            if (eldest != null) { eldest.WalkTo(eldSpot, Walk * 0.8f); ready = Mathf.Max(ready, eldest.t); }
            float LS = ready + 0.3f;

            // ---- 2 pass it along: three waves of bundles, a strip each
            var turns = new float[n + 1];
            for (int j = 0; j < n; j++)
            {
                var F = perp; var g = (j == 0 ? pile : Spot(j - 1)) - Spot(j);
                turns[j] = F.x * g.y - F.y * g.x < 0f ? -1f : 1f;
            }
            var reach = new List<float>[n];
            for (int j = 0; j < n; j++) reach[j] = new List<float>();
            var handerAt = new List<float>();
            float G = LS;
            var swaps = new float[3];
            for (int g = 0; g < 3; g++)
            {
                var group = new List<RoofItem>();
                for (int i = 0; i < FirstGroups[g]; i++)
                {
                    var it = NextOnPile(plan);
                    float T0 = G + i * MomentStagePlan.LogEvery;
                    for (int j = 0; j < n; j++) reach[j].Add(T0 + j * MomentStagePlan.HopSeconds);
                    Lift(s, plan, it, line[0].m, T0 + 0.15f);
                    for (int j = 0; j + 1 < n; j++) Pass(it, line[j + 1].m, T0 + j * MomentStagePlan.HopSeconds + 0.58f, T0 + (j + 1) * MomentStagePlan.HopSeconds, 0.02f);
                    float Tn = T0 + n * MomentStagePlan.HopSeconds;
                    Pass(it, h.m, Tn - 0.07f, Tn, 0.03f);
                    handerAt.Add(Tn);
                    Pass(it, r.m, Tn + 0.3f, Tn + 0.42f, 0.02f);
                    // the roofer takes it at the ladder's top
                    var tface = house.OnLadder(RoofGeo.HandRungs * RoofGeo.RungUp);
                    r.Until(Tn + 0.15f, tface, group.Count > 0 ? (CampPoseFn)((ref DollPose p, float u, float l) => { RoofStandPose(ref p, u, l); HoldPose(ref p, u, l); }) : RoofStandPose);
                    r.Do(RoofGeo.Take, tface, TakePose);
                    group.Add(it);
                }
                Shuffle(r, house, house.StandU, house.BandF(g), g > 0 ? 0.5f : 0.35f, PropKind.None, true);
                swaps[g] = LayAndTap(s, plan, r, house, g, group);
                r.Do(0.25f, house.RoofXZ(house.StandU, 1f), RoofStandPose);
                if (g < 2) Shuffle(r, house, house.TakeU, RoofGeo.TakeUp, 0.5f);
                // the next wave reaches the roofer just as they are back at the ladder's top
                G = Mathf.Max(G + FirstGroups[g] * MomentStagePlan.LogEvery + 0.6f, r.t - n * MomentStagePlan.HopSeconds - 0.2f);
            }
            float passEnd = handerAt[handerAt.Count - 1] + 0.6f;

            // the kids' runs with the small bundles; one may drop it (1 in 2 by the seed): a puff, a jump back, the nearest passer laughs
            bool drops = nk > 0 && MomentStagePlan.Hash01(c.seed, 897, 3) < 0.5f;
            float laughAt = -1f; int laugher = -1;
            for (int i = 0; i < nk; i++)
            {
                var kd = kids[i];
                for (int q = 0; q < FirstKidTrips; q++)
                {
                    var it = NextOnPile(plan, 7);
                    var itSpot = new Vector2(it.legs[0].at.x, it.legs[0].at.z);
                    kd.Until(LS + 1f + i * 1.4f + q * 4.6f, itSpot);
                    kd.WalkTo(itSpot + perp * 0.12f, KidWalk);
                    kd.Do(0.4f, itSpot, LiftPose);
                    Lift(s, plan, it, kd.m, kd.t - 0.15f);
                    bool drop = drops && i == 0 && q == 1;
                    var dest = heap + lineDir * (0.03f * (i - 1)) + perp * (0.025f * q);
                    if (drop)
                    {
                        var mid = Vector2.Lerp(kd.at, dest, 0.5f);
                        kd.WalkTo(mid, KidRun, PropKind.None, PropSlot.Hand, true, HoldPose);
                        float dropT = kd.t + 0.05f;
                        Lay(it, G3(mid + perp * 0.03f, 0.01f), dropT, dropT + 0.05f);
                        Mark(s, plan, dropT, UpgradeFx.Drop, i, G3(mid, 0.01f));
                        s.Fx(dropT, CampFxKind.Dust, G3(mid, 0.01f), 0.6f, 4);
                        kd.Do(0.7f, mid + perp, (ref DollPose p, float u, float l) => { ArmsUpPose(ref p, u, l); p.lean -= 10f * Bump(u, 0f, 0.4f); });
                        laughAt = dropT + 0.2f;
                        float best = 1e9f; for (int j = 0; j < n; j++) { float dd = (Spot(j) - mid).sqrMagnitude; if (dd < best) { best = dd; laugher = j; } }
                    }
                    else
                    {
                        kd.WalkTo(dest - perp * 0.04f, KidRun, PropKind.None, PropSlot.Hand, true, HoldPose);
                        kd.Do(0.35f, dest, (ref DollPose p, float u, float l) => { CrouchPose(ref p, u, l); p.armL = new Vector3(35f, 0f, -10f); p.armR = new Vector3(35f, 0f, 10f); });
                        Lay(it, G3(dest, 0.012f), kd.t - 0.15f, 1e6f);
                    }
                    kd.WalkTo(kidWait[i], KidRun, PropKind.None, PropSlot.Hand, true);
                }
            }

            // the line's long passing part, the hander's hand-ups, the eldest's points
            for (int j = 0; j < n; j++)
            {
                var d = line[j];
                d.Until(LS - 0.4f, Spot(j) + perp, (ref DollPose p, float u, float l) => { p.armL = new Vector3(45f, 0f, -14f); p.armR = new Vector3(45f, 0f, 14f); });
                float from = d.t;
                d.Do(passEnd - from, Spot(j) + perp, PassPose(j, reach[j], turns[j], from, j == laugher ? laughAt : -1f));
            }
            {
                float from = h.t;
                var hands = handerAt.ToArray();
                h.Do(passEnd - from, house.LadderTopXZ, (ref DollPose p, float u, float l) =>
                {
                    float t = from + u;
                    p.armL = new Vector3(120f, 0f, -14f); p.armR = new Vector3(120f, 0f, 14f);
                    foreach (float x in hands)
                    {
                        if (t >= x - 0.45f && t < x) { float k = In(t, x - 0.45f, 0.3f); p.armL = Lerp(p.armL, new Vector3(40f, 0f, -12f), k); p.armR = Lerp(p.armR, new Vector3(40f, 0f, 12f), k); p.yaw += 60f * k; }
                        else if (t >= x && t < x + 0.6f) HandUpPose(ref p, t - x, 0.6f);
                    }
                });
            }
            if (eldest != null)
            {
                var roofAt = house.RoofXZ(house.StandU, 0.5f);
                foreach (float sw in swaps)
                {
                    eldest.Until(sw + 0.1f, roofAt, LookUpPose);
                    eldest.Do(0.8f, roofAt, (ref DollPose p, float u, float l) => { LookUpPose(ref p, u, l); float k = In(u, 0f, 0.2f); p.armR = Lerp(p.armR, new Vector3(150f, 0f, 4f), k); });
                    eldest.Do(0.4f, roofAt, NodPose);
                }
            }

            // ---- 3 the walls: the roofer comes down; the hander and the line's last brush (the middle and the left, then the right together)
            RooferDown(r, house);
            Climb(h, house, 0f, RoofGeo.DownPerRung);
            var brusher = line[n - 1];
            float wallsFrom = Mathf.Max(passEnd + 0.3f, Mathf.Max(h.t, brusher.t));
            float e1 = Walls(s, plan, h, house, new[] { 1, 2 }, wallsFrom, true, FirstPanel);
            float e2 = Walls(s, plan, brusher, house, new[] { 0, 2 }, wallsFrom, true, FirstPanel, 1, -0.07f); // the last panel together: the hander's is the one that wipes
            float wallsEnd = Mathf.Max(e1, e2);
            // the line breaks into a half ring on the camera side, 0.3-0.5 u from the wall
            var ring = new List<Doer>();
            for (int j = 0; j < n - 1; j++) ring.Add(line[j]);
            if (eldest != null) ring.Add(eldest);
            ring.AddRange(kids);
            ring.Add(r);
            var ringC = house.Ground(0f, 0f);
            var spots = new Vector2[ring.Count];
            for (int i = 0; i < ring.Count; i++)
            {
                float a = Mathf.Lerp(-70f, 70f, ring.Count == 1 ? 0.5f : i / (float)(ring.Count - 1));
                spots[i] = ringC + Rot(house.front, a) * (0.34f + 0.12f * (i % 2));
                var d = ring[i];
                d.Until(Mathf.Max(d.t, passEnd + 0.2f + 0.15f * i), ringC, null);
                d.WalkTo(spots[i], d == r ? Walk : kids.Contains(d) ? KidWalk : Walk);
            }

            // ---- 4 done: CompletePendingLook; everyone steps back 0.05 u and looks up, one after another
            float done = wallsEnd + 0.4f;
            Mark(s, plan, done, UpgradeFx.Done, 0, G3(house.centre, 0f));
            plan.doneAt = done;
            s.Fx(done, CampFxKind.Dust, G3(house.centre + house.front * house.Half, 0.01f), 1.4f, 8);
            h.WalkTo(house.Ground(house.PanelU(2) + 0.1f, 0.3f), Walk, PropKind.Broom);
            brusher.WalkTo(house.Ground(house.PanelU(0) - 0.1f, 0.3f), Walk, PropKind.Broom);
            ring.Add(h); ring.Add(brusher);
            var roofMid = house.RoofXZ(0f, 0.5f);
            for (int i = 0; i < ring.Count; i++)
            {
                var d = ring[i];
                d.Until(done + 0.3f + FirstLookApart * i, roofMid, null, d == h || d == brusher ? PropKind.Broom : PropKind.None);
                var back = d.at + (d.at - ringC).normalized * 0.05f;
                d.Move(back, 0f, 0.3f, roofMid);
                d.Do(1.5f, roofMid, LookUpPose, d == h || d == brusher ? PropKind.Broom : PropKind.None);
            }

            // ---- 5 the household come out (0.6 s apart), look up; the head claps once, everyone claps; a kid runs once round the house
            float outAt = done + 1.6f + FirstLookApart * ring.Count;
            var homeOut = new List<Vector2>();
            for (int i = 0; i < hh.Count; i++)
            {
                var d = hh[i];
                d.Until(outAt + FirstHomeApart * i, house.DoorAt + house.front, null, PropKind.None, DollStyle.Hidden);
                var at = house.DoorAt + house.front * 0.2f + house.Along * ((i - (hh.Count - 1) * 0.5f) * 0.09f);
                d.WalkTo(at, Walk * 0.8f);
                d.Do(1.5f, roofMid, LookUpPose);
                homeOut.Add(at);
            }
            float clapT = outAt + FirstHomeApart * hh.Count + 1.8f;
            if (hh.Count > 0)
            {
                hh[0].Until(clapT, ringC + house.front * 0.4f, null);
                hh[0].Do(0.6f, ringC + house.front * 0.4f, ClapOncePose);
            }
            float allClap = clapT + 0.5f;
            foreach (var d in ring) { d.Until(allClap, ringC, null, d == h || d == brusher ? PropKind.None : PropKind.None); d.Do(1f, ringC, ClapOncePose); }
            for (int i = 1; i < hh.Count; i++) { hh[i].Until(allClap, ringC + house.front, null); hh[i].Do(1f, ringC + house.front, ClapOncePose); }
            if (hh.Count > 0) hh[0].Do(Mathf.Max(0.1f, allClap + 1f - hh[0].t), ringC + house.front, ClapOncePose);
            // a kid of the house runs once round it (3 s)
            for (int i = 0; i < hh.Count; i++)
            {
                if (i >= c.householdKid.Count || !c.householdKid[i]) continue;
                var d = hh[i];
                float hw = house.w * 0.5f + 0.12f, hd = house.Half + 0.12f;
                var a = house.Along; var f = house.front;
                var path = new[] { house.centre + f * hd + a * hw, house.centre - f * hd + a * hw, house.centre - f * hd - a * hw, house.centre + f * hd - a * hw, homeOut[i] };
                foreach (var pnt in path) d.WalkTo(pnt, KidRun, PropKind.None, PropSlot.Hand, true);
                d.Do(0.6f, ringC, CheerPose);
                break;
            }
            // the neighbours drift back to their day; one pats the roofer on the back first
            float drift = allClap + 1.0f; // as the clap ends
            if (n > 1)
            {
                var pat = line[0]; // the nearest of the line to the roofer
                for (int j = 1; j < n - 1; j++) if ((line[j].at - r.at).sqrMagnitude < (pat.at - r.at).sqrMagnitude) pat = line[j];
                pat.Until(drift, r.at);
                pat.WalkTo(r.at - house.front * 0.0f + Rot(house.front, 90f) * 0.08f);
                pat.Do(0.5f, r.at, (ref DollPose p, float u, float l) => { float k = Bump(u, 0f, 0.4f); p.armR = Lerp(p.armR, new Vector3(90f, 0f, -10f), k); });
                r.Until(pat.t, ringC, null);
                r.Do(0.6f, pat.at, NodPose);
            }
            for (int i = 0; i < ring.Count; i++)
            {
                var d = ring[i];
                d.Until(Mathf.Max(d.t, drift + 0.15f * i), ringC, null, d == h || d == brusher ? PropKind.Broom : PropKind.None);
                var away = d.at + (d.at - ringC).normalized * 0.5f;
                if (kids.Contains(d)) d.WalkTo(away, KidRun, PropKind.None, PropSlot.Hand, true);
                else d.WalkTo(away, Walk, d == h || d == brusher ? PropKind.Broom : PropKind.None);
            }
            return s;
        }
    }
}
