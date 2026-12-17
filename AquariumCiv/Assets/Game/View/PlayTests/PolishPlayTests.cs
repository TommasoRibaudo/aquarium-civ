using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>Tester run 7's polish: what a test can hold, and the shots the eye has to judge.</summary>
    [Category("Polish"), Category("Bundle3")]
    public class PolishPlayTests : PlayTestBase
    {
        const int Seed = 1234;
        static SimCore Sim => GameClock.Instance.ActiveSim;

        [UnityTest, Timeout(60000)]
        public IEnumerator TheRingSitsOnTheRainButtonsMiddle()
        {
            yield return OpenSlice(seed: Seed, skipFirstRun: false);
            var first = FirstRunView.Instance;
            first.Run.DebugSkipTo(FirstRunStep.Rain);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(FirstRunStep.Rain, first.Step);
            var ring = first.Root.Q("firstrun-ghost-ring");
            var button = first.Root.Q("firstrun-rain");
            Assert.AreNotEqual(0f, button.worldBound.width, "the button is up");
            yield return Shot("bundle3-ring");
            Assert.AreEqual(button.worldBound.center.x, ring.worldBound.center.x, 14f, "centred across");
            Assert.AreEqual(button.worldBound.center.y, ring.worldBound.center.y, 14f, "and up and down");
            AssertNoErrors("ring");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ThePillStaysOffABuildingsCardAndTheStallsShowAtDefaultZoom()
        {
            yield return OpenSlice(seed: Seed);
            ShowMeDirector.BubblesOn = false;
            MomentPlayer.DebugGrowVillage(30f);
            yield return Frames(3);
            Sim.ForceNextEra();
            yield return Frames(3);
            SimLayoutSource.DebugSkipYears(10f);
            yield return Frames(6);
            Sim.CleanAll();
            PeopleView.DebugSetHour(10f);
            yield return new WaitForSecondsRealtime(0.7f);
            var cam = Camera.main.GetComponent<BoxCamera>();
            var cards = PersonCardView.Instance;
            var b = Sim.State.buildings.Last(x => Sim.Settlement.Lots.Any(l => l.buildingId == x.id && !l.retired && x.type == BuildingType.Hut && l.w > 0f));
            Assert.IsTrue(cards.OpenBuilding(b.id));
            yield return Frames(3);
            Assert.IsTrue(MomentPlayer.PromptsBlocked(), "no prompt under a building's card");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("bundle3-mark");
            cards.CloseBuilding();
            var box = Object.FindAnyObjectByType<BoxView>();
            var stall = box.layout.pieces.First(p => p.kind == PieceKind.Stall && p.era >= Era.Town);
            cam.GoHome(0.05f);
            yield return new WaitForSecondsRealtime(0.4f);
            foreach (var p in box.layout.pieces.Where(p => p.kind == PieceKind.Stall && p.era >= Era.Town))
                Debug.Log($"[stalls] at {Camera.main.WorldToScreenPoint(box.transform.TransformPoint(new Vector3(p.x, 1f, p.z)))} yaw {p.yaw}");
            foreach (var how in new[] { "empty", "half", "full" })
            {
                Debug.Log("[stalls] " + StallProps.DebugStock(how));
                yield return Frames(3);
                yield return Shot("bundle3-stalls-" + how);
            }
            cam.EaseTo(box.transform.TransformPoint(new Vector3(stall.x, 1f, stall.z)), stall.yaw, cam.pitch, 0.5f, 0.05f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("bundle3-stalls-close");
            AssertNoErrors("pill and stalls");
        }

        /// <summary>#197: nobody stands in a wall at village midday. #989: the village played as on the phone, watched from 11.5 to 13.5 h;
        /// a person drawn inside a building's walls for 2 s fails; the biggest group and the close pairs are logged.</summary>
        [UnityTest, Timeout(300000), Category("Midday")]
        public IEnumerator VillageMiddayByTheNumbers([Values(1234, 7531)] int seed)
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, seed);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11.5f);
            yield return Frames(5);
            var inside = new System.Collections.Generic.Dictionary<string, float>();
            string walled = null; int crowd = 0; bool shot = false;
            yield return WatchDays(2f / 24f, pv =>
            {
                var (c, walls) = Audit(pv);
                crowd = Mathf.Max(crowd, c);
                float t = Time.realtimeSinceStartup;
                foreach (var k in inside.Keys.Where(k => !walls.ContainsKey(k)).ToList()) inside.Remove(k);
                foreach (var kv in walls)
                {
                    if (!inside.ContainsKey(kv.Key)) inside[kv.Key] = t;
                    else if (walled == null && t - inside[kv.Key] > 2f) walled = $"{pv.Now}: {kv.Value}";
                }
                if (!shot && pv.Now.hour >= 12.5f) { shot = true; ScreenCapture.CaptureScreenshot(Shots + $"bundle3-197-{seed}-midday.png"); }
                return true;
            });
            Debug.Log($"[midday] seed {seed}: biggest group within 0.3 u = {crowd}");
            Assert.IsNull(walled, "someone stands inside a building's walls");
            AssertNoErrors("midday");
        }

        /// <summary>Lots whose core is a closed building (open lots: the camp, the well, the market's stalls, the yards and fields are walked on).</summary>
        static readonly System.Collections.Generic.HashSet<AquariumCiv.Sim.Settle.LotKind> Walled = new()
        {
            AquariumCiv.Sim.Settle.LotKind.Hut, AquariumCiv.Sim.Settle.LotKind.Windmill, AquariumCiv.Sim.Settle.LotKind.Tavern, AquariumCiv.Sim.Settle.LotKind.Church,
            AquariumCiv.Sim.Settle.LotKind.Watermill, AquariumCiv.Sim.Settle.LotKind.Smithy, AquariumCiv.Sim.Settle.LotKind.Dyer, AquariumCiv.Sim.Settle.LotKind.Cottage,
            AquariumCiv.Sim.Settle.LotKind.Shop, AquariumCiv.Sim.Settle.LotKind.Workshop, AquariumCiv.Sim.Settle.LotKind.Guildhall, AquariumCiv.Sim.Settle.LotKind.Outbuilding,
            AquariumCiv.Sim.Settle.LotKind.Kiln, AquariumCiv.Sim.Settle.LotKind.Bakery,
        };

        /// <summary>The biggest group within 0.3 u, and who is drawn inside a building's walls (its core: 30 % of the lot each way).</summary>
        static (int crowd, System.Collections.Generic.Dictionary<string, string> walls) Audit(PeopleView pv)
        {
            var at = new System.Collections.Generic.List<(string who, string what, Vector2 p)>();
            foreach (var a in pv.Activities)
                if (pv.TryGetDollPosition(a.who, out var p) && pv.TryGetDollFeet(a.who, out _) && pv.TryGetDollTop(a.who, out _)) at.Add((a.who.ToString(), pv.Describe(a), p));
            int crowd = 0;
            var walls = new System.Collections.Generic.Dictionary<string, string>();
            var lots = Sim.Settlement.Lots.Where(l => !l.retired && l.buildingId > 0 && Walled.Contains(l.kind)).ToList();
            foreach (var a in at)
            {
                crowd = Mathf.Max(crowd, at.Count(b => (b.p - a.p).magnitude < 0.3f));
                foreach (var l in lots)
                {
                    float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
                    float dx = a.p.x - l.x, dz = a.p.y - l.z, lx = dx * c - dz * s, lz = dx * s + dz * c;
                    if (Mathf.Abs(lx) < l.w * 0.3f && Mathf.Abs(lz) < l.d * 0.3f) walls[a.who] = $"{a.who} {a.what} in {l.kind}";
                }
            }
            return (crowd, walls);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheMuseumKeepsItsWoodsAndPond()
        {
            yield return OpenSlice(1080, 1920, Seed);
            ShowMeDirector.BubblesOn = false;
            MomentPlayer.DebugGrowVillage(30f);
            yield return Frames(3);
            Sim.ForceNextEra();
            yield return Frames(3);
            SimLayoutSource.DebugSkipYears(30f);
            yield return Frames(3);
            foreach (var id in RelicId.All) Sim.DebugGiveRelic(id);
            yield return Frames(3);
            Assert.That(BoxCompleteController.DebugComplete(), Does.StartWith("box completed"));
            yield return Frames(8);
            var first = FirstRunView.Instance;
            for (int i = 0; i < 12 && first.Active; i++) { first.Run.SkipStep(); yield return Frames(2); }
            var c = BoxCompleteController.Instance;
            Assert.IsTrue(c.OpenShelf(), "the shelf");
            yield return new WaitForSecondsRealtime(1.5f);
            var shelf = Object.FindAnyObjectByType<ShelfProps>();
            var mesh = shelf.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == "Town");
            Debug.Log($"[shelf] the museum's town has {mesh.sharedMesh.vertexCount} vertices");
            yield return Shot("bundle3-shelf");
            ShowMeDirector.BubblesOn = true;
            Assert.AreEqual("the shelf", ShowMeDirector.Instance.QuietReason(), "no bubble over the shelf");
            AssertNoErrors("shelf");
        }
    }
}
