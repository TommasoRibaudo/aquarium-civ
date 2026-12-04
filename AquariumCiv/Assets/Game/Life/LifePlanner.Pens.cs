using System;
using System.Collections.Generic;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #431 (animation-specs.md B18): the keeper's day at the village's tame places. Each morning the keeper (the notable the sim named,
    /// <see cref="SimCore.PenKeeperId"/>; else a free grown-up) walks to the duck pen, throws the feed and opens the gate (the ducks waddle to
    /// the water), reaches over the fence for the pen's egg (B18.a: no charge; settled by <see cref="SimCore.TakePenEgg"/>), then on to the
    /// fish pond, throws its feed and, some days, scoops a fish with the basket (B18.b; <see cref="SimCore.ScoopPondFish"/> puts it in the
    /// fish basket), and carries what they got home. Each evening a kid with a stick walks the ducks from the shore into the pen (B18.a), or
    /// the keeper does with no kid in the box. Hashed per day, so the view and the sim agree; settled once each by <see cref="ResolvePenDuties"/>.
    /// Once a pen stands, the wild-nest egg gather stops (<see cref="EggGathersOn"/>: the eggs come from the pen; #428's egg run rides on
    /// that gather, so it never plays then).
    /// </summary>
    public sealed class PenDutyPlan
    {
        public long day;
        public PersonRef who;
        public int key;
        /// <summary>The evening herding (a kid, the ducks into the pen) rather than the keeper's morning round.</summary>
        public bool herd;
        public Place from;
        /// <summary>The morning round, view hours: leave, at the pen's gate, the feed thrown, the egg taken (settled), at the fish pond, its feed
        /// thrown, the scoop (settled), home. A stage the box lacks has no length (no pen: the pen's hours equal the start).
        /// The herding: leave, at the shore, the ducks walked to the gate, through it and the gate shut, back.</summary>
        public float start, penAt, fedAt, eggAt, pondAt, pondFedAt, scoopAt, end;
        /// <summary>A scoop is tried today (the pond has a fish to spare and the day's hash says so).</summary>
        public bool scoop;
        public bool forced;
        public bool eggResolved, egg, fishResolved, fish;
    }

    public sealed partial class LifePlanner
    {
        // ---------------------------------------------------------------- tuning [est]
        /// <summary>The keeper leaves at <see cref="PenRoundFrom"/> + up to <see cref="PenRoundSpread"/> (after the dawn drink); the feed takes
        /// <see cref="PenFeedHours"/> at each place, the egg <see cref="PenEggHours"/>, a scoop <see cref="PondScoopHours"/>; a scoop is tried on
        /// <see cref="PondScoopChance"/> of the days with a fish to spare. The kid leaves for the herding at <see cref="HerdFrom"/> (+ spread),
        /// walks the ducks in at <see cref="HerdPace"/> of a walk's speed, and shuts the gate (<see cref="HerdGateHours"/>).</summary>
        public const float PenRoundFrom = 6.9f, PenRoundSpread = 0.5f, PenFeedHours = 0.3f, PenEggHours = 0.12f, PondScoopHours = 0.3f, PondScoopChance = 0.5f;
        public const float HerdFrom = 17.6f, HerdSpread = 0.4f, HerdPace = 0.5f, HerdGateHours = 0.12f;

        readonly Dictionary<long, List<PenDutyPlan>> penDays = new Dictionary<long, List<PenDutyPlan>>();
        static readonly List<PenDutyPlan> NoPenDuties = new List<PenDutyPlan>();

        /// <summary>The keeper's morning round and the evening herding of a view day (empty without a pen or a pond). Made once per day and kept.</summary>
        public IReadOnlyList<PenDutyPlan> PenDutiesOn(long day)
        {
            Sync();
            return PenDutiesOf(day);
        }

        List<PenDutyPlan> PenDutiesOf(long day)
        {
            if (sim == null || !sim.EcologyOn || (!sim.DuckPenStands && !sim.FishPondStands)) return NoPenDuties;
            if (penDays.TryGetValue(day, out var list)) return list;
            EnsureDay(day);
            List<long> drop = null;
            foreach (var k in penDays.Keys) if (k < day - 2) (drop ??= new List<long>()).Add(k);
            if (drop != null) foreach (var k in drop) penDays.Remove(k);
            list = new List<PenDutyPlan>();
            penDays[day] = list;
            var round = MakePenRound(day, PenRoundFrom + PenRoundSpread * R(0, day, 4310));
            if (round != null) list.Add(round);
            if (sim.DuckPenStands && sim.PenDucks > 0)
            {
                var herd = MakeHerding(day, HerdFrom + HerdSpread * R(0, day, 4311), round?.key ?? -1);
                if (herd != null) list.Add(herd);
            }
            return list;
        }

        /// <summary>The keeper: the sim's named notable if here and grown, else a grown-up who is not the toolmaker, the cook, a hunter or minding
        /// a baby (the lowest hash of the day).</summary>
        Person PenKeeperPerson(long day)
        {
            BuildCarers();
            int id = sim.PenKeeperId;
            Person best = null; uint bestHash = 0;
            foreach (var p in people)
            {
                if (!p.Adult) continue;
                if (id >= 0 && p.n != null && p.n.id == id) return p;
                if (p.job == JobType.Toolmaker || p.job == CrowdCook || p.job == JobType.Hunter || carerBabies.ContainsKey(p.key)) continue;
                uint h = H(p.key, day, 4312);
                if (best == null || h < bestHash) { best = p; bestHash = h; }
            }
            return best;
        }

        PenDutyPlan MakePenRound(long day, float start)
        {
            var keeper = PenKeeperPerson(day);
            if (keeper == null) return null;
            var pen = Place.Land(PlaceKind.DuckPen);
            var pond = Place.Land(PlaceKind.FishPond);
            var from = BasePlace(keeper, day, start);
            var plan = new PenDutyPlan { day = day, who = keeper.who, key = keeper.key, from = from, start = start, forced = false };
            Place at = from;
            float h = start;
            if (sim.DuckPenStands)
            {
                h += Math.Max(0.1f, WalkHours(at, pen)); plan.penAt = h;
                h += PenFeedHours; plan.fedAt = h;
                h += PenEggHours; plan.eggAt = h;
                at = pen;
            }
            else plan.penAt = plan.fedAt = plan.eggAt = h;
            if (sim.FishPondStands)
            {
                h += Math.Max(0.1f, WalkHours(at, pond)); plan.pondAt = h;
                h += PenFeedHours; plan.pondFedAt = h;
                plan.scoop = sim.PondFishReady(day) && R(keeper.key, day, 4313) < PondScoopChance;
                if (plan.scoop) h += PondScoopHours;
                plan.scoopAt = h;
                at = pond;
            }
            else plan.pondAt = plan.pondFedAt = plan.scoopAt = h;
            plan.end = h + Math.Max(0.1f, WalkHours(at, from));
            return plan;
        }

        PenDutyPlan MakeHerding(long day, float start, int keeperKey)
        {
            Person kid = null; uint best = 0;
            foreach (var p in people)
            {
                if (p.stage != LifeStage.Kid) continue;
                uint h = H(p.key, day, 4314);
                if (kid == null || h < best) { kid = p; best = h; }
            }
            if (kid == null) // no kid in the box: the keeper walks them in
                foreach (var p in people) if (p.key == keeperKey) kid = p;
            if (kid == null) return null;
            var shore = Place.Land(PlaceKind.Pond);
            var pen = Place.Land(PlaceKind.DuckPen);
            var from = BasePlace(kid, day, start);
            var plan = new PenDutyPlan { day = day, who = kid.who, key = kid.key, herd = true, from = from, start = start };
            plan.penAt = start + Math.Max(0.1f, WalkHours(from, shore));            // at the shore, behind the ducks
            plan.fedAt = plan.penAt + Math.Max(0.15f, WalkHours(shore, pen) / HerdPace); // the ducks walked to the gate, slow
            plan.eggAt = plan.fedAt + HerdGateHours;                                  // through, and the gate shut
            plan.pondAt = plan.pondFedAt = plan.scoopAt = plan.eggAt;
            plan.end = plan.eggAt + Math.Max(0.1f, WalkHours(pen, from));
            return plan;
        }

        /// <summary>Settle every duty whose egg or scoop is over at <paramref name="now"/> (the view calls this every frame): each once, through
        /// <see cref="SimCore.TakePenEgg"/> and <see cref="SimCore.ScoopPondFish"/>. Returns how many settled now.</summary>
        public int ResolvePenDuties(ViewTime now, List<PenDutyPlan> settled = null)
        {
            Sync();
            if (sim == null || !sim.EcologyOn) return 0;
            int count = 0;
            foreach (var kv in penDays)
                foreach (var plan in kv.Value)
                {
                    if (plan.herd) continue;
                    double baseH = plan.day * 24.0;
                    bool any = false;
                    if (!plan.eggResolved && plan.eggAt > plan.fedAt && baseH + plan.eggAt <= now.Absolute)
                    {
                        plan.eggResolved = true; plan.egg = sim.TakePenEgg(plan.day); any = true;
                    }
                    if (!plan.fishResolved && plan.scoop && baseH + plan.scoopAt <= now.Absolute)
                    {
                        plan.fishResolved = true; plan.fish = sim.ScoopPondFish(plan.day); any = true;
                    }
                    if (!any) continue;
                    settled?.Add(plan);
                    count++;
                }
            return count;
        }

        /// <summary>Debug ("Keeper's round now" / "Herding now"): the round or the herding starts now. False without a pen or pond (the herding: a
        /// pen), or nobody to do it.</summary>
        public bool DebugStartPenDuty(ViewTime now, bool herd, out PenDutyPlan plan)
        {
            plan = null;
            Sync();
            if (sim == null || !sim.EcologyOn || (herd ? !sim.DuckPenStands : !sim.DuckPenStands && !sim.FishPondStands)) return false;
            EnsureDay(now.day);
            var list = PenDutiesOf(now.day);
            if (ReferenceEquals(list, NoPenDuties)) { list = new List<PenDutyPlan>(); penDays[now.day] = list; }
            list.RemoveAll(p => p.herd == herd);
            int keeperKey = -1;
            foreach (var p in list) if (!p.herd) keeperKey = p.key;
            plan = herd ? MakeHerding(now.day, now.hour + 0.02f, keeperKey) : MakePenRound(now.day, now.hour + 0.02f);
            if (plan == null) return false;
            plan.forced = true;
            if (!herd && sim.FishPondStands && sim.PondFishReady(now.day) && !plan.scoop)
            {   // the cheat always shows the scoop when there is a fish to spare
                plan.scoop = true; plan.scoopAt += PondScoopHours; plan.end += PondScoopHours;
            }
            list.Add(plan);
            return true;
        }

        /// <summary>The person's pen duty beat now, if they are on one (called from <see cref="PlanBase"/>).</summary>
        bool PenActivityAt(Person p, ViewTime t, out PersonActivity a)
        {
            a = default;
            if (penDays.Count == 0 || !penDays.TryGetValue(t.day, out var list)) return false;
            foreach (var plan in list)
            {
                if (plan.key != p.key || t.hour < plan.start || t.hour >= plan.end) continue;
                a = plan.herd ? HerdAct(p, plan, t) : RoundAct(p, plan, t);
                return true;
            }
            return false;
        }

        PersonActivity RoundAct(Person p, PenDutyPlan plan, ViewTime t)
        {
            var pen = Place.Land(PlaceKind.DuckPen);
            var pond = Place.Land(PlaceKind.FishPond);
            float h = t.hour;
            bool penHere = plan.eggAt > plan.start, pondHere = plan.pondFedAt > plan.pondAt;
            bool carrying = plan.egg || plan.fish;
            if (h < plan.penAt) return PenAct(p, t, ActivityKind.Walk, pen, plan.from, Prop.Basket, true, plan.start, plan.penAt);
            if (h < plan.fedAt) return PenAct(p, t, ActivityKind.Sow, pen, pen, Prop.Basket, false, plan.penAt, plan.fedAt);       // the feed thrown, the gate opened
            if (h < plan.eggAt) return PenAct(p, t, ActivityKind.PickUp, pen, pen, Prop.Basket, false, plan.fedAt, plan.eggAt);   // the egg over the fence
            var at = penHere ? pen : plan.from;
            if (h < plan.pondAt) return PenAct(p, t, ActivityKind.Walk, pond, at, Prop.Basket, true, plan.eggAt, plan.pondAt);
            if (h < plan.pondFedAt) return PenAct(p, t, ActivityKind.Sow, pond, pond, Prop.Basket, false, plan.pondAt, plan.pondFedAt);
            if (h < plan.scoopAt) return PenAct(p, t, ActivityKind.Gather, pond, pond, Prop.Basket, false, plan.pondFedAt, plan.scoopAt); // the basket dipped
            at = pondHere ? pond : penHere ? pen : plan.from;
            return PenAct(p, t, carrying ? ActivityKind.Carry : ActivityKind.Walk, plan.from, at, plan.fish ? Prop.FishBasket : Prop.Basket, true, plan.scoopAt, plan.end);
        }

        PersonActivity HerdAct(Person p, PenDutyPlan plan, ViewTime t)
        {
            var shore = Place.Land(PlaceKind.Pond);
            var pen = Place.Land(PlaceKind.DuckPen);
            float h = t.hour;
            if (h < plan.penAt) return PenAct(p, t, ActivityKind.Walk, shore, plan.from, Prop.None, true, plan.start, plan.penAt);
            if (h < plan.fedAt) return PenAct(p, t, ActivityKind.Herd, pen, shore, Prop.Stick, true, plan.penAt, plan.fedAt, HerdPace); // behind the ducks, the stick out
            if (h < plan.eggAt) return PenAct(p, t, ActivityKind.Herd, pen, pen, Prop.Stick, false, plan.fedAt, plan.eggAt);          // the gate shut
            return PenAct(p, t, ActivityKind.Walk, plan.from, pen, Prop.Stick, true, plan.eggAt, plan.end);
        }

        PersonActivity PenAct(Person p, ViewTime t, ActivityKind kind, Place place, Place from, Prop prop, bool moving, float start, float end, float pace = 1f)
            => new PersonActivity
            {
                who = p.who, kind = kind, place = place, from = from, moving = moving && from != place, prop = prop, start = start, end = end,
                progress = Math.Max(0f, Math.Min(1f, (t.hour - start) / Math.Max(1e-4f, end - start))), pace = pace, chronicleId = -1,
            };
    }
}
