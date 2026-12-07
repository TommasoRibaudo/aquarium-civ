using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#922 market looks in the game: the village market lot (AV1, CV1) in a village box and the town market house (AT1, AT2,
    /// CT1, CT2) with the plaza's stalls in a town box, each look forced by the debug cheat, framed at noon and at night (lit windows,
    /// lanterns), plus a close shot of a plaza stall row in each lean (the 70/30 mix) and the logged triangles of the market and stalls.
    /// Shots: Temp/agent/market-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("MarketLookShots")]
    public class MarketLookShots : PlayTestBase
    {
        const string Dir = "market-";

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }
        public override void TearDown() { MarketLooks.Forced = null; MarketLooks.StallReroll = 0; base.TearDown(); }

        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator VillageMarket() { yield return Looks(BoxStage.Village, "village", new[] { MarketLook.AV1, MarketLook.CV1 }); }

        [UnityTest, Timeout(900000)]
        public IEnumerator TownPlaza() { yield return Looks(BoxStage.Town, "town", new[] { MarketLook.AT1, MarketLook.AT2, MarketLook.CT1, MarketLook.CT2 }); }

        /// <summary>The plaza's stall row close up in each lean (the box's own picks, then one reroll): the 70/30 mix reads.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator StallRows()
        {
            yield return OpenBox(BoxStage.Town);
            DayLightDriver.DebugPauseClock(true);
            Debug.Log($"[922] {CampCheats.PlazaNow()}"); // the plaza's 3-5 stalls show the mix; the green's 2 can't
            yield return null;
            foreach (var lean in new[] { HouseSet.A, HouseSet.C })
            {
                if (Sim.Settlement.Lean != lean) CampCheats.FlipHouseLean();
                yield return null;
                for (int roll = 0; roll < 2; roll++)
                {
                    string what = roll == 0 ? CampCheats.MarketLookSet(null) : CampCheats.StallsReroll();
                    Debug.Log($"[922] lean {lean} roll {roll}: {what}");
                    yield return null;
                    var stalls = Box.layout.pieces.Where(p => p.kind == PieceKind.Stall && p.era >= Era.Town).ToList();
                    Assert.IsNotEmpty(stalls, "the town has stalls");
                    var plaza = Sim.Settlement.Plaza();
                    var stall = plaza != null
                        ? new PieceData { x = plaza.x, z = plaza.z, yaw = plaza.yaw } // the plaza's middle, its open front
                        : stalls.OrderBy(p => p.Pos.sqrMagnitude).First();
                    Debug.Log($"[922] lean {lean} roll {roll}: {stalls.Count} stalls: {string.Join(", ", stalls.Select(MarketLooks.StallOf))}");
                    PeopleView.DebugSetHour(11f);
                    Debug.Log($"[922] {CampCheats.StallsSetOut()} / {CampCheats.ShoppersNow()}"); // sellers behind the counters, shoppers in front
                    yield return WaitAtMost(() => stalls.All(DollAt), 8f); // someone at every counter, or the shot as it stands
                    yield return Close($"{Dir}stalls-lean{lean}-roll{roll}", stall, 0.16f);
                    yield return Front($"{Dir}stalls-lean{lean}-roll{roll}-front", stall, 0.16f, 40f);
                    yield return Front($"{Dir}stalls-lean{lean}-roll{roll}-back", stall, 0.16f, 40f, 180f);
                }
            }
        }

        IEnumerator Looks(BoxStage stage, string name, MarketLook[] looks)
        {
            yield return OpenBox(stage);
            DayLightDriver.DebugPauseClock(true);
            foreach (var look in looks)
            {
                string what = CampCheats.MarketLookSet(look);
                Debug.Log($"[922] {name}: {what}");
                yield return null;
                var market = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Market);
                Assert.IsNotNull(market, $"{name}: the box has a market lot");
                Assert.AreEqual(look, MarketLooks.LotLookOf(market), "the forced look is drawn");
                Triangles(name, look);
                foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                {
                    PeopleView.DebugSetHour(hour);
                    yield return new WaitForSecondsRealtime(1f);
                    float zoom = stage == BoxStage.Town ? 0.2f : 0.14f;
                    if (label == "noon") yield return Close($"{Dir}{name}-{look}-{label}", market, zoom); // the player's camera
                    yield return Front($"{Dir}{name}-{look}-{label}-front", market, zoom, 35f); // the look's front, where its counter is
                }
            }
        }

        static void Triangles(string name, MarketLook look)
        {
            int market = 0, stalls = 0, n = 0;
            foreach (var p in Box.layout.pieces)
            {
                if (p.kind != PieceKind.Market && p.kind != PieceKind.Stall) continue;
                var mb = new MeshBuilder(1);
                Pieces.Draw(mb, p, q => q);
                if (p.kind == PieceKind.Market) market += mb.TriangleCount; else { stalls += mb.TriangleCount; n++; }
            }
            Debug.Log($"[922] triangles {name} {look}: market {market}, {n} stalls {stalls}");
        }

        /// <summary>A doll stands within a stall's reach (its seller behind or a shopper in front).</summary>
        static bool DollAt(PieceData stall)
        {
            var pv = PeopleView.Find();
            if (pv == null) return false;
            foreach (var a in pv.Activities)
                if (pv.TryGetDollFeet(a.who, out var w))
                {
                    var l = Box.Root.InverseTransformPoint(w);
                    if (Vector2.Distance(new Vector2(l.x, l.z), stall.Pos) < 0.2f) return true;
                }
            return false;
        }

        /// <summary>A close shot of <paramref name="at"/>'s front (its local -z, the counter side), from a little to the side
        /// (HouseLookShots.Front): from the player's camera a lot that faces the square sideways hides its counter.</summary>
        IEnumerator Front(string name, PieceData at, float zoom, float pitch, float turn = 0f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.12f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f + turn); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }

        /// <summary>A close shot of <paramref name="at"/> from the player's camera angle, zoomed in.</summary>
        IEnumerator Close(string name, PieceData at, float zoom)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom);
            rig.minZoom = 0.1f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.15f, at.z));
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
