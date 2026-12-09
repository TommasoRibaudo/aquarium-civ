using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #878 (B91, decisions.md 2026-12-09): the town's smokehouse and tannery take the camp's racks' work, with no new job. The smoker is the
    /// day's rack-keeper (<see cref="RackKeeper"/>): the fish chain hangs and takes down at the smokehouse's hatch once it stands
    /// (<see cref="FishRackPlace"/>). The tanner is the hide scraper: one grown-up without a job of their own each day works at the tannery's
    /// beam and bench. The racks are not drawn in a town that has the building (<see cref="FishRackOn"/>, <see cref="HideFrame"/>).
    /// The uses' beats (B91.11 a-d) are the beats worker's: they stand at <see cref="SmokeTanSpots"/>' named spots.
    /// </summary>
    public sealed partial class LifePlanner
    {
        /// <summary>#878: the town's tannery stands: the hide rack is not drawn, the scraping is done at the tannery.</summary>
        bool TanneryStands => era == Era.Town && sim != null && sim.Settlement != null && sim.Settlement.Tannery() != null;

        /// <summary>#878: the smokehouse / tannery stand (tests, the debug panel).</summary>
        public bool SmokehouseInUse { get { Sync(); return SmokehouseStands; } }
        public bool TanneryInUse { get { Sync(); return TanneryStands; } }

        /// <summary>#878 (B91.10): the smokehouse's chimney top, box-local (x, z) and its height over the ground, for the smoke puffs while
        /// fish hang inside. False with no smokehouse standing.</summary>
        public bool SmokehouseChimney(out float x, out float z, out float h)
        {
            x = z = h = 0f;
            Sync();
            if (!SmokehouseStands || !positions.TryGetPosition(Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.ChimneyTop), out x, out z)) return false;
            var l = sim.Settlement.Smokehouse();
            h = SmokeTanSpots.Of(SmokeTanSpots.Smoke.ChimneyTop).h * SmokeTanSpots.Scale(l.w, l.d);
            return true;
        }

        /// <summary>#878: the day's tanner (the hide scraper carried on, no job card): a grown-up without a job of their own if there is one,
        /// else a hunter (who brings the hides in), else any grown-up; picked by the day's hash, never the toolmaker, the cook or the day's
        /// rack-keeper (the smoker). Null without a tannery.</summary>
        Person Tanner(DayInfo d)
        {
            if (!TanneryStands) return null;
            var keeper = SmokehouseStands ? RackKeeper(d) : null;
            Person best = null; int bestRank = int.MaxValue; uint bestH = uint.MaxValue;
            foreach (var q in people)
            {
                if (!q.Adult || q == keeper || q.job == JobType.Toolmaker || q.job == CrowdCook) continue;
                int rank = string.IsNullOrEmpty(q.job) || q.job == JobType.None ? 0 : q.job == JobType.Hunter ? 1 : 2;
                uint h = H(q.key, d.day, 878);
                if (best == null || rank < bestRank || (rank == bestRank && (h < bestH || (h == bestH && q.key < best.key)))) { best = q; bestRank = rank; bestH = h; }
            }
            return best;
        }

        /// <summary>#878 (B91.11 c.2/c.4): the tanner's day: hides scraped over the beam, a turn at the bench. Null for anyone else.</summary>
        Work? TanneryWork(Person p, DayInfo d)
        {
            if (Tanner(d) != p) return null;
            var beam = Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Beam);
            var w = W(beam, ActivityKind.ScrapeHide, Prop.Hammerstone, Prop.None, default, 0f);
            return Alt(w, Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Bench), ActivityKind.ScrapeHide, Prop.Hide, 0.35f);
        }
    }
}
