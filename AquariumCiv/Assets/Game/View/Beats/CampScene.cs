// #692 people and things (docs/design/animation-specs.md "Batch 3", D rules and parts 1-5): a camp use is a short scene with a cast
// borrowed from their free time. Each member has a timeline of parts (walk to a spot, hold a pose, hold a prop); the scene also
// carries its effects (sparks, steam, droplets) at set times, and the small things it draws (an ember on a twig's tip, a berry).
// Pure: Mathf, Vector2/3, DollPose and the beat kit, so the timelines can be tested in EditMode and AnimBench could compile it.
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>#692: the uses a <see cref="CampScene"/> plays (one per spec row; see the B numbers).</summary>
    public enum CampUse
    {
        None,
        /// <summary>B29.a: a sitter at the fire warms the hands in winter.</summary>
        WarmHands,
        /// <summary>B29.b: a kid pokes a twig in the fire, a grown-up takes it.</summary>
        KidPoke,
        /// <summary>B29.c: a berry on a stick over the fire.</summary>
        BerryStick,
        /// <summary>B29.d: meat on a spit after a hunt (the set-up, the turning, the round of pieces).</summary>
        Spit,
        /// <summary>B30.a: the pot filled and lifted onto the fire.</summary>
        PotFill,
        /// <summary>B30.e: after supper the pot is scraped and lifted off; a kid stacks the bowls.</summary>
        PotOff,
        /// <summary>B30.b: the bowl-giver's dips at the pot between hand-overs.</summary>
        Ladle,
        /// <summary>B30.c: kids peek in the simmering pot.</summary>
        PotPeek,
        /// <summary>B30.d: a grown-up passing the pot sniffs and nods.</summary>
        PotSniff,
        /// <summary>B31.a: a new feather tied on the pole after a good event.</summary>
        FeatherTie,
        /// <summary>B31.b: kids dare each other to touch the pole.</summary>
        PoleDare,
        // #692 part 2: the Keeper's tree visits (View/Beats/CampScenes2.cs, View/CampLife.Tree.cs)
        /// <summary>B32.a: sit under it, back to the trunk, dozing.</summary>
        TreeSit,
        /// <summary>B32.b: a hand on the bark in passing (a kid slaps it).</summary>
        TreeTouch,
        /// <summary>B32.c: kids circle it, hands joined.</summary>
        TreeCircle,
        /// <summary>B32.d: the quiet visit after a death.</summary>
        TreeQuiet,
        /// <summary>B32.e: the newlyweds walk to the tree.</summary>
        TreeWed,
        /// <summary>B32.f: a parent brings the newborn.</summary>
        TreeNewborn,
        /// <summary>B32.g: the old one's afternoons there.</summary>
        TreeOld,
        /// <summary>B32.h: the eldest tells the kids who planted it.</summary>
        TreeTell,
        // #692 part 3: grass, saplings, rocks, fallen branches (View/Beats/CampScenes3.cs, View/CampLife.Land.cs)
        /// <summary>B33.a: kids roll in the grass.</summary>
        GrassRoll,
        /// <summary>B33.b: two lie back in the grass and look up.</summary>
        LieBack,
        /// <summary>B33.c: pick flowers and give the bunch away.</summary>
        PickFlowers,
        /// <summary>B33.d: a kid blows a grass whistle.</summary>
        GrassWhistle,
        /// <summary>B34.a: water a sapling (work).</summary>
        WaterSapling,
        /// <summary>B34.b: ring a sapling with stones (work, once per sapling).</summary>
        RingSapling,
        /// <summary>B34.c: a kid plants a twig beside it.</summary>
        PlantTwig,
        /// <summary>B35.a: sit on a rock; a kid climbs on, king of the rock.</summary>
        SitRock,
        /// <summary>B35.b: stack pebbles.</summary>
        StackPebbles,
        /// <summary>B36.a: kids sword fight with fallen sticks.</summary>
        StickFight,
        /// <summary>B36.b: a kid rides a stick horse.</summary>
        StickHorse,
        // #692 part 4: animals (View/Beats/CampScenes4.cs, View/CampLife.Animals.cs)
        /// <summary>B37: kids catch a frog and let it go (or miss and flop).</summary>
        FrogCatch,
        /// <summary>B38.a: watch the deer grazing from the wood's edge.</summary>
        DeerWatch,
        /// <summary>B38.b: kids creep up on the deer and the deer bolt.</summary>
        DeerCreep,
        /// <summary>B39.a: a kid holds a rabbit kit.</summary>
        KitHold,
        /// <summary>B15.d (B39.b's rate check): kids feed the ducks.</summary>
        FeedDucks,
        // #692 part 5: the rest of the camp (View/Beats/CampScenes5.cs, View/CampLife.Camp.cs)
        /// <summary>B40.a: a kid's head pops out of the tent door, looks round, ducks back, then runs out.</summary>
        TentPeek,
        /// <summary>B40.b: a toy or a string of beads tied on the tent's pole.</summary>
        TentToy,
        /// <summary>B40.c: sitting in the doorway at dusk, a kid against them.</summary>
        TentDoorSit,
        /// <summary>B41.a: two kids count the stash's baskets.</summary>
        CountStash,
        /// <summary>B41.b: a snack sneaked from the stash, and caught.</summary>
        SnackSneak,
        /// <summary>B42.a: tending the racks (work): each hanging thing checked, the smoke fanned, the hide tugged taut.</summary>
        TendRacks,
        /// <summary>B42.b: kids in a chase duck under the hide rack.</summary>
        DuckUnderHides,
        /// <summary>B42.c: two kids count the fish on the rack.</summary>
        CountFish,
        /// <summary>B42.d: a kid sneaks a fish off the rack and shares it.</summary>
        SneakFish,
        /// <summary>B43.b: kids lie at the thicket's edge and peek at the rabbits.</summary>
        ThicketPeek,
        /// <summary>B43.c: a kid eats berries (a purple mouth); a parent wipes it off.</summary>
        BerryWipe,
        /// <summary>B44.a: a kid climbs onto a wild tree's low branch.</summary>
        ClimbTree,
        /// <summary>B44.b: a nap in a wild tree's shade (B32.a's sit).</summary>
        TreeNap,
        /// <summary>B44.c: a chat, one leaning on a wild tree's trunk.</summary>
        TrunkLean,
        /// <summary>B45.a: skip stones on the pond.</summary>
        SkipStones,
        /// <summary>B45.b: a kid floats a leaf boat.</summary>
        LeafBoat,
        /// <summary>B45.c: grown-ups sit on the bank, feet in the water.</summary>
        FeetInWater,
        /// <summary>B46.a: kids look at their reflection in a puddle.</summary>
        PuddleLook,
        /// <summary>B46.b: kids race from puddle to puddle, stomping.</summary>
        PuddleRace,
        /// <summary>B47.a: cut reeds to weave (work).</summary>
        CutReeds,
        /// <summary>B47.b: a kid blows a reed whistle.</summary>
        ReedWhistle,
        /// <summary>B48.a: kids follow the stream bed.</summary>
        FollowStream,
        /// <summary>B48.b: two kids build a little dam in the stream bed.</summary>
        BuildDam,
        /// <summary>B49.a: grown-ups sit on the hill at dusk.</summary>
        HillDusk,
        /// <summary>B49.b: kids roll down the hill.</summary>
        HillRoll,
        /// <summary>B50.a: kids race (or hop) along a path.</summary>
        PathRace,
        /// <summary>B50.b: two walkers meet on a path and chat.</summary>
        PathChat,
        /// <summary>B51: a small gift left at the remembering stone.</summary>
        StoneGift,
        /// <summary>B52.a: the tents' lanterns lit one after another at dusk (work).</summary>
        LightLanterns,
        /// <summary>B52.b: kids chase the moths round a lit lantern.</summary>
        ChaseMoths,
        /// <summary>B53.a: a weed pulled out of the camp (work).</summary>
        PullWeed,
        /// <summary>B53.c: a kid makes a crown of weeds and flowers for another.</summary>
        Crown,
        /// <summary>B53.d: the rope swing hung on a wild tree (once).</summary>
        HangSwing,
        /// <summary>B53.d: kids on the rope swing.</summary>
        Swing,
        // #693: the choice props, a work use and a life use each (View/Beats/CampScenes6.cs, View/CampLife.Props.cs). Keep these last.
        /// <summary>B54.a, cut 2026-12-11 (#967, the basket stack left the game): never started; kept for the numbers.</summary>
        CutBasketTake,
        /// <summary>B54.c: a log stacked under the woodpile's roof (or one fetched for the fire on a wet day).</summary>
        WoodStack,
        /// <summary>B54.d: people squeeze under the woodpile's roof when it rains (kids sit on the logs on a dry day).</summary>
        WoodShelter,
        /// <summary>B54.e: a new name is cut in the name stone.</summary>
        NameCut,
        /// <summary>B54.f: kids trace the names and polish the stone with their sleeves.</summary>
        NameTrace,
        /// <summary>B54.g: a kid jumps and flicks a charm so it spins.</summary>
        CharmFlick,
        /// <summary>B54.h: the together supper ladled at the big stew pot.</summary>
        BigPot,
        /// <summary>B54.i: kids drum on the big pot with sticks.</summary>
        PotDrum,
        /// <summary>B54.j: wood split on the axe stump.</summary>
        StumpSplit,
        /// <summary>B54.k: kids sit on the stump beside the axe.</summary>
        StumpSit,
        /// <summary>B54.l: the headman takes up the staff for the walk round and puts it back.</summary>
        StaffWalk,
        /// <summary>B54.m: kids play headman with the staff.</summary>
        StaffPlay,
        /// <summary>B54.n: flour sacks carried from the mill to a door.</summary>
        FlourCarry,
        /// <summary>B54.o: the flour fight.</summary>
        FlourFight,
        /// <summary>B54.p: a roofer straightens the carved bird after a storm.</summary>
        BirdStraighten,
        /// <summary>B54.q: kids fly round under the carved bird.</summary>
        BirdFly,
        /// <summary>B54.r: the shared meal at the long table.</summary>
        TableMeal,
        /// <summary>B54.s: kids crawl under the long table; an old one naps on the bench.</summary>
        TableUnder,
        /// <summary>B54.t: the offering basket filled with the best food.</summary>
        OfferingFill,
        /// <summary>B54.u: kids wait by the offering, watching the glass.</summary>
        OfferingWait,
        /// <summary>B54.x: the fish from the crate carried to the rack.</summary>
        CrateFish,
        /// <summary>B54.y: kids on the crate wave across the pond.</summary>
        CrateWave,
        /// <summary>B54.z (#693 notes): the name re-carved on the carved name post.</summary>
        PostCarve,
        /// <summary>B54.zz (#693 notes): a kid's height scratched on the name post.</summary>
        PostMeasure,
        // 2026-11-16 "Bring a pen back": the pond family's goat pen (View/CampLife.Goat.cs)
        /// <summary>B54.v: the gnawed rail mended.</summary>
        PenMend,
        /// <summary>B54.w: kids sit on the rails; one crawls through the gnawed gap and waves.</summary>
        PenRails,
        /// <summary>B58.d at the pen: a kid pets the goat over the rail; it butts gently.</summary>
        PenPet,
        // #1034 (B95): the nanny and her kid tended (View/Beats/GoatScenes.cs)
        /// <summary>B95.b: a grown-up of the family milks the nanny at dawn.</summary>
        GoatMilk,
        /// <summary>B95.c: greens dropped over the rail; the goat kid rears up on it.</summary>
        GoatFeed,
        /// <summary>B95.d: a kid leads the nanny out to a stake to graze (the goat kid follows).</summary>
        GoatLeadOut,
        /// <summary>B95.d: and back into the pen in the late afternoon.</summary>
        GoatLeadIn,
        /// <summary>B95.e: two kids chase the goat kid a few steps while the goats graze out.</summary>
        GoatKidChase,
        // #694 dogs and wolves in the people's day (View/Beats/DogScenes.cs, View/CampLife.Dogs.cs)
        /// <summary>B24.b: the pup chews a hide by its keeper.</summary>
        PupChew,
        /// <summary>B24.b: the pup play-bows to the kids; a kid bows back.</summary>
        PupPlay,
        /// <summary>B24.b: the pup sleeps curled by the embers.</summary>
        PupSleep,
        /// <summary>B24.b: the pup steals a fish from the stash and runs; a grown-up chases and gives up.</summary>
        PupSteal,
        /// <summary>B24.b: the pup is shooed off the meat (it growls, head low).</summary>
        PupShoo,
        /// <summary>B24.b: the pup runs along in the kids' race.</summary>
        PupRunAlong,
        /// <summary>B25.a + B56.a: the hunter whistles the dog to heel, it flushes the rabbits, the pat after the catch.</summary>
        DogHunt,
        /// <summary>B25.b + B56.b: the dog barks at a wolf by night and it turns back; a grown-up scratches its head.</summary>
        DogGuard,
        /// <summary>B56.c: a kid throws a stick, the dog fetches it.</summary>
        DogFetch,
        /// <summary>B56.d: a small kid rides a big dog.</summary>
        DogRide,
        /// <summary>B56.e: the dog asleep at the fire ring's edge; a kid lies with the head on it.</summary>
        DogFire,
        /// <summary>B25: the grown dog lies in the sun by its keeper's tent.</summary>
        DogSun,
        /// <summary>B55.a: the grown-ups drive a wolf off with shouts and a torch.</summary>
        WolfDriveOff,
        /// <summary>B55.b: grown-ups hold the kids close while a wolf is in view.</summary>
        KidsClose,
        // #695 part 1: the village and the town (View/Beats/VillageScenes.cs, View/CampLife.Village.cs). Keep these last.
        /// <summary>B57.a: kids play tag along the furrows; the farmer waves them out.</summary>
        FieldTag,
        /// <summary>B57.b: a scarecrow made together after sowing.</summary>
        Scarecrow,
        /// <summary>B57.c: the harvest dance round the last sheaf.</summary>
        HarvestDance,
        /// <summary>B57.d: a home mended and dressed (work).</summary>
        HomeMend,
        /// <summary>B57.e: gossip at the well.</summary>
        WellGossip,
        /// <summary>B57.f: a kid drops a pebble down the well and listens.</summary>
        WellPebble,
        /// <summary>B57.g: kids watch the windmill's sails.</summary>
        SailWatch,
        /// <summary>B57.h: kids race the sails' shadow round the mill.</summary>
        SailShadow,
        /// <summary>B57.i: a break on the lumber mill's log pile.</summary>
        LogPileSit,
        /// <summary>B57.j: a kid balances along a lying log.</summary>
        LogBalance,
        /// <summary>B58.c: kids wait at the bakery door for a crust.</summary>
        CrustWait,
        /// <summary>B58.f: kids play hopscotch in a street.</summary>
        Hopscotch,
        /// <summary>B58.g: two who meet in a street stop to talk.</summary>
        StreetChat,
        /// <summary>B58.j: a leaning fence post set straight and tapped in (work).</summary>
        FenceFix,
        /// <summary>B58.k: kids climb and sit on a field's fence, a grown-up leans on it.</summary>
        FenceLean,
        /// <summary>B59.k: barn chores: hay pitched from the heap into the barn, a bucket set down for the animals (work).</summary>
        BarnChores,
        /// <summary>B59.l: kids jump in the hay heap by the barn.</summary>
        HayJump,
        // S-ritual (View/Beats/RitualScenes.cs, View/CampLife.Rituals.cs)
        /// <summary>B75.b: a kid finds the offering basket empty in spring and runs to the fire with it held up.</summary>
        OfferingEmpty,
        /// <summary>B77.a: a fisher sorts the catch sitting on the upside-down boat (work).</summary>
        BoatSort,
        /// <summary>B77.b: the kids' house round the boat: a knock, a head pops up, they sit on it (life).</summary>
        BoatHouse,
        /// <summary>#687 (the thirst signs): in a dry spell a grown-up stops, looks up at the glass for rain and shakes their head (life).</summary>
        SkyLook,
        // #722 the story events (View/Beats/StoryScenes.cs, View/CampLife.Stories.cs). Appended: keep these last.
        /// <summary>B78.a: the Keeper's tree's first fruit: a kid picks it and runs it to the fire, everyone has a bite.</summary>
        FirstFruit,
        /// <summary>B78.b: a newly-wed couple cut their two marks into the Keeper's tree.</summary>
        TwoMarks,
        /// <summary>B78.c: the second name stone rolled in, stood up beside the first, the first name cut.</summary>
        SecondStone,
        /// <summary>#722 (1.1 "Read later"): in summer a kid picks a fruit from the Keeper's tree and eats it (life).</summary>
        FruitPick,
        /// <summary>B80.a (#722 5.1): the Keeper's child comes of age: at the fire an elder hands them their work's tool.</summary>
        KeeperChildGrown,
        // #722 batch 3 (View/Beats/StoryScenes.Batch3.cs, View/CampLife.Stories3.cs). Appended: keep these last.
        /// <summary>B80.b (1.4): the old chief (or their family) carries the antlers from the old post to the new chief's door.</summary>
        AntlersPass,
        /// <summary>B80.c (2.1): the tinkerer bends a spout onto a bucket at the fire and tries it at the pond: it pours to the left.</summary>
        TinkererBucket,
        /// <summary>B80.e (2.3): the gardener kneels at the name stone and presses a ring of flowers into the ground round it.</summary>
        GardenerFlowers,
        /// <summary>B80.e (2.3 "Stays", life): in the morning someone pours a little water on the flowers at the stone.</summary>
        FlowerWater,
        /// <summary>B80.f (2.4): the joker carves a grin into a log's end on the woodpile; two kids peek and laugh.</summary>
        JokerFace,
        /// <summary>B80.f (2.4 "Read later", life): a kid pats the face log as they pass.</summary>
        FacePat,
        /// <summary>B80.g (3.2): in the dry spell one carries a bucket from the pond to the Keeper's tree; the others look up for rain.</summary>
        DrySpell,
        /// <summary>B80.g (3.2 "Stays", life): in a later dry spell, at evening, the same one (or their child) waters the Keeper's tree.</summary>
        TreeWater,
        /// <summary>B80.h (3.3): the first snow: a kid catches a flake on the tongue, the others copy, they roll a snow figure by the fire.</summary>
        FirstSnow,
        // #776 the founder's statue (View/Beats/StatueScenes.cs, View/CampLife.Statue.cs). Appended: keep these last.
        /// <summary>B81.a: the people raise the founder's statue on the green (the one held Story scene): a block rolled in, carved in three rounds, the first flowers.</summary>
        StatueRaise,
        /// <summary>B81.b: a kid climbs the statue's two-step base (a grown-up near), looks up, waves, hops down.</summary>
        StatueClimb,
        /// <summary>B81.c: on the anniversary of the death a family member lays flowers at its foot, others stand by.</summary>
        StatueFlowers,
        /// <summary>B81.d: an old one sits at its foot, back against the plinth, and looks up at it.</summary>
        StatueSit,
        /// <summary>B81.e: a grown-up crossing the green nods to it (and touches the plinth if they knew the founder).</summary>
        StatueNod,
        /// <summary>B81.f (work): the weekly sweep of the green brushes round its feet.</summary>
        StatueSweep,
        // #789 the last evening (View/Beats/LastEveningScenes.cs, View/CampLife.LastEvening.cs). Appended: keep these last.
        /// <summary>B82.a: on the dusk before an elder's death, their people sit close round them at the fire, look up at the stars and walk them home.</summary>
        LastEvening,
        // #862 the market plaza (View/Beats/MarketScenes.cs, View/CampLife.Market.cs). Appended: keep these last.
        /// <summary>B84.a: a stallholder carries the crate out and sets out the goods (morning).</summary>
        StallSetOut,
        /// <summary>B84.a: the same backwards at 16 h: the goods into the crate, the crate to the hall.</summary>
        StallPackUp,
        /// <summary>B84.b: a shopper looks over the goods at a stall or two.</summary>
        StallBrowse,
        /// <summary>B84.c: a buy (point, hand over, pay, into the basket, a nod each; 1 in 4 haggled first).</summary>
        StallBuy,
        /// <summary>B84.d: the shopping carried home (1 trip in 3 shown to someone met on the way).</summary>
        ShopCarry,
        /// <summary>B84.e: kids hang about the fruit stall; one reaches and is shooed off, or given one to share.</summary>
        StallKids,
        /// <summary>B84.e: the kids' tag round the stalls (B2.a kept on the plaza).</summary>
        StallTag,
        /// <summary>B84.e: two kids crawl under a stall's counter and giggle (B54.s's under-the-table).</summary>
        StallUnder,
        // #861 the church (View/Beats/ChurchScenes.cs). Appended: keep these last.
        /// <summary>B83.a: the church dressed for a big day (the garland over the door, the bunting to two poles), and taken down next morning.</summary>
        ChurchDress, ChurchUndress,
        /// <summary>B83.b: the service seen from outside: in, the kid who slips out, the stream out and the chat.</summary>
        ChurchService,
        /// <summary>B83.c: the long table carried out in two halves, the benches, the bowls; the ones who wait outside.</summary>
        ChurchTableOut, ChurchWait,
        /// <summary>B83.d: the wedding at the church: two rows, in, out, petals, the dance.</summary>
        ChurchWedding,
        // #431 the duck pen and the fish pond (View/Beats/PenScenes.cs, View/CampLife.Pens.cs). Appended: keep these last.
        /// <summary>B18.a: 2-3 villagers drive the pen's stakes and weave branches between them; the gate.</summary>
        PenBuild,
        /// <summary>B18.b: the fish pond dug with the stick, its cut closed with stones, the fish carried over in a basket.</summary>
        PondDig,
        // #432 the weir (View/Beats/WeirScenes.cs, View/CampLife.Weir.cs). Appended after #431's: keep these last.
        /// <summary>B19 build: two villagers wade in and drive the weir's stakes across the canal's mouth (Rings), weave the wattle, set the trap.</summary>
        WeirBuild,
        /// <summary>B19: the morning lift: two villagers wade knee-deep and lift the basket trap together; fish flapping inside, or empty.</summary>
        WeirLift,
        // #442 / #443 (P9 batch 2) the wolves at the rack, the bone spot and the ravens' kill (View/Beats/WolfScenes.cs, View/CampLife.Wolves.cs). Appended after batch 3's (#862, #861, #431, #432): keep these last.
        /// <summary>#442's four uses (B22: the meat thief, the thorn ring at the rack, the bone pile, the grey wolf at the scraps) were cut
        /// 2026-12-03 (owner): nothing plays them; the names stay so every later use keeps its number (Roll's dice, never inserted).</summary>
        CutMeatThief,
        CutThornRing,
        CutBonePile,
        CutGreyWolf,
        /// <summary>B23.b, take it: the hunters shout the wolves off their kill and carry the meat home on the pole.</summary>
        KillTake,
        /// <summary>B23.b, leave it: the hunters stand at the wood's edge a moment and walk home; the wolves eat.</summary>
        KillLeave,
        // #446 the wolves at the duck pen (View/Beats/PenWolfScenes.cs, View/CampLife.PenWolves.cs). Appended after #442 / #443's: keep these last.
        /// <summary>B26 night: two wolves trot once round the duck pen (no people; the ducks huddle).</summary>
        PenNight,
        /// <summary>B26 morning: villagers find the paw prints round the pen, crouch to look and point along them.</summary>
        PenTracks,
        /// <summary>B26, a thorn fence: villagers lay and weave thorny branches round the pen and drive a torch stake by the gate.</summary>
        PenThorns,
        /// <summary>B26, the dogs keep watch (seen once): the dog asleep at the gate wakes, trots out and barks; the wolves turn back.</summary>
        PenGuard,
        // #430 small scenes for berries and rabbits (View/Beats/BerryRabbitScenes.cs, View/CampLife.Berries.cs). Appended: keep these last.
        /// <summary>B17.b: a songbird on the bush being picked is shooed, circles once and lands back; the gatherer slumps.</summary>
        SongbirdShoo,
        /// <summary>B17.c: the berries tipped and spread on the drying mat by a tent (late summer), or sacked to the stash (autumn).</summary>
        DryingMat,
        /// <summary>B17.d: a snare set at dusk at a rabbit run at the meadow's edge.</summary>
        SnareSet,
        /// <summary>B17.d: the snare checked the next morning (mostly empty: a shrug, the loop reset; sometimes a rabbit, home as B6).</summary>
        SnareCheck,
        // #428 the ducks (View/Beats/DuckBeats.cs, View/CampLife.Ducks.cs). Appended: keep these last.
        /// <summary>B15.a: a gatherer wades to the nest, lifts an egg, the mother duck charges, the run out with the egg held high.</summary>
        EggRun,
        /// <summary>B15.b: after the moult the fletcher picks up feathers on the bank and holds each up to the light.</summary>
        FeatherPick,
        /// <summary>B15.c: the mother with her ducklings in a line, a kid waddling behind them.</summary>
        DucklingLine,
        // polish-p9 Pass 2. Appended: keep these last.
        /// <summary>B21.b (#441): eyes at the firelight: the nearest grown-up still up walks to the fire and throws a stick on it (WolfNightView lays the throw).</summary>
        StickThrow,
        // #861 the church square's benches (owner 2026-12-02; View/Beats/ChurchScenes.cs, View/CampLife.Church.Bench.cs). Appended: keep these last.
        /// <summary>Old ones sit on a church square bench after the rest-day service, dozing, a word now and then.</summary>
        ChurchBenchSit,
        /// <summary>A pair chats on a church square bench in the evening, a laugh halfway.</summary>
        ChurchBenchChat,
        /// <summary>A kid climbs onto a church square bench, walks it arms out, waves from the end and jumps off.</summary>
        ChurchBenchKid,
        // B86 the house pieces (View/Beats/HousePieceScenes.cs; the director is the Editor phase's). Appended: keep these last.
        /// <summary>B86.a.1-a.2: drinkers fill a tavern bench (sips, the clink; a kid on the end).</summary>
        TavernBench,
        /// <summary>B86.a.3-a.4: the server sets the mugs out on the bench, and clears them at closing.</summary>
        TavernMugs,
        /// <summary>B86.a.5: the trestle carried out on a summer evening (and in again).</summary>
        TavernTrestle,
        /// <summary>B86.b.1-b.4: the mead hall porch: the sweep, the post lean, the rain shelter, the kids on the step.</summary>
        PorchSweep, PorchLean, PorchShelter, PorchKids,
        /// <summary>B86.c.1-c.2 + d.3: brew day (the fresh bush, people turn in, the barrel tapped).</summary>
        BrewDay,
        /// <summary>B86.c.3: kids jump to touch the ale bush.</summary>
        BushJump,
        /// <summary>B86.d.1, d.2, d.4, d.5: a barrel rolled in and stood up, one rolled to the door, perching on one, kids hiding behind them.</summary>
        BarrelIn, BarrelOut, BarrelPerch, BarrelHide,
        /// <summary>B86.e.1-e.2: the home woodpile: an armful fetched, logs stacked. WoodSit (e.3, a grown-up sitting on it) and WoodClimb (e.4,
        /// kids climbing it) were dropped by the owner 2026-12-08 (the hut's eave is too low over the pile): nothing starts them, kept for the
        /// numbers (appended, never inserted).</summary>
        WoodFetch, WoodStackHome, WoodSit, WoodClimb,
        /// <summary>B86.f.1-f.4: the hurdle: mended, a new panel, a chat over it, kids climbing over.</summary>
        HurdleMend, HurdlePanel, HurdleChat, HurdleClimb,
        /// <summary>B86.g.0-g.4: the inn's gallery: leaning on the rail (and the wave down), the blankets aired, kids waving down.</summary>
        GalleryLean, GalleryAir, GalleryKids,
        // B87 the market's parts (View/Beats/MarketPartScenes.cs, View/CampLife.MarketParts.cs). Appended: keep these last.
        /// <summary>B87.a: a shutter stall's board pushed up and propped at setting-out (AS1/CS2: the canvas tugged straight instead).</summary>
        MarketShutterUp,
        /// <summary>B87.a: the props taken out and the board let down at packing-up.</summary>
        MarketShutterDown,
        /// <summary>B87.a: CT2's keeper props the three booths' shutters, left to right.</summary>
        MarketBooths,
        /// <summary>B87.c: the first stallholder rings the hall's bell at 8 h (AT2: claps twice).</summary>
        MarketBell,
        /// <summary>B87.b: CV1's fish rack: the morning catch hung, one sold, a kid pokes one, the rest taken in.</summary>
        FishRackHang, FishRackSell, FishRackPoke, FishRackIn,
        // B90 the shop counter (View/Beats/ShopCounterScenes.cs, View/CampLife.ShopCounter.cs). Appended: keep these last.
        /// <summary>B90.a: the counter let down at 8 (the bakery's hatch at 7) and the goods set out; shut up at 16 (14).</summary>
        ShopOpen, ShopShut,
        /// <summary>B90.b: a customer served over the counter (a coin across, the parcel back; a second waits; the bakery's first bread).</summary>
        ShopServe,
        /// <summary>B90.c: a neighbour leans on the counter's end to chat with the keeper.</summary>
        ShopLean,
        /// <summary>B90.d: kids hang on the counter and are shooed off.</summary>
        ShopKids,
        // #930 the mills' uses (B89; View/Beats/MillScenes.cs, View/CampLife.Mill.cs). Appended: keep these last.
        /// <summary>B89.a: the miller turns the mill into the wind (the post mill's tail pole, kids pushing beside; the smock's cap by the winch).</summary>
        MillTurn,
        /// <summary>B89.b: the miller sets the sail cloths at dawn and furls them at dusk.</summary>
        MillCloths,
        /// <summary>B89.c: kids sit on the post mill's bottom rung and watch the sails (one now and then climbs to the 3rd).</summary>
        MillLadder,
        // #897 house upgrades (View/Beats/HouseUpgradeScenes.cs, B85). Appended: keep these last.
        /// <summary>B85.2 R.a: the roofing beat (a second look in the village or town).</summary>
        HouseRoofing,
        /// <summary>B85.2 R.b: tent to hut (catch-up camp → village).</summary>
        HouseTentToHut,
        /// <summary>B85.2 R.c: the painted band (a camp tent's second look).</summary>
        HouseCampBand,
        /// <summary>B85.2 R.d: up a storey (catch-up village → town).</summary>
        HouseUpAStorey,
        /// <summary>B85.3 S.a: the first new roof of the era (held: the neighbours pass the bundles hand to hand).</summary>
        HouseFirstRoof,
        // #926 the town church's bell rope (B88.c; View/Beats/ChurchBellScenes.cs). Appended: keep these last.
        /// <summary>B88.c: at dawn the shrine-keeper rings the town church's bell by its rope (the village churches keep the hand bell).</summary>
        ChurchBellRope,
        // #878 the smokehouse and the tannery (B91, option B of each; View/Beats/SmokehouseScenes.cs, TanneryScenes.cs). Appended: keep these last.
        /// <summary>B91.a: the catch in, split and salted, hung at the hatch; the smoke fed; a fish checked; taken down; meat; berries to the loft and sacked.</summary>
        SmokeCatch, SmokeSplit, SmokeHang, SmokeFeed, SmokeCheck, SmokeTakeDown, SmokeMeat, SmokeBerries, SmokeSack,
        /// <summary>B91.b: a kid sneaks a fish; kids watch the plume; the smell; the warm wall; a smoked fish shared; the pup at the table (and d.9 at the beam).</summary>
        SmokeSneak, SmokePlume, SmokeSniff, SmokeWarmWall, SmokeShare, SmokePup,
        /// <summary>B91.c: a hide into the lime; the lime stirred; lifted onto the beam and scraped; bark into the vat; carried up to the loft; the leather down.</summary>
        TanHideIn, TanStir, TanBeam, TanBark, TanStretch, TanTakeDown,
        /// <summary>B91.d: noses pinched; the dare at the vat; the tanner washes; a break on the bark heap; the leather shown; the bench by the door.</summary>
        TanNoses, TanDare, TanWash, TanBreak, TanShow, TanBench,
        /// <summary>B91.e: the day the racks go (the fish rack to the smokehouse, the hide rack to the tannery, the mat to the lean-to).</summary>
        RacksGo,
        // #986 the village supper at the long table, the pot on its cooking stand (B93; View/Beats/SupperTableScenes.cs, View/CampLife.SupperTable.cs). Appended: keep these last.
        /// <summary>B93.a.3: the cook lights the embers under the pot on its stand (the tinder pushed in, two blows).</summary>
        SupperLight,
        /// <summary>B93.b: kids lay the bowls along the long table, side-stepping seat to seat.</summary>
        SupperBowls,
        /// <summary>B93.c.1: the cook bangs the ladle on the pot: supper.</summary>
        SupperCall,
        /// <summary>B93.d: two old ones chat at the table's foot; a rest on the bench; kids under the table (B54.s at the long table).</summary>
        SupperOldChat, SupperRest, SupperUnder,
        /// <summary>B93.e: the snow brushed off the table; warm hands at the embers; the pot drum at the stand (B54.i); the ash raked out.</summary>
        SupperSnow, SupperWarm, SupperDrum, SupperRake,
        /// <summary>#986 (owner 2026-12-13): the long table put away after the pot supper or the feast (B83.c's carry-out backwards).</summary>
        SupperTableAway,
    }

    /// <summary>#694: what a dog or a visiting wolf does in a <see cref="QuadPart"/> (P0's moves; CampLife.Dogs poses them).</summary>
    /// <remarks><see cref="LieThump"/> (#800, B82.a beat 2): lying as <see cref="Lie"/>, the tail thumping on the ground (1.5 Hz); the dog never gets up for it.</remarks>
    public enum QuadAct { Stand, Sit, Lie, Sleep, PlayBow, Sniff, Bark, Alert, Chew, Growl, Wag, HeadDown, LieThump }

    /// <summary>#694: what a dog carries in its mouth for a part.</summary>
    public enum QuadHeld { None, Stick, Fish, Hide,
        /// <summary>#442 / #443 (appended): the thief's strip of meat, the grey wolf's bone (both unused since #442 was cut, 2026-12-03),
        /// the hunters' leftovers bundle.</summary>
        Strip, Bone, Bundle }

    /// <summary>#694: one stretch of a scene's dog (<see cref="actor"/> 0) or visiting wolf (1): it goes to <see cref="pos"/> at
    /// <see cref="speed"/> (the gait from the speed), then does <see cref="act"/> facing <see cref="face"/>.</summary>
    public sealed class QuadPart
    {
        public int actor;
        public float from, to;
        public Vector2 pos, face;
        public QuadAct act;
        public float speed = 0.3f;
        public QuadHeld held;
        /// <summary>Off the ground (a pup carried in the arms; a kid's weight is not one).</summary>
        public float lift;
        public float Len => to - from;
    }

    /// <summary>A pose laid over the doll's pose for one part: <paramref name="into"/> seconds into the part, <paramref name="len"/> its length.</summary>
    public delegate void CampPoseFn(ref DollPose p, float into, float len);

    /// <summary>One stretch of one member's timeline (scene seconds).</summary>
    public sealed class CampPart
    {
        public float from, to;
        /// <summary>Where they stand (box x, z) and what they face. With <see cref="keepSpot"/> the plan's own spot and facing stay.</summary>
        public Vector2 pos, face;
        public bool keepSpot;
        /// <summary>The move drawn while they stand still (walking: the walk, or a run with <see cref="run"/>).</summary>
        public DollStyle style = DollStyle.Stand;
        public PropKind prop;
        public PropSlot slot = PropSlot.Hand;
        /// <summary>Their pace toward <see cref="pos"/> (box units a second).</summary>
        public float speed = 0.3f;
        public bool run;
        /// <summary>The pose over the move (null: the move as it is).</summary>
        public CampPoseFn pose;
        /// <summary>Lay the pose even while walking (a heavy carry, a slow bent walk).</summary>
        public bool poseWalking;
        /// <summary>#694 (B56.d): they are carried along (a kid on a dog's back): moving keeps <see cref="style"/>, no walking legs.</summary>
        public bool carried;
        /// <summary>B86: a beat's own little move (a knee shuffle back, the back-step onto a seat, a hop): no walking legs and no turn to the
        /// way it moves: the doll keeps facing <see cref="face"/> (as #705's side step along the cord).</summary>
        public bool step;
        /// <summary>#917 (the weir's stakes, knee-deep): a side step with the feet out of sight: to <see cref="pos"/> at exactly
        /// <see cref="speed"/>, never walking legs, still facing <see cref="face"/>, the pose laid throughout.</summary>
        public bool glide;
        /// <summary>B30.b (the user's review): this part is a dip at the pot; seconds into the dip at the part's start (−1: not a dip).
        /// CampLife puts the pot's ladle in the right hand while the dip says so.</summary>
        public float dipFrom = -1f;
        /// <summary>B90 fix (owner 2026-12-07): inside a building, the doll is drawn no taller than this (box units from its feet to its hat's
        /// crown: a lintel less its headroom; PegDoll.SizeToFit), easing to that size while seen. 0: drawn at its own size.</summary>
        public float fit;
        /// <summary>B90: <see cref="fit"/> is a keeper's inside a shop's opening (signed off at 0.52-0.70): no <see cref="PegDoll.MinFitSize"/> floor.</summary>
        public bool fitDeep;
        /// <summary>#935: the roofs and doors of the scene's place (<see cref="CampScene.roofs"/>, shared): a doll under one is fitted to it
        /// where it stands (<see cref="Headroom.FitAt"/>), easing as it steps under and out.</summary>
        public List<CampRoof> roofs;
        public float Len => to - from;
    }

    /// <summary>
    /// #935 (owner 2026-12-08, the mix: "a bit bigger places, a bit smaller people"): a door or a roof people step under, as a strip in front of
    /// a wall: its middle on the wall's face (ground), the way out of it, <see cref="half"/> along the wall either side, from <see cref="inside"/>
    /// behind the face (a doorway, hidden there) to <see cref="depth"/> out. The room over the feet runs from <see cref="roomWall"/> at the face
    /// to <see cref="roomEdge"/> at <see cref="depth"/>, and <see cref="lead"/> farther out at <see cref="roomEdge"/> (the size has eased down by
    /// the time they are under it). <see cref="floor"/>: a raised floor (the inn's gallery): only a doll lifted at least half of it is under
    /// this roof, and the room is over that floor; 0: the ground (only a doll lifted under <see cref="Headroom.GroundLift"/>: a hop or tiptoe).
    /// </summary>
    public struct CampRoof
    {
        public Vector2 mid, outward;
        public float half, inside, depth, lead, roomWall, roomEdge, floor;
        public Vector2 Right => new Vector2(-outward.y, outward.x);
        /// <summary>A doorway: its middle on the face, the way out, its half width; the room over the step (the door's top or the eave over it).</summary>
        public static CampRoof Door(Vector2 mid, Vector2 outward, float half, float room, float floor = 0f) =>
            new CampRoof { mid = mid, outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector2.down, half = half, inside = Headroom.DoorInside, depth = Headroom.DoorStep, lead = Headroom.Lead, roomWall = room, roomEdge = room, floor = floor };
        /// <summary>The room over the feet of a doll at <paramref name="p"/> lifted <paramref name="lift"/> (0: not under this roof).</summary>
        public float RoomAt(Vector2 p, float lift)
        {
            if (roomWall <= 0f && roomEdge <= 0f) return 0f;
            if (floor > 0f ? lift < floor * 0.5f : lift >= Headroom.GroundLift) return 0f;
            var d = p - mid;
            float x = Vector2.Dot(d, Right), o = Vector2.Dot(d, outward);
            if (Mathf.Abs(x) > half || o < -inside || o > depth + lead) return 0f;
            float room = depth > 1e-4f ? Mathf.Lerp(roomWall, roomEdge, Mathf.Clamp01(o / depth)) : Mathf.Min(roomWall, roomEdge);
            return Mathf.Max(1e-3f, room - (lift - floor));
        }
    }

    /// <summary>#935: the shared fit-under rule (built on B90's shopkeeper fit): every door and roofed spot knows its room, and a doll under it
    /// is drawn no taller than the room less <see cref="PegDoll.HeadRoom"/>, never under <see cref="PegDoll.MinFitSize"/> (PegDoll.SizeToFit),
    /// easing in and out at <see cref="PegDoll.SizePerSecond"/>.</summary>
    public static class Headroom
    {
        /// <summary>A doorway's strip: hidden this far inside, the step out this far, the lead before it.</summary>
        public const float DoorInside = 0.07f, DoorStep = 0.04f, Lead = 0.04f;
        /// <summary>A doll on the ground is lifted less than this (a hop, tiptoe, a step up); more is a seat, a ladder or a floor.</summary>
        public const float GroundLift = 0.06f;
        /// <summary>The fit (box units over the feet) a room allows; 0: no room known (no fit).</summary>
        public static float Fit(float room) => room > 0f ? Mathf.Max(1e-3f, room - PegDoll.HeadRoom) : 0f;
        /// <summary>The tighter of two rooms or fits (0: none).</summary>
        public static float Min(float a, float b) => a <= 0f ? b : b <= 0f ? a : Mathf.Min(a, b);
        /// <summary>The fit at a doll's spot under any of <paramref name="roofs"/> (0: under none).</summary>
        public static float FitAt(List<CampRoof> roofs, Vector2 p, float lift)
        {
            if (roofs == null) return 0f;
            float room = 0f;
            foreach (var r in roofs) room = Min(room, r.RoomAt(p, lift));
            return Fit(room);
        }
        /// <summary>A part's fit where the doll stands now: the part's own (a shop's keeper, a spot the builder fits) and the roofs over it.</summary>
        public static float FitNow(CampPart p, Vector2 at, float lift) => p == null ? 0f : p.fitDeep ? p.fit : Min(p.fit, FitAt(p.roofs, at, lift));
    }

    /// <summary>What an effect is.</summary>
    public enum CampFxKind { Sparks, Flare, Steam, Dust, Droplets, Ring, Grass, Chime, Jolt,
        /// <summary>The user's review of part 1: the pot's own soft steam swells for a moment (several white wisps rising and fading), not a puff disc.</summary>
        PotSteam,
        /// <summary>#692 part 2: a leaf or two falling (HitFx leaves).</summary>
        Leaves,
        /// <summary>#692 part 2: the Keeper's tree's crown shakes (a pat, a slap, a touch; HitFx's baked-tree shake).</summary>
        TreeShake,
        /// <summary>#692 part 2 (B32.d): the tree's dusk glow comes up a little for 4 s.</summary>
        Glow,
        /// <summary>#692 part 3: wood chips (a stick snapped to size, B36.a).</summary>
        Chips,
        /// <summary>#692 part 3 (B33.d): the grass whistle works: two short white lines at the hands.</summary>
        Whistle,
        /// <summary>#692 part 3: a mark is made on the land at <see cref="CampFx.at"/> (what kind: <see cref="CampFx.count"/>, a <see cref="CampMark"/>).</summary>
        Mark,
        /// <summary>#692 part 3 (B34.a): the little tree perks up (the baked-tree shake at the sapling).</summary>
        Perk,
        /// <summary>#692 part 3 (B36.a): the sticks cross: a small white flash and a light wood knock.</summary>
        Clash,
        // #692 part 5 (View/CampLife.Camp.cs)
        /// <summary>A ring (or droplets) on the pond's surface at <see cref="CampFx.at"/> (x, z; y above the water).</summary>
        WaterRing, WaterDrops,
        /// <summary>A part 5 mark on the camp at <see cref="CampFx.at"/> (what: <see cref="CampFx.count"/>, a <see cref="CampMark"/>); with
        /// <see cref="CampAnchor.Head"/> it is worn by the member (a crown, a purple mouth).</summary>
        Leave,
        /// <summary>B53.d: the bough's soft creak at an end of the swing's arc.</summary>
        Creak,
        /// <summary>B43: a bush at <see cref="CampFx.at"/> sways (HitFx's bush shake).</summary>
        BushSway,
        /// <summary>#693: something happens to the scene's choice prop (what: <see cref="CampFx.count"/>, a <see cref="PropFx"/>; a value in
        /// <see cref="CampFx.scale"/>). CampLife.Props handles it.</summary>
        Prop,
        /// <summary>#695: something happens to a village thing (what: <see cref="CampFx.count"/>, a <see cref="VillageFx"/>). CampLife.Village handles it.</summary>
        Village,
        /// <summary>#447: a wild voice at <see cref="CampFx.at"/> (what: <see cref="CampFx.count"/>, a <see cref="WildSound"/>; the volume
        /// <see cref="CampFx.scale"/>, 0 = full). Played through WolfSounds, quieter with distance.</summary>
        Sound,
        /// <summary>#897: something happens to the house being upgraded (what: <see cref="CampFx.count"/>, a <see cref="UpgradeFx"/>; which
        /// strip or panel: <see cref="CampFx.scale"/>). CampLife carries it out (Editor phase).</summary>
        House }

    /// <summary>#447: the wolves', the dogs' and the ravens' voices a scene can ask for (<see cref="CampFxKind.Sound"/>; WolfSounds maps them to
    /// the cues). New ones go at the end.</summary>
    public enum WildSound { Bark, GuardBark, PupWhine, PupYips, SoloHowl, Chorus, ChildHowl, Ravens }

    /// <summary>#693: what a <see cref="CampFxKind.Prop"/> does to the scene's prop (or draws beside it).</summary>
    public enum PropFx { None,
        /// <summary>The prop jolts (a small wobble and squash).</summary>
        Jolt,
        /// <summary>Its look changes to variant <see cref="CampFx.scale"/> (baskets taken, the axe out, the staff up, a new name row, fish
        /// taken, the cloth lifted...: ConsequenceMeshes.Build's variant).</summary>
        Look,
        /// <summary>It tips back upright (the roof bird, 20 → 0 deg over 0.3 s).</summary>
        Upright,
        /// <summary>White flour on member <see cref="CampFx.member"/> until the evening wash.</summary>
        Flour,
        /// <summary>The name stone's new row is cut (the shown rows go up by one).</summary>
        NameRow,
        /// <summary>The offering basket is full today (B54.u waits by it).</summary>
        Offered,
        /// <summary>#693 retakes: the thing swings (15 deg, dying away over 1.2 s).</summary>
        Swing,
        /// <summary>#693 notes: a log laid on the woodpile (it is part of the pile from then on); one taken off.</summary>
        Stack, Unstack,
        /// <summary>#693 notes: the name post's mark freshly re-cut; a kid's height scratched on it.</summary>
        Recut, Measure }

    /// <summary>#692 part 3: what a <see cref="CampFxKind.Mark"/> leaves on the land (CampLife.Land draws them).</summary>
    public enum CampMark { None, WetPatch, RingStone, Twig, Pebble, Topple, Horse, GrassBits, EarFlower, Flatten,
        // #692 part 5 (CampFxKind.Leave; View/CampLife.Camp.cs)
        Toy, Beads, ToySpin, LanternLit, Crown, PurpleMouth, WipeMouth, Gift, DamPool, DamBreak, Boat, SkipSplash, SwingRope, SwingHung,
        WeedPulled, FishTaken, ReedsFlat, MothClap, StripTouch,
        /// <summary>S-ritual (B72): purple berry dots on both hands, worn until the next meal.</summary>
        PurpleHands }

    /// <summary>Where an effect is: on the ground at a box point (<see cref="CampFx.at"/> x, z; y above the ground), or at a member's hand,
    /// head or held twig's tip (plus <see cref="CampFx.at"/> as a world-up offset in box units).</summary>
    public enum CampAnchor { Ground, Hand, Head, TwigTip }

    public struct CampFx
    {
        public float time;
        public CampFxKind kind;
        public CampAnchor anchor;
        public int member;
        public Vector3 at;
        public float scale;
        public int count;
    }

    /// <summary>A small thing the scene draws at a member's hand or twig tip for a while (B29.b the ember, B29.c the berry, B31.a the feather).</summary>
    public enum CampTipKind { Ember, Berry, MeatPiece,
        /// <summary>#692 part 2: a leaf drifting down onto a shoulder (B32.d), a flower in the hand (B32.g), a charm to tie (B32.d).</summary>
        Leaf, Flower, Charm,
        /// <summary>#692 part 3: a stone in the hand (B34.b), three in the arms, a pebble (B35.b), a bunch of flowers (B33.c), a grass blade at the
        /// mouth (B33.d), the stick horse from the hand back to the ground (B36.b).</summary>
        Stone, Stones, Pebble, Bunch, Blade, Horse,
        /// <summary>#692 part 5 (drawn by View/CampLife.Camp.cs; keep these last): a flat skipping stone, an armful of reeds, one reed held like a
        /// flute, a weed with its dangling root, the crown being twisted, a small wooden toy, a string of beads, the coiled rope, the swing's plank,
        /// a folded leaf boat, a small bowl of berries for the stone.</summary>
        FlatStone, Reeds, Reed, Weed, CrownRing, Toy, Beads, Rope, Plank, LeafFold, GiftBowl }

    /// <summary>#692 part 4: a small thing thrown from a member's hand along an arc to a box point (B15.d's crumbs), drawn by CampLife.Animals.</summary>
    public struct CampArc
    {
        public int member;
        public float from, seconds, h;
        /// <summary>Where it lands (box x, z; y above the ground or the water).</summary>
        public Vector3 to;
        /// <summary>#1101: a drop of water slung from the bucket (blue), not a crumb.</summary>
        public bool water;
    }

    public struct CampTip
    {
        public int member;
        public float from, to;
        public CampTipKind kind;
        /// <summary>How it changes over its life: grows from 1 to <see cref="grow"/>, and darkens toward <see cref="darken"/> (0..1).</summary>
        public float grow, darken;
        /// <summary>#722: drawn this many times its usual size all its life (0 = 1: as before; the first fruit is a berry drawn bigger).</summary>
        public float scale;
    }

    /// <summary>
    /// #692: one camp use playing now: its cast (people keys), each member's parts, its effects and its small drawn things. Times are
    /// scene seconds from <see cref="t0"/> (the PeopleView pose clock). Build it with <see cref="Add"/>, <see cref="Part"/> and <see cref="Fx"/>.
    /// </summary>
    public sealed class CampScene
    {
        public CampUse use;
        public float t0;
        /// <summary>Where the camera should look (AnimLab's "camp" follow, the debug readout).</summary>
        public Vector2 focus;
        /// <summary>The thing it is about (the fire, the pot, the pole), so one use per thing plays at a time.</summary>
        public int thing;
        public readonly List<int> keys = new();
        public readonly List<List<CampPart>> parts = new();
        public readonly List<CampFx> fx = new();
        public readonly List<CampTip> tips = new();
        /// <summary>#692 part 2: pair beats inside the scene (B32.d's hug), handed to PairStage when the scene is added (absolute times).</summary>
        public readonly List<PairEvent> pairs = new();
        /// <summary>#692 part 4: things thrown along an arc (B15.d's crumbs).</summary>
        public readonly List<CampArc> arcs = new();
        /// <summary>#694: the scene's dog and visiting wolf, part by part (<see cref="QuadPart.actor"/> 0 the dog <see cref="dog"/>, 1 the wolf).</summary>
        public readonly List<QuadPart> quads = new();
        /// <summary>#694: the sim dog the scene casts (−1 none).</summary>
        public int dog = -1;
        /// <summary>Extra state a use carries (the spit's meat, the pot's lift), read by the director.</summary>
        public float a, b;
        /// <summary>#692 part 4: more moments and spots a use hands its animal (the frog's wriggle, the kit's hops: B37, B39.a).</summary>
        public float c, d;
        public Vector2 p0, p1;
        public int kind;
        /// <summary>The camera keeps to <see cref="focus"/> (the thing), not pulled toward the lead actor (the feather pole: the user's review).</summary>
        public bool holdFocus;
        /// <summary>How far the camera may be pulled from <see cref="focus"/> toward the lead actor (B32.d follows the mourner back to the fire).</summary>
        public float followReach = 0.6f;

        /// <summary>#935: the doors and roofs of the scene's place (the director adds them: CampLife's house sites, shop doors, the church
        /// door; AnimBench's clips list them as "roofs"). Every part shares this list.</summary>
        public readonly List<CampRoof> roofs = new();

        public CampScene(CampUse use, float t0, Vector2 focus, int thing = 0) { this.use = use; this.t0 = t0; this.focus = focus; this.thing = thing; }

        public int Count => keys.Count;
        /// <summary>The scene's end (scene seconds): the last part's or effect's.</summary>
        public float Length
        {
            get
            {
                float e = 0f;
                foreach (var l in parts) foreach (var p in l) e = Mathf.Max(e, p.to);
                foreach (var f in fx) e = Mathf.Max(e, f.time);
                foreach (var r in arcs) e = Mathf.Max(e, r.from + r.seconds);
                foreach (var q in quads) e = Mathf.Max(e, q.to);
                return e;
            }
        }
        public float End => t0 + Length;

        public int Add(int key) { keys.Add(key); parts.Add(new List<CampPart>()); return keys.Count - 1; }
        public int IndexOf(int key) => keys.IndexOf(key);

        public CampPart Part(int member, float from, float to, Vector2 pos, Vector2 face, DollStyle style, CampPoseFn pose = null, PropKind prop = PropKind.None, float speed = 0.3f)
        {
            var p = new CampPart { from = from, to = to, pos = pos, face = face, style = style, pose = pose, prop = prop, speed = speed, roofs = roofs };
            parts[member].Add(p);
            return p;
        }

        /// <summary>A part that leaves them where the plan has them (a sitter's overlay).</summary>
        public CampPart Stay(int member, float from, float to, DollStyle style, CampPoseFn pose = null, PropKind prop = PropKind.None)
        {
            var p = new CampPart { from = from, to = to, keepSpot = true, style = style, pose = pose, prop = prop, roofs = roofs };
            parts[member].Add(p);
            return p;
        }

        /// <summary>#447: a wild voice at the ground spot <paramref name="at"/> (the dog's, the pup's) at <paramref name="time"/>.</summary>
        public void Sound(float time, WildSound what, Vector2 at, float volume = 1f) => Fx(time, CampFxKind.Sound, new Vector3(at.x, 0.04f, at.y), volume, (int)what);

        public void Fx(float time, CampFxKind kind, Vector3 at, float scale = 1f, int count = 0, CampAnchor anchor = CampAnchor.Ground, int member = -1) =>
            fx.Add(new CampFx { time = time, kind = kind, at = at, scale = scale, count = count, anchor = anchor, member = member });

        /// <summary>#694: a part of the dog (actor 0) or the visiting wolf (1).</summary>
        public QuadPart Quad(int actor, float from, float to, Vector2 pos, Vector2 face, QuadAct act, float speed = 0.3f, QuadHeld held = QuadHeld.None)
        {
            var q = new QuadPart { actor = actor, from = from, to = to, pos = pos, face = face, act = act, speed = speed, held = held };
            quads.Add(q);
            return q;
        }

        /// <summary>#694: the part actor <paramref name="actor"/> is in at scene second <paramref name="u"/> (null before its first and after its last).</summary>
        public QuadPart QuadAt(int actor, float u)
        {
            foreach (var q in quads) if (q.actor == actor && u >= q.from && u < q.to) return q;
            return null;
        }

        public void Tip(int member, float from, float to, CampTipKind kind, float grow = 1f, float darken = 0f) =>
            tips.Add(new CampTip { member = member, from = from, to = to, kind = kind, grow = grow, darken = darken });

        /// <summary>The part member <paramref name="key"/> is in at pose clock <paramref name="t"/>, and the seconds into it.</summary>
        public bool TryPart(int key, float t, out CampPart part, out float into)
        {
            part = null; into = 0f;
            int i = keys.IndexOf(key);
            if (i < 0) return false;
            float s = t - t0;
            foreach (var p in parts[i])
                if (s >= p.from && s < p.to) { part = p; into = s - p.from; return true; }
            return false;
        }

        /// <summary>The member's first part start (scene seconds); before it, the scene doesn't have them yet.</summary>
        public float FirstFrom(int member) { float f = float.MaxValue; foreach (var p in parts[member]) f = Mathf.Min(f, p.from); return f; }
    }

    /// <summary>#692 shared helpers for the scenes' poses.</summary>
    public static class CampPose
    {
        public static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
        /// <summary>0 → 1 over [a, a+len] of <paramref name="t"/>, smoothed.</summary>
        public static float In(float t, float a, float len) => Smooth((t - a) / Mathf.Max(1e-4f, len));
        /// <summary>A bump 0 → 1 → 0 over [a, a+len].</summary>
        public static float Bump(float t, float a, float len) => t < a || t > a + len ? 0f : Mathf.Sin((t - a) / len * Mathf.PI);
        public static Vector3 Lerp(Vector3 x, Vector3 y, float k) => Vector3.LerpUnclamped(x, y, k);
        /// <summary>A seated pose (low, squashed), as the Sit loop and the meal draw it.</summary>
        public static void Seated(ref DollPose p) { p.offset.y = -0.03f; p.squash = 0.78f; }

        /// <summary>Owner 2026-12-04 (the head strikes, never the handle): a hammer's tap every <paramref name="every"/> s, the contact at
        /// <paramref name="hitAt"/> of each cycle (where the scene's chips land): the arm comes down fast from <paramref name="high"/> onto
        /// the work at <paramref name="low"/>, rests there a moment (<paramref name="contact"/>), then rises slowly back. The contact is the
        /// low end of the swing, where the tool (turned head first by DollMotion.StrikeGrip) meets the work.</summary>
        public static float TapArm(float t, float every, float low, float high, float hitAt, out bool contact)
        {
            float x = Mathf.Repeat(t / every - hitAt, 1f); // 0 on the contact
            contact = x < 0.12f;
            if (contact) return low;
            if (x < 0.72f) return Mathf.Lerp(low, high, Smooth((x - 0.12f) / 0.6f));
            float d = (x - 0.72f) / 0.28f;
            return Mathf.Lerp(high, low, d * d); // down fast, quickest on the contact
        }

        /// <summary>Owner 2026-12-04: a hammer held head first reaches about 0.2 u from the doll's root, to the right-arm side (AnimBench
        /// grip-* clips, measured at the contact): standing on a stake (PenScenes.StakeDrivePose, arm x 95, lean 16) and kneeling at a tap
        /// (x 125 to 130, KneelPose's lean 30). A beat that strikes stands this far off its target (<see cref="StrikeStand"/>): nearer, the
        /// head goes past the work and the handle crosses it.</summary>
        public const float StakeReach = 0.21f, StakeSide = 20f, KneelTapReach = 0.19f, KneelTapSide = 22f;

        /// <summary>Owner 2026-12-04: where to stand (box-local x, z) to strike <paramref name="target"/> from its <paramref name="away"/> side with a
        /// tool held head first, and the point to face: <paramref name="reach"/> u off, turned so the head, <paramref name="side"/> degrees to the
        /// right-arm side of straight ahead, lands on it (as DollMotion.ChopStand does for the axe).</summary>
        public static Vector2 StrikeStand(Vector2 target, Vector2 away, float reach, float side, out Vector2 face)
        {
            away = away.sqrMagnitude > 1e-8f ? away.normalized : Vector2.down;
            var stand = target + away * reach;
            float front = Mathf.Atan2(-away.y, -away.x) - side * Mathf.Deg2Rad;
            face = stand + new Vector2(Mathf.Cos(front), Mathf.Sin(front));
            return stand;
        }

        /// <summary>#917: how square (degrees) a striker faces its aim before the swing starts (<see cref="TurnBeat"/>).</summary>
        public const float FacedWithin = 6f;

        /// <summary>#917: the angle (degrees) a doll standing still has left to turn after <paramref name="seconds"/>, turning
        /// <paramref name="deg"/> on the spot the way PeopleView turns it: <see cref="PeopleView.TurnRate"/> of the rest a second, at most
        /// <see cref="PeopleView.MostTurn"/> degrees a second.</summary>
        public static float TurnLeft(float deg, float seconds)
        {
            deg = Mathf.Abs(deg);
            float knee = PeopleView.MostTurn / PeopleView.TurnRate; // past this the cap holds the turn to MostTurn
            if (deg > knee)
            {
                float capped = (deg - knee) / PeopleView.MostTurn;
                if (seconds <= capped) return deg - PeopleView.MostTurn * seconds;
                seconds -= capped; deg = knee;
            }
            return deg * Mathf.Exp(-PeopleView.TurnRate * seconds);
        }

        /// <summary>#917: the seconds that turn takes to come within <paramref name="within"/> degrees.</summary>
        public static float TurnSeconds(float deg, float within)
        {
            deg = Mathf.Abs(deg);
            if (deg <= within) return 0f;
            float knee = PeopleView.MostTurn / PeopleView.TurnRate, s = 0f;
            if (deg > knee) { s = (deg - knee) / PeopleView.MostTurn; deg = knee; }
            return deg <= within ? s : s + Mathf.Log(deg / within) / PeopleView.TurnRate;
        }

        /// <summary>#917 (turn first): a doll that walked from <paramref name="from"/> to <paramref name="stand"/> in
        /// <paramref name="walkSeconds"/> arrives facing the way it came, and turns on the spot to face <paramref name="aim"/>. A strike
        /// whose first contact comes <paramref name="firstHit"/> s into it would land mid-turn (the head swinging past the stake) when the
        /// turn isn't done by then: the seconds of a turn beat to put before the strike, so the doll is square to its work
        /// (<see cref="FacedWithin"/>) before the hammer goes up. 0 when the turn is done by the first contact anyway, or the doll
        /// barely moved (under PeopleView's walk threshold, 0.05 u/s, it never faced the way it went).</summary>
        public static float TurnBeat(Vector2 from, Vector2 stand, float walkSeconds, Vector2 aim, float firstHit)
        {
            var way = stand - from; var face = aim - stand;
            if (walkSeconds <= 0f || way.magnitude / walkSeconds < 0.05f || face.sqrMagnitude < 1e-8f) return 0f;
            float deg = Vector2.Angle(way, face);
            if (TurnLeft(deg, firstHit - TurnSettle) <= FacedWithin) return 0f;
            return Mathf.Ceil((TurnSeconds(deg, FacedWithin) + TurnSettle) * 20f) / 20f; // on a 0.05 s grid, so the scene's times stay readable
        }
        /// <summary>#917: the walk's own easing out before the turn on the spot begins (PeopleView's smoothed speed lags the stop, and a doll
        /// still walking turns at SlowTurn at most): measured in AnimBench, a builder arriving 79 deg off was still 12 deg off at 0.41 s.</summary>
        public const float TurnSettle = 0.15f;

        /// <summary><see cref="TapArm"/> on the right arm (x, the given roll), the contact a <see cref="DollPose.hit"/>.</summary>
        public static void Tap(ref DollPose p, float t, float every, float low, float high, float hitAt = 0.5f, float roll = 8f)
        {
            p.armR = new Vector3(TapArm(t, every, low, high, hitAt, out bool contact), 0f, roll);
            if (contact) p.hit = 1f;
        }
    }
}
