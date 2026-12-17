# People and narrator: why the villagers do what they do, and who says what (spec, #998)

Status: **signed off by the owner** (2026-12-15). Umbrella #997. It joins the research on #999–#1005 (one report per
issue, posted as comments there) with the owner's 20 answers of 2026-12-15 (logged in [decisions.md](../decisions.md)).
It builds on [life-in-the-box.md](life-in-the-box.md) (the day, the jobs, the crowd), [people-talk.md](people-talk.md)
(where words show), [people-and-things.md](people-and-things.md) and [writing-events.md](writing-events.md).
Build issues follow the build order at the end, under milestone "People and narrator".

Part A is what the player will see. Part B is how it's built.

---

# Part A: what you will see

## The problem today
The village has no reasons. Each person's day is built from fixed times on a clock plus dice. "With a friend", "short of
food" and "crowded" are labels written next to that day, and nothing in the box makes them true:
- **Partners rarely meet.** A plan can say "eats with her husband", but nothing brings the two to the same spot. Measured by
  where people stand, someone is near the person they are "with" 1.9% of the day.
- **Friendships are random.** They are rolled at random, about one every 11 years of village time. A dead friend is never
  let go of, so the survivor can't make a new friend.
- **Troubles are only lines.** "Counting the loaves" comes back every 5 minutes, and nobody does anything different.
- **Lines come from the wrong person.** A line goes to whoever is on screen next. That's how "Eat up!" lands over someone hoeing.
- **Some days repeat exactly.** Sometimes the village plays the same day twice, same people, same places, same minute.
- **Too fidgety.** People switch tasks every ~40 s at work, eat lunch in 14 s, and do 5–7 chores in the first 20 s of a
  morning. Once a day the whole village switches in the same second for no visible reason.

## What you will see instead

**The village keeps its own time.** When you open the game, it's whatever time it is in the village: work, supper, or night
with everyone asleep. Opening at night follows life-in-the-box's night rule (windows glow, a few night owls).

**Every day is a little different.** No day is ever played twice. From one day to the next everyone's day shifts a little:
someone starts later, takes another path, stops to chat, lingers at the table. The big changes come only from real causes:
a lean winter, a death, a new friendship, a crowded house.

**Families.** Every villager belongs to a household, the 21 background villagers included: a partner, kids, a shared home.
Households eat together, help each other and grieve together.

**Friends are made by living.** Two who saw wood side by side every day become friends. Two who keep clashing fall out. Each
villager has a few friends, some close and some fading, and maybe a rival. Friends meet when both are free.

**Loss lasts.** When someone dies, their close friends and family miss them for about a season. They visit the grave and sit
alone where the two used to sit, and sometimes someone comes to sit with them. Then the missing eases, and new friendships can
grow.

**Some work takes two.** Sawing, carrying long loads, raising a building, the boat and nets, and setting up the market. The
second pair of hands comes from the household, a friend or whoever is nearest and free.

**The whole village moves at once only for a reason you can see or hear:** the morning bell, the lunch call, the supper call,
a festival. Everyone finishes what's in their hands first, then drifts. When a festival ends, the crowd drifts away; it doesn't
vanish in one second.

**Lunch.** Lunch comes at about the same time for everyone, not to the second. People working near the centre eat together at
the eating place. People working further out don't walk back: they eat the lunch they brought from home where they work,
together with the people working around them.

**Calmer days.** One piece of work lasts about a minute or a minute and a half, long enough to follow. It ends for a reason you
can see: the basket is full, the row is done, the call came, the light went. Lunch lasts about half a minute. Mornings have
fewer chores, each done properly. A leader (the priest, the lord) has a normal job, and leading is one part of the day, not a
string of interruptions.

**Troubles are shown first.**
- **Food.** A grown village runs short now and then, say a lean winter every few years. You see it: more people out gathering,
  the market stalls emptier, baskets carried home half full, supper from one big pot. When it's over, it ends visibly: full
  stalls again.
- **No room for another house.** When the village is full, people stop asking for a house. Instead the fullest house gets a
  floor added, or a young family moves out.
- **One line per visit.** Each trouble gets at most one line per opening of the game, said by someone living it (the cook at the
  thin pot, the father on the crowded doorstep). The trouble gets one more line when it's solved ("We've room for the cradle
  now").
- **No new troubles.** Cold, broken tools and sickness are not troubles for now.

**The narrator: who says what.** The narrator is the part of the game that decides which line appears, over whose head, and when.
It picks the person first, then the line:
1. It looks at everyone on screen: what they're doing, who they're with, whether they're named, and whether a trouble touches them.
2. It picks who is most worth hearing. Someone in a festival or ceremony first, then people doing something together, then someone
   working, then someone sitting alone. Nobody walking alone or asleep. The pinned villager comes first, then the other named
   villagers. About one line in three may come from a background villager. The same person doesn't talk again right away.
3. It picks a line that fits that person. Every line carries labels for who can say it ("while dancing", "at a meal", "the
   joker", "lives in the crowded house").
4. If no line fits, nobody speaks. The little chat marks over heads carry on.
5. At night only the night watch, the tavern and the fire talk.

Example: at the festival the dancers are on screen, so a dancer is picked and gets "Round again!". Nothing in the code says
"festival". The same rule puts "Pass the bread" over someone at the table. Ceremonies and the story at the fire already work this
way; this spreads it to all speech.

---

# Part B: how it is built

One loop, seven pieces. The sim's state turns into each day's reasons. The planner places the shared calls and the meetings
first, then each person's tasks. The view draws the bodies. The narrator reads the same reasons and what's on screen. Meetings
feed friendships back to the sim, and tomorrow comes from today.

## B1. The day clock (#1001)
- **The village keeps its own time.** The view day keeps running from where it was; opening the game doesn't reset it to 09:00.
  It still lasts about one sim month (life-in-the-box, Choice 1).
- **A day is never played twice.** The planner's day key counts view days, not sim months. A view day that crosses into a new
  month reads the new season; one that doesn't gets a new key anyway. (Today `NextViewDay` can hand back the same month, and
  `R(key, day, salt)` rebuilds the same day.)
- **Small drift for everyone.** Each person's times, paths, lingers and small choices vary day to day by small dice. This is the
  everyday difference, as the owner chose. Big changes come only from reasons (B2).
- **Built (#1008, 2026-12-15).** The village's clock is worked out from the sim's own time (`LifeClock.VillageTime`): one view day
  per month, each month starting at 09:00 of its own day, so a new box opens in the morning and the day's number is still the
  month's (seasons unchanged). A box opens there, night included; a resume or a time skip moves the view forward to it, never back.
  At midnight the day number only goes up (`NextViewDay`), and the save keeps the last day shown (`SimState.lastViewDay`).
  The drift needed nothing new: #993's per-person, per-day rolls already move everyone's marks; they showed only once days
  stopped repeating. Play tests still open at 09:00 (`PeopleView.OpenAtVillageTime`, off in `OpenSlice`); `OpenBoxAsPlayed`
  and the debug panel's "Village time" open at the village's hour.

## B2. The day's reasons (#1001, #1003)
One record per day that the planner, the lines and the narrator all read, so they can't disagree:
- the season and the weather;
- the town's stock, and its troubles (B7);
- each household's home and how full it is;
- friendships and who is missing someone (B5);
- events, and what was left from yesterday (an unfinished job, a quarrel).

It is read once per day into the day info (like `d.pace`, `d.supper`, `d.season` today, `LifePlanner.Day.cs`). Work picks, use
odds and meals read it from there. **Never** a one-off `if` inside one use.
- **Built, first part (#1009, 2026-12-15).** `DayInfo.reasons` (`LifePlanner.Calls.cs`, `ReasonsOn(day)`): food low, hungry,
  households and the crowded homes (5+), who has been missing someone for 3+ months, and yesterday's quarrels (the same
  `QuarrelDay` roll the relationships use). Read once per day; nothing reads it yet: B4 to B8 do.

## B3. Shared calls (#1004)
The only times the whole village moves together:
- the **morning bell** (the church bell, B88; before a church stands, first light);
- the **lunch call**;
- the **supper call** (`SupperCallHour`, #986);
- **festivals and other big moments**.

Each one has a sign the player sees or hears. At a call each person finishes what they're holding, then goes, so the move spreads
over several seconds. A big moment ends the way a crowd breaks up: the busy leave first, the family and the leader last. A speaker
and the listeners share their start and end, so nobody listens for one second. Everything else happens on each person's own time.
- **Built (#1009, 2026-12-15).** `DayCalls` per day (`LifePlanner.Calls.cs`): with a priest the morning bell is at 05:45 and
  grown-ups come out over 0.6 h after it; without one, first light. The lunch bell rings in a town with a ringer (not on rest
  days, not in the camp) at about 12:00 (each day a little apart); each worker finishes up to half an hour of work, then goes
  to the supper table, the tavern or the gathering place, or eats at work from a basket when that's far. Listeners of a talk
  stay to its end and arrive before it starts (late ones chat instead). A big moment ends with everyone lingering: the busy
  1-4 s, the rest 3-8 s, its own people 8-12 s. Cheat: "Lunch bell". The lunch sign is the bell (decisions.md).

## B4. Tasks (#1005)
A task is: go there, the steps, and a visible reason to end (the basket is full, the row is done, a call, the light). Not hour
blocks cut up by fixed times.
- Aim: work 60–90 s, steps inside it 8–20 s, lunch about 30 s.
- Mornings: one or two chores per person, done properly.
- A role (the priest, the lord) is one task inside a working day ("the round of the town"), not interruptions.
- A festival or scene counts as one task.
- **Built (#1010, 2026-12-15).** The work between two calls is one task (`WorkBlocks`, `LifePlanner.Day.cs`): one site (a job's
  other site takes the whole task when picked; a chore day is two chores), steps of 9-18 real seconds, and a reason on its last
  step (`TaskEnd`: the basket full, with the carry and the tip; the row done; the call; the light). On open ground each step is the
  next row: the view moves them a short way over and back (`PeopleView.RowOver`, rows 0.09 apart). Before, a block of 1.25-2 view
  hours drew its site, chore and carry each time, and the same loop's blocks merged into one pose of up to a minute. The role's
  morning round (the chief's walk, the inspections) is the morning's first task, straight from the door, then work. Dawn: one job
  per lane turn (the chore, 5-10 s, or the water), the others stay in. Measured (`TaskTests`, town / village / camp): work tasks
  median 60 / 75 / 75 s, steps 12-13 s, blinks 2-3 %, every whole task with a reason (the rest end in a quarrel or a role's beat).

## B5. Households and friendships (#999, #1002)
- **Households for everyone.** Every villager, background ones included, has a household: partners, kids, a home. Save data
  changes; the households of a grown box are made on load.
- **Friendships.** Each person has a few ties: family, a few friends, maybe a rival, a master or apprentice. Each tie has a
  strength. Meetings (B6) and work side by side make friendships stronger. Clashes (a quarrel at the stall, one passed over,
  a trouble the other blocks) wear them down. Ties nobody keeps up fade. The sim's random roll can stay as a rare spark, no longer
  the only source. **The view writes life back to the sim** (new): the sim keeps the ties and the view reports the meetings.
- **Loss.** On a death the tie becomes "missed" for about a season: the survivor visits the grave, sits alone at the shared spot,
  and someone close comes to sit with them. Then it eases and frees room for new ties. Fixes today's stuck dead friend.
- **Built (#1012, 2026-12-16): ties grow from life, a loss lasts a season.** The sim keeps a warmth per pair (`SimCore.Ties.cs`,
  saved): each month the view reports who really met (`LifePlanner.MeetingsOn`, the true "with" of B6 plus run-ins, sent by
  `PeopleView` once per view day) and a meeting warms the pair; working the same job warms one workmate each in a month nobody
  watched; a quarrel or a passed-over choice cools; a tie nobody keeps up fades after three months. Friend from 0.5, let go under
  0.25 (no flicker in between), close from 0.75; family is always family. The story roll stays as a rare spark and now skips family.
  friendId and rivalId follow the warmth. A death makes the tie "missed" for three months: the first evening after it and every other
  one the survivor goes to the graves when the evening sits start (family bring a flower; before the evening gathered, the day's last
  carry left no room on most days), then sits out at the evening sit, and every other evening someone close
  (household first, then a close friend) comes and sits with them; then it eases, the late friend leaves the friend's place and the
  room is free. Quarrels happen only once both rivals are done working (a quarrel no longer cuts a late gatherer's last trip).
  New friendships made by life get their own chronicle lines, told in turn.
  Measures: sim test (a grown box, a day a month for a year) about one friend each, two friendships made by life; ten years over
  six seeds, 2-6 friendship lines per seed (dev: 4-5) and weddings 19 vs 18. Life watch (3 town days, before → after): ties among
  the people 5 → 11, partners seen together 33% → 100%, friends seen together 57% (none before); the two ties at the dead are a
  widow's late spouse and a friend still missed (the sim test checks no friend or rival is someone dead over a season). Cheats:
  "Ties: a friend dies / make two friends / show". Grave visit and sit-with reuse existing poses (B94 in animation-specs.md).

## B6. Meetings (#999)
A meeting has a reason, two or more people, a spot, a time, a shape (facing, side by side, a ring) and an end. The planner places
meetings first and fits each person's day around them, so the people really are together. The reasons:
- **Household meals.** Lunch: near the centre, at the eating place together; further out, the lunch brought from home, eaten
  with the people working nearby. Supper: the household together, or the village table on pot nights.
- **Work that needs two:** the saw, long loads, raising a building, the boat and nets, setting up the market.
- **Helping:** someone with a big load, a fallen basket or a frail elder.
- **Teaching:** a kid with a parent or master.
- **Friends meeting.** Friends meet when both are free; rivals cross and bicker.
- **Play.**
- **Passing on news** after something happens.
- **Doing something about a trouble together.**

- **Built (#1011, 2026-12-16): households and meetings.** The crowd get households on load (`CrowdHouseholds`, `LifePlanner.cs`): in
  crowd order an adult opens a house or becomes the open house's partner, kids and elders join it; no save change, the same crowd
  gives the same houses. "With" is now true: a plan names a partner only if that person is really there doing the same kind of thing
  (`LifePlanner.Meetings.cs`: `TrueWith`, checked again at the moment played); if not, someone who is there is picked instead
  (household first, then a coworker, a friend, anyone), and a meal with nobody named finds a household member at the same place. The
  two sit on neighbouring spots (`PlanAll` slots a partner next). The evening sit and the priest's visit to the old go to where the
  other really is. Path run-ins stay for named people; the crowd's households meet at meals and in the evening.
  Life watch (3 town days, before → after): named partner out of reach 34% → 17%; together in small groups 34% → 39%; crowds
  13% → 11%. Play test: a shared meal and an evening sit, the two dolls 0.20 and 0.26 apart (median). The work that takes two (the
  saw, long loads, raising, the boat, the market) needs new animations: #1019, spec first.

## B7. Troubles, shown first (#1003)
A trouble is a reason in B2. It changes what people do, where they go and who with.
- **Food short.** It happens in a grown village now and then: a lean winter every few years, by the sim's own economy and
  seasons, not a scripted event. People gather more; market browsing more often ends without a buy; the stalls thin; supper
  comes from one pot. It ends visibly.
- **Crowded.** One trouble, measured per home (the sim's town-wide `crowded` and the settlement's crowded home become one idea).
  That family sits on the doorstep longer and mends more; the master builder paces the next plot; others carry wood there. With
  no building space left, the town stops wanting a house: the fullest house gets a floor, or a young family moves out.
- **Lines.** At most one per trouble per visit, from someone it touches, while they are living it, after the box has shown it
  for a while; plus one line when it's solved. The 300 s repeat timer (`wantRepeatSeconds`) goes. "We need more hands" goes.
- **No cold, tools or sickness** for now.
- **Debug panel.** Cheats to make the town lean or crowded by setting the sim state, so it can be watched.
- **Built (#1013, 2026-12-16): food short, the lines, the full box.** Owner call: good and poor years. From the village on, food
  comes from the fields (`SimCore.Harvest.cs`): each summer is good or poor (one in four poor, by seed), a poor summer stores
  half, and winter eats from what was stored, so a lean month comes after a poor year and never two in a row. While lean
  (`LeanNow`) people gather at the forest edge before evening and carry it home, market browsing ends without a buy as the
  stalls thin (a buy needs the stall's stock), and supper is the one pot. The lines (`WorldBubbles`): a trouble line waits
  until the box has shown it for 60 s, comes from someone living it right then (gathering, shopping or eating for food; at
  their own crowded home for crowded), once per visit; a trouble that was said and ends gets one solved line. The 300 s
  repeat and "more hands" are gone; a full box stops asking for a house. Crowded homes sit at the door first. Debug row
  "Troubles: a lean winter / crowded / show". The rest of crowded per home (mending, the builder pacing the next plot, a floor
  or a move-out when full) is split to #1022.

## B8. The narrator (#1000, #1002)
It replaces the fixed line order (`WorldBubbles.All`) and the rotation of visible people (`ShowBubble`,
`visibleCrowd[(BubblesShown*7) % n]`) together. They are not patched separately.
1. **Situations.** For everyone on screen: activity or scene step, place, who they're with (B5, B6), the time of day, child,
   adult or elder, job and role, trait, and the troubles touching them (B2). The planner already has all of it.
2. **Pick the person.**
   - Score: a festival or ceremony step first, then people together, then someone working, then someone alone and still.
   - Never someone asleep, indoors or walking alone. At night only the watch, the tavern and the fire.
   - Then the pinned villager, then the named villagers, with about one line in three from background villagers.
   - A gap per person, so the same mouth doesn't repeat.
3. **Pick the line.** Every line pool gets "who says this" labels: activity or scene step, place, job or role, trait, a friend
   or family member present, time of day, age, and the trouble that must be true. A trait line can go to anyone with that trait,
   not just the lowest id. Lines about someone ("The priest wants…") are rewritten so someone else says them.
4. **Silence** when nothing fits. The chat marks and ritual symbols carry on and use the same situations.
5. **Scenes are situations with steps.** Festival lines are labelled with their step (dance, eat, listen) and fall to the dancers
   and eaters. There is no festival special case.
6. Captions with no speaker (story scenes) stay the narrator's own voice.
- **Built (#1014, 2026-12-16): the person first, then the line.** `Narrator` (`View/ShowMe/Core/Narrator.cs`) holds the rules and
  `WorldBubbles.Next(now, moment, situations)` uses them; the director builds a `Situation` for everyone drawn on screen (a staged
  moment's step through `StagedMoments.StepOf`; together = their activity's partner or someone awake and still within a chat
  group's reach; kin = partner, parent, child, the same home, a friend). Every line carries a `Who`: festival and wedding lines
  their step (dance, eat) or any member of the moment; trait lines the trait plus what the line is about (the fire, the market,
  the night watch, farm work); want lines the trouble (B7); the bank's merchant line the market. The fixed line order stays as
  each person's preference among the lines that fit them; the rotation of visible people is gone. The sim-only path (tests, no
  situations) keeps the old picker. The priest's line about the priest is the crowd's now. The chat marks keep the same rules
  (nobody asleep or indoors; at night only the watch, the tavern and the fire). Debug row "Narrator: who may speak / a line now".
  The lifewatch logs each line's labels and each person's step; "Right mouth" checks the labels and the keywords.

## B9. Measuring (build step 1, no behaviour change)
The watch tool (`TownLifeWatch`, `Tools/lifewatch/`) must count what the eye sees before any step can be judged:
- Log what the body is doing as well as the plan.
- Fill the `moment` column.
- Log the partner's distance, the sim state (stock, troubles, homes), who is in frame, and the ties with their strength.
- Run longer, starting part-way through a month.

New lenses:
- **Together:** by distance, by reason and by group size.
- **Right mouth:** whether the line fits the speaker; lines said in the dark or while walking alone.
- **Task length:** with why each task ended.
- **Above-chance switch**, and how long a crowd takes to break up.
- **Ties seen**, and **troubles shown versus said**.
- **Replayed days:** aim 0.

Each step ships with a before/after report and a clip for the owner.

## Build order
Each step is a build issue under milestone "People and narrator".
1. **Measuring** (B9).
2. **The day clock** (B1).
3. **The day's reasons and the shared calls** (B2, B3).
4. **Tasks** (B4).
5. **Households and meetings** (B5 households, B6).
6. **Friendships and loss** (B5 ties).
7. **Troubles shown** (B7).
8. **The narrator** (B8): last, because it can only voice what people really do.

## Rules for every build
- Every behaviour comes from a reason in this spec. Nobody tunes a constant to hit a number, and no special case is added for
  one symptom.
- Tests watch life; they don't force it (#989).
- New things ship with debug cheats (CLAUDE.md).
- New animations (two-hand carries, the grave visit, sitting with a mourner) are specced first and signed off by the owner
  (animation-specs.md, AnimBench, then AnimLab).
