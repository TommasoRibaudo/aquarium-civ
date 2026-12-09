using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>Tester 2026-12-04 (seed 6567): a town stall clipped into a home. Grows 30 seeds through 25 town years and measures each
    /// stall's drawn extent (env STALL_EXTENT "x0,x1,z0,z1" in the stall's frame, front at -z) against every standing lot.</summary>
    [Explicit("probe, tester 2026-12-04 stall by a home")]
    public class StallHomeProbe
    {
        static readonly bool FullRect = Environment.GetEnvironmentVariable("STALL_FULLRECT") == "1";

        /// <summary>SimLayout.MarketStalls (a town with no plaza): an arc on the green's rim, as the view places it.</summary>
        static int Arc(Settlement st, int seed, HashSet<string> seen, float x0, float x1, float z0, float z1)
        {
            Lot market = null;
            foreach (var l in st.Lots) if (l.kind == LotKind.Market && !l.retired) { market = l; break; }
            if (market == null) return 0;
            float gx = st.GreenX, gz = st.GreenZ, a0 = MathF.Atan2(market.z - gz, market.x - gx);
            int clashes = 0;
            for (int k = 0, placed = 0; k < 7 && placed < 3; k++)
            {
                int step = (k + 1) / 2 * (k % 2 == 1 ? 1 : -1);
                float a = a0 + step;
                float px = gx + MathF.Cos(a) * SiteMap.GreenR * 0.74f, pz = gz + MathF.Sin(a) * SiteMap.GreenR * 0.74f;
                int c = SiteMap.CellAt(px, pz);
                if (c < 0 || st.Map.Water(c) || st.Map.lot[c] != 0) continue;
                bool bad = false;
                foreach (var l in st.Lots) if (!l.retired && (l.open || l.kind == LotKind.Well) && MathF.Sqrt((px - l.x) * (px - l.x) + (pz - l.z) * (pz - l.z)) < 0.3f) bad = true;
                if (bad) continue;
                float yaw = MathF.Atan2(gx - px, gz - pz) * 180f / MathF.PI + 180f, r = yaw * MathF.PI / 180f;
                float mid = (0.11f - 0.175f) * 0.5f;
                float fx = px + mid * MathF.Sin(r), fz = pz + mid * MathF.Cos(r);
                if (FullRect)
                {
                    foreach (var l in st.Lots)
                        if (!l.retired && !l.open && l.kind != LotKind.Plaza && l.kind != LotKind.ChurchSquare && SiteMap.RectGap(fx, fz, yaw, 0.3f, 0.285f, l.x, l.z, l.yaw, l.w, l.d) < 0.01f) bad = true;
                    if (bad) continue;
                }
                placed++;
                float mx = (x0 + x1) / 2f, mz = (z0 + z1) / 2f, ycs = MathF.Cos(r), ysn = MathF.Sin(r);
                float cx = px + mx * ycs + mz * ysn, cz = pz - mx * ysn + mz * ycs;
                foreach (var l in st.Lots)
                {
                    if (l.retired || l.open || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                    float g = SiteMap.RectGap(cx, cz, yaw, x1 - x0, z1 - z0, l.x, l.z, l.yaw, l.w, l.d);
                    if (g < 0f && seen.Add($"a{px:0.00},{pz:0.00}-{l.id}")) { clashes++; TestContext.Progress.WriteLine($"seed {seed}: green-rim stall ({px:0.00},{pz:0.00}) into {l.kind} {l.id} by {-g:0.000}"); }
                }
            }
            return clashes;
        }

        [Test]
        public void Sweep()
        {
            var ext = (Environment.GetEnvironmentVariable("STALL_EXTENT") ?? "-0.15,0.17,-0.175,0.245").Split(',');
            float x0 = float.Parse(ext[0], System.Globalization.CultureInfo.InvariantCulture), x1 = float.Parse(ext[1], System.Globalization.CultureInfo.InvariantCulture),
                  z0 = float.Parse(ext[2], System.Globalization.CultureInfo.InvariantCulture), z1 = float.Parse(ext[3], System.Globalization.CultureInfo.InvariantCulture);
            int arcClashes = 0, checks = 0, clashes = 0, arcChecks = 0, plazaClose = 0;
            float worst = 1f, worstPlaza = 1f, signWorst = 1f;
            for (int seed = 1; seed <= 30; seed++)
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                long townAt = -1;
                var seen = new HashSet<string>();
                for (int m = 0; m < 12 * 140; m++)
                {
                    sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady) { sim.AdvanceEra(); if (sim.State.era == Era.Town) townAt = sim.State.month; }
                    if (townAt < 0 || (sim.State.month - townAt) % 12 != 0) continue;
                    if (sim.State.month > townAt + 25 * 12) break;
                    var st = sim.Settlement;
                    var plaza = st.Plaza();
                    if (plaza == null) { arcChecks++; arcClashes += Arc(st, seed, seen, x0, x1, z0, z1); continue; }
                    checks++;
                    foreach (var l in st.Lots)
                    {
                        if (l.retired || l == plaza || l.kind == LotKind.ChurchSquare) continue;
                        float g = SiteMap.RectGap(plaza, l);
                        if (l.open) continue;
                        worstPlaza = Math.Min(worstPlaza, g);
                        if (g < 0.01f - 1e-4f && seen.Add("p" + l.id)) { plazaClose++; TestContext.Progress.WriteLine($"seed {seed} y{(sim.State.month - townAt) / 12}: plaza {g:0.000} from {l.kind} {l.id}"); }
                    }
                    foreach (var tv in st.Lots) // tester 2026-12-04: the tavern's sign over the street (0.075 out, 0.1 wide at most) vs the other lots
                    {
                        if (tv.retired || tv.kind != LotKind.Tavern) continue;
                        tv.Front(out float tfx, out float tfz);
                        float sxc = tv.x + tfx * (tv.d / 2f + 0.0375f), szc = tv.z + tfz * (tv.d / 2f + 0.0375f);
                        foreach (var l in st.Lots)
                        {
                            if (l == tv || l.retired || l.open || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                            float g = SiteMap.RectGap(sxc, szc, tv.yaw, 0.1f, 0.075f, l.x, l.z, l.yaw, l.w, l.d);
                            signWorst = Math.Min(signWorst, g);
                            if (g < 0f && seen.Add($"t{tv.id}-{l.id}")) TestContext.Progress.WriteLine($"seed {seed}: tavern {tv.id}'s sign over {l.kind} {l.id} by {-g:0.000}");
                        }
                    }
                    int n = st.PlazaStallCount(plaza);
                    float r = plaza.yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
                    foreach (var (lx, lz) in TownStalls.PlazaLocalSpots(plaza.w, plaza.d, n))
                    {
                        float ax = plaza.x + lx * cs + lz * sn, az = plaza.z - lx * sn + lz * cs;
                        bool side = TownStalls.IsSide(plaza.w, lx);
                        float ix = side ? -Math.Sign(lx) : 0f, iz = side ? 0f : -1f; // inward, plaza frame
                        float wx = ix * cs + iz * sn, wz = -ix * sn + iz * cs;
                        float yaw = MathF.Atan2(wx, wz) * 180f / MathF.PI + 180f;
                        float yr = yaw * (MathF.PI / 180f), ycs = MathF.Cos(yr), ysn = MathF.Sin(yr);
                        float mx = (x0 + x1) / 2f, mz = (z0 + z1) / 2f;
                        float cx = ax + mx * ycs + mz * ysn, cz = az - mx * ysn + mz * ycs;
                        foreach (var l in st.Lots)
                        {
                            if (l.retired || l.open || l == plaza || l.kind == LotKind.ChurchSquare) continue;
                            float g = SiteMap.RectGap(cx, cz, yaw, x1 - x0, z1 - z0, l.x, l.z, l.yaw, l.w, l.d);
                            worst = Math.Min(worst, g);
                            if (g < 0f && seen.Add($"s{lx:0.00},{lz:0.00}-{l.id}"))
                            {
                                clashes++;
                                TestContext.Progress.WriteLine($"seed {seed} y{(sim.State.month - townAt) / 12}: stall ({ax:0.00},{az:0.00}) into {l.kind} {l.id} by {-g:0.000}");
                            }
                        }
                    }
                }
            }
            TestContext.Progress.WriteLine($"extent {x0},{x1},{z0},{z1}: {checks} plaza checks, {arcChecks} town years without a plaza ({arcClashes} green-rim stall clashes, full-rect rule {(FullRect ? "on" : "off")}); {clashes} stall clashes, worst gap {worst:0.000}; plaza nearest lot {worstPlaza:0.000} ({plazaClose} under 0.01); tavern sign nearest lot {signWorst:0.000}");
        }
    }
}
