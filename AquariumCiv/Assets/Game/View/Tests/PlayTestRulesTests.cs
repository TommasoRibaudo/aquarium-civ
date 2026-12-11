using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #821: a ratchet on the PlayMode test sources (Assets/Game/View/PlayTests) so the slow, flaky habits don't grow back: fixed waits
    /// over a second (a test waits for a condition with Until, or WaitAtMost) and long skips of game time (a grown state comes from
    /// PlayTestBase.OpenBox). The counts may only go DOWN: when you remove some, lower the constant to the new count in the same change.
    /// A class file that isn't in <see cref="Grandfathered"/> (created after 2026-11-30) may have no fixed wait over 1 s at all.
    /// tooling.md "How to write a PlayMode test".
    /// </summary>
    public class PlayTestRulesTests
    {
        /// <summary>new WaitForSecondsRealtime(x) / new WaitForSeconds(x) with a literal x &gt; 1, on 2026-11-30. May only go down.</summary>
        const int MaxLongFixedWaits = 401;
        /// <summary>DebugSkipYears(x) / SkipSeasons(x) with a literal x &gt;= 5, on 2026-11-30. May only go down.</summary>
        const int MaxLongSkips = 79;

        static readonly Regex FixedWait = new(@"new\s+WaitForSeconds(?:Realtime)?\(\s*([0-9]*\.?[0-9]+)[fFdD]?\s*\)");
        static readonly Regex LongSkip = new(@"\b(?:DebugSkipYears|SkipSeasons)\(\s*([0-9]*\.?[0-9]+)[fFdD]?\s*\)");
        static readonly Regex LineComment = new(@"//.*$", RegexOptions.Multiline);

        /// <summary>The PlayTests files on 2026-11-30 (file names without .cs). Never add to it: a new file follows the rules.</summary>
        static readonly HashSet<string> Grandfathered = new()
        {
            "HeroWishProof", "ApartGroupsPlayTests", "ApartPondPlayTests", "ApartTowerPlayTests", "AskFitPlayTests", "AudioPlayTests", "B3FixPlayTests",
            "Batch3CheatPassShots", "Batch3TesterFixesPlayTests", "Batch5Shots", "Batch7Shots", "Batch8Shots", "BirdCallPlayTests",
            "BookCloseShots", "BookPlayTests", "BoxCompletePlayTests", "BoxTwoPlayTests", "BuildingCardPlayTests", "Bundle4PlayTests",
            "Bundle5PlayTests", "BundleTwoShots", "BushShots", "BushViewPlayTests", "CameraGlassFeelPlayTests", "CameraModePlayTests",
            "Camp692Shots", "CampAnimalPlayTests", "CampCampPlayTests", "CampFramePlayTests", "CampLandPlayTests", "CampPropPlayTests",
            "CampRackShots", "CampStashPlayTests", "CampTreePlayTests", "CaptionEveryLinePlayTests", "CardStackPlayTests", "CarePlayTests",
            "CharmTreeShots", "ChaseEndPlayTests", "ChatterPlayTests", "ChoiceScenePlayTests", "CleanHintPlayTests", "DebugDockLockTests",
            "DebugNewBoxPlayTests", "DeepBoxShots", "DeerHuntPlayTests", "DeerScenesPlayTests", "DeerWolfPlayTests", "DenseWoodCheatPlayTests",
            "DilemmaCardPlayTests", "DilemmaCheatsPlayTests", "DogPlayTests", "EcoMistPlayTests", "EcoMistViewPlayTests", "EcoPhonePlaythrough",
            "EcoWaterJobsPlayTests", "EcoWaterPlayTests", "EveningTalkPlayTests", "FamilyTreePlayTests", "Fb10Shots", "Fb4CampPropsShots",
            "Fb5GlassShots", "Fb5PassShots", "Fb5SeasonShots", "Fb7PassShots", "Fb8WinterShots", "Fb9Shots",
            "FeatherPolePlayTests", "FeatherPoleSteadyPlayTests", "Feedback2Playthrough", "Feedback3Playthrough", "Feedback4Playthrough", "Feedback5Playthrough",
            "FeedbackPillPlayTests", "FeedbackSheetPlayTests", "FeedbackShotPlayTests", "FirstRunPlayTests", "FirstRunPolishPlayTests", "FirstRunWordsClearPlayTests",
            "FishChainPlayTests", "FishNestPlayTests", "FisherShorePlayTests", "FishingPlayTests", "FrameScrollEvidence", "FrostCostProbe",
            "FrostTestPlayTests", "GestureEdgePlayTests", "GhostFramePlayTests", "GlassBallCheatPlayTests", "GlassDirtShotsPlayTests", "GlassMotionPlayTests",
            "GlassPlayTests", "GlassUiPlayTests", "GrassHideShots", "GrimeLookPlayTests", "GrimeMatrixPlayTests", "HistoryBuiltPlayTests",
            "HitFxPlayTests", "HudInfoPlayTests", "HudTopRowPlayTests", "HugsToddlersPlayTests", "HuntViewPlayTests", "KidsTogetherPlayTests",
            "KitShots", "LandReplayPlayTests", "LandscapingPlayTests", "LastEveningLeanPlayTests", "LastEveningPlayTests", "LastEveningShots789",
            "LaundryPlayTests", "LeakPlayTests", "LidPlayTests", "LifeArrivalPlayTests", "LifeSlotPlayTests", "LightPlayTests",
            "LightShots", "MistDuskPlayTests", "MomentPlayTests", "NameSheetLayoutPlayTests", "NaturalUsesPlayTests", "NewGrassPlayTests",
            "NewStartPhonePlaythrough", "NewStartPlayTests", "NightShots", "OldPolishPlayTests", "OneSheetPlayTests", "OpenQuestionsSignOff.Fb5",
            "OpenQuestionsSignOff.Pt1", "OpenQuestionsSignOff.Pt1b", "OpenQuestionsSignOff", "P7SelfPlayTests", "PeopleBundleShots", "PeopleTalkShots",
            "PeopleWiringPlayTests", "PersonCardPlayTests", "PersonCardRenamePlayTests", "PinTagLiftPlayTests", "PlayTestBase", "Playtest1BPlaythrough",
            "PolishNight1MediaShots", "PolishPlayTests", "PondLifePlayTests", "PondPlacingPlayTests", "PulseQuestionPlayTests", "RabbitKnockFrames",
            "RabbitViewPlayTests", "RackMovePlayTests", "ReplanKeepsPlansPlayTests", "ReplanWatchPlayTests", "RetrofitShots", "RimShots",
            "RitualPlayTests", "RitualViewPlayTests", "RunInPlayTests", "SaveSandbox", "SeasonPlayTests", "SeedGhostPlayTests",
            "SettingBoxPlayTests", "SettingsPlayTests", "ShapingPlayTests", "ShapingTrayPlayTests", "ShowMePlayTests", "SlicePlaythroughSmoke",
            "StagedMomentPlayTests", "StallPlayTests", "StatuePlayTests", "StatueShots776", "StoryDirectorPlayTests", "StoryEventShots.Lean",
            "StoryEventShots", "TelemetryPlayTests", "TestStatics", "Tester1FixPlayTests", "Tester2FixPlayTests", "TimeLapsePlayTests",
            "TimeLapseScreenPlayTests", "TravellersPlayTests", "TweezersPlayTests", "UiCaptureTour", "VillagePlayTests", "WalkSmoothPlayTests",
            "WeedShots559", "WorldTapPlayTests", "WritingViewShots", "ZoomLurchPlayTests",
        };

        static string Dir => Path.Combine(Application.dataPath, "Game", "View", "PlayTests");

        static IEnumerable<(string name, string code)> Sources() =>
            Directory.GetFiles(Dir, "*.cs", SearchOption.AllDirectories)
                .Select(p => (Path.GetFileNameWithoutExtension(p), LineComment.Replace(File.ReadAllText(p), "")));

        static IEnumerable<float> Literals(Regex r, string code) =>
            r.Matches(code).Cast<Match>().Select(m => float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));

        [Test]
        public void TheSourcesAreFound()
        {
            Assert.IsTrue(Directory.Exists(Dir), Dir);
            Assert.Greater(Sources().Count(), 100, "the PlayTests sources");
        }

        [Test]
        public void FixedWaitsOverASecondDontGrow()
        {
            var per = Sources().Select(s => (s.name, n: Literals(FixedWait, s.code).Count(x => x > 1f))).Where(s => s.n > 0).OrderByDescending(s => s.n).ToList();
            int total = per.Sum(s => s.n);
            Debug.Log($"[play test rules] fixed waits over 1 s: {total} (max {MaxLongFixedWaits}); most: {string.Join(", ", per.Take(5).Select(s => s.name + " " + s.n))}");
            Assert.LessOrEqual(total, MaxLongFixedWaits, "a new fixed wait over 1 s: wait for the condition (Until / WaitAtMost) instead. Removed some? Lower MaxLongFixedWaits to " + total);
        }

        [Test]
        public void LongSkipsOfGameTimeDontGrow()
        {
            int total = Sources().Sum(s => Literals(LongSkip, s.code).Count(x => x >= 5f));
            Debug.Log($"[play test rules] DebugSkipYears/SkipSeasons of 5 or more: {total} (max {MaxLongSkips})");
            Assert.LessOrEqual(total, MaxLongSkips, "a new long skip of game time: start from a grown box (PlayTestBase.OpenBox) instead. Removed some? Lower MaxLongSkips to " + total);
        }

        [Test]
        public void ANewClassFileHasNoFixedWaitOverASecond()
        {
            var bad = Sources().Where(s => !Grandfathered.Contains(s.name))
                .Select(s => (s.name, n: Literals(FixedWait, s.code).Count(x => x > 1f))).Where(s => s.n > 0)
                .Select(s => $"{s.name} ({s.n})").ToList();
            Assert.IsEmpty(bad, "new PlayTests files wait for a condition, never a fixed time over 1 s (tooling.md \"How to write a PlayMode test\")");
        }
    }
}
