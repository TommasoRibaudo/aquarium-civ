using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// Tunables for the slice's world. Ported from the prototypes with the A/B switches resolved by the gates
    /// (decisions.md 2026-10-29): mess slows the work pace (Gate 1, at most −25 % at the 48 h cap) but never touches the
    /// people's mood; story events and yearly snapshots are always on (Gate 2).
    /// </summary>
    [Serializable]
    public class SimConfig
    {
        public float yearsPerRealHour = 1f;     // 1 real hour = 1 game year (Gate 2)
        public float notableAgeFactor = 1f;     // notables age with the calendar (user, 2026-10-29: half-speed aging confused people)
        // Life stages. For the slice notables live a normal lifespan, as in the prototypes (user, 2026-10-29: "for this
        // playthrough make the notables live like the others, for the final game we will expand it"). Adulthood (16),
        // parenthood (20–40) and marriage (≤ 50) are fixed in the sim.
        // Planned final-game profile (decisions.md 2026-10-29 "Notable aging" / "Life stages": "Only stretch elderly"):
        // lifespan 110–160, elderAge 90, eldestStoryAge 120, masterAge 50.
        public float lifespanMin = 55f;         // a notable dies of old age at a lifespan drawn from [min, max)
        public float lifespanMax = 80f;
        public float masterAge = 50f;           // old enough to take an apprentice (user, 2026-10-29: "apprentices 50")
        public float elderAge = 45f;            // elders
        public float eldestStoryAge = 60f;      // the eldest tells the founding story in winter from this age
        public float retireAge = 65f;           // a notable leaves their everyday job and becomes an elder (user, 2026-10-29: "retirement at 65 fine")
        public float messFullHours = 48f;       // mess reaches its cap after this many real hours
        public float outputPenaltyMax = 0.25f;  // work-pace drop at full mess (Gate 1)
        // Care moves up (#60, life-in-the-box §7, choice 6 ★): in the town, sweepers really trim
        // overgrowth, slowly, in real hours like the mess. Never the glass. However many there are, they clear at most
        // careMaxShare of what the mess brings in, so mess still grows and the Keeper always has care to do.
        public int peoplePerCrowdSweeper = 12;   // the crowd puts one sweeper out per this many people (§5 "Town care")
        public float trimPerHour = 0.005f;       // overgrowth one sweeper trims per real hour (mess brings 1/48 ≈ 0.021)
        public float careMaxShare = 0.5f;        // all sweepers together clear at most this share of the incoming overgrowth
        // Shaping by placement (#82; SimCore.Shaping.cs): shared charges, refilled by cleaning and over time while the
        // people are happy (decisions.md "Shaping limit"). Amounts are first guesses, tuned later by E2.
        public float shapingStartCharges = 2f;
        public float shapingMaxCharges = 3f;        // the camp's cap; each later era holds one more
        public float shapingPerHappyYear = 0.5f;    // charges per game year while mood >= shapingHappyMood
        public float shapingHappyMood = 0.6f;
        public float shapingPerGrime = 0.5f;        // charges for wiping the whole glass (scaled to what was really wiped)
        public float shapingPerOvergrowth = 0.4f;   // ... for trimming all the overgrowth
        public int buildingSlots = 20;          // the economy's building cap (where they stand is Settle's: Building.x/z, lotId)
        // Organic placement (M2, #32; Sim/Settle): every building gets a lot, paths wear in from walking. Off only for
        // tests that compare the economy with and without it. terrainPreset picks the box's land (0 = the style kit's).
        public bool settle = true;
        public int terrainPreset = 0;
        // The Keeper's hands on the land (keepers-hands.md; Sim/Eco, #243): a barren box that the mister greens, a tree, a
        // pond, and two gates (the camp, the village). Off by default: with it off the slice plays exactly as before.
        public bool ecology = false;
        public EcoTuning eco = new EcoTuning();
        // Named notables per era (game definition §4, #26): about 2–4 in the camp, 4–8 in the village, up to 12 in the
        // town. The band counts adults (16+). Births pause while the adults are at the era's max; children under 16 don't
        // count against it, up to familyRoom of them over the max, so notable families go on across generations (user,
        // 2026-10-29: "notables give birth to people that will become notables"). Below the min the crowd fills in, one
        // notable a year (SimCore.YearlyNotables).
        public bool marriedBirths = false;      // a wedded couple has children even at the era's adult max (the game turns it on, GameClock; off keeps the seed-pinned sim as before)
        public int familyRoom = 2;              // living notables (children included) never exceed the era's max + this
        public int startNotables = 3;           // fits the camp's band
        public NotableBand campNotables = new NotableBand { min = 2, max = 4 };
        public NotableBand villageNotables = new NotableBand { min = 4, max = 8 };
        public NotableBand townNotables = new NotableBand { min = 8, max = 12 };
        public float storyChancePerMonth = 0.07f;
        // The slice relics (#74, relics-and-glass-voice.md §1): the Keeper Doll after this many credited Keeper entries in the
        // village (or, after dollFallbackYears there, the next one); the Sandal stays lost at least sandalLostYears; the Lens
        // without the Lamp after lensFallbackYears in the town.
        public int dollKeeperEntries = 10;
        public int dollFallbackYears = 15;
        public int sandalLostYears = 20;
        public int lensFallbackYears = 10;
        public double fullSpeedHours = 8;       // offline: the first hours away run at full speed (game definition v0.2)
        public double slowSpeed = 0.25;         // ... and the rest at this fraction (a weekend away ≈ 18 game years)
        // Era thresholds (game definition §8): all three must hold; years count from the start of the current era.
        // Over 100 seeds, watched: the village is ready at a median of year 15 (p90 34), the town ~43 years after it.
        public EraThreshold villageAt = new EraThreshold { population = 10, buildings = 6, years = 10 };
        public EraThreshold townAt = new EraThreshold { population = 22, buildings = 13, years = 20 };
        // The era moment and the box's peak (era-moment.md §6, §8; SimCore.EraMoment.cs, #86).
        public float festivalMoodLift = 0.10f;  // the era festival lifts the mood target this much for a year [est], no dice
        public int festivalYears = 1;
        public PeakRule peakAt = new PeakRule { townYears = 40, seats = 7, fullYears = 3 };

        // History records (SimCore.History.cs, #73): observe only, no dice.
        public bool recordHistory = true;
        public int historyKeyframeYears = 10;       // a full path keyframe this often, for scrubbing back [est]
        public int historyPruneYears = 30;          // a chronicle older than this loses its low entries (0 = never) [est]
        public float historyPruneBelow = 0.5f;
        public float historyPositionMinSalience = 0.5f; // entries below this get no stored x, z (worked out when asked)
        public float pinLegendHours = 24f;          // "pinned for a day": the legend rule

        // Keeper's dilemmas (P7, #220; SimCore.Dilemmas.cs). Off: no dilemma is ever raised and nothing else changes.
        public bool dilemmas = false;
        public bool smallChoices = true;            // #372: small choices (naming a newborn) between the big ones; off = only big ones, as before
        public bool dilemmaLab = false;             // the lab schedule: the first at dilemmaLabFirstYear, then about every dilemmaLabEveryYears
        public int dilemmaMinYears = 6;             // normal play: one dilemma per this many game years ...
        public int dilemmaMaxYears = 10;            // ... up to this many [est]
        public int dilemmaLabFirstYear = 2;
        public int dilemmaLabEveryYears = 3;
        // #369: the moment queue and its director (SimCore.MomentQueue.cs). Off: nothing is queued and the cards are as before.
        // The game turns it on (GameClock); the sim tests that want it say so.
        public bool moments = false;

        public const int MonthsPerYear = 12;
        public double StepHours => 1.0 / MonthsPerYear / yearsPerRealHour;

        /// <summary>Sim hours the civ lives through for a real absence: full speed, then the slow tail.</summary>
        public static double OfflineSimHours(double realHoursAway, double fullSpeedHours, double slowSpeed)
        {
            if (realHoursAway <= 0) return 0;
            return realHoursAway <= fullSpeedHours ? realHoursAway : fullSpeedHours + (realHoursAway - fullSpeedHours) * slowSpeed;
        }

        public double OfflineSimHours(double realHoursAway) => OfflineSimHours(realHoursAway, fullSpeedHours, slowSpeed);

        /// <summary>The other way round: the real hours away that give the civ this many sim hours. Infinite when the slow tail
        /// stands still and the hours lie past the full-speed part.</summary>
        public double RealHoursFor(double simHours)
        {
            if (simHours <= 0) return 0;
            if (simHours <= fullSpeedHours) return simHours;
            return slowSpeed > 0 ? fullSpeedHours + (simHours - fullSpeedHours) / slowSpeed : double.PositiveInfinity;
        }

        /// <summary>How many living notables an era wants.</summary>
        public NotableBand NotablesIn(Era era) => era switch
        {
            Era.Camp => campNotables,
            Era.Village => villageNotables,
            _ => townNotables,
        };
    }

    /// <summary>The adult-notable count an era wants: the crowd fills up to <see cref="min"/>, births pause at <see cref="max"/>
    /// (children get <see cref="SimConfig.familyRoom"/> on top).</summary>
    [Serializable]
    public class NotableBand
    {
        public int min;
        public int max;
    }

    /// <summary>What a box needs to be ready for its next era. Reaching it only makes the era ready; it waits for the player.</summary>
    [Serializable]
    public class EraThreshold
    {
        public int population;
        public int buildings;
        public int years;   // game years spent in the current era
    }

    /// <summary>When the town has reached its peak (era-moment.md §8, Choice 6): the box is full (no building found a lot,
    /// or the economy's cap was reached) for <see cref="fullYears"/>, the town era is <see cref="townYears"/> old, and
    /// <see cref="seats"/> different town seats have been held. Reaching it only makes the peak ready; it waits.</summary>
    [Serializable]
    public class PeakRule
    {
        public int townYears;
        public int seats;
        public int fullYears;
    }

    /// <summary>What an offline catch-up did: real hours away, sim hours the civ lived, game months stepped.</summary>
    public struct CatchUpResult
    {
        public double realHours, simHours;
        public int months;
        public bool Slowed => simHours < realHours;
    }

    /// <summary>xorshift32 with serializable state, so catch-up and live stepping produce identical worlds.</summary>
    [Serializable]
    public class SimRandom
    {
        public uint state;

        public SimRandom() { }
        public SimRandom(int seed) { state = (uint)seed * 2654435761u; if (state == 0) state = 0x9E3779B9u; }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            return state = x;
        }

        public float Value() => (NextUInt() >> 8) * (1f / 16777216f);
        public int Range(int minInclusive, int maxExclusive) => minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        public float Range(float min, float max) => min + (max - min) * Value();
        public bool Chance(float p) => Value() < p;
        public T Pick<T>(IReadOnlyList<T> list) => list[Range(0, list.Count)];
    }

    /// <summary>The three eras of a box (game definition §8). Saved as an int, so the order is fixed.</summary>
    public enum Era { Camp, Village, Town }

    /// <summary>What stops the town's next building (#181).</summary>
    public enum WantStop { None, Wood, People, Full, Nothing }

    /// <summary>The answer to "what does the town want next, and what's stopping it?" (SimCore.NextWant): read-only.</summary>
    public sealed class TownWantInfo
    {
        /// <summary>The next building (a <see cref="BuildingType"/>), or null when none is wanted.</summary>
        public string building;
        public WantStop stop;
        /// <summary>For <see cref="WantStop.People"/>: how many people it takes.</summary>
        public int needPop;
        public int pop, housing;
        public float wood, cost, food;
        /// <summary>The people fill the houses (a hut is next, or already on its way).</summary>
        public bool crowded;
        public bool foodLow;
    }

    public static class BuildingType
    {
        public const string Camp = "Camp", Hut = "Hut", Farm = "Farm", Lumbermill = "Lumbermill", Well = "Well",
            Windmill = "Windmill", Market = "Market", Tavern = "Tavern", Church = "Church";
        // The town's own buildings (#114): the economy builds them (SimCore.TryBuild); a shaping's answer can also be a Workshop.
        // A Shop is a market stall hardened into a shop, on the green's rim beside the Market.
        public const string Workshop = "Workshop", Guildhall = "Guildhall", Shop = "Shop", Bakery = "Bakery"; // Bakery: #112, the baker's oven

        /// <summary>The era a type first appears in; a box builds it from that era on. Types are roles, not looks: the
        /// view dresses a camp's Farm as gathering grounds and its Lumbermill as a woodpile.</summary>
        public static Era EraOf(string type) => type switch
        {
            Camp or Hut or Farm or Lumbermill => Era.Camp,
            Well or Windmill or Market or Tavern or Church => Era.Village,
            Workshop or Guildhall or Shop or Bakery => Era.Town,
            _ => Era.Camp,
        };
    }

    [Serializable]
    public class Building
    {
        public int id;
        public string type;
        /// <summary>Legacy (prototypes, saves before #32): the hex slot index. Still assigned as before so the economy
        /// and old views keep working; where the building stands is <see cref="x"/>, <see cref="z"/> and its lot.</summary>
        public int slot;
        public long foundedMonth;
        /// <summary>#188: the notable who built it (0 = the people together; old saves). Picked without dice (SimCore.BuildingCards.cs).</summary>
        public int builderId;
        // Placement (Sim/Settle, #32): set when the building gets its lot; lotId 0 = still waiting for a good lot.
        public float x, z, yaw, w, d;   // lot centre, facing (degrees; the front is local −z), size along / back from the front
        public int lotId;
        public int yardId;              // the family yard a home stands round (0 = none)
        public float doorX, doorZ;      // just outside the front, on the path network
    }

    [Serializable]
    public class Notable
    {
        public int id;
        public string name;
        public string family;
        public string trait;
        public float age;        // in years (advances at notableAgeFactor per game year)
        public float lifespan;
        public bool slowingNoted; // #788/#790: the chronicle has said this elder is slowing down (once, in their last window)
        public bool alive = true;
        public int parentId = -1;
        public long bornMonth;
        public long diedMonth = -1;
        // Story links; -1 = none.
        public int partnerId = -1;
        public int friendId = -1;
        public int rivalId = -1;
        public int mentorId = -1;
        public long jobChangedMonth = -1000000; // month of the last job fill or forced move (SimCore.Jobs.cs, #67); old saves: long ago
        public bool chosenByKeeper; // #371: a choice the Keeper answered (or let the people decide) set this person's fate (a seat, a home here); the card says so
        public bool namedByKeeper; // #372: the Keeper picked this person's name (a small choice); the person card shows it (C4)
        public string job = "";  // everyday job (JobType; SimCore.Jobs.cs): "" as a child, "elder" when retired
        public List<Bond> bonds = new List<Bond>(); // #1012: how warm this person is to each other notable they know (SimCore.Ties.cs); old saves: seeded from friendId/rivalId

        public string FullName => $"{name} {family}";
    }

    /// <summary>#1012 (spec B5): one person's tie to another, as warmth: up with meetings and work side by side, down with clashes,
    /// back toward nothing when nobody keeps it up. A friend is warm, a rival cold; the same on both sides.</summary>
    [Serializable]
    public class Bond
    {
        public int otherId;
        public float warmth;            // -1 (bitter) .. 1 (close); a friend from FriendAt, a rival from -FriendAt (SimCore.Ties.cs)
        public long keptMonth = -1;     // the last month they met or worked side by side
        public long missedFrom = -1;    // the other died: the month the missing began (a season of it), -1 = not missed
        public int tie;                 // 1 friends, -1 rivals, 0 neither (with the warmth's hysteresis: FriendAt to become, LetGoAt to stop)
    }

    /// <summary>#1012: a tie made, broken or missed, and why (life, a dice spark, a loss): the life watch counts them.</summary>
    [Serializable]
    public class TieEvent
    {
        public long month;
        public int a, b;
        public string kind;             // friends, drifted, rivals, reconciled, missed, eased
        public string why;              // life (meetings, work, a clash), dice (the story roll's spark), loss
    }

    [Serializable]
    public class ChronicleEntry
    {
        public int id;
        public long month;
        public string kind;
        public string text;
        public float salience;
        public int notableId = -1;
        public int otherNotableId = -1; // a second person in the story (wedding, rivalry...)
        public int buildingId = -1;     // the building it happened at, for fly-to
        public bool keeper;             // the people acted on a Keeper's nudge
        public int threadId = -1;       // its StoryThread (SimCore.Cards.cs): -1 = not looked at yet, 0 = none
        public string relicId = "";     // the relic this card made, found or lost (SimCore.Relics.cs, #74)
        public string quote = "";       // the people's words with it (the line bank, SimCore.Relics.cs)
        public int speakerId = -1;      // who says the quote (-1 = the crowd)
    }

    /// <summary>One of the Keeper's land shapings (rain, a grove, a channel; Gate 3).</summary>
    [Serializable]
    public class Nudge
    {
        public int id;
        public string kind;
        public int slot;            // legacy (prototypes): the slot it was placed near
        public float x, z;          // the shaped spot (#32)
        public long month;
        public bool credited;       // the people answered it
        public long answerMonth = -1;
        public int buildingId = -1;
        public int lotId;           // the answer's lot (Settle; 0 = none yet)
        public bool reported;       // the view has shown and logged the answer
        public int answerAfter = 8; // game months before the people act (varies, so answers don't feel mechanical)
        public long placedUnixS;    // real time placed, for "time to visible effect"
        // Shaping by placement (SimCore.Shaping.cs, #82)
        public int creditNotableId = -1; // the notable the answer is credited to (-1 = the sim picks one when it answers)
        public string variant = "";      // herd: "deer" on grass, "fish" in water
        public int eraAtPlace;           // the Era the tool was used in: its level (rain/storm, grove/orchard...)
        public float chargeSpent;        // charges it cost, given back on a take-back
        public float foodGiven;          // food it brought at once (rain), taken back with it
        public int[] shapeCells;         // land cells it changed and what they were, to put back (Settle)
        public byte[] shapeBefore;
    }

    /// <summary>One game year, compact: enough to replay the village growing in the time-lapse.</summary>
    [Serializable]
    public class YearSnapshot
    {
        public int year;
        public int population;
        public int buildings;
        public int notables;
        public float mood;
        public Era era;
    }

    [Serializable]
    public class SimState
    {
        public int seed;
        public double simHours;     // total simulated real-hours since the world began
        public long lastViewDay = -1; // #1008: the last view day the box showed (the view writes it), so a reopen never plays it again
        public long month;          // game months stepped
        public int population;
        public float food, wood, mood;
        public float grime, overgrowth;
        public List<Building> buildings = new();
        public List<Notable> notables = new();
        public List<ChronicleEntry> chronicle = new();
        public List<string> foundedTypes = new();
        public int nextId = 1;
        public int lastPopMilestone;
        public long lastLeanYear = -99;
        public SimRandom rng;
        /// <summary>Births, deaths and festivals: drawn every month whether used or not, so the economy's dice never
        /// depend on what else happened.</summary>
        public SimRandom econRng;
        /// <summary>Story events and nudge answers draw only from here, so they never shift the economy's dice.</summary>
        public SimRandom storyRng;
        public List<string> storyFlags = new();
        public bool bondsSeeded;                        // #1012: old saves' friendId/rivalId became bonds once
        public List<int> metThisMonth = new();          // #1012: pairs the view saw meet this month (a, b, a, b ...): applied at the month's step
        public List<TieEvent> tieEvents = new();        // #1012: the last ties made, broken or missed (capped)
        /// <summary>Keys of the bubbles the people have said, oldest first, kept with the box so a line isn't repeated in the next
        /// session (#120). View bookkeeping only: nothing in the sim reads it, no dice.</summary>
        public List<string> saidBubbles = new();
        public string settlementName = "";
        public List<YearSnapshot> years = new();
        public int pinnedNotableId = -1;
        public List<Nudge> nudges = new();
        public Era era;                 // the box's era; moves only through SimCore.AdvanceEra
        public bool eraReady;           // the next era's threshold was reached: it waits for the player to watch
        public long eraStartMonth;      // month the current era began
        public long eraReadyMonth = -1; // month eraReady was set (-1 = not ready)
        public List<RoleSeat> roles = new(); // the important roles and their holders (SimCore.Roles.cs, #27)
        public int termLineNextId = SimCore.TermLineIdBase; // term lines' own ids (SimCore.Office.cs, #28), so the shared ids never shift
        public List<StoryThread> threads = new(); // teaser threads and story links (SimCore.Cards.cs, #59)
        public int threadNextId = 1;    // threads' own ids, so the shared ids never shift
        public int teaserThreadId = -1; // the evening talk's latest teaser (-1 = none yet)
        public List<string> bookSeen = new(); // the book's pages the player has opened (SimCore.Book.cs, #80): no ribbon on these
        public List<int> bookKept = new();    // legends whose page has been read: it stays, so a page never leaves the book
        public List<Relic> relics = new();               // the slice relics, found and the Sandal still lost (SimCore.Relics.cs, #74)
        public bool dollDue;                  // the Keeper Doll's trigger fired while the player was away: made on the first live month
        public List<KeeperActionCount> keeperActions = new(); // what the Keeper did how often (the Keeper Doll's prop)
        public int slowLineNextId = SimCore.SlowLineIdBase; // #788: the glance lines' own ids, so the shared ids never shift
        public int relicLineNextId = SimCore.RelicLineIdBase; // relic cards' own ids, so the shared ids never shift
        public int glassStage = 1;      // how the people understand the glass, 1–3 (never below the era's own; SimCore.Cards.cs)
        /// <summary>Where everything stands: lots, family yards, paths, the Keeper's marks on the land (Sim/Settle, #32).</summary>
        public SettleState settle = new();
        /// <summary>The land's own layers when the ecology is on (Sim/Eco, #243); an old save has none and loads with it off.</summary>
        public EcoState eco = new();
        public List<Wish> wishes = new();   // notables' wishes for a gift (SimCore.Wishes.cs, #83)
        public int wishNextId = 1;
        public float shapingCharges = -1f; // the Keeper's shared shaping charges (SimCore.Shaping.cs, #82); -1 = not started (old saves)
        // The era moment and the box completing (SimCore.EraMoment.cs, #86).
        public long festivalUntilMonth = -1; // the era festival runs until this month (-1 = none yet)
        public int lordLineId = -1;          // the first lord: the line the title passes down (-1 = no lord yet)
        public List<LeaderTerm> leaders = new(); // who led, from when: the book's chapters
        public List<string> townSeatsHeld = new(); // town seats held at least once (the peak rule)
        public long fullSinceMonth = -1;     // the box has been full since this month (-1 = not full)
        public bool peakReady;               // the town reached its peak: the box waits to be completed
        public long peakReadyMonth = -1;
        public bool boxComplete;             // CompleteBox ran: the box is a museum on the shelf
        public long boxCompleteMonth = -1;
        public List<int> founderIds = new(); // the notables who crossed to the next box
        public int boxIndex;                 // which box of the shelf this is (0 = the first; SimShelf.cs, #87)
        public FirstRunState firstRun = new(); // the first run's progress; inactive unless FirstRun.Begin ran (#94)
        public NewStartState newStart = new(); // #656/#677: the carried stock, its set-down and the camp fire of a new living-land box (SimCore.NewStart.cs); an old save: off
        public HistoryState history = new(); // time-lapse and book records (SimCore.History.cs, #73)
        public CardLedger cards = new();     // which cards have been read, across kills (SimCore.CardLedger.cs, #75)
        public List<string> crowdNames = new(); // first names of the crowd, by crowd index (SimCore.Crowd.cs, #148); old saves fill it from the seed
        public int crowdNameNext;            // how far the box has read the shuffled crowd name table
        // Keeper's dilemmas (SimCore.Dilemmas.cs, #220). All default-safe: an old save loads with none.
        public List<Dilemma> dilemmas = new();
        public int dilemmaNextId = 1;
        public double dilemmaNextHours = -1; // #368: the next big one is due from this clock hour (-1 = not scheduled yet)
        public double dilemmaLastRaiseHours = -1e9; // #368: the clock hour the last choice was raised at (nothing yet: very long ago)
        public double clockHours;            // #368: real hours the box has run: live play adds what Advance gets, a catch-up adds the real hours away
        public int visitCount;               // #368: visits so far (an open after >= 15 minutes away; SimCore.BeginVisit)
        public List<DilemmaCallback> dilemmaCallbacks = new(); // scheduled callbacks (SimCore.DilemmaCallbacks.cs, #221)
        public List<string> customs = new(); // the box's customs, set by answers ("burial:stone"); read by the world and the book
        // #369: the ceremonies held for the Keeper and the director's pacing (SimCore.MomentQueue.cs). An old save loads with none.
        // (Not the last fields: SweeperTests appends to the JSON after trimming its closing braces.)
        public MomentPacing momentPacing = new();
        public List<HeldMoment> moments = new();
        public WelcomeMemo welcomeMemo = new(); // t3-welcome: the box at the last watched step, to tell what is new at the next open
        /// <summary>#589: how supper was settled last (SupperPick: 0 none, 1 one big pot, 2 a basket each) and the month (the view day) it was.</summary>
        public int supperPick; public long supperMonth;
        /// <summary>#717: the teller the Keeper picked (or "Let them decide" did) for tonight's story (-1 none), the month (the view day)
        /// it was picked and how they tell it (StoryManner: 0 slow, with all the voices; 1 short, for a laugh).</summary>
        public int storyTellerId = -1; public long storyTellerMonth = -1; public int storyTellerManner;
        public StoryMarks storyMarks = new(); // #722: what the story events left in the box (SimCore.StoryEvents.cs)
        /// <summary>#776 (B81): the founder's statue: whose it is (-1: none stands) and the month the people raised it. Old saves: none. The spot is not saved (Sim/Settle/StatueSpot.cs).</summary>
        public int statueFor = -1; public long statueMonth = -1;
        /// <summary>#789 (B82): the last evening: whose it was (-1: none yet), the month, the visit (MomentPacing.visits) and the view day and hour
        /// from which the elder stays in until the night takes them; the History lines' own ids. Old saves: never played.</summary>
        public int lastEveningFor = -1; public long lastEveningMonth = -1; public int lastEveningVisit = -1; public long lastEveningDay = -1; public float lastEveningHour;
        public int lastEveningNextId = SimCore.LastEveningLineIdBase;
        public List<ConsequenceProp> consequenceProps = new(); // #371: the things the Keeper's choices left in the box
        public bool featherPoleSet; public float featherPoleX, featherPoleZ; // fb4 #566: the one feather pole's spot (SimCore.FeatherPole.cs); an old save has none until asked
        public List<PoleFeather> poleFeathers = new(); // #692 (B31.a): the feathers tied on the pole after good events (SimCore.PoleFeathers.cs)
        public List<ApartGroup> apartGroups = new(); // strangers who live apart in the box (#231): not the settlement's people

        /// <summary>#603: months added before the calendar reads the season (SeasonCalendar). New boxes: 2 (they open in spring); a save without it: 0.</summary>
        public int seasonShift;

        public float Year => month / (float)SimConfig.MonthsPerYear;
        public int NextId() => nextId++;
    }
}
