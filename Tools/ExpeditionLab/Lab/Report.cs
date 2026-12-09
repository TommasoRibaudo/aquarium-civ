using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExpeditionLab
{
    public static class Stat
    {
        public static double Pct(IList<double> xs, double q)
        {
            if (xs.Count == 0) return double.NaN;
            var s = xs.OrderBy(x => x).ToList();
            double pos = q * (s.Count - 1);
            int i = (int)Math.Floor(pos);
            return i + 1 < s.Count ? s[i] + (s[i + 1] - s[i]) * (pos - i) : s[i];
        }
        public static double Mean(IEnumerable<double> xs) { var l = xs.ToList(); return l.Count == 0 ? double.NaN : l.Average(); }
        public static string C(double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>Key numbers of a batch of boxes for one profile (what the tables and the sweeps read).</summary>
    public sealed class Batch
    {
        public Profile profile;
        public Knobs knobs;
        public List<BoxResult> boxes;

        public static Batch Run(Knobs k, Profile p, int n, int seed0 = 1000)
        {
            var arr = new BoxResult[n];
            Parallel.For(0, n, i => arr[i] = Box.Run(k, p, seed0 + i * 7919));
            return new Batch { profile = p, knobs = k, boxes = arr.ToList() };
        }

        public IEnumerable<TripRec> Trips => boxes.SelectMany(b => b.trips);
        public double Completion => boxes.Average(b => b.uniquesFound / (double)Box.UniquesTotal);
        public double CompletionP10 => Stat.Pct(boxes.Select(b => b.uniquesFound / (double)Box.UniquesTotal).ToList(), 0.1);
        public double EarlyShare => Trips.Average(t => t.early ? 1.0 : 0.0);
        public double CatEarlyShare => Trips.Average(t => t.catBruise ? 1.0 : 0.0);
        public double CatMetShare => Trips.Average(t => t.catMet ? 1.0 : 0.0);
        public double TripsPerDay => boxes.Average(b => b.trips.Count / b.expeditionDays);
        public double FindsPerDay => boxes.Average(b => b.trips.Where(t => t.ret <= knobs.peakDay * 24).Sum(t => t.Finds) / b.expeditionDays);
        public double UniquesPerDay => boxes.Average(b => b.uniquesFound / b.expeditionDays);
        public double FindsPerTrip => Trips.Average(t => (double)t.Finds);
        public double DecosAtPeak => boxes.Average(b => (double)b.decosFound);
        public double CheckInsPerDay => boxes.Average(b => b.checkInsExpedition / b.expeditionDays);
        public double MeanLen => Trips.Average(t => t.len);
        public double SendShare => boxes.Average(b => b.trips.Count / Math.Max(1.0, b.checkInsExpedition));
        public double RoomOpenMedianDay(int r) { var xs = boxes.Where(b => b.roomOpenH[r] >= 0).Select(b => b.roomOpenH[r] / 24).ToList(); return xs.Count < boxes.Count / 2 ? double.NaN : Stat.Pct(xs, 0.5); }
        public double NeverOpen(int r) => boxes.Average(b => b.roomOpenH[r] < 0 ? 1.0 : 0.0);
        public double SetMedianDay(int r) { var xs = boxes.Select(b => b.setFirstH[r] < 0 ? double.PositiveInfinity : b.setFirstH[r] / 24).ToList(); double m = Stat.Pct(xs, 0.5); return double.IsInfinity(m) ? double.NaN : m; }
        public double DayCapReached(int cap) { var xs = boxes.Select(b => b.samples.FirstOrDefault(s => s.decos >= cap).t is double t && t > 0 ? t / 24 : double.PositiveInfinity).ToList(); double m = Stat.Pct(xs, 0.5); return double.IsInfinity(m) ? double.NaN : m; }

        /// <summary>Mean finds per trip for trips sent in the first and the last 2 days of the expedition window.</summary>
        public (double early, double late) FindsEarlyLate()
        {
            double v = knobs.villageDay * 24, e = knobs.peakDay * 24;
            var a = Trips.Where(t => t.send < v + 48).Select(t => (double)t.Finds).ToList();
            var b = Trips.Where(t => t.send >= e - 48).Select(t => (double)t.Finds).ToList();
            return (Stat.Mean(a), Stat.Mean(b));
        }

        /// <summary>A step series sampled on a day grid: value of the last check-in sample at or before each grid time.</summary>
        public List<(double x, double mean, double lo, double hi)> Curve(Func<Sample, double> f, double step = 0.25)
        {
            var outp = new List<(double, double, double, double)>();
            for (double d = knobs.villageDay; d <= knobs.peakDay + 1e-9; d += step)
            {
                double h = d * 24;
                var vals = boxes.Select(b => { double v = 0; foreach (var s in b.samples) { if (s.t > h) break; v = f(s); } return v; }).ToList();
                outp.Add((d, vals.Average(), Stat.Pct(vals, 0.1), Stat.Pct(vals, 0.9)));
            }
            return outp;
        }
    }

    public static class Report
    {
        static string imgDir, dataDir;
        static readonly StringBuilder log = new StringBuilder();
        static void Say(string s) { Console.WriteLine(s); log.AppendLine(s); }
        static void Save(string name, string svg) => File.WriteAllText(Path.Combine(imgDir, name), svg);
        static void Csv(string name, string text) => File.WriteAllText(Path.Combine(dataDir, name), text);

        /// <summary>Only the upgrades section (research 34), for quick rounds: --only upgrades.</summary>
        public static void UpgradesOnly(string img, string data, int n)
        {
            imgDir = img; dataDir = data;
            Directory.CreateDirectory(img); Directory.CreateDirectory(data);
            Upgrades(new Knobs(), n);
        }

        public static void All(string img, string data, int n)
        {
            imgDir = img; dataDir = data;
            Directory.CreateDirectory(img); Directory.CreateDirectory(data);
            var k = new Knobs();
            var batches = Profile.All.Select(p => Batch.Run(k, p, n)).ToList();
            Baseline(k, batches);
            TripLength(k);
            Cadence(k, Math.Max(60, n / 3));
            Runaway(k, Math.Max(60, n / 2));
            Sweeps(k, Math.Max(60, n / 2));
            Upgrades(k, Math.Max(100, n / 2));
            File.WriteAllText(Path.Combine(data, "summary.txt"), log.ToString());
        }

        // ---------------------------------------------------------------- baseline
        static void Baseline(Knobs k, List<Batch> batches)
        {
            Say($"== Baseline: {batches[0].boxes.Count} boxes per profile; village day {k.villageDay}, town day {k.townDay}, peak day {k.peakDay}; uniques {Box.UniquesTotal}, decorations {Box.DecosTotal}");
            var sb = new StringBuilder("profile,checkins_per_day,trips_per_day,send_share,mean_len_h,finds_per_trip,finds_per_day,uniques_per_day,completion_mean,completion_p10,decos_at_peak,early_share,cat_early_share,finds_first2d,finds_last2d,day_cap10,day_cap12\n");
            foreach (var b in batches)
            {
                var (fe, fl) = b.FindsEarlyLate();
                sb.AppendLine(string.Join(",", b.profile.name, Stat.C(b.CheckInsPerDay), Stat.C(b.TripsPerDay), Stat.C(b.SendShare), Stat.C(b.MeanLen), Stat.C(b.FindsPerTrip), Stat.C(b.FindsPerDay),
                    Stat.C(b.UniquesPerDay), Stat.C(b.Completion), Stat.C(b.CompletionP10), Stat.C(b.DecosAtPeak), Stat.C(b.EarlyShare), Stat.C(b.CatEarlyShare), Stat.C(fe), Stat.C(fl), Stat.C(b.DayCapReached(10)), Stat.C(b.DayCapReached(12))));
                Say($"{b.profile.name,-8} check-ins/d {b.CheckInsPerDay:0.0}  trips/d {b.TripsPerDay:0.00}  len {b.MeanLen:0.0}h  finds/trip {b.FindsPerTrip:0.00}  finds/d {b.FindsPerDay:0.00}  uniq/d {b.UniquesPerDay:0.00}  completion {b.Completion:P0} (p10 {b.CompletionP10:P0})  decos {b.DecosAtPeak:0.0}  early {b.EarlyShare:P1} (cat {b.CatEarlyShare:P1}, met cat {b.CatMetShare:P0})  finds/trip first2d {fe:0.00} last2d {fl:0.00}  cap10 day {b.DayCapReached(10):0.0} cap12 day {b.DayCapReached(12):0.0}");
            }
            Csv("baseline.csv", sb.ToString());
            var reg = batches[1];
            double ratio = batches[3].FindsPerDay / reg.FindsPerDay, ratioU = batches[3].UniquesPerDay / reg.UniquesPerDay;
            Say($"hourly / regular: finds per day ×{ratio:0.00}, uniques per day ×{ratioU:0.00}; light / regular finds per day ×{batches[0].FindsPerDay / reg.FindsPerDay:0.00}");

            // finds per trip over the box
            var fpt = new LineChart
            {
                title = "Finds per trip over the box", subtitle = "Mean finds brought home per trip, by the day it was sent (half-day bins). Dashed: new (unique) finds only, regular player.",
                xLabel = "real day of the box", yLabel = "finds per trip", x0 = k.villageDay, x1 = k.peakDay, y0 = 0, y1 = 3, xStep = 1, yStep = 0.5,
            };
            var csv = new StringBuilder("profile,day,finds_per_trip,uniques_per_trip,trips\n");
            foreach (var b in batches)
            {
                var s = new Series { name = b.profile.label, color = b.profile.color };
                var su = new Series { name = "new finds (3-4 a day)", color = b.profile.color, dashed = true };
                for (double d = k.villageDay; d < k.peakDay - 0.5; d += 0.5)
                {
                    var ts = b.Trips.Where(t => t.send >= d * 24 && t.send < (d + 0.5) * 24).ToList();
                    if (ts.Count < 20) continue;
                    double f = ts.Average(t => (double)t.Finds), u = ts.Average(t => (double)t.Uniques);
                    s.pts.Add((d + 0.25, f)); su.pts.Add((d + 0.25, u));
                    csv.AppendLine($"{b.profile.name},{Stat.C(d + 0.25)},{Stat.C(f)},{Stat.C(u)},{ts.Count}");
                }
                fpt.series.Add(s);
                if (b == reg) fpt.series.Add(su);
            }
            fpt.vRefs.Add((k.townDay, "town"));
            Save("expedition-finds-per-trip.svg", fpt.Render());
            Csv("finds-per-trip.csv", csv.ToString());

            // rooms open
            var groups = batches.Select(b => (b.profile.label, b.profile.color)).ToList();
            var rc = new RangeChart
            {
                title = "When each room opens", subtitle = "Real day the room first shows on the map. Dot = median box, line = 10th-90th percentile.",
                xLabel = "real day of the box", x0 = 0, x1 = k.peakDay, xStep = 1, groups = groups,
                rows = Catalogue.Rooms.Select(r => r.shortName + (r.era == 1 ? " (village)" : " (town)")).ToList(),
            };
            rc.v = new double[8, batches.Count, 4];
            var csvR = new StringBuilder("profile,room,p10,p50,p90,never\n");
            for (int r = 0; r < 8; r++)
                for (int g = 0; g < batches.Count; g++)
                {
                    var b = batches[g];
                    var xs = b.boxes.Select(x => x.roomOpenH[r] < 0 ? double.PositiveInfinity : x.roomOpenH[r] / 24).ToList();
                    double never = xs.Count(double.IsPositiveInfinity) / (double)xs.Count;
                    double Q(double q) { var v = Stat.Pct(xs, q); return double.IsInfinity(v) ? double.NaN : v; }
                    rc.v[r, g, 0] = Q(0.1); rc.v[r, g, 1] = Q(0.5); rc.v[r, g, 2] = double.IsNaN(Q(0.9)) ? k.peakDay : Q(0.9); rc.v[r, g, 3] = never;
                    csvR.AppendLine($"{b.profile.name},{Catalogue.Rooms[r].shortName},{Stat.C(Q(0.1))},{Stat.C(Q(0.5))},{Stat.C(Q(0.9))},{Stat.C(never)}");
                }
            rc.vRefs.Add((k.villageDay, "village")); rc.vRefs.Add((k.townDay, "town"));
            Save("expedition-room-open.svg", rc.Render());
            Csv("room-open.csv", csvR.ToString());
            Say("Room open, median day (light / regular / keen / hourly):");
            for (int r = 0; r < 8; r++) Say($"  {Catalogue.Rooms[r].shortName,-9} " + string.Join("  ", batches.Select(b => $"{b.RoomOpenMedianDay(r),5:0.0}")) + $"   never(light) {batches[0].NeverOpen(r):P0}");

            // first decoration of each set (+ the doll and the bell)
            var sc = new RangeChart
            {
                title = "Time to the first decoration of each set", subtitle = "Real day the first decoration of a room's set is unpacked. Dot = median, line = 10th-90th percentile.",
                xLabel = "real day of the box", x0 = 0, x1 = k.peakDay, xStep = 1, groups = groups,
                rows = Catalogue.Rooms.Select(r => r.shortName + " set").Concat(new[] { "the stolen doll", "the cat's bell" }).ToList(),
            };
            sc.v = new double[10, batches.Count, 4];
            var csvS = new StringBuilder("profile,set,p10,p50,p90,never\n");
            for (int r = 0; r < 10; r++)
                for (int g = 0; g < batches.Count; g++)
                {
                    var b = batches[g];
                    var xs = b.boxes.Select(x => { double h = r < 8 ? x.setFirstH[r] : r == 8 ? x.dollH : x.bellH; return h < 0 ? double.PositiveInfinity : h / 24; }).ToList();
                    double never = xs.Count(double.IsPositiveInfinity) / (double)xs.Count;
                    double Q(double q) { var v = Stat.Pct(xs, q); return double.IsInfinity(v) ? double.NaN : v; }
                    sc.v[r, g, 0] = Q(0.1); sc.v[r, g, 1] = Q(0.5); sc.v[r, g, 2] = double.IsNaN(Q(0.9)) ? k.peakDay : Q(0.9); sc.v[r, g, 3] = never;
                    csvS.AppendLine($"{b.profile.name},{sc.rows[r]},{Stat.C(Q(0.1))},{Stat.C(Q(0.5))},{Stat.C(Q(0.9))},{Stat.C(never)}");
                }
            sc.vRefs.Add((k.villageDay, "village")); sc.vRefs.Add((k.townDay, "town"));
            Save("expedition-set-first.svg", sc.Render());
            Csv("set-first.csv", csvS.ToString());
            Say("First decoration of each set, median day (light / regular / keen / hourly), never(light):");
            for (int r = 0; r < 10; r++)
                Say($"  {sc.rows[r],-16} " + string.Join("  ", Enumerable.Range(0, batches.Count).Select(g => $"{sc.v[r, g, 1],5:0.0}")) + $"   never(light) {sc.v[r, 0, 3]:P0}");

            // early returns by room
            var bc = new BarChart
            {
                title = "Share of trips that come home early", subtitle = "Bruised (health ran out) or sent running by the cat. Nobody is hurt for good; one find is dropped.",
                yLabel = "trips home early (%)", y1 = 30, yStep = 5, groups = groups, valueLabels = false,
                cats = Catalogue.Rooms.Select(r => r.shortName).Concat(new[] { "All" }).ToList(), yFormat = "0",
            };
            bc.v = new double[9, batches.Count];
            var csvE = new StringBuilder("profile,room,trips,early_share,cat_share\n");
            for (int g = 0; g < batches.Count; g++)
            {
                var ts = batches[g].Trips.ToList();
                for (int r = 0; r < 9; r++)
                {
                    var sel = r < 8 ? ts.Where(t => t.room == r).ToList() : ts;
                    bc.v[r, g] = sel.Count < 30 ? double.NaN : 100.0 * sel.Average(t => t.early ? 1.0 : 0);
                    csvE.AppendLine($"{batches[g].profile.name},{bc.cats[r]},{sel.Count},{Stat.C(sel.Count == 0 ? double.NaN : sel.Average(t => t.early ? 1.0 : 0))},{Stat.C(sel.Count == 0 ? double.NaN : sel.Average(t => t.catBruise ? 1.0 : 0))}");
                }
            }
            bc.hRefs.Add((5, "")); bc.hRefs.Add((15, "target band 5-15 %"));
            Save("expedition-early-return.svg", bc.Render());
            Csv("early-return.csv", csvE.ToString());

            // early returns by the hour the trip leaves (all profiles pooled), per room: the cat's day
            var eh = new LineChart
            {
                title = "Early returns by the hour the airship leaves", subtitle = "All players pooled. The cat's day (research 30 §4.2) shows; most players heed the paw mark, so few trips meet it.",
                xLabel = "hour the trip leaves (phone clock)", yLabel = "trips home early (%)", x0 = 6, x1 = 24, y0 = 0, y1 = 30, xStep = 2, yStep = 5,
            };
            var all = batches.SelectMany(b => b.Trips).ToList();
            var csvH = new StringBuilder("room,hour,trips,early_share\n");
            int ci = 0;
            foreach (int r in new[] { 0, 1, 2, 3, 5, 6 })
            {
                var s = new Series { name = Catalogue.Rooms[r].shortName, color = Pal.S[ci++], markers = false };
                for (int h = 6; h < 24; h += 2)
                {
                    var sel = all.Where(t => t.room == r && ((t.send % 24) >= h) && ((t.send % 24) < h + 2)).ToList();
                    if (sel.Count < 40) continue;
                    double e = 100.0 * sel.Average(t => t.early ? 1.0 : 0);
                    s.pts.Add((h + 1, e));
                    csvH.AppendLine($"{Catalogue.Rooms[r].shortName},{h},{sel.Count},{Stat.C(e / 100)}");
                }
                eh.series.Add(s);
            }
            Save("expedition-early-by-hour.svg", eh.Render());
            Csv("early-by-hour.csv", csvH.ToString());

            // gear power over time
            var gp = new LineChart
            {
                title = "Gear power over the box (runaway check)", subtitle = "Stat points the party takes out (traits + worn + pack), by day sent. Band = 10th-90th percentile, regular player.",
                xLabel = "real day of the box", yLabel = "party stat points per trip", x0 = k.villageDay, x1 = k.peakDay, y0 = 0, y1 = 24, xStep = 1, yStep = 4,
            };
            var csvG = new StringBuilder("profile,day,kit_points_mean,kit_p10,kit_p90,lead_worn_mean,find_bonus_mean\n");
            foreach (var b in batches)
            {
                var s = new Series { name = b.profile.label, color = b.profile.color };
                if (b == reg) s.band = new List<(double, double, double)>();
                for (double d = k.villageDay; d < k.peakDay - 0.5; d += 0.5)
                {
                    var ts = b.Trips.Where(t => t.send >= d * 24 && t.send < (d + 0.5) * 24).ToList();
                    if (ts.Count < 20) continue;
                    var pts = ts.Select(t => (double)t.kitPts).ToList();
                    s.pts.Add((d + 0.25, pts.Average()));
                    s.band?.Add((d + 0.25, Stat.Pct(pts, 0.1), Stat.Pct(pts, 0.9)));
                    csvG.AppendLine($"{b.profile.name},{Stat.C(d + 0.25)},{Stat.C(pts.Average())},{Stat.C(Stat.Pct(pts, 0.1))},{Stat.C(Stat.Pct(pts, 0.9))},{Stat.C(ts.Average(t => (double)t.leadPts))},{Stat.C(ts.Average(t => t.findBonus))}");
                }
                gp.series.Add(s);
            }
            gp.vRefs.Add((k.townDay, "town: parties of 3"));
            Save("expedition-gear-power.svg", gp.Render());
            Csv("gear-power.csv", csvG.ToString());

            // decorations found vs the cap
            var dc = new LineChart
            {
                title = "Decorations found vs the placing cap", subtitle = $"Decorations unpacked so far (of {Box.DecosTotal}; the 3 wear-or-place finds count when placed). Band = 10th-90th percentile, regular.",
                xLabel = "real day of the box", yLabel = "decorations found", x0 = k.villageDay, x1 = k.peakDay, y0 = 0, y1 = 32, xStep = 1, yStep = 4,
            };
            var csvD = new StringBuilder("profile,day,decos_mean,decos_p10,decos_p90,uniques_mean\n");
            foreach (var b in batches)
            {
                var c = b.Curve(s => s.decos);
                var u = b.Curve(s => s.uniques);
                var s = new Series { name = b.profile.label, color = b.profile.color, pts = c.Select(x => (x.x, x.mean)).ToList() };
                if (b == reg) s.band = c.Select(x => (x.x, x.lo, x.hi)).ToList();
                dc.series.Add(s);
                for (int i = 0; i < c.Count; i++) csvD.AppendLine($"{b.profile.name},{Stat.C(c[i].x)},{Stat.C(c[i].mean)},{Stat.C(c[i].lo)},{Stat.C(c[i].hi)},{Stat.C(u[i].mean)}");
            }
            dc.hRefs.Add((10, "cap 10")); dc.hRefs.Add((12, "cap 12")); dc.hRefs.Add((Box.DecosTotal, $"all {Box.DecosTotal}"));
            dc.vRefs.Add((k.townDay, "town"));
            Save("expedition-decorations.svg", dc.Render());
            Csv("decorations.csv", csvD.ToString());
        }

        // ---------------------------------------------------------------- trip length vs reward (single trips, endless finds)
        static readonly Item Dummy = new Item { code = "X", name = "a find", kind = Kind.Deco };

        public static (double finds, double early, double cat) SingleTrips(Knobs k, int tier, double len, int fg, int fi, int sa, int sp, int party, int n, int seed, string cat = "MMMMM", double startHour = 10)
        {
            var room = new Room { id = 9, tier = tier, bugRate = 0.2, need = Need.None, cat = cat };
            var rng = new Random(seed);
            double finds = 0, early = 0, catE = 0;
            var p = new Party { fg = fg, fi = fi, sa = sa, sp = sp, n = party };
            for (int i = 0; i < n; i++)
            {
                var tr = TripSim.Resolve(k, room, startHour + rng.NextDouble() * 8, len, p, false, rng, () => Dummy, _ => { });
                finds += tr.Finds; if (tr.early) early++; if (tr.catBruise) catE++;
            }
            return (finds / n, early / n, catE / n);
        }

        static readonly (string name, int tier, int fg, int fi, int sa, int sp, int party)[] Kits =
        {
            ("no gear (village)", 1, 0, 0, 0, 0, 1),
            ("village kit, 5 pts", 1, 1, 1, 3, 0, 1),
            ("town kit, 9 pts", 2, 2, 2, 5, 0, 1),
            ("old rule: town party of 3, 15 pts", 2, 4, 4, 7, 0, 3),
            ("best kit, 13 pts (attic)", 3, 2, 5, 7, -1, 1),
        };

        static void TripLength(Knobs k)
        {
            Say("== Trip length vs reward (single trips, endless finds, cat at the 'M' level all day)");
            var fc = new LineChart
            {
                title = "Trip length vs finds", subtitle = "Expected finds per trip, endless finds, one notable unless named. The bag (2, +1 per extra member) flattens long trips.",
                xLabel = "trip length (hours, door to door)", yLabel = "finds per trip", x0 = 0, x1 = 12, y0 = 0, y1 = 4, xStep = 1, yStep = 0.5,
            };
            var rc = new LineChart
            {
                title = "Trip length vs coming home early", subtitle = "Share of trips cut short (bruised or by the cat). Longer trips are riskier, but never deadly.",
                xLabel = "trip length (hours, door to door)", yLabel = "trips home early (%)", x0 = 0, x1 = 12, y0 = 0, y1 = 50, xStep = 1, yStep = 10,
            };
            var csv = new StringBuilder("kit,len_h,finds,early,cat_early,finds_per_hour\n");
            for (int i = 0; i < Kits.Length; i++)
            {
                var kit = Kits[i];
                var s = new Series { name = kit.name, color = Pal.S[i] };
                var e = new Series { name = kit.name, color = Pal.S[i] };
                for (double L = 1; L <= 12 + 1e-9; L += 0.5)
                {
                    var (f, ea, c) = SingleTrips(kit.party == 3 ? k.OldParty() : k, kit.tier, L, kit.fg, kit.fi, kit.sa, kit.sp, kit.party, 4000, 17 + i * 1000 + (int)(L * 10));
                    s.pts.Add((L, f)); e.pts.Add((L, ea * 100));
                    csv.AppendLine($"{kit.name},{Stat.C(L)},{Stat.C(f)},{Stat.C(ea)},{Stat.C(c)},{Stat.C(f / L)}");
                    if (Math.Abs(L - 2) < 1e-9 || Math.Abs(L - 4.5) < 1e-9 || Math.Abs(L - 9) < 1e-9)
                        Say($"  {kit.name,-38} {L,4:0.0} h: finds {f:0.00}  early {ea:P0} (cat {c:P0})");
                }
                fc.series.Add(s); rc.series.Add(e);
            }
            foreach (var m in k.tripMenu) { fc.vRefs.Add((m, F.N(m) + " h")); rc.vRefs.Add((m, F.N(m) + " h")); }
            Save("expedition-trip-length.svg", fc.Render());
            Save("expedition-trip-risk.svg", rc.Render());
            Csv("trip-length.csv", csv.ToString());
        }

        // ---------------------------------------------------------------- check-in cadence (the chore check)
        static readonly (string name, double[] menu)[] Menus =
        {
            ("card 2 / 4.5 / 9 h (recommended)", new[] { 2.0, 4.5, 9.0 }),
            ("card 4.5 / 9 h", new[] { 4.5, 9.0 }),
            ("card 1 / 2 / 4 / 8 h", new[] { 1.0, 2.0, 4.0, 8.0 }),
            ("one length, 4 h", new[] { 4.0 }),
        };

        static void Cadence(Knobs k, int n)
        {
            Say($"== Cadence: finds per day by check-ins per day ({n} boxes each, no skipped days)");
            int[] per = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 16 };
            var fc = new LineChart
            {
                title = "Check-ins a day vs finds a day (the chore check)", subtitle = "Mean finds unpacked per real day of expeditions. Flat after 3-5 check-ins = no reward for checking in more.",
                xLabel = "check-ins per day", yLabel = "finds per day", x0 = 0, x1 = 16, y0 = 0, y1 = 8, xStep = 2, yStep = 1,
            };
            var cc = new LineChart
            {
                title = "Check-ins a day vs the box's finds", subtitle = $"Share of the box's {Box.UniquesTotal} unique finds home by the peak (day {k.peakDay}). Dotted band: the 2-5 target cadence.",
                xLabel = "check-ins per day", yLabel = "unique finds home by the peak (%)", x0 = 0, x1 = 16, y0 = 0, y1 = 100, xStep = 2, yStep = 20, yFormat = "0",
            };
            var csv = new StringBuilder("menu,checkins_per_day,finds_per_day,uniques_per_day,completion,early_share,trips_per_day\n");
            for (int m = 0; m < Menus.Length; m++)
            {
                var km = k.Clone(); km.tripMenu = Menus[m].menu;
                var s = new Series { name = Menus[m].name, color = Pal.S[m], markers = true };
                var c = new Series { name = Menus[m].name, color = Pal.S[m], markers = true };
                foreach (int p in per)
                {
                    var b = Batch.Run(km, Profile.Fixed(p), n, 5000 + p * 31);
                    s.pts.Add((p, b.FindsPerDay)); c.pts.Add((p, b.Completion * 100));
                    csv.AppendLine($"{Menus[m].name},{p},{Stat.C(b.FindsPerDay)},{Stat.C(b.UniquesPerDay)},{Stat.C(b.Completion)},{Stat.C(b.EarlyShare)},{Stat.C(b.TripsPerDay)}");
                    if (p == 2 || p == 4 || p == 16) Say($"  {Menus[m].name,-34} {p,2}/day: finds/d {b.FindsPerDay:0.00}  completion {b.Completion:P0}  trips/d {b.TripsPerDay:0.0}");
                }
                fc.series.Add(s); cc.series.Add(c);
            }
            fc.vRefs.Add((2, "")); fc.vRefs.Add((5, "target 2-5"));
            cc.vRefs.Add((2, "")); cc.vRefs.Add((5, "target 2-5"));
            Save("expedition-cadence.svg", fc.Render());
            Save("expedition-cadence-completion.svg", cc.Render());
            Csv("cadence.csv", csv.ToString());
        }

        // ---------------------------------------------------------------- runaway
        static void Runaway(Knobs k, int n)
        {
            Say("== Runaway: diminishing vs linear points");
            var lin = k.Clone(); lin.linearBonus = true;
            var ch = new LineChart
            {
                title = "Gear points vs finds per trip", subtitle = "A 4.5 h trip, tier-2 room, one notable, all points on Finds; bag cap 2 (dashed: bag cap lifted). Diminishing points keep the top in reach.",
                xLabel = "points on Finds", yLabel = "finds per trip", x0 = 0, x1 = 12, y0 = 0, y1 = 4, xStep = 1, yStep = 0.5,
            };
            var big = k.Clone(); big.carryBase = 99;
            var bigLin = lin.Clone(); bigLin.carryBase = 99;
            var cfg = new (string name, Knobs kk, string col, bool dash)[]
            {
                ("diminishing (recommended)", k, Pal.S[0], false), ("linear +10 %/point", lin, Pal.S[1], false),
                ("diminishing, no bag cap", big, Pal.S[0], true), ("linear, no bag cap", bigLin, Pal.S[1], true),
            };
            var csv = new StringBuilder("mode,points,finds,find_bonus\n");
            foreach (var (name, kk, col, dash) in cfg)
            {
                var s = new Series { name = name, color = col, dashed = dash };
                for (int p = 0; p <= 12; p++)
                {
                    var (f, _, _) = SingleTrips(kk, 2, 4.5, 0, p, 0, 0, 1, 4000, 900 + p, "LLLLL");
                    s.pts.Add((p, f));
                    csv.AppendLine($"{name},{p},{Stat.C(f)},{Stat.C(kk.Bonus(p))}");
                }
                ch.series.Add(s);
            }
            Save("expedition-runaway.svg", ch.Render());
            Csv("runaway.csv", csv.ToString());
            var bd = Batch.Run(k, Profile.Keen, n); var bl = Batch.Run(lin, Profile.Keen, n);
            var (de, dl) = bd.FindsEarlyLate(); var (le, ll) = bl.FindsEarlyLate();
            Say($"  keen, diminishing: finds/trip first 2 days {de:0.00}, last 2 days {dl:0.00} (×{dl / de:0.00}); completion {bd.Completion:P0}; bonus at 6 pts {k.Bonus(6):P0}, at 12 {k.Bonus(12):P0}");
            Say($"  keen, linear:      finds/trip first 2 days {le:0.00}, last 2 days {ll:0.00} (×{ll / le:0.00}); completion {bl.Completion:P0}; bonus at 6 pts {lin.Bonus(6):P0}, at 12 {lin.Bonus(12):P0}");
        }

        // ---------------------------------------------------------------- upgrades (research 34): party neutral + what replaces the party's jump
        public static List<(string name, string color, Knobs k)> UpgradeConfigs(Knobs k)
        {
            var none = k.NoUpgrades();
            var hold = none.Clone(); hold.holdCosts = (int[])UpgradeHold.Clone();
            var ship = none.Clone(); ship.townShipCarry = UpgradeShipCarry; ship.townShipHealth = UpgradeShipHealth;
            var maps = none.Clone(); maps.mapPerHour = UpgradeMapPerHour; maps.mapMax = UpgradeMapMax;
            return new List<(string, string, Knobs)>
            {
                ("old rule: party of 3", Pal.Text2, none.OldParty()),
                ("neutral party, no upgrade", Pal.S[7], none),
                ("A. hold, 3 steps", Pal.S[0], hold),
                ("B. town airship", Pal.S[3], ship),
                ("C. maps (by hour)", Pal.S[2], maps),
                ("C'. maps (by trip)", Pal.S[5], MapsByTrip(maps)),
                ("recommended: hold, 2 steps", Pal.S[6], k),
            };
        }
        static Knobs MapsByTrip(Knobs m) { var x = m.Clone(); x.mapByTrip = true; x.mapPerHour = 0.5; return x; }
        // The single-upgrade settings tried alone (the recommendation in Knobs may combine them differently).
        public static int[] UpgradeHold = { 3, 5, 8 };
        public static int UpgradeShipCarry = 2, UpgradeShipHealth = 1;
        public static double UpgradeMapPerHour = 0.1, UpgradeMapMax = 3;

        static string Q(string s) => s.Contains(',') ? "\"" + s + "\"" : s;

        public static void Upgrades(Knobs k, int n)
        {
            var cfgs = UpgradeConfigs(k);
            Say($"== Upgrades: party neutral, and what replaces the party of 3 ({n} boxes per profile and config)");
            var res = cfgs.Select(c => (c.name, c.color, c.k, b: Profile.All.Select(p => Batch.Run(c.k, p, n, 7000)).ToArray())).ToList();
            var csv = new StringBuilder("config,profile,completion,completion_p10,finds_per_day,finds_per_trip,early_share,finds_first2d,finds_last2d,parts_per_box,hold_steps,hold_step1_day,hold_step2_day,hold_step3_day\n");
            foreach (var (name, _, kk, b) in res)
            {
                foreach (var x in b)
                {
                    var (fe, fl) = x.FindsEarlyLate();
                    double StepDay(int i) { var xs = x.boxes.Where(bx => bx.holdStepH.Count > i).Select(bx => bx.holdStepH[i] / 24).ToList(); return xs.Count < x.boxes.Count / 2 ? double.NaN : Stat.Pct(xs, 0.5); }
                    csv.AppendLine(string.Join(",", Q(name), x.profile.name, Stat.C(x.Completion), Stat.C(x.CompletionP10), Stat.C(x.FindsPerDay), Stat.C(x.FindsPerTrip), Stat.C(x.EarlyShare), Stat.C(fe), Stat.C(fl),
                        Stat.C(x.boxes.Average(bx => (double)bx.partsFound)), Stat.C(x.boxes.Average(bx => (double)bx.holdStepH.Count)), Stat.C(StepDay(0)), Stat.C(StepDay(1)), Stat.C(StepDay(2))));
                }
                var (ke, kl) = b[2].FindsEarlyLate();
                double StepDayR(int i) { var xs = b[1].boxes.Where(bx => bx.holdStepH.Count > i).Select(bx => bx.holdStepH[i] / 24).ToList(); return xs.Count < b[1].boxes.Count / 2 ? double.NaN : Stat.Pct(xs, 0.5); }
                Say($"  {name,-34} completion light {b[0].Completion:P0} regular {b[1].Completion:P0} (p10 {b[1].CompletionP10:P0}) keen {b[2].Completion:P0} hourly {b[3].Completion:P0} | finds/trip regular {b[1].FindsPerTrip:0.00} | chore {b[3].FindsPerDay / b[1].FindsPerDay:0.00} light/reg {b[0].FindsPerDay / b[1].FindsPerDay:0.00} | keen late/early {kl / ke:0.00} | early {b[1].EarlyShare:P1} | hold steps day {StepDayR(0):0.0}/{StepDayR(1):0.0}/{StepDayR(2):0.0}, salvage {b[1].boxes.Average(bx => (double)bx.partsFound):0.0}");
            }
            Csv("upgrades.csv", csv.ToString());

            // completion by player type
            var bc = new BarChart
            {
                title = "Each upgrade against the old party of 3: the box's finds by player", subtitle = $"Unique finds home by the peak (day {k.peakDay}), % of {Box.UniquesTotal}. Party neutral in every bar but the grey one.",
                yLabel = "unique finds home by the peak (%)", y0 = 0, y1 = 100, yStep = 20, yFormat = "0", valueLabels = true, W = 900, H = 480, top = 104,
                cats = Profile.All.Select(p => p.label).ToList(), groups = res.Select(r => (r.name, r.color)).ToList(),
            };
            bc.v = new double[4, res.Count];
            for (int g = 0; g < res.Count; g++) for (int c = 0; c < 4; c++) bc.v[c, g] = Math.Round(res[g].b[c].Completion * 100);
            Save("expedition-upgrade-completion.svg", bc.Render());

            // the three checks: chore, light, runaway
            var rc = new BarChart
            {
                title = "The checks: chore, the light player, runaway", subtitle = "Every hour ÷ 3-4 a day (finds a day; keep < 1.5) · 2 a day ÷ 3-4 a day (keep ≥ 0.65) · 5 a day's finds per trip, last 2 days ÷ first 2 (keep < 1.3).",
                yLabel = "ratio", y0 = 0, y1 = 1.6, yStep = 0.2, valueLabels = true, W = 900, H = 480, top = 104,
                cats = new List<string> { "chore: hourly ÷ regular", "light ÷ regular", "runaway: late ÷ early (keen)" }, groups = res.Select(r => (r.name, r.color)).ToList(),
            };
            rc.v = new double[3, res.Count];
            for (int g = 0; g < res.Count; g++)
            {
                var b = res[g].b; var (ke, kl) = b[2].FindsEarlyLate();
                rc.v[0, g] = Math.Round(b[3].FindsPerDay / b[1].FindsPerDay, 2); rc.v[1, g] = Math.Round(b[0].FindsPerDay / b[1].FindsPerDay, 2); rc.v[2, g] = Math.Round(kl / ke, 2);
            }
            rc.hRefs.Add((1.5, "1.5")); rc.hRefs.Add((0.65, "0.65")); rc.hRefs.Add((1.3, "1.3"));
            Save("expedition-upgrade-checks.svg", rc.Render());

            // finds per trip over the box (regular), and the trip's power if the room were full
            var fpt = new LineChart
            {
                title = "Finds per trip over the box, by upgrade (3-4 a day)", subtitle = "Mean finds per trip by the day it left (half-day bins).",
                xLabel = "real day of the box", yLabel = "finds per trip", x0 = k.villageDay, x1 = k.peakDay, y0 = 0, y1 = 3, xStep = 1, yStep = 0.5,
            };
            var pow = new LineChart
            {
                title = "Trip power over the box, by upgrade (3-4 a day)", subtitle = "What a trip could bring if the room were full: min(bag, search rolls × find chance). Real finds fall below it as rooms run dry.",
                xLabel = "real day of the box", yLabel = "finds a full room would give", x0 = k.villageDay, x1 = k.peakDay, y0 = 0, y1 = 4, xStep = 1, yStep = 0.5,
            };
            var csvF = new StringBuilder("config,day,finds_per_trip,potential_per_trip,bag\n");
            foreach (var (name, color, _, b) in res)
            {
                var s1 = new Series { name = name, color = color, dashed = name.StartsWith("old") };
                var s2 = new Series { name = name, color = color, dashed = name.StartsWith("old") };
                for (double d = k.villageDay; d < k.peakDay - 0.5; d += 0.5)
                {
                    var ts = b[1].Trips.Where(t => t.send >= d * 24 && t.send < (d + 0.5) * 24).ToList();
                    if (ts.Count < 20) continue;
                    double f = ts.Average(t => (double)t.Finds), pt = ts.Average(t => t.potential), bag = ts.Average(t => (double)t.carry);
                    s1.pts.Add((d + 0.25, f)); s2.pts.Add((d + 0.25, pt));
                    csvF.AppendLine($"{Q(name)},{Stat.C(d + 0.25)},{Stat.C(f)},{Stat.C(pt)},{Stat.C(bag)}");
                }
                fpt.series.Add(s1); pow.series.Add(s2);
            }
            fpt.vRefs.Add((k.townDay, "town")); pow.vRefs.Add((k.townDay, "town"));
            fpt.endLabels = false; pow.endLabels = false; fpt.W = pow.W = 900; fpt.H = pow.H = 480; fpt.top = pow.top = 104;
            Save("expedition-upgrade-finds-per-trip.svg", fpt.Render());
            Save("expedition-upgrade-power.svg", pow.Render());
            Csv("upgrade-finds-per-trip.csv", csvF.ToString());

            // cadence: finds a day by check-ins, relative to 4 a day
            int[] per = { 1, 2, 3, 4, 5, 8, 12, 16 };
            int nc = Math.Max(60, n / 3);
            var cc = new LineChart
            {
                title = "Check-ins a day vs finds a day, by upgrade (the chore shape)", subtitle = "Finds a day ÷ the same config at 4 check-ins a day. Flat past 4 = checking in more barely pays.",
                xLabel = "check-ins per day", yLabel = "finds a day ÷ 4-a-day", x0 = 0, x1 = 16, y0 = 0, y1 = 1.6, xStep = 2, yStep = 0.2,
            };
            var csvC = new StringBuilder("config,checkins_per_day,finds_per_day,completion,relative\n");
            foreach (var (name, color, kk) in cfgs)
            {
                var vals = per.Select(p => Batch.Run(kk, Profile.Fixed(p), nc, 5000 + p * 31)).ToArray();
                double f4 = vals[Array.IndexOf(per, 4)].FindsPerDay;
                var s = new Series { name = name, color = color, markers = true, dashed = name.StartsWith("old") };
                for (int i = 0; i < per.Length; i++)
                {
                    s.pts.Add((per[i], vals[i].FindsPerDay / f4));
                    csvC.AppendLine($"{Q(name)},{per[i]},{Stat.C(vals[i].FindsPerDay)},{Stat.C(vals[i].Completion)},{Stat.C(vals[i].FindsPerDay / f4)}");
                }
                cc.series.Add(s);
            }
            cc.endLabels = false; cc.W = 900; cc.H = 480; cc.top = 104;
            cc.hRefs.Add((1.5, "chore limit 1.5")); cc.vRefs.Add((2, "")); cc.vRefs.Add((5, "target 2-5"));
            Save("expedition-upgrade-cadence.svg", cc.Render());
            Csv("upgrade-cadence.csv", csvC.ToString());

            // single trips: what one 4.5 h and one 9 h trip can bring, endless finds, town kit (9 points), tier-2 room
            Say("  single trips, town kit (fg 2, fi 2, sa 5), tier 2, endless finds: 4.5 h / 9 h finds, early");
            var kits = new (string name, Knobs kk, int party, double fiX, int shipCarry, int shipHealth)[]
            {
                ("one notable, no upgrade", k.NoUpgrades(), 1, 0, 0, 0),
                ("old party of 3 (15 pts)", k.NoUpgrades().OldParty(), 3, 0, 0, 0),
                ("neutral party of 3", k.NoUpgrades(), 3, 0, 0, 0),
                ("hold +1", k.NoUpgrades(), 1, 0, 1, 0),
                ("hold +2", k.NoUpgrades(), 1, 0, 2, 0),
                ("town airship (+2 bag, +1 health)", k.NoUpgrades(), 1, 0, UpgradeShipCarry, UpgradeShipHealth),
                ("map full (+3 finds points)", k.NoUpgrades(), 1, UpgradeMapMax, 0, 0),
            };
            var csvS = new StringBuilder("kit,len_h,finds,early\n");
            foreach (var kit in kits)
            {
                var line = $"    {kit.name,-36}";
                foreach (var L in new[] { 4.5, 9.0 })
                {
                    var (f, e) = SingleTripsUp(kit.kk, L, kit.party, kit.fiX, kit.shipCarry, kit.shipHealth, 4000, 77 + (int)(L * 10));
                    line += $" {L} h: {f:0.00} ({e:P0} early)";
                    csvS.AppendLine($"{Q(kit.name)},{Stat.C(L)},{Stat.C(f)},{Stat.C(e)}");
                }
                Say(line);
            }
            Csv("upgrade-single-trips.csv", csvS.ToString());
        }

        /// <summary>Single trips with the town kit of §3.1 (9 points on the lead; the old rule's party of 3 sums 15).</summary>
        static (double finds, double early) SingleTripsUp(Knobs k, double len, int party, double fiX, int shipCarry, int shipHealth, int n, int seed)
        {
            var room = new Room { id = 9, tier = 2, bugRate = 0.2, need = Need.None, cat = "MMMMM" };
            var rng = new Random(seed);
            double finds = 0, early = 0;
            bool summed = !k.partyNeutral && party == 3;
            var p = summed ? new Party { fg = 4, fi = 4, sa = 7, n = 3 } : new Party { fg = 2, fi = 2, sa = 5, n = party };
            if (k.partyNeutral && party > 1) p.saX = k.partySafety;
            p.fiX = fiX; p.shipCarry = shipCarry; p.shipHealth = shipHealth;
            for (int i = 0; i < n; i++)
            {
                var tr = TripSim.Resolve(k, room, 10 + rng.NextDouble() * 8, len, p, false, rng, () => Dummy, _ => { });
                finds += tr.Finds; if (tr.early) early++;
            }
            return (finds / n, early / n);
        }

        // ---------------------------------------------------------------- sensitivity
        static void Sweeps(Knobs k, int n)
        {
            Say($"== Sensitivity sweeps ({n} boxes per run; regular player unless named)");
            var knobs = new List<(string name, string lo, Action<Knobs> lowF, string hi, Action<Knobs> highF)>
            {
                ("search rolls / hour (0.8)", "0.6", x => x.rollsPerHour = 0.6, "1.0", x => x.rollsPerHour = 1.0),
                ("base find chance (.50/.42/.36)", "-0.08", x => { for (int i = 1; i < 4; i++) x.baseFindByTier[i] -= 0.08; }, "+0.08", x => { for (int i = 1; i < 4; i++) x.baseFindByTier[i] += 0.08; }),
                ("bag size (2)", "1", x => x.carryBase = 1, "3", x => x.carryBase = 3),
                ("gear bonus cap (35 %)", "20 %", x => x.bonusMax = 0.20, "50 %", x => x.bonusMax = 0.50),
                ("cat meetings (×1)", "×0.5", x => x.catMult = 0.5, "×2", x => x.catMult = 2),
                ("heeds the paw mark (70 %)", "30 %", x => x.readPaw = 0.3, "100 %", x => x.readPaw = 1.0),
                ("health (3)", "2", x => x.healthBase = 2, "4", x => x.healthBase = 4),
                ("fight base (0.60)", "0.45", x => x.fightBase = 0.45, "0.75", x => x.fightBase = 0.75),
                ("rest after bruising (6 h)", "3 h", x => x.restH = 3, "12 h", x => x.restH = 12),
                ("town airships (2)", "1", x => x.slotsTown = 1, "3", x => x.slotsTown = 3),
                ("town party size (3)", "1", x => x.partyTown = 1, "2", x => x.partyTown = 2),
                ("room opening pace (×1)", "×0.5", x => x.openScale = 0.5, "×1.5", x => x.openScale = 1.5),
                ("trip card (2/4.5/9 h)", "1/2/4/8", x => x.tripMenu = new[] { 1.0, 2, 4, 8 }, "4.5/9", x => x.tripMenu = new[] { 4.5, 9.0 }),
            };
            var reg0 = Batch.Run(k, Profile.Regular, n, 3000);
            var hr0 = Batch.Run(k, Profile.Hourly, n, 3000);
            var li0 = Batch.Run(k, Profile.Light, n, 3000);
            var csv = new StringBuilder("knob,setting,completion_regular,completion_light,early_regular,hourly_over_regular_finds,attic_open_day_regular,finds_per_trip_regular,decos_regular\n");
            string Row(string knob, string set, Batch r, Batch h, Batch l) =>
                $"{knob},{set},{Stat.C(r.Completion)},{Stat.C(l.Completion)},{Stat.C(r.EarlyShare)},{Stat.C(h.FindsPerDay / r.FindsPerDay)},{Stat.C(r.RoomOpenMedianDay(7))},{Stat.C(r.FindsPerTrip)},{Stat.C(r.DecosAtPeak)}";
            csv.AppendLine(Row("baseline", "", reg0, hr0, li0));
            var tc = new Tornado { title = "Sensitivity: the regular player's share of the box found by the peak", subtitle = "Each knob moved alone to a low and a high setting. Unique finds home by day 10, as % of 47.", xLabel = "unique finds home by the peak (%)", baseline = reg0.Completion * 100, x0 = 40, x1 = 100, fmt = "0" };
            var te = new Tornado { title = "Sensitivity: share of trips that come home early", subtitle = "Each knob moved alone. Regular player. Target band 5-15 %.", xLabel = "trips home early (%)", baseline = reg0.EarlyShare * 100, x0 = 0, x1 = 40, fmt = "0" };
            var th = new Tornado { title = "Sensitivity: the chore ratio", subtitle = "Finds per day of an every-waking-hour player ÷ a 3-4 a day player. Under 1.5 = checking in more barely pays.", xLabel = "hourly ÷ regular finds per day", baseline = hr0.FindsPerDay / reg0.FindsPerDay, x0 = 0.8, x1 = 2.2, fmt = "0.00" };
            te.vRefs.Add((5, "")); te.vRefs.Add((15, "target 5-15 %"));
            th.vRefs.Add((1.5, "1.5"));
            Say($"  baseline: completion regular {reg0.Completion:P0}, light {li0.Completion:P0}; early {reg0.EarlyShare:P1}; hourly/regular {hr0.FindsPerDay / reg0.FindsPerDay:0.00}; attic open day {reg0.RoomOpenMedianDay(7):0.0}");
            foreach (var (name, lo, lowF, hi, highF) in knobs)
            {
                var kl = k.Clone(); lowF(kl);
                var kh = k.Clone(); highF(kh);
                var rl = Batch.Run(kl, Profile.Regular, n, 3000); var rh = Batch.Run(kh, Profile.Regular, n, 3000);
                var hl = Batch.Run(kl, Profile.Hourly, n, 3000); var hh = Batch.Run(kh, Profile.Hourly, n, 3000);
                var ll = Batch.Run(kl, Profile.Light, n, 3000); var lh = Batch.Run(kh, Profile.Light, n, 3000);
                csv.AppendLine(Row(name, lo, rl, hl, ll)); csv.AppendLine(Row(name, hi, rh, hh, lh));
                tc.rows.Add((name, lo, rl.Completion * 100, hi, rh.Completion * 100));
                te.rows.Add((name, lo, rl.EarlyShare * 100, hi, rh.EarlyShare * 100));
                th.rows.Add((name, lo, hl.FindsPerDay / rl.FindsPerDay, hi, hh.FindsPerDay / rh.FindsPerDay));
                Say($"  {name,-32} {lo,8}: compl {rl.Completion:P0} light {ll.Completion:P0} early {rl.EarlyShare:P0} chore {hl.FindsPerDay / rl.FindsPerDay:0.00} | {hi,8}: compl {rh.Completion:P0} light {lh.Completion:P0} early {rh.EarlyShare:P0} chore {hh.FindsPerDay / rh.FindsPerDay:0.00}");
            }
            // box length: the era clock scaled
            foreach (var days in new[] { 7.0, 14.0 })
            {
                var kd = k.WithBoxDays(days);
                var r = Batch.Run(kd, Profile.Regular, n, 3000); var h = Batch.Run(kd, Profile.Hourly, n, 3000); var l = Batch.Run(kd, Profile.Light, n, 3000);
                csv.AppendLine(Row("box length (10 days)", days + " days", r, h, l));
                Say($"  box length {days} days: compl {r.Completion:P0} light {l.Completion:P0} early {r.EarlyShare:P0} chore {h.FindsPerDay / r.FindsPerDay:0.00} attic day {r.RoomOpenMedianDay(7):0.0}");
            }
            var r7 = Batch.Run(k.WithBoxDays(7), Profile.Regular, n, 3000); var r14 = Batch.Run(k.WithBoxDays(14), Profile.Regular, n, 3000);
            var h7 = Batch.Run(k.WithBoxDays(7), Profile.Hourly, n, 3000); var h14 = Batch.Run(k.WithBoxDays(14), Profile.Hourly, n, 3000);
            tc.rows.Add(("box length (10 days)", "7 d", r7.Completion * 100, "14 d", r14.Completion * 100));
            te.rows.Add(("box length (10 days)", "7 d", r7.EarlyShare * 100, "14 d", r14.EarlyShare * 100));
            th.rows.Add(("box length (10 days)", "7 d", h7.FindsPerDay / r7.FindsPerDay, "14 d", h14.FindsPerDay / r14.FindsPerDay));
            Save("expedition-sensitivity-completion.svg", tc.Render());
            Save("expedition-sensitivity-early.svg", te.Render());
            Save("expedition-sensitivity-chore.svg", th.Render());
            Csv("sensitivity.csv", csv.ToString());
        }
    }
}
