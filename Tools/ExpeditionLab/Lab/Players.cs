using System;
using System.Collections.Generic;

namespace ExpeditionLab
{
    /// <summary>A scripted player's check-in habit on a real-day clock (game-definition §9: 2-5 check-ins a day).</summary>
    public sealed class Profile
    {
        public string name, label, color;
        public int minPerDay, maxPerDay;
        public double skipDayP;   // a day with no check-in at all
        public bool hourly;       // every waking hour (the compulsive outlier, the chore check)

        public static readonly Profile Light = new Profile { name = "light", label = "2 a day", minPerDay = 2, maxPerDay = 2, skipDayP = 0.08, color = Pal.S[0] };
        public static readonly Profile Regular = new Profile { name = "regular", label = "3-4 a day", minPerDay = 3, maxPerDay = 4, skipDayP = 0.04, color = Pal.S[1] };
        public static readonly Profile Keen = new Profile { name = "keen", label = "5 a day", minPerDay = 5, maxPerDay = 5, skipDayP = 0.02, color = Pal.S[2] };
        public static readonly Profile Hourly = new Profile { name = "hourly", label = "every waking hour", hourly = true, skipDayP = 0, color = Pal.S[6] };
        public static readonly Profile[] All = { Light, Regular, Keen, Hourly };

        public static Profile Fixed(int perDay) => perDay >= 15
            ? new Profile { name = "n" + perDay, label = perDay + " a day", hourly = true }
            : new Profile { name = "n" + perDay, label = perDay + " a day", minPerDay = perDay, maxPerDay = perDay };

        /// <summary>Check-in times in hours from day 0, 00:00. Awake ~07:30-23:00; check-ins spread over the waking day.</summary>
        public List<double> Schedule(Random rng, int days)
        {
            var list = new List<double>();
            for (int d = 0; d < days; d++)
            {
                if (rng.NextDouble() < skipDayP) continue;
                double wake = 7.5 + Rng.N(rng) * 0.5, sleep = 23.0 + Rng.N(rng) * 0.5;
                if (hourly)
                {
                    for (double h = wake; h < sleep; h += 1.0 + Rng.N(rng) * 0.1) list.Add(d * 24 + h);
                    continue;
                }
                int n = rng.Next(minPerDay, maxPerDay + 1);
                for (int i = 0; i < n; i++)
                {
                    double f = n == 1 ? 0.45 : i / (n - 1.0);
                    double h = wake + (sleep - wake) * f + Rng.N(rng) * 0.6;
                    list.Add(d * 24 + Math.Clamp(h, wake, sleep));
                }
            }
            list.Sort();
            return list;
        }
    }

    public static class Rng
    {
        public static double N(Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
    }
}
