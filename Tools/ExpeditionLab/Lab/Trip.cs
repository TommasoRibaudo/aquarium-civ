using System;
using System.Collections.Generic;

namespace ExpeditionLab
{
    public sealed class Notable
    {
        public int id;
        public string trait;
        public Item hand, head, arm;
        public double backAt, restUntil;
        public int led;
        public int WornPoints => (hand?.Points ?? 0) + (head?.Points ?? 0) + (arm?.Points ?? 0);
        public Item Get(Slot s) => s == Slot.Hand ? hand : s == Slot.Head ? head : s == Slot.Arm ? arm : null;
        public void Set(Slot s, Item it) { if (s == Slot.Hand) hand = it; else if (s == Slot.Head) head = it; else if (s == Slot.Arm) arm = it; }
        public IEnumerable<Item> Worn() { if (hand != null) yield return hand; if (head != null) yield return head; if (arm != null) yield return arm; }
    }

    /// <summary>research 20 §3: brave fights better, clever finds more, dreamer finds odd things (and waves at the cat).</summary>
    public static class Traits
    {
        public static readonly string[] All = { "brave", "stubborn", "kind", "loud", "clever", "tinkerer", "dreamer", "singer", "joker", "gossip", "grump", "worrier", "gardener", "lazy" };

        public static (int fg, int fi, int sa, int sp, double cat, double rare) Fx(string t) => t switch
        {
            "brave" => (1, 0, 0, 0, 0.10, 1.0),
            "clever" => (0, 1, 0, 0, 0.10, 1.0),
            "dreamer" => (0, 0, 0, 0, -0.15, 2.0),
            "worrier" => (0, 0, 1, 0, 0.05, 1.0),
            "tinkerer" => (0, 0, 0, 1, 0.0, 1.0),
            "lazy" => (0, 0, 0, -1, 0.0, 1.0),
            _ => (0, 0, 0, 0, 0.0, 1.0),
        };

        public static double Score(Notable n)
        {
            var f = Fx(n.trait);
            return f.fg + f.fi * 1.2 + f.sa + f.sp + (f.rare > 1 ? 0.6 : 0) + n.WornPoints;
        }
    }

    /// <summary>What the party takes out: summed trait + worn + pack points.</summary>
    public sealed class Party
    {
        public int fg, fi, sa, sp, n = 1, extraCarry;
        public double catAdj, rareMult = 1;
        public double fiX, saX;                 // non-gear points: maps (finds), companions (safety)
        public int shipCarry, shipHealth;       // the airship's upgrades: the hold, the town's ship
        public bool climb, light;
        public int Points => fg + fi + sa + sp;

        /// <summary>
        /// The party's points. Old rule (neutral = false): every member's trait and worn gear sum. Neutral rule (owner,
        /// 2026-12-04): only the lead's count; companions add <paramref name="companionSafety"/> safety points, once.
        /// </summary>
        public static Party Of(IList<Notable> members, IList<Item> packs, bool neutral = false, double companionSafety = 0)
        {
            var p = new Party { n = members.Count };
            if (neutral && members.Count > 1) p.saX += companionSafety;
            for (int i = 0; i < members.Count; i++)
            {
                if (neutral && i > 0) break;
                var m = members[i];
                var f = Traits.Fx(m.trait);
                p.fg += f.fg; p.fi += f.fi; p.sa += f.sa; p.sp += f.sp;
                if (i == 0) p.catAdj = f.cat;      // the lead decides what to do about the cat
                p.rareMult = Math.Max(p.rareMult, f.rare);
                foreach (var w in m.Worn()) p.Add(w);
            }
            foreach (var it in packs) p.Add(it);
            return p;
        }

        public void Add(Item w)
        {
            fg += w.fg; fi += w.fi; sa += w.sa; sp += w.sp;
            if (w.carry) extraCarry++;
            if (w.climb) climb = true;
            if (w.light) light = true;
        }

        public bool Opens(Need need) => need switch
        {
            Need.None => true,
            Need.Climb => climb,
            Need.Light => light,
            _ => climb && light,
        };
    }

    public sealed class TripRec
    {
        public double send, ret, len;
        public int room, party, kitPts, leadPts;
        public double findBonus;
        public bool early, catMet, catBruise, bruised;
        public int left;                     // finds left behind (bag full)
        public int carry;                    // the bag on this trip
        public int salvage;                  // pieces of salvage for the hold (on the hull, not in the bag)
        public double potential;             // expected finds if the room were full: min(bag, rolls × find chance)
        public int dropped;                  // finds dropped running home
        public List<Item> items = new List<Item>();
        public Notable[] members;
        public List<Item> packs;
        public int Finds => items.Count;
        public int Uniques { get { int u = 0; foreach (var i in items) if (i.Unique) u++; return u; } }
    }

    public static class TripSim
    {
        public static double CatRate(Knobs k, Room room, double clockHour, bool bell)
        {
            int period = clockHour >= 5 && clockHour < 8 ? 0 : clockHour >= 8 && clockHour < 12 ? 1 : clockHour >= 12 && clockHour < 17 ? 2 : clockHour >= 17 && clockHour < 21 ? 3 : 4;
            char c = room.cat[period];
            double r = c == 'H' ? k.catHigh : c == 'M' ? k.catMed : k.catLow;
            return r * k.catMult * (bell ? k.bellMult : 1.0);
        }

        public static bool Night(double h) => h >= 21 || h < 5;

        /// <summary>
        /// Walks one trip in quarter-hour steps: bugs, falls and the cat cost health or end it early; search rolls draw from
        /// the room's table until the bag is full. Nobody is ever lost: at worst the trip comes home early with a find dropped.
        /// </summary>
        public static TripRec Resolve(Knobs k, Room room, double start, double len, Party p, bool bell, Random rng,
                                      Func<Item> draw, Action<Item> giveBack)
        {
            var tr = new TripRec { send = start, len = len, room = room.id, party = p.n, kitPts = p.Points };
            double luck = Rng.N(rng) * k.luckSd;
            int health = k.healthBase + k.healthPerMember * (p.n - 1) + p.shipHealth;
            int carry = k.carryBase + k.carryPerMember * (p.n - 1) + p.extraCarry + p.shipCarry;
            double bFi = k.Bonus(p.fi + p.fiX), bFg = k.Bonus(p.fg), bSa = Math.Max(0, k.Bonus(p.sa + p.saX)), bSp = k.Bonus(p.sp);
            tr.carry = carry;
            tr.findBonus = bFi;
            double t = start + k.travelH, end = start + len - k.travelH;
            double onSpot = Math.Max(0.25, end - t);
            double rolls = onSpot * k.rollsPerHour * Math.Max(0.2, 1 + bSp);
            double perStep = rolls * 0.25 / onSpot, acc = rng.NextDouble();   // a random phase: stochastic rounding
            double pFind = Math.Clamp(k.baseFindByTier[room.tier] + bFi + luck, 0.05, 0.95);
            tr.potential = Math.Min(carry, rolls * pFind);
            const double dt = 0.25;
            while (t < end - 1e-9)
            {
                double h = ((t % 24) + 24) % 24;
                double bug = room.bugRate * k.bugMult * (room.roach && Night(h) ? k.roachNightMult : 1);
                if (rng.NextDouble() < bug * dt)
                {
                    double win = k.fightBase + bFg - k.fightTierPenalty * (room.tier - 1) + luck;
                    if (rng.NextDouble() >= win && rng.NextDouble() >= bSa) health--;
                }
                if (rng.NextDouble() < k.fallRate * (1 + k.fallTierMult * (room.tier - 1)) * dt && rng.NextDouble() >= bSa) health--;
                if (!tr.catMet && rng.NextDouble() < CatRate(k, room, h, bell) * dt)
                {
                    tr.catMet = true;
                    double avoid = k.catAvoidBase + bSa + p.catAdj + luck;
                    if (rng.NextDouble() >= avoid) { tr.catBruise = true; health = Math.Min(health, 0); }
                }
                if (health <= 0)
                {
                    tr.early = tr.bruised = true;
                    t += dt;
                    break;
                }
                acc += perStep;
                while (acc >= 1)
                {
                    acc -= 1;
                    if (rng.NextDouble() < pFind)
                    {
                        var it = draw();
                        if (it == null) continue;
                        if (tr.items.Count < carry) tr.items.Add(it);
                        else { tr.left++; if (it.Unique) giveBack(it); }
                    }
                }
                t += dt;
            }
            tr.ret = tr.early ? t + k.travelH : start + len;
            if (tr.early && tr.items.Count > 0)
            {
                int i = rng.Next(tr.items.Count);
                var it = tr.items[i];
                tr.items.RemoveAt(i);
                tr.dropped++;
                if (it.Unique) giveBack(it);   // left where it fell: findable again
            }
            return tr;
        }
    }
}
