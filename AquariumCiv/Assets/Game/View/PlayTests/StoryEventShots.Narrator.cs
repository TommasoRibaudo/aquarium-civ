// #1014 (people-and-narrator B8): the clip of the narrator at a festival, captions on: the festival's lines over the ones doing their step
// (a dance line over a dancer, a meal line over an eater). Explicit: a film for the owner (Temp/agent/722/b98-festival/f###.png), not a CI
// check; the rules are tested in NarratorTests.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    public partial class StoryEventShots
    {
        [UnityTest, Timeout(900000), Explicit("film: the #1014 festival clip for the owner")]
        public IEnumerator B98_AFestival_TheLineOverADancer()
        {
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenBox(BoxStage.Village, 7, livingLand: true, w: W, h: H);
            ShowMeDirector.BubblesOn = true; // captions on: the narrator is the point
            CampLife.OnlyCheats = false;
            var pv = Pv;
            string r = StagedMoments.DebugPlayNow(MomentKind.Festival);
            Debug.Log("[b98] " + r);
            var sc = StagedMoments.LastScene;
            Assert.IsNotNull(sc, "the festival plays: " + r);
            var lines = new List<string>();
            void OnLog(string msg, string trace, LogType type)
            {
                if (msg == null || !msg.StartsWith("[ShowMe] line (")) return;
                // who says it and what they are doing right now (the moment's step when it has them)
                var d = ShowMeDirector.Instance;
                string doing = "";
                if (d != null && pv.TryGetActivityOf(d.LastSpeaker, out var a))
                    doing = StagedMoments.StepOf(a, pv.Now, out var step) ? "step " + step : a.kind.ToString();
                lines.Add($"{pv.Now.hour:0.00} {msg.Substring(msg.IndexOf(')') + 2)} <- {doing}");
            }
            Application.logMessageReceived += OnLog;
            try
            {
                Fresh("b98-festival");
                var frames = new List<int>();
                var sim = Sim;
                yield return Film("b98-festival", () => sim.PlayingMoments().Count > 0, () => sc.plan.members.Select(m => m.key), () => null, MaxScene, frames);
            }
            finally { Application.logMessageReceived -= OnLog; }
            foreach (var l in lines) Debug.Log("[b98] " + l);
            Assert.IsNotEmpty(lines, "the festival was talked about");
        }
    }
}
