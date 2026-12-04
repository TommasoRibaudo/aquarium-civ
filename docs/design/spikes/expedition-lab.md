# Spike: Expedition Lab, balancing the house trips (#451, branch docs/research-polish)

**Question** ([research 20](../../research/20-house-expeditions.md) §3, §5; issue #451): can airship trips into the
Keeper's house fit the 2–5 check-ins a day (a trip spans one gap of about 4–5 h), never turn into a chore, let gear
lead to better finds without a runaway, and open the house at a pace that fills a 1–2 week box? Nobody dies. What
numbers should the spec (#453) start from?

**Every number here is [est]**: a model of a game that doesn't exist yet. It shows shapes and which knobs matter. It
doesn't set final values. The spec and play tests have the last word.

## Plan (written before the code)
- **Where:** `Tools/ExpeditionLab/`, a .NET 8 console runner with its own NUnit tests, the same setup as
  [the Ecology Lab](ecology-lab.md). No Unity, nothing in `Assets/`. It writes its plots as SVG (its own small chart
  writer, the dataviz palette) plus CSV tables.
- **What it simulates:** many boxes, each from the village (expeditions start) to the town's peak. Each box has a
  scripted player on a real-day clock, the rooms and finds of research 30 and 31, notables with traits, gear on
  their slots, the cat's day and the drop tables.
- **Players:** light (2 check-ins a day), regular (3–4), keen (5), and every waking hour (about 16, the chore stress
  test). Some days are skipped (8 / 4 / 2 / 0 %).
- **Curves:** finds per trip, trip length against reward and risk, check-ins against finds, when each room opens,
  the first decoration of each set, early returns (by room and by hour), gear power over time, decorations against
  the cap, and sensitivity sweeps on 14 knobs.
- **Tune** until the targets in §4 hold, then tests, then this write-up.

---

> **Changed 2026-12-04 (owner's call, decisions.md "Expedition power: party size is not the driver"; [research 34](../../research/34-expedition-upgrades.md)).**
> Party size no longer drives finds: the bag is 2 for any party, only the lead's traits and gear count, companions add
> one flat safety point, and health is 4 for everyone. **The power jump now comes from the airship's hold**, built by the
> people in 2 steps from salvage (bag 3 in the village, 4 in the town). §7 and §10 follow the new rule (changes marked
> **[changed]**). **The plots and CSVs in `img/` were redrawn under the new rule (2026-12-04).** The numbers quoted in
> the text of §1-§6 are still from the **first run, under the old party rule** (+1 bag and +1 health per member, points
> summed); where they differ, trust the plots, research 34 §3 and
> `img/expedition-data/summary-2026-12-04-party-neutral.txt`. The headline numbers are almost the same: regular 86-87 %,
> light 70-71 %, chore 1.16-1.17, light ÷ regular 0.77.

**Short answer: yes, with three rules that carry the balance.**
1. **The bag, not the gear, caps a trip.** A notable carries 2 finds (+1 with the twist tie; first run: +1 per extra
   party member, **[changed]** now +1 per step of the airship's hold instead). Long trips and good gear fill the bag
   sooner; they never fill it twice.
2. **The card offers trips sized to real gaps: about 2 h, 4.5 h and an overnight 9 h.** The overnight trip is what
   keeps a 2-a-day player at 0.77× a regular player's finds. With a single 4 h length, they'd get 0.52×.
3. **Finds are unique per box**, so a room runs dry and the map moves on. Checking in every waking hour then gets
   only **1.17×** the finds of 3–4 a day, and 5 a day gets the same as 3–4.

With these, a regular player (3–4 a day) brings home **88 %** of box 1's 46 unique finds by the peak (day 10). Every
room is open by day 6.8. **7 %** of trips come home early, and the cat turns up on **1 in 5** trips. Gear raises the
find chance by 3 % at first and 13 % by the end, never more than 35 %, and finds per trip *fall* late in the box (the
rooms run dry). So there is no runaway. The big lever this lab didn't expect is **party size in the town**, not gear
(§6). **[changed]** The owner ruled that out (people are plentiful, a full party is no choice): the airship's hold
replaces it (research 34).

![Trip length vs finds](img/expedition-trip-length.svg)

## 1. What was built (throwaway, nothing in `Assets/` changed)

| Part | Where | Notes |
|---|---|---|
| Rooms and finds | `Tools/ExpeditionLab/Lab/Catalogue.cs` | The 8 box-1 spots of research 30 §3.2 (desk, rug, sill, hallway; bathroom, kitchen, under the sofa, attic). Their finds are research 31's 29 decorations, 16 pieces of equipment (3 of them wear-or-place), the doll and the cat's bell: **46 unique finds**, plus 3 consumables (matchstick, raisin, sugar cube). Stats are research 31's points. The cat's day per room is research 30 §4.2 |
| Knobs | `Lab/Knobs.cs` | Every number, with its default (= the recommendation, §7) |
| Players | `Lab/Players.cs` | Check-in schedules on a real-day clock |
| A trip | `Lab/Trip.cs` | Walks a trip in quarter hours: bugs, falls, the cat, search rolls, the bag |
| A box | `Lab/Box.cs` | Check-ins, unpacking, rooms opening, the send choice, giving gear, placing decorations |
| Output | `Lab/Report.cs`, `Lab/Svg.cs` | 15 SVG plots in `img/expedition-*.svg`, the tables behind them in `img/expedition-data/*.csv`, the key numbers in `img/expedition-data/summary.txt` |
| Tests | `Tools/ExpeditionLab/Tests/` (11 tests) | §8 |

Run it: `dotnet run -c Release` in `Tools/ExpeditionLab`. That's all experiments, 400 boxes per player for the
baseline, about 25,000 boxes in all, in about 4 s. Quick tuning rounds use `-- --boxes 100 --out <dir>`. Tests:
`dotnet test Tools/ExpeditionLab/Tests` (about 1 s).

## 2. The model in plain words

**Time.** Hours from the box's first session (day 0, 00:00). The eras come from game-definition §8–9 and the era
pace rows in decisions.md, read as real days [est]: **the village at day 1.5, the town at day 4, the peak at day 10**.
Expeditions run from the village to the peak, 8.5 real days. The sweep tries 7- and 14-day boxes. The house runs on
the phone's clock (research 30 §3.1).

**A visit** (one check-in):
1. **Unpack** every trip that has come home since the last visit. The return waits for the Keeper, as moments do in
   the visit loop. Decorations are placed until the cap, then go to the shelf. Equipment goes on the finder if it
   beats what they wear, and their old piece goes to a notable with that slot empty. A wear-or-place find is worn if
   it's an upgrade for anyone, else placed. Pack items go to the store; matches and raisins are counted.
2. **Rooms open** when the era allows, enough trips have been sent in this era *and* enough hours have passed (§7).
   Both rules together stop a keen player racing ahead and keep a light one from being left behind.
3. **One choice per visit:** send at most one trip, if an airship is free (1 in the village, 2 in the town) and a
   notable is home and rested.
   - **Where:** the open room with the most finds left to find. A room never visited gets +3 (it's new). The desk
     gets +6 once the doll is due (the map hints at it). The bathroom door is shut on 20 % of visits. A paw mark on
     the map (the cat is likely there at this hour) is heeded 70 % of the time.
   - **Who:** the best explorers at home, by trait and worn gear. 1 in the village, 3 in the town.
   - **What they carry:** the room's opener first (a climb for the kitchen counter, light for under the sofa, both for
     the attic), then the best pack items. 1 pack slot in the village, 2 in the town.
   - **How long:** the longest trip on the card that is home by the player's next visit (the player's guess at it,
     ± 30 min). With nothing that fits, the shortest.

**A trip**, step by step (a quarter hour per step):
- **Flight:** 15 min out and 15 min back, included in the length.
- **Bugs:** about 0.15–0.42 meetings an hour, by room (research 30's bestiary). Cockroaches double it at night in the
  kitchen and bathroom. A meeting is a fight: win 60 % + fights bonus − 7 % per room tier above 1 + luck. A loss
  costs 1 health unless the safety bonus saves it.
- **Falls:** 3 % an hour (+30 % per tier); safety can save it.
- **The cat:** meetings per hour by room and hour: 0.04 (low), 0.12 (mid), 0.30 (high). At most one meeting a trip,
  ×0.4 after the bell. The notable avoids it with 45 % + safety bonus + trait (brave and clever +10 %, worrier +5 %,
  dreamer −15 %) + luck. If not, the trip ends at once.
- **Health** is 3, +1 per extra party member. At 0 the trip comes home early: **bruised, never hurt for good.** One
  find is dropped where it fell (it can be found again), and the bruised notables rest 6 h.
- **Searching:** 0.8 search rolls an hour on the spot, more with speed. Each roll finds something with base chance
  50 / 42 / 36 % (room tier 1 / 2 / 3) + finds bonus + luck, clamped to 5–95 %. A find is drawn from the room's table:
  every unique not yet found (weight 1, rare ones 0.35, ×2 for a dreamer) and the room's consumables (0.5 each).
  Deep finds need the room's opener. **The bag** holds 2, +1 per extra member, +1 with the twist tie. Finds past
  that are left behind (a postcard).
- **Luck:** one draw per trip, ±8 % (sd), added to every roll.
- **Points to bonus**, diminishing: bonus = 35 % × (1 − e^(−points / 3)). 1 point ≈ +10 %, 3 ≈ +22 %, 6 ≈ +30 %, never
  35 %. Negative points (the thimble's speed −1, a lazy notable) cost 10 % each.

**Story finds** are never rolled (research 31 §5, research 30 §4.5): **the doll** is a sure find on the first desk
trip from the 3rd trip on, towed home. **The cat's bell** is a sure find on the first attic trip; the deed (belling the
cat) follows on unpacking. **The pen nib** (the owner's pen-sword) is a rare drop from the 5th desk trip on.

**Traits** (research 20 §3): brave +1 fights, clever +1 finds, worrier +1 safety, tinkerer +1 speed, lazy −1 speed,
dreamer: rare finds ×2 but waves at the cat. The other 8 traits are neutral on a trip. The village has 5 notables;
the town brings 9.

## 3. The curves

### 3.1 Trip length against reward and risk

![Trip length vs finds](img/expedition-trip-length.svg)
![Trip length vs coming home early](img/expedition-trip-risk.svg)

Single trips with endless finds (the room never runs dry), one notable unless named, the cat at its mid level all day:

| Kit | 2 h | 4.5 h | 9 h | early at 2 / 4.5 / 9 h |
|---|---|---|---|---|
| No gear, village room | 0.54 | 1.14 | 1.27 | 9 / 22 / 44 % |
| Village kit (5 points) | 0.68 | 1.44 | 1.60 | 6 / 14 / 25 % |
| Town kit (9 points), tier-2 room | 0.68 | 1.47 | 1.66 | 4 / 11 / 21 % |
| Town party of 3 (15 points) | 0.77 | 2.01 | 3.29 | 4 / 9 / 15 % |
| Best kit (13 points), attic | 0.65 | 1.46 | 1.67 | 4 / 10 / 21 % |

- **The bag flattens trips after about 5–6 h** for one notable. A 9 h trip is worth only ~12 % more than a 4.5 h one.
  Its risk is about twice as high, but at night most rooms are safe (the cat sleeps), so in the real boxes the
  overnight trip is what a light player uses.
- **Gear's first 5 points are worth about +26 % finds.** After that it mostly buys safety: fewer early returns.
- **A party of 3 is the real jump** (§6): its bag holds 4.

### 3.2 Check-ins against finds (the chore check)

![Check-ins a day vs finds a day](img/expedition-cadence.svg)
![Check-ins a day vs the box's finds](img/expedition-cadence-completion.svg)

Every player checks in the same number of times every day, 133 boxes per point, four trip cards:

| Card | 1 a day | 2 a day | 4 a day | 16 a day |
|---|---|---|---|---|
| **2 / 4.5 / 9 h (recommended)** | 2.7 finds/day | 4.5 (77 % of the box) | 5.7 (92 %) | 6.3 (95 %) |
| 4.5 / 9 h | 2.7 | 4.5 (77 %) | 5.8 (93 %) | 6.9 (99 %) |
| 1 / 2 / 4 / 8 h | 2.6 | 4.6 (79 %) | 5.9 (94 %) | 5.3 (87 %) |
| One length, 4 h | 1.6 | 3.0 (52 %) | 5.3 (89 %) | 6.7 (98 %) |

- **The curve flattens at 3–4 check-ins a day.** That's the target cadence, and checking in more barely pays.
- **The overnight trip matters most.** Without it (one 4 h length), a 2-a-day player gets only 52 % of the box.
- **Short trips don't pay, which is good.** An every-hour player who always sends the shortest trip (1 h) gets
  *less* than one who checks in 4 times. With 4.5 h as the shortest option, the hourly player is ahead by ×1.26, still
  under the 1.5 limit. Our recommended card sits between the two (×1.17).

### 3.3 Over a box, four players

400 boxes each. "Completion" = unique finds home by the peak, out of 46.

| Player | Check-ins/day | Trips/day | Mean length | Finds/trip | Finds/day | Completion (p10) | Decorations by the peak | Early | Met the cat |
|---|---|---|---|---|---|---|---|---|---|
| Light (2 a day) | 1.8 | 1.8 | 8.0 h | 2.35 | 4.2 | 72 % (58 %) | 20 | 13 % | 35 % |
| **Regular (3–4)** | 3.5 | 3.3 | 5.3 h | 1.64 | 5.4 | **88 % (78 %)** | 25 | **7 %** | 20 % |
| Keen (5) | 5.0 | 4.7 | 3.8 h | 1.18 | 5.5 | 89 % (80 %) | 25 | 5 % | 15 % |
| Every waking hour | 16.4 | 11.1 | 2.3 h | 0.57 | 6.3 | 96 % (89 %) | 27 | 3 % | 8 % |

**Every waking hour ÷ regular = ×1.17 finds a day** (×1.08 unique finds). Light ÷ regular = ×0.77.

![Finds per trip over the box](img/expedition-finds-per-trip.svg)

Finds per trip, by the day the trip leaves: flat through the village (~1.5 for a regular player), up in the town
(parties of 3), then down as rooms run dry. The dashed line is new finds only: by day 8, most of a regular player's
trips bring home consumables or nothing new. That's the moment to open box 2.

### 3.4 When rooms open, and the first decoration of each set

![When each room opens](img/expedition-room-open.svg)
![Time to the first decoration of each set](img/expedition-set-first.svg)

Median real day (regular player; light in brackets):

| Room | Opens | First decoration of its set |
|---|---|---|
| Desk and shelf | 1.6 (2.0) | 2.0 (2.4) |
| Rug and armchair | 1.9 (2.3) | 2.9 (5.4) |
| Windowsill | 2.6 (3.3) | 3.3 (4.3) |
| Hallway | 3.3 (4.0) | 3.7 (5.3) |
| Bathroom | 4.3 (4.3) | 4.7 (5.0) |
| Kitchen | 5.0 (5.3) | 5.3 (6.3) |
| Under the sofa | 6.0 (6.3) | 6.6 (7.0) |
| Attic | 6.8 (8.0) | 7.3 (8.9; never in 12 % of light boxes) |
| *The stolen doll* | | 2.6 (3.9) |
| *The cat's bell (the deed)* | | 7.3 (8.4; never in 8 % of light boxes) |

- **About one new room a day** for a regular player, and a first decoration from it within half a day to a day.
- **The doll comes in the village** for a regular player (day 2.6), so belief stage 2's later half opens in the
  village as research 29 needs. For a light player it's day 3.9, just before the town.
- **The light player trails by 0.5–2 days.** The rug's set lags most (5.4) because its finds are mostly equipment.

### 3.5 Early returns and the cat

![Share of trips that come home early](img/expedition-early-return.svg)
![Early returns by the hour the airship leaves](img/expedition-early-by-hour.svg)

- **Overall: light 13 %, regular 7 %, keen 5 %, hourly 3 %.** Longer trips are riskier, so the light player's
  overnight and afternoon trips meet the cat more.
- **The cat's day reads in the data:** the rug in the morning (up to 22 % early), the sill in the afternoon (15 %),
  under the sofa late at night (15 %). That's the paw mark doing its job: a real risk, readable, mostly avoided.
- **A regular player meets the cat on 1 trip in 5** (a postcard most days) and is sent home by it on 1 in 16.

### 3.6 Gear power and the runaway

![Gear power over the box](img/expedition-gear-power.svg)
![Gear points vs finds per trip](img/expedition-runaway.svg)

- **Party stat points per trip** (traits + worn + pack) grow almost linearly: about 1 on the first day, 4 by the town,
  10 at day 6, 15 at day 9 (p10–p90: 4–19). The town's jump is parties of 3, not better items. The lead explorer's
  own worn kit reaches ~5 points.
- **The find bonus that buys:** a mean of 3 % at first, 7 % at the town, 13 % at day 9. The 35 % cap is never near.
- **No runaway, for three reasons.** Points diminish. The bag caps a trip. Finds are unique, so better odds empty a
  room sooner instead of compounding. A keen player's finds per trip in the last 2 days are 0.63× the first 2
  days'.
- **Linear points (+10 % each) would be a runaway on paper:** +120 % at 12 points, and the find chance pinned at its
  95 % clamp. The bag hides most of it (1.85 vs 1.70 finds per 4.5 h trip at 12 points). Lift the bag and linear
  reaches 2.8 against 2.2. **Keep the curve diminishing even though the bag masks it**, or the twist tie and a
  bigger party turn it on.

### 3.7 Decorations against the cap

![Decorations found vs the placing cap](img/expedition-decorations.svg)

- A regular player has **10 decorations by day 5.3 and 12 by day 5.7** (1.7 days into the town), and **25 of 31 by
  the peak**. A light player reaches 12 by day 7.0 and ends at 20.
- So **research 31's cap of 10–12 binds from the middle of the town**, and about half of a regular player's
  decorations end up on the finds shelf. That's fine if the shelf is a place people visit (research 31 §4). But if
  the cap stays at 12, swapping between the tank and the shelf must be easy and free.

### 3.8 Sensitivity

![Sensitivity: completion](img/expedition-sensitivity-completion.svg)
![Sensitivity: early returns](img/expedition-sensitivity-early.svg)
![Sensitivity: the chore ratio](img/expedition-sensitivity-chore.svg)

Each knob moved alone, 200 boxes per run (full table: `img/expedition-data/sensitivity.csv`):

| Knob (baseline) | Low → regular completion / light / early / chore | High → regular / light / early / chore |
|---|---|---|
| *baseline* | 88 % / 71 % / 7 % / 1.19 | |
| **Box length (10 days)** | 7 d: **69 % / 52 %** / 7 % / 1.31 | 14 d: 96 % / 91 % / 6 % / 1.14 |
| **Town party size (3)** | 1: **78 % / 49 %** / 10 % / 1.32 | 2: 85 % / 65 % / 7 % / 1.23 |
| **Search rolls per hour (0.8)** | 0.6: 77 % / 62 % | 1.0: 94 % / 75 % |
| Base find chance (50/42/36 %) | −8 pts: 82 % / 65 % | +8 pts: 92 % / 76 % |
| Bag size (2) | 1: 83 % / 59 % / 7 % / 1.26 | 3: 90 % / 75 % / 6 % / 1.16 |
| Gear bonus cap (35 %) | 20 %: 83 % / 66 % / 9 % | 50 %: 91 % / 75 % / 4 % |
| Town airships (2) | 1: 83 % / 67 % / 6 % / **1.03** | 3: 88 % / 71 % / 7 % / 1.25 |
| Trip card (2 / 4.5 / 9 h) | 1/2/4/8 h: 89 % / 72 % / 7 % / 0.98 | 4.5/9 h: 88 % / 71 % / 7 % / 1.26 |
| Cat meetings (×1) | ×0.5: 89 % / 72 % / **4 %** | ×2: 87 % / 67 % / **11 %** |
| Health (3) | 2: 87 % / 69 % / 9 % | 4: 88 % / 72 % / 6 % |
| Heeds the paw mark (70 %), fight base (0.60), rest after bruising (6 h), room-opening pace (×1) | almost flat | almost flat |

- **Box length decides the most.** In a 7-day box a regular player finds 69 % and a light one 52 %. If the eras come
  out shorter than ~9 days, raise the search rate rather than cutting rooms.
- **Danger knobs move early returns, not completion.** The cat and health are free to tune for feel. Even ×2 cat
  meetings cost only 1 point of completion.
- **More airships or bigger parties raise the chore ratio**, because they reward being there to send. One airship in
  the town makes checking in more worth nothing (1.03), but it costs the light player 4 points of completion.

## 4. Targets, and whether they hold

| # | Target (from #451, research 20 §5 and game-definition §9) [est where it's a number] | Result |
|---|---|---|
| T1 | A day trip spans one gap of ~4–5 h | The card's middle trip is 4.5 h; a regular player's trips average 5.3 h ✔ |
| T2 | Never a chore: checking in every waking hour gets < 1.5× a 3–4 a day player | ×1.17 finds, ×1.08 unique finds. 5 a day = 3–4 a day ✔ |
| T3 | 2 a day is not punished: ≥ 0.65× the regular player's finds | ×0.77, 72 % of the box ✔ |
| T4 | Early returns felt but rare: 5–15 % of trips; the cat met often | 7 % regular, 13 % light; the cat met on 20 % ✔ |
| T5 | No runaway: finds per trip late ≤ 1.3× early; the find bonus stays under its cap | 0.63×; at most 35 %, a mean of 13 % at the end ✔ |
| T6 | About one room a day; every box-1 room open with ≥ 2 days left | Regular: one every ~0.8 days, the attic at day 6.8 ✔. Light: the attic at day 8.0 (2 days left) ✔ |
| T7 | The doll comes in the village (belief stage 2) | Regular day 2.6 ✔; light day 3.9 (just) ✔ |
| T8 | Box 1 is mostly found, not all (box 2 still finds things) | Regular 88 %, hourly 96 % ✔ |
| T9 | One choice per visit | At most one send a visit. A regular player sends on 97 % of visits (open question 2) |

## 5. Tuning rounds

1. **v1.** Rooms opened by trip counts, so a light player never reached the attic (100 %) and missed the doll in
   29 % of boxes. Early returns were 4 %; the cat was a rumour.
2. **Rooms open on time and trips together**, with lower trip counts (0/1/3/4 and 0/2/4/7) and hours (0/6/18/36 and
   0/20/44/64). **The doll is a sure find from the 3rd trip on**, and the map hints at it (+6). The cat went up to
   0.04 / 0.12 / 0.30 an hour with a 45 % base dodge, and bugs ×1.5: early 7 %, the cat met on 20 % of trips.
3. **The bell became a sure find on the first attic trip.** As a rolled deep find it came on day 9.9, and in 70 % of
   light boxes never. Now the deed lands at day 7.3, with 2–3 days of "the cat is heard coming" before the peak.

## 6. What surprised me

- **Party size, not gear, is the power curve** (first run; **[changed]** 2026-12-04: the owner ruled it out, and the
  hold now carries this jump, research 34). A town party of 3 carries 4 finds and has 5 health. It turns a 9 h
  trip from 1.7 finds into 3.3. Together with 2 airships, **up to 6 of the town's 9 notables can be away at once**,
  which empties roles (research 20 §2: the mill stands still). Party size 2 costs 3 points of completion and makes
  checking in more pay less (1.23). Worth a call (open question 1).
- **The bag does the anti-runaway work that diminishing points were meant to do.** It's simple, it's visible ("they
  could only carry two"), and it makes a 9 h trip not much better than a 4.5 h one. The downside: past ~5 points, gear
  only buys safety and the odd rare find. If the owner wants gear that *feels* stronger, let finds points also raise
  the chance of rare finds (the spyglass sees the glint). That costs nothing in runaway terms.
- **Unique finds are the cadence brake.** The every-hour player finds the same things a day or two sooner, not
  more things. The last days of a box bring consumables and empty trips. That's a natural "this box is done" signal,
  but also a dull tail (open question 4).
- **Short trips are a trap for the eager.** The every-hour player sends 11 short trips a day for only 0.57 finds
  each. If the card defaults to "back by your usual next visit", eager players stop wasting trips without a rule.
- **The cat is mostly a postcard.** Met on 1 trip in 5 and sent home on 1 in 16, it's the house's weather, as research
  30 §4 asks. The paw mark changes little in the totals (30 % vs 100 % heeded: 7 % vs 6 % early). Its job is to make
  the choice readable, not to save the trip.

## 7. Recommended numbers for the spec (#453)

All [est]. These are the `Knobs.cs` defaults. **[changed] 2026-12-04**: party, bag, health and the new airship's hold
row follow the owner's call and research 34.

| Area | Number |
|---|---|
| **Era clock** (assumed) | Village day 1.5, town day 4, peak day 10. Expeditions from the village on |
| **Trip card** | **Quick look 2 h · Day trip 4.5 h · Overnight 9 h**, door to door, 15 min flight each way. The card defaults to the one home by the player's usual next visit |
| **Airships** | Village 1, town 2 |
| **Party** **[changed]** | Village 1; town up to 3, **as flavour**: only the lead's traits and worn gear count on the rolls (plus the pack); a party of 2-3 adds 1 safety point, once. No bag or health per member. Up to 3 or up to 2 is a roles call, not a balance one (research 34 open question 4) |
| **The airship's hold** **[new]** | Trips pick up salvage at 0.3 pieces an hour out (on the hull, not in the bag). **Step 1**: 3 salvage, built in the village, bag +1 (regular ~day 2.4, light ~3.0). **Step 2**: 6 salvage, needs the town, bag +1 (~day 4.3 / 4.9). No third step in box 1. The people build it in the tank. Fallback: the town's bigger airship (+2 bag, +1 health at the town era) |
| **Pack slots** | Village 1, town 2. Worn: hand, head, arm |
| **Search** | 0.8 rolls an hour on the spot. Base find chance 50 / 42 / 36 % by room tier (village rooms 1; bathroom and kitchen 2; sofa and attic 3) |
| **Luck** | One draw per trip, sd 8 % |
| **Points → bonus** | 35 % × (1 − e^(−points / 3)): +10 % for the first point, +30 % at 6, never 35 %. Negative points −10 % each |
| **Bag** **[changed]** | 2 finds for any party (was +1 per extra member), +1 per step of the hold, +1 twist tie: 2 → 3 (village) → 4 (town), 5 with the twist tie. Past it: left behind (a postcard) |
| **Drop table** | Each unique once per box. Weight 1, rare 0.35 (×2 dreamer); consumables 0.5. Deep finds need the room's opener (kitchen: a climb; sofa: light; attic: both) |
| **Story finds** | The doll: sure, on the first desk trip from the 3rd trip on. The bell: sure, on the first attic trip. Pen nib: a rare drop from the 5th desk trip |
| **Health and danger** **[changed]** | Health 4 for everyone (was 3, +1 per extra member). Bugs 0.15–0.42 an hour by room (×2 cockroaches at night in the kitchen and bathroom). Fight 60 % − 7 % per tier above 1. Falls 3 % an hour (+30 % per tier) |
| **The cat** | 0.04 / 0.12 / 0.30 meetings an hour (low / mid / high, research 30 §4.2), at most one a trip. Dodge 45 % + safety + trait. ×0.4 after the bell. A paw mark on the map at high hours |
| **Coming home early** | At 0 health or a missed dodge. One find is dropped and stays findable. Bruised notables rest 6 h. Nobody is ever lost |
| **Rooms open** (trips sent in the era *and* hours since the era began) | Desk 0 / 0 h · rug 1 / 6 h · sill 3 / 18 h · hallway 4 / 36 h · bathroom 0 / 0 h · kitchen 2 / 20 h · sofa 4 / 44 h · attic 7 / 64 h |
| **Bathroom door** | Shut on 20 % of visits |
| **Placing cap** | Research 31's 12 binds from day ~5.7. Either **6 in the village and 12 in the town** with a free swap to the finds shelf, or a cap of ~16 [est] |
| **Targets to keep in play tests** | Every hour ÷ 3–4 a day < 1.5. 2 a day ≥ 0.65× and ≥ 60 % of the box. Early 5–15 %. Regular completion 80–92 %. **[new]** A party of 3 finds within a few points of one notable; the hold is built no more than a day later by a 2-a-day player |

## 8. Tests (`dotnet test Tools/ExpeditionLab/Tests`: 16 passed; **[changed]** 5 new for the party-neutral rule and the hold, research 34 §3.2)

| Test | What it checks |
|---|---|
| Same seed | The same box twice: identical trips and finds. Another seed: different |
| Nobody is lost | Every trip comes home, never later than planned; no notable lost |
| Each find once | No unique find comes home twice in a box |
| Gear bonus diminishes | Each point adds less than the last, never past the cap |
| Checking in more barely pays | Every hour ÷ 3–4 a day < 1.5; 5 a day ÷ 3–4 a day < 1.15 |
| 2 a day not punished | ≥ 0.65× the regular player's finds and > 60 % of the box |
| Early returns in the band | 3–15 % for light, regular and keen |
| Rooms in order | In each era each room opens after the one before; all open before the peak in > 95 % of boxes |
| The doll in the village | Before the town in > 85 % of regular boxes |
| No runaway | Keen: finds per trip in the last 2 days < 1.3× the first 2 |
| Most, not all | Regular completion 75–97 % |

Like the Ecology Lab, the tests aren't in CI. CI's sim job runs `Tools/SimTests` only.

## 9. What the model leaves out

- **No recall mid-trip** (research 20 §3.3), no mid-trip postcards as events, no time-of-year (ants in spring,
  spiders in autumn), no shut doors except the bathroom, no vacuum day.
- **Empty roles cost nothing here.** A notable away is just unavailable; the tank's side (the mill stands still)
  isn't modelled. That's why big parties look free. (Under the new rule they're also worth nothing extra.)
- **The player is a script.** It picks the room with most left, heeds the paw 70 % of the time, gives gear to the
  finder and places decorations until the cap. Real players will pick worse and better.
- **The send is always taken.** A real player may skip a send for an event choice (open question 2).
- **Box 2 and later** (new rooms, leftovers from box 1) aren't simulated.
- **The kind notable's woodlouse, the sugar cube's mood lift** and other non-balance finds aren't modelled.

## 10. Open questions for the owner

1. ~~**Town party size: up to 3, or up to 2?**~~ **[changed]** Answered 2026-12-04: party size must not drive finds;
   the power jump moves to an upgrade (research 34 recommends the airship's hold). Up to 3 or 2 is now only about how
   many roles stand empty (research 34 open question 4).
2. **Is sending a trip the visit's "one choice", or does it sit beside the event choice?** A regular player sends on
   97 % of visits. If the send *is* the visit's choice, events lose their slot. If it's a separate, lighter tap,
   that's two choices a visit.
3. **The overnight trip (9 h):** OK as the light player's trip? Without it, 2 check-ins a day get half the box.
4. **The dull tail:** from about day 8 most trips bring consumables or nothing new. Fine as a "this box is done"
   signal, or should late trips bring something else (postcards of the cat, box-2 hints, the sugar cube's feast)?
5. **The placing cap:** 6 in the village and 12 in the town with a free swap to the shelf, or one cap of ~16? A
   regular player has 25 decorations by the peak.
6. **Gear feel:** past ~5 points gear mostly buys safety. Should finds points also raise rare finds, so the spyglass
   feels like a spyglass?
7. **Box length:** at 7 days a regular player finds only 69 %. Is the 1–2 week box closer to 10 days than to 7? If
   shorter, the search rate goes up (0.8 → 1.0 an hour).

## Sources

Repo: [research 20](../../research/20-house-expeditions.md) §3, §5 · [research 29](../../research/29-relics-audit.md) ·
[research 30](../../research/30-house-map.md) §3–§4 · [research 31](../../research/31-item-catalogue.md) §3–§5 ·
[game-definition](../game-definition.md) §8–§9 · [decisions.md](../../decisions.md) (2026-10-29 era pace, 2026-11-07
expeditions twice, 2026-11-25 airship) · [the Ecology Lab](ecology-lab.md) (the lab's shape).
