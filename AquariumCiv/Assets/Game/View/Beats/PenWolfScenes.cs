// #446 (docs/design/animation-specs.md B26): the wolves at the duck pen, as pure CampScene builders (the #692 kit). The night: two wolves
// (quad actors 2 and 3, drawn by View/CampLife.PenWolves.cs) trot once round the pen 0.2 u off the fence and go back into the dark; the
// ducks huddle (PenLife). The morning: villagers find the paw prints, one crouches to look, stands and points along them, the others look
// where the hand goes. A thorn fence: #442's thorn ring and weave laid round the pen, a torch stake by the gate. The dogs keep watch, seen
// once: the dog asleep at the gate wakes, trots out and barks (#447's GuardBark), the wolves stop, back off and go. Every point the wolves
// take comes from Sim/Eco/PenWolves.cs (the hard rules). The people's poses are named (PoseOf) for AnimBench
// (Tools/AnimBench/clips/446-*). Every number [est].
using System.Collections.Generic;
using AquariumCiv.Sim.Eco;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    public static class PenWolfScenes
    {
        /// <summary>The dog (quad actor 0) and the two wolves (2 and 3: not the visiting wolf, 1, which DrawVisitor draws).</summary>
        public const int Dog = 0, WolfA = 2, WolfB = 3;
        public const float Walk = PenScenes.Walk;
        /// <summary>B26 morning: how long the finder crouches over the prints, points along them, and the others look.</summary>
        public const float LookSeconds = 2.2f, PointSeconds = 3.2f, AfterSeconds = 2.2f;
        /// <summary>The finders stand this far outside the prints (box units).</summary>
        public const float StandOut = 0.07f;
        static Vector2 V((float x, float z) p) => new Vector2(p.x, p.z);

        // ================================================================== the people's poses (AnimBench: PoseOf)
        /// <summary>B26 morning: crouched over the prints, the head down, a hand out over them (arm x 40), a small tilt of the head.</summary>
        public static void TrackLook(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float u = In(t, 0.2f, 0.3f);
            p.armR = Lerp(p.armR, new Vector3(45f, 0f, 10f), u);
            p.lean += 8f * u; p.roll += 6f * Mathf.Sin(t * 1.4f) * u;
        }

        /// <summary>B26 morning: standing, pointing along the prints round the pen: the arm out (x 90) and the body turning slowly with it
        /// (yaw −35 → +35 over the point), two small jabs of the hand at the end ("all the way round").</summary>
        public static void TrackPoint(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f));
            float sweep = Mathf.Lerp(-35f, 35f, Smooth(t / Mathf.Max(0.5f, len - 0.6f)));
            float jab = Bump(t, len - 0.9f, 0.25f) + Bump(t, len - 0.55f, 0.25f);
            p.armR = Lerp(p.armR, new Vector3(90f + 6f * jab, 0f, 4f), u);
            p.yaw += sweep * u; p.lean += 4f * jab;
        }

        /// <summary>B26 morning: an onlooker follows the hand: the head and body turning with the point, then a slow head shake ("wolves").</summary>
        public static void TrackFollow(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.yaw += Mathf.Lerp(-30f, 30f, Smooth(t / Mathf.Max(0.5f, len * 0.7f))) * u;
            float shake = t > len * 0.7f ? Mathf.Sin((t - len * 0.7f) * 2.2f * Mathf.PI * 2f) * (1f - In(t, len - 0.2f, 0.2f)) : 0f;
            p.yaw += 12f * shake; p.lean += 6f * u;
        }

        public static CampPoseFn PoseOf(string name) => name switch
        {
            "PenTrackLook" => TrackLook,
            "PenTrackPoint" => TrackPoint,
            "PenTrackFollow" => TrackFollow,
            _ => null,
        };

        // ================================================================== B26 the night
        /// <summary>The two wolves' ways round the pen as quad parts (actors 2 and 3), straight from <paramref name="n"/>'s timed points; no people.
        /// A part's position is where the wolf is at its end (the drawer interpolates from the part before).</summary>
        public static CampScene Night(in PenWolves.Night n, float t0)
        {
            var s = new CampScene(CampUse.PenNight, t0, new Vector2(n.cx, n.cz)) { holdFocus = true, p0 = new Vector2(n.cx, n.cz) };
            if (!n.ok) return s;
            for (int w = 0; w < 2; w++)
            {
                int actor = w == 0 ? WolfA : WolfB;
                float lag = w * PenWolves.Lag;
                var first = n.way[0];
                s.Quad(actor, lag, lag + 0.01f, new Vector2(first.x, first.z), new Vector2(n.way[1].x, n.way[1].z), QuadAct.Stand, PenWolves.TrotIn);
                for (int i = 1; i < n.way.Count; i++)
                {
                    var a = n.way[i - 1]; var b = n.way[i];
                    float len = Mathf.Max(0.01f, b.t - a.t);
                    var face = new Vector2(b.x, b.z) + (new Vector2(b.x, b.z) - new Vector2(a.x, a.z)).normalized;
                    s.Quad(actor, lag + a.t + 0.01f, lag + b.t + 0.01f, new Vector2(b.x, b.z), face, QuadAct.Stand, Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) / len);
                }
            }
            s.a = n.tRound; s.b = n.tRoundEnd;
            return s;
        }

        // ================================================================== B26 the morning
        /// <summary>
        /// B26 morning: the finders (<paramref name="who"/>, 1-3) walk to the prints at <paramref name="spot"/> (outside the pen, on their side);
        /// the first crouches over them (<see cref="LookSeconds"/>), stands and points along them round the pen (<see cref="CampScene.a"/>:
        /// the point); the others stand by and follow the hand, one shakes the head. They look at the pen a moment and go.
        /// </summary>
        public static CampScene Tracks(IList<int> who, IList<Vector2> at, Vector2 centre, Vector2 spot, float t0)
        {
            var s = new CampScene(CampUse.PenTracks, t0, Vector2.Lerp(centre, spot, 0.5f)) { holdFocus = true, p0 = centre, p1 = spot };
            var ms = new List<int>(); foreach (int k in who) ms.Add(s.Add(k));
            var outDir = Unit(spot - centre, Vector2.down);
            var across = new Vector2(-outDir.y, outDir.x);
            var stand = new Vector2[ms.Count];
            float walk = 0f;
            for (int i = 0; i < ms.Count; i++)
            {
                stand[i] = spot + outDir * (i == 0 ? StandOut : StandOut + 0.08f) + across * (i == 0 ? 0f : (i == 1 ? 0.12f : -0.12f));
                walk = Mathf.Max(walk, WalkTime(at[i], stand[i], Walk));
            }
            for (int i = 0; i < ms.Count; i++) s.Part(ms[i], 0f, walk, stand[i], spot, DollStyle.Stand, null, PropKind.None, Walk);
            float look = walk, point = look + LookSeconds, after = point + PointSeconds, end = after + AfterSeconds;
            s.a = point;
            // the finder: crouches over the prints, then stands and points along them
            s.Part(ms[0], look, point, stand[0], spot, DollStyle.Stand, TrackLook);
            s.Part(ms[0], point, after, stand[0], spot + across * 0.3f, DollStyle.Stand, TrackPoint);
            s.Part(ms[0], after, end, stand[0], centre, DollStyle.Stand, NodPose);
            for (int i = 1; i < ms.Count; i++)
            {
                s.Part(ms[i], look, point, stand[i], spot, DollStyle.Stand, LookRound(10f, 1.2f, 8f));
                s.Part(ms[i], point, after, stand[i], spot + across * 0.3f, DollStyle.Stand, TrackFollow);
                s.Part(ms[i], after, end, stand[i], centre, DollStyle.Stand, i == 1 ? (CampPoseFn)HeadShakePose : null);
            }
            return s;
        }

        // ================================================================== B26 a thorn fence
        /// <summary>B26, a thorn fence: #442's thorn ring (B22.b, B18.a's weave) laid round the pen instead of the rack: the bundles in turn
        /// (<see cref="CampScene.a"/> the first, <see cref="CampScene.b"/> the step), the weave, the torch stake by the gate (<see cref="CampScene.c"/>).</summary>
        public static CampScene Thorns(IList<int> who, IList<Vector2> at, Vector2 centre, IList<Vector2> ring, Vector2 stake, Vector2 fire, float t0)
        {
            var s = WolfScenes.ThornRing(who, at, centre, ring, stake, fire, t0);
            s.use = CampUse.PenThorns;
            s.focus = centre;
            return s;
        }

        // ================================================================== B26 the dogs keep watch
        /// <summary>
        /// B26, the dogs keep watch, seen once: the dog asleep at its bed by the gate; the wolves (actors 2 and 3) come out of the dark toward the
        /// pen and stop; the dog wakes (<see cref="QuadAct.Alert"/>), trots out (round the pen when it is between) and barks three times with a
        /// hop each (<see cref="CampScene.a"/>, #447's GuardBark); the wolves look, back off and trot away into the dark; the dog watches them
        /// go, walks back and curls up again.
        /// </summary>
        public static CampScene Guard(int dog, in PenWolves.GuardPlan p, Vector2 centre, float t0)
        {
            var s = new CampScene(CampUse.PenGuard, t0, Vector2.Lerp(centre, new Vector2(p.stopX, p.stopZ), 0.5f)) { holdFocus = true, dog = dog, p0 = centre };
            var bed = new Vector2(p.bedX, p.bedZ); var round = new Vector2(p.roundX, p.roundZ); var bark = new Vector2(p.barkX, p.barkZ);
            var start = new Vector2(p.startX, p.startZ); var stop = new Vector2(p.stopX, p.stopZ); var back = new Vector2(p.backX, p.backZ); var away = new Vector2(p.awayX, p.awayZ);
            var dir = new Vector2(p.dirX, p.dirZ); var side = new Vector2(-dir.y, dir.x) * PenWolves.GuardSide;
            float tIn = Vector2.Distance(start, stop) / DogGeo.WolfTrot + 0.1f;
            // the dog asleep, then up
            float wake = tIn * 0.55f;
            s.Quad(Dog, 0f, wake, bed, bed + Rot(centre - bed, 90f), QuadAct.Sleep);
            s.Quad(Dog, wake, wake + 0.6f, bed, stop, QuadAct.Alert);
            float t = wake + 0.6f;
            bool goesRound = (round - bed).sqrMagnitude > 1e-4f;
            var from = bed;
            if (goesRound)
            {
                float tr = Vector2.Distance(bed, round) / DogGeo.DogTrot + 0.1f;
                s.Quad(Dog, t, t + tr, round, stop, QuadAct.Alert, DogGeo.DogTrot);
                t += tr; from = round;
            }
            float tb = Vector2.Distance(from, bark) / DogGeo.DogTrot + 0.1f;
            s.Quad(Dog, t, t + tb, bark, stop, QuadAct.Alert, DogGeo.DogTrot);
            t = Mathf.Max(t + tb, tIn + 0.2f);
            s.a = t;
            s.Quad(Dog, t, t + 3f * DogGeo.BarkEvery, bark, stop, QuadAct.Bark);
            for (int k = 0; k < 3; k++) s.Sound(t + 0.05f + k * DogGeo.BarkEvery, WildSound.GuardBark, bark + dir * DogGeo.BarkHop * k); // #447 (B25.b)
            // the wolves: in, stand, look at the bark, back off, away
            for (int w = 0; w < 2; w++)
            {
                int actor = w == 0 ? WolfA : WolfB; var o = w == 0 ? Vector2.zero : side; float lag = w * 0.35f;
                s.Quad(actor, lag, lag + 0.01f, start + o, stop + o, QuadAct.Stand, DogGeo.WolfTrot);
                s.Quad(actor, lag + 0.01f, tIn + lag, stop + o, centre, QuadAct.Stand, DogGeo.WolfTrot);
                s.Quad(actor, tIn + lag, t + 0.3f, stop + o, centre, QuadAct.Stand);
                s.Quad(actor, t + 0.3f, t + 1.1f, stop + o, bark, QuadAct.Alert);
                float tBack = Vector2.Distance(stop, back) / 0.12f + 0.1f;
                s.Quad(actor, t + 1.1f, t + 1.1f + tBack, back + o, bark, QuadAct.Alert, 0.12f);
                float tAway = Vector2.Distance(back, away) / (DogGeo.WolfTrot * 1.3f) + 0.1f;
                s.Quad(actor, t + 1.1f + tBack, t + 1.1f + tBack + tAway + lag, away + o, away + o + dir, QuadAct.Stand, DogGeo.WolfTrot * 1.3f);
            }
            float gone = t + 1.1f + Vector2.Distance(stop, back) / 0.12f + 0.1f + Vector2.Distance(back, away) / (DogGeo.WolfTrot * 1.3f) + 0.1f + 0.35f;
            // the dog watches them go, walks back to its bed and curls up
            s.Quad(Dog, t + 3f * DogGeo.BarkEvery, gone, bark + dir * DogGeo.BarkHop * 3f * 0.5f, away, QuadAct.Alert);
            float home = gone;
            if (goesRound)
            {
                float tr = Vector2.Distance(bark, round) / DogGeo.DogWalk + 0.1f;
                s.Quad(Dog, home, home + tr, round, bed, QuadAct.Stand, DogGeo.DogWalk);
                home += tr;
            }
            float tw = Vector2.Distance(goesRound ? round : bark, bed) / DogGeo.DogWalk + 0.1f;
            s.Quad(Dog, home, home + tw, bed, centre, QuadAct.Stand, DogGeo.DogWalk);
            s.Quad(Dog, home + tw, home + tw + 0.8f, bed, bed + Rot(centre - bed, 90f), QuadAct.Lie);
            s.Quad(Dog, home + tw + 0.8f, home + tw + 4f, bed, bed + Rot(centre - bed, 90f), QuadAct.Sleep);
            s.b = gone;
            return s;
        }
    }
}
