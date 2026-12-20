namespace AquariumCiv.View
{
    // The prop enums of the peg doll (PegDoll.cs builds their meshes). Kept in a file with no UnityEngine, so
    // DollMotion.cs compiles outside Unity too (#352, Tools/AnimBench).
    public enum PropKind { None, Axe, Basket, Sheaf, Log, Lantern, Hoe, Bundle, Fish, Pot, Spear, Rod, Hammer, Broom, Sack, Stick, Bucket, Block, Barrel,
        // #92: the relics and the glass (a chunk of the Sky Crumb, the Festival Mask worn on the face, the Keeper Doll, the Left
        // Sandal, the Lens's folded tripod, the brass Lens, the scholar's slate, the measuring rod)
        Crumb, Mask, Doll, Sandal, Tripod, Lens, Slate, MeasuringRod,
        // #152: a bucket on its way to the water
        BucketEmpty,
        // #283: a caught rabbit over the shoulder
        Rabbit,
        // #267: a bucket of muddy water (scooped from the wet low ground or a puddle while the pond is dry)
        BucketMuddy,
        // #358: the kids' big ball
        Ball,
        // #365 B9: the meal's bowl (rides in the left hand)
        Bowl,
        // #359 (batch 2): the kids' duel stick, a short twig (the 0.24 staff read as a spear in a kid's hand)
        Twig,
        // P9 #426 (B13): the hunter's bow (a bark arc with a string) and the carrying pole
        Bow, Pole,
        // #543: the fish basket (a fisher's catch, carried to the rack)
        FishBasket,
        // #656/#677: an armful of dry grass and thin twigs for the grass fire (never a log); a fallen branch gathered under a wild
        // tree (never chopped); the carried basket of food and the tied bundle of sticks the founders walk in with
        Tinder, Branch, FoodBasket, StickBundle,
        // sign-off 2026-11-14 (ChoreBeats): the flat scraper stone held in both hands at the hide rack; a hide spread on the ground to
        // mend (a bedroll), in front of someone seated
        Scraper, Pelt,
        // #692 (B29.d, B31.a): a torn piece of roast meat; a single feather for the pole
        MeatPiece, Feather,
        // the user's review of #692 part 1 (B30.b): the bowl before the ladle fills it (Bowl is a bowl of stew now)
        BowlEmpty,
        // #722 (2.1, B80.c): the tinkerer's crooked bucket: the bucket with a bent spout on its rim (full, empty)
        SpoutBucket, SpoutBucketEmpty,
        // #776 (B81): the founder's statue on its two-step plinth (PegDoll.Statue; the carved one is a kit prop for the kit's test and AnimLab)
        FounderStatue,
        // #428 (B15): a duck's egg (0.025 u, white); the bow with a few arrows at its grip, their fletch white (B15.b's upgrade)
        Egg, BowFletched,
        // B86: an ale mug (a wooden tankard with an iron band and a cream head), held by its handle
        Mug,
        // #1069 (office looks): what an office-holder holds in office time: the chief's and the headman's carved staffs, the priest's
        // staff with a gold ring, the merchant's scales, the master builder's mallet
        ChiefStaff, HeadmanStaff, PriestStaff, Scales, Mallet }

    /// <summary>#1069 (docs/design/office-looks.md, signed off 2026-12-20): the office a grown-up holds, which gives them a silhouette of
    /// their own (a hat or headdress, at most one body piece) on top of the role's colour.</summary>
    public enum Office { None, Chief, Headman, Lord, Priest, Miller, Innkeeper, Guildmaster, Builder, Merchant, Captain }

    /// <summary>#776 (B81.1): how far the carving has come: the bare plinth, the plain block, the shoulders cut in, the head shown, the carved figure with its tell.</summary>
    public enum StatueStage { Plinth, Block, Rough, Headed, Carved }

    /// <summary>#776 (B81.1 "Wear", view only): a snow cap on the head and shoulders in winter, two leaves on the step in autumn.</summary>
    public enum StatueWear { None, Snow, Leaves }

    /// <summary>Where a prop rides (life-in-the-box §9): in the right hand, on the head, on the back or on the shoulder,
    /// hugged in both arms, or rolled along the ground in front (a barrel).</summary>
    public enum PropSlot { Hand, Head, Back, Shoulder, Arms, Front }
}
