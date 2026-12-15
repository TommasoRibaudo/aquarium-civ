using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #656/#677 (the user, 2026-11-14), the view: the founders walk in with a basket of food and a bundle of sticks and set them down
    /// at the camp spot (the stock shows only from then); no fire before the first bush, a small fire of dry grass and twigs, the log
    /// fire from the first wild wood (a moment played once); tinder runs and the deadfall read as grass, twigs and fallen branches; hunger
    /// is a look at the sky. Shots to Temp/agent/night/newstart_*.png.
    /// </summary>
    [Category("NewStart")]
    public class NewStartPlayTests : PlayTestBase
    {
        static string Dir => Shots + "night/";
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static NewStartView View => NewStartView.Instance;
        static FirstRunView Run => FirstRunView.Instance;
        static BoxCamera Cam => Camera.main.GetComponent<BoxCamera>();

        static IEnumerator Png(string name)
        {
            Directory.CreateDirectory(Dir);
            // the camera glides home after a lean or a placed-life arrival: hold the shot's view for a moment, then take it
            if (lookSet) for (int i = 0; i < 12; i++) { Look(lookAt, lookZoom, lookPitch); yield return null; }
            yield return Shot("night/" + name);
            lookSet = false;
        }
        static bool lookSet; static Vector3 lookAt; static float lookZoom, lookPitch;

        static void Look(Vector3 world, float zoom, float pitch = 52f)
        {
            lookSet = true; lookAt = world; lookZoom = zoom; lookPitch = pitch;
            var rig = Cam;
            rig.CancelFlight();
            rig.target = world; rig.zoom = zoom; rig.pitch = pitch;
            rig.Apply();
        }

        static Vector3 World(float x, float z)
        {
            var box = Object.FindAnyObjectByType<BoxView>();
            return box.transform.TransformPoint(box.land.OnGround(x, z));
        }

        static Vector3 FireWorld()
        {
            PeopleView.Find().Planner.FirePoint(out float fx, out float fz);
            return World(fx, fz);
        }

        static Vector3 Doll(PersonRef who)
        {
            var pv = PeopleView.Find();
            return pv.TryGetDollTransform(who, out var t) ? t.position : FireWorld();
        }

        static int FireVariant()
        {
            var box = Object.FindAnyObjectByType<BoxView>();
            foreach (var p in box.layout.pieces) if (p.kind == PieceKind.Fire && p.era == Era.Camp) return p.variant;
            return -1; // no fire drawn
        }

        static StashProps Stash => Object.FindAnyObjectByType<StashProps>();

        IEnumerator OpenNewBox(int seed)
        {
            UseLivingLand();
            yield return OpenSlice(seed: seed);
            Assert.IsTrue(Sim.NewStartOn, "a new living-land box begins with the carried stock");
            Assert.IsNotNull(View, "the new start's view is up");
        }

        // ------------------------------------------------------------------ the set-down
        [UnityTest, Timeout(300000)]
        public IEnumerator TheArrival_SetsTheStockDown_ThePileShowsOnlyThen()
        {
            yield return OpenNewBox(656);
            Assert.IsTrue(Sim.StockSetDown, "a test that skips the first run has its stock set down at once");
            yield return Frames(10);
            Assert.IsTrue(Stash.Visible && Stash.CarriedShown, "set down: the pile with the basket and the bundle beside it");

            string r = NewStartView.DebugArrivalAgain();
            Debug.Log("[newstart] " + r);
            yield return Frames(5);
            Assert.IsFalse(Sim.StockSetDown, "the basket and the bundle are carried again");
            Assert.IsTrue(View.ArrivalPlaying, "the founders walk in");
            yield return Frames(5);
            Assert.IsFalse(Stash.Visible, "no stock shows before the set-down");
            var huts = Sim.State.buildings.Where(b => b.type == BuildingType.Hut).Select(b => b.id).ToList();
            Assert.IsNotEmpty(huts, "the founders have a tent to raise");
            foreach (int h in huts) Assert.Less(SimLayout.BuildingGrow(h), 0.1f, "sign-off 2026-11-14: no tent stands before the set-down");
            int raisedBefore = CampView.Instance.FounderRaisings;
            var props = View.HeldPeople.Select(w => View.Holds(w, out var k) ? k : PropKind.None).ToList();
            Assert.Contains(PropKind.FoodBasket, props, "one carries the basket of food");
            Assert.Contains(PropKind.StickBundle, props, "one carries the bundle of sticks");

            yield return Until(() => Sim.StockSetDown, 45f, "Sim.StockSetDown");
            Assert.IsTrue(Sim.StockSetDown, "the walk-in ends with the set-down");
            yield return Frames(5);
            Assert.IsTrue(Stash.Visible && Stash.CarriedShown, "from the set-down: the pile, the basket and the bundle");
            yield return Until(() => !View.ArrivalPlaying, 10f, "!View.ArrivalPlaying");
            Assert.IsFalse(View.ArrivalPlaying, "then they go about their day");
            Assert.Greater(CampView.Instance.FounderRaisings, raisedBefore, "after the set-down the founders raise their tent");
            yield return Until(() => huts.All(h => SimLayout.BuildingGrow(h) >= 1f), 60f, "huts.All(h => SimLayout.BuildingGrow(h) >= 1f)");
            Debug.Log($"[newstart] tents: started {CampView.Instance.RaisingsStarted}, gave up {CampView.Instance.GaveUp}");
            foreach (int h in huts) Assert.AreEqual(1f, SimLayout.BuildingGrow(h), 1e-3f, "then it stands");
            StringAssert.DoesNotContain("wood", View.LastLine.ToLowerInvariant(), "the sticks are never called wood");
            AssertNoErrors("the arrival");
        }

        // ------------------------------------------------------------------ the fire
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFire_None_GrassAndTwigs_Logs()
        {
            yield return OpenNewBox(677);
            yield return Frames(20);
            Assert.AreEqual(CampFireStage.None, Sim.FireStage, "a fresh barren box: nothing to burn yet");
            Assert.AreEqual(-1, FireVariant(), "no fire is drawn before the first bush");

            EcoDebug.FirstBushNow();
            yield return Frames(20);
            Assert.AreEqual(CampFireStage.GrassAndTwig, Sim.FireStage, "the first bush: dry grass and twigs to burn");
            Assert.AreEqual(SimLayout.GrassFireVariant, FireVariant(), "the box draws the small grass-and-twig fire");
            PeopleView.DebugSetHour(12f);
            yield return new WaitForSecondsRealtime(2f);
            Look(FireWorld(), 0.22f, 40f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Png("newstart_04_grass_fire_day");
            PeopleView.DebugSetHour(19.4f);
            yield return new WaitForSecondsRealtime(2.5f);
            Look(FireWorld(), 0.22f, 40f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Png("newstart_05_grass_fire_dusk");

            Sim.DebugFireStage(2);
            Object.FindAnyObjectByType<BoxView>().Refresh();
            yield return Frames(20);
            Assert.AreEqual(0, FireVariant(), "the log fire");
            Sim.DebugFireStage(-1);
            yield return Frames(20);
            Assert.AreEqual(SimLayout.GrassFireVariant, FireVariant(), "back to what the land lets burn");
            AssertNoErrors("the fire stages");
        }

        // ------------------------------------------------------------------ the first wild wood
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFirstWildWood_PlaysOnce_ThenTheLogFire()
        {
            yield return OpenNewBox(4677);
            EcoDebug.FirstBushNow();
            PeopleView.DebugSetHour(10.5f);
            yield return new WaitForSecondsRealtime(2f);
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 15f); // the bushes' arrival and its lean are over
            yield return new WaitForSecondsRealtime(6f);
            Assert.AreEqual(SimLayout.GrassFireVariant, FireVariant());
            string r = NewStartView.DebugFirstWildWoodNow();
            Debug.Log("[newstart] " + r);
            Assert.IsTrue(Sim.FirstWildWoodReached, r);
            yield return Until(() => View.FirstWoodPlaying, 5f, "View.FirstWoodPlaying");
            Assert.IsTrue(View.FirstWoodPlaying, "the first logs are carried home, watched");
            Assert.AreEqual(SimLayout.GrassFireVariant, FireVariant(), "the grass fire burns till the logs are on the pile");
            Assert.IsTrue(StashProps.HoldLogs, "the pile holds its logs back till they are set on it");
            var carriers = View.HeldPeople.ToList();
            Debug.Log($"[newstart] {carriers.Count} fetch the first logs"); // #989: how many is not pinned
            Assert.Greater(carriers.Count, 0, "someone fetches them");
            // the shot of the carry home: once a log is on a shoulder
            yield return Until(() => carriers.Any(w => View.Holds(w, out var k) && k == PropKind.Log), 30f, "carriers.Any(w => View.Holds(w, out var k) && k == PropKind.Log)");
            yield return new WaitForSecondsRealtime(1.2f);
            Look(Doll(carriers[0]), 0.3f);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Png("newstart_08_first_wood_beat");
            yield return Until(() => !View.FirstWoodPlaying, 45f, "!View.FirstWoodPlaying");
            Assert.IsFalse(View.FirstWoodPlaying, "the beat is short");
            Assert.AreEqual(1, View.FirstWoodPlayed, "once");
            Assert.IsFalse(Sim.FirstWildWoodPending, "seen");
            Assert.IsFalse(StashProps.HoldLogs);
            yield return Frames(10);
            Assert.AreEqual(0, FireVariant(), "the fire is built up as a log fire");
            Assert.That(Stash.LogsShown, Is.GreaterThan(0), "the first logs lie on the pile");
            Assert.IsTrue(Stash.CarriedShown, "the bundle of sticks is kept beside them");
            Look(FireWorld(), 0.24f, 40f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Png("newstart_09_log_fire_after");
            if (Stash.TryGetCarried(1, out var bundle)) Look(bundle, 0.16f, 50f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Png("newstart_10_pile_bundle_logs");
            yield return new WaitForSecondsRealtime(4f);
            Assert.AreEqual(1, View.FirstWoodPlayed, "never again");
            AssertNoErrors("the first wild wood");
        }

        // ------------------------------------------------------------------ the runs and hunger
        /// <summary>#989: the new start's small runs, watched as played (nothing forced, no deadlines). Half a view day on the grass fire with
        /// an empty basket (tinder runs, a hungry look at the sky), then half a day with a wild tree by the Keeper's (the deadfall). Whatever
        /// comes is logged; when it comes it must read right: a tinder run carries an armful of grass and twigs, the deadfall is picked up and
        /// carried as a fallen branch, never an axe or a cut log.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator TinderRuns_Deadfall_AndHunger_ReadAsTheyShould()
        {
            yield return OpenNewBox(1656);
            CampLife.OnlyCheats = false; HeldMomentLean.Enabled = true; CampFrameView.Auto = true; EveningTalkView.AutoStart = true;
            var pv = PeopleView.Find();
            EcoDebug.FirstBushNow();
            Sim.DebugEmptyBasket();
            PeopleView.DebugSetHour(9.5f);
            yield return Frames(20);
            var wrong = new List<string>();
            var tinders = new HashSet<int>(); var lookers = new HashSet<int>(); var pickers = new HashSet<int>();
            PropKind PropOf(PersonRef who) => pv.TryGetDollTransform(who, out var t) && t.gameObject.activeInHierarchy && t.GetComponent<PegDollView>() is PegDollView v ? v.propKind : PropKind.None;
            yield return WatchDays(0.5f, v =>
            {
                foreach (var a in v.Activities)
                {
                    if (a.kind == ActivityKind.Carry && a.prop == AquariumCiv.Life.Prop.Stick && a.from.kind == PlaceKind.Meadow && a.moving)
                    {
                        var k = PropOf(a.who);
                        if (k != PropKind.None && tinders.Add(a.who.Key)) Debug.Log($"[newstart] {v.Now}: tinder run by {a.who}, carrying {k}");
                        if (k != PropKind.None && k != PropKind.Tinder && wrong.Count < 6) wrong.Add($"a tinder run carries {k}");
                    }
                    if (!v.IsWalking(a.who) && PeopleView.HungryLook(a.who, 0f) && v.TryGetDollPose(a.who, out var pose) && pose.lean < -10f && lookers.Add(a.who.Key))
                        Debug.Log($"[newstart] {v.Now}: hungry, {a.who} looks up at the sky");
                }
                return true;
            });
            Debug.Log($"[newstart] census, the grass fire: {tinders.Count} tinder runners, {lookers.Count} looked at the sky (hungry {Sim.Hungry})");
            Sim.State.food = 6f;

            // the deadfall: a Keeper's tree with a wild tree beside it; a month on it is the first wild wood (the log fire)
            EcoDebug.PlantHere();
            EcoDebug.TreeStage(4);
            string w = EcoDebug.WildTrees(true);
            Debug.Log("[newstart] " + w);
            yield return Frames(10);
            Assume.That(Sim.DeadfallTreeCount, Is.GreaterThan(0), "a wild tree stands by the Keeper's: " + w);
            Sim.Step();
            yield return Frames(10);
            Assert.AreEqual(CampFireStage.Logs, Sim.FireStage, "the deadfall is the first wild wood: the log fire");
            pv.Planner.Invalidate();
            PeopleView.DebugSetHour(9.5f);
            yield return Frames(5);
            yield return WatchDays(0.5f, v =>
            {
                foreach (var a in v.Activities)
                {
                    bool pick = LifePlanner.IsDeadfallGather(a) && !a.moving && !a.enRoute;
                    bool carry = a.kind == ActivityKind.Carry && a.from.kind == PlaceKind.Deadfall && a.moving;
                    if (!pick && !carry) continue;
                    var k = PropOf(a.who);
                    if (k == PropKind.None) continue;
                    if (pickers.Add(a.who.Key)) Debug.Log($"[newstart] {v.Now}: {a.who} gathers the deadfall ({(carry ? "carries" : "picks up")} {k})");
                    if ((k == PropKind.Axe || k == PropKind.Log) && wrong.Count < 6) wrong.Add($"the deadfall with {k}");
                    if (carry && k != PropKind.Branch && wrong.Count < 6) wrong.Add($"the deadfall carried as {k}, not a branch");
                }
                return true;
            });
            Debug.Log($"[newstart] census, the deadfall: {pickers.Count} gatherers");
            Assert.IsEmpty(wrong, "the runs read as they should: " + string.Join("; ", wrong));
            AssertNoErrors("the runs and hunger");
        }
            // ------------------------------------------------------------------ tester 2026-11-14
        /// <summary>Hungry on bare land with nothing placed: once a visit someone says what they lack: the land greening while no jar is
        /// ready; something that grows food once the bushes' jar is ready (and the Kit's dot stays on).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Hungry_OnBareLand_TheWayOutShows()
        {
            yield return OpenNewBox(2656);
            Assert.IsFalse(Sim.JarReady(AquariumCiv.Sim.Eco.LifeSpecies.Thicket), "a bare box: the bushes' jar is not ready");
            Sim.DebugEmptyBasket();
            View.DebugNewVisit();
            yield return Until(() => View.HungerLinesSaid > 0, 20f, "View.HungerLinesSaid > 0");
            Assert.AreEqual(1, View.HungerLinesSaid, "a hunger line, once");
            CollectionAssert.Contains(NewStartView.HungryLandLines, View.LastHungerLine, "no jar ready: the line looks to the land greening");
            yield return new WaitForSecondsRealtime(8f);
            Assert.AreEqual(1, View.HungerLinesSaid, "at most once a visit");

            Sim.DebugJarsReady();
            Assert.IsTrue(Sim.JarReady(AquariumCiv.Sim.Eco.LifeSpecies.Thicket));
            View.DebugNewVisit();
            yield return Until(() => View.HungerLinesSaid > 1, 20f, "View.HungerLinesSaid > 1");
            Assert.AreEqual(2, View.HungerLinesSaid, "the next visit says it again");
            CollectionAssert.Contains(NewStartView.HungryJarLines, View.LastHungerLine, "the jar is ready: they want something that grows food");
            yield return Frames(10);
            Assert.IsTrue(GameHud.Instance.LifeDotShown, "the Kit's dot stays on while the jar waits");
            Look(FireWorld(), 0.35f);
            yield return Png("newstart_13_hungry_jar_line");
            StringAssert.DoesNotContain("root", View.LastHungerLine.ToLowerInvariant());
            AssertNoErrors("hunger's way out");
        }

        /// <summary>With a wedding playing when the first wild wood comes, the first logs still come, and lie on the pile only once they are
        /// set down.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFirstWood_WaitsForAMoment_LogsOnlyWhenSetDown()
        {
            yield return OpenNewBox(4677);
            EcoDebug.FirstBushNow();
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 15f);
            string m = StagedMoments.DebugPlayNow(MomentKind.Wedding);
            Debug.Log("[newstart] " + m);
            yield return Frames(30);
            bool moment = StagedMoments.Playing > 0 || StagedMoments.PlayingMoment(Sim) != null;
            NewStartView.DebugFirstWildWoodNow();
            yield return Frames(30);
            Assert.IsTrue(Sim.FirstWildWoodPending);
            Assert.AreEqual(0, Stash.LogsShown, "no logs on the pile before they are carried home");
            Debug.Log($"[newstart] a moment playing {moment}, the first wood playing {View.FirstWoodPlaying}"); // #989: the queue rule is not pinned
            yield return Until(() => View.FirstWoodPlaying, 120f, "View.FirstWoodPlaying");
            Assert.IsTrue(View.FirstWoodPlaying, "then they come");
            Assert.AreEqual(0, Stash.LogsShown, "still none on the pile while they are carried");
            yield return WaitAtMost(() => !View.FirstWoodPlaying, 45f);
            Assert.That(Stash.LogsShown, Is.GreaterThan(0), "set down: on the pile");
            AssertNoErrors("the queued first wood");
        }
}
}
