// #861 (docs/design/animation-specs.md B83.0): where the town gathers. The camp sits at its fire, the village on its green (both as
// built); the town on its square, the green's centre paved (no longer the market's door: the stalls have their own plaza, #862), with
// the green's grass edge round it taking the small everyday groups 1 evening in 3 in spring and summer; and once a church stands in a
// town, the big days (the rituals, weddings) are held at the church square in front of its door (the town square when none could be laid).
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    public sealed partial class LifePlanner
    {
        /// <summary>#861: the town square: the green's centre (land; <see cref="PlaceKind.Green"/> with no building).</summary>
        public static readonly Place TownSquare = Place.Land(PlaceKind.Green);
        /// <summary>#861: the green's grass edge round the town square (the view rings people on it, outside the paving).</summary>
        public const int GrassEdgeIndex = 1;
        public static readonly Place GrassEdge = Place.Land(PlaceKind.Green, GrassEdgeIndex);
        /// <summary>#861: the church square (land; its middle).</summary>
        public static readonly Place ChurchSquarePlace = Place.Land(PlaceKind.ChurchSquare);

        /// <summary>B83.0 [est]: the share of spring and summer evenings the small groups take the grass edge.</summary>
        public const float GrassEdgeShare = 1f / 3f;
        /// <summary>Cheat ("Gather: grass edge tonight"): true forces the grass edge every warm town evening, false never; null = the hash.</summary>
        public static bool? DebugGrassEdge;

        /// <summary>B83.0: is this a grass-edge evening? A town on its square, spring or summer, about 1 evening in 3 (one roll for the box).</summary>
        public bool GrassEdgeEvening(long day, Season season)
        {
            Sync();
            if (era != Era.Town || gather != TownSquare) return false;
            if (season != Season.Spring && season != Season.Summer) return false;
            return DebugGrassEdge ?? R(8610, day, 861) < GrassEdgeShare;
        }

        /// <summary>Where the small everyday groups (chatting pairs, the old, the kids' games) sit tonight: the grass edge or the gathering.</summary>
        Place SmallGroups(DayInfo d) => GrassEdgeEvening(d.day, d.season) ? GrassEdge : gather;

        /// <summary>B83.0: does a church hold the big days here (a town with a church)?</summary>
        public bool ChurchDays { get { Sync(); return era == Era.Town && churchB != null; } }

        /// <summary>B83.0: the church square stands (else a church day falls back to the town square; the going in stays at the door).</summary>
        public bool HasChurchSquare => ChurchDays && sim.Settlement?.ChurchSquare() != null;

        /// <summary>B83.0/c/d: where a church day's outdoor part (the long table, the dance, the waiting rows) is held: the church square,
        /// else the town square; outside a town with a church, the gathering as built.</summary>
        public Place ChurchDayPlace { get { Sync(); return ChurchDays ? (HasChurchSquare ? ChurchSquarePlace : gather) : gather; } }

        /// <summary>B83.0: the spot each gathering kind picks today (the cheat "Gather: show the spot", for the tester): the evening, the
        /// small groups, the festival, a ritual, a wedding.</summary>
        public (Place evening, Place small, Place festival, Place ritual, Place wedding) GatherSpots(long day)
        {
            Sync();
            var season = SeasonOn(day);
            var small = GrassEdgeEvening(day, season) ? GrassEdge : gather;
            var church = ChurchDayPlace;
            return (gather, small, gather, church, ChurchDays ? church : gather.IsNone ? fire : gather);
        }
    }
}
