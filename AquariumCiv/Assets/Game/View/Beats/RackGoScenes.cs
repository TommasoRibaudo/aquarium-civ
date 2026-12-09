// #878 (B91.e, ★ Q7: build it; option B of both buildings): the day the racks go. At the first quiet hour after the town's smokehouse stands,
// two grown-ups take the camp's fish rack down as in B27 (the last fish into the basket, the poles pulled) and carry its bar to the smokehouse,
// where it is set up as a rod at the hearth hatch (drawn there from then on). Another day the hide rack goes to the tannery (the pelts over the
// shoulder, the pole carried; in at the door, the pelts show on the loft's rail: c.7's indoor step), and the drying mat is rolled up and carried
// to the slatted lean-to (B91.11: no ladder). One a day, the fish rack first; offline the racks are simply gone (the director's rule, not here).
// Pure CampScene builders on B86's kit; named poses for the AnimBench clips 878-racks-*. Every number [est].
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;
using SH = AquariumCiv.View.SmokehouseB;
using TB = AquariumCiv.View.TanneryB;

namespace AquariumCiv.View
{
    public static class RackGoScenes
    {
        static void Do(CampScene s, float t, SmokeTanFx what, Vector3 at, int member = -1, float value = 0f) => SmokehouseScenes.Do(s, t, what, at, member, value);
        static float Hit(float t, float at) => SmokehouseScenes.Hit(t, at);
        static Vector2 G2(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>The camp rack's bar height and half length (FishRackPieces at camp scale) [est]; the carried bar's length.</summary>
        public const float BarUp = 0.175f, BarHalf = 0.08f;

        // ================================================================== the poses (named for AnimBench)
        /// <summary>Both pull a post up out of the ground (arms x 70, lean back 12 with a heave; the hit as it comes free).</summary>
        public static void PullPostPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f), heave = Bump(t, 0.25f, 0.5f);
            var a = Lerp(new Vector3(30f, 0f, 8f), new Vector3(70f, 0f, 4f), k); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z);
            p.lean += 10f * k - 22f * heave; p.squash -= 0.06f * heave; p.hit = Hit(t, 0.5f);
        }
        /// <summary>Carrying the bar between the two (one hand each, x 60 out to the side).</summary>
        public static void CarryBarRPose(ref DollPose p, float t, float len) { p.armR = new Vector3(58f, 0f, 20f); }
        public static void CarryBarLPose(ref DollPose p, float t, float len) { p.armL = new Vector3(58f, 0f, -20f); }
        /// <summary>The bar set up as a rod in the hatch (both arms x 110, a push in; the hit).</summary>
        public static void SetRodPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, len); var a = Lerp(new Vector3(58f, 0f, 10f), new Vector3(112f, 0f, 4f), up); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 8f * up; p.hit = Hit(t, len * 0.5f);
        }
        /// <summary>The pelts lifted off the rack onto the shoulder (x 30 → 150 → the shoulder, a squash).</summary>
        public static void PeltsUpPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, len); p.armR = Lerp(new Vector3(40f, 0f, 8f), new Vector3(150f, 0f, -12f), up); p.armL = new Vector3(p.armR.x - 10f, 0f, 12f); p.squash -= 0.05f * Bump(t, len * 0.5f, len * 0.5f); p.hit = Hit(t, 0.3f);
        }
        /// <summary>The mat rolled up (crouched, both arms pushing the roll forward, x 40 ↔ 60 at 2 Hz).</summary>
        public static void RollMatPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f)), f = Mathf.Sin(t * 2f * Mathf.PI * 2f);
            p.squash = Mathf.Lerp(p.squash, 0.74f, k); p.offset.y -= 0.025f * k; p.lean += 32f * k;
            var a = new Vector3(50f + 10f * f, 0f, 6f); p.armR = Lerp(p.armR, a, k); p.armL = Lerp(p.armL, new Vector3(a.x, 0f, -6f), k);
            p.hit = k > 0.9f && Mathf.Repeat(t, 0.5f) < 0.1f && t > 0.3f && t < len - 0.4f ? 1f : 0f;
        }
        /// <summary>The rolled mat laid on the lean-to's low tray (from the shoulder, both arms x 90 → 60, bent; the hit).</summary>
        public static void LayMatPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len); var a = Lerp(new Vector3(140f, 0f, -10f), new Vector3(62f, 0f, 4f), In(t, 0f, len * 0.6f)); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 20f * d; p.hit = Hit(t, len * 0.55f);
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("RackPullPost", PullPostPose), ("RackCarryBarR", CarryBarRPose), ("RackCarryBarL", CarryBarLPose), ("RackSetRod", SetRodPose),
            ("RackPeltsUp", PeltsUpPose), ("RackRollMat", RollMatPose), ("RackLayMat", LayMatPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        static CampScene Scene(float t0, Vector2 focus, SmokeTanLot lot) => new CampScene(CampUse.RacksGo, t0, focus) { holdFocus = false, p0 = lot.mid, p1 = lot.outward };

        /// <summary>The camp rack's bar as a thing (along <paramref name="along"/>), at its height over <paramref name="rack"/>.</summary>
        static HouseThing Bar(HouseUse u, Vector2 rack, Vector2 along)
        {
            var b = u.Thing(HouseThingKind.Pole); b.outward = along; b.length = BarHalf * 2f;
            b.Ground(0f, rack, BarUp, 0f, 0f, 90f);
            return b;
        }

        /// <summary>B91.e, the fish rack (the first day): <paramref name="a"/> takes the last fish off into the basket (R TakeDownFish), both pull a
        /// post each (the rack is gone: <see cref="SmokeTanFx.RackGone"/> 0), carry the bar between them to the smokehouse and set it up as the
        /// low rod in the hearth hatch. <paramref name="rack"/>: the camp rack's middle, its bar along <paramref name="along"/>.
        /// <see cref="CampScene.a"/>: the posts pulled; <see cref="CampScene.b"/>: the rod set.</summary>
        public static HouseUse FishRackGoes(int a, Vector2 aAt, int b, Vector2 bAt, Vector2 rack, Vector2 along, SmokeTanLot lot, float t0)
        {
            along = Unit(along, Vector2.right);
            var u = new HouseUse(Scene(t0, rack, lot));
            var s = u.scene;
            var bar = Bar(u, rack, along);
            var fish = u.Thing(HouseThingKind.Fish); fish.outward = along; fish.Ground(0f, rack + along * 0.04f, BarUp);
            var side = new Vector2(-along.y, along.x);
            var wa = new Who(u, a, aAt); var wb = new Who(u, b, bAt);
            var sa = rack + along * BarHalf + side * 0.05f; var sb = rack - along * BarHalf + side * 0.05f;
            wa.Go(rack + along * 0.04f + side * 0.055f, rack + along * 0.04f, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            var take = wa.Do(0.75f, MarketPartScenes.TakeFishPose, DollStyle.Stand, rack + along * 0.04f, PropKind.FishBasket, PropSlot.Arms);
            fish.Held(take.from + 0.3f, wa.m, HouseGrip.HandR, 0.1f); fish.Gone(take.to - 0.05f);
            var basketAt = wa.at + side * 0.05f;
            var bk = u.Thing(HouseThingKind.Basket); bk.Ground(take.to + 0.6f, basketAt, 0f);
            wa.Do(0.6f, SmokehouseScenes.SetBasketPose, DollStyle.Stand, basketAt, PropKind.FishBasket, PropSlot.Arms);
            wa.Go(sa, rack + along * BarHalf);
            wb.Go(sb, rack - along * BarHalf);
            float pull = Mathf.Max(wa.t, wb.t); wa.Until(pull); wb.Until(pull);
            wa.Do(0.9f, PullPostPose, DollStyle.Stand, rack + along * BarHalf); wb.Do(0.9f, PullPostPose, DollStyle.Stand, rack - along * BarHalf);
            s.a = pull + 0.5f;
            Do(s, s.a, SmokeTanFx.RackGone, new Vector3(rack.x, 0f, rack.y), wa.m, 0f);
            bar.Held(s.a + 0.2f, wa.m, HouseGrip.Pair, 0.25f, 0f, 90f, wb.m);
            // carried between them to the hatch: a in front (right hand), b behind (left hand), side by side along the way
            var hatchStand = lot.At(SH.HatchStand); var hatch = lot.At(SH.Hatch);
            var way = Unit(hatchStand - rack, Vector2.right); var across = new Vector2(-way.y, way.x);
            var endA = hatchStand + across * 0.06f - way * 0.02f; var endB = hatchStand - across * 0.06f - way * 0.02f;
            float walk = WalkTime(sa, endA, Walk * 0.85f);
            wa.Go(endA, hatch, Walk * 0.85f, CarryBarRPose); wb.Go(endB, hatch, (endB - sb).magnitude / Mathf.Max(0.05f, walk - 0.25f), CarryBarLPose);
            float set = Mathf.Max(wa.t, wb.t); wa.Until(set, CarryBarRPose); wb.Until(set, CarryBarLPose);
            wa.Do(0.8f, SetRodPose, DollStyle.Stand, hatch); wb.Do(0.8f, SetRodPose, DollStyle.Stand, hatch);
            s.b = set + 0.4f;
            var rod = lot.At3(SH.Hatch.x, SH.RodLow, SH.Hatch.y - 0.012f);
            bar.Ground(s.b, G2(rod), rod.y, 0.15f, 0f, 90f);
            wa.Do(0.6f, MarketPartScenes.NodPose); wb.Do(0.6f, MarketPartScenes.NodPose);
            wa.Go(basketAt + side * 0.05f, basketAt);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>B91.e, the hide rack (another day): <paramref name="a"/> lifts the <paramref name="pelts"/> pelts off onto the shoulder, <paramref name="b"/>
        /// pulls the rack's pole (<see cref="SmokeTanFx.RackGone"/> 1); both carry them to the tannery and in at the door; the pelts show on the
        /// loft's rail (<see cref="SmokeTanFx.RailHide"/>); they come out. <see cref="CampScene.a"/>: the rack gone; <see cref="CampScene.b"/>: on the rail.</summary>
        public static HouseUse HideRackGoes(int a, Vector2 aAt, int b, Vector2 bAt, Vector2 rack, Vector2 along, int pelts, SmokeTanLot lot, float t0)
        {
            along = Unit(along, Vector2.right); pelts = Mathf.Clamp(pelts, 1, 3);
            var u = new HouseUse(Scene(t0, rack, lot));
            var s = u.scene;
            var side = new Vector2(-along.y, along.x);
            var bar = Bar(u, rack, along);
            var ps = new HouseThing[pelts];
            for (int i = 0; i < pelts; i++) { ps[i] = u.Thing(HouseThingKind.Hide); ps[i].halfWidth = TanneryScenes.HideHalf; ps[i].Ground(0f, rack + along * (-0.04f + 0.08f * i / Mathf.Max(1, pelts - 1)), BarUp - 0.035f); }
            var wa = new Who(u, a, aAt); var wb = new Who(u, b, bAt);
            wa.Go(rack + side * 0.06f, rack);
            var up = wa.Do(0.8f + 0.5f * (pelts - 1), PeltsUpPose, DollStyle.Stand, rack);
            for (int i = 0; i < pelts; i++) ps[i].Held(up.from + 0.3f + 0.4f * i, wa.m, HouseGrip.Back, 0.25f, 0.03f);
            wb.Until(up.to - 0.4f);
            wb.Go(rack - along * BarHalf + side * 0.05f, rack - along * BarHalf);
            wb.Do(0.9f, PullPostPose, DollStyle.Stand, rack - along * BarHalf);
            s.a = wb.t - 0.4f;
            Do(s, s.a, SmokeTanFx.RackGone, new Vector3(rack.x, 0f, rack.y), wb.m, 1f);
            bar.Held(s.a + 0.2f, wb.m, HouseGrip.Hands, 0.2f, 0f, 30f);
            var door = lot.At(TB.Door); var inside = door + lot.outward * -0.05f;
            wa.Go(door + lot.outward * 0.05f + lot.Right * 0.02f, door);
            wa.Go(door, inside);
            wa.at = inside; float inA = wa.t; wa.Hide(2.6f);
            for (int i = 0; i < pelts; i++) ps[i].Gone(inA + 0.05f);
            wb.Until(inA + 0.4f);
            wb.Go(door + lot.outward * 0.06f, door, 0f, CarryBarRPose);
            wb.Go(door, inside, 0f, CarryBarRPose);
            wb.at = inside; float inB = wb.t; wb.Hide(1.8f);
            bar.Gone(inB + 0.05f);
            s.b = inA + 1.4f;
            for (int i = 0; i < pelts; i++)
            {
                var r = TanneryScenes.RailSpot(lot, i);
                var h = u.Thing(HouseThingKind.Hide); h.halfWidth = TanneryScenes.HideHalf; h.Ground(s.b + 0.5f * i, G2(r), r.y);
                Do(s, s.b + 0.5f * i, SmokeTanFx.RailHide, r, wa.m, i);
            }
            float outT = Mathf.Max(wa.t, wb.t); wa.Until(outT); wb.Until(outT + 0.6f);
            wa.Go(door + lot.outward * 0.12f + lot.Right * -0.06f, door + lot.outward);
            wb.Go(door + lot.outward * 0.12f + lot.Right * 0.06f, door + lot.outward);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>B91.e, the drying mat (the third day; B91.11: to the slatted lean-to, no ladder): <paramref name="a"/> crouches at the mat and rolls
        /// it up (<see cref="SmokeTanFx.RackGone"/> 2), shoulders the roll, carries it to the smokehouse's lean-to and lays it on the low tray.
        /// <see cref="CampScene.a"/>: rolled; <see cref="CampScene.b"/>: laid in the lean-to.</summary>
        public static HouseUse MatGoes(int a, Vector2 aAt, Vector2 mat, Vector2 along, SmokeTanLot lot, float t0)
        {
            along = Unit(along, Vector2.right);
            var u = new HouseUse(Scene(t0, mat, lot));
            var s = u.scene;
            var side = new Vector2(-along.y, along.x);
            var m = u.Thing(HouseThingKind.Mat); m.outward = side; m.length = 0.14f; m.halfWidth = 0.06f; m.Ground(0f, mat, 0.003f);
            var w = new Who(u, a, aAt);
            var start = mat - along * 0.09f;
            w.Go(start, mat);
            var roll = w.Do(2.0f, RollMatPose, DollStyle.Stand, mat);
            m.Ground(roll.from + 0.3f, mat - along * 0.03f, 0.003f, 1.6f, 0f, 90f);
            s.a = roll.to;
            Do(s, s.a, SmokeTanFx.RackGone, new Vector3(mat.x, 0f, mat.y), w.m, 2f);
            var up = w.Do(0.6f, SmokehouseScenes.ShoulderSackPose, DollStyle.Stand, mat);
            m.Gone(up.from + 0.3f);
            var loft = lot.At(SH.Loft);
            w.Go(lot.At(SH.LoftStand), loft, 0f, null, PropKind.Bundle, PropSlot.Shoulder);
            var lay = w.Do(0.9f, LayMatPose, DollStyle.Stand, loft);
            s.b = lay.from + 0.5f;
            var low = lot.At3(SH.Loft.x, SH.TrayLow + 0.008f, SH.Loft.y + 0.03f);
            var rolled = u.Thing(HouseThingKind.Mat); rolled.outward = side; rolled.length = 0.05f; rolled.halfWidth = 0.012f; rolled.Ground(s.b, G2(low), low.y, 0.12f, 0f, 90f);
            w.Do(0.5f);
            w.Go(aAt);
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
