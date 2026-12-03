using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #442 / #443 (animation-specs B22.b, B23.b): the wolves' two choices staged as the spec sets them, on #224's choice scene (the sides as
    /// <see cref="ChoiceScenes"/> places them: who stands where, the wait loop, the reaction):
    /// <list type="bullet">
    /// <item><b>The thief</b> (chase them off / leave them the scraps): by the rack the hunters, one with a torch, one with an armful of thorny
    /// branches; at the camp's edge by the bone spot the elder with a bowl of scraps.</item>
    /// <item><b>The ravens' kill</b> (take their meat / leave it to them): at the camp's edge toward the kill the hunters ready, bows on their
    /// backs and a pole, the lead pointing at the ravens; by the fire the elder, for leaving it.</item>
    /// </list>
    /// Staging only: no sim dice, no sim writes.
    /// </summary>
    public sealed partial class LifePlanner
    {
        /// <summary>Box units: the hunters stand this far on the fire's side of the rack, this far apart; the elder this far on the fire's side
        /// of the bone spot; the kill's hunters this far out from the fire toward it [est].</summary>
        public const float WolfRackStand = 0.2f, WolfPairGap = 0.16f, WolfBoneStand = 0.12f, WolfKillOut = 0.55f, WolfStayBack = 0.28f;

        /// <summary>Is this one of the wolves' staged choices (the thief's, the kill's)?</summary>
        public static bool IsWolfChoice(string defId) => defId == "small_" + LifeChoices.Thief || defId == "small_" + LifeChoices.Kill || defId == "small_" + LifeChoices.Pen;

        /// <summary>#446 (B26 morning): the fence side stands this far out from the pen's middle on the far side from the gate (on the prints),
        /// this far apart; the dogs' side this far out from the gate and to its side [est].</summary>
        public const float PenTracksOut = 0.42f, PenGateOut = 0.34f, PenGateSide = 0.12f, PenFenceTurn = 65f;

        /// <summary>Stages the sides of a wolf choice into <paramref name="st"/> (people, points, props). Null when staged, else why not.</summary>
        string StageWolfChoice(ChoiceStage st, ViewTime at, (float x, float z) r, (float x, float z) t, HashSet<int> used, Person asker)
        {
            var fireAnchor = IsValidPlace(fire) ? fire : gather;
            if (!Pos(fireAnchor, out var f)) return "no fire to stage the wolves' choice by";
            var rule = new ChoiceSideRule(ChoiceAnchor.Fire, ChoiceProp.None, ChoiceStand.Nearest);
            st.sides[0].rule = rule; st.sides[1].rule = new ChoiceSideRule(ChoiceAnchor.Fire, ChoiceProp.None, ChoiceStand.Asker);
            var elder = EldestGrown();
            if (st.defId == "small_" + LifeChoices.Pen) return StagePenChoice(st, at, used, elder);
            if (st.defId == "small_" + LifeChoices.Thief)
            {
                // the hunters by the rack: the fish rack, else the hide frame, else beside the fire
                var rackPlace = Place.Land(PlaceKind.FishRack);
                (float x, float z) rack;
                if (!IsValidPlace(rackPlace) || !Pos(rackPlace, out rack))
                {
                    rackPlace = Place.Land(PlaceKind.HideRack);
                    if (!IsValidPlace(rackPlace) || !Pos(rackPlace, out rack)) { rackPlace = fireAnchor; rack = ChoiceScenes.Flank(f, r, t, 0.45f, 0f).left; }
                }
                var toFire = ChoiceScenes.Unit(f.x - rack.x, f.z - rack.z);
                var c0 = ChoiceScenes.Along(rack, toFire, WolfRackStand);
                Side(st, 0, rackPlace, c0);
                var hunters = WolfHunters(rackPlace, at, used, 2, elder);
                for (int i = 0; i < hunters.Count; i++)
                {
                    var spot = ChoiceScenes.Along(c0, r, (i - (hunters.Count - 1) * 0.5f) * WolfPairGap);
                    st.sides[0].people.Add((hunters[i].who, spot.x, spot.z)); st.sides[0].props.Add(i == 0 ? Prop.Torch : Prop.Thorns);
                    used.Add(hunters[i].key);
                }
                // the elder with the bowl at the bone spot (the sim's), else on the far side of the fire from the rack
                (float x, float z) bone;
                if (sim != null && sim.WolfBoneSpot(out float bx, out float bz))
                {
                    var toF = ChoiceScenes.Unit(f.x - bx, f.z - bz);
                    bone = ChoiceScenes.Along((bx, bz), toF, WolfBoneStand);
                }
                else bone = ChoiceScenes.Along(f, ChoiceScenes.Unit(-toFire.x, -toFire.z), 0.6f);
                Side(st, 1, fireAnchor, bone);
                var e = elder != null && !used.Contains(elder.key) && elder.stage != LifeStage.Baby ? elder : asker != null && !used.Contains(asker.key) ? asker : null;
                if (e != null) { st.sides[1].people.Add((e.who, bone.x, bone.z)); st.sides[1].props.Add(Prop.ScrapBowl); used.Add(e.key); }
                return st.sides[0].people.Count + st.sides[1].people.Count == 0 ? "nobody to stand for the wolves' choice" : null;
            }
            // the ravens' kill: the hunters at the camp's edge toward it, bows on their backs and a pole; the elder by the fire
            (float x, float z) kill = ChoiceScenes.Along(f, t, -1.6f);
            if (sim != null)
            {
                WolfKill k = null;
                foreach (var x in sim.WolfKills) if (x.asked && x.eatenBy == (int)KillEaten.Open) k = x;
                if (k != null) kill = (SiteMap.CXc(k.cell), SiteMap.CZc(k.cell));
            }
            var way = ChoiceScenes.Unit(kill.x - f.x, kill.z - f.z);
            var edge = ChoiceScenes.Along(f, way, WolfKillOut);
            Side(st, 0, fireAnchor, edge);
            var hs = WolfHunters(fireAnchor, at, used, 2, elder);
            var across = ChoiceScenes.Unit(-way.z, way.x);
            for (int i = 0; i < hs.Count; i++)
            {
                var spot = ChoiceScenes.Along(edge, across, (i - (hs.Count - 1) * 0.5f) * WolfPairGap);
                st.sides[0].people.Add((hs[i].who, spot.x, spot.z)); st.sides[0].props.Add(i == 0 ? Prop.Bow : Prop.Pole);
                used.Add(hs[i].key);
            }
            var stay = ChoiceScenes.Along(f, way, -WolfStayBack);
            Side(st, 1, fireAnchor, stay);
            var el = elder != null && !used.Contains(elder.key) ? elder : asker != null && !used.Contains(asker.key) ? asker : null;
            if (el != null) { st.sides[1].people.Add((el.who, stay.x, stay.z)); st.sides[1].props.Add(Prop.None); used.Add(el.key); }
            return st.sides[0].people.Count + st.sides[1].people.Count == 0 ? "nobody to stand for the wolves' choice" : null;
        }

        /// <summary>
        /// #446 (B26, the morning staging): the wolves circled the duck pen last night. A thorn fence (0): two grown-ups out on the prints on the
        /// far side of the pen from the gate, one with an armful of thorny branches, pointing at the tracks (the Nearest stand's fidget is the
        /// point); the dogs keep watch (1): the dog's keeper by the gate (the dog keeps to its person by day, so it comes along).
        /// </summary>
        string StagePenChoice(ChoiceStage st, ViewTime at, HashSet<int> used, Person elder)
        {
            var pen = sim?.Settlement?.DuckPen();
            if (pen == null) return "no duck pen to stage the pen's choice by";
            var penPlace = Place.Land(PlaceKind.DuckPen);
            pen.Front(out float fx, out float fz);
            var rule = new ChoiceSideRule(ChoiceAnchor.Fire, ChoiceProp.None, ChoiceStand.Nearest);
            st.sides[0].rule = rule; st.sides[1].rule = rule;
            // polish-p9 Pass 2 (the clip: the fence side's ring stood on the front glass rim, empty; the pen sits by the left pane): both sides
            // in view and in the box, dry, off the other buildings (the pen's own lot aside), apart. The dogs' side by the gate, else round
            // the pen; the fence side on the prints, round from the gate (Pass 3, below).
            var footprint = FootprintBlocked(sim);
            float penHalf = 0.5f * Encyclopedia.PenLot + OpenGround.RingMargin + 0.02f;
            Func<float, float, bool> blocked = footprint == null ? null : (x, z) => !(Math.Abs(x - pen.x) < penHalf && Math.Abs(z - pen.z) < penHalf) && footprint(x, z);
            Func<float, float, bool> wet = sim?.Settlement != null ? sim.Settlement.WaterAt : null;
            var g0 = (x: fx * PenGateOut + -fz * PenGateSide, z: fz * PenGateOut + fx * PenGateSide);
            float gl = (float)Math.Sqrt(g0.x * g0.x + g0.z * g0.z);
            PenWolves.SideSpot(pen.x, pen.z, g0.x, g0.z, gl, 0f, wet, blocked, null, out float d1x, out float d1z);
            // polish-p9 Pass 3: the far side from the gate left the pair stuck at the gate (they walk to the pen's stand by the gate, then
            // straight to their pin, through the fence ring): the fence side is round from the gate instead, away from the dogs' side, so the
            // step from the gate clears the ring (PenFenceTurn off the front: ~0.1 u outside the 0.2 u stakes)
            float ft = PenFenceTurn * (float)Math.PI / 180f, fcs = (float)Math.Cos(ft), fsn = (float)Math.Sin(ft);
            PenWolves.SideSpot(pen.x, pen.z, fx * fcs + fz * fsn, fz * fcs - fx * fsn, PenTracksOut, WolfPairGap, wet, blocked, (d1x, d1z), out float f0x, out float f0z);
            var c0 = (x: f0x, z: f0z);
            Side(st, 0, penPlace, c0);
            float ox = c0.x - pen.x, oz = c0.z - pen.z, ol = Math.Max(1e-4f, (float)Math.Sqrt(ox * ox + oz * oz));
            var across = (x: -oz / ol, z: ox / ol); // the pair stands across the way out from the pen
            var two = WolfHunters(penPlace, at, used, 2, null);
            for (int i = 0; i < two.Count; i++)
            {
                var spot = ChoiceScenes.Along(c0, across, (i - (two.Count - 1) * 0.5f) * WolfPairGap);
                st.sides[0].people.Add((two[i].who, spot.x, spot.z)); st.sides[0].props.Add(i == 0 ? Prop.Thorns : Prop.None);
                used.Add(two[i].key);
            }
            // the dogs: the keeper of the first grown dog by the gate, else the eldest
            var c1 = (x: d1x, z: d1z);
            Side(st, 1, penPlace, c1);
            Person keeper = null;
            if (sim != null)
                foreach (var d in sim.Dogs)
                    if (sim.DogStageOf(d) == DogStage.Grown && byKey.TryGetValue(d.keeperId, out var kp) && kp.Grown && !used.Contains(kp.key)) { keeper = kp; break; }
            if (keeper == null && elder != null && !used.Contains(elder.key) && elder.stage != LifeStage.Baby) keeper = elder;
            if (keeper != null) { st.sides[1].people.Add((keeper.who, c1.x, c1.z)); st.sides[1].props.Add(Prop.None); used.Add(keeper.key); }
            return st.sides[0].people.Count + st.sides[1].people.Count == 0 ? "nobody to stand for the pen's choice" : null;
        }

        /// <summary>Up to <paramref name="n"/> grown-ups for the hunters' side: the hunters first (nearest the place), then any grown-up, free to
        /// come over, never the elder (the other side's). p9-ui-polish (tester p9, C_446_pen_choice): asked at night everyone is asleep and the
        /// side stood empty (no ring, no tag, one answer on screen); then the nearest sleepers get up for it, as the other side's elder does.</summary>
        List<Person> WolfHunters(Place to, ViewTime at, HashSet<int> used, int n, Person elder)
        {
            var list = new List<Person>();
            for (int pass = 0; pass < 3 && list.Count < n; pass++)
            {
                if (pass == 2 && list.Count > 0) break; // the sleepers only when nobody awake came
                var pool = new List<(float l, Person p)>();
                foreach (var q in people)
                {
                    if (!q.Grown || used.Contains(q.key) || list.Contains(q) || (elder != null && q.key == elder.key)) continue;
                    if (pass < 2 ? !FreeToReact(q, at) : q.stage == LifeStage.Baby) continue;
                    if (pass == 0 && q.job != JobType.Hunter) continue;
                    pool.Add((WalkLen(StopPlace(q, at.hour), to), q));
                }
                pool.Sort((a, b) => a.l != b.l ? a.l.CompareTo(b.l) : a.p.key.CompareTo(b.p.key));
                foreach (var (_, p) in pool) { if (list.Count >= n) break; list.Add(p); }
            }
            return list;
        }
    }
}
