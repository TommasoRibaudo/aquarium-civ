using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #986 (docs/design/animation-specs.md B93, signed off 2026-12-12): from the village on, the big-pot supper (#589) is eaten at the long
    /// table on the church forecourt and the pot cooks on its stand at the table's head (<see cref="SupperTable"/>). The pot night's eaters
    /// go to <see cref="SupperTablePlace"/> (the view seats them on the benches by slot, the overflow round the foot); the cook works at the
    /// stand that day (<see cref="SupperStandPlace"/>). No table (the camp, or nowhere it fits): the supper stays where it was (the fire, the green).
    /// </summary>
    public sealed partial class LifePlanner
    {
        /// <summary>The long table's middle: the pot night's eaters' place (the view seats them by slot).</summary>
        public static readonly Place SupperTablePlace = Place.Land(PlaceKind.SupperTable);
        /// <summary>The cook's spot at the cooking stand.</summary>
        public static readonly Place SupperStandPlace = Place.Land(PlaceKind.SupperTable, 1);

        /// <summary>Does this box have its supper table now (a village or a town where it fits)?</summary>
        public bool HasSupperTable => era != Era.Camp && sim != null && SupperTable.For(sim, out _);

        /// <summary>Where tonight's big-pot supper is eaten (<paramref name="pot"/>: it is a pot night): the long table, else the gathering place.</summary>
        Place SupperAt(bool pot) => pot && HasSupperTable ? SupperTablePlace : gather;

        /// <summary>The supper table's spot now (the view draws it and seats people from it).</summary>
        public bool SupperTableSpot(out SupperTableSpot spot)
        {
            spot = default;
            return era != Era.Camp && SupperTable.For(sim, out spot);
        }
    }
}
