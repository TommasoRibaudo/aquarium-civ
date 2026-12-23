using System;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #986 (docs/design/animation-specs.md B93, signed off 2026-12-12): from the village on, the big-pot supper (#589) is eaten at the long
    /// table on the church forecourt and the pot cooks on its stand at the table's head (<see cref="SupperTable"/>). The pot night's eaters
    /// go to <see cref="SupperTablePlace"/> (the view seats them on the benches by slot, the overflow round the foot); the cook works at the
    /// stand that day (<see cref="SupperStandPlace"/>). The table is carried out for the pot supper and the feasts and put away after
    /// (owner 2026-12-13; the view plays it); the stand and the pot stay out. No table (the camp, or nowhere it fits): the supper stays where it was (the fire, the green).
    /// </summary>
    public sealed partial class LifePlanner
    {
        /// <summary>The long table's middle: the pot night's eaters' place (the view seats them by slot).</summary>
        public static readonly Place SupperTablePlace = Place.Land(PlaceKind.SupperTable);
        /// <summary>The cook's spot at the cooking stand.</summary>
        public static readonly Place SupperStandPlace = Place.Land(PlaceKind.SupperTable, 1);

        /// <summary>#986 (B93.c): at the long table the pot night is eaten after the call (CampLife plays it 18.4-18.6 h, after the kids lay
        /// the bowls at 18.0): until <see cref="SupperCallHour"/> they wait on the green (the kids play), then they walk to the table and eat
        /// until <see cref="SupperEatUntil"/> (no earlier than <see cref="SupperEatAtLeast"/>), then the song and the talk at the table.
        /// The camp keeps #589's hours (eating from 17.6 h round the fire).</summary>
        public const float SupperCallHour = 18.45f, SupperEatUntil = 19.25f, SupperEatAtLeast = 19.0f;

        /// <summary>#986 (2026-12-13 Editor run: a moment on the green at 18.5 h pulled the walkers off to watch): the pot supper at the long table
        /// holds the box from the bowls to the end of the talk at the table; nothing staged (a held moment, a story, a hug) starts in it or runs into it.</summary>
        public const float SupperQuietFrom = 18.0f, SupperQuietTo = 19.5f;

        /// <summary>#986: is the village at its pot supper at the long table at <paramref name="at"/>, or would something of
        /// <paramref name="seconds"/> real seconds started then run into it? (A pot night in a box with the table; the camp eats round its fire.)</summary>
        public bool PotSupperOn(ViewTime at, float seconds = 0f)
        {
            if (sim == null || sim.SupperOn(at.day) != SupperPick.Pot || !HasSupperTable) return false;
            var end = LifeClock.Advance(at, Math.Max(0f, seconds));
            float endH = end.day != at.day ? 24f : end.hour;
            return at.hour < SupperQuietTo && endH >= SupperQuietFrom;
        }

        /// <summary>Does this box have its supper table now (a village or a town where it fits)?</summary>
        public bool HasSupperTable => sim != null && sim.State.era != Era.Camp && SupperTable.For(sim, out _); // the sim's era: the snapshot's is Camp until the first plan

        /// <summary>#1101 (B98.7): a fresh supper goes home from the camp's pot in a bowl; a village still carries it in a basket.</summary>
        Prop HomeSupper => era == Era.Camp ? Prop.ScrapBowl : Prop.Basket;

        /// <summary>Where tonight's big-pot supper is eaten (<paramref name="pot"/>: it is a pot night): the long table, else the gathering place.</summary>
        Place SupperAt(bool pot) => pot && HasSupperTable ? SupperTablePlace : gather;

        /// <summary>#986 (owner 2026-12-13: the table is put away): a feast is waiting or playing, so the long table is carried out for it
        /// (with a church or without: <see cref="ChurchDayDue"/> asks for a church's days).</summary>
        public bool FeastDue()
        {
            if (sim?.State.moments == null) return false;
            foreach (var m in sim.State.moments)
                if ((m.state == HeldMomentState.Waiting || m.state == HeldMomentState.Playing) && m.kind == MomentKind.Ritual && sim.RitualOfEntry(m.entryId) == RitualKind.Feast) return true;
            return false;
        }

        /// <summary>The supper table's spot now (the view draws it and seats people from it).</summary>
        public bool SupperTableSpot(out SupperTableSpot spot)
        {
            spot = default;
            return sim != null && sim.State.era != Era.Camp && SupperTable.For(sim, out spot);
        }
    }
}
