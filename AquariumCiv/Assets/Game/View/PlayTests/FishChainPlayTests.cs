using System.Collections;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #543 on the real Slice scene (1179x2556): a living-land camp as played with a stocked pond. The catch goes to the camp's fish rack and
    /// later the food pile by itself, and what is drawn matches the sim (#989: watched, nothing forced). Shots in Temp/agent/fb4/543/.
    /// </summary>
    [Category("FishChainPlay")]
    public class FishChainPlayTests : PlayTestBase
    {
        static string Dir => Shots + "fb4/543/";

        static SimCore Sim => GameClock.Instance.Sim;
        static BoxCamera Cam => Camera.main.GetComponent<BoxCamera>();

        static void Look(Vector3 world, float zoom, float pitch = 52f)
        {
            var rig = Cam;
            rig.CancelFlight();
            rig.target = world; rig.zoom = zoom; rig.pitch = pitch;
            rig.Apply();
        }

        static IEnumerator Png(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Dir + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static Vector3 World(BoxView box, float x, float z) => box.transform.TransformPoint(box.land.OnGround(x, z));

        /// <summary>#989 (tests watch life): a camp as played with its pond stocked lives up to three view days, nothing forced (no
        /// DebugBiteNow, DebugFillBasket, DebugRack or ClearLive). Fish go to the rack (the camp's routine food work), and what the rack and
        /// the food pile draw matches the sim's counts. Whether the dry fish reached the pile in the watch is logged.</summary>
        [UnityTest, Timeout(1500000)]
        public IEnumerator AStockedPond_FishGoToTheRack_DrawnAsTheSimCounts()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed: 4242);
            var sim = Sim;
            Assert.IsTrue(sim.EcologyOn, "a living-land box");
            var box = Object.FindAnyObjectByType<BoxView>();
            Debug.Log("[fish chain] " + EcoDebug.WaterBreaksNow());
            EcoDebug.Table(0.3f); // a pond deep enough, then the ducks and the fish (#421): no fishing before them
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(AquariumCiv.Sim.Eco.LifeSpecies.Ducks), 0, "the ducks placed");
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(AquariumCiv.Sim.Eco.LifeSpecies.Fish), 0, "the fish placed");
            Assert.Greater(sim.DebugFishFull(), 6, "the pond stocked to its cap");
            Assert.IsTrue(sim.FishingWater, "fishing stands on open water");
            PeopleView.DebugSetHour(7.5f);
            yield return Frames(10);
            var fv = FishingView.Ensure();
            var rv = FishRackView.Ensure(box);
            var props = GlassVoice.Instance.GetComponent<StashProps>();
            Assert.IsNotNull(fv); Assert.IsNotNull(rv); Assert.IsNotNull(props);
            int mostOnRack = 0, mostDry = 0, kept = 0;
            yield return WatchDays(3f, pv =>
            {
                kept = fv.FishKept;
                mostOnRack = Mathf.Max(mostOnRack, sim.FishOnRack);
                mostDry = Mathf.Max(mostDry, rv.DryShown);
                return sim.FishInPile == 0; // the whole chain seen: stop
            });
            yield return Frames(30); // a hang or a take-down in hand finishes drawing
            Debug.Log($"[fish chain] watched: kept {kept}, basket {sim.FishInBasket}, most on the rack {mostOnRack} (most dry drawn {mostDry}), now on the rack {sim.FishOnRack} (drawn fresh {rv.FreshShown} dry {rv.DryShown}), pile {sim.FishInPile} (drawn {props.FishShown}){(sim.FishInPile == 0 ? "; no dry fish reached the pile in the watch (logged)" : "")}");
            Assert.Greater(kept, 0, "the camp fished its stocked pond");
            Assert.Greater(mostOnRack, 0, "the catch went up on the rack");
            Assert.IsTrue(rv.Visible, "the fish rack is drawn");
            Assert.AreEqual(sim.FishOnRack, rv.FreshShown + rv.DryShown, "the rack draws what the sim has on it");
            Assert.AreEqual(sim.FishInPile > 0, props.FishShown > 0, "the pile shows fish when (and only when) the sim has some there");
            if (PeopleView.Find().Planner.TryGetFishRack(PeopleView.Find().Now, out var rack)) { Look(World(box, rack.x, rack.z), 0.2f, 40f); yield return Frames(6); }
            yield return Png("543_rack_after_watch");
            AssertNoErrors("fish chain");
        }
    }
}
