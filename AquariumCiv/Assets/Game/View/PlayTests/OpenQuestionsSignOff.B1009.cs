using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>People and narrator, build 3 (#1009): the shared calls' stops. A town of its own (build 2's village grown on, so it has a
    /// church and someone who rings its bell): the lunch bell and the town going to lunch, and a wedding that ends as a crowd breaks up.</summary>
    public partial class OpenQuestionsSignOff
    {
        Stop[] B1009(string key)
        {
            switch (key)
            {
                case "#1009": return new[] { With(S("#1009", "the lunch bell", "b1009_lunch_bell",
                    "A little before noon the bell-ringer rings the church bell (the same ring as at dawn). Good: when it rings, people " +
                    "finish what they are doing and then go to eat, over several seconds, not all in the same moment. Those working near " +
                    "the middle eat together at the long table; those working further out eat where they work, with the people there. " +
                    "Nobody sits down to eat before the bell. The next day's lunch is at about the same time, not exactly.",
                    SetupLunchBell, ("The next day's lunch", NextDayLunch)), box: "town1009") };
                case "#1009+": return new[] { With(S("#1009", "a big moment ends as a crowd breaks up", "b1009_crowd_leaves",
                    "A wedding in the town. Watch it to the end. Good: when it is over, people don't all turn away in the same second. A few " +
                    "go back to work almost at once, most stay a few seconds, and the couple and their family stay longest. After about " +
                    "ten seconds everyone is back in their day.",
                    SetupCrowdLeaves, ("Another wedding", AnotherWedding)), box: "town1009") };
            }
            return new Stop[0];
        }

        IEnumerator TownBox()
        {
            if (ownBox == "town1009") yield break;
            yield return VillageBox();
            Sim.ForceNextEra(); // build 2's village, on to a town
            yield return Frames(3);
            Log("skip years: " + SimLayoutSource.DebugSkipYears(20f));
            yield return Frames(4);
            Sim.CleanAll();
            ownBox = "town1009";
            var c = pv.Planner.CallsOn(pv.Now.day);
            Log($"town1009: era {Sim.State.era}, church {(Sim.Settlement?.Church() != null)}, bell-ringer {c.ringer}");
        }

        IEnumerator ToLunchBell(string what)
        {
            string s = PeopleView.DebugToLunchCall();
            Log(s);
            yield return Frames(4);
            var church = Sim.Settlement?.Church();
            Look(church != null ? Vector3.Lerp(CampCentre(), new Vector3(church.x, 0f, church.z), 0.5f) : CampCentre(), 0.55f);
            Say(s.StartsWith("lunch call") ? ClockLine(what) + " " + s.Substring(0, s.IndexOf(';')) + "." : "No lunch bell here: " + s);
            yield return Wait(1f);
        }

        IEnumerator SetupLunchBell()
        {
            yield return TownBox();
            yield return ToLunchBell("Before the lunch bell:");
        }

        IEnumerator NextDayLunch()
        {
            Log(GameClock.DebugSkipHours(Sim.Config.StepHours * 0.6));
            Log(PeopleView.DebugOpenAtVillageTime());
            yield return Frames(4);
            yield return ToLunchBell("The next day, before the lunch bell:");
        }

        IEnumerator SetupCrowdLeaves()
        {
            yield return TownBox();
            yield return AnotherWedding();
        }

        IEnumerator AnotherWedding()
        {
            StagedMoments.StopAll();
            yield return Frames(2);
            string s = StagedMoments.DebugPlayNow(MomentKind.Wedding);
            Log(s);
            yield return Frames(4);
            var sc = StagedMoments.LastScene;
            Look(sc != null && pv.Planner.Positions.TryGetPosition(sc.place, out float x, out float z) ? new Vector3(x, 0f, z) : CampCentre(), 0.4f);
            Say("Wedding: " + s + ". Watch it to its end and a little after.");
        }
    }
}
