using System;
using System.Collections.Generic;
using System.Linq;

namespace ExpeditionLab
{
    public struct Sample
    {
        public double t;
        public int decos, placed, uniques, rooms, bestWorn;
    }

    public sealed class BoxResult
    {
        public Profile profile;
        public int seed, checkIns, checkInsExpedition;
        public List<TripRec> trips = new List<TripRec>();
        public double[] roomOpenH = Enumerable.Repeat(-1.0, 8).ToArray();
        public double[] setFirstH = Enumerable.Repeat(-1.0, 8).ToArray();
        public double dollH = -1, bellH = -1;
        public List<double> holdStepH = new List<double>();   // when each step of the hold was built
        public int partsFound;
        public List<Sample> samples = new List<Sample>();
        public int uniquesFound, decosFound, placed, shelf;
        public int notablesLost;   // must stay 0: nobody dies
        public double expeditionDays;
    }

    /// <summary>One box from the village to the town's peak, under one player's check-in habit.</summary>
    public sealed class Box
    {
        readonly Knobs k;
        readonly Profile prof;
        readonly Random rng;
        readonly BoxResult res;
        readonly HashSet<Item> pool = new HashSet<Item>(Catalogue.Uniques);
        readonly HashSet<Item> stash = new HashSet<Item>(), inUse = new HashSet<Item>();
        readonly List<Notable> notables = new List<Notable>();
        readonly List<TripRec> active = new List<TripRec>();
        readonly bool[] open = new bool[8];
        readonly int[] tripsTo = new int[8];
        int matches, raisins, tripsVillage, tripsTown, parts, holdLevel;
        readonly double[] hoursIn = new double[8];
        bool bell;

        public static readonly int UniquesTotal = Catalogue.Uniques.Count();
        public static readonly int DecosTotal = Catalogue.Items.Count(i => i.IsDecoration);

        Box(Knobs k, Profile p, int seed)
        {
            this.k = k; prof = p; rng = new Random(seed);
            res = new BoxResult { profile = p, seed = seed };
        }

        public static BoxResult Run(Knobs k, Profile p, int seed) => new Box(k, p, seed).Go();

        BoxResult Go()
        {
            double vStart = k.villageDay * 24, tStart = k.townDay * 24, end = k.peakDay * 24;
            var times = prof.Schedule(new Random(rng.Next()), (int)Math.Ceiling(k.peakDay) + 1).Where(x => x < end).ToList();
            res.checkIns = times.Count;
            res.expeditionDays = k.peakDay - k.villageDay;
            bool townAdded = false;
            for (int i = 0; i < times.Count; i++)
            {
                double t = times[i];
                if (t < vStart) continue;
                res.checkInsExpedition++;
                int era = t >= tStart ? 2 : 1;
                if (notables.Count == 0) AddNotables(k.notablesVillage);
                if (era == 2 && !townAdded) { AddNotables(k.notablesTown - notables.Count); townAdded = true; }

                // 1. Unpack what came home while the Keeper was away: the return scene waits for them.
                for (int j = active.Count - 1; j >= 0; j--)
                    if (active[j].ret <= t) { Unpack(active[j], t); active.RemoveAt(j); }

                BuildHold(t, era);

                // 2. Rooms open.
                for (int r = 0; r < 8; r++)
                {
                    var room = Catalogue.Rooms[r];
                    if (open[r] || room.era > era) continue;
                    double eraStart = room.era == 1 ? vStart : tStart;
                    int eraTrips = room.era == 1 ? tripsVillage + tripsTown : tripsTown;
                    if (eraTrips >= k.openTrips[r] && t - eraStart >= k.openHours[r] * k.openScale - 1e-9) { open[r] = true; res.roomOpenH[r] = t; }
                }

                // 3. One choice per visit: send at most one trip.
                int slots = era == 1 ? k.slotsVillage : k.slotsTown;
                if (active.Count < slots)
                {
                    double next = i + 1 < times.Count ? times[i + 1] : end;
                    Send(t, era, next - t + Rng.N(rng) * 0.5);
                }
                res.samples.Add(new Sample
                {
                    t = t, decos = res.decosFound, placed = res.placed, uniques = res.uniquesFound,
                    rooms = open.Count(o => o), bestWorn = notables.Count == 0 ? 0 : notables.Max(n => n.WornPoints),
                });
            }
            return res;
        }

        void AddNotables(int n)
        {
            for (int i = 0; i < n; i++)
                notables.Add(new Notable { id = notables.Count, trait = Traits.All[rng.Next(Traits.All.Length)] });
        }

        bool OpenerAvailable(Need need)
        {
            bool climb = stash.Any(s => s.climb && !inUse.Contains(s));
            bool light = matches > 0 || stash.Any(s => s.light && !inUse.Contains(s));
            return need switch { Need.None => true, Need.Climb => climb, Need.Light => light, _ => climb && light };
        }

        bool Eligible(Item it, int room, bool opened)
        {
            if (it.room != room || it.kind == Kind.Doll || it.kind == Kind.Bell) return false;   // story finds are never rolled
            if (it == Catalogue.Nib && tripsTo[0] + 1 < k.nibFromTrip) return false;
            if (it.deep && !opened) return false;
            return true;
        }

        int ReachableLeft(int room)
        {
            bool opened = OpenerAvailable(Catalogue.Rooms[room].need);
            int n = pool.Count(it => Eligible(it, room, opened));
            if (room == 0 && pool.Contains(Catalogue.Doll) && tripsVillage + tripsTown + 1 >= k.dollTrip) n += 6;   // the map hints at something big on the desk
            return n;
        }

        void Send(double t, int era, double expectedGap)
        {
            var avail = notables.Where(n => n.backAt <= t && n.restUntil <= t).OrderByDescending(Traits.Score).ThenBy(n => n.id).ToList();
            if (avail.Count == 0) return;

            // Where: the room with the most left to find; new rooms are exciting; the paw mark is heeded most of the time.
            int best = -1; double bestScore = double.NegativeInfinity;
            double clock = t % 24;
            for (int r = 0; r < 8; r++)
            {
                if (!open[r]) continue;
                if (r == 4 && rng.NextDouble() < k.doorShutP) continue;   // the bathroom door is shut today
                double s = ReachableLeft(r) + (tripsTo[r] == 0 ? 3 : 0) + rng.NextDouble() * 0.5;
                var room = Catalogue.Rooms[r];
                if (TripSim.CatRate(k, room, clock, false) >= k.catHigh * k.catMult - 1e-9 && rng.NextDouble() < k.readPaw) s -= 50;
                if (s > bestScore) { bestScore = s; best = r; }
            }
            if (best < 0) return;
            var rm = Catalogue.Rooms[best];

            // Who: the best explorers who are home (the lead first).
            int partyMax = era == 1 ? k.partyVillage : k.partyTown;
            var members = avail.Take(partyMax).ToArray();
            int visitsBefore = tripsTo[best];

            // What they carry: the room's opener first, then the strongest pack items.
            int packSlots = era == 1 ? k.packVillage : k.packTown;
            var packs = new List<Item>();
            bool usedMatch = false, usedRaisin = false;
            void TakeOpener(Func<Item, bool> f, bool allowMatch)
            {
                if (packs.Count >= packSlots) return;
                var it = stash.Where(s => f(s) && !inUse.Contains(s) && !packs.Contains(s)).OrderByDescending(s => s.Points).FirstOrDefault();
                if (it != null) { packs.Add(it); return; }
                if (allowMatch && matches > 0 && !usedMatch) { packs.Add(Catalogue.Match); usedMatch = true; }
            }
            if (rm.need == Need.Climb || rm.need == Need.ClimbLight) TakeOpener(s => s.climb, false);
            if (rm.need == Need.Light || rm.need == Need.ClimbLight) TakeOpener(s => s.light, true);
            while (packs.Count < packSlots)
            {
                var it = stash.Where(s => !inUse.Contains(s) && !packs.Contains(s))
                              .OrderByDescending(s => s.fi * 1.2 + s.sa + s.fg * 0.8 + s.sp * 0.8 + (s.carry ? 1.5 : 0)).FirstOrDefault();
                double v = it == null ? -1 : it.fi * 1.2 + it.sa + it.fg * 0.8 + it.sp * 0.8 + (it.carry ? 1.5 : 0);
                if (raisins > 0 && !usedRaisin && v < 1.2) { packs.Add(Catalogue.Raisin); usedRaisin = true; continue; }
                if (it == null) break;
                packs.Add(it);
            }
            foreach (var pk in packs) if (pk.Unique) inUse.Add(pk);
            if (usedMatch) matches--;
            if (usedRaisin) raisins--;

            // How long: the longest trip on the card that is home by the next visit.
            double len = k.tripMenu.Where(m => m <= expectedGap + 0.5).DefaultIfEmpty(k.tripMenu.Min()).Max();

            var party = Party.Of(members, packs, k.partyNeutral, k.partySafety);
            party.fiX = Math.Min(k.mapMax, (k.mapByTrip ? visitsBefore : hoursIn[best]) * k.mapPerHour);   // the people's map of this room
            party.shipCarry = holdLevel * k.holdCarryPerStep + (era == 2 ? k.townShipCarry : 0);
            party.shipHealth = era == 2 ? k.townShipHealth : 0;
            tripsTo[best]++;
            int tripNo = tripsVillage + tripsTown + 1;
            bool opened = party.Opens(rm.need);
            Item Draw()
            {
                double total = 0;
                var cands = new List<(Item it, double w)>();
                foreach (var it in pool)
                {
                    if (!Eligible(it, best, opened)) continue;
                    double w = it.rare ? k.rareWeight * party.rareMult : 1.0;
                    cands.Add((it, w)); total += w;
                }
                foreach (var it in Catalogue.Items)
                    if (it.kind == Kind.Consumable && it.room == best && (!it.deep || opened)) { cands.Add((it, k.consWeight)); total += k.consWeight; }
                if (total <= 0) return null;
                double x = rng.NextDouble() * total;
                foreach (var c in cands) { x -= c.w; if (x <= 0) { if (c.it.Unique) pool.Remove(c.it); return c.it; } }
                var last = cands[^1].it; if (last.Unique) pool.Remove(last); return last;
            }
            var tr = TripSim.Resolve(k, rm, t, len, party, bell, rng, Draw, it => pool.Add(it));
            if (best == 0 && tripNo >= k.dollTrip && pool.Remove(Catalogue.Doll)) tr.items.Add(Catalogue.Doll);   // a sure find, towed home
            if (best == 7 && tripsTo[7] >= k.bellAtticTrip && pool.Remove(Catalogue.Bell)) tr.items.Add(Catalogue.Bell);   // the deed's item
            tr.members = members; tr.packs = packs;
            hoursIn[best] += Math.Max(0, tr.ret - tr.send - 2 * k.travelH);
            if (k.holdCosts.Length > 0 && PartsStillWanted())
            {
                double sv = Math.Max(0, tr.ret - tr.send - 2 * k.travelH) * k.salvagePerHour;
                tr.salvage = (int)Math.Floor(sv + rng.NextDouble());
            }
            tr.leadPts = members[0].WornPoints;
            foreach (var m in members) { m.backAt = tr.ret; m.led++; if (tr.bruised) m.restUntil = tr.ret + k.restH; }
            if (era == 1) tripsVillage++; else tripsTown++;
            res.trips.Add(tr);
            active.Add(tr);
        }

        void Unpack(TripRec tr, double t)
        {
            foreach (var pk in tr.packs) inUse.Remove(pk);
            var lead = tr.members[0];
            foreach (var it in tr.items)
            {
                if (it.Unique) res.uniquesFound++;
                switch (it.kind)
                {
                    case Kind.Deco: Decoration(it, t); break;
                    case Kind.Equip:
                        if (it.slot == Slot.Pack) stash.Add(it); else Wear(it, lead);
                        break;
                    case Kind.Both:
                        if (WouldUpgrade(it)) Wear(it, lead); else Decoration(it, t);
                        break;
                    case Kind.Consumable:
                        if (it == Catalogue.Match) matches += 1 + rng.Next(3);
                        else if (it == Catalogue.Raisin) raisins++;
                        break;
                    case Kind.Doll: res.dollH = t; break;
                    case Kind.Bell: res.bellH = t; bell = true; break;
                }
            }
            parts += tr.salvage; res.partsFound += tr.salvage;
            BuildHold(t, t >= k.townDay * 24 ? 2 : 1);
        }

        /// <summary>Salvage drops only while the hold still has steps the salvage in hand doesn't pay for.</summary>
        bool PartsStillWanted()
        {
            int need = 0;
            for (int i = holdLevel; i < k.holdCosts.Length; i++) need += k.holdCosts[i];
            return need > parts;
        }

        /// <summary>The shipwrights build the next step of the hold as soon as the salvage is in (the village builds only the first steps).</summary>
        void BuildHold(double t, int era)
        {
            while (holdLevel < k.holdCosts.Length && parts >= k.holdCosts[holdLevel] && (era == 2 || holdLevel < k.holdVillageSteps))
            {
                parts -= k.holdCosts[holdLevel];
                holdLevel++;
                res.holdStepH.Add(t);
            }
        }

        void Decoration(Item it, double t)
        {
            res.decosFound++;
            if (res.setFirstH[it.room] < 0) res.setFirstH[it.room] = t;
            if (res.placed < k.capPlaced) res.placed++; else res.shelf++;
        }

        bool WouldUpgrade(Item it) => notables.Any(n => n.Get(it.slot) == null || n.Get(it.slot).Points < it.Points);

        /// <summary>The finder wears it if it beats what they have; their old piece goes to someone with that slot empty.</summary>
        void Wear(Item it, Notable lead)
        {
            var cur = lead.Get(it.slot);
            if (cur == null || cur.Points < it.Points)
            {
                lead.Set(it.slot, it);
                if (cur != null) { var heir = notables.FirstOrDefault(n => n.Get(cur.slot) == null); heir?.Set(cur.slot, cur); }
                return;
            }
            var other = notables.Where(n => n.Get(it.slot) == null || n.Get(it.slot).Points < it.Points).OrderByDescending(Traits.Score).FirstOrDefault();
            other?.Set(it.slot, it);
        }
    }
}
