using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#894 #895 house looks, sets A and C, in the game: a village and a town at look 0 and 1 in each lean, a young town (the
    /// middle upgraded, the outskirts still village homes), the taverns of each set, close shots at phone size, noon / dusk / night, the
    /// turf roof through the seasons. Logs the rebuild cost of "All homes" and the triangles of the homes (new looks vs the old
    /// Pieces.House). Shots: Temp/agent/houses-ac-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("HouseLookShots")]
    public class HouseLookShots : PlayTestBase
    {
        const string Dir = "houses-ac-";

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Village() { yield return Stage(BoxStage.Village, "village"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Town() { yield return Stage(BoxStage.Town, "town"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator YoungTown()
        {
            yield return OpenBox(BoxStage.Town);
            DayLightDriver.DebugPauseClock(true);
            yield return SetLean(HouseSet.A);
            // the middle upgraded (town looks 0 and 1), the outskirts still village homes (looks 0 and 1)
            var lots = Sim.Settlement.Lots.Where(l => !l.retired && l.lookMonth >= 0 && Encyclopedia.IsHome(l.kind)).ToList();
            var mid = lots.Aggregate(Vector2.zero, (s, l) => s + new Vector2(l.x, l.z)) / Mathf.Max(1, lots.Count);
            var byDist = lots.OrderBy(l => (new Vector2(l.x, l.z) - mid).sqrMagnitude).ToList();
            for (int i = 0; i < byDist.Count; i++)
            {
                var l = byDist[i];
                bool inner = i < byDist.Count / 2;
                l.lookEra = inner ? Era.Town : Era.Village;
                l.look = i % 3 == 0 ? 0 : 1;
                l.houseSet = i % 2 == 0 ? HouseSet.A : HouseSet.C;
            }
            Box.Refresh();
            yield return null;
            Debug.Log($"[894] young town: {byDist.Count} homes, {byDist.Count / 2} town looks in the middle");
            foreach (var (hour, label) in new[] { (12f, "noon"), (19f, "dusk"), (21.5f, "night") })
                yield return Framed($"{Dir}youngtown-{label}", hour);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TurfSeasons()
        {
            yield return OpenBox(BoxStage.Village);
            DayLightDriver.DebugPauseClock(true);
            CampCheats.AllHomesToLook(0);
            foreach (var l in Sim.Settlement.Lots) if (!l.retired && l.lookMonth >= 0 && Encyclopedia.IsHome(l.kind)) Sim.DebugSetHouseSet(l.id, HouseSet.C);
            Box.Refresh();
            yield return null;
            for (int s = 0; s < 5; s++)
            {
                var season = LifeClock.SeasonOf(Sim.State.month);
                PeopleView.DebugSetHour(12f);
                yield return new WaitForSecondsRealtime(1f);
                yield return Close($"{Dir}turf-{s}{season}", NearGreen(), 0.3f);
                Debug.Log($"[894] turf {season}: snow {SeasonLook.Snow:0.00}");
                Debug.Log("[894] " + EcoDebug.SkipToNextSeason());
                Box.Refresh();
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        IEnumerator Stage(BoxStage stage, string name)
        {
            yield return OpenBox(stage);
            DayLightDriver.DebugPauseClock(true);
            var homes = Box.layout.pieces.Count(p => p.kind == PieceKind.Home);
            Debug.Log($"[894] {name}: {homes} homes, lean {Sim.Settlement.Lean}");
            Triangles(name, "before");
            foreach (var lean in new[] { HouseSet.A, HouseSet.C })
            {
                yield return SetLean(lean);
                for (int look = 0; look <= 1; look++)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    string what = CampCheats.AllHomesToLook(look);
                    sw.Stop();
                    float worst = 0f;
                    for (int f = 0; f < 20; f++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    Debug.Log($"[894] {name} lean {lean} look {look}: {what}; All homes took {sw.Elapsed.TotalMilliseconds:0.0} ms in the call, worst frame after {worst * 1000f:0.0} ms");
                    if (look == 1 || lean == HouseSet.A) Triangles(name, $"lean{lean}-look{look}");
                    foreach (var (hour, label) in new[] { (12f, "noon"), (19f, "dusk"), (21.5f, "night") })
                    {
                        yield return Framed($"{Dir}{name}-lean{lean}-look{look}-{label}", hour);
                        if (label != "night") yield return Close($"{Dir}{name}-lean{lean}-look{look}-{label}-close", NearGreen(), 0.22f);
                    }
                }
                // the tavern of this set (the tavern follows the box's lean)
                var tav = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Tavern);
                if (tav != null)
                    foreach (var (hour, label) in new[] { (12f, "noon"), (19f, "dusk") })
                    {
                        PeopleView.DebugSetHour(hour);
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Close($"{Dir}{name}-tavern{lean}-{label}", tav, 0.26f);
                    }
            }
        }

        /// <summary>Every look face-on (the camera turned to the door side), at phone zoom: noon and night. Village box: village looks and
        /// tavern; town box: town looks and tavern. Doors must read; no timber over a door or window; windows lit at night.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator FrontsVillage() { yield return Fronts(BoxStage.Village, "village"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator FrontsTown() { yield return Fronts(BoxStage.Town, "town"); }

        /// <summary>#1028 (feedback#139): each look's gable end at noon, close and low, where the roof meets the gable (a see-through
        /// slit before the fix).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Gables()
        {
            foreach (var (stage, name) in new[] { (BoxStage.Village, "village"), (BoxStage.Town, "town") })
            {
                yield return OpenBox(stage);
                DayLightDriver.DebugPauseClock(true);
                PeopleView.DebugSetHour(12f);
                var lots = Sim.Settlement.Lots.Where(l => !l.retired && l.lookMonth >= 0 && Encyclopedia.IsHome(l.kind)).ToList();
                foreach (var set in new[] { HouseSet.A, HouseSet.C })
                {
                    yield return SetLean(set);
                    foreach (var l in lots) Sim.DebugSetHouseSet(l.id, set);
                    for (int look = 0; look <= 1; look++)
                    {
                        CampCheats.AllHomesToLook(look);
                        yield return null;
                        yield return Front($"{Dir}gable-{name}-{set}{look}", NearGreen(), 0.2f, 22f, 110f);
                    }
                }
            }
        }

        IEnumerator Fronts(BoxStage stage, string name)
        {
            yield return OpenBox(stage);
            DayLightDriver.DebugPauseClock(true);
            var lots = Sim.Settlement.Lots.Where(l => !l.retired && l.lookMonth >= 0 && Encyclopedia.IsHome(l.kind)).ToList();
            foreach (var set in new[] { HouseSet.A, HouseSet.C })
            {
                yield return SetLean(set);
                foreach (var l in lots) Sim.DebugSetHouseSet(l.id, set);
                for (int look = 0; look <= 1; look++)
                {
                    CampCheats.AllHomesToLook(look);
                    yield return null;
                    var home = NearGreen();
                    foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                    {
                        PeopleView.DebugSetHour(hour);
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Front($"{Dir}front-{name}-{set}{look}-{label}", home, 0.3f);
                        if (label == "noon") yield return Front($"{Dir}front-{name}-{set}{look}-near", home, 0.2f);
                    }
                }
                CampCheats.AllHomesToLook(0);
                for (int f = 0; f < 10; f++) yield return null;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                string up = CampCheats.HouseUpgradeNow();
                sw.Stop();
                float worst = 0f;
                for (int f = 0; f < 20; f++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                Debug.Log($"[894] {name} set {set} one upgrade: {up}; {sw.Elapsed.TotalMilliseconds:0.0} ms in the call, worst frame after {worst * 1000f:0.0} ms");
                var tav = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Tavern && p.grow > 0.95f);
                Debug.Log($"[894] {name} tavern: {(tav == null ? "none" : $"{tav.houseSet} {tav.era} lot {tav.w:0.00}x{tav.d:0.00}")}");
                if (tav != null)
                    foreach (var (hour, label) in new[] { (12f, "noon"), (19f, "dusk"), (21.5f, "night") })
                    {
                        PeopleView.DebugSetHour(hour);
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Front($"{Dir}front-{name}-tavern{set}-{label}", tav, 0.2f, 60f); // from above: the market stands in front of it
                    }
            }
        }

        /// <summary>A close shot of <paramref name="at"/>'s front (its local -z, where the door is), from a little to the side.</summary>
        IEnumerator Front(string name, PieceData at, float zoom, float pitch = 30f, float turn = 20f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f; // the player's turn is -30..55: a shot may look from any side
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.12f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + turn); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }

        IEnumerator SetLean(HouseSet lean)
        {
            if (Sim.Settlement.Lean != lean) CampCheats.FlipHouseLean();
            yield return null;
            Debug.Log($"[894] lean now {Sim.Settlement.Lean}");
        }

        static PieceData NearGreen()
        {
            var homes = Box.layout.pieces.Where(p => p.kind == PieceKind.Home).ToList();
            var green = homes.Aggregate(Vector2.zero, (s, p) => s + p.Pos) / homes.Count;
            return homes.OrderBy(p => (p.Pos - green).sqrMagnitude).First();
        }

        IEnumerator Framed(string name, float hour)
        {
            PeopleView.DebugSetHour(hour);
            yield return new WaitForSecondsRealtime(1f);
            CampFrameView.Auto = true;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(name);
        }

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

        /// <summary>The homes' and taverns' triangles as drawn now, and as the old Pieces.House drew them (dev before #894), and the whole
        /// box's chunk meshes.</summary>
        static void Triangles(string name, string tag)
        {
            int homes = 0, nowT = 0, oldT = 0;
            foreach (var p in Box.layout.pieces)
            {
                if (p.kind != PieceKind.Home && p.kind != PieceKind.Tavern) continue;
                if (p.era == Era.Camp) continue;
                var mb = new MeshBuilder(1);
                if (p.kind == PieceKind.Home) Pieces.HomeLook(mb, p); else Pieces.TavernLook(mb, p);
                nowT += mb.TriangleCount;
                var ob = new MeshBuilder(1);
                OldLook(ob, p);
                oldT += ob.TriangleCount;
                if (p.kind == PieceKind.Home) homes++;
            }
            int boxT = 0;
            foreach (var mf in Box.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.sharedMesh.isReadable) boxT += (int)(mf.sharedMesh.GetIndexCount(0) / 3);
            Debug.Log($"[894] triangles {name} {tag}: {homes} homes + taverns now {nowT}, old Pieces.House {oldT}; box chunk meshes {boxT} (old houses would make it {boxT - nowT + oldT})");
        }

        /// <summary>dev's home and tavern before #894 (Pieces.Draw's Home and Tavern cases), for the triangle count.</summary>
        static void OldLook(MeshBuilder mb, PieceData p)
        {
            float w = p.w, d = p.d;
            bool town = p.era == Era.Town;
            Vector3 Front(float depth) => new(0, 0, -d / 2f + 0.02f + depth / 2f);
            if (p.kind == PieceKind.Home)
            {
                int storeys = p.storeys > 0 ? p.storeys : town ? 2 : 1;
                float hd = Mathf.Min(d * 0.9f, town ? 0.32f : 0.42f), hw = w * 0.92f;
                float wallH = storeys > 1 ? 0.2f : town ? 0.27f : 0.3f;
                float roofH = Mathf.Clamp(hd * 0.62f, 0.2f, 0.3f);
                Pieces.House(mb, Front(hd), hw, hd, wallH, roofH, Pieces.Wall(p.seed), Pieces.RoofColor(p.roof, p.seed, p.era), p.chimney, true, storeys, Pieces.Phase(p.seed), glass: town);
                return;
            }
            Pieces.House(mb, Front(0.34f), w * 0.9f, 0.34f, town ? 0.2f : 0.28f, 0.26f, Palette.PlasterWarm, town ? Palette.Terracotta : Palette.Thatch, true, true, town ? 2 : 1, Pieces.Phase(p.seed), glass: town);
            var sign = new Vector3(w * 0.5f, 0, -d / 2f + 0.02f);
            mb.Box(sign + new Vector3(0, 0.16f, 0), new Vector3(0.02f, 0.32f, 0.02f), Palette.Timber);
            mb.Box(sign + new Vector3(-0.05f, 0.27f, 0), new Vector3(0.08f, 0.06f, 0.01f), Palette.Ember);
            mb.Box(new Vector3(-w * 0.25f, 0.04f, -d / 2f + 0.01f), new Vector3(0.18f, 0.016f, 0.05f), Palette.WoodLight);
            if (town) { Pieces.Barrel(mb, new Vector3(w * 0.32f, 0, -d / 2f + 0.03f)); Pieces.Barrel(mb, new Vector3(w * 0.42f, 0, -d / 2f + 0.07f)); }
        }
    }
}
