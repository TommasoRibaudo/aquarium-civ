// #878 (B91): the meeting point of the beats (this folder) and the building worker's cheats (CampCheats.SmokeTanUse / RacksMove, by the
// B91.10 cheat names through CampCheats.BeatHook): which CampUse each cheat name plays, and the beats' lot frame from a real lot.
using System.Collections.Generic;
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    public static class SmokeTanBeats
    {
        /// <summary>The B91.10 cheat names (CampCheats.SmokehouseUses / TanneryUses, and RacksMove's) to the beat they play.
        /// c.6, d.3 and d.4 are cut (B91.11); b.2 is the plume watch.</summary>
        public static readonly IReadOnlyDictionary<string, CampUse> UseOf = new Dictionary<string, CampUse>
        {
            ["Catch to the smokehouse"] = CampUse.SmokeCatch,           // a.1 SmokehouseScenes.CatchIn
            ["Split and salt now"] = CampUse.SmokeSplit,                // a.2-a.3 SplitAndSalt
            ["Hang the rods now"] = CampUse.SmokeHang,                  // a.4 HangAtHatch
            ["Feed the smoke now"] = CampUse.SmokeFeed,                 // a.5 FeedTheSmoke
            ["Check a fish"] = CampUse.SmokeCheck,                      // a.6 CheckAFish
            ["Take down the smoked fish"] = CampUse.SmokeTakeDown,      // a.7 TakeDown
            ["Meat to the smokehouse"] = CampUse.SmokeMeat,             // a.8 MeatIn
            ["Berries to the loft now"] = CampUse.SmokeBerries,         // a.9 BerriesToLoft
            ["Sack the loft"] = CampUse.SmokeSack,                      // a.9 SackTheLoft
            ["Kid sneaks a fish (smokehouse)"] = CampUse.SmokeSneak,    // b.1 SneakFish
            ["Kids watch the plume"] = CampUse.SmokePlume,              // b.2 WatchThePlume
            ["Warm wall now"] = CampUse.SmokeWarmWall,                  // b.3 WarmWall
            ["Share a smoked fish"] = CampUse.SmokeShare,               // b.4 ShareAFish
            ["Sniff the smoke"] = CampUse.SmokeSniff,                   // b.5 SniffTheSmoke
            ["Pup at the fish table"] = CampUse.SmokePup,               // b.6 PupShooed
            ["Hide to the pit"] = CampUse.TanHideIn,                    // c.1 TanneryScenes.HideIn
            ["Stir the lime"] = CampUse.TanStir,                        // c.2 StirTheLime
            ["Scrape at the beam now"] = CampUse.TanBeam,               // c.3-c.4 BeamWork
            ["Bark into the pit"] = CampUse.TanBark,                    // c.5 BarkIn
            ["Stretch a hide"] = CampUse.TanStretch,                    // c.7 StretchInTheLoft
            ["Take down the leather"] = CampUse.TanTakeDown,            // c.8 LeatherDown
            ["Kids hold their noses"] = CampUse.TanNoses,               // d.1 NosesPinched
            ["Kids' dare at the pits"] = CampUse.TanDare,               // d.2 TheDare
            ["Tanner washes up"] = CampUse.TanWash,                     // d.5 TannerWashes
            ["Break on the bark heap"] = CampUse.TanBreak,              // d.6 SitAndChat(bench: false), on the bench in B
            ["Show the leather"] = CampUse.TanShow,                     // d.7 ShowTheLeather
            ["Sit at the tannery"] = CampUse.TanBench,                  // d.8 SitAndChat(bench: true)
            ["Town comes: the racks move"] = CampUse.RacksGo,           // B91.e RackGoScenes
        };

        /// <summary>The beats' lot frame for a smokehouse or tannery lot centred at (x, z), turned by <paramref name="yawDeg"/>, w x d (the
        /// same turn and scale as SmokeTanSpots.ToBox, so a beat's spot is the planner's spot).</summary>
        public static SmokeTanLot LotOf(float x, float z, float yawDeg, float w, float d)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            return new SmokeTanLot(new Vector2(x, z), new Vector2(-Mathf.Sin(r), -Mathf.Cos(r)), SmokeTanSpots.Scale(w, d) );
        }
    }
}
