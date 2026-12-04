# 34. What makes a trip find more: an upgrade, not the party (#451, P10)

Research for the owner, 2026-12-04. Docs and the throwaway lab only: no Unity, no issues. **[est]** = a model number
to tune in play; **[unverified]** = not checked in a source. Follows the owner's call of 2026-12-04 (decisions.md,
"Expedition power: party size is not the driver"): people are plentiful and never lost, so "you're always going to
have the three guys". A full party is no real choice, so it can't be what makes a trip good. The jump has to come from
an upgrade, and the owner asked which one and what research it needs. Builds on [research 20](20-house-expeditions.md),
[30](30-house-map.md), [31](31-item-catalogue.md), [32 §9](32-p10-art-plan.md) (the airship) and
[the Expedition Lab](../design/spikes/expedition-lab.md).

## Summary

- **Party size is now neutral in the lab.** Only the lead's traits and worn gear count on the rolls, plus the pack. The
  bag no longer grows per member, and neither does health. Companions add one flat safety point (a little fewer
  bruises), whatever the size. Health goes from 3 to 4 for everyone, so early returns stay in the 5-15 % band without
  the party's health. A party of 3 now finds what one notable finds (regular completion 87 % with party 1, 2 or 3).
- **Without an upgrade, the party's jump leaves a hole.** Regular completion falls from 87 % to 79 %, and the 2-a-day
  player's from 72 % to 52 %. Light ÷ regular drops to 0.63, under the 0.65 target. The light player is hit hardest:
  their long overnight trips were bag-limited, and the party's bag was what carried them.
- **Other games mostly raise yield in two ways (§1).** A prep choice per trip: food and charms in Tabikaeru, gear and
  stimpaks in Fallout Shelter. And a lasting upgrade to the vehicle or base: ship stars in Egg, Inc., the S.S. Dolphin
  in Pikmin, the Stage Coach in Darkest Dungeon, the Trading Post in Arknights. The game already has the prep choice
  (the pack). **The lasting upgrade is the missing half, and the airship is the obvious place for it.**
- **What the upgrade raises matters more than which one it is.** A bigger bag helps long trips, which are bag-limited,
  so it helps the light player. Better odds (maps, gear, experience) help short trips, which are roll-limited, so they
  help the player who checks in often and push the chore ratio up. In the lab, maps lift the regular player 3 points
  and the light player 1, with chore 1.29-1.33. The hold lifts both by 8-19 points, with chore 1.16.
- **Recommendation: the airship's hold, built in 2 steps by the people from salvage** (§4). Every trip brings home a
  little salvage by the hour out (a scrap of linen, a rubber band, a bit of wicker): 0.3 pieces an hour [est], on the
  hull, not in the bag. Step 1 (3 salvage, built in the village, about day 2.4 for a regular player and day 3.0 for a
  light one) gives a bag of 3. Step 2 (6 salvage, needs the town's yard, about day 4.3 / 4.9) gives a bag of 4, the
  old party's bag. With it the lab is back where the old rule was: regular 87 %, light 71 %, chore 1.16, light ÷
  regular 0.77, and late trips 0.59× early ones (no runaway).
- **The town's bigger airship (B) works nearly as well** (regular 84 %, light 69 %) and costs no system. But it's a
  free era gift with no build to watch and no play in it. It's the fallback if the salvage system is too much for P10.
- **Maps stay as flavour**, not power: a map the people draw and hang in the airship house, which makes the paw mark and
  shut doors readable. As a stat it rewards checking in often. Give it at most a small bonus.

## 1. What drives expedition yield in other games

| Game | What raises a trip's yield | Kind | Does the number of workers matter? | Source |
|---|---|---|---|---|
| **Pikmin** (2001) | Ship parts carried home repair the S.S. Dolphin. After 1, 5, 12 and 29 parts it gets an upgrade that lets it fly to one more area | Vehicle upgrade → unlocks | Pikmin count sets how fast you carry, not what a day can find | [Pikipedia: Pikmin 1](https://www.pikminwiki.com/Pikmin_1), [Ship part](https://www.pikminwiki.com/Ship_part) |
| **Pikmin 4** | Gear and items developed with the lab, Oatchi's learned skills, the player's own planning ("Dandori"). "Players can do more things as they progress" | Gear, companion skill, player skill | Yes (Pikmin count), but planning is the point | [Nintendo, Ask the Developer vol. 10 pt 2](https://www.nintendo.com/whatsnew/ask-the-developer-vol-10-pikmin-4-part-2/), [Pikipedia: Gear](https://www.pikminwiki.com/gear), [Nintendo Life](https://www.nintendolife.com/guides/pikmin-4-all-gear-and-item-upgrades) |
| **Egg, Inc.** (artifact ships) | Ship type, then **stars** earned by launching that ship. Each star adds capacity on short, standard and extended trips (a ship from 86 to 166 at 8 stars). Research upgrades raise capacity and duration for ships launched after them | Vehicle upgrade (experience), research | No crew; ships are the unit | [Egg, Inc. wiki](https://egg-inc.fandom.com/wiki/Fuel_Tank), [TouchTapPlay](https://www.touchtapplay.com/egg-inc-spaceship-guide-how-to-use-the-spaceships-in-egg-inc/) |
| **Tabikaeru / Travel Frog** | What you pack: food sets how far and how long, charms raise luck and souvenirs, tickets pick the region | Consumables, gear, "maps" (tickets) | One frog | [GameSkinny item guide](https://www.gameskinny.com/tips/travel-frog-item-translation-guide/), [Wikipedia](https://en.wikipedia.org/wiki/Travel_Frog) |
| **Fallout Shelter** (wasteland) | Dweller stats (Luck for loot and caps, Endurance to last), weapon and outfit, stimpaks and RadAway. Longer out = better loot and harder enemies | Character, gear, consumables | One dweller a trip; quests take three [mechanics of the three unverified] | [GameSkinny](https://www.gameskinny.com/5qs4s/fallout-shelter-which-stats-are-best-for-exploring-the-wasteland), [gamepressure](https://www.gamepressure.com/falloutshelter/exploration/z47a8d) |
| **Darkest Dungeon** | Hamlet buildings upgraded with heirlooms (loot brought home): the Stage Coach (more recruits a week), Blacksmith, Guild. Provisions bought before each expedition | Base upgrade (paid in finds), consumables | Party of 4 fixed; quality, not count | [segmentnext: building upgrades](https://segmentnext.com/darkest-dungeon-building-upgrades), [provisions](https://segmentnext.com/darkest-dungeon-provisions), [wiki: Expedition](https://darkestdungeon.wiki.gg/wiki/Expedition) |
| **FFXIV retainer ventures** | Retainer level unlocks ventures; gear (item level, Gathering, Perception) raises quantity and the high-quality chance | Gear, character level, unlocks | Each retainer goes alone; more retainers = more ventures, not more per venture | [Consolegameswiki](https://ffxiv.consolegameswiki.com/wiki/Retainer_Venture), [Icy Veins](https://www.icy-veins.com/ffxiv/retainer-ventures-overview) |
| **WoW garrison missions** | Follower level and item level against the mission's, abilities that counter its threats, traits. The success chance shows before you send | Character, gear, knowledge (counters) | Several followers a mission, but counters matter, not raw count | [warcraft.wiki.gg: mission](https://warcraft.wiki.gg/wiki/Garrison_mission), [followers](https://warcraft.wiki.gg/wiki/Garrison_followers) |
| **Genshin Impact** expeditions | Length: 4 h = 1 item, 20 h = 8-12. A few characters cut the time or add rewards in their home region | Duration, character | Several characters, each a separate dispatch | [Pro Game Guides](https://progameguides.com/genshin-impact/genshin-impact-expeditions/), [gamepressure](https://www.gamepressure.com/genshin-impact/expeditions/z0dad7) |
| **Arknights** base | Trading Post level raises the order limit; level 3 lets you choose orders. Operators' base skills raise order rates | Base upgrade, character skill | Operators staff the building; skills matter, not count | [Arknights wiki: Trading Post skills](https://arknights.wiki.gg/wiki/Trading_Post/Base_skills), [AppGamer](https://www.appgamer.com/arknights/strategy-guide/trading-post) |
| **Monster Hunter Rise** Argosy | Up to 3 submarine slots, unlocked by village requests; trade goods priced by rarity | Unlocks (slots) | More buddies = more parallel trips | [Fextralife](https://monsterhunterrise.wiki.fextralife.com/The+Argosy), [iMore](https://www.imore.com/monster-hunter-rise-how-upgrade-argosy-trade-and-get-more-submarine-slots) |
| **Animal Crossing: New Horizons** | Nook Miles buy tickets to mystery islands; upgrading the tent to a house gives a free tour | Currency, base upgrade as a gift | No | [Nookipedia: Nook Miles Ticket](https://nookipedia.com/wiki/Item:Nook_Miles_Ticket_(New_Horizons)), [Nintendo Life](https://www.nintendolife.com/guides/animal-crossing-new-horizons-nook-miles-ticket-mystery-island-tours-how-to-visit-other-islands-and-mystery-island-types-explained) |
| **Ni no Kuni II** kingdom | Facilities upgraded with money and materials; research at a facility gives more from it; caps lifted by the castle's level | Base upgrade, research | Citizens staff it; their traits unlock research | [PlayStation Blog](https://blog.eu.playstation.com/2018/03/06/your-6-step-guide-to-building-a-realm-in-ni-no-kuni-iis-kingdom-builder-mode/), [RPG Site](https://www.rpgsite.net/feature/6960-ni-no-kuni-ii-kingdom-building-management-guide-how-to-create-the-best-kingdom) |
| **Hades** | The House Contractor's renovations (paid in gems and diamonds from runs), some of which change rewards in runs (e.g. Fated Keys); the Mirror for the character | Base upgrade (paid in finds), character | No | [Fextralife: House Contractor](https://hades.wiki.fextralife.com/House+Contractor), [Prima](https://primagames.com/gaming/hades-guide-house-of-hades-house-contractor-upgrades/3) |
| **Neko Atsume** | Better food and goodies draw rarer cats and more gifts | Consumables, placed things | No | [Neko Atsume wiki](https://nekoatsume.fandom.com/wiki/Game_Menu), [iMore](https://www.imore.com/neko-atsume-game-guide-how-collect-all-cats) |

**What this says for us:**
1. **Two levers, not one.** A prep choice per trip (what to pack) and a lasting upgrade (the ship, the base) sit side by
   side in Tabikaeru + Egg, Inc., Darkest Dungeon, Fallout Shelter. Our pack is the prep choice. The lasting upgrade is
   missing.
2. **The vehicle or base is the lasting upgrade, and it's often paid in what the trips bring home.** That's Pikmin's
   parts, Darkest Dungeon's heirlooms, Hades' gems. That loop (trips → material → a better ship → better trips) feels
   good because you can see it: one object grows and you watch it grow.
3. **Where many workers matter, it's as parallel slots, not as more per trip** (MH submarines, FFXIV retainers, Genshin
   characters). Slots are unlocked, not bought, so the number of trips stays countable. We already have it (2 airships
   in the town), and the lab says more slots raise the chore ratio (§3.8 of the lab).
4. **Unlocks feel better than numbers** (Pikmin: each upgrade opens an area). Our rooms already open on time and trips.
   An upgrade that shows on the airship (a longer hull, a wider basket) is the "number" made visible.
5. **Length is the most legible yield lever** (Genshin's table). We keep the 2 / 4.5 / 9 h card, and the hold makes the
   long trip worth its wait.

No design article was found on why upgrading the vehicle beats adding workers [unverified as a general claim]. The case
here rests on this game's rule (people are plentiful) and the lab.

## 2. Candidate upgrades

Each one is judged on the pillars: Keeper not King (the Keeper doesn't order it, the people make it), no guilt, one
choice per visit, 2-5 check-ins a day, people use everything, seen not read.

| # | Upgrade | What it raises | How the player sees it in the tank (people use it) | What choice it gives | Cost | Risk: runaway / chore | Lab |
|---|---|---|---|---|---|---|---|
| A | **The hold**, built in steps from salvage | Bag size (+1 a step) | Shipwrights at the launch frame weave a wider wicker basket, lash on a second deck; kids play in the old basket; the crew load it at launch | Optional: at step 2, the hold or a fitting (row G). Or none: it builds itself | 3 and 6 salvage, picked up by the hour out | Low: bag-capped and the rooms run dry; time-based salvage is fair to the light player | **Modelled, recommended** |
| B | **The town's airship**: the town rebuilds the ship bigger | Bag (+2), health (+1) | A launch scene in the town era: the longer hull of research 32 §9.3, the striped awning | None (an era gift) | None | Low; no build to play | Modelled |
| C | **Maps**: the people draw each room as they explore it | Find chance in that room (up to +3 finds points) | A map on the airship house wall that fills in; the scholars add to it; kids copy it in the dust | None, or which room to map next | Hours spent in the room | **Rewards checking in often**: chore 1.29 (by hour) to 1.33 (by trip); doesn't help the light player | Modelled |
| D | **Explorer experience**: badges or ranks for trips led | Odds and safety for that notable | A badge or a feather on the hat; others ask the veteran | Who to send (the veteran or a new one) | Trips led | Like C, it rewards sending often; it makes one notable the "main" | Not modelled (like C′) |
| E | **More airships / moorings** | Trips in parallel | A second cradle on the launch frame | None | The town | Raises the chore ratio (lab §3.8: 3 airships 1.23, 1 airship 1.00) | Swept in the lab |
| F | **A Keeper's gift** at an era moment (a spool of thread, a reading lamp left by the tank) | Opener or safety, once | The gift by the rim; the people take it in | None | None | No risk; it's a story beat, not a system. Careful with Keeper-not-King: the Keeper leaves it, doesn't command | Not modelled |
| G | **Fittings**: a lantern on the bow (light), a grapnel winch (climb) | Opens the dark and high spots without packing a match or a thread | The lantern lit at launch at night; the winch turned by the crew | The hold or a fitting at step 2 | A hold step | Makes the matchstick and thread finds matter less; small power (deep finds a little sooner) | Not modelled |
| H | **Era tech**: the town's glass on the bow (the spyglass idea) | Rare-find chance | A lens on a pole at the bow; the scholars argue over it | None | The town era or the spyglass find | Low (rares are unique, the bag caps) | Not modelled (lab open question 6) |

**A and B are the same power at a different price.** Both add to the bag, which is what the party gave. A makes the
people earn it and lets the player watch it happen. B just arrives with the town. **C, D and H raise the odds**, and odds
only pay on trips that aren't already bag-capped: short trips, so the frequent player. That's why they fail the
light-player check.

## 3. The lab: party neutral, and three upgrades

Code: `Tools/ExpeditionLab` (`Knobs.cs`: `partyNeutral`, `partySafety`, `holdCosts`, `salvagePerHour`, `townShipCarry`,
`townShipHealth`, `mapPerHour`, `mapByTrip`; `Report.Upgrades`). Run all of it with `dotnet run -c Release`, or this
part only with `-- --only upgrades`. 200 boxes per player and config, the same seeds for every config. Numbers:
`img/expedition-data/upgrades.csv`, `upgrade-cadence.csv`, `upgrade-finds-per-trip.csv`, `upgrade-single-trips.csv`; the
whole rerun's summary is `img/expedition-data/summary-2026-12-04-party-neutral.txt`.

**What changed in the model:**
- **Party neutral** (the new default): the party's points are the lead's traits and worn gear plus the pack. Companions
  add 1 safety point, once. The bag is 2 for everyone (+1 twist tie), and no health per member.
- **Health 4** (was 3) for everyone, because the party's health is gone. Without it the light player came home early
  18 % of the time.
- **A. The hold:** salvage is picked up at 0.3 pieces an hour out [est] (stochastic rounding), only while a step is
  still unpaid. A step is built when the salvage is in. The first step can be built in the village; later steps need
  the town. Each step is +1 bag. Tried with 2 steps (3 / 6) and 3 steps (3 / 5 / 8).
- **B. The town's airship:** +2 bag and +1 health from the town era on.
- **C. Maps:** +0.1 finds points per hour spent in the room, capped at 3 (C′: +0.5 per earlier trip there, capped at 3).
- **"Old rule"** is the first lab run's party: every member's points summed, +1 bag and +1 health per extra member,
  health 3.

### 3.1 Results

| Config | Completion: 2 a day / 3-4 / 5 / hourly | Finds per trip (3-4) | Chore (hourly ÷ 3-4) | 2 a day ÷ 3-4 | Late ÷ early (5 a day) | Early returns (3-4 / 2 a day) |
|---|---|---|---|---|---|---|
| Old rule: party of 3 | 72 / 87 / 88 / 95 % | 1.61 | 1.17 | 0.79 | 0.69 | 7 / 13 % |
| Neutral party, no upgrade | **52** / 79 / 81 / 94 % | 1.41 | 1.30 | **0.63** ✘ | 0.66 | 7 / 15 % |
| A. The hold, 3 steps | 71 / 86 / 87 / 95 % | 1.60 | 1.19 | 0.78 | 0.59 | 7 / 13 % |
| B. The town's airship | 69 / 84 / 86 / 94 % | 1.54 | 1.21 | 0.78 | 0.68 | 7 / 12 % |
| C. Maps (by hour) | 53 / 82 / 86 / 96 % | 1.49 | 1.29 | **0.62** ✘ | 0.73 | 7 / 15 % |
| C′. Maps (by trip) | 54 / 82 / 88 / 97 % | 1.50 | 1.33 | **0.62** ✘ | 0.74 | 7 / 14 % |
| **Recommended: the hold, 2 steps** | **71 / 87 / 86 / 94 %** | **1.61** | **1.16** | **0.77** | **0.59** | 7 / 13 % |

Targets (lab §4): chore < 1.5, 2 a day ≥ 0.65× and ≥ 60 % of the box, late ÷ early < 1.3, early returns 5-15 %,
regular completion 80-92 %.

![Completion by player and upgrade](../design/spikes/img/expedition-upgrade-completion.svg)
![The checks](../design/spikes/img/expedition-upgrade-checks.svg)

- **The neutral party alone fails the light-player target** (0.63×, 52 % of the box). Something has to replace the
  party's bag.
- **The hold, 2 steps, matches the old rule within a point** for every player, with a lower chore ratio (1.16 vs 1.17)
  and a lower late ÷ early (0.59 vs 0.69).
- **A third step adds nothing.** By the time it's built (day 5.4) the rooms are running dry. That's the runaway check
  passing for the right reason: unique finds cap the box, not the bag.
- **Maps barely move the light player** (52 → 53 %) and raise the chore ratio. By trip (C′) is the worst: it pays the
  every-hour player most (97 %).

![Finds per trip over the box](../design/spikes/img/expedition-upgrade-finds-per-trip.svg)
![Trip power over the box](../design/spikes/img/expedition-upgrade-power.svg)

**Finds per trip over the box** (3-4 a day): the hold's first step shows in the village (from day ~2.4, 1.8-1.9 per
trip against 1.4-1.5). After the town, the hold and the town's airship track the old party a little below it. All
curves fall from day 7 as rooms run dry. **Trip power** (what a trip could bring if the room were full) shows the same
steps more cleanly: the hold rises in two steps and then stays flat. The old party's line is the highest.

![The chore shape](../design/spikes/img/expedition-upgrade-cadence.svg)

**Check-ins a day vs finds a day** (÷ the same config at 4 a day): every config flattens after 4. The recommended hold
is the flattest at 16 a day (1.08×), maps by trip the steepest (1.24×). At 2 a day the bag configs give 0.76-0.80× of
4 a day, the odds configs 0.59-0.61×.

**Single trips** (endless finds, the town kit of lab §3.1, a tier-2 room):

| | 4.5 h | 9 h |
|---|---|---|
| One notable, no upgrade | 1.45 | 1.71 |
| Old party of 3 (15 points summed) | 2.01 | 3.32 |
| Neutral party of 3 | 1.46 | 1.72 |
| Hold +1 / +2 | 1.69 / 1.72 | 2.47 / 3.04 |
| The town's airship (+2 bag, +1 health) | 1.72 | 3.04 |
| A full map (+3 finds points) | 1.62 | 1.75 |

The 9 h trip is where the bag shows: the hold doubles what the light player's overnight trip can bring (1.71 → 3.04).
The map adds 0.17 at 4.5 h and nearly nothing at 9 h.

**When the hold is built** (median day): regular 2.4 and 4.3, light 3.0 and 4.9, every hour 2.4 and 4.3. Because
salvage comes by the hour out, not by the trip, checking in every hour builds it no sooner. That's a test now.

### 3.2 Tests

`dotnet test Tools/ExpeditionLab/Tests`: **16 passed** (the first 11 still hold on the new defaults). New:

| Test | Checks |
|---|---|
| Party size doesn't drive finds | Party 1 vs 3 in the town: completion within 4 points, town finds per trip < 1.08× (light and regular) |
| The party only adds a little safety | No bag or health per member; companions' traits and gear don't count; one flat safety bonus; early returns at most 3 points lower with a party |
| The hold is the power jump | +5 points or more of completion over no upgrade (light and regular); both steps built before the peak; the bag grows only by the hold |
| The hold is built by the hour out | The 2-a-day player builds step 1 within a day of the 3-4 a day player; the every-hour player isn't a day ahead |
| No runaway, even stacked | Hold + the town's airship + full maps together: chore < 1.5, late ÷ early < 1.3, completion < 98 % |

## 4. Recommendation

**The airship's hold, built by the people in 2 steps from salvage.** Party size goes back to flavour.

- **Rules [est]:** the bag is 2 for any party (+1 twist tie). Trips pick up salvage at about 0.3 pieces an hour out,
  carried on the hull, never in the bag. It counts the hours actually out, so a trip that comes home early brings less.
  **Step 1** (3 salvage) is built in the village: bag 3. **Step 2** (6 salvage) needs the town's yard: bag 4. No third
  step in box 1. Health 4 for everyone. A party of 2-3 adds one safety point (a little fewer bruises) and nothing else.
- **How it's seen (people use everything):** the salvage comes home tied under the hull at the return scene. It piles
  by the launch frame. When there's enough, the shipwrights (the tinkerer first) weave a wider basket over a day of
  tank time, and the kids play in the old one (a boat in the pond, a den). The new hold shows at the next launch: more
  bundles hauled over the rim. Step 2 is the town's version: the longer hull and the awning of research 32 §9.3. So
  **B's look comes as A's second step**, earned instead of given.
- **The choice it gives:** none needed, and none of the visit's one choice spent on it. The build happens on its own as
  a tank scene. If the owner wants a choice, the light one is at step 2: **the hold, or a fitting** (a bow lantern for
  the dark, a winch for the counter, row G). That's a choice once a box, not a chore. The lab only modelled the hold.
- **Cost and chore:** salvage by the hour, not by the trip, so the 2-a-day player's overnight trips build it as fast as
  anyone's (day 3.0 vs 2.4 for step 1). Nothing to collect, tap or wait for.
- **Runaway:** capped by the bag and by unique finds. A third step does nothing in box 1. Late trips find 0.59× of early
  ones. Box 2 can add a third step if it brings new rooms.
- **Maps as flavour:** keep the map the people draw (it's a lovely thing to see fill in, and it makes the paw mark and
  shut doors readable), but give it no find bonus, or at most +1 point. As a stat it pays frequency.
- **Fallback:** if the salvage pile and the build scene are too much for P10, use B (the town's airship, +2 bag, +1
  health) as a pure era step: 84 % / 69 % instead of 87 % / 71 %.

## 5. Open questions for the owner

1. **The hold (A) or the town's airship (B)?** A is earned and seen being built: two scenes, a salvage pile, a little
   system. B is free with the town: one launch scene, no system. The lab gives A 3 points more for everyone.
2. **A choice at step 2?** The hold builds itself (recommended), or step 2 offers the hold or a fitting (lantern /
   winch)?
3. **Salvage on the return scene:** carried home on the hull and shown, or just counted? Showing it is "seen, not read",
   but it adds a prop to every return.
4. **Party size in the town:** it no longer changes finds. Keep "up to 3" as flavour (they go as friends, a kid's face
   at the rail) or cap it at 2 so fewer roles stand empty (lab §6: up to 6 of 9 notables away)?
5. **Maps:** flavour only, or a small +1 finds point in a room the people know well?
6. **Health 4 for everyone:** fine? It replaces the party's health. Danger knobs move early returns, not completion
   (lab §3.8), so it's a feel call.

## Sources

Repo: [decisions.md](../decisions.md) (2026-12-04 expedition power, 2026-11-25 airship, 2026-11-07 expeditions) ·
[research 20](20-house-expeditions.md) · [30](30-house-map.md) · [31](31-item-catalogue.md) §3 · [32](32-p10-art-plan.md)
§9 · [the Expedition Lab](../design/spikes/expedition-lab.md).

Web (opened or seen in search, 2026-12-04): Pikmin 1 ship parts ([Pikipedia: Pikmin 1](https://www.pikminwiki.com/Pikmin_1),
[Ship part](https://www.pikminwiki.com/Ship_part)); Pikmin 4 ([Nintendo, Ask the Developer vol. 10 part 2](https://www.nintendo.com/whatsnew/ask-the-developer-vol-10-pikmin-4-part-2/),
[Pikipedia: Gear](https://www.pikminwiki.com/gear), [Nintendo Life](https://www.nintendolife.com/guides/pikmin-4-all-gear-and-item-upgrades));
Egg, Inc. ([wiki](https://egg-inc.fandom.com/wiki/Fuel_Tank), [TouchTapPlay](https://www.touchtapplay.com/egg-inc-spaceship-guide-how-to-use-the-spaceships-in-egg-inc/));
Tabikaeru ([GameSkinny](https://www.gameskinny.com/tips/travel-frog-item-translation-guide/), [Wikipedia](https://en.wikipedia.org/wiki/Travel_Frog));
Fallout Shelter ([GameSkinny](https://www.gameskinny.com/5qs4s/fallout-shelter-which-stats-are-best-for-exploring-the-wasteland),
[gamepressure](https://www.gamepressure.com/falloutshelter/exploration/z47a8d)); Darkest Dungeon
([segmentnext: buildings](https://segmentnext.com/darkest-dungeon-building-upgrades), [segmentnext: provisions](https://segmentnext.com/darkest-dungeon-provisions),
[wiki: Expedition](https://darkestdungeon.wiki.gg/wiki/Expedition), [wiki: Stagecoach items](https://darkestdungeon.wiki.gg/wiki/Stagecoach_Items));
FFXIV ([Consolegameswiki](https://ffxiv.consolegameswiki.com/wiki/Retainer_Venture), [Icy Veins](https://www.icy-veins.com/ffxiv/retainer-ventures-overview));
WoW ([mission](https://warcraft.wiki.gg/wiki/Garrison_mission), [followers](https://warcraft.wiki.gg/wiki/Garrison_followers));
Genshin ([Pro Game Guides](https://progameguides.com/genshin-impact/genshin-impact-expeditions/), [gamepressure](https://www.gamepressure.com/genshin-impact/expeditions/z0dad7));
Arknights ([wiki](https://arknights.wiki.gg/wiki/Trading_Post/Base_skills), [AppGamer](https://www.appgamer.com/arknights/strategy-guide/trading-post));
Monster Hunter Rise ([Fextralife](https://monsterhunterrise.wiki.fextralife.com/The+Argosy), [iMore](https://www.imore.com/monster-hunter-rise-how-upgrade-argosy-trade-and-get-more-submarine-slots));
Animal Crossing ([Nookipedia](https://nookipedia.com/wiki/Item:Nook_Miles_Ticket_(New_Horizons)), [Nintendo Life](https://www.nintendolife.com/guides/animal-crossing-new-horizons-nook-miles-ticket-mystery-island-tours-how-to-visit-other-islands-and-mystery-island-types-explained));
Ni no Kuni II ([PlayStation Blog](https://blog.eu.playstation.com/2018/03/06/your-6-step-guide-to-building-a-realm-in-ni-no-kuni-iis-kingdom-builder-mode/),
[RPG Site](https://www.rpgsite.net/feature/6960-ni-no-kuni-ii-kingdom-building-management-guide-how-to-create-the-best-kingdom));
Hades ([Fextralife](https://hades.wiki.fextralife.com/House+Contractor), [Prima](https://primagames.com/gaming/hades-guide-house-of-hades-house-contractor-upgrades/3));
Neko Atsume ([wiki](https://nekoatsume.fandom.com/wiki/Game_Menu), [iMore](https://www.imore.com/neko-atsume-game-guide-how-collect-all-cats)).
Most game facts are from wiki and guide pages; not every figure was checked in the game.
