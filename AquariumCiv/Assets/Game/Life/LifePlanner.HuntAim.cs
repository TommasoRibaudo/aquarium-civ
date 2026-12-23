using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>#1078: the late choice of a hunt. The day's plan fixes when the hunt happens and whether it is a catch; which rabbit, and where
    /// it stands, is chosen from the rabbits as they are drawn: once when the stalk starts (the closest one, so he creeps at a rabbit that is
    /// there) and once at the wind-up (the closest in reach). Written into the plan, which the people, the spear and the rabbits all read.</summary>
    public sealed partial class LifePlanner
    {
        /// <summary>Off: the hunt keeps the rabbit and the spot it was planned with.</summary>
        public static bool LateAim = true;
        /// <summary>He creeps at a rabbit no further than this from where he crouches, and throws no further than this. [est]</summary>
        public const float StalkSight = 1.3f, ThrowReach = 0.8f;

        /// <summary>One rabbit as it is drawn now.</summary>
        public struct SeenRabbit { public int id; public float x, z; public bool hopping; }

        /// <summary>Chooses the rabbit for this stage of the plan (0: the stalk starts, 1: the wind-up) and rebuilds the beats after it; the times up
        /// to the throw stay. With no rabbit in reach at the wind-up he lowers the spear and walks home (<see cref="HuntPlan.gaveUp"/>).
        /// True when a rabbit was chosen.</summary>
        public bool AimHunt(HuntPlan plan, int stage, IReadOnlyList<SeenRabbit> seen)
        {
            if (!LateAim || plan == null || plan.resolved || plan.aimed > stage) return false;
            plan.aimed = stage + 1;
            float hx = stage == 0 ? plan.stalkX : plan.lungeX, hz = stage == 0 ? plan.stalkZ : plan.lungeZ, reach = stage == 0 ? StalkSight : ThrowReach;
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < seen.Count; i++)
            {
                var r = seen[i];
                if (OthersRabbit(plan, r.id)) continue;
                float d = Dist(hx, hz, r.x, r.z);
                if (d > reach) continue;
                // the closest; one behind a bush or tall grass, or in the middle of a hop, only when no other is about as near
                float score = d + (HidesDoll(r.x, r.z) ? 0.25f : 0f) + (r.hopping ? 0.12f : 0f);
                if (score < bestScore - 1e-4f || (Math.Abs(score - bestScore) <= 1e-4f && best >= 0 && r.id < seen[best].id)) { bestScore = score; best = i; }
            }
            if (best < 0)
            {
                if (stage == 0) return false; // none near yet: he creeps on where he meant to; the wind-up looks again
                plan.gaveUp = true; plan.catches = false;
                BuildSteps(plan);
                Follow(plan);
                return false;
            }
            var t = seen[best];
            plan.rabbitId = t.id; plan.targetX = t.x; plan.targetZ = t.z;
            if (stage == 0)
            {   // the throw point: on the line to it, a throw's length short, never backwards
                float dx = t.x - hx, dz = t.z - hz, len = Math.Max(1e-3f, Dist(hx, hz, t.x, t.z)), go = Math.Max(0.12f, Math.Min(0.6f, len - HuntTiming.ThrowRange));
                go = Math.Min(go, len * 0.6f);
                if (DebugPokeNext && len > HuntTiming.PokeCheat) go = len - HuntTiming.PokeCheat;
                plan.lungeX = hx + dx / len * go; plan.lungeZ = hz + dz / len * go;
            }
            else { plan.pokes = Dist(hx, hz, t.x, t.z) < HuntTiming.PokeRange; DebugPokeNext &= !plan.pokes; } // #1092
            BuildSteps(plan);
            Follow(plan);
            return true;
        }

        /// <summary>The rabbit belongs to another hunt that is under way.</summary>
        bool OthersRabbit(HuntPlan plan, int id)
        {
            if (!huntDays.TryGetValue(plan.day, out var list)) return false;
            foreach (var o in list)
                if (o != plan && o != plan.retry && o != plan.retryOf && !o.resolved && o.rabbitId == id && o.aimed > 0) return true;
            return false;
        }

        /// <summary>The second try starts where and when the first one now ends (planned again: its walk starts at the pulled spear).</summary>
        void Follow(HuntPlan plan)
        {
            var r = plan.retry;
            if (r == null || !huntDays.TryGetValue(plan.day, out var list)) return;
            var hunter = FindPerson(plan.hunter);
            if (plan.gaveUp || hunter == null || !plan.TryStep(plan.pokes ? HuntPhase.Bolt : HuntPhase.PullSpear, out var pull))
            {
                list.Remove(r); plan.retry = null;
                BuildSteps(plan);
                Reindex(list);
                return;
            }
            r.start = pull.end; r.outX = plan.standX; r.outZ = plan.standZ;
            if (r.rabbitId == plan.rabbitId)
            {   // the first throw took aim at the second's rabbit: another one, if there is
                double t0 = HuntClock.FieldSeconds(plan.day, r.start + 0.3f);
                int id = -1; float d = float.MaxValue;
                foreach (int k in huntField.Alive)
                {
                    if (k == plan.rabbitId) continue;
                    var p = huntField.Sample(k, t0);
                    float e = Dist(p.x, p.z, r.outX, r.outZ);
                    if (e < d) { d = e; id = k; }
                }
                if (id >= 0) r.rabbitId = id;
            }
            SolveAim(r, hunter, r.day, r.start, 59, 0f, r.outX, r.outZ);
            BuildSteps(r);
            Reindex(list);
        }
    }
}
