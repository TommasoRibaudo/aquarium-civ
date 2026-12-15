using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #989: the playtest-1 batch-2 camp beats that still matter, out of the explicit Playtest1BPlaythrough. A camp played as on the phone,
    /// watched for a view day (nothing forced, no replans pushed): whoever goes to bed stays in and out of sight until morning (#696), and
    /// no crowd of walkers turns round together (#697). The deer cheat sends a deer straight across the camp: it goes round the fire (#699).
    /// </summary>
    [Category("CampWatch")]
    public class CampWatchPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        [UnityTest, Timeout(900000)]
        public IEnumerator ACampDayAndNight_SleepersStayIn_NoCrowdTurnsBack()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, 1234);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(12f);
            yield return Frames(5);
            var asleep = new HashSet<int>(); var hidden = new HashSet<int>();
            var prev = new Dictionary<int, PersonActivity>();
            string gotUp = null, shown = null, turned = null;
            int slept = 0, worst = 0, walkers = 0;
            yield return WatchDays(1f, pv =>
            {
                float h = pv.Now.hour;
                bool night = h >= 12f || h < 4.5f; // from bedtime till the early risers
                if (!night) { asleep.Clear(); hidden.Clear(); }
                bool caption = ShowMeDirector.Instance != null && ShowMeDirector.Instance.CaptionUp;
                int rev = 0, mov = 0;
                foreach (var a in pv.Activities)
                {
                    int k = a.who.Key;
                    bool inBed = a.kind == ActivityKind.Sleep && !a.moving;
                    if (night && inBed && asleep.Add(k)) slept++;
                    else if (night && !inBed && asleep.Contains(k) && gotUp == null) gotUp = $"person {k} got up ({a.kind}, moving {a.moving}) at {pv.Now} after going to bed";
                    if (inBed && !pv.TryGetDollTop(a.who, out _)) hidden.Add(k);
                    else if (inBed && hidden.Contains(k) && !caption && shown == null) shown = $"person {k} in bed is drawn again at {pv.Now} ({a.place.kind})";
                    // #697: a walker whose plan still runs, turned round to somewhere else
                    if (a.moving) mov++;
                    if (h >= 7f && h < 19.5f && prev.TryGetValue(k, out var b) && b.moving && !b.enRoute && !a.enRoute && b.end > h + 0.02f && !(a.moving && a.place == b.place)) rev++;
                    prev[k] = a;
                }
                walkers = Mathf.Max(walkers, mov); worst = Mathf.Max(worst, rev);
                if (rev >= 3 && turned == null) turned = $"{rev} walkers turned round in one frame at {pv.Now}";
                return true;
            });
            Debug.Log($"[camp watch] {slept} went to bed, most walkers at once {walkers}, most turning in one frame {worst}");
            Assert.IsNull(gotUp, "nobody comes out at night");
            Assert.IsNull(shown, "a sleeper stays out of sight");
            Assert.IsNull(turned, "no crowd turns back");
            AssertNoErrors("a camp day and night");
        }

        /// <summary>#699: the cheat walks a deer from 1.3 u west of the fire to 1.3 u east, straight at it; the deer goes round (its shy
        /// distance) and gets to the far side.</summary>
        [UnityTest, Timeout(600000), Explicit("flaky: moved out of the hand-run Playtest1B play-through (#989); the deer won't place in its setup (#888)")]
        public IEnumerator DeerAcrossTheCamp_GoesRoundTheFire()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(10f);
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) EcoDebug.MistBig(x, z);
            Debug.Log("[camp watch] " + EcoDebug.OpenCampGate());
            for (int i = 0; i < 12 && Sim.State.era != Era.Camp; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
            Sim.MarkFirstWildWoodSeen();
            if (!Sim.StockSetDown) Sim.SetDownStock();
            Sim.DebugFireStage(2);
            Object.FindAnyObjectByType<BoxView>().Rebuild();
            yield return Frames(20);
            Sim.DebugJarsReady();
            Assert.GreaterOrEqual(Sim.DebugPlaceNearCamp(LifeSpecies.Deer), 0, "the deer placed");
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 30f);
            var dv = DeerView.Instance;
            Assert.IsNotNull(dv, "the deer view");
            yield return Until(() => { var l = new List<Vector3>(); dv.WorldPositions(l); return l.Count > 0; }, 20f, "deer are shown");
            float cx = Sim.EcoGround.campX, cz = Sim.EcoGround.campZ;
            Assert.IsTrue(dv.DebugAcrossTheFire(cx, cz), "a deer sets off across the camp");
            int id = -1; float bestD = float.MaxValue;
            for (int i = 0; i < 24; i++)
                if (dv.TryGetDeerById(i, out var p)) { float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(cx - 1.3f, cz)); if (d < bestD) { bestD = d; id = i; } }
            Assert.GreaterOrEqual(id, 0, "the crossing deer is found by id");
            Assert.Less(bestD, 0.3f, "and it stands where the cheat put it");
            float minD = float.MaxValue, maxX = float.MinValue;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 60f)
            {
                yield return null;
                if (!dv.TryGetDeerById(id, out var p)) continue;
                minD = Mathf.Min(minD, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(cx, cz)));
                maxX = Mathf.Max(maxX, p.x - cx);
                if (p.x - cx > 1.0f && Mathf.Abs(p.z - cz) < 1.4f) break; // out the far side
            }
            Debug.Log($"[camp watch] deer {id}: nearest the fire {minD:0.00} u, furthest east {maxX:0.00} u");
            Assert.Greater(minD, 0.6f, "the deer goes round the fire, never through it");
            Assert.Greater(maxX, 0.5f, "and gets to the far side (not stuck at the ring)");
            AssertNoErrors("deer by the camp");
        }
    }
}
