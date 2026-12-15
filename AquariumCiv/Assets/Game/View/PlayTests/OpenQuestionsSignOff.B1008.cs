using System.Collections;
using System.Globalization;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>People and narrator, build 2 (#1008): the day clock's stops. A village of its own (the fields recipe), opened at the
    /// village's own hour; "come back later" and "come back at night" skip the village's time and open again, as a return does; the
    /// second stop shows 09:00 on one day and the same hour the next.</summary>
    public partial class OpenQuestionsSignOff
    {
        Stop[] B1008(string key)
        {
            switch (key)
            {
                case "#1008": return new[] { With(S("#1008", "the village keeps its own time", "b1008_own_time",
                    "The village opened at its own hour (the top line says which). Good: the light and what people do fit that hour; " +
                    "it is not 9 am every time. Come back later skips a little of the village's time and opens again, as coming back to the " +
                    "game does: the clock only moves forward. Come back at night opens in the dark: windows glow and only a few are up. " +
                    "Open again opens once more without skipping: the same hour.",
                    SetupOwnTime, ("Come back later", ComeBackLater), ("Come back at night", ComeBackAtNight), ("Open again", OpenAgainExtra)), box: "village1008") };
                case "#1008+": return new[] { With(S("#1008", "tomorrow is not today", "b1008_tomorrow",
                    "9 am in the village, close on the middle. Watch for a few seconds, then press The next day, same hour: " +
                    "the same village at 9 am one day later. Good: the same kind of morning (work, the same places), but not a copy: " +
                    "people start a little earlier or later and some do a different job or chore. It should never be the same day again.",
                    SetupTomorrow, ("The next day, same hour", NextDaySameHour)), box: "village1008") };
            }
            return new Stop[0];
        }

        static string Hhmm(float h)
        {
            int m = Mathf.FloorToInt(h * 60f + 0.5f) % (24 * 60);
            return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        string ClockLine(string what) => what + " " + Hhmm(pv.Now.hour) + " on day " + pv.Now.day + " (" + LifeClock.SeasonOf(pv.Now.day) + ").";

        IEnumerator VillageBox()
        {
            if (ownBox == "village1008") yield break;
            GameClock.EcologyPref = false; // the fields recipe (SetupFields): a village with farm lots
            try { yield return OpenOwn("village1008", 1234); }
            finally { GameClock.EcologyPref = true; }
            Log("grow village: " + MomentPlayer.DebugGrowVillage(30f));
            yield return Frames(3);
            Sim.ForceNextEra();
            yield return Frames(3);
            Log("skip years: " + SimLayoutSource.DebugSkipYears(30f));
            yield return Frames(4);
            Sim.CleanAll();
        }

        /// <summary>As a player comes back: the village lives <paramref name="months"/> of a month, then the box opens at its hour.</summary>
        IEnumerator Return(double months, string what)
        {
            if (months > 0) Log(GameClock.DebugSkipHours(Sim.Config.StepHours * months));
            Log(PeopleView.DebugOpenAtVillageTime());
            yield return Frames(4);
            Say(ClockLine(what));
            yield return Wait(1f);
        }

        IEnumerator SetupOwnTime()
        {
            yield return VillageBox();
            DefaultView();
            yield return Return(UnityEngine.Random.Range(0.15f, 0.85f), "Opened at the village's own time:");
        }

        IEnumerator ComeBackLater() => Return(UnityEngine.Random.Range(0.1f, 0.4f), "Came back later:");

        IEnumerator ComeBackAtNight()
        {
            // to the village's next 22:30: the part of a month between where its clock is and then
            var now = LifeClock.VillageTime(Sim.State.simHours, Sim.Config.StepHours);
            double at = LifeClock.SecondsOf(now) - now.day * (double)LifeClock.RealSecondsPerDay, want = LifeClock.RealSecondsBetween(0f, 22.5f);
            double gap = want - at; if (gap < 5.0) gap += LifeClock.RealSecondsPerDay;
            yield return Return(gap / LifeClock.RealSecondsPerDay, "Came back at night:");
        }

        IEnumerator OpenAgainExtra() => Return(0, "Opened again:");

        IEnumerator SetupTomorrow()
        {
            yield return VillageBox();
            yield return NineAm("9 am:", sameSeasonTomorrow: true);
        }

        IEnumerator NextDaySameHour() => NineAm("The next day, same hour (9 am):");

        /// <summary>To the start of the village's next month, which is 09:00 of its day (<see cref="LifeClock.VillageTime"/>); the first
        /// day is one whose next day is in the same season, so the two mornings differ only by the day, not by autumn colours.</summary>
        IEnumerator NineAm(string what, bool sameSeasonTomorrow = false)
        {
            double into = Sim.State.simHours / Sim.Config.StepHours;
            long m = (long)System.Math.Floor(into) + 1;
            while (sameSeasonTomorrow && LifeClock.SeasonOf(m) != LifeClock.SeasonOf(m + 1)) m++;
            double next = m + 0.0005;
            yield return Return(next - into, what);
            Look(CampCentre(), 0.45f);
        }
    }
}
