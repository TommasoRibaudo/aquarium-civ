using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.View
{
    /// <summary>
    /// A past year (or the moment between two) to draw instead of the live sim (#78): <see cref="SimLayout.Fill"/> keeps every
    /// lot, path and dressing rule but shows only the lots standing then, the paths worn then, and each lot's look of then.
    /// Lots never move, so the live settlement gives their spots. Yards, shapings and standing people are left out of finished
    /// years; <see cref="liveShare"/> brings the yards and the Keeper's ground in over the step that ends on the box as it is now (#196).
    /// While two years blend, the lots of both show and <see cref="grow"/> says how far each one's piece has come (0 = not
    /// there, 1 = whole): a lot only in the later year grows in, one only in the earlier shrinks away, one that changed
    /// look dips as it changes.
    /// </summary>
    public sealed class ReplayFrame
    {
        public int year;
        public Era era;
        public long month;
        public byte[] tiers;                              // site cells -> path tier (0..3)
        public readonly HashSet<int> lotIds = new();
        readonly Dictionary<int, Era> lookOfLot = new();
        readonly Dictionary<int, (HouseSet set, Era era, int look)> houseOfLot = new(); // #894: a home's house look that year (#893)
        /// <summary>Piece seed (<see cref="SimLayout.SeedOf"/>) to 0..1 growth, for lots that are mid-change.</summary>
        public readonly Dictionary<int, float> grow = new();
        /// <summary>0: a year from the records. 1: the box as it is now, with its yards and shapings. Between, they grow in.</summary>
        public float liveShare;
        /// <summary>#287: the land of this year (or the blend of two), null when the box has no land records.</summary>
        public AquariumCiv.Sim.LandBlend land;

        /// <summary>The year to draw (<paramref name="shown"/>), blending towards <paramref name="other"/> by
        /// <paramref name="blend"/> (null/0 = settled).</summary>
        public ReplayFrame(BoxAtYear shown, int cells, BoxAtYear other = null, float blend = 0f, int steps = 6)
        {
            year = shown.year; era = shown.era; month = shown.month;
            tiers = new byte[cells];
            foreach (var p in shown.paths) if (p.cell < cells) tiers[p.cell] = (byte)p.tier;
            foreach (var b in shown.buildings) if (b.lotId > 0) { lotIds.Add(b.lotId); lookOfLot[b.lotId] = b.look; if (b.hasHouseLook) houseOfLot[b.lotId] = (b.houseSet, b.houseEra, b.houseLook); }
            if (other == null || other == shown) return;
            // blend is measured from the earlier frame to the later, whichever of them "shown" is. By month: the box as it is now
            // shares its year with that year's start.
            var earlier = shown.month < other.month ? shown : other;
            var later = earlier == shown ? other : shown;
            float t = System.Math.Min(1f, System.Math.Max(0f, blend)); // 0 at the earlier frame, 1 at the later
            float q = (float)System.Math.Round(t * steps) / steps;
            var inEarlier = new Dictionary<int, BuildingAt>();
            foreach (var b in earlier.buildings) if (b.lotId > 0) inEarlier[b.lotId] = b;
            var inLater = new HashSet<int>();
            foreach (var b in later.buildings)
            {
                if (b.lotId <= 0) continue;
                inLater.Add(b.lotId);
                if (!inEarlier.TryGetValue(b.lotId, out var was)) { if (q > 0f) { lotIds.Add(b.lotId); grow[SimLayout.SeedOfLot(b.lotId)] = q; } continue; }
                lotIds.Add(b.lotId);
                if (was.look != b.look || SameHouse(was, b) == false) grow[SimLayout.SeedOfLot(b.lotId)] = 1f - 0.18f * (1f - System.Math.Abs(2f * q - 1f)); // a dip as it changes
            }
            foreach (var kv in inEarlier)
                if (!inLater.Contains(kv.Key) && q < 1f)
                {
                    lotIds.Add(kv.Key); if (!lookOfLot.ContainsKey(kv.Key)) lookOfLot[kv.Key] = kv.Value.look; grow[SimLayout.SeedOfLot(kv.Key)] = 1f - q;
                    if (kv.Value.hasHouseLook && !houseOfLot.ContainsKey(kv.Key)) houseOfLot[kv.Key] = (kv.Value.houseSet, kv.Value.houseEra, kv.Value.houseLook);
                }
        }

        /// <summary>A lot shows: it had a building then, or (no building: a yard barn, a shaping's lot, #861 step 2b's square houses, whose home
        /// ids are no economy building's) it was founded by then and is not cleared now.</summary>
        public bool Shows(Lot l) => lotIds.Contains(l.id) || ((l.buildingId == 0 || l.kind == AquariumCiv.Sim.Settle.LotKind.SquareHome) && !l.retired && l.foundedMonth <= month);

        /// <summary>The era a lot is dressed in (null = the green: the year's era).</summary>
        public Era EraOf(Lot l) => l != null && lookOfLot.TryGetValue(l.id, out var e) ? e : era;

        /// <summary>#894: a home's house look in this year's records (#893's <see cref="BuildingAt.houseSet"/>, houseEra, houseLook); false: none
        /// recorded (SimLayout then asks the look log).</summary>
        public bool HouseLookOf(int lotId, out HouseSet set, out Era lookEra, out int look)
        {
            bool has = houseOfLot.TryGetValue(lotId, out var h);
            set = h.set; lookEra = h.era; look = h.look;
            return has;
        }

        /// <summary>#894: the same house look in two years' records (null when either has none): a change dips the house like an era change.</summary>
        static bool? SameHouse(BuildingAt a, BuildingAt b) =>
            !a.hasHouseLook || !b.hasHouseLook ? null : a.houseSet == b.houseSet && a.houseEra == b.houseEra && a.houseLook == b.houseLook;
    }
}
