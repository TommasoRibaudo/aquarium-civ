using System.Collections.Generic;
using AquariumCiv.Sim;

namespace AquariumCiv.View.Moments
{
    /// <summary>
    /// The era moments as data (era-moment.md §4 camp → village, #89; §5 village → town, #90). Times are the doc's
    /// tables; camera keys are first guesses [est], kept inside BoxCamera's ranges (the doc's ~120° town orbit doesn't
    /// fit the -30..55 yaw range, so it sweeps the whole 85°). Phase 2 may load these into a ScriptableObject so they tune
    /// in the Inspector; these defaults stay the source of truth for tests.
    /// </summary>
    public static class MomentLibrary
    {
        /// <summary>The first-moment question (#122): the player read "the next one" as nothing in particular. Says what it is about.</summary>
        public const string NotifyQuestion = "Want a reminder when your people are ready to grow again?";

        public const string CampToVillageId = "camp_to_village", VillageToTownId = "village_to_town", LastMomentId = "last_moment";

        /// <summary>The moment into <paramref name="to"/> (null for the camp, which has none).</summary>
        public static MomentDef For(Era to) => to switch
        {
            Era.Village => CampToVillage(),
            Era.Town => VillageToTown(),
            _ => null,
        };

        /// <summary>The last moment (era-moment.md §8, #93), ~2.7 min. The crossing beat carries the Cheer action: the director's
        /// callback completes the box there (nothing moves before it, so a moment left earlier replays).</summary>
        public static MomentDef LastMoment()
        {
            var m = new MomentDef { id = LastMomentId, toEra = Era.Town };
            var b = m.beats;
            MomentBeat Add(string id, float start, MomentLight light, string audio, string line, params BeatAction[] a)
            {
                var x = Beat(id, start, a); x.light = light; x.audio = audio; x.line = line; b.Add(x); return x;
            }
            var evening = Add("evening", 0f, MomentLight.Dusk, "fiddle", "", BeatAction.Gather);
            evening.camera.Add(Key(3f, MomentAnchor.Steps, 20f, 24f, 0.6f));
            var look = Add("lookback", 15f, MomentLight.Keep, "", "{lookback}", BeatAction.LeaderSpeaks);
            look.camera.Add(Key(2f, MomentAnchor.Leader, 22f, 20f, 0.42f)); look.camera.Add(Key(26f, MomentAnchor.Hearth, 10f, 30f, 0.8f));
            var lant = Add("lanterns", 45f, MomentLight.Keep, "chime", "", BeatAction.LegendLanterns);
            lant.camera.Add(Key(3f, MomentAnchor.Box, 28f, 14f, 0.9f)); lant.camera.Add(Key(22f, MomentAnchor.Box, 28f, 10f, 1.05f));
            var founders = Add("founders", 70f, MomentLight.Keep, "", "", BeatAction.GatherFounders);
            founders.camera.Add(Key(2f, MomentAnchor.Box, 40f, 24f, 0.75f));
            var shelf = Add("shelf", 85f, MomentLight.Keep, "thump", "", BeatAction.SetDownBox);
            shelf.camera.Add(Key(5f, MomentAnchor.Shelf, 12f, 36f, 2.2f, MomentEase.EaseOut));
            var cross = Add("crossing", 95f, MomentLight.Keep, "fiddle", "", BeatAction.Crossing, BeatAction.Cheer);
            cross.camera.Add(Key(4f, MomentAnchor.Shelf, 8f, 30f, 2.2f)); cross.camera.Add(Key(18f, MomentAnchor.NewBox, 8f, 26f, 1.6f));
            var wipe = Add("wipe", 115f, MomentLight.Keep, "chime", "One last wipe", BeatAction.LastWipe);
            wipe.camera.Add(Key(3f, MomentAnchor.Shelf, 18f, 24f, 2.1f));
            var plate = Add("plate", 125f, MomentLight.Keep, "", "", BeatAction.EngravePlate);
            plate.camera.Add(Key(3f, MomentAnchor.Box, 6f, 20f, 0.55f));
            var roll = Add("rollcall", 135f, MomentLight.Keep, "", "", BeatAction.RollCall);
            roll.camera.Add(Key(3f, MomentAnchor.Shelf, 14f, 30f, 2.1f));
            var arrive = Add("newbox", 155f, MomentLight.Morning, "flute", "", BeatAction.ArriveNewBox);
            arrive.hold = 6f; arrive.freeCamera = false;
            arrive.camera.Add(Key(4f, MomentAnchor.NewBox, 20f, 28f, 0.9f));
            return m;
        }

        static MomentBeat Beat(string id, float start, params BeatAction[] actions) => new() { id = id, start = start, actions = new List<BeatAction>(actions) };

        static CameraKey Key(float at, MomentAnchor a, float yaw, float pitch, float zoom, MomentEase e = MomentEase.Smooth) => new(at, a, yaw, pitch, zoom, e);

        /// <summary>Camp → village, ~25-40 s (+ the first-time question). Three shots (owner 2026-12-20: the old 60 s ran seven camera
        /// moves over a wave of three or four lots): close on the chief at the fire; one slow pull-back while the green spreads and
        /// the wave passes; the crowd for the headman and the cheer, where the camera comes back to the player. The wave's length is
        /// fitted to its lots at Watch (<see cref="MomentDirector.Retime"/>); 14 s is its longest.</summary>
        public static MomentDef CampToVillage()
        {
            var m = new MomentDef { id = CampToVillageId, toEra = Era.Village };
            var b = m.beats;

            // Shot 1: the fire. Everyone walks to it; the chief speaks.
            var dawn = Beat("dawn", 0f, BeatAction.Gather);
            dawn.light = MomentLight.Dawn; dawn.audio = "flute";
            dawn.camera.Add(Key(2.5f, MomentAnchor.Hearth, 15f, 22f, 0.55f)); // low over the fire, three-quarter view
            b.Add(dawn);

            var chief = Beat("chief", 6f, BeatAction.LeaderSpeaks);
            chief.when = BeatCondition.LeaderPresent; chief.line = "We're staying. This is home."; chief.audio = "drum";
            chief.camera.Add(Key(2f, MomentAnchor.Leader, 20f, 20f, 0.32f)); // a push in on the same shot
            b.Add(chief);

            var elder = Beat("elder", 6f, BeatAction.LeaderSpeaks); // no chief: the eldest speaks
            elder.when = BeatCondition.LeaderMissing; elder.line = "We're staying. This is home."; elder.audio = "drum";
            elder.camera.Add(Key(2f, MomentAnchor.Elder, 20f, 20f, 0.32f));
            b.Add(elder);

            // Shot 2: one pull-back over the change, close enough that each puff reads at phone size (P6).
            var green = Beat("green", 11f, BeatAction.GreenSpreads);
            green.audio = "tune_up";
            green.camera.Add(Key(3f, MomentAnchor.Hearth, 30f, 30f, 0.45f));
            b.Add(green);

            var wave = Beat("wave", 14f, BeatAction.RebuildWave);
            wave.param = "village"; wave.audio = "knock_scale"; wave.haptic = true;
            wave.camera.Add(Key(13f, MomentAnchor.Hearth, -5f, 34f, 0.55f)); // the slow orbit; scaled with the wave's fitted length
            b.Add(wave);

            // Shot 3: the crowd at the green. The headman, then the cheer; the camera is the player's again at the cheer.
            var headman = Beat("headman", 28f, BeatAction.PassSash);
            headman.when = BeatCondition.LeaderPresent; headman.line = "Headman {leader}, then.";
            headman.camera.Add(Key(1.5f, MomentAnchor.Hearth, 24f, 24f, 0.38f));
            b.Add(headman);

            var vote = Beat("vote", 28f, BeatAction.Vote);
            vote.when = BeatCondition.LeaderMissing; vote.line = "The village chose {winner} as its headman.";
            vote.camera.Add(Key(1.5f, MomentAnchor.Hearth, 24f, 24f, 0.38f));
            b.Add(vote);

            var cheer = Beat("cheer", 33f, BeatAction.Cheer);
            cheer.light = MomentLight.Midday; cheer.audio = "chord"; cheer.freeCamera = true;
            cheer.caption = "{place} · a farming village · year {year}";
            b.Add(cheer);

            // #973: no tool step. The canal was the shaping tray's channel; the Kit has no canal yet, so its hint pointed at nothing.
            // When the Keeper's canal lands in the Kit it brings its own unlock beat.

            var festival = Beat("festival", 37f, BeatAction.FestivalStart);
            festival.freeCamera = true; festival.hold = 3f; festival.audio = "fiddle"; // #96: the fiddle (village and town, era-moment §10)
            b.Add(festival);

            var ask = Beat("notify", 40f, BeatAction.AskNotification);
            ask.when = BeatCondition.FirstMomentOnly; ask.line = NotifyQuestion; ask.hold = 6f;
            b.Add(ask);
            return m;
        }

        /// <summary>Village → town, ~35-50 s. The same three shots as the village: the headman on the green; one pull-back while
        /// the square spreads and the wave passes (fitted to its lots, 20 s at most); the crowd for the lord and the cheer.</summary>
        public static MomentDef VillageToTown()
        {
            var m = new MomentDef { id = VillageToTownId, toEra = Era.Town };
            var b = m.beats;

            // Shot 1: the green. The bell calls everyone (heard: nobody is shown ringing it); the headman speaks.
            var bell = Beat("bell", 0f, BeatAction.Gather);
            bell.light = MomentLight.Morning; bell.audio = "bell_fiddle";
            bell.camera.Add(Key(2.5f, MomentAnchor.Hearth, 25f, 28f, 0.45f));
            b.Add(bell);

            var speech = Beat("headman", 6f, BeatAction.LeaderSpeaks);
            speech.when = BeatCondition.LeaderPresent; speech.line = "We've grown too big for a village."; speech.audio = "cheer_small";
            speech.camera.Add(Key(2f, MomentAnchor.Leader, 20f, 20f, 0.32f));
            b.Add(speech);

            var elder = Beat("elder", 6f, BeatAction.LeaderSpeaks);
            elder.when = BeatCondition.LeaderMissing; elder.line = "We've grown too big for a village."; elder.audio = "cheer_small";
            elder.camera.Add(Key(2f, MomentAnchor.Elder, 20f, 20f, 0.32f));
            b.Add(elder);

            // Shot 2: one pull-back over the square and the wave.
            var square = Beat("square", 11f, BeatAction.SquareSpreads);
            square.audio = "cobble_taps";
            square.camera.Add(Key(3f, MomentAnchor.Square, 30f, 32f, 0.45f));
            b.Add(square);

            var cleared = Beat("cleared", 14f, BeatAction.ClearHearth);
            cleared.when = BeatCondition.SomethingCleared; cleared.audio = "pause_note";
            b.Add(cleared);

            var wave = Beat("wave", 17f, BeatAction.RebuildWave);
            wave.param = "town"; wave.audio = "hammer_scale"; wave.haptic = true;
            wave.camera.Add(Key(19f, MomentAnchor.Square, -25f, 36f, 0.6f)); // the long orbit, pulling back; scaled with the wave
            b.Add(wave);

            // Shot 3: the crowd on the square. The lord, then the cheer; the camera is the player's again at the cheer.
            var lord = Beat("lord", 37f, BeatAction.LordChair);
            lord.when = BeatCondition.LeaderPresent; lord.line = "Lord {leader}, then.";
            lord.camera.Add(Key(1.5f, MomentAnchor.Square, 24f, 24f, 0.38f));
            b.Add(lord);

            var vote = Beat("vote", 37f, BeatAction.Vote, BeatAction.LordChair);
            vote.when = BeatCondition.LeaderMissing; vote.line = "The town chose {winner} as its first lord.";
            vote.camera.Add(Key(1.5f, MomentAnchor.Square, 24f, 24f, 0.38f));
            b.Add(vote);

            var cheer = Beat("cheer", 42f, BeatAction.Cheer);
            cheer.light = MomentLight.Midday; cheer.audio = "chord"; cheer.freeCamera = true;
            cheer.caption = "{place} · a town of crafts and guilds · year {year}";
            b.Add(cheer);

            // #973: no tool step (the outcrop was the shaping tray's; the Kit has none).

            var festival = Beat("festival", 46f, BeatAction.FestivalStart);
            festival.freeCamera = true; festival.hold = 3f; festival.audio = "fiddle"; // #96: the fiddle (village and town, era-moment §10)
            b.Add(festival);

            // Only if the first moment ended before its question (the player left after the cheer).
            var ask = Beat("notify", 49f, BeatAction.AskNotification);
            ask.when = BeatCondition.FirstMomentOnly; ask.line = NotifyQuestion; ask.hold = 6f;
            b.Add(ask);
            return m;
        }
    }
}
