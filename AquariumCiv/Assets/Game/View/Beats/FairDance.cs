// #979 (docs/design/animation-specs.md B92): the village fair dance. Pure (Mathf, Vector2), so Tools/AnimBench compiles it.
using System.Collections.Generic;
using UnityEngine;
using AquariumCiv.Life;

namespace AquariumCiv.View
{
    /// <summary>
    /// B92: from the village on, the dance is a small fair instead of B2.e's one big ring: the dancers split into couples and small
    /// rings (alternating couple, ring of 4, couple...; a leftover 3 is a ring of 3, a leftover 1 a watcher), the groups spread on a
    /// sunflower spiral <see cref="GroupGap"/> apart, all on one tune (one <see cref="BeatSeconds"/> beat). After
    /// <see cref="DanceSeconds"/> everyone stops and claps together (the end beat), then dances again.
    /// Small ring: B2.e's ring, smaller, turning 40°/s, each ring stepping in with arms up on its own bar.
    /// Couple: right hands joined, turning round each other; every 8 beats a step apart and back, every 16 a twirl under the arm.
    /// Watcher: at the edge, facing the middle, clapping on every other beat.
    /// </summary>
    public sealed class FairDanceGame : KidGame
    {
        public const float BeatSeconds = 0.5f, DanceSeconds = 12f, CheerSeconds = 1.5f, StepIn = 0.4f;
        public const float GroupGap = 0.6f, RingDegPerSecond = 40f;
        public const float CoupleOrbit = 0.08f, CoupleApart = 0.13f, CoupleDegPerSecond = 90f;
        /// <summary>Beats into the 16-beat phrase: the couple steps apart (and again 8 later), the twirl.</summary>
        public const int ApartBeat = 4, TwirlBeat = 8;

        enum Kind { Ring, Couple, Watcher }

        sealed class Group
        {
            public Kind kind;
            public int index;          // the group's number (its spot on the spiral, its bar)
            public Vector2 at;
            public readonly List<int> members = new List<int>();
            public RingGroup ring;
            public float radius, angle0;
        }

        readonly List<Group> groups = new List<Group>();
        readonly Group[] groupOf;
        readonly int[] slotOf;

        public FairDanceGame(int seed, float t0, IReadOnlyList<int> members, Vector2 centre) : base(PlayGame.FairDance, seed, t0, members, centre)
        {
            for (int i = 0; i < Count; i++) scales[i] = 1f;
            groupOf = new Group[Count]; slotOf = new int[Count];
            int next = 0, g = 0;
            var watchers = new List<int>();
            while (next < Count)
            {
                int left = Count - next;
                bool coupleTurn = (g & 1) == 0;
                int take; Kind kind;
                if (left == 1) { watchers.Add(next++); continue; }
                if (left == 2 || coupleTurn && left != 3) { take = 2; kind = Kind.Couple; }
                else { take = left == 3 ? 3 : 4; kind = Kind.Ring; }
                var grp = new Group { kind = kind, index = g };
                for (int k = 0; k < take; k++) grp.members.Add(next++);
                groups.Add(grp);
                g++;
            }
            // The sunflower spiral: group 0 in the middle, the rest round it, GroupGap apart.
            const float Golden = 2.39996323f;
            float spin = BeatHash.U01(seed, 1, 979) * Mathf.PI * 2f;
            for (int k = 0; k < groups.Count; k++)
            {
                float r = k == 0 ? 0f : GroupGap * Mathf.Sqrt(k);
                float a = spin + k * Golden;
                groups[k].at = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            float outer = 0f;
            foreach (var grp in groups) outer = Mathf.Max(outer, (grp.at - centre).magnitude + 0.25f);
            foreach (var grp in groups)
            {
                var keysOf = new List<int>();
                foreach (int m in grp.members) keysOf.Add(keys[m]);
                if (grp.kind == Kind.Ring)
                {
                    grp.radius = 0.17f + 0.02f * (grp.members.Count - 3);
                    grp.ring = new RingGroup(seed + 31 * grp.index, t0, keysOf, grp.at, grp.radius, RingDegPerSecond, BeatSeconds, 4, -1, GroupRole.Dancer, GroupRole.Centre, true);
                }
                grp.angle0 = BeatHash.U01(seed, 7 + grp.index, 979) * Mathf.PI * 2f;
                for (int k = 0; k < grp.members.Count; k++) { groupOf[grp.members[k]] = grp; slotOf[grp.members[k]] = k; }
            }
            // The watchers on the outside, facing the middle.
            for (int k = 0; k < watchers.Count; k++)
            {
                float a = spin + Mathf.PI + k * 0.6f;
                var w = new Group { kind = Kind.Watcher, index = groups.Count + k, at = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (outer + 0.1f) };
                w.members.Add(watchers[k]);
                groupOf[watchers[k]] = w; slotOf[watchers[k]] = 0;
            }
        }

        public float CycleSeconds => DanceSeconds + CheerSeconds;

        /// <summary>How far the fair spreads from its middle for <paramref name="dancers"/> (the groups' spiral plus a ring and a step), for
        /// the open ground it needs.</summary>
        public static float Extent(int dancers)
        {
            int groups = Mathf.Max(1, (dancers + 2) / 3);
            return GroupGap * Mathf.Sqrt(Mathf.Max(0, groups - 1)) + 0.3f;
        }

        void Where(float t, out float danceTime, out float cheer)
        {
            float s = Mathf.Max(0f, t - t0);
            int k = Mathf.FloorToInt(s / CycleSeconds);
            float w = s - k * CycleSeconds;
            danceTime = k * DanceSeconds + Mathf.Min(w, DanceSeconds);
            cheer = w >= DanceSeconds ? w - DanceSeconds : -1f;
        }

        /// <summary>A ring's step in (1 on the ring, 1 − <see cref="StepIn"/> stepped in): ring g steps in on beats 6–7 of its 8, shifted 4 beats a ring.</summary>
        static float RingInOut(float danceTime, int g, out bool up)
        {
            float b = Mathf.Repeat(danceTime + g * 4f * BeatSeconds, 8f * BeatSeconds);
            up = b >= 6f * BeatSeconds;
            return up ? 1f - StepIn * Mathf.Sin(Mathf.PI * (b - 6f * BeatSeconds) / (2f * BeatSeconds)) : 1f;
        }

        /// <summary>The couple's orbit radius (the step apart on beats 4–5 of every 8) and how far into the twirl it is (−1: none).</summary>
        static float CoupleOrbitAt(float danceTime, out float twirl)
        {
            float phrase = Mathf.Repeat(danceTime, 16f * BeatSeconds);
            twirl = phrase >= TwirlBeat * BeatSeconds && phrase < (TwirlBeat + 2) * BeatSeconds ? (phrase - TwirlBeat * BeatSeconds) / (2f * BeatSeconds) : -1f;
            float b = Mathf.Repeat(danceTime, 8f * BeatSeconds);
            float apart = b >= ApartBeat * BeatSeconds && b < (ApartBeat + 2) * BeatSeconds ? Mathf.Sin(Mathf.PI * (b - ApartBeat * BeatSeconds) / (2f * BeatSeconds)) : 0f;
            return Mathf.Lerp(CoupleOrbit, CoupleApart, apart);
        }

        /// <summary>The orbit's turned time: it stands still during the twirls.</summary>
        static float CoupleTurnTime(float danceTime)
        {
            float phrase = 16f * BeatSeconds, start = TwirlBeat * BeatSeconds, len = 2f * BeatSeconds;
            int k = Mathf.FloorToInt(danceTime / phrase);
            float w = danceTime - k * phrase;
            return danceTime - k * len - Mathf.Clamp(w - start, 0f, len);
        }

        public override PlayCue Cue(int i, float t)
        {
            Where(t, out float dt, out float cheer);
            var grp = groupOf[i];
            var cue = new PlayCue { role = GroupRole.Dancer, hitOn = NoHit, since = dt, round = Mathf.FloorToInt(dt / BeatSeconds) };
            bool cheering = cheer >= 0f;
            cue.endBeat = cheering;
            cue.under = cheering ? DollStyle.Cheer : DollStyle.Stand;
            switch (grp.kind)
            {
                case Kind.Ring:
                {
                    var r = grp.ring.Cue(slotOf[i], t0 + dt);
                    float k = RingInOut(dt, grp.index, out _);
                    cue.pos = grp.at + (r.target - grp.at) * k;
                    cue.face = grp.at;
                    cue.inStep = true;
                    cue.style = cheering ? DollStyle.Cheer : DollStyle.RingDance;
                    cue.speed = cheering ? 0f : grp.radius * RingDegPerSecond * Mathf.Deg2Rad;
                    break;
                }
                case Kind.Couple:
                {
                    bool lead = slotOf[i] == 0;
                    float ft = dt + grp.index * 4f * BeatSeconds; // each couple's figures on its own bar
                    float orbit = CoupleOrbitAt(ft, out float twirl);
                    float a = grp.angle0 + CoupleTurnTime(ft) * CoupleDegPerSecond * Mathf.Deg2Rad + (lead ? 0f : Mathf.PI);
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    cue.pos = grp.at + dir * orbit;
                    cue.face = grp.at - dir * orbit; // each other
                    if (!lead && twirl >= 0f && !cheering)
                    {
                        float spin = Mathf.PI * 2f * Easing.Apply(Ease.Smooth, twirl);
                        float fa = Mathf.Atan2(-dir.y, -dir.x) + spin;
                        cue.face = cue.pos + new Vector2(Mathf.Cos(fa), Mathf.Sin(fa)) * 0.2f;
                    }
                    cue.role = lead ? GroupRole.Lead : GroupRole.Side;
                    cue.style = cheering ? DollStyle.Cheer : DollStyle.RingDance;
                    cue.speed = cheering || twirl >= 0f ? 0f : orbit * CoupleDegPerSecond * Mathf.Deg2Rad;
                    break;
                }
                default:
                    cue.role = GroupRole.Cheerer;
                    cue.pos = grp.at; cue.face = centre;
                    cue.style = cheering ? DollStyle.Cheer : DollStyle.Stand;
                    break;
            }
            return cue;
        }

        public override void Pose(int i, float t, in PlayCue c, ref DollPose p)
        {
            if (c.endBeat) return; // the cheer is the loop's own
            var grp = groupOf[i];
            float hop = Mathf.Abs(Mathf.Sin(c.since * Mathf.PI / BeatSeconds));
            switch (grp.kind)
            {
                case Kind.Ring:
                    RingInOut(c.since, grp.index, out bool up);
                    KidPlayPoses.Ring(ref p, c.since, up);
                    return;
                case Kind.Couple:
                {
                    bool lead = slotOf[i] == 0;
                    float ft = c.since + grp.index * 4f * BeatSeconds;
                    float apart = Mathf.InverseLerp(CoupleOrbit, CoupleApart, CoupleOrbitAt(ft, out float twirl));
                    // right hands joined across the middle (B2.e's centre couple); stepped apart, the arm reaches further and the free arm opens
                    p.armR = new Vector3(Mathf.Lerp(70f, 82f, apart), 0f, -8f);
                    p.armL = new Vector3(0f, 0f, Mathf.Lerp(-60f, -95f, apart));
                    if (twirl >= 0f)
                    {
                        float lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(twirl));
                        p.armR = new Vector3(Mathf.Lerp(70f, 160f, lift), 0f, -8f); // the joined hand held high
                        if (!lead) p.armL = new Vector3(0f, 0f, -40f);
                        hop = 0f;
                    }
                    p.offset = new Vector3(0f, 0.015f * hop, 0f);
                    p.squash = 1f + 0.04f * (hop - 0.5f);
                    p.lean = 4f - 6f * apart; p.roll = 0f;
                    return;
                }
                default:
                {
                    // a clap on every other beat: hands forward, apart, together
                    float clap = Mathf.Abs(Mathf.Sin(c.since * Mathf.PI / (2f * BeatSeconds)));
                    p.armL = new Vector3(65f, 0f, Mathf.Lerp(-6f, -28f, clap));
                    p.armR = new Vector3(65f, 0f, Mathf.Lerp(6f, 28f, clap));
                    p.offset = new Vector3(0f, 0.006f * (1f - clap), 0f);
                    return;
                }
            }
        }
    }
}
