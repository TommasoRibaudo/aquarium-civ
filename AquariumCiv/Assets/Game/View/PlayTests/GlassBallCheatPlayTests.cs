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
    /// <summary>#772: the kids' ball never leaves the box. #989 (tests watch life): every ball of the kids' natural play is watched over two
    /// view days of a village as played, then the "Ball at the glass" cheat is checked to play (it starts, its ball stays inside, no
    /// errors); how often the kids played ball is logged, not asserted.</summary>
    [Category("GlassBallCheat")]
    public class GlassBallCheatPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        static readonly List<Transform> balls = new();
        static int refresh;

        /// <summary>The drawn balls of the kids' games ("Play Ball", KidPlayDirector.DrawBalls), refreshed every 30 frames.</summary>
        static void Balls()
        {
            if (refresh++ % 30 != 0) return;
            balls.Clear();
            balls.AddRange(Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.name == "Play Ball").Select(m => m.transform));
        }

        /// <summary>Every shown ball inside the panes (box-local, as the ball's holder draws it); a break is noted.</summary>
        static int Check(List<string> bad)
        {
            Balls();
            int shown = 0;
            foreach (var t in balls)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                shown++;
                var l = t.localPosition;
                bool inside = l.x <= GlassBox.HalfX - BallGame.BallR + 0.02f && l.x >= -GlassBox.HalfX && l.z >= GlassBox.ZMin && l.z <= GlassBox.ZMax;
                if (!inside && bad.Count < 6) bad.Add($"a ball at ({l.x:0.000}, {l.z:0.000}) past the glass (x {-GlassBox.HalfX:0.00}..{GlassBox.HalfX:0.00}, z {GlassBox.ZMin:0.00}..{GlassBox.ZMax:0.00})");
            }
            return shown;
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator TheKidsBallNeverLeavesTheBox_AndTheBallAtTheGlassCheatPlays()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, seed: 1234);
            Sim.CleanAll();
            PeopleView.DebugSetHour(8f);
            yield return Frames(4);
            refresh = 0;
            var bad = new List<string>();
            int ballFrames = 0;
            yield return WatchDays(2f, v => { if (Check(bad) > 0) ballFrames++; return true; });
            Debug.Log($"[ball] two days as played: {ballFrames} frames with a ball in play{(ballFrames == 0 ? " (the kids played no ball game: logged)" : "")}");
            Assert.IsEmpty(bad, "a ball of the kids' play left the box: " + string.Join(" | ", bad));

            // the debug panel's cheat plays: it starts, its ball stays inside, it ends without errors
            PeopleView.DebugSetHour(11f);
            yield return Frames(4);
            string r = KidPlayDirector.DebugBallAtGlass();
            Debug.Log("[ball] cheat: " + r);
            Assert.IsTrue(r.StartsWith("Ball"), r);
            refresh = 0;
            yield return WaitAtMost(() => KidPlayDirector.DebugForcedBall() != null, 10f);
            bool seen = false;
            float end = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < end && (!seen || KidPlayDirector.DebugForcedBall() != null))
            {
                seen |= KidPlayDirector.DebugForcedBall() != null;
                Check(bad);
                yield return null;
            }
            Assert.IsTrue(seen, "the cheat's ball was drawn");
            Assert.IsEmpty(bad, "the cheat's ball left the box: " + string.Join(" | ", bad));
            AssertNoErrors("the kids' ball");
        }
    }
}
