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

        /// <summary>Tester 2026-12-10: the day's smoker, who keeps the smokehouse's fire on a working day (as the tanner works the tannery's beam,
        /// no job card): a grown-up without a job of their own if there is one, else a hunter (who brings the meat in), else any grown-up;
        /// picked by the day's hash, never the toolmaker, the cook, the day's tanner, nor a fisher while there is water to fish (they bring
        /// the catch). Without them a town with no catch never lit the smokehouse: every smoke use waited on fish hanging. Null without one.</summary>
        Person Smoker(DayInfo d)
        {
            if (!SmokehouseStands) return null;
            var tanner = Tanner(d);
            bool fishing = sim.FishingWater;
            Person best = null; int bestRank = int.MaxValue; uint bestH = uint.MaxValue;
            foreach (var q in people)
            {
                if (!q.Adult || q == tanner || q.job == JobType.Toolmaker || q.job == CrowdCook || fishing && q.job == JobType.Fisher) continue;
                int rank = string.IsNullOrEmpty(q.job) || q.job == JobType.None ? 0 : q.job == JobType.Hunter ? 1 : 2;
                uint h = H(q.key, d.day, 879);
                if (best == null || rank < bestRank || (rank == bestRank && (h < bestH || (h == bestH && q.key < best.key)))) { best = q; bestRank = rank; bestH = h; }
            }
            return best;
        }

        /// <summary>Tester 2026-12-10 (B91 a.5/a.6): the smoker's day: the alder logs and the hearth's hatch, the fire fed. The view plays the
        /// feeding, the check and the smoke's life uses (the plume, the sniff, the warm wall) while they keep it. Null for anyone else.</summary>
        Work? SmokehouseWork(Person p, DayInfo d)
        {
            if (Smoker(d) != p) return null;
            var w = W(Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Logs), ActivityKind.FeedFire, Prop.None, Prop.None, default, 0f);
            return Alt(w, Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Hatch), ActivityKind.FeedFire, Prop.None, 0.4f);
        }

        /// <summary>Tester 2026-12-10: the smokehouse's fire is kept now: fish hang inside, or the day's smoker is at work there (tests, the view).</summary>
        public bool SmokehouseFireKept(ViewTime now)
        {
            Sync();
            if (!SmokehouseStands) return false;
            if (sim.FishOnRack > 0) return true;
            EnsureDay(now.day);
            var who = Smoker(dayInfo);
            if (who == null) return false;
            float from = float.MaxValue, to = float.MinValue;
            foreach (var s in DayOf(who))
                if (s.place.kind == PlaceKind.Smokehouse && s.kind == ActivityKind.FeedFire) { from = System.Math.Min(from, s.start); to = System.Math.Max(to, s.end); }
            return now.hour >= from - FireKeptMargin && now.hour < to + FireKeptMargin; // lit before the first stint (the morning feed), banked after the last (the evening's)
        }

        /// <summary>The view hours the smoker's fire smokes before their first stint at the smokehouse and after their last.</summary>
        const float FireKeptMargin = 1.5f;

        /// <summary>#878 (B91.11 c.2/c.4): the tanner's day: hides scraped over the beam, a turn at the bench. Null for anyone else.</summary>
        Work? TanneryWork(Person p, DayInfo d)
        {
            if (Tanner(d) != p) return null;
            var beam = Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Beam);
            var w = W(beam, ActivityKind.ScrapeHide, Prop.Hammerstone, Prop.None, default, 0f);
            return Alt(w, Place.Land(PlaceKind.Tannery, (int)SmokeTanSpots.Tan.Bench), ActivityKind.ScrapeHide, Prop.Hide, 0.35f);
        }
    
        /// <summary>Tester 2026-12-10 (a crowd tanner walked from the bench to the beam through the tanner's house: the path net's cells under a
        /// lot's edge are open, and the legs to and from a spot are straight): every leg of a walk that would cross the smokehouse's or the
        /// tannery's walls goes round them by their corners instead (<see cref="SmokeTanSpots.Around"/>).</summary>
        void KeepOutOfSmokeTan(System.Collections.Generic.List<Waypoint> line)
        {
            if (era != Era.Town || sim == null || sim.Settlement == null || line.Count < 2) return;
            KeepOut(line, sim.Settlement.Smokehouse(), SmokeTanSpots.SmokeBody);
            KeepOut(line, sim.Settlement.Tannery(), SmokeTanSpots.TanBody);
        }

        static void KeepOut(System.Collections.Generic.List<Waypoint> line, AquariumCiv.Sim.Settle.Lot l, float[] body)
        {
            if (l == null) return;
            // the path net's cells along a lot's edge can lie under the walls (a cell is the lot's only if its middle is): drop those first
            float m = SmokeTanSpots.BodyMargin;
            for (int i = line.Count - 2; i >= 1; i--)
            {
                SmokeTanSpots.FromBox(l.x, l.z, l.yaw, l.w, l.d, line[i].x, line[i].z, out float px, out float pz);
                if (px > body[0] - m && px < body[2] + m && pz > body[1] - m && pz < body[3] + m) line.RemoveAt(i);
            }
            for (int i = 0; i + 1 < line.Count; i++)
            {
                SmokeTanSpots.FromBox(l.x, l.z, l.yaw, l.w, l.d, line[i].x, line[i].z, out float ax, out float az);
                SmokeTanSpots.FromBox(l.x, l.z, l.yaw, l.w, l.d, line[i + 1].x, line[i + 1].z, out float bx, out float bz);
                int n = SmokeTanSpots.Around(body, ax, az, bx, bz, out float c1x, out float c1z, out float c2x, out float c2z);
                if (n == 0) continue;
                SmokeTanSpots.ToBox(l.x, l.z, l.yaw, l.w, l.d, c1x, c1z, out float w1x, out float w1z);
                line.Insert(i + 1, new Waypoint(w1x, w1z));
                if (n == 2)
                {
                    SmokeTanSpots.ToBox(l.x, l.z, l.yaw, l.w, l.d, c2x, c2z, out float w2x, out float w2z);
                    line.Insert(i + 2, new Waypoint(w2x, w2z));
                }
                i += n;
            }
        }
    }
}
