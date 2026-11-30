using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #282 phase 2: the rabbits in the box at a phone size. Tracks at the meadow's edge before the first rabbit; the first rabbit's
    /// sign (it hops in, one person points, once); rabbits that follow the sim count (capped), stay on the green and scatter from a
    /// person; the cheats. Screenshots go to Temp/agent/rabbit_*.png.
    /// </summary>
    [Category("RabbitView")]
    public class RabbitViewPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        static void Meadow()
        {
            // green away from the camp's yard, a few spots, then a season so it spreads
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z);
            EcoDebug.SkipSeasons(1);
        }

        /// <summary>#419: the founding pair placed through the jar on the test's meadow, away from the camp (where rabbits used to come
        /// in by themselves), not by the camp as the +N cheat does. The jar is opened by the cheat first.</summary>
        static void PlacePairInMeadow()
        {
            if (!Sim.JarReady(AquariumCiv.Sim.Eco.LifeSpecies.Rabbits)) Sim.DebugJarsReady();
            int best = -1; float bd = float.MaxValue;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!Sim.CanPlaceLife(AquariumCiv.Sim.Eco.LifeSpecies.Rabbits, c)) continue;
                float dx = SiteMap.CXc(c) + 1.6f, dz = SiteMap.CZc(c) - 0.6f, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = c; }
            }
            Assert.GreaterOrEqual(best, 0, "meadow for the pair");
            Assert.IsTrue(Sim.PlaceLife(AquariumCiv.Sim.Eco.LifeSpecies.Rabbits, best), "the pair placed");
            EcoDebug.SkipSeasons(0);
        }

        IEnumerator Fly(BoxView box, float x, float z, float zoomMul)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            rig.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig.minZoom * zoomMul, 0.25f), 0.4f);
            for (int i = 0; i < 200 && rig.IsFlying; i++) yield return null;
            yield return Frames(10);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Tracks_FirstRabbitSign_Herd_Flee_Cheats()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(seed: 4242);
                Assert.IsTrue(Sim.EcologyOn, "a living-land box");
                var box = Object.FindAnyObjectByType<BoxView>();
                var rv = RabbitView.Instance;
                Assert.IsNotNull(rv, "the rabbit view is on the box");
                PeopleView.DebugSetHour(10f);
                yield return Frames(30);
                Assert.IsFalse(rv.TracksShown, "no tracks on a bare box");
                Assert.AreEqual(0, rv.Shown, "no rabbits on a bare box");
                Meadow();
                yield return Frames(30);
                Assert.IsFalse(rv.TracksShown, "a little green is not tracks yet");

                // ---- tracks first (the cheat)
                StringAssert.DoesNotContain("off", EcoDebug.RabbitTracksNow());
                yield return Frames(20);
                Assert.IsTrue(Sim.EcoRabbitTracksSeen, "the sim says tracks");
                Assert.Greater(Sim.EcoRabbitTrackCells.Count, 0, "track cells at the meadow's edge");
                Assert.IsTrue(rv.TracksShown, "the prints are drawn");
                Assert.AreEqual(0, Sim.EcoRabbitCount, "tracks come before the first rabbit");
                Assert.AreEqual(0, rv.Shown, "and no rabbit yet");
                int tc = Sim.EcoRabbitTrackCells[0];
                yield return Fly(box, SiteMap.CXc(tc), SiteMap.CZc(tc), 1.15f);
                yield return Shot("rabbit_01_tracks_close");
                Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                yield return Frames(20);
                yield return Shot("rabbit_02_tracks_default");

                // ---- the first rabbit: its sign plays once, someone points
                var pv = PeopleView.Find();
                PlacePairInMeadow(); // #419: the first rabbits are a placed pair
                bool pointed = false;
                yield return Until(() => rv.SignsPlayed > 0, 10f, "rv.SignsPlayed > 0");
                Assert.AreEqual(1, rv.SignsPlayed, "the sign started");
                Assert.IsFalse(Sim.EcoRabbitArrivalPending, "and it is acknowledged");
                Assert.IsFalse(rv.LastPointer.IsNone, "someone is standing near enough to point");
                float t0 = Time.realtimeSinceStartup; bool shot = false;
                while (Time.realtimeSinceStartup - t0 < 4f)
                {
                    foreach (var a in pv.Activities) if (a.who == rv.LastPointer && a.kind == ActivityKind.Point) pointed = true;
                    if (!shot && Time.realtimeSinceStartup - t0 > 2.5f) { shot = true; yield return Shot("rabbit_03_first_rabbit_pointing"); }
                    yield return null;
                }
                Assert.IsTrue(pointed, "the person nearest the rabbit points");
                yield return Until(() => !rv.SignPlaying, 20f, "!rv.SignPlaying"); // SignSeconds of unscaled time, capped at 0.1 s a frame: a slow Editor stretches it
                Assert.IsFalse(rv.SignPlaying, "the sign ends");
                Assert.AreEqual(2, rv.Shown, "the founding pair is on screen (#419: \"+1\" on an empty box places the pair)");
                Assert.AreEqual(1, rv.SignsPlayed, "once");

                // ---- the herd follows the sim count and stays on the green
                EcoDebug.AddRabbits(4);
                yield return Frames(30);
                Assert.AreEqual(Sim.EcoRabbitsShown(), rv.Shown, "dolls follow the sim");
                Assert.AreEqual(6, rv.Shown, "the pair plus four");
                EcoDebug.AddRabbits(30);
                yield return Frames(30);
                Assert.AreEqual(AquariumCiv.Sim.Eco.RabbitHerd.DefaultCap, Sim.EcoRabbitsShown(), "capped (the visible-animal budget, #710: 8 on the 6 x 6 land)");
                Assert.AreEqual(AquariumCiv.Sim.Eco.RabbitHerd.DefaultCap, rv.Shown, "dolls capped");
                Assert.AreEqual(1, rv.SignsPlayed, "the sign still once");
                pv.timeScale = 6f;
                int off = 0, checks = 0;
                for (int i = 0; i < 400; i++)
                {
                    foreach (int id in rv.Field.Alive)
                        if (rv.TryGetPosition(id, out var p) && !rv.InTransit(id)) { checks++; if (!rv.Field.IsGreenAt(p.x, p.z)) { off++; if (off <= 6) Debug.Log($"[rabbit-green] off green {id} at ({p.x:0.00},{p.z:0.00}) frame {i}: {rv.DebugScare(id)}"); } }
                    yield return null;
                }
                pv.timeScale = 1f;
                // sized for 12 dolls (1000 of 400 frames x 12); the animal budget now shows fewer (#710), so the floor scales with it
                Assert.Greater(checks, 1000 * AquariumCiv.Sim.Eco.RabbitHerd.DefaultCap / 12, "sampled");
                Assert.AreEqual(0, off, "rabbits only stand on green (one hopping over to a new spot may cross a strip of bare earth)");
                int wc = rv.Field.WarrenCell;
                yield return Fly(box, SiteMap.CXc(wc), SiteMap.CZc(wc), 2f);
                yield return Shot("rabbit_04_meadow_closer");
                Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                yield return Frames(30);
                yield return Shot("rabbit_05_meadow_default");

                // ---- they scatter when someone comes close
                int r0 = rv.Field.Alive[0];
                Assert.IsTrue(rv.TryGetPosition(r0, out var at0));
                rv.Scarers.Add(new Vector2(at0.x + 0.15f, at0.z));
                bool fled = false;
                float tf = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - tf < 1.2f)
                {
                    yield return null;
                    if (rv.TryGetAct(r0, out bool f) && f) fled = true;
                }
                rv.TryGetPosition(r0, out var at1);
                float moved = new Vector2(at1.x - at0.x, at1.z - at0.z).magnitude;
                rv.Scarers.Clear();
                Assert.IsTrue(fled, "a rabbit with a person at 0.15 flees");
                Assert.Greater(moved, 0.1f, "and it got away from where it was");
                Assert.IsTrue(rv.Field.IsGreenAt(at1.x, at1.z), "onto green");
                // #400: a person who stays put near a few rabbits: they run to a spot and settle, none bounds on the spot
                for (int k = 1; k < 4 && k < rv.Field.Alive.Count; k++)
                    if (rv.TryGetPosition(rv.Field.Alive[k], out var ak)) rv.Scarers.Add(new Vector2(ak.x - 0.2f, ak.z + 0.1f));
                yield return Frames(240);
                rv.Scarers.Clear();
                yield return Frames(200);
                Assert.AreEqual(0, rv.BoundsInPlace, "no rabbit hopped or bounded on the spot (#395)");
                AssertNoErrors("rabbits");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        /// <summary>The user (2026-11-05): a tap ON a rabbit does nothing to it; a knock on the GLASS close to a rabbit (on screen) makes
        /// it run off, to another part of the meadow, and it stays away; none is lost.</summary>
        /// <summary>#669 (playtest): History replays the land by year; today's rabbits and berries step out of the replay and come back after.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator History_TodaysRabbitsAndBerriesStepOutOfTheReplay()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(seed: 4242);
                Meadow();
                PlacePairInMeadow();
                yield return Frames(30);
                Assert.IsNotNull(RabbitView.Instance, "rabbits live in the box");
                TimeLapseView.DebugOpen();
                yield return Frames(10);
                TimeLapseView.DebugSeek(0f); // back in time: they step out (tester run 1: at the timeline's end the box is today's, they stay)
                yield return Frames(10);
                Assert.IsNull(RabbitView.Instance, "no rabbit view in the replay");
                Assert.IsNull(BushView.Instance, "no berries in the replay");
                TimeLapseView.DebugSeek(TimeLapseView.Find().Lapse.EndPosition);
                yield return Frames(10);
                Assert.IsNotNull(RabbitView.Instance, "at the timeline's end: today's rabbits");
                Assert.IsNotNull(BushView.Instance, "at the timeline's end: today's berries");
                TimeLapseView.DebugClose();
                yield return Frames(10);
                Assert.IsNotNull(RabbitView.Instance, "back in the live box");
                Assert.IsNotNull(BushView.Instance);
                CloseSlice();
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Touch_TapOnARabbitDoesNothing_AKnockOnTheGlassNearItSendsItOff()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(seed: 4242);
                var box = Object.FindAnyObjectByType<BoxView>();
                var rv = RabbitView.Instance;
                var care = CareView.Instance;
                PeopleView.DebugSetHour(11f);
                Meadow();
                PlacePairInMeadow();
                EcoDebug.AddRabbits(4);
                yield return Frames(30);
                yield return Until(() => rv.SignsPlayed > 0, 10f, "rv.SignsPlayed > 0");
                yield return WaitAtMost(() => !rv.SignPlaying, 10f);
                // #424: the arrival's people (a kid runs over, two or three watch) go back to their day before the knock
                yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 15f);
                yield return new WaitForSecondsRealtime(5f);
                // and the camera has glided back from the arrival's lean (a stale knock spot misses the rabbit)
                { var camT = Camera.main.transform; var last = camT.position; float still = 0f, waited = 0f;
                  while (still < 1f && waited < 20f) { yield return null; float d = Time.unscaledDeltaTime; waited += d; still = (camT.position - last).sqrMagnitude < 1e-8f ? still + d : 0f; last = camT.position; } }
                yield return Frames(30);
                int shown = rv.Shown;
                // a rabbit with glass beside it on screen: a knock spot a few fingertips off, on glass, with no rabbit under the finger and
                // nothing there that opens a card (pieces and people are a card's, before the knock)
                int r0 = -1; Vector2 onRabbit = default, knockAt = default;
                var shaping = ShapingView.Instance;
                var folk = new System.Collections.Generic.List<PersonRef>(); var folkX = new System.Collections.Generic.List<float>(); var folkZ = new System.Collections.Generic.List<float>();
                PeopleView.Find().StandingNow(folk, folkX, folkZ);
                bool Clean(Vector2 k)
                {
                    if (k.x < 0 || k.y < 0 || k.x > Screen.width || k.y > Screen.height || UiInput.Over(k) || !care.GlassAt(k)) return false;
                    foreach (int other in rv.Field.Alive)
                        if (rv.TryGetPosition(other, out var q) && ((Vector2)Camera.main.WorldToScreenPoint(box.transform.TransformPoint(q)) - k).magnitude < RabbitView.OnRabbitScreen * Screen.height * 1.5f) return false;
                    if (shaping == null || !shaping.GroundPoint(k, out float gx, out float gz)) return false;
                    foreach (var pc in box.layout.pieces) if (new Vector2(pc.x - gx, pc.z - gz).magnitude < 0.45f) return false;
                    // #419: the pair now lives nearer the people; a tap on (or by) a person opens their card instead of knocking
                    for (int i = 0; i < folkX.Count; i++) if (new Vector2(folkX[i] - gx, folkZ[i] - gz).magnitude < 1.0f) return false; // a crowd card picks wide
                    return true;
                }
                foreach (int id in rv.Field.Alive)
                {
                    if (!rv.TryGetPosition(id, out var p)) continue;
                    var sp = (Vector2)Camera.main.WorldToScreenPoint(box.transform.TransformPoint(p));
                    bool byFolk = false; // the tap ON the rabbit must not land on a person (their card would open and take the knock)
                    for (int i = 0; i < folkX.Count; i++) if (new Vector2(folkX[i] - p.x, folkZ[i] - p.z).magnitude < 0.45f) byFolk = true;
                    if (byFolk) continue;
                    foreach (float f in new[] { 0.05f, 0.07f, 0.09f })
                        for (int dIx = 0; dIx < 8 && r0 < 0; dIx++)
                        {
                            float ang = dIx * Mathf.PI / 4f;
                            var k = sp + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * f * Screen.height;
                            if (Clean(k)) { r0 = id; onRabbit = sp; knockAt = k; }
                        }
                    if (r0 >= 0) break;
                }
                Assert.GreaterOrEqual(r0, 0, "a rabbit with glass beside it on screen");
                Assert.IsTrue(rv.TryGetPosition(r0, out var at0));
                Debug.Log($"[rabbit-knock] rabbit {r0} at ({at0.x:0.00},{at0.z:0.00}) screen {onRabbit}, knock at {knockAt}, glass on the rabbit {care.GlassAt(onRabbit)}");

                // 1. a tap right on the rabbit does nothing to it (even through the glass)
                yield return TapAt(onRabbit);
                yield return new WaitForSecondsRealtime(0.6f);
                Assert.IsFalse(rv.IsStartled(r0), "a tap on the rabbit does not startle it");
                yield return new WaitForSecondsRealtime(1.5f); // the knock's count settles (no double tap with the next one)
                // #419: the pair lives nearer the people now; a tap on the rabbit through open air can pick a person (a card opens, which
                // is not a startle). Close it as a player would before knocking; the card would take the knock.
                var cards = PersonCardView.Instance;
                bool cardAfterTap = cards != null && (cards.AnyOpen || cards.BuildingOpen);
                if (cardAfterTap) { if (cards.IsOpen) cards.Close(); if (cards.CrowdOpen) cards.CloseCrowd(); if (cards.BuildingOpen) cards.CloseBuilding(); yield return new WaitForSecondsRealtime(0.8f); }
                Debug.Log($"[rabbit-knock] card after the tap on the rabbit: {cardAfterTap}");

                // 2. a knock on the glass beside it: it freezes, then runs off, and stays away
                Assert.IsTrue(rv.TryGetPosition(r0, out at0));
                int knocks0 = GlassVoice.Instance != null ? GlassVoice.Instance.Knocks : -1;
                float nearestOther = float.MaxValue;
                foreach (int id in rv.Field.Alive)
                    if (rv.TryGetPosition(id, out var q)) nearestOther = Mathf.Min(nearestOther, ((Vector2)Camera.main.WorldToScreenPoint(box.transform.TransformPoint(q)) - knockAt).magnitude);
                { var h = GameHud.Instance; Debug.Log($"[rabbit-knock] before: clean {h.CleanMode} hand {h.Hand} cam {h.CameraMode} sheet {h.SheetOpen} visible {h.IsVisible} moment {(MomentPlayer.Instance != null && MomentPlayer.Instance.Playing)} glass {care.GlassAt(knockAt)} arrivals {LifeArrivalView.Instance?.Status()} sign {rv.SignPlaying} dropping {rv.Dropping} scare {rv.DebugScare(r0)} glassvoice {GlassVoice.Instance != null}"); }
                yield return TapAt(knockAt);
                yield return new WaitForSecondsRealtime(0.15f);
                Debug.Log($"[rabbit-knock] knocks {knocks0} -> {(GlassVoice.Instance != null ? GlassVoice.Instance.Knocks : -1)} (counts when the taps stop), taps {GlassVoice.Instance?.LastTaps}, nearest rabbit to the knock {nearestOther:0} px, card open {PersonCardView.Instance != null && (PersonCardView.Instance.AnyOpen || PersonCardView.Instance.BuildingOpen)}, fleeing {(rv.TryGetAct(r0, out bool flx) && flx)}");
                if (!(rv.TryGetAct(r0, out bool fl0) && fl0))
                {
                    yield return new WaitForSecondsRealtime(0.8f);
                    var cardsNow = PersonCardView.Instance;
                    Debug.Log($"[rabbit-knock] after 0.95 s: knocks {GlassVoice.Instance?.Knocks} taps {GlassVoice.Instance?.LastTaps} card {cardsNow != null && (cardsNow.AnyOpen || cardsNow.BuildingOpen)} crowd {cardsNow != null && cardsNow.CrowdOpen} dolls in reach: {rv.DebugKnockReach(knockAt)}");
                }
                Assert.IsTrue(rv.TryGetAct(r0, out bool fl) && fl, "the knock beside it startles the rabbit");
                for (int k = 0; k < 10; k++) { yield return new WaitForSecondsRealtime(0.5f); rv.TryGetPosition(r0, out var pk); Debug.Log($"[rabbit-knock] {0.15f + 0.5f * (k + 1):0.0}s at ({pk.x:0.00},{pk.z:0.00}) {new Vector2(pk.x - at0.x, pk.z - at0.z).magnitude:0.00} from start: {rv.DebugScare(r0)}"); }
                // a far meadow is a longer run: let it get there (bounded) before asking where it stands
                for (float w = 0f; w < 6f && rv.TryGetAct(r0, out bool still) && still; w += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(rv.TryGetPosition(r0, out var end), "still there");
                Assert.AreEqual(shown, rv.Shown, "a knock removes nobody");
                Assert.Greater(new Vector2(end.x - at0.x, end.z - at0.z).magnitude, 0.5f, "it ran to another part of the meadow");
                Assert.IsTrue(rv.Field.IsGreenAt(end.x, end.z), "and stands on green");
                yield return new WaitForSecondsRealtime(5f);
                rv.TryGetPosition(r0, out var later);
                Assert.Greater(new Vector2(later.x - at0.x, later.z - at0.z).magnitude, 0.4f, "and it does not drift back");
                AssertNoErrors("rabbit knock");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        /// <summary>#665: the tracks don't stop after the first prints: a year after the pair, with the first tracks long gone, fresh
        /// trails show where the rabbits hop, never more than the cap, in summer and in winter (more on the snow).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator LiveTracks_KeepComingWhileRabbitsLive_NeverAboveTheCap()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(1179, 2556, seed: 4242);
                var rv = RabbitView.Instance;
                var pv = PeopleView.Find();
                var box = Object.FindAnyObjectByType<BoxView>();
                PeopleView.DebugSetHour(11f);
                Meadow();
                PlacePairInMeadow();
                EcoDebug.AddRabbits(4);
                yield return Frames(30);
                yield return Until(() => rv.SignsPlayed > 0, 10f, "rv.SignsPlayed > 0");
                yield return WaitAtMost(() => !rv.SignPlaying, 20f);
                EcoDebug.SkipSeasons(4);   // a year on
                yield return Frames(30);
                Assert.Greater(Sim.EcoRabbitCount, 0, "rabbits still live");
                Assert.AreEqual(0, Sim.EcoRabbitTrackCells.Count, "the first tracks are long gone");
                foreach (var want in new[] { AquariumCiv.Life.Season.Summer, AquariumCiv.Life.Season.Winter })
                {
                    for (int i = 0; i < 6 && AquariumCiv.Life.LifeClock.SeasonOf(pv.Now.day) != want; i++) { EcoDebug.SkipToNextSeason(); yield return Frames(20); }
                    Assert.AreEqual(want, AquariumCiv.Life.LifeClock.SeasonOf(pv.Now.day), "reached " + want);
                    int most = 0;
                    for (float h = 7f; h <= 19f; h += 1.5f)
                    {
                        PeopleView.DebugSetHour(h);
                        yield return Frames(4);
                        Assert.LessOrEqual(rv.LiveTrails, RabbitView.LiveTrailsMax, $"never above the cap ({want}, {h:0.0} h)");
                        most = Mathf.Max(most, rv.LiveTrails);
                    }
                    Debug.Log($"[tracks] {want}: up to {most} living trails, rabbits {Sim.EcoRabbitCount}");
                    Assert.Greater(most, 0, $"fresh tracks a year after the pair ({want})");
                    // the shot: at an hour with trails, the default view and close on one
                    for (float h = 9f; h <= 19f && rv.LiveTrails == 0; h += 1f) { PeopleView.DebugSetHour(h); yield return Frames(4); }
                    Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                    yield return Frames(20);
                    string tag = want == AquariumCiv.Life.Season.Winter ? "winter" : "summer";
                    yield return Shot($"night/665_{tag}_default");
                    if (rv.LiveTrailSpots.Count > 0)
                    {
                        var at = rv.LiveTrailSpots[rv.LiveTrailSpots.Count - 1];
                        yield return Fly(box, at.x, at.y, 1.15f);
                        yield return Shot($"night/665_{tag}_close");
                        Camera.main.GetComponent<BoxCamera>().zoom = 1f;
                        yield return Frames(10);
                    }
                }
                // the slots alone: at most the cap at any hour, over a long run, and stateless
                var slots = new System.Collections.Generic.List<long>();
                for (double t = 0; t < 24 * 400; t += 5.5)
                {
                    RabbitView.LiveTrailSlots(t, 4242u, slots);
                    Assert.LessOrEqual(slots.Count, RabbitView.LiveTrailsMax);
                }
                AssertNoErrors("living tracks");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Herd_AtSmallPhone_Reads()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(1080, 1920, seed: 4242);
                var rv = RabbitView.Instance;
                PeopleView.DebugSetHour(11f);
                Meadow();
                PlacePairInMeadow();
                EcoDebug.AddRabbits(4);
                yield return Frames(30);
                yield return Until(() => rv.SignsPlayed > 0, 10f, "rv.SignsPlayed > 0");
                yield return WaitAtMost(() => !rv.SignPlaying, 10f);
                yield return new WaitForSecondsRealtime(2f);
                Assert.AreEqual(6, rv.Shown);
                yield return Shot("rabbit_06_herd_1080");
                // close up, next to a person if one is near: the look and the size against the people
                var box = Object.FindAnyObjectByType<BoxView>();
                int r0 = rv.Field.Alive[0];
                Assert.IsTrue(rv.TryGetPosition(r0, out var at0));
                yield return Fly(box, at0.x, at0.z, 1f);
                yield return Shot("rabbit_07_close_a");
                yield return new WaitForSecondsRealtime(1.3f);
                yield return Shot("rabbit_08_close_b");
                rv.TryGetPosition(r0, out at0);
                rv.Scarers.Add(new Vector2(at0.x + 0.2f, at0.z));
                yield return new WaitForSecondsRealtime(0.15f);
                yield return Shot("rabbit_09_startled");
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Shot("rabbit_10_bolting");
                rv.Scarers.Clear();
                AssertNoErrors("small phone");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }
    }
}
