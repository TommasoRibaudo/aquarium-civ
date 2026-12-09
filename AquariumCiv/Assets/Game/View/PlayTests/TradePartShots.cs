// B87 / B90 (#928, #932) look-first shots: the parts that follow the hour as the game draws them, open (12 h) and shut (20 h).
//   bash Tools/shot.sh TradePartShots.Town      (the AS2 / CS1 plaza stalls' shutters; a shop's and a bakery's counter, designs A2 and C1)
//   bash Tools/shot.sh TradePartShots.Village   (CV1's fish rack: bare at 6 h, the catch at 12 h, bare at 20 h)
// Files: Temp/agent/tradeparts-*.png; the log line "[B87/B90] <hour> h: ..." says what each part shows.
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
    [Explicit("shots: bash Tools/shot.sh TradePartShots.<Method>")]
    public class TradePartShots : PlayTestBase
    {
        float yawOff = 25f;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); TradeLooks.ClearOverrides(); ShowMeDirector.BubblesOn = false; }
        public override void TearDown() { CampLife.OnlyCheats = false; MarketLooks.Forced = null; TradeLooks.ClearOverrides(); DayLightDriver.DebugPauseClock(false); base.TearDown(); }

        IEnumerator AtHours(string name, PieceData p, float zoom, float pitch, Vector2 local, params float[] hours)
        {
            foreach (float h in hours)
            {
                Debug.Log("[B87/B90] " + CampCheats.TradePartsAt(h));
                yield return new WaitForSecondsRealtime(1f);
                yield return Front($"tradeparts-{name}-{h:00}h", p, zoom, pitch, local);
            }
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Town()
        {
            yield return OpenBox(BoxStage.Town);
            CampLife.OnlyCheats = true;
            Debug.Log("[B87] " + CampCheats.PlazaNow());
            yield return new WaitForSecondsRealtime(1f);
            PieceData stall = null;
            for (int i = 0; i < 12 && stall == null; i++)
            {
                stall = Box.layout.pieces.FirstOrDefault(q => q.kind == PieceKind.Stall && q.era >= Era.Town && MarketLooks.StallOf(q) is StallDesign.AS2 or StallDesign.CS1);
                if (stall == null) { Debug.Log("[B87] " + CampCheats.StallsReroll()); yield return null; }
            }
            if (stall != null) yield return AtHours("stall-" + MarketLooks.StallOf(stall), stall, 0.07f, 30f, Vector2.zero, 12f, 20f);
            else Debug.Log("[B87] no AS2 / CS1 stall after 12 rerolls");
            var sim = Object.FindAnyObjectByType<SimLayoutSource>().Sim;
            if (!sim.State.settle.lots.Any(l => l.kind == LotKind.Shop && !l.retired)) Debug.Log("[B90] " + SimLayoutSource.DebugBuild(BuildingType.Shop));
            Debug.Log("[B90] " + Box.Refresh());
            foreach (int design in new[] { 1, 2 }) // A2 (the canopy), C1
            {
                Debug.Log("[B90] " + CampCheats.TradeAllTo(design));
                yield return new WaitForSecondsRealtime(0.5f);
                string tag = new[] { "A1", "A2", "C1", "C2" }[design];
                foreach (var k in new[] { PieceKind.Shop, PieceKind.Bakery })
                {
                    var p = Box.layout.pieces.FirstOrDefault(q => q.kind == k && q.era == Era.Town && q.grow > 0.95f);
                    if (p == null) { Debug.Log($"[B90] the town has no {k}"); continue; }
                    yield return AtHours($"{k}-{tag}", p, 0.08f, 50f, new Vector2(-0.1f, -0.15f), 12f, 20f); // the counter, left of the door
                }
            }
            CloseSlice();
        }

        /// <summary>The shutter cheat at 8 h: the stall keeps its shutter up after the beat (logs what the parts show).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ShutterCheat()
        {
            yield return OpenBox(BoxStage.Town);
            CampLife.OnlyCheats = true;
            Debug.Log("[B87] " + CampCheats.PlazaNow());
            for (int i = 0; i < 12 && !CampCheats.PlazaShutterStall().StartsWith("ready"); i++) yield return null;
            Debug.Log("[B87] before " + CampCheats.TradePartsAt(8.05f));
            yield return null;
            Debug.Log("[B87] cheat " + CampCheats.StallShuttersUp());
            for (int i = 1; i <= 12; i++) { yield return new WaitForSeconds(1f); if (i % 2 == 0) Debug.Log("[B87] +" + i + " s " + CampCheats.TradePartsNow()); } // a log every 2 s (no fixed wait over 1 s: PlayTestRulesTests)
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Village()
        {
            yield return OpenBox(BoxStage.Village);
            CampLife.OnlyCheats = true;
            Debug.Log("[B87] " + CampCheats.MarketLookSet(MarketLook.CV1));
            yield return new WaitForSecondsRealtime(1f);
            var p = Box.layout.pieces.FirstOrDefault(q => q.kind == PieceKind.Market && q.era == Era.Village);
            if (p == null) { Debug.Log("[B87] the village has no market"); CloseSlice(); yield break; }
            var fishMesh = Box.TradePartsMesh(p, false, 3);
            Debug.Log($"[B87] CV1 at ({p.x:0.00}, {p.z:0.00}) yaw {p.yaw:0}: 3 fish = {(fishMesh != null ? fishMesh.vertexCount : 0)} verts, bounds {(fishMesh != null ? fishMesh.bounds.ToString() : "-")}");
            yawOff = -80f;
            yield return AtHours("rack-CV1", p, 0.05f, 55f, new Vector2(MarketPartGeo.RackX, 0f), 6f, 12f, 20f);
            yawOff = 25f; // the rack at the store's right
            CloseSlice();
        }

        /// <summary>A close shot of <paramref name="at"/>'s front (its local -z), from a little to the side (TradesLookShots' Front).</summary>
        IEnumerator Front(string name, PieceData at, float zoom, float pitch, Vector2 local)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.03f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.enabled = false; // docs/tooling.md: the pan limits pull a target near the glass back every frame
            var off = Quaternion.Euler(0f, at.yaw, 0f) * new Vector3(local.x, 0f, local.y);
            float tx = at.x + off.x, tz = at.z + off.z;
            rig.target = box.transform.TransformPoint(new Vector3(tx, box.land.Height(tx, tz) + 0.1f, tz));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + yawOff); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return null;
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            rig.enabled = true;
            CampFrameView.Auto = true;
        }
    }
}
