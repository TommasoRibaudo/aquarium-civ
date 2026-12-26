using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;

namespace AquariumCiv.View.ShowMe
{
    /// <summary>Why the people are talking about the town (#181).</summary>
    public enum WantCase { FoodLow, Crowded, Wood, People, Content }

    /// <summary>One want line that is true now: the case, the building it names (null for food and content), its text.</summary>
    public sealed class WantLine
    {
        public WantCase kind;
        public string building;
        public string text;
        /// <summary>Which wording of the case this is (for the bubble's key).</summary>
        public int variant;
    }

    /// <summary>
    /// More of the people's own words (#120, #181, #191): lines said by someone with a trait, lines about what the town wants
    /// to build and lacks, and the thanks of someone whose wish was given. Same rules as the rest of <see cref="PeopleVoice"/>:
    /// warm, a bit comic, never blame, only what the belief stage may say, the era's own words ("camp", "village", "town").
    /// </summary>
    public static partial class PeopleVoice
    {
        // ======================================================================================== trait lines (#120)

        /// <summary>A first-person line for anyone with a trait, by belief stage. The key is stable: it's what is remembered as said.</summary>
        public sealed class TraitLine
        {
            public string id, trait, text;
            public int stage;
            /// <summary>#719: the thing the line needs in the box ("dog", "market"), or null; <see cref="without"/> is said instead when
            /// it is missing (null: the line is not said).</summary>
            public string needs, without;
            /// <summary>#1014 (B8): who says it besides the trait (at the fire, at the market, at work...); null = any grown-up with the trait.</summary>
            public Who who;
            /// <summary>The labels in full: the line's own and the trait.</summary>
            public Who Labels => (who ?? Who.Grown).WithTrait(trait);
        }

        static TraitLine T(int stage, string trait, string id, string text, string needs = null, string without = null, Who who = null) =>
            new TraitLine { stage = stage, trait = trait, id = id, text = text, needs = needs, without = without, who = who };
        static TraitLine T(int stage, string trait, string id, string text, Who who) => T(stage, trait, id, text, null, null, who);

        // #1014: the trait lines' own labels (what the line is about is what the speaker is doing, or where they are)
        static Who AtFire => Who.At(PlaceKind.Fire);
        static Who Talking => new Who { grown = true, together = true };
        static Who AtWork => new Who { grown = true, doing = WorkKinds };
        static readonly ActivityKind[] WorkKinds = Enum.GetValues(typeof(ActivityKind)).Cast<ActivityKind>().Where(k => ActivityInfo.GroupOf(k) == ActivityGroup.Work).ToArray();

        /// <summary>#719: the line as it can be said in this box now (its thing filled in, or its other wording), or null.</summary>
        public static string TraitText(SimCore sim, TraitLine l)
        {
            switch (l.needs)
            {
                case null: return l.text;
                case "dog": var dog = sim.GrownDogName; return string.IsNullOrEmpty(dog) ? l.without : l.text.Replace("{dog}", dog);
                case "market": return sim.Count(BuildingType.Market) > 0 ? l.text : l.without;
                default: return null;
            }
        }

        /// <summary>Three stages, one line per trait each. Stage 1 knows the sky and the Bright One, stage 2 the Keeper and the
        /// window, stage 3 the scholars and the wall; none says "glass" (the scholars aren't there yet in the early half).</summary>
        public static readonly IReadOnlyList<TraitLine> TraitLines = new List<TraitLine>
        {
            T(1, "the stubborn", "stubborn1", "I said the berries were east. They were east. Eventually."),
            T(1, "the dreamer", "dreamer1", "The clouds made a hand again. Nobody believes me. Fine."),
            T(1, "the kind", "kind1", "I left a bowl out for the sky. In case it's hungry."),
            T(1, "the loud", "loud1", "Has anyone seen my spoon? ...Never mind. It's in my hand.", who: Who.Doing(Who.Food)),
            T(1, "the clever", "clever1", "I've counted the steps to the edge of the sky. Don't ask. It's a lot."),
            T(1, "the lazy", "lazy1", "I'd help, but someone has to watch the fire. It's a lot of watching.", who: AtFire),
            T(1, "the brave", "brave1", "I'll go first. Somebody remember that I went first."),
            T(1, "the gossip", "gossip1", "I heard the Bright One tidied the sky last night. Ask me who told me.", who: Talking),
            T(1, "the gardener", "gardener1", "Talked to the roots again. They're listening. Slowly.", who: Who.Doing(Who.Farming)),
            T(1, "the grump", "grump1", "Nothing wrong with the weather. I just like to mention it."),
            T(1, "the singer", "singer1", "I've got a song about the big sky. It's mostly chorus."),
            T(1, "the tinkerer", "tinkerer1", "I made the stick pointier. It's a start.", who: AtWork),
            T(1, "the worrier", "worrier1", "What if the sky leans? I'm only asking."),
            T(1, "the joker", "joker1", "I told the fire a joke. It crackled. I'll take it.", who: AtFire),

            T(2, "the stubborn", "stubborn2", "The fence is straight. I checked. The Keeper can check too."),
            T(2, "the dreamer", "dreamer2", "I dreamt the Keeper was humming. I can't remember the tune. I keep trying."),
            T(2, "the kind", "kind2", "I put an extra loaf by the window. For the Keeper, or for whoever."),
            T(2, "the loud", "loud2", "I WAVED AT THE KEEPER. I wasn't shouting. It's just a big wave."),
            T(2, "the clever", "clever2", "I'm timing the Keeper's visits. So far: whenever."),
            T(2, "the lazy", "lazy2", "The Keeper never hurries. I'm taking notes."),
            T(2, "the brave", "brave2", "I looked the Keeper right in the eye. Near the eye."),
            T(2, "the gossip", "gossip2", "They say the Keeper waved at me first. I'm not saying it's true. I'm saying it's true.", who: Talking),
            T(2, "the gardener", "gardener2", "The beans lean toward the window. I think they like the Keeper's light.", who: Who.Doing(Who.Farming)),
            T(2, "the grump", "grump2", "The Keeper looks in and {dog} barks. Neither of them is sorry.", "dog", "The Keeper looks in at supper. Rude, but I don't mind."), // #719 [est]
            T(2, "the singer", "singer2", "I wrote a hymn for the window. It has a part where everyone takes their hats off."),
            T(2, "the tinkerer", "tinkerer2", "I hung a little bell by the window. It rings when the Keeper's near. Or when it's windy."),
            T(2, "the worrier", "worrier2", "What if the Keeper's busy? Right. Busy is fine. Busy is good."),
            T(2, "the joker", "joker2", "I told the Keeper a joke through the window. There was no laugh. It's a tough crowd, and a very big one."),

            T(3, "the stubborn", "stubborn3", "The wall isn't going anywhere. Neither am I. We understand each other."),
            T(3, "the dreamer", "dreamer3", "I think the Keeper's room has a lamp in it. I think I've been there."),
            T(3, "the kind", "kind3", "I took the scholars some soup. They forget to eat when they're measuring.", who: Who.Doing(ActivityKind.Carry, ActivityKind.Serve, ActivityKind.Cook, ActivityKind.Eat)),
            T(3, "the loud", "loud3", "Quiet at the market, they said. I AM quiet. This is quiet.", "market", who: Who.At(Who.Market)), // #719 [est]
            T(3, "the clever", "clever3", "I've measured the wall four ways. It's the same wall every time. Annoyingly."),
            T(3, "the lazy", "lazy3", "Somebody will invent a chair that stands up for you. Not me. Somebody.", who: Who.Doing(Who.Resting)),
            T(3, "the brave", "brave3", "I took the night watch. The lanterns make it easy. Mostly.", who: Who.Doing(ActivityKind.NightRound, ActivityKind.LightLanterns)), // #719 [est]
            T(3, "the gossip", "gossip3", "Word at the market is the Keeper reads. I'm only repeating it.", who: new Who { at = Who.Market, grown = true, together = true }),
            T(3, "the gardener", "gardener3", "I put a pot of flowers on every sill. The Keeper might like flowers. Everyone does."),
            T(3, "the grump", "grump3", "Too many scholars and not enough room by the fire.", who: AtFire),
            T(3, "the singer", "singer3", "The new song's about the glass. And it does NOT rhyme with THAT!!"), // #719 [est]
            T(3, "the tinkerer", "tinkerer3", "I'm building a better ladder. For nothing in particular. Just taller.", who: AtWork),
            T(3, "the worrier", "worrier3", "I check the wall every night. Still a wall. Good."),
            T(3, "the joker", "joker3", "Why did the scholar cross the market? To measure it. That's the whole joke. They really did.", who: Who.At(Who.Market)),
        };

        /// <summary>Trait lines the people can say now (this belief stage): who says each is the alive adult with the trait, lowest id.</summary>
        public static IEnumerable<(TraitLine line, int speakerId)> TraitLinesNow(SimCore sim)
        {
            if (sim == null || !sim.RelicsOn) yield break;
            int stage = sim.BeliefStage;
            foreach (var l in TraitLines)
            {
                if (l.stage != stage) continue;
                var n = sim.State.notables.Where(x => x.alive && x.age >= SimCore.AdultAge && x.trait == l.trait).OrderBy(x => x.id).FirstOrDefault();
                string text = TraitText(sim, l);
                if (n == null || text == null || !Allowed(text, sim)) continue;
                yield return (text == l.text ? l : new TraitLine { stage = l.stage, trait = l.trait, id = l.id, text = text }, n.id);
            }
        }

        // ======================================================================================== what the town wants (#181)

        /// <summary>The era's own noun for the place: camp, village, town.</summary>
        public static string PlaceWord(SimCore sim) => sim.State.era switch { Era.Camp => "camp", Era.Village => "village", _ => "town" };

        /// <summary>What the people call a building in this era, with its article ("the windmill"). Null when they have no word for it.</summary>
        public static string Thing(SimCore sim, string type)
        {
            bool camp = sim.State.era == Era.Camp, town = sim.State.era == Era.Town;
            switch (type)
            {
                case BuildingType.Hut: return town ? "a new house" : sim.EcologyOn && camp ? "another tent" : "another hut";
                case BuildingType.Farm: return camp ? "the new gathering grounds" : "the new field";
                case BuildingType.Lumbermill: return camp ? "the woodpile" : "the lumbermill";
                case BuildingType.Well: return "the well";
                case BuildingType.Windmill: return "the windmill";
                case BuildingType.Market: return "the market";
                case BuildingType.Tavern: return "the tavern";
                case BuildingType.Church: return "the church";
                case BuildingType.Workshop: return "the workshop";
                case BuildingType.Bakery: return "the bakery";
                case BuildingType.Guildhall: return "the guildhall";
                case BuildingType.Shop: return "the new shop";
                default: return null;
            }
        }

        static string UpFirst(string s) => Cap(s);

        /// <summary>The wordings of a case (each with {thing}, {Thing}, {place}, {n} to fill). A few buildings have their own.</summary>
        static string[] WantWordings(SimCore sim, WantCase c, string building)
        {
            bool town = sim.State.era == Era.Town, tent = sim.EcologyOn && sim.State.era == Era.Camp;
            switch (c)
            {
                case WantCase.Wood:
                    switch (building)
                    {
                        case BuildingType.Windmill: return new[] { "The windmill's all drawn out. It only needs every plank we don't have.", "If only we had more wood to start on the windmill." };
                        case BuildingType.Market: return new[] { "The market's chalked out on the ground. The stalls just need planks.", "A market needs stalls and stalls need wood. We have a lot of chalk." };
                        case BuildingType.Tavern: return new[] { "The tavern's name is decided. The roof isn't.", "I've chosen my stool already. The tavern can follow when the wood does." };
                        case BuildingType.Church: return new[] { "The church is planned down to the last beam. We're missing the planks.", "Give the woodcutters a good week and the church goes up." };
                        case BuildingType.Well: return new[] { "I can already taste the water from the new well. It needs wood for the cover first." };
                        case BuildingType.Bakery: return new[] { "The oven's all drawn out. We need wood to build it, and then wood to burn in it." };
                    }
                    return new[]
                    {
                        "{Thing} is all planned. We just don't have the wood for it yet.",
                        "If only we had more wood to start on {thing}.",
                        "I keep pacing out where {thing} will go. The planks keep not turning up.",
                        "Give the woodcutters a good week and we'll have {thing}.",
                    };
                case WantCase.People:
                    return new[]
                    {
                        "{n} more of us and we'll start on {thing}. I'm only saying.",
                        "Once there are enough of us, {thing} goes up. I can already see it.",
                    };
                case WantCase.Crowded:
                    return new[]
                    {
                        "I know everyone's feet by now. We could use another hut.",
                        "Somebody's elbow is in my ear every night. A new hut would be lovely.",
                        "We're a tight bunch. Tighter every spring. A new hut wouldn't hurt.",
                    }.Select(t => town ? t.Replace("hut", "house") : tent ? t.Replace("hut", "tent") : t).ToArray();
                case WantCase.FoodLow:
                    return town
                        ? new[] { "I've started counting the loaves. There aren't many.", "It's a lean week, but we've had worse. Probably.", "The soup's very clear today. You can see the bottom of the pot." }
                        : sim.State.era == Era.Village // #719 [est]: the village counts its grain; the camp still names its berries
                            ? new[] { "I've started counting the grain. There isn't much.", "It's a lean week, but we've had worse. Probably.", "The soup's very clear today. You can see the bottom of the pot." }
                            : new[] { "I've started naming the berries. There aren't many.", "It's a lean week, but we've had worse. Probably.", "The soup's very clear today. You can see the bottom of the pot." };
                default:
                    return new[]
                    {
                        "Best patch of dirt in the whole world. I've seen all of it.",
                        "This {place} is perfect for me!",
                        "The fire's warm, the soup's hot and nobody's lost. Good day.",
                        "Everything I need is a short walk away. Because everything is.",
                    };
            }
        }

        /// <summary>
        /// The want lines that are true now, most pressing first: food running low, the people crowded, a wanted building short
        /// of wood, a building waiting for more people, and, when nothing is missing, a contented line. Each is checked against
        /// the sim now (<see cref="SimCore.NextWant"/>, the same choice <c>TryBuild</c> makes), so nobody asks for a building that's
        /// up or isn't theirs yet. <paramref name="variantSeed"/> picks the wording of each case.
        /// </summary>
        public static IEnumerable<WantLine> WantLines(SimCore sim, int variantSeed = 0)
        {
            if (sim == null || sim.State.population <= 0) yield break;
            var w = sim.NextWant();
            if (w.foodLow) { var l = BuildWant(sim, WantCase.FoodLow, null, w, variantSeed); if (l != null) yield return l; }
            if (w.crowded && w.stop != WantStop.Full) { var l = BuildWant(sim, WantCase.Crowded, BuildingType.Hut, w, variantSeed); if (l != null) yield return l; }
            if (w.building != null && w.stop == WantStop.Wood && w.building != BuildingType.Hut) { var l = BuildWant(sim, WantCase.Wood, w.building, w, variantSeed); if (l != null) yield return l; }
            if (w.building != null && w.stop == WantStop.People) { var l = BuildWant(sim, WantCase.People, w.building, w, variantSeed); if (l != null) yield return l; }
            if (!w.foodLow && !w.crowded && (w.stop == WantStop.People || w.stop == WantStop.Full || w.stop == WantStop.Nothing))
            { var l = BuildWant(sim, WantCase.Content, null, w, variantSeed); if (l != null) yield return l; }
        }

        /// <summary>#1013 (B7): the one line when a trouble said this visit ends, by someone it touched.</summary>
        /// <summary>#1014 (B8): who says a line of the sim's bank (its speaker is the bank's, by role): a line about the stall at the market.</summary>
        public static Who BankWho(int lineNo) => lineNo switch
        {
            31 => Who.At(Who.Market), // "the first stall is mine"
            _ => Who.Anyone,
        };

        /// <summary>#1014 (B8): who says a want line: a trouble's by someone living it (B7), the rest by any grown-up.</summary>
        public static Who WantWho(WantCase c) => c switch
        {
            WantCase.FoodLow => new Who { trouble = WantCase.FoodLow },
            WantCase.Crowded => new Who { trouble = WantCase.Crowded },
            _ => Who.Grown,
        };

        /// <summary>#1014: who says a trouble's solved line: full bowls at a meal; the quiet of their own home, at it.</summary>
        public static Who SolvedWho(WantCase c) => c == WantCase.FoodLow ? Who.Doing(Who.Food) : Who.At(PlaceKind.Home);

        public static string SolvedLine(SimCore sim, WantCase c)
        {
            bool town = sim.State.era == Era.Town, tent = sim.EcologyOn && sim.State.era == Era.Camp;
            switch (c)
            {
                case WantCase.FoodLow:
                    return "Full bowls again. I'd forgotten what that felt like.";
                case WantCase.Crowded:
                    return town ? "A house of our own. It's so quiet I can't sleep." : tent ? "Our own tent. I keep reaching for an elbow that isn't there." : "Our own hut. It's so quiet I can't sleep.";
            }
            return null;
        }

        /// <summary>The want line for one case, only if it is true now (null otherwise): the debug panel asks for each case.</summary>
        public static WantLine WantLineFor(SimCore sim, WantCase c, int variantSeed = 0) =>
            WantLines(sim, variantSeed).FirstOrDefault(l => l.kind == c);

        static WantLine BuildWant(SimCore sim, WantCase c, string building, TownWantInfo w, int seed)
        {
            string thing = building != null ? Thing(sim, building) : null;
            if (building != null && (thing == null || !sim.Allowed(building))) return null; // never a building from a later era
            var wordings = WantWordings(sim, c, building);
            int v = (int)((uint)seed % (uint)wordings.Length);
            string t = wordings[v]
                .Replace("{Thing}", thing == null ? "" : UpFirst(thing)).Replace("{thing}", thing ?? "")
                .Replace("{place}", PlaceWord(sim)).Replace("{n}", NumberWord(Math.Max(1, w.needPop - w.pop)));
            return Allowed(t, sim) ? new WantLine { kind = c, building = building, text = t, variant = v } : null;
        }

        static string NumberWord(int n) => n switch { 1 => "One", 2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", _ => n.ToString() };
    }
}
