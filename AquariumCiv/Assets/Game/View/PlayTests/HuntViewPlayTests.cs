using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #283 phase 2: the hunt in the meadow at a phone size. A hunter takes a spear, walks out toward a real rabbit, crouches and
    /// stalks, strikes; a catch takes the rabbit out of the view and the count (a hide dries by the fire, the rabbit is carried
    /// back over the shoulder), a miss makes it bolt. Screenshots go to Temp/agent/hunt_*.png.
    /// </summary>
    [Category("HuntView")]
    public class HuntViewPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        static void Meadow()
        {
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f) }) EcoDebug.MistBig(x, z);
            EcoDebug.SkipSeasons(1);
        }

        static PersonActivity ActOf(PeopleView pv, PersonRef who)
        {
            foreach (var a in pv.Activities) if (a.who == who) return a;
            return default;
        }

        /// <summary>Runs one cheat hunt start to end and asserts what a watcher sees: the spear is carried out and thrown, a catch leaves
        /// the herd, the view and the count and hangs a hide, a miss takes nothing. #989: the stalk's distance, the rabbit's calm, the exact
        /// phases and the second try are logged, not asserted (the beats are AnimBench's).</summary>
        IEnumerator OneHunt(PeopleView pv, RabbitView rv, bool catches, string tag)
        {
            EcoDebug.ForceHunt(catches);
            int simBefore = Sim.EcoRabbitCount; int hidesBefore = Sim.HidesDrying;
            Assert.IsTrue(pv.Planner.DebugStartHunt(pv.Now, out var plan), "a hunt starts now (rabbits shown, a hunter free)");
            int id = plan.rabbitId;
            var who = plan.hunter;
            pv.timeScale = 2f;
            var seen = new HashSet<HuntPhase>();
            bool spearWalkOut = false, spearFlew = false, shot = false;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 300f)
            {
                yield return null;
                var a = ActOf(pv, who);
                if (a.hunt == HuntPhase.None && seen.Contains(HuntPhase.Return)) break;
                if (a.hunt != HuntPhase.None) seen.Add(a.hunt);
                if (a.hunt == HuntPhase.Strike) id = plan.rabbitId; // #1078: he takes the closest rabbit at the wind-up, not the one planned
                if (a.hunt == HuntPhase.WalkOut && a.prop == Prop.Spear) spearWalkOut = true;
                if (a.hunt == HuntPhase.Strike && pv.HuntStage.TryGetSpear(plan, out _, out var flightStage) && flightStage == AquariumCiv.View.ArcStage.Flying) spearFlew = true; // #362
                if (a.hunt == HuntPhase.Strike && plan.pokes && a.progress > 0.5f) spearFlew = true; // #1092: too near for a throw, he stabs instead
                if (!shot && a.hunt == HuntPhase.Strike && a.progress > 0.55f) { shot = true; yield return Shot($"hunt_{tag}_strike"); }
            }
            pv.timeScale = 1f;
            Debug.Log($"[hunt] {tag}: phases {string.Join(",", seen)}; second try {(plan.retry == null ? "none" : plan.retry.caught ? "caught" : "missed")}");
            Assert.IsTrue(seen.Contains(HuntPhase.Strike), "the hunt gets to the throw: " + string.Join(",", seen));
            Assert.IsTrue(spearWalkOut, "the hunter walks out with a spear in hand");
            Assert.IsTrue(spearFlew, "#362: the spear is thrown: it flies");
            if (catches)
            {
                Assert.IsTrue(plan.caught, "the sim settled a catch");
                Assert.IsFalse(rv.Field.Alive.Contains(id), "the rabbit is gone from the herd");
                Assert.IsFalse(rv.TryGetPosition(id, out _), "and from the view");
                Assert.AreEqual(simBefore - 1, Sim.EcoRabbitCount, "and from the count");
                Assert.AreEqual(hidesBefore + 1, Sim.HidesDrying, "a hide dries by the fire");
            }
            else
            {
                int second = plan.retry != null && plan.retry.caught ? 1 : 0;
                Assert.AreEqual(simBefore - second, Sim.EcoRabbitCount, "nothing taken by the miss");
                Assert.AreEqual(hidesBefore + second, Sim.HidesDrying);
            }
        }

        /// <summary>A camp in a green meadow with rabbits on view. The cheat hunt needs a free hunter, so the moments the season skips
        /// queued (a wedding, a new chief: their live blocks take the adults) are stopped first.</summary>
        IEnumerator HuntCamp()
        {
            yield return OpenSlice(seed: 4242);
            Assert.IsTrue(Sim.EcologyOn);
            var rv = RabbitView.Instance;
            PeopleView.DebugSetHour(9f);
            Meadow();
            EcoDebug.OpenCampGate();
            for (int i = 0; i < 12 && Sim.State.era != Era.Camp; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
            Debug.Log($"[hunt] era {Sim.State.era}, rabbits {Sim.EcoRabbitCount}");
            EcoDebug.AddRabbits(6);
            for (int calm = 0, f = 0; calm < 120 && f < 1200; f++) { calm = StagedMoments.StopAll() == 0 && StagedMoments.Playing == 0 ? calm + 1 : 0; yield return null; }
            PeopleView.DebugSetHour(9f);
            yield return Frames(30);
            yield return Until(() => !rv.SignPlaying && rv.Shown >= 3, 15f, "rabbits in the meadow");
            Camera.main.GetComponent<BoxCamera>().zoom = 1f;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Hunter_ThrowsAtARealRabbit_TheCatchIsTakenAndAHideDries()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return HuntCamp();
                var rv = RabbitView.Instance;
                yield return OneHunt(PeopleView.Find(), rv, true, "catch");
                Assert.AreEqual(Sim.EcoRabbitsShown(), rv.Shown, "the view still follows the sim count");
                AssertNoErrors("hunt");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Hunter_ThrowsAndMisses_NothingIsTaken()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return HuntCamp();
                yield return OneHunt(PeopleView.Find(), RabbitView.Instance, false, "miss");
                AssertNoErrors("hunt");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }

        /// <summary>#1092: a hunter who gets too near for a throw stabs: no spear flies, it stays in his hand to the end of the beat, and the
        /// rabbit is taken or not as the plan says. With <paramref name="film"/> every frame from the wind-up on is a picture.</summary>
        IEnumerator Poke(bool catches, bool film)
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return HuntCamp();
                var pv = PeopleView.Find(); var rv = RabbitView.Instance;
                HuntPlan plan = null;
                for (int hunt = 0; hunt < 4 && (plan == null || !plan.pokes); hunt++)
                {   // the rabbit may hop off during the stalk: then he throws, or goes home, and the next hunt tries
                    if (hunt > 0) { var last = plan; yield return Until(() => pv.Now.day != last.day || pv.Now.hour >= (last.retry ?? last).end, 120f, "the hunt before is over"); }
                    EcoDebug.ForceHunt(catches);
                    pv.Planner.DebugPokeNext = true;
                    HuntPlan next = null;
                    pv.timeScale = 6f;
                    yield return Until(() => pv.Planner.DebugStartHunt(pv.Now, out next), 90f, "somebody is free to hunt");
                    plan = next;
                    bool Struck() => plan.TryStep(HuntPhase.Strike, out var st) && pv.Now.hour >= st.start;
                    pv.timeScale = 2f;
                    yield return Until(() => Struck() || plan.gaveUp, 200f, "the hunt gets to its strike");
                }
                Assert.IsTrue(plan.pokes, "near enough for the stab, in one of four hunts");
                pv.timeScale = 1f;
                if (film)
                {
                    var hud = AquariumCiv.GameUI.GameHud.Instance; if (hud != null) hud.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
                    var rig = Camera.main.GetComponent<BoxCamera>(); var box = Object.FindAnyObjectByType<BoxView>();
                    rig.minZoom = 0.1f;
                    rig.target = box.transform.TransformPoint(box.land.OnGround((plan.lungeX + plan.targetX) * 0.5f, (plan.lungeZ + plan.targetZ) * 0.5f)); rig.zoom = 0.14f; rig.Apply();
                    Time.captureDeltaTime = 1f / 15f;
                    // from high up: a washing line or a tent beside the hunt hides less
                    rig.pitch = 62f; rig.Apply();
                    var log = new System.Text.StringBuilder($"[poke] lunge ({plan.lungeX:0.00},{plan.lungeZ:0.00}) rabbit ({plan.targetX:0.00},{plan.targetZ:0.00}) aim ({plan.landX:0.00},{plan.landZ:0.00})\n");
                    for (int n = 0; n < 75; n++)
                    {
                        yield return Shot($"poke-{(catches ? "hit" : "miss")}-{n:00}");
                        if (n % 2 == 1 || n > 30) continue;
                        plan.TryStep(HuntPhase.Strike, out var st); var a = ActOf(pv, plan.hunter);
                        pv.TryGetDollTransform(plan.hunter, out var doll);
                        var at = box.transform.InverseTransformPoint(doll.position); var tip = Vector3.zero;
                        foreach (var mf in doll.GetComponentsInChildren<MeshFilter>())
                        {   // the point of the spear: the far end of the long thin mesh
                            var bb = mf.sharedMesh.bounds; if (bb.size.y < 4f * bb.size.x || bb.size.y < 0.15f) continue;
                            tip = box.transform.InverseTransformPoint(mf.transform.TransformPoint(new Vector3(bb.center.x, bb.max.y, bb.center.z)));
                        }
                        rv.TryGetPosition(plan.rabbitId, out var rp);
                        log.AppendLine($"{n:00} {a.hunt} since {LifeClock.RealSecondsBetween(st.start, pv.Now.hour):0.00} progress {a.progress:0.00} doll ({at.x:0.00},{at.y:0.00},{at.z:0.00}) x{doll.lossyScale.x:0.00} yaw {doll.localEulerAngles.y:0} tip ({tip.x:0.00},{tip.y:0.00},{tip.z:0.00}) ground {box.land.Height(tip.x, tip.z):0.00} rabbit ({rp.x:0.00},{rp.z:0.00}) prop {a.prop}");
                    }
                    System.IO.File.WriteAllText($"Temp/agent/poke-{(catches ? "hit" : "miss")}.txt", log.ToString());
                    Time.captureDeltaTime = 0f;
                }
                var seen = new HashSet<HuntPhase>(); bool flew = false, empty = false;
                yield return Until(() =>
                {
                    var a = ActOf(pv, plan.hunter); seen.Add(a.hunt);
                    if (pv.HuntStage.TryGetSpear(plan, out _, out _)) flew = true;
                    if (a.hunt is HuntPhase.Strike or HuntPhase.Bolt && a.prop != Prop.Spear) empty = true;
                    return a.hunt is HuntPhase.HoldUp or HuntPhase.CarryBack or HuntPhase.WalkBack or HuntPhase.WalkOut or HuntPhase.Return;
                }, 60f, "the beat after the stab");
                Assert.IsFalse(flew, "no spear flies or stands in the ground");
                Assert.IsFalse(empty, "the spear stays in his hand");
                Assert.AreEqual(catches, plan.caught);
                Assert.AreEqual(!catches, rv.Field.Alive.Contains(plan.rabbitId), "his rabbit is taken as the plan says (another hunter may take another one)");
                AssertNoErrors("poke");
            }
            finally { Time.captureDeltaTime = 0f; GameClock.EcologyPref = prefWas; }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Hunter_TooNear_StabsAndKeepsTheSpear() { yield return Poke(true, false); }

        [UnityTest, Timeout(600000), Explicit("pictures for #1092: Temp/agent/poke-hit-*.png")]
        public IEnumerator Film_PokeHit() { yield return Poke(true, true); }

        [UnityTest, Timeout(600000), Explicit("pictures for #1092: Temp/agent/poke-miss-*.png")]
        public IEnumerator Film_PokeMiss() { yield return Poke(false, true); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Camp_HidesOnFrame_ThenTheFirstTentRises()
        {
            bool prefWas = GameClock.EcologyPref;
            GameClock.EcologyPref = true;
            try
            {
                yield return OpenSlice(seed: 4242);
                Assert.IsTrue(Sim.EcologyOn);
                var cv = CampView.Instance;
                Assert.IsNotNull(cv);
                PeopleView.DebugSetHour(9f);
                Meadow();
                EcoDebug.AddRabbits(4);
                EcoDebug.AddHides(3);
                PeopleView.DebugSetHour(9f);
                yield return Frames(30);
                Assert.IsTrue(cv.FrameShown, "the frame stands by the fire");
                Assert.Greater(cv.HidesShown, 0, "with hides on it");
                Assert.IsFalse(Sim.FirstTentRaised, "no tent before the gate");
                yield return Shot("284_hide_frame_default");
                EcoDebug.OpenCampGate();
                for (int i = 0; i < 14 && !Sim.FirstTentRaised; i++) { EcoDebug.MistCamp(); EcoDebug.SkipSeasons(1); }
                Assert.IsTrue(Sim.FirstTentRaised, "the first tent rose from the hides");
                float t = Time.realtimeSinceStartup;
                while (cv.RaisingsStarted < 1 && Time.realtimeSinceStartup - t < 10f) yield return null;
                Assert.GreaterOrEqual(cv.RaisingsStarted, 1, "the first tent's raising plays");
                var pv = PeopleView.Find();
                var tent = Sim.State.buildings[Sim.State.buildings.Count - 1];
                pv.timeScale = 4f;
                bool shotRise = false, shotLine = false;
                t = Time.realtimeSinceStartup;
                while (cv.RaisingsActive > 0 && Time.realtimeSinceStartup - t < 90f)
                {
                    if (!shotRise && pv.Planner.TentRaised(tent.id, pv.Now) > 0.3f) { shotRise = true; yield return Shot("284_tent_rising_default"); }
                    if (!shotLine && cv.LastLine != null) { shotLine = true; yield return Shot("284_camp_line_default"); }
                    yield return null;
                }
                pv.timeScale = 1f;
                yield return Shot("284_tent_up_default");
                AssertNoErrors("camp");
            }
            finally { GameClock.EcologyPref = prefWas; }
        }
    }
}
