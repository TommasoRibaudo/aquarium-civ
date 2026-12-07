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

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); TradeLooks.ClearOverrides(); }
        public override void TearDown() { TradeLooks.ClearOverrides(); base.TearDown(); }

        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator TownStreet()
        {
            yield return OpenBox(BoxStage.Town);
            DayLightDriver.DebugPauseClock(true);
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
                        yield return Front($"{Dir}front-{k}-{tag}-{label}", p, 0.26f);
                    }
                }
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator VillageSmithy()
        {
            yield return OpenBox(BoxStage.Village);
            DayLightDriver.DebugPauseClock(true);
            Log("village");
            foreach (var k in Kinds)
            {
                var p = Box.layout.pieces.FirstOrDefault(q => q.kind == k && q.era == Era.Village && q.grow > 0.95f);
                if (p == null) { Debug.Log($"[925] village has no {k}"); continue; }
                foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                {
                    PeopleView.DebugSetHour(hour);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Front($"{Dir}village-{k}-{label}", p, 0.26f);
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
                yield return Front($"{Dir}street-{tag}-{label}", at, 0.55f, 34f);
            }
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
        IEnumerator Front(string name, PieceData at, float zoom, float pitch = 30f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.12f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
