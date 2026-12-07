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
    /// <summary>#925 trades looks in the game (the Editor phase; the offline ports are in F:/GameDev-media/building-looks/trades/port/out):
    /// the town street with the shop, bakery, guildhall, workshops and smithy, at noon and at night, in each design (A1, A2, C1, C2 through
    /// the "#925 Trade looks" cheats) and as rolled; each trade building face-on at phone zoom; the village smithy (and any village trade
    /// building). Logs which trade buildings the box has, their picks and triangles. Shots: Temp/agent/trades-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("TradesLookShots")]
    public class TradesLookShots : PlayTestBase
    {
        const string Dir = "trades-";
        static readonly PieceKind[] Kinds = { PieceKind.Shop, PieceKind.Bakery, PieceKind.Guildhall, PieceKind.Workshop, PieceKind.Smithy };

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); TradeLooks.ClearOverrides(); ShowMeDirector.BubblesOn = false; }
        public override void TearDown() { TradeLooks.ClearOverrides(); base.TearDown(); }

        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator TownStreet()
        {
            yield return OpenBox(BoxStage.Town);
            DayLightDriver.DebugPauseClock(true);
            EnsureTrades(Era.Town);
            yield return null;
            Log("town, as rolled");
            yield return Street("rolled");
            for (int design = 0; design < 4; design++)
            {
                Debug.Log("[925] " + CampCheats.TradeAllTo(design));
                yield return null;
                yield return Street(new[] { "A1", "A2", "C1", "C2" }[design]);
            }
            Debug.Log("[925] " + CampCheats.TradeLooksAsRolled());
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TownFronts()
        {
            yield return OpenBox(BoxStage.Town);
            DayLightDriver.DebugPauseClock(true);
            EnsureTrades(Era.Town);
            yield return null;
            for (int design = 0; design < 4; design++)
            {
                CampCheats.TradeAllTo(design);
                yield return null;
                string tag = new[] { "A1", "A2", "C1", "C2" }[design];
                foreach (var k in Kinds)
                {
                    if (design > 0 && k != PieceKind.Shop && k != PieceKind.Bakery && design != 2) continue; // shared looks: A once, C once
                    var p = Box.layout.pieces.FirstOrDefault(q => q.kind == k && q.grow > 0.95f);
                    if (p == null) { Debug.Log($"[925] town has no {k}"); continue; }
                    foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                    {
                        PeopleView.DebugSetHour(hour);
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Front($"{Dir}front-{k}-{tag}-{label}", p, 0.1f); // close: the parts
                        if (label == "noon") yield return Front($"{Dir}phone-{k}-{tag}-{label}", p, 0.2f); // the player's closest zoom (CameraReach.MinZoom)
                    }
                }
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator VillageSmithy()
        {
            yield return OpenBox(BoxStage.Village);
            DayLightDriver.DebugPauseClock(true);
            EnsureTrades(Era.Village);
            yield return null;
            Log("village");
            foreach (var k in Kinds)
            {
                var p = Box.layout.pieces.FirstOrDefault(q => q.kind == k && q.era == Era.Village && q.grow > 0.95f);
                if (p == null) { Debug.Log($"[925] village has no {k}"); continue; }
                foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                {
                    PeopleView.DebugSetHour(hour);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Front($"{Dir}village-{k}-{label}", p, 0.09f);
                    if (label == "noon") yield return Front($"{Dir}village-phone-{k}-{label}", p, 0.2f);
                }
            }
        }

        IEnumerator Street(string tag)
        {
            var trades = Box.layout.pieces.Where(p => System.Array.IndexOf(Kinds, p.kind) >= 0 && p.era == Era.Town).ToList();
            if (trades.Count == 0) { Debug.Log("[925] no town trade buildings"); yield break; }
            var mid = trades.Aggregate(Vector2.zero, (s, p) => s + p.Pos) / trades.Count;
            var at = trades.OrderBy(p => (p.Pos - mid).sqrMagnitude).First();
            foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
            {
                PeopleView.DebugSetHour(hour);
                yield return new WaitForSecondsRealtime(1f);
                yield return Front($"{Dir}street-{tag}-{label}", at, 0.32f, 34f);
            }
        }

        /// <summary>The cached boxes miss some trades (seed 7's town has no shop and no smithy: a smithy needs a Workshop nudge on an ore
        /// outcrop). Builds the missing ones with the debug build; a smithy is a Workshop whose lot is turned into a Smithy lot (the look
        /// reads the lot kind only). The village gets its smithy only.</summary>
        static void EnsureTrades(Era era)
        {
            var sim = Object.FindAnyObjectByType<SimLayoutSource>().Sim;
            bool Has(LotKind k) => sim.State.settle.lots.Any(l => l.kind == k && !l.retired);
            if (era == Era.Town && !Has(LotKind.Shop)) Debug.Log("[925] " + SimLayoutSource.DebugBuild(BuildingType.Shop));
            if (!Has(LotKind.Smithy))
            {
                var b = sim.DebugBuild(BuildingType.Workshop);
                var lot = sim.State.settle.lots.FirstOrDefault(l => l.buildingId == b.id);
                if (lot != null) lot.kind = LotKind.Smithy;
                Debug.Log($"[925] smithy made on lot {(lot != null ? lot.id : 0)}");
            }
            Debug.Log("[925] " + Box.Refresh()); // refills the layout from the sim (Rebuild only redraws the old one)
        }

        static void Log(string what)
        {
            foreach (var p in Box.layout.pieces.Where(p => System.Array.IndexOf(Kinds, p.kind) >= 0))
            {
                var mb = new MeshBuilder(1);
                Pieces.Draw(mb, p, q => q);
                Debug.Log($"[925] {what}: {p.kind} {p.era} set {p.houseSet} option {p.houseLook + 1} lot {p.w:0.00}x{p.d:0.00}: {mb.TriangleCount} tris");
            }
        }

        /// <summary>A close shot of <paramref name="at"/>'s front (its local -z), from a little to the side (HouseLookShots' Front).</summary>
        IEnumerator Front(string name, PieceData at, float zoom, float pitch = 46f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            // The rig springs its target back into the pan bounds every frame: a lot near the glass (the shop at z -1.05) slid to the back
            // of the frame in the first shots. The rig is switched off for the shot, so the pose set here is the pose shot.
            rig.enabled = false;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.12f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return null;
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            rig.enabled = true;
            CampFrameView.Auto = true;
        }
    }
}
