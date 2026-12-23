using System;
using System.Collections;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1101 (B98, docs/design/animation-specs.md): the one pot in the real box, for the eye. Shots: Temp/agent/soup-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("SoupLookShots")]
    public class SoupLookShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        static BoxView Box => UnityEngine.Object.FindAnyObjectByType<BoxView>();
        static CampLife Camp => PeopleView.Find().Camp;

        IEnumerator Open()
        {
            yield return OpenBox(BoxStage.Camp, 7);
            DayLightDriver.DebugPauseClock(true);
            AquariumCiv.Game.GameClock.Instance.Sim.DebugAddKids(2);
            yield return FireSteady();
        }

        /// <summary>The pot at rest in each of its five states.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator States()
        {
            yield return Open();
            CampLife.OnlyCheats = true;
            foreach (var p in new[] { SoupPhase.Away, SoupPhase.Cooking, SoupPhase.Serving, SoupPhase.KeptWarm })
            {
                Debug.Log("[soup shots] " + CampCheats.SoupState(p));
                yield return FireSteady();
                Debug.Log("[soup shots] " + Camp.Status());
                yield return Look("soup-state-" + p + "-close", 0.05f);
                yield return Look("soup-state-" + p + "-play", 0.21f);
            }
        }

        [UnityTest, Timeout(600000)] public IEnumerator Fill() => Film("fill", 16f, SoupPhase.Away, CampCheats.PotFill, 12);
        [UnityTest, Timeout(600000)] public IEnumerator Stir() => Film("stir", 17f, SoupPhase.Cooking, CampCheats.BigPot, 6);
        [UnityTest, Timeout(600000)] public IEnumerator Serve() => Film("serve", 18.5f, SoupPhase.Serving, CampCheats.Ladle, 12);
        [UnityTest, Timeout(600000)] public IEnumerator Peek() => Film("peek", 17.5f, SoupPhase.Cooking, CampCheats.PotPeek, 10);
        [UnityTest, Timeout(600000)] public IEnumerator Away() => Film("away", 19.4f, SoupPhase.Serving, CampCheats.PotOff, 12);
        [UnityTest, Timeout(600000)] public IEnumerator Drum() => Film("drum", 11f, SoupPhase.Away, CampCheats.PotDrum, 6);

        IEnumerator Film(string name, float hour, SoupPhase from, Func<string> cheat, int shots)
        {
            yield return Open();
            CampLife.OnlyCheats = true;
            CampCheats.SoupState(from);
            PeopleView.DebugSetHour(hour);
            yield return FireSteady();
            Debug.Log($"[soup shots] {name}: {cheat()}; {Camp.Status()}");
            yield return null;
            float len = 6f; foreach (var s in Camp.Scenes) len = Mathf.Max(len, s.Length);
            float t0 = Time.time;
            for (int i = 0; i < shots; i++)
            {
                while (Time.time - t0 < len * (i + 0.5f) / shots) yield return null;
                yield return Look($"soup-film-{name}-{i:00}", 0.075f);
            }
            while (Time.time - t0 < len + 2f) yield return null;
            Debug.Log($"[soup shots] {name} after: {Camp.Status()}");
            yield return Look($"soup-film-{name}-end", 0.075f);
        }

        /// <summary>One afternoon and evening as it runs by itself, a shot every 20 s and a line in the log at each change of the pot.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Evening()
        {
            yield return Open();
            CampLife.OnlyCheats = false;
            DayLightDriver.DebugPauseClock(false);
            PeopleView.DebugSetHour(14.8f);
            string was = ""; float next = 0f, t0 = Time.time; int n = 0;
            while (Time.time - t0 < 130f)
            {
                var s = Camp.Status();
                string head = s.Split(' ')[3] + "|" + s.Substring(s.IndexOf("(wants", StringComparison.Ordinal));
                if (head != was) { was = head; Debug.Log($"[soup evening] {PeopleView.Find().Now.hour:0.00} h: {s}"); }
                if (Time.time - t0 >= next) { next += 10f; yield return Look($"soup-evening-{n++:00}", 0.12f); }
                yield return null;
            }
        }

        /// <summary>The box is built and the fire has settled to what the pot asks of it (embers, flames round the pot), then a second for its steam.</summary>
        static IEnumerator FireSteady()
        {
            yield return Until(() => Box != null && Box.ChunksWaiting == 0 && Camp != null, 20f, "the box built");
            Vector4 was = Vector4.positiveInfinity; int same = 0;
            yield return WaitAtMost(() =>
            {
                var now = Shader.GetGlobalVector("_AC_FireSoup");
                same = (now - was).sqrMagnitude < 1e-8f ? same + 1 : 0; was = now;
                return same > 30;
            }, 6f);
            yield return new WaitForSecondsRealtime(1f);
        }

        IEnumerator Look(string name, float zoom)
        {
            var at = PeopleView.Find().Camp.FireAt;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            float min = rig.minZoom;
            rig.minZoom = 0.01f;
            for (int i = 0; i < 3; i++) // held on the fire: the game's own framing may still be easing
            {
                rig.target = Box.transform.TransformPoint(new Vector3(at.x, Box.land.Height(at.x, at.y) + 0.1f, at.y));
                rig.zoom = zoom; rig.Apply();
                yield return null;
            }
            yield return Shot(name);
            rig.minZoom = min;
        }
    }
}
