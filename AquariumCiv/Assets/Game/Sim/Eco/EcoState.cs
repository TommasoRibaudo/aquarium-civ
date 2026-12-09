using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>
    /// The saved layers of the ecology (SimState.eco): cover, soil and moisture per site cell, the box's air and glass,
    /// the water table, the Keeper's tree, the animals, the gates. Plain fields and flat arrays so JsonUtility round-trips
    /// it; an old save has none of this and loads with <see cref="on"/> false. No dice are stored: every chance is a hash
    /// of (seed, cell, season) (EcoModel), so the ecology never draws from rng, econRng or storyRng.
    /// </summary>
    [Serializable]
    public class EcoState
    {
        public bool on;
        public int seed;                // keys the hash dice
        public int season;              // ecology steps done (one a season); season % 4: 0 spring .. 3 winter

        public byte[] cover;            // EcoCover per cell
        public float[] soil, moisture;
        /// <summary>#266, per cell, 0..1. wet = how wet the ground LOOKS (the mist's wet area; dries within a few game months);
        /// puddle = water standing on soaked low ground (a drinking source while there is no pond); sprout = first shoots on
        /// bare ground, 1 = it turns to grass. Null in an old save (EcoModel makes them).</summary>
        public float[] wet, puddle, sprout;
        /// <summary>#569, per cell, 0..1: the ground the mister's water fell on, remembered. Seedlings take and seedlings and young
        /// trees grow faster on it, and it greens sooner; it fades a little each season (EcoTuning.wateredKeep). Null in an old save (EcoModel makes it).</summary>
        public float[] watered;
        public float humidity, grime, droplets;
        /// <summary>The water table (terrain height units), its peak so far, and the pond's level (-1000 = no pond yet).</summary>
        public float table, tablePeak, pondLevel = -1000f;
        public float soaked;            // water the Keeper's mist has sent down since the last step
        /// <summary>#564: the glass voice's first line on the first mist has been said (never again).</summary>
        public bool firstMistWords;
        /// <summary>#687: the water the table took since the last season step (the monthly soaks and the strokes that fed the pond; the
        /// season's cap holds over it), and the monthly soaks done since then (0 in a run stepped by seasons only: the season step then
        /// soaks the old way). Both 0 in an old save.</summary>
        public float soakTaken;
        public int soakMonths;
        /// <summary>#687, not saved: all the water the table has taken since this state was loaded (the paired-run totals read it).</summary>
        [NonSerialized] public double soakedIn;
        public float rabbits, birds;
        /// <summary>#282: the cells where rabbit tracks show (chosen once, at the meadow's edge, when the tracks come), the cell
        /// the first rabbit hops in at (-1 = none yet), whether the view has played that arrival, and rabbits caught so far.</summary>
        public int[] trackCells;
        public int rabbitArrivalCell = -1;
        public bool rabbitArrivalSeen;
        public int rabbitsCaught;
        /// <summary>#676: the view day a hunt last brought a rabbit home (-1 never): the camp pot makes rabbit stew that day and the next.</summary>
        public long rabbitCatchDay = -1;
        /// <summary>#283: hides drying by the fire (one per catch; #284 turns them into tents and takes them with TakeHides), all hides ever
        /// taken, and the hunt resolver's mark: on view day <see cref="huntDay"/> the first <see cref="huntDone"/> hunts are settled.</summary>
        public int hidesDrying, hidesTotal;
        public long huntDay = -1;
        /// <summary>#284: the camp's first tent. 0 = not armed (the gate has not opened, or an old save where it already had), 1 = the gate
        /// opened and the first tent waits for its hides, 2 = it was raised (the moment was played). <see cref="tentsFromHides"/> counts tents raised from hides.</summary>
        public int campTentState;
        public int tentsFromHides;
        public int huntDone;
        public int wildSeeds;
        // The cover counts taken at the end of the last step. The model reads these mid-step (as the lab's did), so they
        // are saved rather than recounted: a mist between steps must not change what the next step sees.
        public int cGrass, cTall, cBush, cSeedlings, cYoung, cTrees, cReeds, cPond;

        // The Keeper's one tree (keepers-hands 4). Planted when treeCell >= 0.
        public int treeCell = -1;
        public float treeProgress, treeWeeds;
        public int treeStage;           // 0 seed, 1 sprout, 2 sapling, 3 young, 4 grown
        public int keeperMistings;      // the people learn from these
        /// <summary>#314: the creeping vine, as site cells (a strand grows one cell a season at its tip; see EcoModel.Vines). Empty until the camp has a shaded, damp edge.</summary>
        public List<int> vine = new List<int>();
        public bool treeWilting;

        // Gates: the game month each opened (-1 = closed).
        public int campGateMonth = -1, villageGateMonth = -1;

        // P8 #288: the bushes. The first one that came up (a sign the people notice; -1 = none yet) and what has been picked:
        // parallel lists, cell / the view day of the last pick / berries left (0..1) at that day (see EcoBushes).
        public int firstBushCell = -1;
        /// <summary>#385: where the berry thickets stand (site cells; -1 = not yet). The first is set by the first bushes, the second
        /// by a stray far from the first once the first has filled in. Bushes spread inside them and thin out elsewhere.</summary>
        public int thicketA = -1, thicketB = -1;
        /// <summary>#418: the placed thicket's radius (box units) round <see cref="thicketA"/>; 0 = no placed thicket. thicketB is no longer
        /// set (one thicket per box, placed-life spec §5.1): it stays in the save so an old one loads.</summary>
        public float thicketRadius;
        /// <summary>#728 (landscaping.md 8.2): the berry thickets, in the order they were placed (up to <see cref="EcoTuning.thicketMax"/>). The first is
        /// the thicket jar's; every further one is an earned bush (#726). <see cref="thicketA"/> / <see cref="thicketRadius"/> stay in step with the
        /// first, and a save from before the list (one thicket in those two fields) is read as a one-thicket list.</summary>
        public List<Thicket> thickets = new List<Thicket>();
        /// <summary>#709 (B71): the one nest, in a bush of a thicket. An old save has none (built = false: no nest yet).</summary>
        public Nest nest = new Nest();

        /// <summary>#726 (landscaping.md §8.1, decision 2026-11-14): what the Keeper has earned to plant. <see cref="seedsPouch"/> seeds (each
        /// plants a normal tree seedling, #727) and <see cref="bushesPouch"/> bushes (each plants a small thicket, #728), at most
        /// <see cref="EcoTuning.landscapePouchCap"/> waiting each. <see cref="seedSteps"/> / <see cref="bushSteps"/> count the civ steps
        /// already paid out to each counter, <see cref="peakPeople"/> the most people, <see cref="peakKinds"/> the most kinds of building and <see cref="peakTrees"/> the most grown trees the box ever had. A save from before has all zero:
        /// the first month pays what the civ's size owes, up to the cap.</summary>
        public int seedsPouch, bushesPouch, seedSteps, bushSteps, peakPeople, peakKinds, peakTrees;
        /// <summary>#730: the game month the history last said a corner was cleared (-1 never): one line a month, however many plants come out.</summary>
        public long clearedLineMonth = -1;

        /// <summary>#417 the life jar (placed-life spec §2, §9): one entry per <see cref="LifeSpecies"/>, keyed by name so adding a
        /// species never breaks a save. <see cref="jarOn"/> is false in a save from before the jar: the model migrates it once
        /// (EcoModel.EnsureJars: rabbits that arrived and wild bushes count as placed).</summary>
        public bool jarOn;
        public List<LifeJarEntry> jars = new List<LifeJarEntry>();

        /// <summary>#420 the deer (placed-life spec §4.1, §5.3): stags and does in the herd (fawns counted in as they come), the herd's
        /// home (the placed cell; -1 none), deer the hunt took, the fawns of the last spring (the view's), the first stag's antlers over
        /// the chief's tent (game month, -1 none), the white stag (a <see cref="WhiteStag"/>) and the month it was seen. An old save has
        /// none of this: no deer.</summary>
        public int deerStags, deerDoes, deerHome = -1, deerTaken, deerFawns;
        public long antlersMonth = -1, whiteStagMonth = -1;
        public int whiteStag;
        /// <summary>#420: the people's deer hunts already settled on view day <see cref="deerHuntDay"/> (as huntDay / huntDone).</summary>
        public long deerHuntDay = -1;
        public int deerHuntDone;
        /// <summary>#421 the ducks (spec §5.4): the wild flock (pen ducks are #431 and are counted apart), its home (the placed edge cell),
        /// eggs in the nests now (laid in spring, hatched at the end of summer), the ducklings of the last hatch, eggs the people took,
        /// and the month the feathers first fletched the hunters' arrows (-1 not yet).</summary>
        public int ducks, duckHome = -1, duckEggs, ducklings, eggsTaken;
        /// <summary>#422: eggs taken this spring (a spring whose nests the people emptied is the ducks' lean season) and wild ducks a
        /// taker other than the people took (the wolves, #437).</summary>
        public int eggsTakenSpring, ducksTaken;
        public long fletchedMonth = -1;
        /// <summary>#421 the fish (spec §5.5): the stock, its home (the placed deep cell) and the fish caught.</summary>
        public int fish, fishHome = -1, fishCaught;
        /// <summary>#543 the fish chain: fish in the fish basket (just caught), fish hanging on the rack to dry (fresh, hung on view day
        /// <see cref="fishRackDay"/>, and dry: hung before that day), dried fish on the food pile, and the last view day the camp ate from it.
        /// Old saves have none of these: all zero, no day.</summary>
        public int fishBasket, fishRackFresh, fishRackDry, fishPile;
        public long fishRackDay = -1, fishEatDay = -1;

        /// <summary>#437 the wolves (spec §4.1, §5.6): the jar's clock (the first season-end the herd held 5 deer in a row; -1 not now),
        /// the pack (the pair is the floor; <see cref="wolfPups"/> born this spring, <see cref="wolfYearlings"/> last spring's, who
        /// leave at the box's edge in autumn), the den cell, the month of the first pups, the young that ever left and the last time
        /// some did (the view's fade at the edge), boldness (0..1, starts 0.2), chases and kills.</summary>
        public long deerFiveSince = -1;
        public int wolves, wolfPups, wolfYearlings, wolfDen = -1, wolvesLeft, wolvesLeftLast;
        public long wolfFirstPupsMonth = -1, wolvesLeftMonth = -1;
        public float wolfBold = 0.2f;
        public int wolfChases, wolfKills;
        public long wolfChaseMonth = -1;
        public bool wolfChaseCaught;
        /// <summary>#437: the latest kills (at most <see cref="EcoModel.WolfKillsKept"/>), oldest first: the ravens' spots.</summary>
        public List<WolfKill> wolfKillLog = new List<WolfKill>();
        /// <summary>#437 choice 6.1's answer (a <see cref="WolfWay"/>) and when. The meat thief and its choice were cut 2026-12-03 (owner,
        /// #442): no new box sets these; an old save's answer still sets when the lost pup can come (SimCore.PupPathFrom). The thefts' own
        /// fields went with it (JsonUtility skips an old save's values). No eyes at the firelight until <see cref="wolfQuietUntil"/>.</summary>
        public int wolfWay;
        public long wolfWayMonth = -1, wolfQuietUntil = -1;
        /// <summary>#424 / B12.f: the first howl after the wolves were placed has played (it comes at the first dusk; kept in the save so a
        /// box closed before dusk still hears it next time, and never twice).</summary>
        public bool firstHowlHeard;
        /// <summary>#437 the white wolf (choice 6.5, a pure moment): the month it howled on the ridge (-1 never; once per box).</summary>
        public long whiteWolfMonth = -1;
        /// <summary>#437 / #431 / #446 the duck pen (spec §7): built (#431 sets it; the debug pen too), pen ducks (#431's; apart from the
        /// wild flock), the night the pack circled it (-1 not yet; once), and how it is guarded (a <see cref="PenGuard"/>).</summary>
        public bool duckPen;
        public int penDucks, penGuard;
        public long penCircledMonth = -1;
        /// <summary>#431 (B18) the village's tame places, at most two (SimCore.Pens.cs): the month the duck pen and the fish pond were built (-1
        /// not yet; the pen's flag is <see cref="duckPen"/> above), the fish in the fish pond, the notable who keeps them (-1: anyone), the
        /// pen's eggs and the pond's fish the people took, the last view day of each (one a day), the build scenes the view has played (bit 1
        /// the pen's, bit 2 the pond's: each once), and the month a pen that found no ground tries again. An old save has none: no pens.</summary>
        public bool fishPond;
        public long duckPenMonth = -1, fishPondMonth = -1, penEggDay = -1, pondScoopDay = -1, penRetryMonth = -1;
        public int pondFish, penKeeper = -1, penEggsTaken, pondFishScooped, pensBuiltSeen;
        /// <summary>#432 (B19) the weir (SimCore.Weir.cs): the month it was built (-1 not yet; once per box), the view day of the last morning
        /// lift (one a day), the lifts and the fish they took, and whether the view played its build scene. An old save has none.</summary>
        public long weirMonth = -1, weirLiftDay = -1;
        public int weirLifts, weirFishCaught;
        public bool weirBuiltSeen;

        /// <summary>#438 the dogs (spec §5.7): the lost pup (the spring it was found and by which child; -1 none waiting; the next spring it
        /// can be found again after "leave it"; how many times it was asked), every dog that ever lived (gone ones keep their
        /// record), the next litter, the first guard bark, and the first dog's record for the book.</summary>
        public long pupFoundMonth = -1, pupNotBefore = -1, nextLitterMonth = -1, dogGuardMonth = -1;
        public int pupFinder = -1, pupAsked, dogNextId = 1;
        public List<Dog> dogs = new List<Dog>();
        public int firstDogId = -1, firstDogKeeperId = -1;
        public string firstDogKeeperName = "", firstDogName = "";
        public long firstDogMonth = -1;
        public List<int> bushPickCell = new List<int>();
        public List<long> bushPickDay = new List<long>();
        public List<float> bushPickLeft = new List<float>();

        /// <summary>P8 #281: bit per site cell, set = it was green when the player last looked (EcoSeen). Null = never recorded
        /// (an old save): nothing shows as fresh.</summary>
        public byte[] seen;

        /// <summary>Milestones reached and the game month of each (parallel lists; see EcoMilestones).</summary>
        public List<string> milestoneKeys = new List<string>();
        public List<long> milestoneMonths = new List<long>();

        public long MonthOf(string key)
        {
            int i = milestoneKeys.IndexOf(key);
            return i < 0 ? -1 : milestoneMonths[i];
        }

        public bool Reached(string key) => milestoneKeys.Contains(key);
    }

    /// <summary>#728: one berry thicket, a disc round a placed cell (a ragged edge, see EcoModel.Thickets). Saved.</summary>
    [Serializable]
    public class Thicket
    {
        /// <summary>The site cell it was placed on (its centre).</summary>
        public int cell = -1;
        /// <summary>Its disc radius now (box units). #729 lets it shrink as the box holds more thickets.</summary>
        public float radius;
        /// <summary>#730: bushes the Keeper plucked out of this thicket: its target is lower by this many (a plucked bush does not grow back; the
        /// pluck means "make room"). [est: the other choice was a short memory of the cleared cell, then regrowth.]</summary>
        public int trim;
    }

    /// <summary>#437: what became of a wolf kill: the ravens circle it (Open), the wolves ate it, or the people took the meat (choice 6.3).</summary>
    public enum KillEaten { Open = -1, Wolves = 0, People = 1 }

    /// <summary>#437: one wolf kill, as the view reads it (the ravens over it, B20, B23.b): where, when, what (a <see cref="LifeSpecies"/>;
    /// a fawn or an old doe for the deer; a pen duck), who ate it (a <see cref="KillEaten"/>), and whether choice 6.3 was raised on it. Saved.</summary>
    [Serializable]
    public class WolfKill
    {
        public int cell = -1, prey;
        public long month;
        public bool fawn, pen;
        public int eatenBy = (int)KillEaten.Open;
        public bool asked;

        public LifeSpecies Prey => (LifeSpecies)prey;
        public KillEaten EatenBy => (KillEaten)eatenBy;
    }

    /// <summary>#437 choice 6.1's answer: not asked yet, chase them off, or leave them the scraps. The choice was cut 2026-12-03 (#442):
    /// only an old save holds Chase or Scraps (it still times the lost pup).</summary>
    public enum WolfWay { None = 0, Chase = 1, Scraps = 2 }

    /// <summary>#446 the duck pen's guard after the wolves circled it (spec §7): none yet, a thorn fence, or the dogs keep watch.</summary>
    public enum PenGuard { None = 0, Fence = 1, Dogs = 2 }

    /// <summary>#438 one dog (spec §5.7, P0): its line (generation 0 is the adopted wolf pup), its keeper (the child it is bonded to;
    /// -1 none), its look (P0's drift: ear droop, coat patch and tail curl 0..1, muzzle length 1 = a wolf's), when it was born and how long
    /// it lives, and when it was gone (-1 alive). Saved.</summary>
    [Serializable]
    public class Dog
    {
        public int id, gen, keeperId = -1, parentId = -1, lifeMonths = 132;
        public string name = "";
        public long bornMonth, goneMonth = -1;
        public float earDroop, patch, tailCurl, muzzle = 1f;
        /// <summary>The grey round the muzzle has been told (a history line once).</summary>
        public bool greyTold;

        public bool Alive => goneMonth < 0;
    }

    /// <summary>The milestone keys of <see cref="SimCore.EcoMilestone"/>: one beat each of the land's arc.</summary>
    public static class EcoMilestones
    {
        public const string FirstGreen = "first_green", FirstBush = "first_bush", FirstRabbit = "first_rabbit", RabbitTracks = "rabbit_tracks", FirstBird = "first_bird",
            SeedUnlocked = "seed_unlocked", TreePlanted = "tree_planted", PeopleWater = "people_water",
            TreeSprout = "tree_sprout", TreeSapling = "tree_sapling", TreeYoung = "tree_young", TreeGrown = "tree_grown",
            FirstWoodTree = "first_grown_tree", WaterSurfaced = "water_surfaced", CampGate = "camp_gate", VillageGate = "village_gate";

        /// <summary>The tree's stage milestones, indexed by stage - 1.</summary>
        public static readonly string[] TreeStages = { TreeSprout, TreeSapling, TreeYoung, TreeGrown };
    }

    /// <summary>What one spot of the box is like (SimCore.EcoAt).</summary>
    public struct EcoCell
    {
        public int cell;
        public EcoCover cover;
        public float moisture, soil, height;
        public bool belowFloodLine;     // a hollow the water can reach: nobody builds here
    }

    /// <summary>The Keeper's tree and what it needs (SimCore.EcoTree).</summary>
    public struct EcoTreeInfo
    {
        public bool planted, grown, wilting;
        public int cell, stage;         // stage 0 seed, 1 sprout, 2 sapling, 3 young, 4 grown
        public float x, z;
        public float progress;          // toward the next stage's threshold: see stageProgress
        public float stageProgress;     // 0..1 within the current stage
        public float water, light, weeds; // 0..1: how wet its foot is, how much light reaches it, how overgrown
        public int keeperMistings;
    }
}
