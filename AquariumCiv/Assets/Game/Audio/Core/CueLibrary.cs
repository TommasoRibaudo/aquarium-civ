using System.Collections.Generic;

namespace AquariumCiv.Audio
{
    /// <summary>
    /// Every sound event in the slice as data (#96): tune volumes, jitter and limits here, not in the view. Same event,
    /// same sound (game-design-practices §10). Nothing here is the only way to know something: every cue goes with
    /// something on screen. Clip paths are relative to <c>Assets/Audio/Resources/</c>; sources in docs/assets-log.md.
    /// </summary>
    public static class CueLibrary
    {
        public const int BabbleVoices = 4, BabbleClips = 12;
        /// <summary>#144: one babble clip's cue, by voice and clip.</summary>
        public static string Babble(int voice, int clip) => "babble_" + voice + "_" + clip;
        /// <summary>#316: the same clip heard from far away (low-passed, see ChatterBabble.Muffle).</summary>
        public static string BabbleMuffled(int voice, int clip) => "mbabble_" + voice + "_" + clip;

        // ---------- ids: UI (the HUD, panels, cards, the book) ----------
        public const string UiTap = "ui_tap", UiToggle = "ui_toggle", UiOpen = "ui_open", UiClose = "ui_close",
            UiBack = "ui_back", UiConfirm = "ui_confirm", UiQuestion = "ui_question", UiScroll = "ui_scroll",
            CardArrive = "card_arrive", CardDismiss = "card_dismiss", BookOpen = "book_open", BookClose = "book_close",
            BookPage = "book_page";

        // ---------- ids: care (the keeper's hands) ----------
        public const string WipeRub = "wipe_rub", WipeStart = "wipe_start", PaneClean = "pane_clean", FullClean = "full_clean",
            MessGrab = "mess_grab", MessDrop = "mess_drop", MessFlick = "mess_flick", Prune = "prune", Pluck = "pluck", Rain = "rain_start",
            ShapeChannel = "shape_channel", ShapeOutcrop = "shape_outcrop", ShapeFail = "shape_fail", TapGlass = "tap_glass",
            TapPerson = "tap_person", Discovery = "discovery", WishGiven = "wish_given"; // #191: a wish answered

        // ---------- ids: the glass and show-me (#92, #76) ----------
        public const string KnockBack = "knock_back", ShowMe = "show_me", Flower = "flower", Thump = "thump";

        // ---------- ids: the world and the era moments (MomentBeat.audio maps onto these, see MomentCues) ----------
        public const string Cheer = "cheer", CheerSmall = "cheer_small", Flute = "flute", Drum = "drum", TuneUp = "tune_up",
            Fiddle = "fiddle", Knock = "knock", Hammer = "hammer", Bell = "bell", CobbleTap = "cobble_tap", Chord = "chord",
            Chime = "chime", PauseNote = "pause_note";

        // ---------- ids: ambience loops (see Ambience) ----------
        public const string AmbCalm = "amb_calm", AmbBirds = "amb_birds", AmbCrickets = "amb_crickets", AmbRain = "amb_rain",
            AmbWind = "amb_wind", AmbFlies = "amb_flies", AmbBarren = "amb_barren", AmbFrogs = "amb_frogs",
            AmbSandHiss = "amb_sandhiss", AmbTrickle = "amb_trickle", AmbDrips = "amb_drips";

        // ---------- ids: the land's one-shots (P8 #279) ----------
        public const string FirstWaterDrop = "first_water_drop", FirstWaterBubble = "first_water_bubble", LooseStone = "eco_loose_stone";

        /// <summary>P9 #424 (B12.f): the wolves' howl at dusk (#425: a CC0 recording, Sfx/Eco/wolf_howl, assets-log 2026-11-08).</summary>
        public const string WolfHowl = "wolf_howl";

        // ---------- ids: the wolves', the dogs' and the ravens' voices (#447; CC0 recordings, docs/assets-log.md 2026-12-01) ----------
        /// <summary>#447: one wolf's howl (it leads; the chorus <see cref="WolfHowl"/> joins), the pups' yips, a child's howl back (small and
        /// cute, B21.a), the dog's bark (the hunt's flush), the sharper guard bark (B25.b), a pup's whine, the ravens' calls (B20).</summary>
        public const string WolfHowlSolo = "wolf_howl_solo", PupYips = "pup_yips", ChildHowl = "child_howl", DogBark = "dog_bark",
            GuardBark = "guard_bark", PupWhine = "pup_whine", RavenCall = "raven_call";
        /// <summary>#447: every wild voice (the wolves', the dogs', the ravens'): the world bus, heard from where they are
        /// (<see cref="MixLevels.Distance"/>), never at a jump scare's volume (<see cref="WildMaxVolume"/>).</summary>
        public static readonly string[] WildVoices = { WolfHowl, WolfHowlSolo, PupYips, ChildHowl, DogBark, GuardBark, PupWhine, RavenCall };
        /// <summary>#447 (owner, 2026-12-01: "never jump-scare loud"): no wild voice's cue goes above this.</summary>
        public const float WildMaxVolume = 0.55f;

        const string Eco = "Sfx/Eco/", Ui = "Sfx/Ui/", Care = "Sfx/Care/", Moment = "Sfx/Moment/", Amb = "Ambience/";

        static Dictionary<string, CueDef> all;

        /// <summary>All cues by id (built once).</summary>
        public static IReadOnlyDictionary<string, CueDef> All => all ??= Build();

        public static CueDef Get(string id) => id != null && All.TryGetValue(id, out var c) ? c : null;

        /// <summary>The cue for a keeper gesture (the same events the people react to, LifeTypes.KeeperGesture); null for
        /// gestures with no sound of their own (Return, Glance, HoldFinger) or a loop the view drives (Wipe → <see cref="WipeRub"/>).</summary>
        public static string ForGesture(AquariumCiv.Life.KeeperGesture g) => g switch
        {
            AquariumCiv.Life.KeeperGesture.FullClean => FullClean,
            AquariumCiv.Life.KeeperGesture.FlickTrash => MessFlick,
            AquariumCiv.Life.KeeperGesture.Prune => Prune,
            AquariumCiv.Life.KeeperGesture.Rain => Rain,
            AquariumCiv.Life.KeeperGesture.TapGlass => TapGlass,
            AquariumCiv.Life.KeeperGesture.TapPerson => TapPerson,
            _ => null,
        };

        static Dictionary<string, CueDef> Build()
        {
            var d = new Dictionary<string, CueDef>();
            void Add(CueDef c) => d.Add(c.id, c);

            // UI: short, dry, quiet; never louder than the world. Kenney Interface Sounds + RPG Audio (book).
            Add(new CueDef(UiTap, SoundBus.Ui, 0.45f, Ui + "click_001", Ui + "click_002").Jitter(0.6f).Limit(0.05f, 2, true).Prio(40).Len(0.15f).Buzz(HapticKind.Selection));
            Add(new CueDef(UiToggle, SoundBus.Ui, 0.45f, Ui + "toggle_001", Ui + "toggle_002").Limit(0.08f, 1, true).Prio(40).Len(0.2f).Buzz(HapticKind.Selection));
            Add(new CueDef(UiOpen, SoundBus.Ui, 0.4f, Ui + "open_001").Limit(0.1f, 1, true).Prio(45).Len(0.3f));
            Add(new CueDef(UiClose, SoundBus.Ui, 0.4f, Ui + "close_001").Limit(0.1f, 1, true).Prio(45).Len(0.3f));
            Add(new CueDef(UiBack, SoundBus.Ui, 0.4f, Ui + "back_001").Limit(0.1f, 1, true).Prio(40).Len(0.3f));
            Add(new CueDef(UiConfirm, SoundBus.Ui, 0.5f, Ui + "confirmation_001").Limit(0.2f, 1, true).Prio(55).Len(0.5f).Buzz(HapticKind.Light));
            Add(new CueDef(UiQuestion, SoundBus.Ui, 0.45f, Ui + "question_001").Limit(0.5f, 1).Prio(55).Len(0.5f));
            Add(new CueDef(UiScroll, SoundBus.Ui, 0.25f, Ui + "scroll_001").Jitter(1f).Limit(0.08f, 1, true).Prio(20).Len(0.15f));
            Add(new CueDef(CardArrive, SoundBus.Ui, 0.5f, Ui + "bookPlace1", Ui + "bookPlace2").Jitter(0.5f).Limit(0.3f, 1).Prio(60).Len(0.4f).Buzz(HapticKind.Light));
            Add(new CueDef(CardDismiss, SoundBus.Ui, 0.35f, Ui + "minimize_001").Limit(0.1f, 1, true).Prio(40).Len(0.3f));
            Add(new CueDef(BookOpen, SoundBus.Ui, 0.55f, Ui + "bookOpen").Limit(0.3f, 1).Prio(55).Len(0.6f));
            Add(new CueDef(BookClose, SoundBus.Ui, 0.5f, Ui + "bookClose").Limit(0.3f, 1).Prio(55).Len(0.5f));
            Add(new CueDef(BookPage, SoundBus.Ui, 0.45f, Ui + "bookFlip1", Ui + "bookFlip2", Ui + "bookFlip3").Jitter(0.8f).Limit(0.12f, 2, true).Prio(45).Len(0.5f));

            // Care: the keeper's touch on the glass (#37 placeholders stay for the rub and the swish: proc:*).
            Add(new CueDef(WipeRub, SoundBus.Care, 0.5f, "proc:rub").Looped().Limit(0f, 1).Prio(60).Len(1f));
            Add(new CueDef(WipeStart, SoundBus.Care, 0.3f, Care + "cloth1", Care + "cloth2", Care + "cloth3").Jitter(1f, 0.15f).Limit(0.35f, 1).Prio(45).Len(0.4f));
            Add(new CueDef(PaneClean, SoundBus.Care, 0.5f, Care + "glass_001", Care + "glass_002", Care + "glass_003").Jitter(0f).Limit(0.25f, 2).Prio(70).Len(1f).Buzz(HapticKind.Light));
            Add(new CueDef(FullClean, SoundBus.Care, 0.7f, Care + "confirmation_002").Limit(2f, 1).Prio(85).Len(1.2f).Buzz(HapticKind.Success).Ducks());
            Add(new CueDef(MessGrab, SoundBus.Care, 0.45f, Care + "handleSmallLeather", Care + "handleSmallLeather2").Jitter(1f).Limit(0.1f, 2).Prio(55).Len(0.4f).Buzz(HapticKind.Light));
            Add(new CueDef(MessDrop, SoundBus.Care, 0.45f, Care + "dropLeather").Jitter(1.5f).Limit(0.1f, 2).Prio(50).Len(0.4f));
            Add(new CueDef(MessFlick, SoundBus.Care, 0.6f, "proc:swish").Jitter(1f).Limit(0.08f, 3).Prio(60).Len(0.4f).Buzz(HapticKind.Medium));
            Add(new CueDef(Prune, SoundBus.Care, 0.45f, Care + "knifeSlice", Care + "knifeSlice2").Jitter(1.5f).Limit(0.12f, 2).Prio(55).Len(0.4f).Buzz(HapticKind.Selection));
            Add(new CueDef(WolfHowl, SoundBus.World, 0.5f, Eco + "wolf_howl").Jitter(1f).Limit(0.5f, 2).Prio(70).Len(4.2f).DucksAmbience()); // #425: a CC0 recording (assets-log 2026-11-08)
            // #447: the wild voices (CC0, assets-log 2026-12-01). Files normalised to the howl's loudness (active RMS about -18 dB, peaks
            // under -7 dBFS); the volumes here keep them under it [est]. Barks and yips are short: a cooldown so a scene can't machine-gun them.
            Add(new CueDef(WolfHowlSolo, SoundBus.World, 0.5f, Eco + "wolf_howl_solo").Jitter(0.8f).Limit(1f, 1).Prio(72).Len(7f).DucksAmbience());
            Add(new CueDef(ChildHowl, SoundBus.World, 0.45f, Eco + "child_howl").Jitter(0.5f).Limit(1f, 1).Prio(70).Len(2f).DucksAmbience());
            Add(new CueDef(PupYips, SoundBus.World, 0.4f, Eco + "pup_yips").Jitter(1.5f).Limit(0.8f, 1).Prio(55).Len(1.9f));
            Add(new CueDef(DogBark, SoundBus.World, 0.4f, Eco + "dog_bark").Jitter(1f).Limit(0.25f, 2).Prio(60).Len(0.4f));
            Add(new CueDef(GuardBark, SoundBus.World, 0.45f, Eco + "guard_bark").Jitter(0.8f).Limit(0.25f, 2).Prio(65).Len(0.4f));
            Add(new CueDef(PupWhine, SoundBus.World, 0.35f, Eco + "pup_whine").Jitter(1f).Limit(1f, 1).Prio(55).Len(0.8f));
            Add(new CueDef(RavenCall, SoundBus.World, 0.35f, Eco + "raven_call_a", Eco + "raven_call_b").Jitter(0.7f).Limit(2f, 1).Prio(45).Len(2.5f));
            Add(new CueDef(Pluck, SoundBus.Care, 0.5f, "proc:pop").Jitter(3f).Limit(0.07f, 3).Prio(55).Len(0.25f).Buzz(HapticKind.Light)); // #311: the tweezers lift a weed out (#730: the spade's sapling too; #685: no vine)
            Add(new CueDef(Rain, SoundBus.Care, 0.35f, Care + "drop_002", Care + "drop_003").Jitter(2f).Limit(0.15f, 3).Prio(45).Len(0.3f));
            Add(new CueDef(ShapeChannel, SoundBus.Care, 0.5f, Care + "footstep_grass_000", Care + "footstep_grass_001", Care + "footstep_grass_002").Jitter(1.5f, 0.12f).Limit(0.09f, 3).Prio(55).Len(0.3f).Buzz(HapticKind.Selection));
            Add(new CueDef(ShapeOutcrop, SoundBus.Care, 0.55f, Care + "impactMining_000", Care + "impactMining_001", Care + "impactMining_002").Jitter(1f).Limit(0.2f, 2).Prio(60).Len(0.5f).Buzz(HapticKind.Medium));
            Add(new CueDef(ShapeFail, SoundBus.Care, 0.3f, Care + "tick_002").Limit(0.6f, 1).Prio(40).Len(0.2f).Buzz(HapticKind.Warning));
            Add(new CueDef(TapGlass, SoundBus.Care, 0.45f, Care + "impactGlass_light_000", Care + "impactGlass_light_001", Care + "impactGlass_light_002").Jitter(1f).Limit(0.12f, 2, true).Prio(50).Len(0.4f).Buzz(HapticKind.Light));
            Add(new CueDef(TapPerson, SoundBus.Care, 0.4f, Care + "pluck_001", Care + "pluck_002").Jitter(2f).Limit(0.15f, 1, true).Prio(50).Len(0.3f).Buzz(HapticKind.Light));
            // #191: a wish given. Reuses the discovery clip as a stand-in (a small bright rise, world bus, the wisher's cheer follows).
            Add(new CueDef(WishGiven, SoundBus.World, 0.5f, "proc:gift").Limit(1f, 1).Prio(75).Len(1.2f).Buzz(HapticKind.Success));
            Add(new CueDef(Discovery, SoundBus.Care, 0.55f, Care + "maximize_003").Limit(1f, 1).Prio(80).Len(0.8f).Buzz(HapticKind.Success));

            // The glass and show-me: a knock back from inside (soft, lower, World bus so it doesn't duck), the camera's
            // "look at this", the show-me flower set down.
            // #144: the babble, made in code (ChatterBabble). Low, and it never ducks the music: it's a murmur in the room.
            for (int v = 0; v < BabbleVoices; v++)
                for (int c = 0; c < BabbleClips; c++)
                {
                    // #316: little pitch jitter of its own (each person's pitch comes in with the play); the muffled take is made on first use.
                    Add(new CueDef(Babble(v, c), SoundBus.World, 0.25f, "proc:babble" + v + "_" + c).Jitter(0.4f).Limit(0.4f, 2).Prio(20).Len(1.5f));
                    Add(new CueDef(BabbleMuffled(v, c), SoundBus.World, 0.3f, "proc:mbabble" + v + "_" + c).Jitter(0.4f).Limit(0.4f, 2).Prio(20).Len(1.5f));
                }
            Add(new CueDef(KnockBack, SoundBus.World, 0.4f, Moment + "impactWood_light_000").Jitter(0.3f).Limit(0.15f, 2).Prio(70).Len(0.4f).Buzz(HapticKind.Selection));
            Add(new CueDef(ShowMe, SoundBus.Ui, 0.45f, Ui + "maximize_001").Limit(0.5f, 1).Prio(60).Len(0.4f));
            Add(new CueDef(Flower, SoundBus.World, 0.3f, Care + "pluck_001").Limit(0.5f, 1).Prio(40).Len(0.3f));

            // World and era moments. The moment's own cues duck the music (era-moment.md §10).
            Add(new CueDef(Cheer, SoundBus.World, 0.7f, "proc:cheer").Limit(1.5f, 1).Prio(90).Len(1.5f).Buzz(HapticKind.Success).Ducks());
            Add(new CueDef(CheerSmall, SoundBus.World, 0.45f, "proc:cheer").Jitter(1f).Limit(1f, 1).Prio(70).Len(1f).Ducks());
            Add(new CueDef(Flute, SoundBus.Moment, 0.6f, Moment + "flute_drum_tag").Limit(5f, 1).Prio(90).Len(15.5f).Ducks());
            Add(new CueDef(Drum, SoundBus.Moment, 0.65f, Moment + "impactSoft_heavy_000", Moment + "impactSoft_heavy_001").Jitter(0.5f).Limit(0.25f, 2).Prio(75).Len(0.6f).Buzz(HapticKind.Light).Ducks());
            Add(new CueDef(TuneUp, SoundBus.Moment, 0.55f, Moment + "jingles_PIZZI01").Limit(2f, 1).Prio(80).Len(1f).Ducks());
            Add(new CueDef(Fiddle, SoundBus.Moment, 0.6f, Moment + "jingles_PIZZI07", Moment + "jingles_PIZZI03").Limit(1.5f, 1).Prio(85).Len(1.4f).Ducks());
            // The wave's knocks: one clip pitched up the pentatonic scale per lot (MomentCues adds the semitone), so no jitter.
            Add(new CueDef(Knock, SoundBus.Moment, 0.6f, Moment + "impactWood_light_000").Limit(0f, 4, true).Prio(80).Len(0.4f).Buzz(HapticKind.Selection).Ducks());
            Add(new CueDef(Hammer, SoundBus.Moment, 0.55f, Moment + "impactPlank_medium_000").Limit(0f, 4, true).Prio(80).Len(0.4f).Buzz(HapticKind.Selection).Ducks());
            Add(new CueDef(Thump, SoundBus.Moment, 0.6f, Moment + "impactSoft_heavy_000").Limit(0.5f, 1).Prio(75).Len(0.6f).Buzz(HapticKind.Medium).Ducks());
            Add(new CueDef(Bell, SoundBus.Moment, 0.7f, Moment + "impactBell_heavy_000").Limit(2f, 1).Prio(90).Len(2.5f).Buzz(HapticKind.Medium).Ducks());
            Add(new CueDef(CobbleTap, SoundBus.Moment, 0.4f, Moment + "footstep_concrete_000", Moment + "footstep_concrete_001", Moment + "footstep_concrete_002").Jitter(2f, 0.15f).Limit(0.07f, 3).Prio(60).Len(0.3f).Ducks());
            Add(new CueDef(Chord, SoundBus.Moment, 0.75f, Moment + "guitar_chord").Limit(3f, 1).Prio(95).Len(2f).Buzz(HapticKind.Success).Ducks());
            Add(new CueDef(Chime, SoundBus.Moment, 0.55f, Moment + "glass_005").Limit(1f, 1).Prio(80).Len(1f).Ducks());
            Add(new CueDef(PauseNote, SoundBus.Moment, 0.45f, Moment + "pan_flute_d5").Limit(3f, 1).Prio(80).Len(6f).Ducks());

            // Ambience loops (levels come from Ambience.Targets; the cue volume is the layer's full level).
            Add(new CueDef(AmbCalm, SoundBus.Ambience, 0.35f, Amb + "calm_wind_loop").Looped().Prio(10).Len(40f));
            Add(new CueDef(AmbBirds, SoundBus.Ambience, 0.4f, Amb + "birds_day_loop").Looped().Prio(10).Len(28.5f));
            Add(new CueDef(AmbCrickets, SoundBus.Ambience, 0.35f, Amb + "crickets_night_loop").Looped().Prio(10).Len(11f));
            Add(new CueDef(AmbRain, SoundBus.Ambience, 0.5f, Amb + "rain_loop").Looped().Prio(10).Len(88f));
            Add(new CueDef(AmbWind, SoundBus.Ambience, 0.5f, Amb + "calm_wind_loop").Looped().Prio(10).Len(40f));
            // A few flies circling (made in code: no CC0 fly buzz found on Kenney/OpenGameArt). Subtle even at full.
            Add(new CueDef(AmbFlies, SoundBus.Ambience, 0.18f, "proc:flies").Looped().Prio(10).Len(8f));
            // P8 (#247): made in code for the gray-box (Tools-free numpy synth: dry wind, sand hiss, crackling dirt, a loose
            // stone; frogs over a soft lap). Ours, so CC0; replace with recorded ones once the look is approved.
            // #280: recorded CC0 (docs/assets-log.md). Levels set against the old code-made beds (barren -26 dB, frogs -32 dB effective):
            // wind is the recording at about -27 dB, the sand's hiss under it, frogs a touch under the old bed, the soil faint.
            // #520: 0.9 -> 0.68; the wind plays as two voices (BarrenWind), their mean power is a bit under the old single loop.
            Add(new CueDef(AmbBarren, SoundBus.Ambience, 0.68f, Amb + "barren_wind_loop").Looped().Prio(10).Len(30f));
            // #331: not a bed: SandGusts plays 2-6 s gusts of these four cuts (the AudioDirector keeps the loop silent unless the debug panel forces it).
            Add(new CueDef(AmbSandHiss, SoundBus.Ambience, 0.6f, Amb + "barren_sand_gust_1", Amb + "barren_sand_gust_2", Amb + "barren_sand_gust_3", Amb + "barren_sand_gust_4").Looped().Prio(10).Len(8f));
            // #315: the recorded chorus loop is no longer played (the view makes single croaks, see FrogCroaker); the layer's level
            // still says how frog-filled the hour is, and its cue volume is the croaks' full level.
            Add(new CueDef(AmbFrogs, SoundBus.Ambience, 0.55f, Amb + "frogs_pond_rec_loop").Looped().Prio(10).Len(28f));
            Add(new CueDef(AmbTrickle, SoundBus.Ambience, 0.5f, Amb + "soil_trickle_loop").Looped().Prio(10).Len(30f));
            Add(new CueDef(AmbDrips, SoundBus.Ambience, 0.35f, Amb + "soil_drips_loop").Looped().Prio(10).Len(30f));
            Add(new CueDef(LooseStone, SoundBus.Ambience, 0.5f, Eco + "loose_stone_a", Eco + "loose_stone_b", Eco + "loose_stone_c").Jitter(1.5f, 0.2f).Limit(2f, 1).Prio(15).Len(1f));
            // P8 #279: the first water in the hollow: a drop, then a bubble (CC0 recordings, see docs/assets-log.md).
            Add(new CueDef(FirstWaterDrop, SoundBus.World, 0.5f, Eco + "first_water_drop").Limit(1f, 1).Prio(70).Len(1f));
            Add(new CueDef(FirstWaterBubble, SoundBus.World, 0.4f, Eco + "first_water_bubble").Limit(1f, 1).Prio(70).Len(1f));
            return d;
        }
    }
}
