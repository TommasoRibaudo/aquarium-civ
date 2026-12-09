// #926 (docs/design/animation-specs.md B88.c, a draft for the owner's sign-off): the town church's bell rope, as a pure CampScene builder on
// B86's kit (HouseUse, HouseThing, HousePieceScenes.Who) and B87's market bell (MarketPartScenes.Bell). At dawn the shrine-keeper walks to the
// church's door, unhooks the rope that hangs out of the little window over the door (the Norman tower's round window; the tiered stave
// church's slit in the nave's front gable, the rope lying over the porch roofs), pulls it four times (each pull: down with a knee bend, the
// bell up in the tower swings out and a bronze note puffs; then the rope rises and takes the arms up to a full stretch on tiptoe); on the last
// rise the rope lifts the keeper off their feet for a moment; they hook the rope back, look up at the bell and go. Sometimes a kid of the
// house tags along and stands by the door with the hands over the ears. The village churches keep the hand bell (RingBell, DollStyle.Bell).
// Every pose is a named static method (PoseOf / NameOf), so the AnimBench clips (Tools/AnimBench/clips/b88c-*, written from this builder by
// Tools/AnimBench.Tests/ChurchBellClipTests) step the same timeline. Every number [est] until the owner signs the clips off.
//
// The doll's reach (PegDoll: shoulder 0.12 up, arm 0.075): hands reach ~0.2 u up standing, ~0.075 with the arms at 55 deg. The rope's end
// rests on a hook beside the door at 0.13 (in reach); its top is the window (Norman 0.39 up, the stave slit 0.36 up at a 1.04 lot).
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;

namespace AquariumCiv.View
{
    /// <summary>B88.c: the rope and the bell in the church design's own space (ChurchLooks: x right, y back with the front at −y, z up),
    /// before the lot's fit, and the pull's timing [est].</summary>
    public static class ChurchBellGeo
    {
        /// <summary>The Norman church (PiecesChurch.NormanChurch): the tower's front face (the door's), the round window over the door (its sill),
        /// the hook beside the door (left of it, the camera's side), the swinging bell (the front belfry pair's left one, ChurchLooks' bell).</summary>
        public const float NormanFace = -0.345f, NormanWindowZ = 0.375f, NormanHookU = -0.058f;
        /// <summary>The tiered stave church (PiecesChurch.TieredStaveChurch): the nave's front gable (its slit 0.35 up); at rest the rope lies over
        /// the aisle roof's eave and hangs to its hook on the door frame's left post (y: just out of the walkway's face).</summary>
        public const float StaveSlitY = -0.176f, StaveSlitZ = 0.35f, StaveHookY = -0.27f, StaveHookU = -0.055f;
        /// <summary>The rope's end at rest (on its hook), how far out of the tower's face it hangs.</summary>
        public const float HookH = 0.13f, RopeOut = 0.008f;
        /// <summary>The swinging bell's hanger (PiecesChurch's Bell centre): Norman the front belfry's left bell 0.613 up; the tiered church's is
        /// ChurchLooks' bell. #926 (★ Q3): it is drawn 1.4× its #923 size (Norman r 0.0095, tiered 0.011) so the swing reads.</summary>
        public const float NormanBellZ = 0.613f, BellScale = 1.4f, NormanBellR = 0.0095f * BellScale, StaveBellR = 0.011f * BellScale;

        /// <summary>The rope at rest in the design's space (x right, y back, z up): from where it hangs to its end on the hook (the stave church's
        /// bends over the aisle roof's eave).</summary>
        public static Vector3[] RestPath(ChurchLook look) => look == ChurchLook.CTown
            ? new[] { new Vector3(0f, StaveSlitY, StaveSlitZ), new Vector3(-0.03f, -0.228f, 0.25f), new Vector3(StaveHookU, StaveHookY, HookH) }
            : new[] { new Vector3(0f, NormanFace - RopeOut, NormanWindowZ), new Vector3(NormanHookU, NormanFace - RopeOut, HookH) };
        /// <summary>The hook (design space): Norman on the tower's face, the stave church on the door frame's left post.</summary>
        public static Vector3 Hook(ChurchLook look) => look == ChurchLook.CTown ? new Vector3(StaveHookU - 0.003f, StaveHookY + 0.008f, HookH + 0.004f) : new Vector3(NormanHookU, NormanFace - 0.004f, HookH + 0.004f);
        /// <summary>The swinging bell's hanger (design space) and its radius.</summary>
        public static Vector3 BellAt(ChurchLook look) { var s = ChurchLooks.SpecOf(look); return look == ChurchLook.CTown ? new Vector3(s.bellX, s.bellY, s.bellZ) : new Vector3(s.bellX, NormanFace, NormanBellZ); }
        public static float BellR(ChurchLook look) => look == ChurchLook.CTown ? StaveBellR : NormanBellR;
        /// <summary>Where the keeper stands to pull: left of the door (the hook's side), a little out from its face, side-on to the wall and
        /// facing along it toward the rope (the pull is seen in profile, the rope never behind the body); the kid's spot right of the door.</summary>
        public const float StandOut = 0.05f, StandU = -0.1f, KidOut = 0.1f, KidU = 0.14f;
        /// <summary>The tiered stave church: its walkway roof's eave reaches 0.025 past the door's face at 0.1 up (head height): the keeper stands
        /// clear of it.</summary>
        public const float StaveStandOut = 0.075f;
        /// <summary>★ Q2: four pulls; each: down (the bell swings out, the ring) and the rope's rise (arms up to a full stretch on tiptoe).</summary>
        public const int Pulls = 4;
        public const float PullDown = 0.4f, PullRise = 0.6f, Pull = PullDown + PullRise;
        /// <summary>★ Q3: the bell's swing (deg each way), its swing back on the rise and the settle after the last pull.</summary>
        public const float Swing = 40f, SwingBack = -32f;
        /// <summary>★ Q4: the last rise lifts the keeper this high off the ground (a little hang on the rope), over the last rise.</summary>
        public const float Lift = 0.022f;
    }

    /// <summary>B88.c: the bell rope as the director sees it, in the box: the window the rope hangs from, the rope's end at rest (the hook),
    /// the bell (where it hangs), the door's face point, the way out, where the keeper pulls and where the kid stands.</summary>
    public struct ChurchBellRope
    {
        public ChurchLook look;
        public Vector3 top, rest, bell;
        public Vector2 door, outward, right, stand, pullFace, kidSpot;
        public float k;
        /// <summary>The swinging bell's radius in the box (its mesh is PiecesChurch's bell at this size).</summary>
        public float bellR;

        /// <summary>Is there a rope at all? Only the town looks (★ Q1: the village churches keep the hand bell).</summary>
        public static bool Has(ChurchLook look) => ChurchLooks.IsTown(look);

        /// <summary>The rope of a church of <paramref name="look"/> on a lot of <paramref name="w"/> × <paramref name="d"/> whose middle is
        /// <paramref name="lot"/> and whose front (the door's side) faces <paramref name="outward"/>.</summary>
        public static ChurchBellRope Of(ChurchLook look, Vector2 lot, Vector2 outward, float w, float d)
        {
            ChurchLooks.Fit(w, d, out float k, out float sx);
            outward = Unit(outward, Vector2.down);
            var right = new Vector2(-outward.y, outward.x);
            // design (x right, y back) → the box: x along right (stretched), y against outward
            Vector2 G(float x, float y) => lot + right * (x * k * sx) - outward * (y * k);
            Vector3 G3(float x, float y, float z) { var g = G(x, y); return new Vector3(g.x, z * k, g.y); }
            var s = ChurchLooks.SpecOf(look);
            var r = new ChurchBellRope { look = look, outward = outward, right = right, k = k };
            var path = ChurchBellGeo.RestPath(look);
            r.top = G3(path[0].x, path[0].y, path[0].z);
            r.rest = G3(path[path.Length - 1].x, path[path.Length - 1].y, path[path.Length - 1].z);
            var bell = ChurchBellGeo.BellAt(look);
            r.bell = G3(bell.x, bell.y, bell.z);
            r.bellR = ChurchBellGeo.BellR(look) * k;
            r.door = G(0f, s.doorY);
            r.stand = G(ChurchBellGeo.StandU, s.doorY) + outward * (look == ChurchLook.CTown ? ChurchBellGeo.StaveStandOut : ChurchBellGeo.StandOut);
            r.pullFace = r.stand + right;
            r.kidSpot = G(ChurchBellGeo.KidU, s.doorY) + outward * ChurchBellGeo.KidOut;
            return r;
        }

        /// <summary>The rope's length from its window to the hook.</summary>
        public float Length => (top - rest).magnitude;
    }

    /// <summary>B88.c: what a <see cref="CampFxKind.Village"/> effect of the bell rope does (count <see cref="ChurchBellScenes.FxBase"/> + this).</summary>
    public enum ChurchBellFx
    {
        None,
        /// <summary>The rope is off its hook (into the hands) / back on it.</summary>
        RopeOff, RopeOn,
        /// <summary>The bell rings (value: which pull, 1..4); the view swings the bell piece and puffs a bronze note over it.</summary>
        Ring,
    }

    public static class ChurchBellScenes
    {
        /// <summary>The fx count base, so these never read as a MarketFx (100), ChurchFx (200), HouseFx (300), MarketPartFx (400) or ShopFx (500).</summary>
        public const int FxBase = 600;
        static void Do(CampScene s, float t, ChurchBellFx what, Vector3 at, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, at, value, FxBase + (int)what, CampAnchor.Ground, member);
        public static ChurchBellFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= FxBase && f.count < FxBase + 100 ? (ChurchBellFx)(f.count - FxBase) : ChurchBellFx.None;
        static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;

        const float Low = 55f, High = 172f, Ready = 155f;

        // ------------------------------------------------------------------------------------------------------------------ the poses
        /// <summary>The rope taken off its hook (the hands reach down to it, x 70, the hit at 0.35 s) and lifted up over the head (x 155).</summary>
        public static void UnhookPose(ref DollPose p, float t, float len)
        {
            float reach = In(t, 0f, 0.3f), up = In(t, 0.4f, len - 0.4f);
            var a = Mathf.Lerp(Mathf.Lerp(20f, 70f, reach), Ready, up);
            p.armL = new Vector3(a, 0f, -4f); p.armR = new Vector3(a, 0f, 4f);
            p.lean += 10f * reach * (1f - up);
            p.hit = Hit(t, 0.35f);
        }

        /// <summary>The pulls: each <see cref="ChurchBellGeo.PullDown"/> down (arms 155/172 → 55, a knee bend: squash 0.94, lean 8) and
        /// <see cref="ChurchBellGeo.PullRise"/> up with the rope (arms → 172, heels up 0.008 at the top). The last rise lifts them off the ground
        /// (<see cref="ChurchBellGeo.Lift"/>) and lands them with a small squash; then the arms settle back to ready.</summary>
        public static void PullPose(ref DollPose p, float t, float len)
        {
            const float one = ChurchBellGeo.Pull, dn = ChurchBellGeo.PullDown, rise = ChurchBellGeo.PullRise;
            int i = Mathf.Min(ChurchBellGeo.Pulls - 1, (int)(t / one));
            float c = t - i * one;
            float a, bend, toe = 0f, lift = 0f;
            if (t >= one * ChurchBellGeo.Pulls)
            {   // after the last rise: hanging from the rope a moment, down onto the feet, the arms back to ready
                float u = t - one * ChurchBellGeo.Pulls;
                a = Mathf.Lerp(High, Ready, In(u, 0.1f, 0.3f));
                bend = 0.6f * Bump(u, 0f, 0.25f);
            }
            else if (c < dn)
            {
                float k = Smooth(c / dn);
                a = Mathf.Lerp(i == 0 ? Ready : High, Low, k); bend = k;
            }
            else
            {
                float k = Smooth((c - dn) / rise);
                a = Mathf.Lerp(Low, High, k); bend = 1f - k;
                toe = Smooth((c - dn - rise * 0.5f) / (rise * 0.5f));
                if (i == ChurchBellGeo.Pulls - 1) lift = Bump(c, dn + rise * 0.45f, rise * 0.55f + 0.1f);
            }
            p.armL = new Vector3(a, 0f, -3f); p.armR = new Vector3(a, 0f, 3f);
            p.squash -= 0.06f * bend; p.lean += 8f * bend - 4f * toe;
            p.offset.y += 0.008f * toe + ChurchBellGeo.Lift * lift;
        }

        /// <summary>The rope hooked back (the hands carry it down to the hook, x 155 → 70 by 0.35 s; then the arms down). No hit: the rope
        /// moves with the hands all the way (as B87's let-go).</summary>
        public static void HookPose(ref DollPose p, float t, float len)
        {
            float down = In(t, 0f, 0.35f), off = In(t, 0.45f, len - 0.45f);
            var a = Mathf.Lerp(Mathf.Lerp(Ready, 70f, down), 20f, off);
            p.armL = new Vector3(a, 0f, -4f); p.armR = new Vector3(a, 0f, 4f);
            p.lean += 10f * down * (1f - off);
        }

        /// <summary>A step back and a look up at the bell (lean −18 over 0.4 s, held, back), the hands dusted together once.</summary>
        public static void LookUpPose(ref DollPose p, float t, float len)
        {
            p.lean -= 18f * In(t, 0f, 0.4f) * (1f - In(t, len - 0.3f, 0.3f));
            float dust = Bump(t, len - 0.45f, 0.35f);
            p.armL = Lerp(p.armL, new Vector3(55f, 0f, 22f), dust); p.armR = Lerp(p.armR, new Vector3(55f, 0f, -22f), dust);
        }

        /// <summary>The kid by the door: the hands over the ears from the first ring (x 150, z ∓60, a look up), a scrunch at each ring
        /// (squash 0.93, 0.25 s), then the hands down and a hop as the bell settles.</summary>
        public static void KidEarsPose(ref DollPose p, float t, float len)
        {
            float on = In(t, 0f, 0.15f) * (1f - In(t, len - 0.9f, 0.2f));
            p.armL = Lerp(p.armL, new Vector3(150f, 0f, -60f), on); p.armR = Lerp(p.armR, new Vector3(150f, 0f, 60f), on);
            p.lean -= 10f * on;
            float c = Mathf.Repeat(t, ChurchBellGeo.Pull);
            if (t < ChurchBellGeo.Pull * ChurchBellGeo.Pulls) p.squash -= 0.07f * Bump(c, 0f, 0.25f) * on;
            float hop = Bump(t, len - 0.6f, 0.4f);
            p.offset.y += 0.03f * hop;
            p.armL = Lerp(p.armL, new Vector3(140f, 0f, -25f), hop); p.armR = Lerp(p.armR, new Vector3(140f, 0f, 25f), hop);
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("BellUnhook", UnhookPose), ("BellPull", PullPose), ("BellHook", HookPose), ("BellLookUp", LookUpPose), ("BellKidEars", KidEarsPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        // ------------------------------------------------------------------------------------------------------------------ the beat
        /// <summary>B88.c (a town church, the shrine-keeper's RingBell at dawn): walks to the door, unhooks the rope, pulls
        /// <see cref="ChurchBellGeo.Pulls"/> times (the bell swings out ±<see cref="ChurchBellGeo.Swing"/> deg and a bronze note puffs each
        /// ring; the rope rises and takes the arms up; the last rise lifts the keeper off the ground), hooks it back, looks up and goes to
        /// <paramref name="after"/>. A <paramref name="kid"/> (else <see cref="VillageScenes.Nobody"/>) walks along to the spot right of the door,
        /// covers the ears from the first ring, hops when it stops and follows the keeper (or goes to <paramref name="kidAfter"/>: back home). <see cref="CampScene.a"/>: the first ring;
        /// <see cref="CampScene.b"/>: the last.</summary>
        public static HouseUse BellRope(int keeper, Vector2 at, ChurchBellRope r, Vector2 after, int kid, Vector2 kidAt, float t0, Vector2? kidAfter = null)
        {
            var u = new HouseUse(new CampScene(CampUse.ChurchBellRope, t0, r.door) { holdFocus = true, p0 = r.stand, p1 = r.door });
            var s = u.scene;
            var w = new Who(u, keeper, at);
            var rest2 = new Vector2(r.rest.x, r.rest.z);
            var rope = u.Thing(HouseThingKind.Rope); rope.length = r.Length; rope.hangFrom = r.top; rope.halfWidth = 0.006f; // halfWidth: the sally's
            rope.Ground(0f, rest2, r.rest.y);
            var bell2 = new Vector2(r.bell.x, r.bell.z);
            var b = u.Thing(HouseThingKind.Bell); b.Ground(0f, bell2, r.bell.y); b.outward = r.outward; b.halfWidth = r.bellR; // halfWidth: the church bell's radius (CampLife draws PiecesChurch's bell, rolled across the opening)
            // to the left of the door, side-on to the wall, facing along it toward the rope
            w.Go(r.stand, r.pullFace);
            var take = w.Do(0.8f, UnhookPose, DollStyle.Stand, r.pullFace);
            rope.Held(take.from + 0.35f, w.m, HouseGrip.Hands, 0.15f);
            Do(s, take.from + 0.35f, ChurchBellFx.RopeOff, r.rest, w.m);
            const float one = ChurchBellGeo.Pull;
            var pull = w.Do(one * ChurchBellGeo.Pulls + 0.5f, PullPose, DollStyle.Stand, r.pullFace);
            s.a = pull.from + ChurchBellGeo.PullDown;
            for (int i = 0; i < ChurchBellGeo.Pulls; i++)
            {
                float ring = pull.from + i * one + ChurchBellGeo.PullDown;
                b.Ground(ring - 0.3f, bell2, r.bell.y, 0.3f, 0f, ChurchBellGeo.Swing);
                b.Ground(ring + 0.1f, bell2, r.bell.y, 0.5f, 0f, ChurchBellGeo.SwingBack);
                Do(s, ring, ChurchBellFx.Ring, r.bell, w.m, i + 1);
                s.Fx(ring, CampFxKind.Chime, r.bell + Vector3.up * 0.05f, 1f);
                s.b = ring;
            }
            float settle = pull.from + one * ChurchBellGeo.Pulls;
            b.Ground(settle, bell2, r.bell.y, 0.5f, 0f, 12f);
            b.Ground(settle + 0.5f, bell2, r.bell.y, 0.6f, 0f, 0f);
            var hook = w.Do(0.8f, HookPose, DollStyle.Stand, r.pullFace);
            rope.Ground(hook.from + 0.35f, rest2, r.rest.y, 0.25f);
            Do(s, hook.from + 0.35f, ChurchBellFx.RopeOn, r.rest, w.m);
            w.Move(r.stand + r.outward * 0.05f, 0.4f, null, r.door);
            w.Do(1.3f, LookUpPose, DollStyle.Stand, r.door);
            float leave = w.t;
            w.Go(after);
            if (kid != VillageScenes.Nobody)
            {
                var kw = new Who(u, kid, kidAt, true);
                kw.Go(r.kidSpot, r.kidSpot + (r.door - r.kidSpot) * 0.5f + r.outward * 0.02f);
                kw.Until(s.a - 0.1f);
                kw.Do(settle + 1.2f - kw.t, KidEarsPose, DollStyle.Stand, r.door);
                kw.Until(leave + 0.3f);
                kw.Go(kidAfter ?? after + r.right * 0.08f);
            }
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
