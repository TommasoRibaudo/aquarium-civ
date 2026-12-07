// #930 (animation-specs B89, signed off 2026-12-07): people use the mills (#924). The beats are MillScenes (View/Beats/MillScenes.cs: the
// game's own builders, the AnimBench clips Tools/AnimBench/clips/b89-*); the mill's own part (the body's turn, the sails held and crept, the
// cloths) is the scene's MillPlan, which WindView plays. Natural starts:
// - the cloths: set when the miller's dawn slot (OpenSails, 5.7-6.3 h) finds them furled; furled by him at dusk (CloseFrom-CloseTo, before the
//   first bedtimes), else WindView sets and furls them by the hour (MillGeo.SetBy / FurlBy) with no one seen doing it;
// - into the wind (B89.a): by day, when the wind (WindDrift.SwingAt) is 35+ degrees off the mill's facing, sometimes: the post mill's miller
//   walks the tail pole round (kids help, 1 turn in 2 when two are near), the town's smock miller cranks the cap round from the stage;
// - kids on the ladder (B89.c): the village's post mill, by day, the sails turning, sometimes (and the ladder on the camera's side); one in four
//   with a climb to the 3rd rung.
// Cheats: "Wind: swing 40°", "Miller: turn the mill", "Sails: set/furl", "Kids on the ladder" (SliceDebugPanel's "Mill uses (B89)" row).
// View-only: no save data (WindView keeps the turn and the cloths for the session).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsMillUse(CampUse u) => u is CampUse.MillTurn or CampUse.MillCloths or CampUse.MillLadder;
        /// <summary>[est] a turn's helpers: kids within this of the mill when it starts, and the share of turns they join; the ladder's climb share.</summary>
        public const float MillKidsNear = 1.2f, MillKidsShare = 0.5f, LadderClimbShare = 0.25f;
        long millSetDay = long.MinValue, millFurlDay = long.MinValue;

        /// <summary>The mill people use: the village's (or the town's) windmill nearest the middle.</summary>
        bool MillHere(out PieceData mill)
        {
            mill = null;
            var mills = PiecesOf(PieceKind.Windmill, VillageMiddle());
            if (mills.Count == 0) return false;
            mill = mills[0];
            return true;
        }

        /// <summary>The miller (the role's holder) when drawn and free (<paramref name="force"/>: drawn); else a grown-up near the mill when
        /// <paramref name="force"/>.</summary>
        int Miller(IReadOnlyList<PersonActivity> acts, Vector2 near, bool force, out ActivityKind doing)
        {
            doing = ActivityKind.Walk;
            var n = sim.HolderOf(RoleType.Miller);
            if (n != null && n.alive && At(n.id).HasValue)
                foreach (var a in acts)
                {
                    if (a.who.Key != n.id) continue;
                    doing = a.kind;
                    if (force || (!byKey.ContainsKey(n.id) && !HeldElsewhere(a) && a.kind is not (ActivityKind.Sleep or ActivityKind.Eat))) return n.id;
                }
            if (!force) return Nobody;
            var one = VPick(acts, near, a => IsGrown(a), 1, true);
            return one.Count > 0 ? one[0] : Nobody;
        }

        // ================================================================== natural starts
        /// <summary>The cloths at dawn and dusk (from StepVillage, before its hour gate: the dawn slot is before 6.5 h).</summary>
        void StepMill(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (OnlyCheats || WindView.Instance == null || ThingBusy(ThingMill) || !MillHere(out var mill)) return;
            if (!WindView.Instance.MillNow(mill.seed, out _, out _, out bool set, out bool playing) || playing) return;
            float h = Hour;
            if (!set && millSetDay != now.day && h >= 5.7f && h < MillGeo.SetBy)
            {
                int m = Miller(acts, mill.Pos, false, out var doing);
                if (m != Nobody && doing == ActivityKind.OpenSails) { millSetDay = now.day; Tried(CampUse.MillCloths, StartCloths(m, mill, true, time)); }
            }
            else if (set && millFurlDay != now.day && h >= MillGeo.CloseFrom && h < MillGeo.CloseTo)
            {
                int m = Miller(acts, mill.Pos, false, out _);
                if (m != Nobody) { millFurlDay = now.day; Tried(CampUse.MillCloths, StartCloths(m, mill, false, time)); }
            }
        }

        string StartCloths(int miller, PieceData mill, bool set, float time)
        {
            var wv = WindView.Instance;
            if (wv == null || !wv.MillNow(mill.seed, out float turn, out _, out _, out _)) return "no wind view";
            var s = MillScenes.Cloths(miller, At(miller).Value, mill.Pos, mill.yaw, mill.yaw + turn, mill.era == Era.Town, set, time, out var plan);
            return Begin(s, plan, mill);
        }

        /// <summary>Adds the scene and hands the mill its part (WindView) if it started.</summary>
        string Begin(CampScene s, MillPlan plan, PieceData mill)
        {
            Add(Thing(s, ThingMill));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            if (plan != null) WindView.Instance?.Play(mill.seed, plan, s.t0);
            return null;
        }

        /// <summary>B89.a: into the wind, when it is <see cref="MillGeo.SwingAt"/>+ degrees off (<paramref name="force"/>: any wind, a turn of at
        /// least <see cref="MillGeo.TurnMin"/>).</summary>
        string TryMillTurn(IReadOnlyList<PersonActivity> acts, float time, bool force)
        {
            if (!MillHere(out var mill)) return "no windmill in the box";
            var wv = WindView.Instance;
            if (wv == null || !wv.MillNow(mill.seed, out float turn, out float off, out _, out bool playing)) return "no wind view";
            if (playing) return "the mill is busy";
            if (!force && Mathf.Abs(off) < MillGeo.SwingAt) return "the wind is on the sails";
            float by = MillGeo.TurnFor(off == 0f ? MillGeo.TurnMin : off);
            int m = Miller(acts, mill.Pos, force, out _);
            if (m == Nobody) return "no miller free";
            MillPlan plan; CampScene s;
            if (mill.era == Era.Town) s = MillScenes.CapRound(m, At(m).Value, mill.Pos, mill.yaw, turn, by, time, out plan);
            else
            {
                var kids = new List<int>();
                if (force || BeatHash.U01((int)(now.day & 0x7fffffff), mill.seed, 9301) < MillKidsShare)
                    foreach (int k in VKids(acts, mill.Pos, 2, force, new[] { m }))
                        if (force || (At(k).Value - mill.Pos).magnitude < MillKidsNear) kids.Add(k);
                bool slip = kids.Count > 0 && BeatHash.U01((int)(now.day & 0x7fffffff), mill.seed, 9302) < 0.5f;
                s = MillScenes.IntoTheWind(m, At(m).Value, kids, AtAll(kids), mill.Pos, mill.yaw + turn, turn, by, slip, time, out plan);
            }
            doneToday.Add(CampUse.MillTurn);
            return Begin(s, plan, mill);
        }

        /// <summary>B89.c: kids on the post mill's ladder (a climb one time in four; the cheat's second press).</summary>
        string TryMillLadder(IReadOnlyList<PersonActivity> acts, float time, bool force, bool? climb = null)
        {
            if (!MillHere(out var mill)) return "no windmill in the box";
            if (mill.era == Era.Town) return "the ladder is the village's post mill's ('Mill: post mill' or a village box)";
            var wv = WindView.Instance;
            if (wv == null || !wv.MillNow(mill.seed, out float turn, out _, out _, out bool playing)) return "no wind view";
            if (playing) return "the mill is busy";
            var back = MillGeo.Rot(new Vector2(0f, 1f), mill.yaw + turn);
            if (!force && Vector2.Dot(back, ToCam(mill.Pos)) < 0f) return "the ladder is on the far side";
            var kids = VKids(acts, mill.Pos, 2, force);
            if (kids.Count == 0) return "no kid free ('Two kids join the camp' first)";
            bool up = climb ?? BeatHash.U01((int)(now.day & 0x7fffffff), mill.seed, 9303) < LadderClimbShare;
            float sit = BeatHash.Range(8f, 12f, (int)(now.day & 0x7fffffff), kids[0], 9304);
            var s = MillScenes.Ladder(kids, AtAll(kids), mill.Pos, mill.yaw + turn, wv.SailPace(mill.seed), sit, up, time);
            doneToday.Add(CampUse.MillLadder);
            return Begin(s, null, mill);
        }

        string ForceMill(CampUse use)
        {
            if (!MillHere(out var mill)) return "no windmill in the box ('Jump: a village box' first)";
            if (WindView.Instance == null) return "no wind view";
            var acts = pv.Activities; float time = clock;
            bool again = false;
            foreach (var s in new List<CampScene>(scenes))
                if (s.thing == ThingMill) { if (s.use == CampUse.MillLadder && use == CampUse.MillLadder) again = true; foreach (int k in s.keys) byKey.Remove(k); scenes.Remove(s); }
            Index();
            switch (use)
            {
                case CampUse.MillTurn: return TryMillTurn(acts, time, true);
                case CampUse.MillCloths:
                {
                    WindView.Instance.MillNow(mill.seed, out _, out _, out bool set, out _);
                    int m = Miller(acts, mill.Pos, true, out _);
                    if (m == Nobody) return "no miller or grown-up to do it";
                    return StartCloths(m, mill, !set, time) ?? (set ? "furling" : "setting") + " the cloths";
                }
                case CampUse.MillLadder: return TryMillLadder(acts, time, true, again);
            }
            return "not a mill use: " + use;
        }

        /// <summary>The cheat's swing: the wind turns round to 40 degrees off the mill's facing (the other side each press).</summary>
        string SwingWind()
        {
            var wv = WindView.Instance;
            if (wv == null) return "no wind view";
            if (!MillHere(out var mill) || !wv.MillNow(mill.seed, out _, out float off, out _, out _)) { WindView.DebugSwing += 40f; return "wind swung: " + WindView.Status(); }
            float want = off > 0f ? -40f : 40f;
            WindView.DebugSwing += want - off;
            return $"wind swung {want - off:0} deg, now {want:0} deg off the mill: " + WindView.Status();
        }

        public string MillCheat(int what) => what switch
        {
            0 => SwingWind(),
            1 => MillTurnCheat(),
            _ => "?",
        };

        string MillTurnCheat()
        {
            if (MillHere(out var mill) && WindView.Instance != null && WindView.Instance.MillNow(mill.seed, out _, out float off, out _, out _) && Mathf.Abs(off) < MillGeo.TurnMin)
                SwingWind();
            return Force(CampUse.MillTurn);
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#930 "Wind: swing 40°": the wind swings 40 degrees off the mill's facing (WindView.DebugSwing).</summary>
        public static string WindSwing() => Camp == null ? "no PeopleView" : Camp.MillCheat(0);
        /// <summary>#930 "Miller: turn the mill": the miller turns it into the wind now (the wind swung first if it is on the sails).</summary>
        public static string MillTurn() => Camp == null ? "no PeopleView" : Camp.MillCheat(1);
        /// <summary>#930 "Sails: set/furl": the miller sets the cloths if they are furled, else furls them.</summary>
        public static string MillCloths() => Do(CampUse.MillCloths);
        /// <summary>#930 "Kids on the ladder": kids sit on the post mill's bottom rung; a second press while they sit: one climbs to the 3rd.</summary>
        public static string MillLadder() => Do(CampUse.MillLadder);
    }
}
