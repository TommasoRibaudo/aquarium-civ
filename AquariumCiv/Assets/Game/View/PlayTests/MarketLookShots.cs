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
            foreach (var lean in new[] { HouseSet.A, HouseSet.C })
            {
                if (Sim.Settlement.Lean != lean) CampCheats.FlipHouseLean();
                yield return null;
                for (int roll = 0; roll < 2; roll++)
                {
                    string what = roll == 0 ? CampCheats.MarketLookSet(null) : CampCheats.StallsReroll();
                    Debug.Log($"[922] lean {lean} roll {roll}: {what}");
                    yield return null;
                    var stall = Box.layout.pieces.Where(p => p.kind == PieceKind.Stall && p.era >= Era.Town).OrderBy(p => p.Pos.sqrMagnitude).FirstOrDefault();
                    Assert.IsNotNull(stall, "the town has stalls");
                    PeopleView.DebugSetHour(10f);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Close($"{Dir}stalls-lean{lean}-roll{roll}", stall, 0.3f);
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
                    yield return Close($"{Dir}{name}-{look}-{label}", market, stage == BoxStage.Town ? 0.42f : 0.3f);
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
