// #897 Editor-phase prep: the bridge from the sim's pending house to the approved beats (View/Beats/HouseUpgradeLooks.cs). The picker follows
// B85.0's table and B85.1's colours; the pile grows with the wait; the frames are the game's own house looks on dev (fitted to the lot, the
// roof lifted off its wall plate); and every beat still plays on those frames: the roofer's feet on the real roof, the strips eave to ridge,
// the done beat once. The approved clips (clips/897-*.json) keep the houses.py shapes (RoofHouse.Of): RoofBeatsTests holds those.
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class HouseUpgradeLooksTests
    {
        // ---- B85.0: which beat
        [TestCase(HouseSet.A, Era.Camp, 0, Era.Camp, 1, false, RoofStep.CampBand, false)]
        [TestCase(HouseSet.A, Era.Camp, 0, Era.Camp, 1, true, RoofStep.CampBand, true)]
        [TestCase(HouseSet.A, Era.Camp, 0, Era.Village, 0, false, RoofStep.TentToHut, false)]
        [TestCase(HouseSet.C, Era.Camp, 1, Era.Village, 0, false, RoofStep.TentToHut, false)]
        [TestCase(HouseSet.A, Era.Village, 0, Era.Village, 1, false, RoofStep.Roofing, false)]
        [TestCase(HouseSet.C, Era.Village, 0, Era.Village, 1, true, RoofStep.FirstRoof, true)]
        [TestCase(HouseSet.A, Era.Village, 1, Era.Town, 0, false, RoofStep.UpAStorey, false)]
        [TestCase(HouseSet.A, Era.Village, 0, Era.Town, 0, true, RoofStep.UpAStorey, false)] // a catch-up is never the staged first
        [TestCase(HouseSet.A, Era.Town, 0, Era.Town, 1, false, RoofStep.Roofing, false)]
        [TestCase(HouseSet.C, Era.Town, 0, Era.Town, 1, true, RoofStep.FirstRoof, true)]
        public void ThePickerFollowsB85_0(HouseSet set, Era from, int fromLook, Era to, int toLook, bool eraFirst, RoofStep step, bool held)
        {
            var b = HouseUpgradePick.Pick(set, from, fromLook, to, toLook, eraFirst);
            Assert.AreEqual(step, b.step, b.Name);
            Assert.AreEqual(held, b.held, b.Name);
            Assert.IsFalse(string.IsNullOrEmpty(b.Name));
        }

        [Test]
        public void TheColoursFollowB85_1()
        {
            var a = HouseUpgradePick.Pick(HouseSet.A, Era.Village, 0, Era.Village, 1, false);
            Assert.AreEqual(("ThatchOld", "Thatch", "Daub", "Plaster", "Thatch"), (a.roofOld, a.roofNew, a.wallOld, a.wallNew, a.item), "A village: old thatch to fresh gold, daub to limewash");
            var c = HouseUpgradePick.Pick(HouseSet.C, Era.Village, 0, Era.Village, 1, false);
            Assert.AreEqual(("Turf", "Shingle", "Tar", "Shingle"), (c.roofOld, c.roofNew, c.wallNew, c.item), "C village: turf to shingles, tar planks");
            var at = HouseUpgradePick.Pick(HouseSet.A, Era.Town, 0, Era.Town, 1, false);
            Assert.AreEqual(("Terracotta", "Slate", "Stone"), (at.roofOld, at.roofNew, at.lowNew), "A town: tile to slate, the ground floor into stone");
            Assert.IsTrue(at.stone);
            var ct = HouseUpgradePick.Pick(HouseSet.C, Era.Town, 0, Era.Town, 1, false);
            Assert.AreEqual(("Terracotta", "Slate", "FaluRed", "Ochre"), (ct.roofOld, ct.roofNew, ct.wallOld, ct.wallNew), "C town: red boards to ochre boards");
            Assert.IsFalse(ct.stone);
            var rd = HouseUpgradePick.Pick(HouseSet.C, Era.Village, 1, Era.Town, 0, false);
            Assert.AreEqual(("Shingle", "Terracotta", "FaluRed"), (rd.roofOld, rd.roofNew, rd.wallNew), "C up a storey: shingles to tiles, red paint");
            var rb = HouseUpgradePick.Pick(HouseSet.C, Era.Camp, 0, Era.Village, 0, false);
            Assert.AreEqual("course", rb.walls, "C tent to hut: turf in courses");
        }

        // ---- B85.1: the pile by the wait
        [Test]
        public void ThePileGrowsWithTheWait()
        {
            Assert.AreEqual(2, HouseUpgradePick.PileItems(0f, HouseLooks.PendingMaxMonths));
            Assert.AreEqual(3, HouseUpgradePick.PileItems(3f, HouseLooks.PendingMaxMonths), "a third of the wait: a third item");
            Assert.AreEqual(4, HouseUpgradePick.PileItems(6f, HouseLooks.PendingMaxMonths), "two thirds: full");
            Assert.AreEqual(4, HouseUpgradePick.PileItems(20f, HouseLooks.PendingMaxMonths));
            Assert.AreEqual(3, HouseUpgradePick.PileItems(1f, HouseLooks.CatchUpPendingMaxMonths), "a catch-up's short wait");
            Assert.AreEqual(6, HouseUpgradePick.PileItems(0f, HouseLooks.PendingMaxMonths, true), "the staged first's bigger pile");
            Assert.AreEqual(8, HouseUpgradePick.PileFull(true));
            Assert.AreEqual(4, HouseUpgradePick.PileFull(false));
        }

        // ---- the frames: the game's looks on dev
        static readonly (HouseSet set, Era era, int look)[] Looks =
        {
            (HouseSet.A, Era.Village, 0), (HouseSet.A, Era.Village, 1), (HouseSet.A, Era.Town, 0), (HouseSet.A, Era.Town, 1),
            (HouseSet.C, Era.Village, 0), (HouseSet.C, Era.Village, 1), (HouseSet.C, Era.Town, 0), (HouseSet.C, Era.Town, 1),
        };

        [Test]
        public void TheFramesAreTheLooksAsDrawn_FittedToTheLot_RoofLifted()
        {
            foreach (var (set, era, look) in Looks)
                foreach (var (w, d) in new[] { (0.41f, 0.46f), (0.41f * 0.82f, 0.46f * 0.85f), (0.6f, 0.6f) })
                {
                    var f = HouseLookFrames.Of(set, era, look);
                    var h = HouseLookFrames.House(set, era, look, w, d, Vector2.zero, Vector2.down);
                    string what = $"{set} {era} {look} on {w:0.00} x {d:0.00}";
                    float k = h.rise / f.rise;
                    Assert.LessOrEqual(k, HouseLookFrames.KCap + 1e-5f, what + ": never over the cap");
                    Assert.LessOrEqual(h.w, w + 1e-4f, what + ": the body fits the lot's width");
                    Assert.GreaterOrEqual(h.w, f.W0 * f.minFrac * k - 1e-4f, what + ": shortened at most to its shortest");
                    Assert.AreEqual(f.rise * 0.02f / (f.roofD / 2f) * k, h.lift, 1e-5f, what + ": the roof lift rule (tooling.md 2026-12-04)");
                    Assert.AreEqual(h.eave + h.thick + h.lift + h.rise, h.RidgeY, 1e-5f);
                    Assert.Less(Mathf.Abs(h.doorU), h.w / 2f, what + ": the door on the front");
                    Assert.GreaterOrEqual(h.Rungs, 1);
                }
            // #935: the wattle hut's taller walls
            Assert.AreEqual(0.245f, HouseLookFrames.Of(HouseSet.A, Era.Village, 0).eave, 1e-5f);
        }

        // ---- every beat on the real frames
        static Clip OnLot(string clip, string set, string era, int look, JsonObject extra = null)
        {
            var path = Path.Combine(ClipPrincipleTests.ClipsDir(), clip + ".json");
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var rs = root["roofScene"]!.AsObject();
            rs["set"] = set;
            rs["lot"] = new JsonObject { ["era"] = era, ["look"] = look, ["w"] = 0.41, ["d"] = 0.46 };
            if (extra != null) foreach (var kv in extra) rs[kv.Key] = kv.Value?.DeepClone();
            root["name"] = clip + "-lot";
            return Clip.Parse(root.ToJsonString(), clip + "-lot");
        }

        [TestCase("897-roofing-thatch", "A", "Village", 0)]
        [TestCase("897-roofing-thatch", "C", "Village", 0)]
        [TestCase("897-roofing-town", "A", "Town", 0)]
        [TestCase("897-first-roof", "A", "Village", 0)]
        [TestCase("897-first-roof", "C", "Town", 0)]
        [TestCase("897-kids-fence", "A", "Village", 0)]
        public void OnTheRealHouse_TheRoofersFeetAreOnItsRoof(string clip, string set, string era, int look)
        {
            var c = OnLot(clip, set, era, look);
            var t = new Simulator(c).Run();
            var h = c.Roof.house; var roofer = t.Doll("roofer");
            int on = 0;
            for (int i = 0; i < roofer.Frames.Length; i++)
            {
                var f = roofer.Frames[i];
                var feet = new Vector3(f.Pos.x, f.Pose.offset.y * roofer.Scale + f.Pose.lift, f.Pos.y);
                var flat = new Vector2(feet.x, feet.z) - h.centre;
                float out_ = Vector2.Dot(flat, h.front), along = Vector2.Dot(flat, h.Along);
                if (feet.y < h.eave * 0.8f || out_ < 0f || out_ > h.Run - 0.03f || Mathf.Abs(along) > h.w * 0.5f) continue;
                Assert.AreEqual(h.TopY(1f - out_ / h.Run), feet.y, 0.02f, $"{clip} on {set} {era} {look}: the feet on the lifted roof at {t.Times[i]:0.00}s");
                on++;
            }
            Assert.Greater(on, 5 * c.Fps, $"{clip} on {set} {era} {look}: real time on the roof ({on} frames)");
        }

        [TestCase("897-roofing-thatch", "A", "Village", 0)]
        [TestCase("897-roofing-thatch", "C", "Village", 0)]
        [TestCase("897-roofing-town", "A", "Town", 0)]
        [TestCase("897-roofing-town", "C", "Town", 0)]
        [TestCase("897-tent-to-hut", "A", "Village", 0)]
        [TestCase("897-tent-to-hut-turf", "C", "Village", 0)]
        [TestCase("897-up-a-storey", "A", "Village", 0)]
        [TestCase("897-up-a-storey", "C", "Village", 1)]
        [TestCase("897-first-roof", "A", "Village", 0)]
        public void OnTheRealHouse_StripsEaveToRidge_DoneOnceLast(string clip, string set, string era, int look)
        {
            var c = OnLot(clip, set, era, look, set == "C" && clip == "897-roofing-town" ? new JsonObject { ["stone"] = false } : null);
            new Simulator(c).Run();
            var p = c.Roof;
            float last = -1f;
            for (int i = 0; i < 3; i++)
            {
                float at = p.When(UpgradeFx.Strip, i);
                Assert.Greater(at, last, $"{clip} on {set} {era} {look}: strip {i} after strip {i - 1}");
                last = at;
            }
            Assert.AreEqual(1, p.marks.Count(m => m.what == UpgradeFx.Done), "CompletePendingLook once");
            foreach (var h in p.hits) Assert.Less(h.time, p.doneAt, $"{clip}: the {h.what} hit before the done beat");
            float beat = p.doneAt - p.ladderLift;
            if (clip == "897-roofing-thatch") Assert.That(beat, Is.InRange(25f, 37f), "R.a ~33 s on the real house too");
        }
    }
}
