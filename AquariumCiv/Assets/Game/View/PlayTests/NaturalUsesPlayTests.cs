// 2026-11-24 (the user: "I just want the ones that are not happening to happen naturally and organically"). #989 (owner 2026-12-14: tests
// watch life, they don't force it): no use is required any more. With natural uses on and the box played as on the phone:
// - CampNatural (category NaturalUses): a lived-in summer camp with a grown dog, a pup and rabbits near, two view days.
// - VillageNatural (category NaturalUses): a village, two view days.
// Both log every use started per view day (the census) and assert only that nobody walks on the spot and nothing errors.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("NaturalUses")]
    public class NaturalUses : PlayTestBase
    {
        static string Census(PeopleView pv) => string.Join(", ", pv.Camp.Started.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} x{kv.Value}"));

        /// <summary>#989: watch <paramref name="days"/> view days as played (natural life, nothing forced) and log the census of the uses that
        /// started, per day and at the end, with the "why not" counts. Asserts only what a player sees: nobody walks on the spot (a doll drawn
        /// walking that doesn't move for 20 s), and no errors. Which uses appeared is logged, never required.</summary>
        IEnumerator Watch(PeopleView pv, string tag, float days)
        {
            var last = new Dictionary<int, (Vector2 at, float since)>();
            var stuck = new List<string>();
            long day0 = pv.Now.day; long dayWas = day0;
            yield return WatchDays(days, v =>
            {
                if (v.Now.day != dayWas) { dayWas = v.Now.day; Debug.Log($"[natural {tag}] day {dayWas - day0} ({LifeClock.SeasonOf(v.Now.day)}): {Census(v)}"); }
                foreach (var a in v.Activities)
                {
                    if (!v.IsWalking(a.who) || !v.TryGetDollPosition(a.who, out var p)) { last.Remove(a.who.Key); continue; }
                    if (!last.TryGetValue(a.who.Key, out var l) || (p - l.at).magnitude > 0.02f) { last[a.who.Key] = (p, Time.realtimeSinceStartup); continue; }
                    if (Time.realtimeSinceStartup - l.since > 20f && stuck.Count < 6) { stuck.Add($"{v.Now} {v.Describe(a)} [{a.who.Key} {a.kind}] at {p}"); last[a.who.Key] = (p, float.MaxValue / 2f); }
                }
                return true;
            });
            Debug.Log($"[natural {tag}] census after {days} view days: {Census(pv)}");
            Debug.Log($"[natural {tag}] why not: " + string.Join(" | ", pv.Camp.WhyNot.OrderByDescending(kv => kv.Value).Take(30).Select(kv => $"{kv.Key} x{kv.Value}")));
            Assert.IsEmpty(stuck, "walking on the spot for 20 s: " + string.Join(" || ", stuck));
            AssertNoErrors("natural " + tag);
        }

        /// <summary>A lived-in summer camp with a grown dog, a pup and rabbits near, played as on the phone for two view days. The census logs
        /// the dog's hunt, the dog in the sun, the moths, the path race and the path chat when they come (#989: watched, not required).</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator CampNatural_TwoDaysWatched_UsesLogged_NobodyStuck()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[natural camp] " + CampCheats.StageCamp(8f, 4, onlyCheats: false));
            Debug.Log("[natural camp] " + CampCheats.ToSeason(Season.Summer));
            CampLife.OnlyCheats = false; HeldMomentLean.Enabled = true; CampFrameView.Auto = true; EveningTalkView.AutoStart = true;
            yield return Frames(5);
            PeopleView.DebugSetHour(8f);
            Debug.Log("[natural camp] " + CampCheats.GrownDogNow());
            Debug.Log("[natural camp] " + CampCheats.PupNow());
            var pv = PeopleView.Find();
            Debug.Log("[natural camp] " + pv.Camp.ThicketReady());
            yield return Frames(10);
            yield return Watch(pv, "camp", 2f);
            CloseSlice();
        }

        /// <summary>2026-11-24 (tester: two village kids at play fused into one body; two story listeners 0.008 u apart): through a village evening
        /// at play speed, no two settled people stay closer than 0.03 u for half a second.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Village_NobodyStandsInsideAnybody()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[apart] " + CampCheats.StageVillage(15.5f, false, 6, onlyCheats: false));
            yield return Frames(10);
            var pv = PeopleView.Find();
            pv.timeScale = 1f;
            var close = new Dictionary<(int, int), float>();
            var worst = new List<string>();
            float t0 = Time.realtimeSinceStartup;
            while (pv.Now.hour < 19f && Time.realtimeSinceStartup - t0 < 600f)
            {
                yield return null;
                var pts = new List<(int k, Vector2 p, string what)>();
                foreach (var a in pv.Activities)
                {
                    if (a.moving || pv.IsWalking(a.who) || a.kind == ActivityKind.Sleep || pv.Planner.StageOf(a.who) == LifeStage.Baby) continue;
                    if (pv.TryGetDollPosition(a.who, out var q)) pts.Add((a.who.Key, q, pv.Describe(a) + $" [{a.who.Key} {a.kind} {pv.DebugSpotOf(a.who)}]")); // #791: where each spot came from
                }
                var seenNow = new HashSet<(int, int)>();
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 1; j < pts.Count; j++)
                    {
                        if ((pts[i].p - pts[j].p).magnitude >= 0.03f) continue;
                        var key = (Mathf.Min(pts[i].k, pts[j].k), Mathf.Max(pts[i].k, pts[j].k));
                        seenNow.Add(key);
                        close[key] = (close.TryGetValue(key, out float f) ? f : 0f) + Time.deltaTime;
                        if (close[key] >= 0.5f && worst.Count < 8) { worst.Add($"{pv.Now} {pts[i].what} | {pts[j].what}"); close[key] = -999f; }
                    }
                foreach (var k in new List<(int, int)>(close.Keys)) if (!seenNow.Contains(k) && close[k] > 0f) close[k] = 0f;
            }
            Debug.Log("[apart] " + (worst.Count == 0 ? "nobody inside anybody" : string.Join(" || ", worst)));
            CloseSlice();
            Assert.IsEmpty(worst, "two people inside each other for half a second: " + string.Join(" || ", worst));
        }

        /// <summary>A village played as on the phone for two view days. The census logs the lamplighter's round and the doorstep sit when they
        /// come (#989: watched, not required).</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator VillageNatural_TwoDaysWatched_UsesLogged_NobodyStuck()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, 4242, 750, 1334);
            PeopleView.DebugSetHour(14f);
            yield return Frames(10);
            yield return Watch(PeopleView.Find(), "village", 2f);
            CloseSlice();
        }
    }
}
