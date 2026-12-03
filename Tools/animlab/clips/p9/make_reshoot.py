"""p9 reshoot (2026-12-03): writes the live requests for the scenes the first pass missed. Run: python -I make_reshoot.py
The game clock runs ~0.5 h per real second in setup: set the hour again right before the cheat.
Setup steps may be {"until": expr, "match": regex, "tries": N} (animlab.sh polls every 2 s) instead of fixed "waiting" steps."""
import json, os

HERE = os.path.dirname(os.path.abspath(__file__))
V = "AquariumCiv.View."
OFF = (V + "HitFx.MinPixels = 0f; " + V + "HitFx.MinPuffPixels = 0f; " + V + "KidPlayDirector.BallMinPixels = 0f; "
       + V + "ShowMeDirector.BubblesOn = false; ")
SIM = "var sim = AquariumCiv.Game.GameClock.Instance.ActiveSim; "
SKIP = "return " + V + "FirstRunView.DebugSkipAll() + \" | \" + " + V + "FirstRunView.DebugStatus();"
WOLVES = SIM + "sim.DebugGrowFarWood(); sim.DebugJarsReady(); sim.DebugReadyWolves(); return \"wolves at den \" + sim.DebugPlaceWolves();"
WOLVES_DRAWN = {"until": "((System.Func<string>)(() => { var at = new System.Collections.Generic.List<UnityEngine.Vector3>(); "
                         + V + "WolfView.Instance.LocalPositions(at); return \"wolves drawn \" + at.Count; }))()",
                "match": "wolves drawn [1-9]", "tries": 30}
POND = SIM + "return sim.EcoPondCells > 0 ? \"pond \" + sim.EcoPondCells : " + V + "EcoDebug.Table(0.3f);"
DUCKS_ON_WATER = {"until": "(" + V + "PondLife.Instance.DucksOnWater > 0 ? \"ducks on water \" + " + V
                           + "PondLife.Instance.DucksOnWater : \"pressed: \" + " + V + "CampCheats.Ducklings())",
                  "match": "ducks on water", "tries": 20}
CAMP_STATUS = V + "PeopleView.Find().Camp.Status()"


def camp(hour, kids=3):
    return OFF + "return " + V + f"CampCheats.StageCamp({hour:.1f}f, {kids});"


def hour(h):
    return "return " + V + f"PeopleView.DebugSetHour({h:.1f}f);"


def later(cheat, d=2.0):
    return "return " + V + f"CampCheats.Later({d:.1f}f, () => " + V + f"CampCheats.{cheat}());"


def write(name, issue, notes, setup, **live):
    req = {"name": name, "notes": notes, "animlab": {"issue": issue},
           "live": dict({"seed": 4242, "ecology": 1, "setup": setup, "warm": 0.5, "seconds": 12, "fps": 30, "waitFollow": True,
                         "yaw": 28, "pitch": 36}, **live)}
    with open(os.path.join(HERE, name + ".json"), "w", encoding="utf-8") as fh:
        json.dump(req, fh, indent=1)


CAMP_CAM = dict(follow="camp", span=1.6, closeSpan=0.7, lead=1.0, pitch=32, hide="RitualBubbles")

write("p9-428-ducklings", 428, "B15.c: four ducklings in a line on the bank, a kid waddles behind. Needs a pond (Table) and ducks on the water first.",
      [camp(10), SKIP, POND, "return " + V + "CampCheats.Ducklings();", DUCKS_ON_WATER, hour(10), later("Ducklings")], **CAMP_CAM)
write("p9-428-egg-run", 428, "B15.a: a kid takes an egg from the reeds, the mother duck charges.",
      [camp(10), SKIP, POND, "return " + V + "CampCheats.EggRun();", DUCKS_ON_WATER,
       # the cheat finds "no eggs: the flock is at its floor" with the 2 ducks it places: top the wild flock up first
       SIM + "sim.State.eco.ducks = System.Math.Max(sim.State.eco.ducks, 8); return \"ducks \" + sim.EcoDucks + \", eggs \" + sim.DebugEggsToNests(3);",
       hour(10), later("EggRun")], **CAMP_CAM)
write("p9-430-snare", 430, "B17.d: the snare is checked: a rabbit or an empty loop. The set must finish first.",
      [camp(10), SKIP, "return \"rabbits \" + " + V + "EcoDebug.AddRabbits(6);",
       {"until": V + "CampCheats.SetSnare()", "match": "a snare set at", "tries": 10},
       {"until": "(" + CAMP_STATUS + ".Contains(\"SnareSet\") ? \"setting\" : \"set done\")", "match": "set done", "tries": 40},
       later("CheckSnare")], **CAMP_CAM)

WOLF_CAM = dict(realtime=True, fps=20, hide="RitualBubbles")
write("p9-440-pack-hunt", 440, "B20: the pack hunts a deer, the kill behind the bush, the ravens circle.",
      [camp(10), SKIP, WOLVES, WOLVES_DRAWN, hour(10), "return " + V + "PackHuntView.Instance.DebugHuntNow(true);"],
      follow="go:Hunting wolf|Hunted", span=2.6, closeSpan=1.3, seconds=20, pitch=34, **WOLF_CAM)
write("p9-441-knock", 441, "B21.c: a knock on the glass by the wolves: every wolf within 2 u looks, then bolts. clipfix5: the natural knock (DebugKnockNow, 2 s "
      "in): wolves under the den's trees first trot out to a clear spot at the firelight's edge, facing the camp, then look and bolt.",
      [camp(10), SKIP, WOLVES, WOLVES_DRAWN, "return " + V + "CampCheats.Later(2.0f, () => " + V + "WolfView.Instance.DebugKnockNow());"],
      follow="go:Wolf 0|Wolf 1|Wolf 2|Wolf 3|Wolf 4|Wolf 5|Wolf 6|Wolf 7|Wolf 8|Wolf 9|Grey wolf ", cutaway=True, span=1.8, closeSpan=1.1, seconds=10, pitch=30, **WOLF_CAM)
write("p9-443-trail", 443, "B23: a wolf trails the hunters; the gut pile; the bundle. clipfix5: the wolf now comes out at the wood's edge watching the hunters from the start of the hunt (it was drawn only once a point of their way 1 u back cleared the firelight, never on a short hunt); the camera follows it.",
      [camp(10), SKIP, WOLVES, "return \"rabbits \" + " + V + "EcoDebug.AddRabbits(6);", WOLVES_DRAWN,
       hour(10), "return " + V + "WolfTrailView.Instance.DebugTrailNow();"],
      follow="go:Trailing wolf", span=2.6, closeSpan=1.2, seconds=20, pitch=32, **WOLF_CAM)  # clipfix5: the wolf is out at the wood's edge from the hunt's start
write("p9-446-pen-guard", 446, "B26: the pen guard night: a dog keeps watch by the pen, the wolves come and the dog barks them off. "
      "Chain: a pond, ducks, the pen, a grown dog, 'Wolves at the pen now' (with a dog the guard waits for 'Ask: pen'), the guard set to "
      "Dogs (what answering 'Ask: pen' with the dogs does), then 'Pen guard night now'.",
      [camp(20), SKIP, POND, SIM + "return " + V + "EcoDebug.DucksNow() + \" | fish \" + sim.DebugFishFull();",
       SIM + "var r = sim.DebugDuckPenNow(); " + V + "PeopleView.Find()?.Planner?.Invalidate(); return r;",
       WOLVES, "return " + V + "CampCheats.BigDogNow();", WOLVES_DRAWN,
       "return " + V + "CampCheats.PenWolvesNow();",
       {"until": V + "CampCheats.PenWolvesStatus()", "match": "tracks [1-9]", "tries": 30},
       SIM + "sim.State.eco.penGuard = 2; return \"guard \" + sim.DuckPenGuard;",
       "return " + V + "CampCheats.PenGuardNow();"],
      # the guard night is no CampScene with a hit (lead waited 30 s on "no scene") and "camp" framed the fire: follow the dog and the pen wolves
      follow="go:Pen wolf |Dog ", span=2.0, closeSpan=1.1, seconds=12, pitch=34, realtime=True, fps=20, hide="RitualBubbles", cutaway=True)

# #441 white wolf with the per-frame fire probe (441/fire-v5.tsv)
PROBE = ("var pv = " + V + "PeopleView.Find(); var box = UnityEngine.Object.FindAnyObjectByType<" + V + "BoxView>(); "
         "string dir = \"F:/GameDev-media/signoff-p9/441\"; System.IO.Directory.CreateDirectory(dir); "
         "string tsv = dir + \"/fire-v5.tsv\", sum = dir + \"/fire-v5-summary.txt\"; "
         "var log = new System.Text.StringBuilder(\"s\\tframe\\tcast_min\\tbystander_min\\tcast_n\\tbystander_n\\tcast_under\\tbystander_under\\n\"); "
         "float minCast = 99f, minBy = 99f; int frames = 0, lastF = -1, nearCast = 0, nearBy = 0; "
         "var worst = new System.Collections.Generic.Dictionary<int, string>(); "
         "UnityEditor.EditorApplication.CallbackFunction cb = null; cb = () => { "
         "if (!UnityEngine.Application.isPlaying) { UnityEditor.EditorApplication.update -= cb; return; } "
         "if (UnityEngine.Time.frameCount == lastF) return; lastF = UnityEngine.Time.frameCount; "
         "var sc = " + V + "StagedMoments.LastScene; if (sc == null || sc.kind != AquariumCiv.Sim.MomentKind.WhiteWolf) return; "
         "float s = AquariumCiv.Life.LifeClock.RealSecondsBetween(sc.start, pv.Now.hour); if (s < 0f || pv.Now.hour > sc.end) return; "
         "float fx = sc.plan.geo.fireX, fz = sc.plan.geo.fireZ; frames++; float fc = 99f, fb = 99f; int nc = 0, nb = 0; string uc = \"\", ub = \"\"; "
         "foreach (var p in pv.Planner.People) { if (!pv.TryGetDollFeet(p, out var w)) continue; var l = box.Root.InverseTransformPoint(w); "
         "float d = UnityEngine.Mathf.Sqrt((l.x - fx) * (l.x - fx) + (l.z - fz) * (l.z - fz)); "
         "bool cast = sc.plan.members.Exists(m => m.key == p.Key) && !sc.released.Contains(p.Key); "
         "if (cast) { fc = UnityEngine.Mathf.Min(fc, d); nc++; } else { fb = UnityEngine.Mathf.Min(fb, d); nb++; } if (s < 0.6f) continue; "
         "if (cast) { minCast = UnityEngine.Mathf.Min(minCast, d); if (d < 0.39f - 0.005f) { nearCast++; uc += p.Key + \":\" + d.ToString(\"0.000\") + \" \"; worst[p.Key] = \"cast \" + p + \" \" + d.ToString(\"0.000\") + \" at \" + s.ToString(\"0.0\") + \" s\"; } } "
         "else { minBy = UnityEngine.Mathf.Min(minBy, d); if (d < 0.45f - 0.005f) { nearBy++; ub += p.Key + \":\" + d.ToString(\"0.000\") + \" \"; worst[p.Key] = \"bystander \" + p + \" \" + d.ToString(\"0.000\") + \" at \" + s.ToString(\"0.0\") + \" s\"; } } } "
         "var ci = System.Globalization.CultureInfo.InvariantCulture; "
         "log.Append(s.ToString(\"0.000\", ci)).Append('\\t').Append(UnityEngine.Time.frameCount).Append('\\t').Append(fc.ToString(\"0.000\", ci)).Append('\\t').Append(fb.ToString(\"0.000\", ci)).Append('\\t').Append(nc).Append('\\t').Append(nb).Append('\\t').Append(uc.Trim()).Append('\\t').Append(ub.Trim()).Append('\\n'); "
         "if (frames % 10 == 0) { System.IO.File.WriteAllText(tsv, log.ToString()); System.IO.File.WriteAllText(sum, "
         "\"white wolf live probe (village seed 4242), per frame min feet-to-fire distance; rule after the first 0.6 s: cast >= 0.39 u, others >= 0.45 u\\n\" + "
         "\"frames \" + frames + \"; after 0.6 s: cast min \" + minCast.ToString(\"0.000\", ci) + \" (\" + nearCast + \" doll-frames under 0.385), bystanders min \" + minBy.ToString(\"0.000\", ci) + \" (\" + nearBy + \" doll-frames under 0.445)\\n\" + string.Join(\"\\n\", worst.Values) + \"\\n\"); } }; "
         "UnityEditor.EditorApplication.update += cb; return \"white wolf probe armed\";")
write("p9-441-white-wolf", 441, "B21.d: the white wolf on the high ground at dusk; everyone looks; it howls; it is gone. Village seed 4242. "
      "A per-frame probe writes F:/GameDev-media/signoff-p9/441/fire-v5.tsv (+ -summary.txt).",
      ["AquariumCiv.View.CampLife.LabYaw = 28f; " + OFF + "return " + V + "CampCheats.StageVillage(17.4f, false, 4);", SKIP,
       WOLVES, WOLVES_DRAWN, hour(17.4), PROBE,
       {"until": "(" + V + "StagedMoments.LastScene != null && " + V + "StagedMoments.LastScene.kind == AquariumCiv.Sim.MomentKind.WhiteWolf ? \"white wolf playing\" : "
                 + V + "WolfNightView.Instance.DebugWhiteWolfNow())", "match": "white wolf playing", "tries": 8}],
      follow="fire", span=2.6, closeSpan=1.3, seconds=30, pitch=38, warm=0.2, waitFollow=False, realtime=True, fps=20, hide="RitualBubbles")

# #861 the bench uses (town seed 4242), the camera at the church's front, roofs cut away, symbol bubbles hidden
def bench(name, notes, h, cheat, turn=0):
    write(name, 861, notes,
          ["AquariumCiv.View.CampLife.LabYaw = 28f; " + OFF + "return " + V + f"CampCheats.StageVillage({h:.1f}f, true, 4);", SKIP,
           {"until": V + "CampCheats.ChurchSquareNow()", "match": "church square (stands|placed)", "tries": 10},
           "var y = " + V + "CampCheats.FrontYaw(" + V + f"PieceKind.Church); AquariumCiv.EditorTools.AnimLabLive.YawOverride = y + {turn:.1f}f; return \"yaw \" + y;",
           hour(h), later(cheat)],
          follow="camp", span=1.5, closeSpan=0.6, lead=1.0, pitch=34, cutaway=True, hide="RitualBubbles")


bench("p9-861-bench-sit", "#861: old ones sit on the church square bench, as after the service. The camera turns 60 deg off the church "
      "front: from the front a roof covers this bench (the cutaway does not hide it).", 13.0, "ChurchBenchSitNow", turn=-60)
bench("p9-861-bench-chat", "#861: a pair sits on a bench and talks in turns, a laugh halfway (the evening use).", 18.0, "ChurchBenchChatNow")
bench("p9-861-bench-kid", "#861: a kid climbs a bench, walks it arms out, waves and jumps off.", 11.0, "ChurchBenchKidNow")
