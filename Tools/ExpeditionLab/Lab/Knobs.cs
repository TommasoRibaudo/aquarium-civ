using System;

namespace ExpeditionLab
{
    /// <summary>Every tunable number of the model. All of them are [est]. Times in real hours unless named Day.</summary>
    public sealed class Knobs
    {
        // The box's clock (real days from the first session). game-definition §8-9: a box lasts 1-2 weeks.
        public double villageDay = 1.5, townDay = 4.0, peakDay = 10.0;

        // Trip lengths the send card offers (hours, door to door, including the flight).
        public double[] tripMenu = { 2.0, 4.5, 9.0 };
        public double travelH = 0.25;            // each way: out of the box, to the spot

        // Searching
        public double rollsPerHour = 0.8;        // search rolls per hour on the spot
        public double[] baseFindByTier = { 0, 0.50, 0.42, 0.36 };
        public double luckSd = 0.08;             // the trip's luck, one draw per trip, added to every roll
        public double rareWeight = 0.35;         // weight of a rare unique in the drop table (×2 for a dreamer)
        public double consWeight = 0.5;          // weight of each consumable in the drop table
        public int dollTrip = 3;                 // the doll is a sure find on the first desk trip from this trip on (research 31 §5)
        public int bellAtticTrip = 1;            // the cat's bell is a sure find on this attic trip (research 30 §4.5)
        public int nibFromTrip = 5;              // the pen nib can drop from this desk trip on (research 31 E3)

        // Gear: points → bonus on a roll. Diminishing by default; linear for the runaway check.
        public bool linearBonus = false;
        public double bonusPerPoint = 0.10, bonusMax = 0.35, bonusK = 3.0;

        // Carrying. The bag no longer grows per party member (owner, 2026-12-04: party size is not the driver).
        public int carryBase = 2, carryPerMember = 0;

        // The party (owner, 2026-12-04): only the lead's traits and worn gear count on the rolls (plus the pack);
        // companions add a small flat safety bonus and nothing else. partyNeutral = false is the old rule (every
        // member's points summed, +1 bag and +1 health per extra member): see OldParty().
        public bool partyNeutral = true;
        public double partySafety = 1.0;         // safety points for a party of 2 or more (flat, not per member)

        // Upgrades (research 34). Each is off at 0 / empty; the defaults are the recommendation.
        // A. The hold: the airship's hold is enlarged in steps the shipwrights build from salvage (a scrap of linen, a
        //    rubber band, a bit of wicker) that every trip picks up by the hour out, on top of its finds (it rides on
        //    the hull, not in the bag). Each step: +holdCarryPerStep to the bag.
        public int[] holdCosts = { 3, 6 };             // salvage per step; the first holdVillageSteps steps can be built in the village
        public int holdVillageSteps = 1, holdCarryPerStep = 1;
        public double salvagePerHour = 0.3;     // pieces of salvage per hour out (stochastic rounding), while steps are left
        // B. The town's airship: the town rebuilds the airship bigger (an era step, no cost, no choice).
        public int townShipCarry = 0, townShipHealth = 0;
        // C. Maps: every hour spent in a room adds to the people's map of it; the map adds finds points there, up to a cap.
        //    (By hour, not by trip: by trip it pays the player who sends most often, research 34 §4.)
        public double mapPerHour = 0, mapMax = 0;
        public bool mapByTrip = false;           // the per-trip variant (mapPerHour then means points per trip), for the comparison

        // Health and danger (nobody dies: at 0 health they fly home bruised)
        public int healthBase = 4, healthPerMember = 0;   // per extra member: 0 since 2026-12-04 (party neutral; was 1)
        public double fightBase = 0.60, fightTierPenalty = 0.07;
        public double roachNightMult = 2.0, bugMult = 1.5;
        public double fallRate = 0.03, fallTierMult = 0.3;

        // The cat (research 30 §4.2), meetings per hour in the room by level
        public double catLow = 0.04, catMed = 0.12, catHigh = 0.30, catMult = 1.0;
        public double bellMult = 0.4;            // after the bell, the cat is heard coming
        public double catAvoidBase = 0.45;
        public double readPaw = 0.7;             // chance the player heeds the paw mark on the map

        public double restH = 6;                 // a bruised notable rests this long before the next trip

        // How many at once
        public int slotsVillage = 1, slotsTown = 2;
        public int partyVillage = 1, partyTown = 3;
        public int packVillage = 1, packTown = 2;
        public int notablesVillage = 5, notablesTown = 9;

        // Rooms open (index = room id): trips sent in that era, and hours since the era began. Both must be met.
        public int[] openTrips = { 0, 1, 3, 4, 0, 2, 4, 7 };
        public double[] openHours = { 0, 6, 18, 36, 0, 20, 44, 64 };
        public double openScale = 1.0;
        public double doorShutP = 0.2;           // the bathroom door is shut on this share of visits

        // Placing
        public int capPlaced = 12;

        public Knobs Clone()
        {
            var k = (Knobs)MemberwiseClone();
            k.tripMenu = (double[])tripMenu.Clone();
            k.baseFindByTier = (double[])baseFindByTier.Clone();
            k.openTrips = (int[])openTrips.Clone();
            k.openHours = (double[])openHours.Clone();
            k.holdCosts = (int[])holdCosts.Clone();
            return k;
        }

        /// <summary>Points on a stat → added chance on that roll.</summary>
        /// <summary>The #451 lab's first rule: a party of 3 carries 2 more, has 2 more health and sums everyone's points.</summary>
        public Knobs OldParty()
        {
            var k = Clone();
            k.partyNeutral = false; k.carryPerMember = 1; k.healthBase = 3; k.healthPerMember = 1; k.partySafety = 0;
            return k;
        }

        /// <summary>No upgrade at all (party neutral, nothing grows): the floor the upgrades are measured against.</summary>
        public Knobs NoUpgrades()
        {
            var k = Clone();
            k.holdCosts = new int[0]; k.townShipCarry = 0; k.townShipHealth = 0; k.mapPerHour = 0; k.mapMax = 0;
            return k;
        }

        public double Bonus(double points)
        {
            if (points <= 0) return points * bonusPerPoint;
            if (linearBonus) return points * bonusPerPoint;
            return bonusMax * (1 - Math.Exp(-points / bonusK));
        }

        /// <summary>Scales the era clock so the box lasts <paramref name="days"/>.</summary>
        public Knobs WithBoxDays(double days)
        {
            var k = Clone();
            double f = days / peakDay;
            k.villageDay *= f; k.townDay *= f; k.peakDay = days; k.openScale *= f;
            return k;
        }
    }
}
