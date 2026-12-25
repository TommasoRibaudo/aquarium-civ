using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;

namespace AquariumCiv.View.ShowMe
{
    /// <summary>
    /// t1-moments: what the people say while a staged moment plays (visit-loop 2.1; tester run 1: the welcome festival's bubble read
    /// "I'm thinking about getting up. It's going well."). A few short lines per kind, all true in the tank: food, dancing, thanks, a
    /// vow, a baby. The principals say theirs (the couple, the parent, the new chief); the crowd says the rest.
    /// </summary>
    public static partial class PeopleVoice
    {
        /// <summary>#717: what the Keeper's pick says while telling tonight's story, by manner (<see cref="SmallChoices.MannerSlow"/>,
        /// <see cref="SmallChoices.MannerShort"/>). The woodpile line only where the woodpile stands. [est] until the user signs them off.</summary>
        public static List<string> TellerLines(int manner, bool woodpile)
        {
            var l = new List<string>();
            if (manner == SmallChoices.MannerShort)
            {
                if (woodpile) l.Add("So nobody sat on the woodpile again. The end.");
                l.Add("That's the whole story. It's true, too.");
            }
            else
            {
                l.Add("And then the wind said... no, wait. Let me do the wind.");
                l.Add("This next part is the scary part. Come closer.");
            }
            return l;
        }

        /// <summary>#764: the wedding's vow, said when the vows begin and not before (WorldBubbles waits for StagedMoments.VowsBegun).</summary>
        public const string VowLine = "I do. I really do.";

        /// <summary>The lines for a moment of <paramref name="kind"/>: (text, who) where who is -1 for the crowd, else a notable id.
        /// <paramref name="a"/> and <paramref name="b"/> are the moment's principals (the couple; the child and the parent; the new
        /// chief; a ritual's leader). Deterministic order; the caller says each at most once a moment. #721: a ritual's lines are its
        /// own (<paramref name="ritual"/>, <see cref="RitualKind"/>); <paramref name="keeper"/> is how the stage names the Keeper.
        /// All ritual lines are [est] until the user signs them off.</summary>
        public static List<(string text, int speaker)> MomentLines(MomentKind kind, int a, int b, string ritual = null, string keeper = "the Keeper", Era era = Era.Camp) =>
            MomentLinesWho(kind, a, b, ritual, keeper, era).Select(x => (x.text, x.speaker)).ToList();

        /// <summary>#1014 (B8 step 5): the moment's lines with who says each: every one is a member of the moment's; a line of a step (the
        /// dance, the meal) falls to the ones doing that step. A scene is a situation with steps: there is no festival special case.</summary>
        static readonly Who InScene = new Who { scene = true };
        static readonly Who Dancing = new Who { scene = true, doing = new[] { ActivityKind.Dance } };
        static readonly Who Eating = new Who { scene = true, doing = new[] { ActivityKind.Eat } };

        public static List<(string text, int speaker, Who who)> MomentLinesWho(MomentKind kind, int a, int b, string ritual = null, string keeper = "the Keeper", Era era = Era.Camp)
        {
            var l = new MomentList();
            switch (kind)
            {
                case MomentKind.Ritual:
                    // The stand-in staging is the gathering at the fire: lines that need the walk or the bushes wait for the
                    // rituals' own beats ("Not that bush, that bush.", "Don't look back, it's rude.").
                    switch (ritual)
                    {
                        case RitualKind.Berrying:
                            l.Add(("One for the basket, one for me.", -1));
                            l.Add(("Look at my hands!", -1));
                            break;
                        case RitualKind.Woodpile:
                            l.Add(("Pass it along!", -1));
                            l.Add(("Mind your toes.", -1));
                            l.Add(("That one's mine. I'm keeping it.", -1));
                            break;
                        case RitualKind.Feast:
                            l.Add(("Budge up, there's room.", -1));
                            l.Add(("We need one more seat this year.", -1));
                            l.Add(("Who made this? It's good.", -1), Eating);
                            break;
                        case RitualKind.Offering:
                            if (a >= 0) l.Add(($"Gently. It's for {keeper}.", a));
                            l.Add(("Is it empty yet?", -1));
                            break;
                    }
                    break;
                case MomentKind.Festival:
                    l.Add(("Save me a dance!", -1), Dancing);
                    l.Add(("There's plenty. Eat up!", -1), Eating);
                    l.Add((era == Era.Camp ? "Pass the berries, please." : "Pass the bread, please.", -1), Eating); // #719 [est]: the camp has no bread
                    l.Add(("Thank you for the fire.", -1));
                    l.Add(("This stew is the best yet.", -1), Eating);
                    l.Add(("Round again! Round again!", -1), Dancing);
                    break;
                case MomentKind.Wedding:
                    if (a >= 0) l.Add((VowLine, a));
                    l.Add(("Throw the petals!", -1));
                    if (b >= 0) l.Add(("My hands are shaking. Hold them.", b));
                    l.Add(("Look at the two of them!", -1));
                    l.Add(("What a lovely arch.", -1));
                    l.Add(("Dance with us!", -1), Dancing);
                    break;
                case MomentKind.Newborn:
                    if (b >= 0) l.Add(("Look at that face. Look!", b));
                    l.Add(("Welcome, little one!", -1));
                    l.Add(("Ten tiny toes!", -1));
                    if (b >= 0) l.Add(("Hold still. Everyone wants to see you.", b));
                    l.Add(("So small!", -1));
                    break;
                case MomentKind.NewLeader:
                    if (a >= 0) l.Add(("I'll do my best for all of us.", a));
                    l.Add(($"Long live the new {LeaderWord(era)}!", -1)); // #719 [est]: the era's own leader
                    l.Add(($"You'll make a good {LeaderWord(era)}.", -1));
                    break;
            }
            return l.items;
        }

        /// <summary>#1014: the moment's lines as they are added: a line with no step is any member's.</summary>
        sealed class MomentList
        {
            public readonly List<(string text, int speaker, Who who)> items = new();
            public void Add((string text, int speaker) l, Who who = null) => items.Add((l.text, l.speaker, who ?? InScene));
        }

        /// <summary>#719: the leader the era has (camp: chief, village: headman, town: lord).</summary>
        public static string LeaderWord(Era era) => era switch { Era.Village => "headman", Era.Town => "lord", _ => "chief" };
    }
}
