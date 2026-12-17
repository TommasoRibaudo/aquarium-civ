using System;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #1013 (people-and-narrator B7, owner 2026-12-16: "good and poor years"). A village or town lives by its fields: the growing months
    /// (spring to autumn) fill the stores, winter eats them. Each growing year's weather gives a good harvest or, about one year in four
    /// ("a lean winter every few years"), a poor one: the fields fill the stores only to half. A poor summer leaves too little for the
    /// winter, and by late winter the baskets run low; the next good summer refills them. The camp gathers year round, as before.
    /// The year's weather is a hash of the world and the year: no dice off the sim's streams.
    /// </summary>
    public sealed partial class SimCore
    {
        /// <summary>About one growing year in four is poor (the owner's "every few years").</summary>
        public const float PoorYearOdds = 0.25f;
        /// <summary>A poor year's fields fill the stores to half (the owner's example: "the stores are only half full when winter comes").</summary>
        public const float PoorYearStores = 0.5f;

        /// <summary>The farming eras: the stores are the fields' (the camp gathers what it eats as it goes).</summary>
        bool LivesByFields => State.era >= Era.Village;

        /// <summary>The sim month the current growing year started (its spring, calendar month 2); winter belongs to the year before it.</summary>
        public long GrowingYearStart => State.month - ((CalendarMonth - 2 + 12) % 12);

        /// <summary>Is the current growing year a poor one? Its weather, by the world and the year.</summary>
        public bool PoorYear => LivesByFields && Terrain.Hash3(State.seed * 31 + 1013, (int)(GrowingYearStart & 0x7fffffff), 7) < PoorYearOdds;

        /// <summary>What the stores can be filled to this growing year.</summary>
        public float YearStores => PoorYear ? FoodCap * PoorYearStores : FoodCap;

        /// <summary>The month's food in a farming era: the growing months add the fields' surplus up to this year's stores (a poor year never
        /// takes away what is already stored); in winter the fields rest and the town eats from its stores.</summary>
        float FieldsFood(int pop, bool winter, float subsistence, float surplus)
        {
            var s = State;
            if (winter) return Math.Clamp(s.food - pop, 0f, FoodCap);
            float next = s.food + subsistence + surplus - pop;
            return Math.Clamp(Math.Min(next, Math.Max(s.food, YearStores)), 0f, FoodCap);
        }
    }
}
