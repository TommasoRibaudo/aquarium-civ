# 28. More ways the Keeper and the people meet (#54)

Research for the owner, 2026-12-04. Docs only: no code, no issues. **[V]** read in a source with a link below; **[K]** a
reference game as I know it, not re-checked; **[code]** read in the repo today; **[est]** my guess, to tune in play.

## Summary

- **Issue #54** (the owner, 2026-10-29: "we should think of more and more interactions for the future") asks for ways
  the player and the people meet beyond care, shaping and the evening talk, inside the pillars (Keeper not King, no
  guilt, the glass is the interface).
- **Two interactions are already half built.** The life planner has reactions for **a finger held on the glass**
  (decided 2026-10-29: people look up, kids creep in, jump and point, by belief stage) and for **tapping a person**
  (they look up, then wave). No input raises either one today: `KeeperGesture.HoldFinger` and `KeeperGesture.TapPerson`
  are never sent from `View/` or `UI/` [code]. Wiring them is the cheapest win in this doc.
- **What makes these moments feel good in other games** comes down to four things: the creature **answers the touch
  at once** (Creatures, Black & White, Tiny Glade's sheep); **it gives something back that you keep** (Neko Atsume's
  mementos, Pikmin Bloom's postcards, Finch's evening stories); **you join in, you don't command** (Ooblets' dances,
  Spore's sing and pose); and **the world changes because you were there** (Fable's villagers, From Dust's tribe).
  The warnings: Godus (tapping for belief became a chore), Tamagotchi (care framed as guilt), and Reus (too much
  help turns the people greedy).
- **18 ideas, ranked.** **Top 5:** (1) wire the held finger, with kids following a finger that slides along the
  glass; (2) a tap on a person makes them look up and wave, and the pinned person greets you first; (3) the people
  leave small gifts at the glass that go onto the shelf (Neko Atsume's mementos); (4) the Keeper joins a festival by
  knocking the drum beat on the glass; (5) the Keeper's flowers on a grave, and a finger on the glass during the last
  evening (this follows the owner's direction to lean on ageing and death).
- **Not proposed again** (decided against before): wishes (#292), knock-back and the Lens (#718), relics as gifts from
  the sky (replaced by P10), the Keeper's Lamp and outcrop as tools (keepers-hands §8.4), choices that change the
  economy (research 21), anything that says what the glass is outright.

## 1. What exists today

### 1.1 What the Keeper does, by hand

| Interaction | What the people do | Where | Status |
|---|---|---|---|
| **Wipe the glass** (the cloth) | Stage 1: they look up warily; stage 2+: look up; a full clean draws a few to the glass | `CareView.cs:872`, `:994`; `LifePlanner.Glass.cs` | Built |
| **Mist** (the mister) | Faces up in the mist, a kid plays in it; puddles kids splash in; "the sky wept" | `EcoMistView.cs:284`, `PuddleLife.cs` | Built |
| **Plant the seed / bushes / trees** | People near look over (the Rain reaction) | `SeedPlaceView.cs:131` | Built |
| **Tweezers, spade** (pluck) | The Prune reaction near the spot | `CareView.cs:719`, `LandscapeToolView.cs:132` | Built |
| **Place life** (the jar) | A grown-up points, a kid runs over and cheers, others watch; wolves: everyone stands still | `LifeArrivalView.cs:918-929` | Built |
| **Knock** (tap the glass, with a sound) | By stage: wary look, flinch, peek (camp); kids laugh and point (village); look up (town). Kids by the offering basket jump. Wolves within 2 u melt into the trees | `GlassVoice.cs:328`, `LifePlanner.Glass.cs:542`, B21.c, B54.u | Built. Nobody knocks back (#718) |
| **Tap bare land** | A ripple on the ground | `GlassVoice.Ripple` | Built |
| **Tap a person** | Opens their card (family, friends, story), arcs to their ties; rename a notable; pin one | `PersonCardView*.cs` | Built. **The look-up-and-wave reaction is in the planner, but no input sends it** |
| **Hold a finger on clean glass** | Decided 2026-10-29: people under it look up, kids run over, point and jump; stage 3 scholars study and measure it | `LifePlanner.Glass.cs:550` (`StagedReaction`) | **Planner only: no input sends `HoldFinger`** |
| **Camera mode: follow a person** | Nothing: the person doesn't notice | `BoxCamera.cs` | Built |
| **Photo mode** | Nothing | `GameHud.cs` | Built |

### 1.2 What the people do toward the Keeper

| Interaction | Where | Status |
|---|---|---|
| **The return**: a few people wave, kids run to the glass, someone holds up a drying hide or a basket, a pair shows a new building; at night one waves with a lantern | `LifePlanner.Greeting.cs` | Built |
| **The glass by belief stage**: camp a bit scared, village kids press hands to the glass and adults sit facing it at dusk, town the clever argue about "the wall" | `LifePlanner.Glass.cs` | Built |
| **Choices**: big dilemmas and small ones (name the baby, who tells the story tonight, supper, who carries the offering, who sets the first log, the song's name, the pup's keeper); answered by touching a person in the box; "Let them decide" | `SimCore.SmallChoices.cs`, `SimCore.StoryChoices.cs`, `ChoiceSceneView` | Built |
| **Held moments**: weddings, births shown to the glass, a new chief, the era moment (tap the waiting leader), the last evening (only while watched) | `View/Moments/`, `CampLife.LastEvening.cs` | Built |
| **The evening talk**: a long session ends at the fire, one true teaser | `EveningTalkView.cs` | Built |
| **Rituals with the Keeper in them**: the offering basket at the foot of the Keeper's tree; kids wait by it watching the glass; a grown-up looks up at the glass for rain in a dry spell | `CampLife.Rituals.cs`, `CampUse.SkyLook` | Built |
| **Expeditions into the Keeper's house** (P10): postcards, equipment, decorations brought back | research 20 | Planned, after the polish |

So the Keeper today mostly **acts on the land**, and the people **react or ask**. What is thin: touching a *person*
(it only opens a menu), anything the people **give** the Keeper, anything the Keeper **joins**, and any reaction to
being **watched** (follow, photo).

## 2. What other games do

| Game | The interaction | Why it feels good | Lesson for us | Source |
|---|---|---|---|---|
| **Black & White** (2001) | The hand is the whole interface: pick up, throw, draw gestures for miracles; stroke the creature slowly to reward it, flick to slap. The creature learns from it | The hand is *you* in the world; the creature answers each touch and changes over time because of it | A touch on a person should get an answer every time. Avoid the slap: punishment breaks "no guilt" | [Wikipedia](https://en.wikipedia.org/wiki/Black_%26_White_(video_game)), [postmortem](https://gamedeveloper.com/design/postmortem-lionhead-studios-i-black-white-i-), [Salon](https://salon.com/2001/04/10/black_and_white_2) [V] |
| **Populous** (1989) | The papal magnet: drop it and your followers walk to it | One object moves a crowd; you never steer a single person | An indirect pull (a finger the kids run to) fits Keeper-not-King better than an order | [Wikipedia](https://en.wikipedia.org/wiki/Populous_(video_game)) [V] |
| **From Dust** (2011) | The Breath carries soil, water and lava to protect a tribe that walks between totems on its own | You keep them safe by shaping the world, never by commanding them | Already our model (keepers-hands). The people's thanks should show in their own acts | [Wikipedia](https://en.wikipedia.org/wiki/From_Dust), [Engadget interview](https://www.engadget.com/2010/08/19/interview-from-dust-creator-eric-chahi-and-guillaume-bunier-pr/) [V] |
| **Reus** (2013) | Giants shape the land; humans can't be controlled. Too much help too fast makes them greedy | "You can shape their world, but not their will" | Gifts must stay small and non-economic, or they turn into a resource tap | [Steam](https://store.steampowered.com/app/222730/Reus/), [GameSpot](https://www.gamespot.com/reviews/reus-review/1900-6409266/) [V] |
| **The Sandbox of God** | The humans (and rabbits) pray to you; you answer or ignore, and they choose their own path | Prayers make the people feel aware of you | Wishes were rejected (#292); a *thank-you* (after, not before) keeps the warmth without the request | [Steam](https://store.steampowered.com/app/840730) [V] |
| **Godus** (2014) | Sculpt the land; tap bubbles over houses to collect belief | Sculpting was praised as calm and tactile | **Warning:** "clicking hundreds of belief bubbles" became the game. A tap on the people must never be a harvest | [PC Invasion](https://www.pcinvasion.com/?p=65551), [Pocket Gamer](https://www.pocketgamer.com/godus/godus) [V] |
| **Spore** (creature stage) | Befriend other creatures by matching their sing, dance, charm or pose | You win friends by joining in, not by force | A festival the Keeper joins by keeping time is the same idea | [SporeWiki](https://spore.fandom.com/wiki/Creature_Stage) [V] |
| **Creatures** (1996) | The hand cursor: tickle the nose to reward, slap the rear to scold; teach words by showing objects | Intimate: one creature, one hand, it remembers | Touch a single named person, and let the answer depend on who they are (trait, age) | [Wikipedia](https://en.wikipedia.org/wiki/Creatures_(video_game_series)), [THE](https://timeshighereducation.com/node/18643) [V] |
| **Tamagotchi** | Feed, clean, discipline; care mistakes change what it grows into; it can die | Attachment through dependence | **Anti-reference** (decisions 2026-10-28): nothing here may depend on the Keeper or punish absence | [Tamagotchi wiki](https://tamagotchi.fandom.com/wiki/Care), [Wellcome Collection](https://wellcomecollection.org/stories/digital-pets) [V] |
| **Neko Atsume** | Put out food and toys, leave; cats visit while you're away, leave fish, and a regular may leave a **memento** "as a sign of friendship" | Absence is the game; a memento is proof of a relationship, with no use | The closest model for gifts from the people: rare, personal, no use, kept on a shelf | [Wikipedia](https://en.wikipedia.org/wiki/Neko_Atsume), [Quartz](https://qz.com/656505/this-blissfully-addictive-japanese-cat-game-will-help-you-understand-your-cats-in-real-life) [V] |
| **Viva Piñata** | Shape the garden; wild piñatas visit when their wants are met, then move in and court | Each arrival is a reaction to something you did | Already our placed-life loop | [Wikipedia](https://en.wikipedia.org/wiki/Viva_Pi%C3%B1ata_(video_game)) [V] |
| **Pikmin** | The whistle calls them, a throw sends them; the whistle's circle grows the longer you hold | A hold that grows is readable and satisfying | A held finger can grow its pull (more kids come the longer you hold) | [Pikipedia: Whistle](https://www.pikminwiki.com/Whistle) [V] |
| **Pikmin Bloom** | Pikmin come back from expeditions with **postcards** of a nearby place | The thing brought back is the story of the trip | Already P10's plan (research 20). A small version for the camp: a kid's thing left at the glass | [Pikipedia: Postcard](https://pikminwiki.com/Postcard) [V] |
| **The Sims** | Watch and direct; Sims talk in Simlish, react to each other; wants and fears come from personality | Watching a person's small day is enough to care | Our follow camera is the same pleasure; the person could notice being watched | [Sims community guide](https://simscommunity.info/2022/07/27/guide-to-wants-and-fears-in-the-sims-4/) [V] |
| **Kingdom** (2015) | The monarch's only verb is dropping coins: to vagrants, builders, walls | One verb, everything contextual, no UI | Keep the verbs few; let the *place* decide what a touch means | [PC Gamer](https://pcgamer.com/kingdom-review), [Kotaku](https://kotaku.com/kingdom-strips-strategy-games-to-the-bone-1738153839) [V] |
| **Townscaper** | Click to place, the algorithm decorates; "a toy", no goal | "When you can win, you play to win" | Interactions here should be toys too: no score, no reward economy | [PC Gamer](https://pcgamer.com/townscapers-developer-on-how-its-radically-casual-design-is-inspiring-a-new-wave-of-low-stress-builders-to-adapt-the-blueprint), [Bloomberg](https://www.bloomberg.com/news/articles/2020-07-24/the-video-game-where-you-build-an-empty-town) [V] |
| **Tiny Glade** | You can pet the sheep; pet long enough and a bird lands on its back; a sheep floats down under an umbrella when you dig under it | Small hidden answers to idle touches; you find them yourself | The best model for cheap delights: a long hold or an odd touch gets a rare, funny answer | [GamesRadar](https://www.gamesradar.com/tiny-glade-fgs-gamescom-2023), [PC Gamer](https://pcgamer.com/games/sim/tiny-glades-castle-doodling-demo-is-packed-with-delightful-little-reactive-surprises) [V] |
| **Lil Gator Game** | You play pretend with other kids; they set games like tag | The play is the kids' own; you're invited in | Our kids could invite the Keeper's finger into their game (tag along the glass) | [GameGrin interview](https://www.gamegrin.com/articles/developer-interview-lil-gator-game/) [V] |
| **Before We Leave** | A city builder with no war; the Peeps just need a home | Calm stakes; the threat is the world, not people | Confirms our no-fight tone; nothing more to take | [PC Gamer](https://pcgamer.com/before-we-leave-review) [V] |
| **Ant farms** (Ant Farm Simulator and others) | Feed, water, clean; the colony grows even when the app is closed; tap to drop food | A real keeper's acts on a glass box | Feeding the fish in the pond is a real keeper's act we lack | [App Store](https://apps.apple.com/us/app/ant-farm-simulator/id6464483115), [Simple Ant Farm Sim](https://likemygame.itch.io/antfarmsim) [V] |
| **Fable** (series) | Gestures (friendly, rude, playful) change what villagers think; they react with fear, awe or affection | The world holds up a mirror without asking | People could remember the Keeper's habits ("the Keeper who knocks a lot") in what they do | [Game Developer](https://www.gamedeveloper.com/game-platforms/analysis-communicating-character-in-i-fable-ii-i-), [GamesRadar](https://gamesradar.com/faces-of-good-and-evil-in-fable-ii) [V] |
| **WorldBox** | Pick a favourite creature to follow and watch it rise and fall | Following one life in a big world | Our pin and camera mode do this already | [PC Gamer](https://www.pcgamer.com/super-worldbox-impressions) [V] |
| **Ooblets** | Disputes are dance-offs, not fights; fishing became "sea-dangling" | Every verb chosen to be kind | A festival the Keeper joins should be a dance, not a contest | [Escapist](https://escapistmagazine.com/ooblets-revolutionizes-farm-life-sim-rejecting-casual-violence-of-predecessors), [Ooblets blog](https://ooblets.com/2018/06/the-secret-ooblets-feature-weve-been-working-on) [V] |
| **Unpacking** | The story is told only through a person's things, no words | Objects carry a whole life | A person's gifts, and what they leave behind, can tell their story on the shelf | [Game Developer, GDC 2022](https://www.gamedeveloper.com/gdc2022/gdc-2022-unpacking-a-narrative-through-1-000-household-items) [V] |
| **Spore, Sims, Fable** influence in short | The god-game lineage (Molyneux, Bullfrog, Lionhead) keeps returning to one idea: the people **see** you and change because of you | — | Our belief stages are this idea; every new interaction should read differently in camp, village and town | — |

### 2.1 Mobile check-in rituals

| App | The ritual | Why it works | Source |
|---|---|---|---|
| **Neko Atsume** | Open, see who visited, collect fish, refill food, leave | Short, nothing lost by being away | [Wikipedia](https://en.wikipedia.org/wiki/Neko_Atsume) [V] |
| **Finch** | Morning check-in sends the pet exploring; in the evening it comes back and shares stories | A two-part day: send off, hear back | [App Store](https://apps.apple.com/app/1528595748) [V] |
| **Cozy Grove** | A small piece of story per day, about 20 minutes; skipping days costs nothing | Pacing framed as a gift, not a gate | [Vice](https://www.vice.com/en/article/bvx9vw/cozy-grove-is-ok-telling-players-to-log-off-its-delightful), [Game Developer](https://www.gamedeveloper.com/design/q-a-designing-for-empathy-in-wholesome-life-sim-i-cozy-grove-i-) [V] |
| **Cats & Soup** | Cats cook while you're away; you feed them, dress them, take photos | Dressing and photographing the creatures is the play | [App Store](https://apps.apple.com/us/app/id1581431235) [V] |
| **Pikmin Bloom** | Pikmin return with postcards from places | The return brings a keepsake | [Pikipedia](https://pikminwiki.com/Postcard) [V] |

Our check-in already has the return wave, one moment, one choice and the evening talk. What these apps add:
**a keepsake on return** (Neko Atsume, Pikmin Bloom), **a "see you" on leaving** that the creature does (Finch), and
**posing for a photo** (Cats & Soup).

## 3. Rules every idea here keeps

1. **A touch always gets an answer**, within a frame or two (practices §4), and the answer differs by belief stage
   (scared, playful, studious).
2. **No harvest.** Nothing the people do toward the Keeper produces a resource, a currency or a bonus (Godus, Reus;
   research 21: no choice changes the economy).
3. **Never asked for, never owed.** The people don't request things (#292); they thank, show, invite. Nothing waits on
   the Keeper or fades if ignored (pillar 4, Tamagotchi).
4. **The glass is never named** by the people (only P10's first explorer says "glass"). They read the Keeper as sky,
   weather and wonder.
5. **People use everything** (§15): any new thing (a gift, a flower, a mark) ships with a work or life use and a cheat.
6. **One finger is the camera** (2026-11-11): a new gesture must not fight the pan. A still press, a tap, a tool in
   hand, or a press on a person are free; a drag is not.

## 4. Ideas, ranked

Size: **S** about a day of agent work with tests, **M** a few days, **L** a week or more [est]. Fit: how well it keeps
the pillars and the rules in §3 (★★★ best).

| # | Idea | What happens | Size | Fit | Reuses |
|---|---|---|---|---|---|
| 1 | **Wire the held finger** | A still press (no tool, no pan, about 0.5 s [est]) on clean glass sends `HoldFinger` at that spot. Camp: grown-ups look up warily, kids creep in, hop back, then jump and point. Village: kids race to stand under it. Town: a scholar comes with a notebook, later a measuring rod. They scatter when you lift. Decided 2026-10-29 and never wired | S | ★★★ | `LifePlanner.StagedReaction` (HoldFinger), `ReactAt`, the knock's input path in `GlassVoice` |
| 2 | **Kids follow a sliding finger** (Populous's magnet, Lil Gator's tag) | After a held finger, sliding it slowly along the bottom of the glass pulls the kids along it; a fast drag is still a pan. Village and town only (stage 2 is "play with it") | M | ★★★ | #1, `KidPlayDirector` (tag, chase), `CampLife` walk plans |
| 3 | **A tap on a person: they look up and wave** | Opening a person's card also sends `TapPerson`: they stop, look up, then wave (a kid waves both arms, an elder raises a hand, a shy trait half-hides). Already in the planner, never sent | S | ★★★ | `LifePlanner.Scenes` (TapPerson), `PersonCardView.WorldTap` |
| 4 | **The pinned person knows you** | The pinned notable is first in the return greeting, looks up at the glass more often, and in the village and town leaves a small mark at their door facing the glass (a ribbon, a carved bird) | S | ★★★ | `LifePlanner.Greeting`, the pin (`SimState.pinnedNotableId`), B57.d door extras |
| 5 | **Gifts at the glass (mementos)** | After a good moment the Keeper saw (a birth, a wedding, the first fish), now and then a kid lays a small thing at the foot of the front glass: a pebble ring, a flower, a carved bird, a feather. A tap takes it: it lifts off and goes to the **shelf** beside the box (Neko Atsume's mementos) with the giver's name. Rare (one a few days [est]), no use, never asked for. Kids check later that it's gone and grin | M | ★★★ | Offering basket (B54.u, B75), `ShelfProps`, the book, `KitPlace` for the shelf spot |
| 6 | **Join the festival: knock the beat** (Spore, Ooblets) | During a festival or a ritual dance, knocks that land on the drum's beat make the dancers jump higher and the ring spin faster; three in a row and the whole ring looks up and cheers. Off the beat: a normal knock. No score | M | ★★★ | Festival (`FestivalDressing`, B-dance), the knock, `MusicDirector` beat, `TapGesture` |
| 7 | **Flowers on a grave** | With the seed pouch (town) or a bush (earlier), a tap on a grave, the name stone or a charm grows wildflowers there by morning; family members come to look, sit a while, a kid picks one for the person's partner. Leans on the ageing direction (#777) | M | ★★★ | Seed pouch / bush tools, the name stone and charms (B54), the quiet visit to the Keeper's tree |
| 8 | **A finger during the last evening** | While the last evening plays, a held finger near the family makes the elder look up for a long moment and lift a hand; the caption is unchanged. Only once per evening | S (after #1) | ★★★ | #1, `CampLife.LastEvening` (B82) |
| 9 | **Rainbow in the mist** | A mist held with the sun low behind it shows a small rainbow for a few seconds; the people point, kids run to its end and find nothing, laugh | S | ★★★ | `EcoMistView`, `DayLightDriver`, the Sighting reaction |
| 10 | **Snow from the mister in winter** | In winter the mist falls as a light flurry; kids catch flakes and start a snowball fight under it; grown-ups pull their cloaks close | S | ★★ | Mister, `SeasonLook`, the snowball play (signed off 2026-11-06) |
| 11 | **Feed the fish** (a real keeper's act) | A new kit use over the pond: a pinch of flakes; the fish rise and ring the spot, ducks paddle over, kids on the bank lean out and point, a fisher sighs. Never needed: the fish never go hungry | M | ★★ | `FishSchool`, `PondLife`, the duck view, the kit rail. Risk: one more tool (practices §9) |
| 12 | **Posing for a photo** (Cats & Soup) | In photo mode, after the camera is still for 2 s, people nearby notice: a family lines up, a kid pulls a face, a couple leans in. The photo can be kept on the person's card | M | ★★ | Photo mode, `LifePlanner.Greeting` cast rules, `PersonCardView` Story tab |
| 13 | **Watched for a day** | Following a person in camera mode for a full view day: at dusk they stop, look up at the glass and wave before going in; their card's story gets "The Keeper watched {name}'s day" once a year at most | S | ★★ | Camera follow, the greeting's wave, person card timeline |
| 14 | **Drawing in the condensation** | On a humid morning (droplets on the glass, keepers-hands §5.1) a still finger that drags leaves a line in the fog until it clears. A shape drawn above the people (a circle, a heart) is copied: kids scratch it in the dirt, in the village it is painted on a door, in the town a scholar draws it in a notebook. Never stated what it means | L | ★★ | Grime and droplet mask, the cloth's wipe path, B57.d door marks. Gesture risk: needs the cloth or a mode, since a drag pans |
| 15 | **Thank-you signs** (Sandbox of God, without the prayer) | After a big Keeper act (the first pond, a placed species arriving, a forest grown), the people lay stones in a big ring or spiral on open ground facing the glass, seen best from above. It stays a season, kids hop along it | M | ★★ | Placed-life arrival, `CampLife.Land`, ground decals |
| 16 | **Name a place** | A small choice: two people offer names for the pond or the hill ("Still Water" or "Frog Pond"); the name then shows in captions and the book | S | ★★ | Small-choice machinery (`SmallChoices`), `ContentRules`. Listed for E1 in 2026-10-29, never tested |
| 17 | **A gust over the open top** (From Dust's breath) | A two-finger flick across the top of the box sends a gust: washing flaps, mill sails spin, dandelion fluff drifts, kids chase their hats. Town: kites | L | ★ | `WindView`, `LaundryLines`. Two fingers already move the camera: a real gesture clash |
| 18 | **The people remember the Keeper's habits** (Fable's mirror) | Over a box, the people's glass behaviour drifts with what the Keeper does most: a Keeper who knocks a lot gets kids who knock on things; one who mists a lot gets a rain dance at dry spells; one who watches people gets more waves | L | ★★ | Belief stages, counters on gestures, research 14 §2.6's "Keeper's character" (not decided) |

### 4.1 Left out, and why

| Idea | Why not |
|---|---|
| People ask the Keeper for things (prayers, wishes) | Wishes were dropped (#292); a request makes the Keeper owe something |
| A scholar taps back | Removed in #718 |
| Gifts that are resources (food, wood, a stone) | "Giving resources isn't tending" (keepers-hands §8.4); Reus's greed and Godus's harvest |
| Petting or slapping a person (Black & White, Creatures) | A slap is punishment; petting a tiny peg doll reads oddly at phone size. #3 is the kind version |
| A Keeper's hand or tool model in view | "Only effects" (2026-11-02) |
| Daily streaks or log-in gifts | Pillars 4 and 6 |
| Notes or letters the Keeper writes | The people are wordless (research 12) and the glass is never explained; #14 is the wordless version |

## 5. Top five

1. **#1 + #8: the held finger, wired** (S). Decided by the owner in 2026-10-29 and already written in the planner; only the
   input and a cheat are missing. It is the most direct answer to "gestures the people answer", it reads through all
   three belief stages, and #8 gives the last evening a quiet way for the Keeper to be there.
2. **#3 + #4: a tap on a person gets a wave, and the pinned person knows you** (S). Today a tap on a person is a menu.
   With this the touch is answered first (Creatures, Black & White), and pinning someone starts to mean something to
   them, not only to the camera.
3. **#5: gifts at the glass** (M). The one thing missing from the relationship: the people giving something back
   that the Keeper keeps. Neko Atsume shows a rare gift with no use is enough. It fills the shelf before P10's
   decorations, and each gift carries a name, so it supports the ageing direction too (a gift from someone long gone).
4. **#6: knock the festival beat** (M). The only idea where the Keeper **joins** instead of acting on the box. It
   reuses the knock everyone already knows and the festival that already plays.
5. **#7: flowers on a grave** (M). Fits the owner's 2026-11-25 direction (watching people age and die) and gives
   the family a new visit to watch (people use everything).

Cheap extras worth folding in when someone is in that code: **#9 rainbow** and **#10 winter snow** (each S).

Suggested order: #1 (with #8) → #3 + #4 → #5 → #6 → #7. #2 after #1 has been played on a phone.

## 6. Open questions for the owner

1. **The held finger with one-finger pan.** A still press of about 0.5 s with no movement is free today (only the
   Moments rail uses a still press, to hurry). Is a still press on the box the right gesture, or should it need the
   cloth in hand?
2. **Should a tap on a person always wave, or only the first tap of a visit?** Waving every time can feel like a
   button; once a visit keeps it a greeting [my pick: once a visit per person].
3. **Gifts (#5): how rare?** One every few real days [est] keeps them special. Should they also come after a
   death (a thing the person made, left by their family)?
4. **Where gifts are kept:** on the shelf beside the box (seen when zoomed out), in the book, or both?
5. **Festival beat (#6):** is a knock on the beat a fun toy, or does it ask too much timing of a calm game? A
   looser version: any three knocks during the dance make the ring cheer.
6. **Feeding the fish (#11):** a real keeper's act, but one more tool on the rail. Worth it, or leave the fish alone?
7. **The Keeper's habits (#18):** this is research 14 §2.6's "Keeper's character", never decided. Do you want the
   people to change with how you play?

## Sources

- Black & White: [Wikipedia](https://en.wikipedia.org/wiki/Black_%26_White_(video_game)), [Game Developer postmortem](https://gamedeveloper.com/design/postmortem-lionhead-studios-i-black-white-i-), [Salon](https://salon.com/2001/04/10/black_and_white_2)
- Populous: [Wikipedia](https://en.wikipedia.org/wiki/Populous_(video_game))
- From Dust: [Wikipedia](https://en.wikipedia.org/wiki/From_Dust), [Engadget interview](https://www.engadget.com/2010/08/19/interview-from-dust-creator-eric-chahi-and-guillaume-bunier-pr/)
- Reus: [Steam](https://store.steampowered.com/app/222730/Reus/), [GameSpot](https://www.gamespot.com/reviews/reus-review/1900-6409266/)
- The Sandbox of God: [Steam](https://store.steampowered.com/app/840730)
- Godus: [PC Invasion](https://www.pcinvasion.com/?p=65551), [Pocket Gamer](https://www.pocketgamer.com/godus/godus)
- Spore: [SporeWiki, Creature Stage](https://spore.fandom.com/wiki/Creature_Stage)
- Creatures: [Wikipedia](https://en.wikipedia.org/wiki/Creatures_(video_game_series)), [Times Higher Education](https://timeshighereducation.com/node/18643)
- Tamagotchi: [Tamagotchi wiki, Care](https://tamagotchi.fandom.com/wiki/Care), [Wellcome Collection](https://wellcomecollection.org/stories/digital-pets)
- Neko Atsume: [Wikipedia](https://en.wikipedia.org/wiki/Neko_Atsume), [Quartz](https://qz.com/656505/this-blissfully-addictive-japanese-cat-game-will-help-you-understand-your-cats-in-real-life)
- Viva Piñata: [Wikipedia](https://en.wikipedia.org/wiki/Viva_Pi%C3%B1ata_(video_game))
- Pikmin: [Pikipedia, Whistle](https://www.pikminwiki.com/Whistle); Pikmin Bloom: [Pikipedia, Postcard](https://pikminwiki.com/Postcard)
- The Sims: [Sims Community, wants and fears](https://simscommunity.info/2022/07/27/guide-to-wants-and-fears-in-the-sims-4/)
- Kingdom: [PC Gamer review](https://pcgamer.com/kingdom-review), [Kotaku](https://kotaku.com/kingdom-strips-strategy-games-to-the-bone-1738153839)
- Townscaper: [PC Gamer](https://pcgamer.com/townscapers-developer-on-how-its-radically-casual-design-is-inspiring-a-new-wave-of-low-stress-builders-to-adapt-the-blueprint), [Bloomberg](https://www.bloomberg.com/news/articles/2020-07-24/the-video-game-where-you-build-an-empty-town)
- Tiny Glade: [GamesRadar](https://www.gamesradar.com/tiny-glade-fgs-gamescom-2023), [PC Gamer](https://pcgamer.com/games/sim/tiny-glades-castle-doodling-demo-is-packed-with-delightful-little-reactive-surprises), [80.lv interview](https://80.lv/articles/exclusive-tiny-glade-developers-discuss-bevy-proceduralism-publishers-cozy-games)
- Lil Gator Game: [GameGrin interview](https://www.gamegrin.com/articles/developer-interview-lil-gator-game/)
- Before We Leave: [PC Gamer](https://pcgamer.com/before-we-leave-review)
- Ant farms: [Ant Farm Simulator, App Store](https://apps.apple.com/us/app/ant-farm-simulator/id6464483115), [Simple Ant Farm Sim](https://likemygame.itch.io/antfarmsim)
- Fable: [Game Developer](https://www.gamedeveloper.com/game-platforms/analysis-communicating-character-in-i-fable-ii-i-), [GamesRadar](https://gamesradar.com/faces-of-good-and-evil-in-fable-ii)
- WorldBox: [PC Gamer](https://www.pcgamer.com/super-worldbox-impressions)
- Ooblets: [Escapist](https://escapistmagazine.com/ooblets-revolutionizes-farm-life-sim-rejecting-casual-violence-of-predecessors), [Ooblets blog](https://ooblets.com/2018/06/the-secret-ooblets-feature-weve-been-working-on)
- Unpacking: [Game Developer, GDC 2022](https://www.gamedeveloper.com/gdc2022/gdc-2022-unpacking-a-narrative-through-1-000-household-items)
- Finch: [App Store](https://apps.apple.com/app/1528595748); Cozy Grove: [Vice](https://www.vice.com/en/article/bvx9vw/cozy-grove-is-ok-telling-players-to-log-off-its-delightful), [Game Developer](https://www.gamedeveloper.com/design/q-a-designing-for-empathy-in-wholesome-life-sim-i-cozy-grove-i-); Cats & Soup: [App Store](https://apps.apple.com/us/app/id1581431235)
- Repo: `decisions.md` (2026-10-29 Life in the box, #53; 2026-11-02 kit; 2026-11-10 #292; 2026-11-14 research 21; 2026-11-25 ageing direction), `design/keepers-hands.md`, `design/life-in-the-box.md` §8, research 12, 14, 16, 20; code `Life/LifeTypes.cs:214`, `Life/LifePlanner.Glass.cs:534-562`, `Life/LifePlanner.Scenes.cs:337-447`, `Life/LifePlanner.Greeting.cs`, `View/GlassVoice.cs`, `View/PersonCardView.cs`
- Not verified: how Tiny Glade's sheep reactions were designed (no developer quote found); the Kingdom coin rules beyond reviews; anything about hugging in Lil Gator Game; Townscaper has no people, so it is cited only for its "toy" stance.
