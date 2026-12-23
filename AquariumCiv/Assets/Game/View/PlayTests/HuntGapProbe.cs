using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1078: how far the rabbit on screen is from where the hunt says it is, at the wind-up, the throw and the landing, and the
    /// longest jump it makes in one frame round the hit. Measures and logs; nothing is asserted.</summary>
    [Explicit("Measurement (#1078)"), Category("HuntView")]
    public class HuntGapProbe : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        [UnityTest, Timeout(900000)]
        public IEnumerator Gap()
        {
            UseLivingLand(true);
            foreach (bool late in new[] { false, true }) foreach (int seed in new[] { 4242, 7 })
            {
                LifePlanner.LateAim = late;
                yield return OpenSlice(seed: seed);
                var rv = RabbitView.Instance;
                PeopleView.DebugSetHour(9f);
                foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z);
                EcoDebug.SkipSeasons(1); EcoDebug.OpenCampGate();
                for (int i = 0; i < 12 && Sim.State.era != Era.Camp; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
                EcoDebug.AddRabbits(8);
                for (int calm = 0, f = 0; calm < 60 && f < 900; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
                yield return WaitAtMost(() => !rv.SignPlaying && rv.Shown >= 3, 15f);
                var pv = PeopleView.Find();
                for (int day = 0; day < 2; day++)
                {
                    PeopleView.DebugSetHour(6.5f);
                    if (day == 0) for (int k = 0; k < 3; k++) EcoDebug.MakeHunter();
                    yield return Frames(10);
                    pv.Planner.Rabbits = null; yield return null; // plan the day again, with the hunters
                    var knocked = new HashSet<HuntPlan>();
                    long today = pv.Now.day; int hunts = 0, jumps = 0; string log = "";
                    var last = new Dictionary<int, Vector3>(); var stage = new Dictionary<HuntPlan, int>(); float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < 75f && pv.Now.day == today && pv.Now.hour < 19.5f)
                    {
                        float h = pv.Now.hour; HuntPlan near = null; float wait = 99f;
                        foreach (var q in pv.Planner.HuntsOn(today)) if (h < q.landHour + 0.06f && q.strikeStart - h < wait) { wait = q.strikeStart - h; near = q; }
                        bool close = near != null && wait < 0.12f;
                        pv.timeScale = close ? 1f : near != null && wait < 1.2f ? 6f : 20f;
                        if (day == 1 && near != null && wait < 1.6f && wait > 0.3f && knocked.Add(near)) log += $" (knock: {rv.DebugStartleAll()} run)";
                        yield return null;
                        if (near == null || !close) { last.Clear(); continue; }
                        h = pv.Now.hour; stage.TryGetValue(near, out int st);
                        if (rv.TryGetPosition(near.rabbitId, out var p))
                        {
                            float gap = new Vector2(p.x - near.targetX, p.z - near.targetZ).magnitude;
                            if (st == 0 && h >= near.strikeStart) { hunts++; stage[near] = st = 1; log += $" | {h:0.0}h rabbit {near.rabbitId}{(near.IsRetry ? " (second try)" : "")} wind-up {gap:0.00}"; }
                            if (st == 1 && h >= near.releaseHour) { stage[near] = st = 2; log += $" throw {gap:0.00}{(near.gaveUp ? " gave up" : "")}"; }
                        }
                        else if (st == 0 && h >= near.strikeStart) { stage[near] = 1; log += $" | {h:0.0}h rabbit {near.rabbitId} not on screen"; }
                        foreach (int id in new List<int>(rv.Field.Alive) { near.rabbitId })
                        {
                            if (!rv.TryGetPosition(id, out var w)) { last.Remove(id); continue; }
                            if (last.TryGetValue(id, out var was)) { float jmp = new Vector2(w.x - was.x, w.z - was.z).magnitude; if (jmp > 0.12f) { jumps++; log += $" JUMP {jmp:0.00} of {(id == near.rabbitId ? "the target" : "another")} {(h < near.landHour ? "before" : "at")} the landing"; } }
                            last[id] = w;
                        }
                    }
                    pv.timeScale = 1f;
                    Debug.Log($"[1078] late {late} seed {seed} day {day}: {hunts} hunts thrown, {jumps} jumps{log}");
                }
                CloseSlice();
            }
            LifePlanner.LateAim = true;
        }

        /// <summary>The same hunt, first as it was and then with the late choice, a picture every tenth of a second from the wind-up on
        /// (<c>hunt-before-NN.png</c>, <c>hunt-after-NN.png</c>).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Film()
        {
            UseLivingLand(true);
            foreach (bool late in new[] { false, true })
            {
                LifePlanner.LateAim = late;
                yield return OpenSlice(seed: 7);
                var rv = RabbitView.Instance;
                PeopleView.DebugSetHour(9f);
                foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z);
                EcoDebug.SkipSeasons(1); EcoDebug.OpenCampGate();
                for (int i = 0; i < 12 && Sim.State.era != Era.Camp; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
                EcoDebug.AddRabbits(8);
                for (int calm = 0, f = 0; calm < 60 && f < 900; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
                yield return WaitAtMost(() => !rv.SignPlaying && rv.Shown >= 3, 15f);
                var pv = PeopleView.Find();
                PeopleView.DebugSetHour(6.5f);
                for (int k = 0; k < 3; k++) EcoDebug.MakeHunter();
                yield return Frames(10);
                pv.Planner.Rabbits = null; yield return null;
                long today = pv.Now.day; HuntPlan plan = null; float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 90f && pv.Now.day == today && plan == null)
                {
                    float h = pv.Now.hour; HuntPlan near = null; float wait = 99f;
                    foreach (var q in pv.Planner.HuntsOn(today)) if (!q.resolved && !q.gaveUp && h < q.releaseHour && q.strikeStart - h < wait) { wait = q.strikeStart - h; near = q; }
                    pv.timeScale = near != null && wait < 0.12f ? 1f : near != null && wait < 1.2f ? 6f : 20f;
                    if (near != null && h >= near.strikeStart && near.TryStep(HuntPhase.Strike, out _) && rv.TryGetPosition(near.rabbitId, out var p))
                    {   // before: one of the many whose rabbit is elsewhere; after: a catch
                        float gap = new Vector2(p.x - near.targetX, p.z - near.targetZ).magnitude;
                        if (near.catches && (late || gap > 1f)) { plan = near; Debug.Log($"[1078] film late {late}: {h:0.0}h rabbit {near.rabbitId}, {gap:0.00} from the aim"); break; }
                    }
                    yield return null;
                }
                Assert.IsNotNull(plan, "a hunt to film");
                pv.timeScale = 1f;
                var hud = GameHud.Instance; if (hud != null) hud.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
                var rig = Camera.main.GetComponent<BoxCamera>(); var box = Object.FindAnyObjectByType<BoxView>();
                rig.target = box.transform.TransformPoint(box.land.OnGround((plan.lungeX + plan.targetX) * 0.5f, (plan.lungeZ + plan.targetZ) * 0.5f)); rig.zoom = 0.16f; rig.Apply();
                Time.captureDeltaTime = 1f / 30f;
                try
                {
                    for (int n = 0; n < 26; n++) { yield return Shot($"hunt-{(late ? "after" : "before")}-{n:00}"); yield return Frames(2); }
                }
                finally { Time.captureDeltaTime = 0f; }
                CloseSlice();
            }
            LifePlanner.LateAim = true;
        }
    }
}
