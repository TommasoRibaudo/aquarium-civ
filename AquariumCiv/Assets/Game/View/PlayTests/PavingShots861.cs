// #861 tweak (merged into polish-p9): real game-view shots of grown towns with a church square and a plaza, for the owner's look at the
// paving (the shader-drawn setts, the paved town roads, the paved centre). Explicit (category "Paving861"): each test grows a box of one seed
// the way Tools/SimTests/ChurchSquareProbe grew the offline renders (the sim stepped a year at a time, eras advanced when ready, until a town
// stands with its church square, its plaza and TownSquare.GrownAt people, then two more years), and shoots it at the game's camera
// (34 degrees), a closer 3/4 on the centre, phone zoom far out, and (one test) in winter.
// Shots to GameDev-media/paving/<seed>-<view>.png (PlayTestBase.Media: Temp/ is emptied when the Editor quits) at a portrait phone size (1179x2556). The pictures are judged by looking at them.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("Paving861"), Explicit("shots, #861 paving look")]
    public class PavingShots861 : PlayTestBase
    {
        static string outDir; // #889: the winter-on-buildings shots write to their own folder
        static string Out => outDir ?? Media + "paving/";
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [TearDown]
        public void Restore()
        {
            TownSquare.DebugGrown = null;
            var rig = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (rig != null) { rig.minZoom = CameraReach.MinZoom; rig.minYaw = -30f; rig.maxYaw = 55f; }
        }

        static IEnumerator GrowTown()
        {
            var sim = Sim;
            var st = sim.Settlement;
            int years = 0;
            for (; years < 130; years++)
            {
                if (sim.State.era == Era.Town && st.ChurchSquare() != null && st.Plaza() != null && sim.State.population >= TownSquare.GrownAt) break;
                SimLayoutSource.Skip(sim, 1f, true);
                if (years % 10 == 9) yield return null;
            }
            SimLayoutSource.Skip(sim, 1f, true);
            Debug.Log("[paving861] " + SimLayoutSource.DebugSkipYears(1f));
            Debug.Log($"[paving861] grew {years + 2} years: year {sim.State.Year:0.0}, {sim.State.era}, pop {sim.State.population}, church square {st.ChurchSquare() != null}, plaza {st.Plaza() != null}");
            yield return Frames(6);
        }

        IEnumerator Town(int seed)
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox("town861", seed, GrowTown);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var s = Sim; var st = s.Settlement;
            Debug.Log($"[paving861] seed {seed}: year {s.State.Year:0.0}, {s.State.era}, pop {s.State.population}, church square {st.ChurchSquare() != null}, plaza {st.Plaza() != null}");
            Assert.AreEqual(Era.Town, s.State.era, "a town");
            var log = new System.Text.StringBuilder();
            SquareCentres.Compute(st, s.State.era, s.State.population, new System.Collections.Generic.List<SquareCentre>(), log);
            Debug.Log($"[paving861] seed {seed} centres (#920: a strip joins squares the free ground left apart):\n{log}");
        }

        /// <summary>The middle of the town's paved centre (box-local x, z): the church square and the plaza, else the green.</summary>
        static Vector2 Centre()
        {
            var st = Sim.Settlement;
            var a = st.ChurchSquare(); var b = st.Plaza();
            if (a != null && b != null) return new Vector2((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f);
            if (a != null) return new Vector2(a.x, a.z);
            return new Vector2(st.GreenX, st.GreenZ);
        }

        static IEnumerator Aim(Vector2? at, float yaw, float pitch, float zoom)
        {
            var rig = Rig; var box = Box;
            rig.CancelFlight();
            rig.minZoom = 0.05f; rig.minYaw = -180f; rig.maxYaw = 180f;
            if (at.HasValue)
            {
                var c = at.Value;
                rig.target = box.Root.TransformPoint(new Vector3(c.x, box.SurfaceHeight(c.x, c.y), c.y));
            }
            rig.yaw = yaw; rig.pitch = pitch; rig.zoom = zoom;
            rig.Apply();
            yield return new WaitForSecondsRealtime(1f);
            rig.Apply();
            yield return null;
        }

        IEnumerator Views(int seed, string suffix = "")
        {
            var rig = Rig;
            Vector3 home = rig.target; float homeZoom = rig.zoom;
            yield return Aim(null, 28f, 34f, homeZoom);
            yield return Shot($"{Out}{seed}-game{suffix}");
            yield return Aim(Centre(), 28f, 40f, 0.32f);
            yield return Shot($"{Out}{seed}-close34{suffix}");
            yield return Aim(Centre(), -20f, 34f, 0.18f);
            yield return Shot($"{Out}{seed}-closer{suffix}");
            rig.target = home;
            yield return Aim(null, 28f, 34f, CameraReach.MaxZoom);
            yield return Shot($"{Out}{seed}-far{suffix}");
        }

        [UnityTest] public IEnumerator Seed7() { yield return Town(7); yield return Views(7); }
        /// <summary>#920: seed 12's church square joins the centre over a paved strip (SquareCentres.Link).</summary>
        [UnityTest] public IEnumerator Seed12() { yield return Town(12); yield return Views(12); }
        [UnityTest] public IEnumerator Seed11() { yield return Town(11); yield return Views(11); }

        /// <summary>The game's box doesn't reach TownSquare.GrownAt people by itself in 130 years (28): the "Square: next size" cheat shows the grown square.</summary>
        IEnumerator Grown(int seed)
        {
            yield return Town(seed);
            Debug.Log("[paving861] " + CampCheats.SquareNextSize());
            yield return new WaitForSecondsRealtime(1f);
            yield return Views(seed, "-grown");
        }
        // ------------------------------------------------ #861 step 2b (vs/861-step2b-townhouses): the move-out houses on the squares
        /// <summary>The game's box grown to town + 20 years (<paramref name="full"/>: to year 130), at hour 11, shot with <see cref="Views"/>
        /// into townhouses/ ("<seed>-<view>-town20" or "-full").</summary>
        IEnumerator Terraces(int seed, bool full)
        {
            outDir = Media + "townhouses/";
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox("town861", seed, () => GrowTerraces(full));
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement;
            Debug.Log($"[townhouses861] seed {seed}: year {Sim.State.Year:0.0}, {Sim.State.era}, pop {Sim.State.population}, square houses {st.SquareHomes().Count}, moves {Sim.State.settle.moves.Count}");
            try { yield return Views(seed, full ? "-full" : "-town20"); }
            finally { outDir = null; }
        }

        static IEnumerator GrowTerraces(bool full)
        {
            var sim = Sim;
            int years = 0, townAt = -1;
            for (; years < 130; years++)
            {
                if (townAt < 0 && sim.State.era == Era.Town) townAt = years;
                if (!full && townAt >= 0 && years - townAt >= 20) break;
                SimLayoutSource.Skip(sim, 1f, true);
                if (years % 10 == 9) yield return null;
            }
            yield return Frames(6);
        }

        [UnityTest] public IEnumerator Townhouses7() { yield return Terraces(7, false); }
        [UnityTest] public IEnumerator Townhouses7Full() { yield return Terraces(7, true); }
        [UnityTest] public IEnumerator Townhouses4242() { yield return Terraces(4242, false); }
        [UnityTest] public IEnumerator Townhouses4242Full() { yield return Terraces(4242, true); }

        /// <summary>The move-out beat by the cheat ("Move a young household to the square now"): a close shot on the new house every 2 s.</summary>
        [UnityTest]
        public IEnumerator TownhouseMoveOut()
        {
            yield return Town(7);
            string said = StoryDirectorView.MoveOutNow();
            Debug.Log("[townhouses861] " + said);
            var st = Sim.Settlement;
            var m = Sim.State.settle.moves[Sim.State.settle.moves.Count - 1];
            var house = st.Lots.Find(l => l.id == m.toLot);
            outDir = Media + "townhouses/";
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    yield return Aim(new Vector2(house.x, house.z), 28f, 36f, 0.2f);
                    yield return Shot($"{Out}moveout-{i}");
                    yield return new WaitForSecondsRealtime(1f);
                }
            }
            finally { outDir = null; }
        }

        [UnityTest] public IEnumerator Seed7Grown() { yield return Grown(7); }
        [UnityTest] public IEnumerator Seed11Grown() { yield return Grown(11); }

        [UnityTest]
        public IEnumerator Seed7Winter()
        {
            yield return Town(7);
            yield return Fb5SeasonShots.ToSeason(3, 2f);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[paving861] winter: season {Shader.GetGlobalVector("_AC_Season")}");
            yield return Views(7, "-winter");
        }

        // ---- #861 church square dress (tree in a stone ring, benches, lamp; the door step; snow on the setts): paving/dress-*.png

        static Vector2 ChurchSq() { var a = Sim.Settlement.ChurchSquare(); Assert.IsNotNull(a, "a church square"); return new Vector2(a.x, a.z); }

        IEnumerator DressViews(int seed, string suffix = "")
        {
            var rig = Rig;
            float homeZoom = rig.zoom;
            yield return Aim(null, 28f, 34f, homeZoom);
            yield return Shot($"{Out}dress-{seed}-game{suffix}");
            yield return Aim(ChurchSq(), 28f, 38f, 0.2f);
            yield return Shot($"{Out}dress-{seed}-square34{suffix}");
            yield return Aim(ChurchSq(), -60f, 38f, 0.2f);
            yield return Shot($"{Out}dress-{seed}-square34b{suffix}");
        }

        [UnityTest] public IEnumerator Dress7() { yield return Town(7); yield return DressViews(7); }
        [UnityTest] public IEnumerator Dress11() { yield return Town(11); yield return DressViews(11); }

        [UnityTest]
        public IEnumerator Dress7Winter()
        {
            yield return Town(7);
            yield return Fb5SeasonShots.ToSeason(3, 2f);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            yield return DressViews(7, "-winter");
        }

        static CampPart PartNow(CampScene sc, int m, float clock)
        {
            float t = clock - sc.t0;
            foreach (var p in sc.parts[m]) if (t >= p.from && t < p.to) return p;
            return null;
        }

        /// <summary>"Church square now", then each bench cheat, shot when its sitters are on the seat (the kid: walking the seat).</summary>
        [UnityTest]
        public IEnumerator DressBenches()
        {
            yield return Benches();
        }

        IEnumerator Benches()
        {
            yield return Town(7);
            Debug.Log("[dress861] " + CampCheats.ChurchSquareNow());
            var sq = Sim.Settlement.ChurchSquare(); Sim.Settlement.Church().Front(out float cfx, out float cfz);
            var items = new System.Collections.Generic.List<SquareItem>();
            ChurchSquareDress.Items(AquariumCiv.Sim.Settle.SquareFurniture.Variant, new Vector2(sq.x, sq.z), new Vector2(cfx, cfz), sq.w * 0.5f, sq.d * 0.5f, items);
            Debug.Log("[dress861] square " + sq.w.ToString("0.00") + "x" + sq.d.ToString("0.00") + ": " + string.Join(", ", items.ConvertAll(i => i.kind.ToString())));
            yield return new WaitForSecondsRealtime(1f);
            var pv = PeopleView.Find();
            var uses = new[] { (CampUse.ChurchBenchSit, "sit"), (CampUse.ChurchBenchChat, "chat"), (CampUse.ChurchBenchKid, "kid") };
            foreach (var (use, name) in uses)
            {
                // each at its natural hour (dress 2: the old ones' sit after the rest-day lunch, CampLife.BenchSitFrom; from 11 h lunch cut one away)
                PeopleView.DebugSetHour(use == CampUse.ChurchBenchSit ? CampLife.BenchSitFrom : use == CampUse.ChurchBenchChat ? 16.9f : 10f);
                yield return null;
                string r = use == CampUse.ChurchBenchSit ? CampCheats.ChurchBenchSitNow() : use == CampUse.ChurchBenchChat ? CampCheats.ChurchBenchChatNow() : CampCheats.ChurchBenchKidNow();
                Debug.Log($"[dress861] {name}: {r}");
                yield return Until(() => pv.Camp.Playing(use), 10f, name + " plays");
                var sc = pv.Camp.Scenes[pv.Camp.Scenes.Count - 1];
                foreach (var s in pv.Camp.Scenes) if (s.use == use) sc = s;
                bool kid = use == CampUse.ChurchBenchKid;
                bool On()
                {
                    for (int m = 0; m < sc.parts.Count; m++)
                    {
                        var p = PartNow(sc, m, pv.Camp.Clock);
                        if (p == null) return false;
                        if (kid ? p.pose != (CampPoseFn)ChurchScenes.BenchBalancePose : p.style != DollStyle.Sit || p.pose == (CampPoseFn)ChurchScenes.BenchSitDownPose) return false;
                    }
                    return true;
                }
                string State()
                {
                    var sb = new System.Text.StringBuilder($"playing {pv.Camp.Playing(use)}, in list {System.Linq.Enumerable.Contains(pv.Camp.Scenes, sc)}, t {pv.Camp.Clock - sc.t0:0.0} of {sc.Length:0.0} (a {sc.a:0.0}):");
                    for (int m = 0; m < sc.parts.Count; m++) { var p = PartNow(sc, m, pv.Camp.Clock); sb.Append($" {sc.keys[m]} {(p == null ? "-" : p.style + "/" + p.from.ToString("0.0") + "-" + p.to.ToString("0.0"))}"); }
                    return sb.ToString();
                }
                Debug.Log($"[dress861] {name}: " + State());
                float waited = 0f;
                while (!On() && waited < 40f)
                {
                    yield return null; waited += Time.unscaledDeltaTime;
                    if ((int)(waited / 5f) != (int)((waited - Time.unscaledDeltaTime) / 5f)) Debug.Log($"[dress861] {name} {waited:0}s: " + State());
                }
                Assert.IsTrue(On(), $"{name} on the bench: " + State());
                if (!kid) yield return new WaitForSecondsRealtime(0.8f);
                for (int m = 0; m < sc.keys.Count; m++)
                {
                    int k = sc.keys[m];
                    var who = k >= 0 ? PersonRef.Notable(k) : PersonRef.Crowd(-k - 1);
                    pv.TryGetDollFacing(who, out var fwd); pv.TryGetDollPosition(who, out var pos);
                    Debug.Log($"[dress861] {name}: {k} at ({pos.x:0.000},{pos.y:0.000}) facing ({fwd.x:0.00},{fwd.y:0.00}); bench at ({sc.p0.x:0.000},{sc.p0.y:0.000}) facing ({sc.p1.x:0.00},{sc.p1.y:0.00}), dot {Vector2.Dot(fwd, sc.p1):0.00}");
                    if (!kid) Assert.Greater(Vector2.Dot(fwd, sc.p1), 0.5f, $"{name}: {k} sits facing the way the bench faces");
                }
                yield return Aim(sc.focus, 28f, 30f, 0.1f);
                yield return Shot($"{Out}dress-bench-{name}");
                yield return Aim(sc.focus, -60f, 30f, 0.1f);
                yield return Shot($"{Out}dress-bench-{name}-b");
            }
        }

        // ---- #861 dress 2: winter on the other settings (sand and bare rock must not whiten: only the ground's earth and grass take
        // snow), and a village's worn earth (its dirt floor ring round the green) in summer and winter

        static IEnumerator ToEra(Era era)
        {
            var src = SimLayoutSource.Find();
            bool wave = src.waveOnEraChange;
            src.waveOnEraChange = false;
            var sim = GameClock.Instance.Sim;
            // year by year like GrowTown (an Explicit media class: no long literal skips, PlayTestRulesTests.LongSkipsOfGameTimeDontGrow)
            for (int y = 0; y < 600 && sim.State.era < era; y++) { SimLayoutSource.Skip(sim, 1f, true); if (y % 10 == 9) yield return null; }
            while (sim.State.era < era && sim.ForceNextEra()) { }
            for (int y = 0; y < 6; y++) SimLayoutSource.Skip(sim, 1f, true);
            sim.CleanAll();
            src.GetComponent<BoxView>().Refresh();
            yield return null;
            src.waveOnEraChange = wave;
        }

        IEnumerator SettingWinter(string setting, string tag)
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenSlice(1179, 2556, 7);
            Debug.Log("[paving861] " + BoxCompleteController.DebugComplete(setting));
            yield return Frames(30);
            if (FirstRunView.Instance != null && FirstRunView.Instance.Active) FirstRunView.DebugSkipAll();
            yield return Frames(4);
            Assert.AreEqual(1, GameClock.Instance.ActiveSim.State.boxIndex, "box 2 in " + setting);
            yield return ToEra(Era.Village);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Aim(null, 28f, 34f, Rig.zoom);
            yield return Shot($"{Out}{tag}-summer");
            yield return Fb5SeasonShots.ToSeason(3, 2f);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement;
            yield return Aim(null, 28f, 34f, Rig.zoom);
            yield return Shot($"{Out}{tag}-winter");
            yield return Aim(new Vector2(st.GreenX, st.GreenZ), 28f, 38f, 0.3f);
            yield return Shot($"{Out}{tag}-winter-close");
        }

        [UnityTest] public IEnumerator DesertWinter() { yield return SettingWinter(BoxSetting.DesertOasis, "desert"); }
        [UnityTest] public IEnumerator MountainWinter() { yield return SettingWinter(BoxSetting.MountainVillage, "mountain"); }

        // ---- #889 winter on buildings (snowcap) together with the paving's snow: a town, and a desert box (nothing wrong turns white)
        [UnityTest]
        public IEnumerator Winter889Town()
        {
            outDir = Media + "889-winter/merged/";
            try { yield return Seed7Winter(); } finally { outDir = null; }
        }
        [UnityTest]
        public IEnumerator Winter889Desert()
        {
            outDir = Media + "889-winter/merged/";
            try { yield return SettingWinter(BoxSetting.DesertOasis, "desert"); } finally { outDir = null; }
        }

        [UnityTest]
        public IEnumerator VillageRing()
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox(BoxStage.Village, 7, livingLand: true);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement;
            var green = new Vector2(st.GreenX, st.GreenZ);
            yield return Aim(null, 28f, 34f, Rig.zoom);
            yield return Shot($"{Out}village-game");
            yield return Aim(green, 28f, 38f, 0.25f);
            yield return Shot($"{Out}village-ring");
            yield return Fb5SeasonShots.ToSeason(3, 2f);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Aim(green, 28f, 38f, 0.25f);
            yield return Shot($"{Out}village-ring-winter");
        }

        // ------------------------------------------------------------------ #861 step 2 before/after (buildings line the squares)
        // The same methods on vs/polish-p9 (before) and vs/861-step2-frontage (after): the side is read from the build (SquareFrontage is
        // the step 2 class). Two times per seed in the game box: about 20 years into the town, and the full growth (GrowTown's stop, year
        // ~130 in the 20-slot box). Views: the game's camera, close and closer on the squares (between the church square and the plaza,
        // or the church square alone when there is no plaza: seed 4242), far. Shots: GameDev-media/861-step2/<seed>-<year>-<view>-<side>.png.
        static string Step2Side()
        {
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetType("AquariumCiv.Sim.Settle.SquareFrontage") != null) return "after";
            return "before";
        }

        static IEnumerator GrowTo(float year)
        {
            var sim = Sim;
            for (int i = 0; i < 200 && sim.State.Year < year; i++)
            {
                SimLayoutSource.Skip(sim, 1f, true);
                if (i % 10 == 9) yield return null;
            }
            Debug.Log($"[step2-861] grew to year {sim.State.Year:0.0}, {sim.State.era}, pop {sim.State.population}, lots {sim.Settlement.Lots.Count}");
            yield return Frames(6);
        }

        IEnumerator Step2Views(int seed)
        {
            var s = Sim; var st = s.Settlement;
            string tag = $"{Media}861-step2/{seed}-{Mathf.RoundToInt(s.State.Year)}-";
            string side = "-" + Step2Side();
            Debug.Log($"[step2-861] seed {seed} {side}: year {s.State.Year:0.0}, {s.State.era}, pop {s.State.population}, lots {st.Lots.Count}, church square {st.ChurchSquare() != null}, plaza {st.Plaza() != null}");
            var rig = Rig;
            Vector3 home = rig.target; float homeZoom = rig.zoom;
            yield return Aim(null, 28f, 34f, homeZoom);
            yield return Shot(tag + "game" + side);
            yield return Aim(Centre(), 28f, 40f, 0.32f);
            yield return Shot(tag + "close" + side);
            yield return Aim(Centre(), -20f, 34f, 0.18f);
            yield return Shot(tag + "closer" + side);
            rig.target = home;
            yield return Aim(null, 28f, 34f, CameraReach.MaxZoom);
            yield return Shot(tag + "far" + side);
        }

        IEnumerator Step2(int seed, float townYear)
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox($"step2-861-y{townYear:0}", seed, () => GrowTo(townYear));
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Step2Views(seed);
            yield return Town(seed);
            yield return Step2Views(seed);
        }

        [UnityTest] public IEnumerator Step2Seed7() { yield return Step2(7, 50f); }
        [UnityTest] public IEnumerator Step2Seed4242() { yield return Step2(4242, 61f); }
    }
}
