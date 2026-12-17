using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;

namespace AquariumCiv.View.ShowMe
{
    /// <summary>#1014 (people-and-narrator B8): a child, a grown-up or an elder.</summary>
    public enum AgeBand { Child, Adult, Elder }

    /// <summary>#1014 (B8 step 1): one person on screen, as the narrator sees them: what they do (a staged moment's step when a moment
    /// has them), where, with whom, the hour, their age, job, role and trait, and the troubles touching them. The director builds these
    /// from the planner and the sim; tests build them by hand.</summary>
    public struct Situation
    {
        public PersonRef who;
        public ActivityKind kind;
        public PlaceKind place;
        public float hour;
        public AgeBand age;
        public string trait, job, role;
        /// <summary>On a walk (moving, or drawn walking).</summary>
        public bool walking;
        /// <summary>Someone awake and still stands with them (a partner in the activity, or a person close by).</summary>
        public bool together;
        /// <summary>One of those with them is their partner, family or friend.</summary>
        public bool withKin;
        /// <summary>A staged moment (a festival, a wedding, a ceremony) has them: <see cref="kind"/> is its step.</summary>
        public bool inScene;
        /// <summary>Drawn but behind a door, or not drawn.</summary>
        public bool indoors;
        /// <summary>The troubles touching them now (B7): a lean time while they gather, shop, eat or carry the basket home; their own
        /// crowded home while they are at it.</summary>
        public bool livingFoodShort, livingCrowded;
        /// <summary>The villager the Keeper pinned.</summary>
        public bool pinned;

        public bool Named => who.IsNotable;
        public bool Asleep => kind is ActivityKind.Sleep or ActivityKind.Nap;
        public bool Working => ActivityInfo.IsBusy(kind);

        public override string ToString() =>
            $"{who} {kind}@{place}{(inScene ? " scene" : "")}{(walking ? " walking" : "")}{(together ? " together" : "")}{(withKin ? "+kin" : "")} {age} {trait} {job} {role}";
    }

    /// <summary>#1014 (B8 step 3): who may say a line. Every set label must be true of the speaker; an empty one says nothing. A trait line
    /// can go to anyone with the trait; a scene's line to the one doing its step.</summary>
    public sealed class Who
    {
        /// <summary>Any of these activities (or a moment's step).</summary>
        public ActivityKind[] doing;
        /// <summary>At any of these places.</summary>
        public PlaceKind[] at;
        public string trait, job, role;
        /// <summary>A staged moment has them.</summary>
        public bool scene;
        /// <summary>A partner, family member or friend is with them.</summary>
        public bool kin;
        /// <summary>Someone is with them (talk, not a thought).</summary>
        public bool together;
        /// <summary>Only at these times of day (null = any).</summary>
        public DayPhase[] when;
        /// <summary>Only this age (null = any).</summary>
        public AgeBand? age;
        /// <summary>A grown-up or an elder: the default for a first-person line about work, the town and the Keeper.</summary>
        public bool grown;
        /// <summary>The trouble that must touch them (B7).</summary>
        public WantCase? trouble;

        public static readonly Who Anyone = new Who();
        public static Who Grown => new Who { grown = true };

        // the labels the line pools share
        public static Who Doing(params ActivityKind[] k) => new Who { doing = k, grown = true };
        public static Who At(params PlaceKind[] p) => new Who { at = p, grown = true };
        public static readonly ActivityKind[] Farming = { ActivityKind.Hoe, ActivityKind.Sow, ActivityKind.Weed, ActivityKind.Harvest, ActivityKind.Gather, ActivityKind.Herd };
        public static readonly ActivityKind[] Resting = { ActivityKind.SitOut, ActivityKind.SitTogether, ActivityKind.Drink };
        public static readonly ActivityKind[] Food = { ActivityKind.Eat, ActivityKind.Cook, ActivityKind.Serve, ActivityKind.Knead };
        public static readonly PlaceKind[] Market = { PlaceKind.Market, PlaceKind.Plaza };

        /// <summary>This line's labels with the trait added (a trait line is anyone's with the trait).</summary>
        public Who WithTrait(string t)
        {
            var w = (Who)MemberwiseClone();
            w.trait = t;
            return w;
        }

        public bool Fits(in Situation s)
        {
            if (doing != null && Array.IndexOf(doing, s.kind) < 0) return false;
            if (at != null && Array.IndexOf(at, s.place) < 0) return false;
            if (trait != null && s.trait != trait) return false;
            if (job != null && s.job != job) return false;
            if (role != null && s.role != role) return false;
            if (scene && !s.inScene) return false;
            if (kin && !s.withKin) return false;
            if (together && !s.together) return false;
            if (when != null && Array.IndexOf(when, LifeClock.PhaseOf(s.hour)) < 0) return false;
            if (age.HasValue && s.age != age.Value) return false;
            if (grown && s.age == AgeBand.Child) return false;
            if (trouble == WantCase.FoodLow && !s.livingFoodShort) return false;
            if (trouble == WantCase.Crowded && !s.livingCrowded) return false;
            return true;
        }

        /// <summary>The labels, for the lifewatch's log and the debug panel ("doing:Dance|Cheer at:Fire trait:the kind").</summary>
        public override string ToString()
        {
            var p = new List<string>();
            if (doing != null) p.Add("doing:" + string.Join("|", doing));
            if (at != null) p.Add("at:" + string.Join("|", at));
            if (trait != null) p.Add("trait:" + trait);
            if (job != null) p.Add("job:" + job);
            if (role != null) p.Add("role:" + role);
            if (scene) p.Add("scene");
            if (kin) p.Add("kin");
            if (together) p.Add("together");
            if (when != null) p.Add("when:" + string.Join("|", when));
            if (age.HasValue) p.Add("age:" + age.Value);
            if (grown) p.Add("grown");
            if (trouble.HasValue) p.Add("trouble:" + trouble.Value);
            return string.Join(" ", p);
        }
    }

    /// <summary>
    /// #1014 (people-and-narrator B8 step 2): who on screen may speak, and in what order. Never someone asleep, indoors or walking alone;
    /// at night only the watch, the tavern and the fire. Then the score: a staged moment's step first, then people together, then someone
    /// working, then someone alone and still; within a score the pinned villager, then the named, then the rest. Pure and deterministic.
    /// </summary>
    public static class Narrator
    {
        /// <summary>The night's places and duties that still talk (the owner, B8): the watch on its round, the tavern, the fire.</summary>
        static readonly ActivityKind[] NightWatch = { ActivityKind.NightRound, ActivityKind.LightLanterns };
        static readonly PlaceKind[] NightPlaces = { PlaceKind.Tavern, PlaceKind.Fire };

        /// <summary>Why <paramref name="s"/> may not speak now, or null.</summary>
        public static string Silent(in Situation s)
        {
            if (s.indoors) return "indoors";
            if (s.Asleep) return "asleep";
            if (s.walking && !s.together && !s.inScene) return "walking alone";
            if (LifeClock.PhaseOf(s.hour) == DayPhase.Night && !s.inScene && Array.IndexOf(NightWatch, s.kind) < 0 && Array.IndexOf(NightPlaces, s.place) < 0)
                return "night";
            return null;
        }

        /// <summary>3 a moment's step, 2 together, 1 working, 0 alone and still.</summary>
        public static int Score(in Situation s) => s.inScene ? 3 : s.together ? 2 : s.Working ? 1 : 0;

        /// <summary>The pinned villager, then the named villagers, then the background ones.</summary>
        static int Standing(in Situation s) => s.pinned ? 0 : s.Named ? 1 : 2;

        /// <summary>The people who may speak, best first. <paramref name="crowdTurn"/>: a background villager may take this line (about one line
        /// in three, the owner); <paramref name="lastSaid"/>: when each person last spoke (real seconds), kept apart by <paramref name="gap"/>;
        /// <paramref name="turn"/> rotates equals so the same few don't always lead.</summary>
        public static List<Situation> Order(IReadOnlyList<Situation> onScreen, bool crowdTurn, IReadOnlyDictionary<int, double> lastSaid, double now, double gap, int turn)
        {
            var l = new List<(Situation s, int score, int standing, uint tie)>();
            foreach (var s in onScreen)
            {
                if (Silent(s) != null) continue;
                if (!s.Named && !crowdTurn) continue;
                if (lastSaid != null && lastSaid.TryGetValue(s.who.Key, out var t) && now - t < gap) continue;
                l.Add((s, Score(s), Standing(s), Mix((uint)s.who.Key, (uint)turn)));
            }
            // the crowd's turn is theirs: a background villager before the named of the same score
            return l.OrderByDescending(x => x.score).ThenBy(x => crowdTurn && x.standing == 2 ? -1 : x.standing).ThenBy(x => x.tie).Select(x => x.s).ToList();
        }

        static uint Mix(uint a, uint b)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u) * 0x85EBCA77u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
            return h;
        }
    }
}
