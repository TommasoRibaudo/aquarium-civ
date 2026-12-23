# Animation spec sheets: B1–B71, the staged moments, placed life, people and things (A3, #356; P9, #416; #691)

Status: **draft, waiting for the user** (2026-11-06). One beat sheet per animation of the Visit loop. Design:
[visit-loop.md](visit-loop.md) §2.6 and §4; research [17](../research/17-readable-life-animations.md) §4 (the eight
principles, P1–P8 below) and §5–6. Every number is [est] until it has been looked at in AnimBench and in an AnimLab clip.
**P9 (2026-11-08):** B12–B26 and the shared quadruped (P0) cover the Placed life milestone (#424–#446), in the part
"Placed life" below.
**Batch 3 (2026-11-15):** B29–B71 cover people and things (#692–#695), the fish at the glass (#708) and the nest (#709), in
the part "Batch 3" at the end; the user's checklist is [batch3-approvals.md](batch3-approvals.md).
No Unity was run for this file. File refs are `AquariumCiv/Assets/Game/...` on `vl/visit-loop` at 20dc42e.

The user (2026-11-06): *"The animation needs to be very well done."* Cute, not realistic, but each move shows what is
happening. A doll is about 30 px tall at full-box zoom on a phone, so everything is 1.5–2× real size, and slow
enough to follow.

**Decided:** the spear is thrown and sticks; kids chase the rabbits and play in the woods and the water; puffs are
cartoon-style; how busy the box is scales with its population.
**Not decided (both are written as optional variants; the user picks on a clip):** hugs between peg dolls (B7, C3);
a short hit-stop on key beats (§0.8).

---

## 0. Shared vocabulary (A1's beat kit implements these names)

### 0.1 Units, scale, clock

| What | Value | Source |
|---|---|---|
| Box | 6 × 4.4 u; site cell 0.1 u; pond water 0.08 u below the land | `Sim/Settle/Terrain.cs:95`, `SiteMap.cs:15` |
| Adult doll | 0.213 u tall (body 0.13, head r 0.043), shoulder 0.046 u off centre, arm 0.075 u, tunic r 0.055 u | `View/PegDoll.cs:31-35` |
| Kid doll | × 0.68 (0.145 u tall) | `PegDoll.KidScale` |
| Zoom scale | dolls are × 1.2 at full-box zoom (`CameraReach.DollScale`). **Puffs and arc objects use the same factor** | `View/Light/Core/CameraReach.cs:24-30` |
| On screen | full box: 1 u ≈ 120–140 px, so **0.01 u ≈ 1.3 px**. Smallest motion that reads: **0.025 u (≈ 3 px)**; aim for 0.04 u | [I] |
| Pose units | `DollPose.offset` is doll-local adult units (x right, y up, **z back**: −z is forward), × doll scale × zoom scale. Arm Euler: x = swing forward (0 hangs down, 90 straight ahead, 180 straight up); +z raises the right arm out to the side (left uses −z). Rest (0,0,∓14). `lean` + tips forward about the feet | `View/DollMotion.cs:19-36` |
| Clock | real seconds per view hour: **dawn 10, work 16, midday 25, evening 16.7, night 5** | `Life/LifeClock.cs:29-43` |
| Walk | 0.31 u/s real at work hours (`RealWalkSpeed`) | `Life/LifePlanner.cs:569-574` |

Today's small offsets don't read: the talk bob is 0.006 u (under 1 px), the stalk creep 0.01 u. **Every new offset in
these sheets is at least 0.025 u.**

*Kit (#355):* nothing new: offsets and arm angles stay `DollPose`'s; one-shot beats ride on top of it (`View/Beats/Beat.cs`).

### 0.2 Beat phases
A **beat** is one told-once action: a list of phases, each with a duration, an easing and the pose keys it moves
between. It runs on `since` (real seconds into the beat), like `Knock` and `Peer` do today (`DollMotion.cs:533-567`).

| Phase | What it is |
|---|---|
| `Approach` | walk or turn into place, facing the target |
| `Antic` | anticipation: the wind-up, the opposite way to the act (a crouch before a jump, the arm back before a throw) |
| `Act` | the fast part (a strike, a throw, a lift) |
| `Contact` | **one frame window**: `DollPose.hit` goes 0→1 here and A1's `WorkHit(who, place, style, worldPos)` fires **once** |
| `Hold` | a held pose right after contact (≥ 0.1 s, P8) so the eye catches it |
| `Follow` | follow-through: overshoot and recoil of the doll, and the target's answer playing out |
| `Settle` | back to the idle or the next loop |
| `EndBeat` | the payoff seen **once per loop** (the full bucket lifted, the fish in the basket): P5 |

*Kit (#355):* `BeatPhase` (+ `Done`), `Beat` (`Beat.Step(phase, s, ease, PoseKey)`, `Sample`, `Pose`/`Apply` over the loop pose, `ContactBetween`), `PoseKey`; the Contact sets `DollPose.hit` and `PeopleView.WorkHit` fires once (`HitEdge`, `WorkHitPoint.HitPoint` = the tool's end).

### 0.3 Easing names
`Linear` · `In` (quad, speeds up) · `Out` (quad, slows down) · `Smooth` (smoothstep, today's `Smooth`) · `Snap`
(cubic in; strikes, ≤ 0.15 s) · `Back` (out-back overshoot, s = 1.7; settles, lifts) · `Bounce` (ball landing:
two bounces at 35 % then 12 % height) · `Wobble(A, f, τ)` (damped sine A·e^(−t/τ)·sin 2πft; shakes, quivers) ·
`Pop` (scale 0 → 1.2 → 1 over 0.15 s; something appearing).

*Kit (#355):* `Ease` + `Easing.Apply(ease, u)`; `Easing.Wobble(t, A, f, τ)`, `Easing.WobbleSeconds`, `Easing.Pop`, `Easing.BounceHeight` (`View/Beats/Easing.cs`).

### 0.4 Puff kinds (B1 draws them; one pooled mesh, one draw, like `ChatterView`)
At most 24 live puffs, 160 bits. Flat low-poly bits in palette colours, no alpha: they **shrink to 0** over the last
40 % of their life (cartoon, and it keeps the SRP Batcher path, research 17 §6.6).

| Kind | Bits | Bit size (u) | Launch | Gravity (u/s²) | Life (s) | Colour |
|---|---|---|---|---|---|---|
| `Chips` | 6 (5–7) | slabs 0.028 × 0.012, spin 720°/s | 0.7–1.0 u/s, cone 50° about "away from the cut face", 35–60° up | 3.0 | 0.5 + 0.2 lying on the ground | pale wood, 1 in 3 bark |
| `Dust` | 3–4 round blobs | r 0.02 → 0.05 (`Out`) | 0.15–0.3 u/s out along the ground, rise 0.04 | 0 | 0.45 | dry soil; wet soil when wet |
| `Sparks` | 5 + 1 flash star | diamonds 0.012; star 0.045 for 0.07 s | 0.5–0.9 u/s, cone 30° about up | +2.0 (knap) / −0.6 (fire: floats up) | 0.35 / 0.7 | ember, yellow (gold for the chief, C3) |
| `Droplets` | 6 (4–10) | teardrops 0.016, stretched ×1.6 along the velocity | 0.7–1.1 u/s, cone 35° about up, or **aimed** at a point | 4.0 | 0.4 | pale water blue; `Mud` = brown |
| `Ring` | 1–2 flat rings on the water | r 0.03 → 0.20 (`Out`), line 0.012 → 0.004 | at water level + 0.002 | – | 0.8; the 2nd ring 0.15 s later at 0.7× | white-blue; brown on muddy water |
| `Grass` | 4 blades | 0.022 × 0.006 | 0.4–0.6 u/s, cone 60° about up | 2.5 | 0.4 | season green |
| `Leaves` | 1–3 (6 on a tree fall) | diamonds 0.02 | from the crown, drift 0.1 u/s, flutter roll ±40° at 3 Hz | falls at 0.35 u/s | 1.2 | season leaf |
| `Steam` | 2 blobs | r 0.025 → 0.05 | rise 0.12 u/s, sideways sine 0.02 u | 0 | 1.2 | off-white |
| `Snow` | 5 | cubes 0.014 | 0.6 u/s | 3.0 | 0.4 | white |

*Kit (#355):* not in the kit (B1 #357 draws them); they start from `PeopleView.WorkHit(who, place, style, worldPos)`.

### 0.5 Answers (what the target does; the object owns its answer, The Sims rule)

| Answer | Motion | Default numbers |
|---|---|---|
| `Sway` | rotate about the base, away from the actor, `Wobble` | bush 11°, 6 Hz, τ 0.18 s (≈ 0.5 s visible); tree crown 6°, 4 Hz, τ 0.3 s (raised from 7° / 4° in the batch-1 Editor pass: they didn't read on a phone) |
| `Jolt` | drop 0.012 u and back, `Wobble` 8 Hz τ 0.12 s | tent frame, stone, stash pile |
| `Squash` | scale y 0.88 → 1, `Back`, 0.2 s | basket or bucket set down, the pile when a load lands |
| `Pop` | scale `Pop` | a berry in the basket, a fish, a new accent |
| `Ring` | puff kind above | any water contact |
| `Bolt` | `RabbitHerd.Scare`: ears up `NoticeSeconds` 0.45 s, then flee 1.6 u/s | rabbits (`Sim/Eco/RabbitHerd.cs:425-462`) |
| `Flee` | a frog hops in, a duck paddles off | `View/PondLife.cs:27` (`FrogFlee` 0.32, `DuckFlee` 0.30) |
| `Flare` | fire flames scale 1 → 1.3 → 1, `Back`, 0.35 s, + `Sparks` | the fire |
| `Fill` | the container prop swaps empty → full at contact, with a `Pop` | bucket, basket dots |
| `Turn` | bystanders within 0.8 u face the event for 1.5 s (`PeopleView.LookAt`, `PeopleView.cs:821`) | onlookers |

*Kit (#355):* not in the kit: each answer is its target's view; the shakes use `Easing.Wobble`, `Pop` uses `Easing.Pop`, `Squash` `Ease.Back`.

### 0.6 Arc objects (pooled transforms on parametric arcs, no physics)
`Arc(start, end, h, T, spin, landing)`: position = lerp(start, end, u) + up · 4h·u(1−u), u = t/T (`Linear` in time:
it reads as a throw). `h` is the apex above the straight line. The object's pitch follows the tangent unless `spin`
is set. **Start is the hand** (shoulder + arm, rotated by the pose), end is a real thing. Owned by whoever runs the
beat (play group, hunt plan, fisher), so the planner and the view agree.

| Object | Size (u) | Landing | Used by |
|---|---|---|---|
| `Ball` | r 0.035 (bigger than a kid's head), bright accent | `Catch` (into the arms) or `Bounce` + `Roll` (decelerate to a stop in 0.8 s) | B2 |
| `Spear` | 0.20 long (prop) | `Stick`: stops at the landing tangent clamped to 30–50° off vertical, `Wobble` 6°, 10 Hz, τ 0.25 s | B6 |
| `Berry` | r 0.022 (1.6× the bush dot, `BushView.cs:215`) | `DropIn`: into the basket, basket `Pop` | B5 |
| `Fish` | 0.05 long, silver-blue, two flips (720° pitch) | `DropIn` | B8 |
| `Root` | 0.06 tan carrot | `DropIn` | B5 |
| `Snowball` | r 0.02 | `Burst` (`Snow` puff on whoever it hits) | B2 (stretch) |
| `Splash` | – (a `Droplets` puff aimed at a point) | – | B3 |

*Kit (#355):* `ArcShot.Throw(start, end, h, T, landing, launchAt, spin)`, `Landing` (Catch, Stick, BounceRoll, DropIn, Splash, Burst), `Arc.Sample` → `ArcSample` (position, rotation, `ArcStage`), `Arc.LandedBetween`, `ArcPool` (Launch, Sample, Release, Sweep) (`View/Beats/Arc.cs`). The meshes are the drawer's.

### 0.7 Groups and pairs (shared clock, roles)
A **group** (play group, dance ring, staged moment) or **pair** (talk, hand-over, walk together, hug) holds one clock
`t0`, a beat index, and per member a **role**, a target point and a facing. Members never run their own loop while in
it. Roles:

- Play group: `Chaser` / `Runner` (tag), `Thrower` / `Catcher` / `Fetcher` (ball), `Charger` (rabbit chase),
  `Splasher` (splash), `Seeker` / `Hider` (hide and seek), `Circler` (woods), `Dancer` / `Centre` (ring),
  `Carer` / `Toddler`.
- Pair: `Talker` / `Listener`, `Giver` / `Taker`, `Lead` / `Side` (walk together), `HugA` / `HugB`.
- Onlookers: `Watcher` (`Turn`), `Cheerer`.

*Kit (#355):* `GroupRole`, `BeatGroup.Cue(i, t)` → `MemberCue` (role, target, face, round, since, desync); `RingGroup` (Dancer/Centre, Watcher), `PairGroup` + `PairKind` (Talk, HandOver, WalkTogether, Hug), `ChaseGroup` (Chaser/Runner) (`View/Beats/BeatGroup.cs`).

### 0.8 De-sync and optional variants
- **De-sync (P6):** every doll's loop already gets its own phase (`PeopleView.cs:428`). In a beat, each member also
  gets: a start delay 0–0.6 s, period × (0.9–1.1) and amplitude × (0.85–1.15), all from a hash of its key (never the
  sim's random stream). Two groups of the same game stand at least 1 u apart; if not, the second picks another game.
  **Exempt:** the dance ring and the festival's last cheer move in step on purpose (that's what a ring dance is).
- **`HitStop` (optional, flag, default off):** on a key contact the actor, the target and the arc object freeze for
  **0.1 s**; the puff spawns as the freeze ends. The plan clock keeps running; the view catches up by shortening that
  beat's `Follow` by 0.1 s. Key contacts: spear lands, fish yanked, tag touch, bucket dip, "found!", tree lands.
- **`Hugs` (flag, on since the user's call 2026-11-06):** B7 and C3; the panel can turn it off.

*Kit (#355):* `Desync.Of(key, salt)`, `Desync.InGroup(seed, i, n)` (no three start within 0.15 s), `Desync.InStep`, `BeatHash` (own seeded hash); `BeatFlags.HitStop` (`Beat.Clock`/`Sample(since, hitStop)`), `BeatFlags.Hugs` (`View/Beats/BeatDesync.cs`, `Beat.cs`).

### 0.9 Principle tests (AnimBench; research 17 §4)

| Code | Test (AnimBench, from `track.json`) |
|---|---|
| P1 Touch | on the `hit` frame the hand or tool tip is within **0.11 u** (one doll-width) of the real target |
| P2 Answer | the target's state changes within **0.2 s** after `hit` |
| P3 Animal | every animal within its alert radius of the action reacts |
| P4 Read | (tester, not AnimBench) names the action in a word from a 3 s look at the default camera, sound off |
| P5 End | each loop has one `EndBeat` phase, and it isn't skipped when the block ends early |
| P6 Desync | no 3+ neighbours within 0.6 u share the same style with phases within 0.15 s (exempt: ring, festival cheer) |
| P8 Hold | every `Contact` is followed by a `Hold` ≥ 0.1 s; key offsets ≥ 0.025 u; key arm swings ≥ 40° |
| Arc | an arc starts within 0.02 u of the hand and ends within 0.03 u of its target |

P7 (a story always in view) is the director's (B11) test.

*Kit (#355):* P1 Touch: `WorkHitPoint.HitPoint` is the `worldPos`; P6: `Desync.InGroup`; P8: a `Beat`'s Contact is ≥ `Beat.MinContact` and its Hold is a `PoseKey.Hold` step; Arc: `Arc.Sample` at `launchAt` and just before `LandAt`.

---

## B1. Contact puffs and target shakes (#357)

*Every stroke that hits something makes a puff where it hits, and the thing it hit moves.* Build first: B3–B10 reuse it.

**Common to every sub-sheet.** Source: A1's `WorkHit` (fires when `DollPose.hit` goes 0→1; set today at
`DollMotion.cs:199, 231, 246, 545`, `PeopleView.cs:524`, read by nothing). `HitFx` picks the puff kind from the style
and the place, spawns it at the tool tip (shoulder + arm direction × (0.075 + tool length)), and calls the target's
answer. Cheats: **"Puffs on/off"**, **"Shake all targets once"**. Tests: P1, P2, P8 for every style that sets `hit`;
a pool test (25 hits in one frame → 24 puffs, oldest dropped, no allocation).

### B1.a Chips (the axe, the woodcutter; B10)
| | |
|---|---|
| Actor · target | woodcutter with `Axe` → a real tree trunk (B10); today the fixed `Woods` cell |
| Contact | `Chop` u = 0.74 (`DollMotion.cs:230`); spawn at the axe head, 0.06 u above the ground |
| Answer | `Chips` 6 bits away from the cut face; tree `Sway` 4° (crown only) |
| Hold | the axe stays at the contact angle 0.1 s (`Chop`'s low 40° held from u 0.74 to 0.80) |
| 3-s read | "chopping: chips fly off the tree" |

### B1.b Dust (the hoe, a dig, a set-down, a stamp)
| | |
|---|---|
| Actor · target | farmer `Hoe` → field soil; digger (B5); a load set down at the stash; `Stomp` on dry ground |
| Contact | `Hoe` u = 0.82 (`DollMotion.cs:246`); dig and set-down at their own beats |
| Answer | `Dust` 3–4 blobs at the blade; on a set-down, the pile `Squash` |
| 3-s read | "hoeing: dust at every stroke" |

### B1.c Sparks (the knapper; the fire poke, B9)
| | |
|---|---|
| Actor · target | toolmaker `SitStrike` (Knap) → the stone in their lap |
| Contact | `SitStrike` u > 0.92 (`DollMotion.cs:199`): make it one window 0.92–0.98 so it fires once |
| Answer | `Sparks` (knap gravity) + flash star; the stone `Jolt` (0.006 u: it's small, the star carries it) |
| 3-s read | "someone knaps a stone at the fire: sparks" |

### B1.d Droplets and Ring (water; B3, B4, B8)
| | |
|---|---|
| Contact | the bucket meets the water (B4), a splash (B3), the yank (B8), a stamp in a puddle (`Stomp`, `DollMotion.cs:400`: hit at the bottom of each bounce, \|sin\| < 0.15, at most one per 0.3 s) |
| Answer | `Droplets` + `Ring` on the water surface; `Mud` colours on muddy water and dry-season puddles |
| 3-s read | "splash" |

### B1.e Grass (the spear in the ground; a rabbit's bolt; a kid's tumble)
| | |
|---|---|
| Contact | the spear's `Stick` landing (B6); the first bound of a fleeing rabbit; a kid landing in a tumble (B2) |
| Answer | `Grass` 4 blades, season green |

### B1.f Shakes on targets
| Target | Answer | Notes |
|---|---|---|
| Bush | `Sway` 11°, 6 Hz, τ 0.18 s + 1–2 `Leaves` (none in winter) + its berry dots move with it | bushes are baked into the land's chunk meshes (`View/BoxView.Eco.cs:69-124`): see "Hard in code" |
| Tree | crown `Sway` 4°, 4 Hz, τ 0.3 s + 1–2 `Leaves` | same |
| Tent frame | `Jolt` (#284 hammer `hit`) + `Dust` at the post foot | `Life/LifePlanner.Tents.cs` |
| Stone, stash pile | `Squash` 0.88 → 1 | `CampStash` |
| **Shake all targets once** | every bush, tree and frame in view sways once, staggered 0–0.4 s | cheat |

---

## B2. Kids' play 1 (#358)

The play group (§0.7) replaces the one `Hop` circle (`DollMotion.cs:381-393`, mapped for `Toddle/Play/Dance/Snowball`
at `DollMotion.cs:59`). The planner hands a block of kid `Play` to a group of 2–5 kids at the same place; the group
picks a game the neighbouring group isn't playing. A 1.25–2 h afternoon block (`Day.cs:604-610`) is 20–32 s: a game
plays in rounds inside it. Kids' runs: `Run` with bounce 0.03 u (today 0.022), lean 14°, arm swing 50°.

### B2.a Tag
*One kid chases, the others scatter; a touch swaps who's "it".*
| | |
|---|---|
| Actors · roles | 3–5 kids: 1 `Chaser`, the rest `Runner`s, on open green round the gathering place (radius 0.6 u) |
| Verb → target | the chaser runs at **the nearest runner** |
| Wind-up | the new chaser stands, spins once (yaw 360° in 0.4 s, `Smooth`), bounces twice on the spot (0.03 u, 0.25 s each) |
| Act | chaser runs 0.5 u/s; runners run 0.45 u/s away, zigzag ±25° every 0.5 s; a runner not chased stops and taunts (left arm z −155 ± 20 at 6 Hz, hop 0.02) |
| Contact | chaser within 0.09 u: its right arm shoots forward (x 95, lean 20, 0.1 s `Snap`) → `hit` |
| Answer | the touched runner jolts (Flinch-like: back 0.04 u, squash 0.9, arms up x 70) and squeals (a chatter "!" mark) |
| Hold | both freeze 0.25 s (it's the tag: they look at each other) |
| Follow | the old chaser runs off, arms up (z ∓150), laughing bob 0.015 u at 9 Hz |
| End beat | after 3–5 tags, or the block's end: all drop onto the grass and sit (`Sit`) panting 1.5 s (offset y 0.008 at 3 Hz) |
| Timing | a round 4–7 s; 4–6 rounds in a 1.25–2 h block |
| Prop · arc | none (a kid with a `Stick` keeps it, held) |
| De-sync | roles differ, so nobody is in step; runner speeds × 0.9–1.1 by hash |
| 3-s read | "kids playing tag: one chases, the others scatter" |
| Cheat | **"Kids play: tag"** (gathers 4 kids at the gathering place) |
| Tests | P1 (touch within 0.09 u), P6, P8, a test that the role swaps on each contact |
| Replaces | `Hop` for `Play`; reuses `Run`, the `Flinch` and `Laugh` keys (`DollMotion.cs:484-523`) |

### B2.b Ball
*Two or three kids toss a big ball between them; now and then it bounces away and someone runs after it.*
| | |
|---|---|
| Actors · roles | 2–3 kids, `Thrower` / `Catcher` (/`Fetcher`), a triangle with 0.35–0.5 u sides |
| Verb → target | throw → **the catcher's arms** |
| Wind-up | peg dolls have no legs, so no kick: a two-handed underhand toss. Squash 0.85, lean −8°, both arms back (x −30), 0.3 s `Out` |
| Act | arms swing x −30 → 110 in 0.15 s (`Snap`), hop 0.03 u, lean +12° |
| Contact | release at arms x 80 → `hit` (no puff); the ball becomes an arc object |
| Arc | `Ball` from the hands to the catcher's chest (0.07 u up), h 0.25 u, T 0.75 s for 0.45 u |
| Answer | the catcher lifts its arms (x 120) when the ball is at its apex (anticipation), catches: squash 0.85, step back 0.03 u |
| Hold | 0.2 s ball hugged (`Arms` slot), then it becomes the thrower |
| Miss (1 in 4) | the ball lands 0.15–0.3 u past the catcher: `Bounce` (h 0.09, 0.03) with a small `Dust`, then `Roll` 0.25 u to a stop in 0.8 s; the nearest kid runs, bends (`Lift` bend 0.4 s), throws from there |
| End beat | the block ends: the last catcher holds the ball up over its head (x 170, both arms) 0.8 s |
| Timing | one throw 2.2–3.0 s (by hash), ~10 throws in a block |
| Prop | **the ball is drawn** (today `Prop.Ball` falls to `PropKind.None`, `PeopleView.cs:805`): `PropKind.Ball`, slot `Arms` while held |
| De-sync | throw gaps by hash; two ball groups ≥ 1 u apart |
| 3-s read | "kids throw a ball to each other" |
| Cheat | **"Kids play: ball"** |
| Tests | Arc (hand to catcher's arms), P1, P5, P8; a held ball never shows in two places |
| Replaces | `Hop`; reuses `Lift` (`DollMotion.cs:316`) for the pick-up |

### B2.c Chase the rabbits
*Kids creep up on the rabbits, charge, the rabbits scatter, the kids give up and laugh.*
| | |
|---|---|
| Actors · roles | 2–4 kids, `Charger`s |
| Verb → target | the **real herd**: rabbits on green within 1.2 u of the kids' spot, not a rabbit a hunt has picked (`RabbitView.HuntOn`) |
| Wind-up | sneak: crouch (squash 0.72, lean 18) and creep 0.05 u steps for 1.5 s, one kid points (`Point`, 0.6 s) |
| Act | charge: `Run` 0.5 u/s at the rabbits, arms up waving (z ∓150 ± 20 at 6 Hz) |
| Contact | the first kid within `AlertRadius` 0.55 u of a rabbit → `hit`; `RabbitHerd.Scare` on every rabbit within 0.55 u of any kid |
| Answer | `Bolt`: ears up 0.45 s, then they flee at 1.6 u/s, 3× the kids; `Grass` at each rabbit's first bound |
| Follow | the kids run on 1.5–2 s, slow down (`Out`, 0.6 s), stop; hands on knees (lean 30, arms x 30) panting 1 s |
| End beat | they laugh (`Laugh`, `DollMotion.cs:513`, 1.2 s), pointing where the rabbits went; one may tumble (see the tumble row): lie 0.8 s, `Grass`, up again |
| Tumble (user 2026-11-06 "sometimes"; as built) | about 1 chase in 4 (`BeatHash`, never the sim's stream) one kid, never the one whose charge scares the herd, trips 0.7 s into its charge: stumble (lean 34, arms out x 95, 0.22 s), dive onto its front (lean 80, arms x 165, 0.16 s), the Contact = a `Grass` puff under the chest (a `PlayFx`, not a `hit`), a small Back bounce, lies 0.8 s, up onto its knees (squash 0.8) and up (0.7 s), brushes its tunic 0.8 s; it slides on 0.08 u and stays there. The others face it while they pant and laugh (`Laugh` points), it laughs last where it fell, then all sit. Cheat **"Kids chase rabbits: a kid tumbles"**; clip `358-chase-rabbits-tumble` (`RabbitChaseGame.Tumble`) |
| Timing | 8–10 s. At most once per view hour per herd; never within 0.5 h of a planned hunt near it |
| De-sync | charge starts 0–0.4 s apart; the creep is in no step |
| 3-s read | "kids run at the rabbits; the rabbits scatter" |
| Cheat | **"Kids play: chase rabbits"** (needs rabbits; "Spawn rabbits here" exists) |
| Tests | P3 (every rabbit within 0.55 u bolts), P2, P5 |

### B2.d Toddle
*The baby wobbles after its carer and plops down now and then.*
| | |
|---|---|
| Actors · roles | `Toddler` (baby), `Carer` (`BabyDay`, `Day.cs:571-576`) |
| Verb → target | follows the carer, 0.15 u behind |
| Motion | carer strolls 0.12 u/s; toddler roll ±10° at 2.5 Hz, bounce 0.01 u, arms out (z ∓70) for balance |
| Beat | every 6–10 s a plop: squash 0.75, down 0.03 u, `Back`, 0.8 s sitting; the carer turns, bends (lean 30) and the baby gets up |
| 3-s read | "a little one toddles after a grown-up" |
| Cheat | (part of "Kids play: ...": "Toddle") |
| Replaces | `Hop` for `Toddle` |
| **In the game (user 2026-11-06 "toddling is fine"; as built)** | a baby of 1 to 4 on its carer's carry (#192) toddles instead of riding when the carer's hands are free and they stay about the camp (a walk ≤ 1.2 u); long walks, busy hands, storm and snow: carried; ≤ 3 toddlers a day in the box (#192's cost). The toddler is a kid doll × 0.8: 0.15 u behind and 0.05 u aside of the walking carer, pottering on a 0.17 u arc at their front-left or front-right while they stand or sit (≤ 0.36 u/s); a plop every 6–10 s (no hit), a carer standing within 0.35 u turns and bends. `View/Beats/ToddleFollow.cs`, `Life/LifePlanner.Toddle.cs`, PeopleView; cheat **"Toddlers walk: all"** (adds a two-year-old if none); clip `358-toddle` (the cheat's play-group toddle: `358-toddle-game`) |

### B2.e Dance ring
*Everyone holds hands in a ring that turns as one, steps in and out.*
| | |
|---|---|
| Actors · roles | `Dancer`s on a ring of r = 0.3 + 0.03 × max(0, n − 6) u; optional `Centre` (the couple, C3) |
| Motion | arms out to the side (z ∓95) so hands meet; the ring turns 25°/s; a hop 0.025 u on each 0.5 s beat, **in step** (exempt from P6) |
| Beats | every 4 beats the ring reverses; every 8 beats all step in to 0.6 r with arms up (z ∓160), a cheer bounce 0.035, and out again (1 s) |
| Centre | the couple turns round each other (orbit r 0.06 u, 90°/s), hands joined (right arms x 70) |
| End beat | the ring stops, everyone claps (`Cheer`, 1 s) |
| 3-s read | "people dance in a ring" |
| Cheat | **"Dance ring now"** |
| Replaces | `Hop` for `Dance` (weddings `Scenes.cs:94`, festival `Scenes.cs:186-188`) |

*Stretch (research 17 §5 #11, not in #358):* `Snowball` keeps `Hop` until it gets the same treatment: a throw like the
ball's, `Snowball` arc h 0.12, `Snow` puff on the target kid, who flinches and throws back.

---

## B3. Kids' play 2 (#359)

### B3.a Splash (pond and puddles)
*Two kids splash each other at the water's edge, and one jumps in.*
| | |
|---|---|
| Actors · roles | 2–4 kids, `Splasher`s in pairs facing each other 0.25 u apart, along the bank or in a puddle |
| Verb → target | splash → **the partner**, from **the real water** (pond bank cell, or `PlaceKind.Puddle`) |
| Stance | at the pond: standing 0.03 u into the water (sunk 0.03, not `Swim`'s 0.1); in a puddle: on it |
| Wind-up | crouch (squash 0.85), both arms down and back (x −30), 0.25 s |
| Act | arms sweep forward and up to x 120 in 0.12 s (`Snap`) |
| Contact | at arms x 60 → `hit` |
| Answer | `Droplets` 8, **aimed** at the partner (h 0.12, 0.35 s) + `Ring` at the hands; the partner flinches 0.3 s later (back 0.04, arms up x 70), laughs (0.6 s) and splashes back |
| Big beat | every ~10 s one kid jumps in: squash 0.8 (0.2 s), hop 0.08 u (0.5 s), lands sunk 0.06 with 2 `Ring`s and 10 `Droplets`; frogs and ducks within `FrogFlee` / `DuckFlee` of the splash `Flee` |
| End beat | they wade out and shake off: roll ±12° at 8 Hz for 0.6 s, 4 `Droplets` |
| Timing | an exchange 1.6–2.2 s |
| 3-s read | "kids splash each other at the water" |
| Cheat | **"Kids play: splash"** (at the pond, else the nearest puddle; "Puddles now" exists) |
| Tests | Arc-like: the aimed droplets land within 0.05 u of the partner; P2; P3 (frogs, ducks) |
| Replaces | `Swim` for kids' `Swim`/`Splash` (`DollMotion.cs:410-416`); `Stomp` gets B1.d droplets |

### B3.b Woods games (once there is a wood)
*Two kids chase each other round a real tree trunk, peeking round it; or two duel with sticks.*
| | |
|---|---|
| Actors · roles | 2 kids, `Circler`s (chaser and runner) round **a real grown tree** (one trunk, not the `Woods` cell) |
| Round the tree | both circle the trunk at r 0.12 u, 0.35 u/s; the runner suddenly reverses (0.15 s stop, `Snap` turn); both peek round it: lean sideways (roll 20°) 0.6 s. A catch is a tag (B2.a contact) |
| Stick duel | 2 kids with `Stick`s 0.18 u apart: raise (x 130, 0.25 s), strike (x 70, 0.1 s `Snap`) → `hit` when the sticks cross: a white flash star (`Sparks` star only) and both jolt back 0.02 u; turns alternate, 1.2 s each; ends with both sticks raised high (x 170) |
| Autumn | kicks through fallen leaves: every few steps 3 `Leaves` thrown up |
| 3-s read | "kids play round a tree" / "kids fence with sticks" |
| Cheat | **"Kids play: woods"** |
| Tests | P1 (within 0.11 u of the trunk), P6 |

### B3.c Hide and seek
*One kid counts at a tent with its eyes covered, the others crouch behind bushes and tents; found, they race back.*
| | |
|---|---|
| Actors · roles | 3–5 kids: 1 `Seeker`, the rest `Hider`s |
| Count | the seeker faces **a real tent** (or tree or stash pile), lean 20, both arms up to the face (x 150, z ∓40), bobs 6 times in 4 s (0.01 u) |
| Hide | hiders run to **real cover** within 1 u (bush, tent, trunk, pile), to the far side from the seeker (cover centre + away × (cover r + 0.06)); crouch (squash 0.7, lean 10); every 2–3 s one peeks: sideways 0.04 u + roll 15° for 0.5 s |
| Seek | the seeker turns (0.4 s), walks with `Look` (yaw ±35°, `DollMotion.cs:453`), visits covers nearest first |
| Contact | seeker within 0.15 u of a hider → `Point` at it (x 90) + hop 0.04 u → `hit` |
| Answer | the hider pops up (squash 1.15 stretch, hop 0.05 u, arms up) |
| Follow | both race back to the tent; the first there touches it (arm x 90) |
| End beat | everyone found: all at the tent, cheer once (`Cheer` 0.6 s); the first found counts next |
| Timing | a round 15–20 s |
| 3-s read | "one kid counts at the tent; the others hide behind bushes" |
| Cheat | **"Kids play: hide and seek"** |
| Tests | P1 (hiders within 0.1 u of their cover, on the far side), P5 |

---

## B4. Drawing water (#360)

*Someone kneels at the real water's edge, dips the bucket under, lifts it full and carries it home leaning under the weight.*

| | |
|---|---|
| Actors | an adult with `EmptyBucket` (30 % of adults at dawn, `Day.cs:714-721`; the cook) |
| Verb → target | dip → **the water's edge**: the shore cell next to water nearest the path; the doll 0.06 u from the edge, facing the water |
| Approach | arrive, settle 0.3 s |
| Wind-up | kneel: squash 0.7, down 0.04, lean 30, 0.4 s `Smooth`; the bucket arm forward (x 45) |
| Act | dip: lean 30 → 42, arm x 45 → 60, 0.35 s; the water is 0.08 u below the land, so the bucket also hangs down 0.06 u (a cartoon reach; see "Hard in code") |
| Contact | the bucket's rim meets the water surface → `hit` |
| Answer | `Droplets` 5 + `Ring` (two rings); muddy: `Mud` + a brown ring + one brown `Dust` |
| Hold | 0.6 s under, a wobble on the bucket (±4°, 5 Hz): it's filling |
| Lift | anticipation: squash 0.65 (0.15 s); then lean 42 → −10 in 0.4 s (`Back`), arm to x 20; the prop swaps `EmptyBucket` → `Bucket` / `BucketMuddy` at lift start (`Fill`), 3 drips at 0.2 s intervals |
| Follow | the weight lands: squash 0.92, down 0.01 u, 0.25 s |
| Walk home | a heavy walk: speed × 0.7, body roll 7° away from the bucket, bucket arm straight down (x 0, z 6), bounce 0.006, stride × 0.8 |
| End beat | at home the bucket is set down: `Lift` bend 0.5 s, bucket `Squash`, 2 drops slop over; then it goes in |
| Timing | at the edge: 0.3 + 0.4 + 0.35 + 0.6 + 0.55 + 0.25 ≈ **2.5 s**, plus 0.5 s spare. Today the block is 0.2 h = **2 s at dawn** (10 s per view hour): make it **0.35 h (3.5 s)** (`Day.cs:720`) |
| Prop | `BucketEmpty` → `Bucket` / `BucketMuddy` (`PeopleView.cs:792-793`) |
| De-sync | 2–3 drawers at one bank stand ≥ 0.2 u apart; start delay 0.4–0.9 s by hash; never two dips within 0.3 s |
| 3-s read | "someone kneels at the pond, dips a bucket and carries it home heavy" |
| Cheat | **"Water run now"** (2–3 people with buckets) |
| Tests | P1 (bucket within 0.05 u of the water surface on `hit`), P2, P5 (the set-down), P8 |
| Replaces | the `Stand` fallback for `FetchWater` (`DollMotion.cs:112`); reuses `Lift` (`DollMotion.cs:316`), `Walk` with a new `heavy` flag |

---

## B5. Berries (#361, folds into #288 and #310)

### B5.a Picking
*The picker reaches, the bush shakes, a berry hops into the basket; when it's full, they tip it onto the pile.*
| | |
|---|---|
| Actors | a gatherer with `Basket` (left hand), at **a real bush** (`PlaceKind.BushCell`, 0.17 u off its centre, facing it: `PeopleView.cs:626-632`) |
| Wind-up | arm pulls back to x 40, 0.15 s; then reaches up and in: arm x 40 → 110, lean 32 → 38, 0.35 s `Smooth` |
| Contact | hand at a berry dot (arm x 110) → `hit` |
| Answer | bush `Sway` 11° + 1–2 `Leaves`; the dot leaves the bush |
| Act | the arm snaps back to x 70 (0.12 s `Snap`); a `Berry` arcs from the hand into the basket (h 0.06, T 0.3 s) |
| Hold | basket `Pop`; 0.2 s still |
| Basket | shows 0 → 5 berry dots on top as picks add up (a dot per pick, up to 5) |
| End beat | after 6 picks or at the block's end: stand, hold the basket up a moment (x 120, 0.6 s), carry it to the stash; there tip it: lean 35, both arms x 80, basket rolled 100°, 4–6 `Berry` arcs onto the pile 0.06 s apart (h 0.05, 0.25 s), pile `Squash` |
| Timing | a pick every 2.5 s (today `Pick` waves every 0.95 s, `DollMotion.cs:251-261`); 6 picks ≈ 15 s |
| De-sync | pickers at one bush start 0.8 s apart by slot; never two shakes of one bush within 0.3 s (the second just adds a leaf) |
| 3-s read | "picking berries: the bush shakes, the berry goes in the basket" |
| Cheat | **"Pickers to the nearest bush now"** ("First bush now" exists) |
| Tests | P1 (hand within 0.05 u of a dot), P2 (dot gone and bush sways within 0.2 s), Arc (hand → basket), P5 |
| Replaces | `Pick` for `Gather` at a bush; `Harvest`/`Weed` keep `Pick` |

**As built, the tip at the stash (#361 follow-up, `TipLoad` / `DollStyle.TipBasket`, clip `361-stash-tip`):** a short block at the pile right after the carry (planner: its 1.8 s come out of the work before the carry, the day's other blocks keep their times). The beat runs from the first frame the doll stands still: lift 0.25 s (arms 95), tilt 0.25 s (lean 35, arms 80, basket rolled 100° by `BerryPickView`, it rides on the chest), shake out 0.25 s, then 3 to 5 berries leave the rim 0.06 s apart from 0.5 s (h 0.05, 0.25 s) onto the pile; the first lands at 0.75 s = the pose's `hit`: pile `Squash` 0.88 → 1 (`StashProps.Bump`) + a small `Dust` puff; the basket shows empty; settle to 1.4 s. The spec's "both arms x 80, 4–6 arcs" became 3–5 (the basket holds 5). Roots are tipped the same way. Cheat: "Tip at the stash now".

### B5.b Digging roots (before green; the stream bed)
*Kneeling in the dry hollow, the digger paws at the ground in puffs of dust and pulls a root up high.*
| | |
|---|---|
| Actors · target | everyone at the tribe stage (`Work.cs:129-130`), at the stream bed: a spot chosen per digger along it, not one point |
| Wind-up | kneel: squash 0.7, lean 35 |
| Act | both arms paw in turn (x 40 ↔ 90 at 3 Hz) for 1.5 s; `Dust` on every other down-stroke (`hit`) |
| Contact | the pull: lean 35 → −15 in 0.3 s (`Back`) → `hit`, a big `Dust` (4 blobs, r × 1.5) |
| Hold | the `Root` held up high (arm x 150) 0.5 s |
| Follow | `Root` arcs into the basket (h 0.05, 0.25 s), basket `Pop` |
| Timing | a root every 4 s |
| 3-s read | "digging up roots" (answers #310's "are they gathering food? By the pond?") |
| Tests | P1, P2, Arc |

### B5.c Kids tasting at a bush
*A kid stands at the bush, plucks a berry, eats it and gives a happy hop.*
| | |
|---|---|
| Actors · target | a kid at a bush (`KidBerryPlace`, `Work.cs:70`): `Eat` at a `BushCell` draws `Taste`, standing, not `Sit` |
| Beat | reach to the bush (arm x 100, 0.4 s) → `hit`: bush `Sway` 5°, dot gone; hand to mouth (x 135, 0.5 s); chew bob 0.01 u at 8 Hz, 0.6 s |
| End beat | every 3rd berry, a happy hop 0.03 u with arms out (z ∓90), 0.4 s |
| Timing | 2.2 s a berry (today `Taste` is 1.4 s, `DollMotion.cs:599-607`) |
| 3-s read | "a kid eats berries off the bush" |

---

## B6. The hunt (#362, folds into #283)

*The hunter creeps up on a rabbit, freezes when it looks up, throws; the spear flies and sticks; the rabbits scatter;
on a catch the hunter holds it up and walks home proud.*

| | |
|---|---|
| Actors · roles | `Hunter` (`Spear`); a `Kid` who follows on 30 % of hunts (`Hunt.cs:71`); the **target rabbit** and every rabbit near it; 2–3 people at the fire as `Watcher`s at the end |
| Verb → target | throw → **the real rabbit** at `targetX/Z` |
| Stalk | from 0.75 u out (`StalkRange` 0.5 → 0.75, `Hunt.cs:73`) to the **throw point 0.4 u** from the rabbit (today the lunge point is 0.125 u, `Hunt.cs:237`). Creep steps: crouch (squash 0.72, lean 18), spear low and back (arm x 40); a step of 0.05 u in 0.5 s, then still 0.7 s; 7 steps |
| Freeze | 1–2 times per stalk the rabbit sits up (planned, so view and planner agree): the hunter freezes mid-step until it grazes again (0.8–1.5 s) |
| Wind-up | rise from the crouch (squash 0.72 → 1, 0.4 s); the spear arm up and back (x 165), lean −12, the left arm points at the rabbit (x 90): **hold the aim 0.35 s** |
| Act | throw: arm x 165 → 60 in 0.12 s (`Snap`), lean −12 → 25, a step forward 0.04 u |
| Contact 1 (release) | arm passes x 110 → `hit`; the spear leaves the hand (prop hidden) and becomes an arc object |
| Arc | `Spear` from the hand (~0.2 u up) to the rabbit (catch) or 0.12–0.2 u past or beside it (miss); h 0.15 u; **T 0.45 s** (slower than real, so the eye can follow) |
| Contact 2 (landing) | `Stick`: the spear stands in the ground at 30–50°, quivers (`Wobble` 6°, 10 Hz, τ 0.25 s), `Grass` + `Dust`. `HitStop` variant here |
| Answer: catch | the rabbit jumps 0.05 u and falls on its side (roll 90°, 0.25 s); **every other rabbit within 1 u bolts** (ears up 0.45 s, flee) |
| Answer: miss | the target freezes 0.15 s, then zigzags off (zigzag 0.06 u, up from 0.035, `RabbitHerd.cs:459`); the others within 1 u bolt too |
| Follow: miss | the hunter's shrug (arms out z ∓70, lean −6, today's `Bolt` pose, `PeopleView.cs:527-531`) + one stamp; walks to the spear, bends and pulls it out (lean 30 → −10, `Back`, 0.4 s, `Dust`), walks back |
| Follow: catch | walks to the rabbit, bends (0.4 s) and picks it up |
| End beat: catch | **holds it up** (`HoldUp`, arm x 160, bob, `DollMotion.cs:609-615`) 1.5 s; the kid cheers (`Cheer`), runs over; a slow walk home (speed × 0.8, a proud bounce 0.012, rabbit on the shoulder) with the kid beside (B7 walk together); at the fire the `Watcher`s `Turn` |
| Timing | Stalk 0.5 h (8 s, today 0.3); Strike 0.2 h (3.2 s, today 0.06 h ≈ 1 s); Bolt 0.15 h (2.4 s); HoldUp 0.12 h (~2 s): `Hunt.cs:73` |
| Prop · arc | `Spear` prop → `Spear` arc → a stuck spear (a pooled object until picked up); `Rabbit` on the shoulder (`PeopleView.cs:799`) |
| De-sync | never two hunts within 1 u at once (the planner already staggers them) |
| 3-s read | "a hunter throws; the rabbits scatter" |
| Cheat | **"Slow-mo the next hunt"** (view time × 0.5 from Stalk to HoldUp), plus "Start a hunt now", "Next hunt succeeds / misses" (exist) |
| Tests | Arc (hand → rabbit ±0.03 on a catch), P2 (rabbit answers within 0.2 s of landing), P3 (all rabbits within 1 u bolt), P5, P8 (aim hold ≥ 0.3 s) |
| Replaces | the thrust in `HuntPose` (`PeopleView.cs:511-533`); `Crouch`'s creep (`DollMotion.cs:211-216`) for the stalk |
| **As built (#362, AnimBench-tuned)** | Timings in real seconds, one table for plan and view (`Life/HuntTiming.cs`): rise 0.40, aim hold 0.35, snap 0.12, **release 0.80, flight 0.45, lands 1.25 = Contact** (the hit the grass puff and the rabbit answer), hold 0.35, settle 0.34, Strike 2.0 s. The stalk is 7 × (step 0.5 s + still 0.7 s) + 1–2 freezes of 0.8–1.5 s = 8.4–11.4 s (`HuntStalk`; step dips squash 0.72 → 0.65, leans 20 → 29, rocks ±5° side to side, arms swing; the rabbit sits up in the freeze windows, the plan's, not the view's). The sim settles at the landing; a hit rabbit stays where it fell until the hunter lifts it. Neighbours within 1 u bolt at the **release** (`Field.Knock`: nearest at once, the rest a moment later), the target at the **landing** (`Scare.Hold`, 0.45 s notice, not 0.15: the knock's constant), `ZigZag` 0.06. Hunter: miss = shrug 1.8 s, walk to the spear (stands 0.1 u short), pull 0.8 s (spear back in hand at 0.36 s, dust), walk home; catch = walk to the rabbit, lift 0.8 s, hold up 1.8 s (rabbit in the hand), home at 0.8× with the kid beside (`KidRun`, `KidEscort`). Not built: the fire's `Watcher`s turning; `HitStop` (flag, off); the B7 walk-together beat (the kid just walks a parallel line). |

---

## B7. Talk and pairs (#363)

### B7.a Talk: nod, open hand, shared laugh
*The talker gestures with an open hand; the listener nods; a shared laugh closes the chat.*
| | |
|---|---|
| Actors · roles | `Talker` / `Listener`, swapping each loop step (today's turn-taking, `DollMotion.cs:336-341`, `PeopleView.cs:429`) |
| Talker | bob 0.012 u (today 0.006); every 2nd beat an **open hand** to the listener: right arm (x 70, z 35), roll 4° toward them, 0.5 s |
| Listener | **nods** 0.15 s after each talker peak: lean 4 → 14 → 4 in 0.35 s, twice; squash 0.97 on each |
| End beat | the last 1.2 s: both laugh (bob 0.015 at 9 Hz, roll ±5°, lean −8, arms to the belly x 40, z ∓30) + a laugh mark; then they turn away |
| Timing | a talker beat 1.3 s (today's period) |
| 3-s read | "two people chatting: one talks with a hand, the other nods" |
| Cheat | "Force chat" (exists) |
| Tests | the listener's nod follows the talker's peak by 0.1–0.25 s; P8 |
| Replaces | `Talk` (`DollMotion.cs:329-345`); `Argue`/`Haggle` keep theirs |

### B7.b Hand over
*One walks up, holds a thing out, the other takes it and looks at it.*
| | |
|---|---|
| Actors · roles | `Giver` / `Taker`. Uses: the toolmaker's spear to the hunter (in the hunt's `TakeSpear`, `Hunt.cs:293`); berries; a bowl at the meal (B9) |
| Approach | the giver walks to 0.14 u of the taker; both face |
| Wind-up | the giver holds it out: arms x 80, lean 10, 0.4 s |
| Act | the taker reaches 0.2 s later (arms x 80) |
| Contact | hands meet → `hit` (giver); the prop moves from giver to taker, `Pop` |
| Hold | 0.3 s both holding |
| Follow | the taker lifts it to look (arms x 100 → 60, `Back`); the giver's arms drop, one nod |
| Timing | ≈ 1.4 s after the approach |
| 3-s read | "one hands something to the other" |
| Cheat | **"Hand over now"** |
| Tests | the prop is on exactly one doll at every frame; P1 (hands within 0.05 u) |

### B7.c Walk together
*Two walk side by side, hand in hand, turning to each other now and then.*
| | |
|---|---|
| Actors · roles | `Lead` / `Side`, 0.1 u apart |
| Motion | one speed (the slower × 0.9), **strides in step** (shared stride phase; a pair is exempt from P6); the inner arms out (z ∓40) so the hands meet; heads turn to each other in turn (yaw ±15° every 2 s) |
| Uses | couples, the hunter and the kid home (B6), the wedding walk (C3) |
| 3-s read | "two walk together, hand in hand" |

### B7.d Hug (flag `Hugs`, on: the user, 2026-11-06 "Hugs are fine. Add them.")
*Arms wide, a step in, a squeeze with a little sway, a step back.*
| | |
|---|---|
| Actors · roles | `HugA` / `HugB`: a return from far, a reconcile, a wedding |
| Wind-up | both open their arms wide (z ∓100), 0.3 s, and step in to 0.09 u centre to centre |
| Contact | arms wrap (x 85, z inward ±10) → `hit`; both squash 0.92, lean 10 into each other; the smaller is lifted 0.02 u |
| Hold | 1.2 s, swaying roll ±6° at 1 Hz |
| Follow | step back 0.05 u, arms drop, a tiny hop 0.02 |
| Timing | 2.4 s |
| 3-s read | "two people hug" |
| Cheat | **"Hug now"** |
| **Where (as built, `View/HugDirector.cs`, `Life/HugRules.cs`)** | the wedding's join after the vow (C3, the moment's own); a **reunion**: the hunter home with a catch (CarryBack → Skin at the fire) and their partner, or a kid of theirs, within 1.4 u; a **reconcile**: two rivals whose bicker the leader stepped into, as it ends; a **parent and a kid** at dawn (6:36–8:00) or on the evening green (18:12–19:30), about one day in three for each. Rare on purpose: a pair once a view day, 2 / 3 / 4 / 6 a day in the box (tribe / camp / village / town), never two within 25 s; only people standing free (not working, walking off, in a game or a moment). A grown-up hugging a kid lifts it 0.02 u. Cheats: "Hug now", "Hugs: on/off", **"Hug: parent and kid now"**; clips `363-hug` (reunion), `363-hug-parent-kid` |

---

## B8. Fishing (#364)

*The rod bobs; a nibble; the fisher yanks, a fish flips high out of the water into the basket, and a frog hops away.*

| | |
|---|---|
| Actors · target | a fisher with `Rod` at **a real bank cell** facing the water (today the fixed `Pond` spot, `Work.cs:149-152`); the line's end is 0.25 u out on the water |
| Loop | today's `Fish` (`DollMotion.cs:274-284`): rod out (arm x 118), slow bob, a tug every 4.5 s |
| Wind-up (bite) | every 2–4 tugs (by hash): a nibble: the rod dips twice (x 118 → 100, 0.15 s each) with a tiny `Ring` at the line's end; lean forward 10, 0.2 s |
| Act | the yank: arm x 100 → 165 in 0.15 s (`Snap`), lean −15 |
| Contact | at the top of the yank → `hit`: `Droplets` 8 + 2 `Ring`s at the line's end |
| Arc | `Fish` from the line's end to the basket on the ground 0.08 u left of the fisher: h 0.3 u (a high flip), T 0.6 s, two flips |
| Answer | basket `Pop`, the fish's tail sticks out of it; a frog or duck within 0.5 u of the splash `Flee`s |
| Follow | arms up (z ∓150) and one hop 0.03, 0.5 s |
| Miss (1 in 3 bites) | the fish only clears the water (h 0.05) and drops back: one `Ring`; the fisher slumps (lean 20, arms limp, 0.6 s) |
| End beat | the session ends: the catch on a stick held up (`FishStick`, camp) and carried to the stash |
| Timing | a bite every 9–18 s; the bite beat ≈ 2 s |
| 3-s read | "someone fishing pulls a fish out" |
| Cheat | **"Fish bite now"** |
| Tests | Arc (line end → basket), P2, P3 (frog/duck), P5 |

---

## B9. Meals and the fire (#365)

### B9.a Eating
*Sitting in the ring, people lift food to their mouths and chew; at the end they lean back full.*
| | |
|---|---|
| Actors | everyone at a meal (`Eat` → `Sit` today, `DollMotion.cs:54`) |
| Beat | a bowl in the left hand (arm x 60); the right hand to the mouth (x 40 → 135, 0.35 s), chew bob 0.008 u at 8 Hz 0.6 s, back (0.35 s); every 3–5 s by hash |
| End beat | the meal's last 1 s: lean back −10 with arms out (`Stretch` short), a contented sway |
| 3-s read | "people eating in a ring" |

### B9.b Passing bowls
*One person goes round the ring from the pot, handing each seated person a bowl.*
| | |
|---|---|
| Actors · roles | one `Giver` (the cook or a kid), the seated as `Taker`s |
| Beat | a B7.b hand over at each person, clockwise from the pot, 1.5 s per person (walk 0.2 u + hand over); the taker starts eating once it has a bowl |
| Prop | a new `Bowl` prop (0.04 u; none exists, `PeopleView.cs:762-813`) |

### B9.c Poking the fire
| | |
|---|---|
| Actors · target | someone with a `Stick` → **the fire** |
| Wind-up | stick raised (x 120), 0.3 s |
| Contact | thrust down-forward (x 60, lean 25, 0.15 s `Snap`) → `hit` |
| Answer | `Sparks` (fire, floating up) + fire `Flare` |
| Hold · follow | 0.2 s; pull back 0.4 s |
| Timing | every 5–8 s, one poker per fire |
| 3-s read | "someone pokes the fire; sparks fly up" |

### B9.d The cook stirs
| | |
|---|---|
| Actors · target | the cook with a stick → the pot (`Stir`, `DollMotion.cs:286-295`) |
| Answer | `Steam` 2 blobs at the top of each stir (1.6 s) |
| Beat | every 4th stir, a taste: `Taste` 1.4 s, then one nod |
| 3-s read | "the cook stirs a steaming pot" |

Cheat: **"Meal now"**. Tests: P2 (fire flare within 0.2 s of the poke), P5 (the meal's end), P6 (eaters' hand-to-mouth out of step).

---

## B10. Felling (#366; may wait for the felling decision, keepers-hands §8.3)

*The woodcutter chops a real tree: chips fly and the crown shakes; now and then the tree creaks, tips slowly and falls,
and is cut into logs that are carried off.*

| | |
|---|---|
| Actors · target | a woodcutter with `Axe` at **a real grown tree** 0.14 u from the trunk (today the fixed `Woods` cell) |
| Chop | today's `Chop` (`DollMotion.cs:218-235`, period 1.15 s); contact u 0.74 → B1.a: `Chips` + crown `Sway` 4° |
| Hold | the axe "bites": arm still 0.1 s |
| Pause | every 4–6 chops, a breather: arm to the brow (x 150) 0.6 s |
| The fall (rare) | the tree creaks: 3 hard shakes (8°); the cutter steps back 0.15 u, `Point`s and a "!" mark; the tree tips about its base 0 → 88° in 1.6 s (`In`: slow start, fast end) |
| Landing | big `Dust` (8 blobs, r × 2) + 6 `Leaves`, a bounce 3° (`Back`, 0.3 s); everyone within 0.8 u `Turn`s. `HitStop` variant here |
| End beat | the trunk is cut into 2–3 logs (3 chops each, `Chips`), and 1–2 people carry them off (`Log`); a stump stays |
| Timing | a fall at most once per view day per wood [est] |
| 3-s read | "chopping a tree" / "a tree falls" |
| Cheat | **"Fell a tree now"** |
| Tests | P1 (axe within 0.11 u of the trunk), P2, P5 |

---

## B11. The background-life director (#367)

*There is always one story on screen to watch; a small camp is calm, a town is busy.*

> **Changed 2026-12-14 (#989, owner: "calm counts").** Calm is life, not a gap to fill: sitting out, a chat, sitting together, a visit, listening, a stretch or a nap **count** as a story in view. The intervals double (40 / 30 / 20 / 12 s) and there is no floor below town size (town: 2). The director only fills a view where nobody is doing anything. The rest of this section is the original spec.

**What counts as "a story in progress"**: an actor, a verb, a real target and an answer, mid-beat, inside the camera's
view (inset 10 %), in daylight. Each counts once for its length:

| Counts | Doesn't count |
|---|---|
| a hunt from Stalk to HoldUp · a play-group game · a water draw (kneel to lift) · picking with picks · digging roots · a fishing bite · felling · tent raising · a hand-over, a hug, a walk together · a meal's bowl round · a staged moment (C3) | sitting, standing, a lone walk, sleep, a chat without a B7 beat, a loop with no target |

**The rule**: every **3 s** the director counts stories in view. If fewer than the floor for the population, it starts a
cheap one near the camera's focus, in this order, first that's possible: kids chase the rabbits (kids and rabbits in
view, no hunt near) · a kids' ball game · a water run (dawn and morning, water in view) · a hand-over between two
adults close by · a fisher's bite now · a pick (a gatherer to a bush in view).

**Never**: interrupt a hunt or a staged moment; the same kind twice in a row; a kind again within 30 s; take a
worker off their block for more than 0.5 view h (it borrows kids at play and idle adults first); start anything at night.

| Population (research 16 §4.2) | Floor of stories in view | A new one starts about every | Feel |
|---|---|---|---|
| Tribe (≤ 6) | 0; start one if none for 20 s | 20 s | calm |
| Camp (6–10) | 1 | 15 s | |
| Village (10–22) | 1–2 | 10 s | |
| Town (22+) | 2–3 | 6 s | busy |

Linear between rows (as the moment director). Cheat: **"Story density: off / normal / high"** (high = 2× the rate,
for the tester). Tests (SimTests, pure): with a fixed view rect and population, the seconds with no visible story stay
under 20 / 15 / 10 / 6 per minute; no kind repeats back to back. The user signs off the feel.

---

## C3. Staged moments (#370)

Played from C2's queue with the beats above. Each has a cheat.

### C3.a The wedding, organised because the Keeper showed up
*A kid spots the Keeper and runs to tell; everyone gathers; the couple walks in hand in hand through a cheering
aisle; a ring dances round them; they wave to the glass.*
| Beat | What | Time |
|---|---|---|
| 1 Spotted | a kid looks up at the glass (`LookUp`), points, runs to the fire with a "!" mark | 3 s |
| 2 Gather | people stop work and walk to the gathering place; some carry logs for the fire | 8–12 s |
| 3 Aisle | two rows face each other 0.3 u apart; the couple walks in (B7.c) | 4 s |
| 4 Cheer wave | each person `Cheer`s as the couple comes within 0.2 u, so a wave runs down the aisle | (with 3) |
| 5 Vow | at the fire the couple face each other; the chief or an elder `Bless`es (`DollMotion.cs:427`) | 2 s |
| 6 Join | both hands joined (arms x 75) and a hop together; **or the hug (B7.d) if `Hugs` is on** | 2 s |
| 7 Dance | the ring (B2.e) round the couple; kids run in and out | 12–16 s |
| 8 End beat | the couple face the glass and `Wave`; everyone waves to the Keeper | 2 s |

3-s read: "everyone dances in a ring round two people". Cheat: **"Wedding now (the Keeper arrived)"**. Replaces the
procession/dance split at `Scenes.cs:91-100`.

### C3.b The newborn held up to the glass
*A parent carries the baby to the glass and lifts it high; the family cheers behind; the kids press their hands to the glass.*
| Beat | What | Time |
|---|---|---|
| 1 Walk | the parent walks to the glass with the baby in the arms; the family behind | 4 s |
| 2 Wind-up | baby lowered to the chest, squash 0.9 | 0.4 s |
| 3 Lift | both arms up (x 165), the bundle high, a slow sway ±4°; the family `Cheer`s; kids `PressHands` (`DollMotion.cs:467`) at the glass beside | 2.5 s |
| 4 End beat | cradle (arms x 60) and `Bow` | 1 s |

3-s read: "a parent holds a baby up to the glass". The bundle must be ≥ 0.06 u to read. Cheat: **"Newborn to the glass now"**.
Replaces the `Visit` at `Scenes.cs:101-110`.

### C3.c The new chief
*The new chief walks through the ring to the seat; everyone bows in a wave; the gold mark pops on.*
| Beat | What | Time |
|---|---|---|
| 1 Gather | a ring at the fire | 6 s |
| 2 Hand over | the old chief (if alive) hands the headband over (B7.b); else the elder `Bless`es | 1.5 s |
| 3 Seat | the new chief sits, then stands and gives a `Speech` | 3 s |
| 4 Bow wave | everyone `Bow`s, nearest first, 0.12 s apart by distance | 2 s |
| 5 End beat | the gold accent `Pop`s on (scale 1.3 → 1) with gold `Sparks`; `Cheer` | 1 s |

3-s read: "everyone bows to one doll at the fire". Cheat: **"New chief now"**. Extends `RoleMoment` (`Scenes.cs:130-133`).

### C3.d The festival
*Everyone brings something, the fire flares, the chief speaks, the whole camp dances, eats, and jumps together at the end.*
| Beat | What | Time |
|---|---|---|
| 1 Set-up | baskets and logs carried to the green and set down (`Squash`) | 10 s |
| 2 Flare | the fire `Flare`s big (scale 1.6), lots of `Sparks` | 1 s |
| 3 Speech | the leader's `Speech`; everyone listens (`Scenes.cs:111-120`) | 3 s |
| 4 Dance | a big ring (B2.e); kids play ball and tag round it (B2) | 20 s |
| 5 Meal | bowls passed (B9.b), eating (B9.a) | 15 s |
| 6 End beat | everyone jumps at once (`Cheer` hop, in step, once) | 1 s |

3-s read: "the whole camp dances round a big fire". Cheat: **"Festival now"**.

---

## Placed life (P9, #416)

Beat sheets for every scene ticket of the **P9 Placed life** milestone. Design:
[placed-life.md](placed-life.md) (the jar, the ladder, the numbers); research
[18](../research/18-placed-life-and-ecosystems.md) §3, §5 and [19](../research/19-wolves-and-the-first-dogs.md) §5–§7.
Every number is [est] until AnimBench and an AnimLab clip. File refs are `AquariumCiv/Assets/Game/...` on `dev` at
008d66a. The default camera frames the camp (dolls ~55 px on a 2556-px phone, decisions.md 2026-11-06), so 0.01 u is
about 2.5 px there; the 0.025 u floor of §0.1 still holds, and every beat below is written to read at that camera with
the sound off.

**Rules every sheet keeps (user, 2026-11-07 and 2026-11-08):** no blood, ever (a caught animal lies still; a wolf kill
happens behind a bush) · **a wolf never touches a person** and **is never killed** · wolves never come in among the
tents (the closest they get: the bone spot, the rack at the camp's edge, the eyes at the firelight's edge) · one berry
thicket, never built on · no fishing before fish are placed · a placement is a ghost first, then a second tap · the
jar waits for the Keeper.

**Two distances used below:** the **tent ring** is the circle round the fire that holds every tent, plus 0.25 u; the
**firelight's edge** is 1.0 u from the fire at night. Wolf paths are planned outside the tent ring; the planner rejects
any wolf point inside it (tested in B21–B23 and B26).

### P0. The shared quadruped (#425)

Deer, wolves and dogs are **one procedural four-legged doll** (research 19 §11), built like `RabbitDoll`
(`View/RabbitDoll.cs`): low-poly boxes and icos from the palette, one mesh per look, pooled, posed by a small
`QuadPose` (body pitch and bob, head yaw and pitch, leg phase, tail angle, ear angle). No skinning.

| Part | Deer | Wolf | Dog (generation g) | Pup |
|---|---|---|---|---|
| Shoulder height (u) | 0.15 (stag 0.16) | 0.10 | 0.10 → 0.09 | 0.05 |
| Body length (u) | 0.20 | 0.16 | 0.16 → 0.14 | 0.08 |
| Leg length / body | 0.75 | 0.6 | 0.6 → 0.5 | 0.45 |
| Head | long, slim | long muzzle | muzzle × (1 → 0.8) | round, big (× 1.4) |
| Ears | wide, upright | upright, pointed | droop 0 → 1 | upright, big |
| Tail | short white flag | long, hanging straight | curl 0 → 1 (up over the back) | stub |
| Coat | fawn, pale belly; **white stag**: off-white, a gold glint in the eye | grey with a darker saddle; **the grey wolf** (B22) a pale silver face; **white wolf**: white | patch 0 → 1 (piebald blotches) | grey fluff |
| Extra | antlers (stags; size by age), white rump | eyes catch the firelight at night (an unlit emissive dot pair, 0.012 u) | hide collar (from stage 2) | — |

**Drift:** each dog generation adds 0.25 to `earDroop`, `patch` and `tailCurl` (capped at 1) and takes 0.05 off the
muzzle, with ±0.1 from a hash of the dog, so litter-mates differ. Generation 4 looks like a dog (research 19 §7). The
first pup is generation 0: a wolf.

| Gait or pose | Motion | Used by |
|---|---|---|
| `Walk` | 4-beat leg swing, 1.6 steps/s, body bob 0.008 u | all |
| `Trot` | diagonal pairs, 2.6 steps/s, bob 0.015 u; wolves trot in a line, 0.12 u apart | wolves, dogs |
| `Graze` | head down to the ground (0.6 s `Smooth`), small head nods, a step every 3–5 s | deer |
| `Alert` | head up and turned to the cause in 0.25 s (`Snap`), ears forward, tail flag up (deer), still 0.6–1.5 s | all: **the answer to a person, a wolf or a knock** |
| `Bolt` | deer: bounds for 3 s at 1.4 u/s, white rump flashing, leaps of 0.04 u; wolves: a flat run at 1.6 u/s | all |
| `LieDown` | front legs fold, then back, 0.6 s; head on the paws | all; a hunted deer lies on its side (roll 90°, 0.3 s) |
| `Drink` | front legs splay a little, head down to the water line (−0.08 u, see Hard in code item 7), lapping nod at 2 Hz; lifts between sips | deer, wolves |
| `SitHowl` | sit (0.4 s), muzzle up to 70°, hold 2–3 s with a slow chest swell; others join 0.4–1.0 s apart. A bark is a 0.15 s head jab, twice | wolves, dogs |
| `PlayBow` | front low (body pitch −20°), rump up, tail wag at 3 Hz, then a hop sideways 0.04 u | pups, dogs, kids' play |
| `SleepCurl` | lying, body curved into a ring, tail over the nose; a breath bob 0.004 u every 3 s | dogs by the fire, pups at the den |
| `Sniff` | head down 0.3 s, three quick nods, head up | arrivals, the dog tracking |

3-s read targets: a deer reads as **long legs plus antlers or a white rump**; a wolf as **grey, low, tail down**; a
dog as **floppy ears and a curled tail**. Tests: AnimBench holds each gait 3 s and the tester names it at the default
camera (P4). The rabbit keeps its own doll.

---

## B12. Arrivals: placing life, and the waiting hint (#424)

### B12.0 The ghost and the drop (every species)
*You pick the species and tap a glowing spot; faint outlines of the group show there; tap again and they arrive.*
| | |
|---|---|
| Ghost | first tap on valid ground (the glow, #423): the founding group drawn as **flat pale outlines** on the ground (a palette tint at 60 % value, no alpha; `Pop` in 0.15 s), breathing scale 1 → 1.04 over 1.2 s. Another tap on the glow moves the ghost there (a 0.2 s `Smooth` slide). A tap off the glow leaves the ghost where it is and gives a tiny `Dust` "no" at that spot (no sound, no text) |
| Confirm | a tap on the ghost (or the "Place" chip) → **Contact**: the ghost `Pop`s out and the species' arrival beat (B12.a–f) starts on the same frame |
| Camera | `BoxCamera.NudgeToward` the spot, as the first rabbit's sign does (`View/RabbitView.cs:251`) |
| People (the first-mist rule) | within 0.5 s everyone awake within 2.5 u `Turn`s to the spot (`PeopleView.LookAt`, `View/PeopleView.cs:1221`); the nearest grown-up `Point`s for 1.5 s; one kid runs toward it, stops at 0.4 u and `Cheer`s; 2–3 others walk to 0.6 u and stand watching for 4 s. At night the people's reaction waits for dawn (the arrival itself doesn't) |
| Glass voice | one line per species (placed-life.md has the lines), after the arrival's end beat |
| End beat | the arrival's own (below); then the people drift back to work over 3–5 s, not all at once (§0.8) |
| Timing | ghost to confirm: the player's; arrival 2–6 s by species; reaction 6–8 s |
| 3-s read | "something new came into the box, and the people run to see" |
| Cheat | **"Place X here"** (skips the ghost), **"Ready every jar"** |
| Tests | P2 (the arrival starts ≤ 0.2 s after the confirm), P3 (every person within 2.5 u turns); the ghost never shows off the glow |
| Builds on | the first rabbit's sign (`View/RabbitView.cs:226-252`: `Planner.React(KeeperGesture.Sighting)`, `LookAt`, the camera nudge), which this replaces for rabbits |

### B12.a The berry thicket
| | |
|---|---|
| Arrival | three bushes **push up from the soil** at the spot, 0.15 u apart, 0.3 s after each other: `Dust` at the base, the bush scales 0 → 1.15 → 1 (`Back`, 0.5 s), a `Leaves` puff (3) on top, one `Sway` of 6° |
| End beat | the berries show: dots `Pop` on a few at a time over 1 s |
| Then | the thicket spreads only inside its own area (~20–25 bushes, placed-life.md): a new bush at its edge pushes up the same way, at most one a season. Nobody builds on the area |
| 3-s read | "bushes grew where the Keeper tapped" |

### B12.b The rabbits
| | |
|---|---|
| Arrival | a pair drops lightly from above the rim: each falls 0.4 u in 0.5 s (`In`), lands with a `Bounce` (35 %) and a `Grass` puff, then **shakes off** (body roll ±12°, 8 Hz, τ 0.15 s, ears flapping), sits up and looks round (`Alert`), and hops 2–3 hops apart (`RabbitHerd.HopLen` 0.12 u, `Sim/Eco/RabbitHerd.cs:30`) |
| End beat | both graze; the rabbit tracks (#282) show from now on |
| 3-s read | "two rabbits dropped in" |
| Replaces | rabbits arriving by themselves (`Sim/Eco/EcoModel.cs:587-589`) and the tracks-first sign |

### B12.c The deer
| | |
|---|---|
| Arrival | the stag steps out of the trees nearest the spot (or the box's back edge if no tree is within 1 u), **walks** to the spot, stops, `Alert` 1.5 s with the ears turning; the two does follow 1.0 s and 1.6 s behind |
| End beat | the stag lowers its head to graze; one doe keeps watching the camp (`Alert` held 2 s), then grazes |
| Timing | 5–6 s from the trees to grazing |
| 3-s read | "deer walked out of the wood" |

### B12.d The ducks
| | |
|---|---|
| Arrival | a pair glides down from above the rim onto the water: a shallow glide from 0.5 u up (1.2 s, `Out`), feet forward, then **lands with a skid** of 0.15 u along the water: two `Ring`s and `Droplets` (6) |
| End beat | both shake their tails, then paddle a slow circle; one dabbles (tail up, as `View/PondLife.cs:17` does today) |
| 3-s read | "two ducks landed on the pond" |
| Replaces | `PondLife`'s ducks shown by pond size (`DuckPondCells` 20 / 40, `View/PondLife.cs:26`); the view now draws the sim's stock (#421) |

### B12.e The fish
| | |
|---|---|
| Arrival | **the bag**: a clear, slightly blue bag (a squashed icosphere 0.08 u with a tied top) drops onto the water at the spot (`Bounce`, `Ring`) and **floats** 3 s, bobbing (`Wobble` 0.01 u, 1.5 Hz), 6 small dark fish shapes circling inside. Then the knot opens (a 0.2 s `Pop`), the bag tips and **sinks out of sight** in 0.6 s |
| End beat | 6 fish shadows fan out under the water from the spot over 1.5 s (B16.a), with 2 `Ring`s |
| Note | the aquarium way of adding fish (research 18 §3.1); the bag never stays on the water |
| 3-s read | "a bag floated on the pond and fish came out" |

### B12.f The wolves
| | |
|---|---|
| Arrival | at the den spot (the far wood, placed-life.md) **two grey shapes trot out of the trees** 0.3 u, stop, `Sniff` the air (muzzle up, two nods), look toward the camp 1.5 s (`Alert`), then lie down at the den mouth |
| People | the B12.0 reaction, **quieter**: they turn and stand still; nobody runs toward it; a grown-up puts a hand on a kid's shoulder (arm x 70, 2 s) |
| End beat | **the first howl that night**: at the first dusk after placing, B21.a plays by itself (it doesn't wait for the Keeper: a howl carries) |
| 3-s read | "two wolves came out of the far wood" |

### B12.w The waiting hint (a jar is ready and you haven't placed it)
*The people show they feel something missing, a little more the longer the jar waits.*
| | |
|---|---|
| Rule | at most one hint scene per visit, in daylight, started by the B11 director as a cheap story (it counts as one). Its stage grows with time ready: stage 1 in the first game year, stage 2 after, stage 3 after 2 years |
| Thicket | stage 1: a gatherer with an empty `Basket` stands at the meadow and looks round (head yaw ±40°, 2 s); stage 2: two gatherers, one shrugs; stage 3: a kid pulls at the grass and pretends to eat it |
| Rabbits | stage 1: a hunter crouches at the meadow's edge, spear low, looking (`Crouch`, 4 s), then stands and shrugs; stage 2: two hunters, one points at empty grass; stage 3: kids play "rabbit" (one hops, the others chase: `ChaseGroup` with a kid as the runner) |
| Deer | a hunter stands at the wood's edge looking in (head sweep, 3 s); stage 3: a kid holds two sticks up as antlers |
| Ducks · fish | a kid sits at the empty bank, drops a pebble in (`Ring`) and watches it; stage 2: a grown-up kneels and looks into the water; stage 3: someone stands in the shallows with a spear, waiting, then walks out |
| Wolves | none: nobody misses wolves. The kit's dot is enough |
| 3-s read | "they're looking for something that isn't there" |
| Cheat | **"Hint now"** (stage 1–3) |
| Tests | never two hints in one visit; none at night; none for wolves |

---

## B13. The deer hunt, the carry, the feast and the antlers (#426)

**Decided in this sheet [est]:** the deer hunt uses **bows** (research 18 §5.3: "bows on their backs", and deer make
"the bow a craft"); the rabbit hunt keeps the thrown spear (B6, the user's call). The first deer hunt shows the first
bows.

### B13.a The hunt
*Two or three hunters leave in a line, creep to the wood's edge, freeze when the stag looks up, shoot; on a hit the
herd bolts and the stag lies down; on a miss the arrow thunks into a tree.*
| | |
|---|---|
| Actors · roles | 2–3 `Hunter`s with a `Bow` (a new prop: a 0.16 u bark-coloured arc with a string line); the **target deer** (the stag on the first hunt, later a buck or a young male; no does in spring once the restraint beat has played); the herd |
| Verb → target | shoot → **the real deer** |
| Approach | they leave the camp in a line, 0.15 u apart, bows on their backs; 1.2 u from the herd they crouch (squash 0.72) and the lead **points** (arm x 90, 1 s); the others nod |
| Stalk | as B6 (`Life/HuntTiming.cs:46-47`: 7 steps of 0.5 s plus 0.7 s still), side by side 0.2 u apart, from 1.0 u to the **shot point 0.6 u** from the deer |
| Freeze | 1–2 times the stag lifts its head (`Alert`) and **everyone** freezes mid-step until it grazes again (0.8–1.5 s); planned, so view and planner agree (as B6) |
| Wind-up | the shooter rises to one knee; the bow comes up (left arm x 90 holding it), the right arm draws back (x 80, z −40); **hold the aim 0.5 s** |
| Act · Contact 1 | release: the string arm snaps forward in 0.1 s → `hit`; the arrow leaves |
| Arc | `Arrow` (new arc object: 0.12 u, thin; a feathered end once the ducks give feathers, B15.b) from the bow to the deer (hit) or 0.15–0.25 u past it into a trunk (miss); h 0.06 u; **T 0.4 s** |
| Answer: hit | the deer jumps 0.03 u, stumbles three steps, **lies down** on its side (`LieDown`, 0.3 s) and is still. No blood; no arrow shows in it (the arrow vanishes at contact). **The rest of the herd `Bolt`s** into the wood (3 s, white rumps) |
| Answer: miss | the `Arrow` lands `Stick` in a trunk (`Wobble` 6°, 10 Hz, τ 0.25 s) with 2 `Chips`; the whole herd `Bolt`s; the hunters stand and **shrug** together (B6's shrug, `HuntTiming.BoltSeconds` 1.8 s) and walk over to pull the arrow out |
| Follow: hit | the hunters walk to the deer; one kneels and lays a hand on its neck (arm x 60, 1 s: a thank-you); one runs back to the camp for the pole (B13.b) |
| Timing | approach 6–10 s; stalk 8–12 s; the shot 1.5 s; the carry starts ~6 s after a hit |
| Rules | after the restraint beat, no deer hunt in spring; never at the water (B14.a); never below the deer's floor (#422) |
| De-sync | one deer hunt at a time; never while the pack hunts (B20) within 2 u |
| 3-s read | "hunters with bows creep up on deer" |
| Cheat | **"Deer hunt now"**, "Next hunt hits / misses" |
| Tests | Arc (bow → deer ±0.03 on a hit), P2 (the deer answers ≤ 0.2 s), P3 (every deer within 1.5 u bolts), P8 (aim hold ≥ 0.3 s), no hunt below the floor |
| Builds on | B6 (`Life/HuntTiming.cs`, `View/Beats/HuntBeats.cs`, `View/HuntStage.cs`); new props `Bow` and `Pole`; new arc `Arrow` |

### B13.b The pole carry
*The stag hangs from a pole between two hunters, legs up, and they walk it home.*
| | |
|---|---|
| Beat | the fetcher comes back with a `Pole` (0.35 u); two hunters kneel and tie (both arms x 60, a 1.5 s fiddle), then stand together (`Back`, 0.5 s): the deer hangs under the pole, legs tied up, swaying ±6° at 1 Hz |
| Walk | home at 0.7× speed, the two in step on purpose (they carry one thing), bob 0.015 u; the third hunter walks ahead carrying the bows |
| End beat | they set it down by the fire (`Squash` on the deer, `Dust`); everyone in the camp `Turn`s and the kids run up |
| 3-s read | "two hunters carry a deer on a pole" |
| Tests | P5 (the set-down happens); the pole's ends stay in the hands (within 0.02 u) for the whole walk |

### B13.c The feast
*That night the fire is bigger and there is dancing.*
| | |
|---|---|
| Beat | at dusk the fire `Flare`s and stays at scale 1.3 for the evening; a spit over it (two forked sticks and a bar, a roasting shape turning slowly); B9.b's bowl round (`View/Beats/MealBeats.cs`) with meat; then a dance ring (B2.e, `RingGroup`) for 12–16 s |
| End beat | the shooter stands in the middle of the ring (`Centre`) and the others `Cheer` |
| Rule | a held moment (C2's queue): only the **first** deer hunt gets the staged feast; later hunts get the meal only |
| 3-s read | "a big fire and a dance after the hunt" |
| Cheat | **"Deer feast now"** |

### B13.d The antlers over the chief's tent
| | |
|---|---|
| Beat | the next morning the chief and the shooter carry the antlers (a prop, 0.12 u wide) to the chief's tent; the shooter steps up on a log (+0.05 u), raises them (arms x 170) and sets them over the door (`Jolt` on the tent) |
| End beat | everyone near `Cheer`s; the antlers stay for the life of the camp (a consequence prop like `ConsequenceKind.Feather`, `View/ConsequenceProps.cs:26`) and move to the chief's hut in the village |
| 3-s read | "antlers go up over a tent" |

### B13.e The shed antler (spring)
| | |
|---|---|
| Beat | once each spring after the first deer: a kid in the wood bends (lean 35, 0.4 s), lifts an antler (`HoldUp`, arm x 160, 1.5 s) and runs back to the camp holding it high; a grown-up takes it and turns it in the hands (1 s) |
| End beat | the kid `Cheer`s; the antler goes onto the stash pile (`Squash`) |
| 3-s read | "a kid found an antler and runs home with it" |

---

## B14. Dawn at the pond and the white stag (#427)

### B14.a Dawn at the pond
*At first light the does come to drink; whoever is awake stops and watches; a kid holds very still.*
| | |
|---|---|
| When | dawn (view hours 5–7), about every 3rd day with deer and a pond; never while a hunt runs |
| Deer | 2–3 does walk from the wood to the nearest bank and `Drink` 6–10 s, lifting their heads between sips; one `Alert`s at a person for 1.5 s, then drinks again |
| People | everyone awake within 2 u stops (their block pauses for up to 0.5 view h, as B11 borrows) and `Turn`s; a kid within 1 u freezes in a crouch (squash 0.8, arms in) and **holds still** until the deer leave; a grown-up holds a finger up (arm x 140, 1 s: "shh") |
| Rule | **nobody hunts at the water** (a people's rule, placed-life.md): the hunt planner never targets a deer within 0.5 u of the pond |
| End beat | the does walk back into the wood; the kid stands and looks at the grown-up, who nods |
| Timing | 20–30 s |
| 3-s read | "deer drinking at the pond while the people watch" |
| Cheat | **"Dawn at the pond now"** |
| Tests | no hunt plan within 0.5 u of water; P3 (a doe alerts when a person comes within 0.8 u) |

### B14.b The white stag (a staged choice)
*The hunters saw the white stag. Hunt it, or let it be?*
| | |
|---|---|
| When | once per box, a game year or more after the first deer hunt; a big choice (visit-loop.md §2.4: raised only while you watch, never resolves unseen, "Let them decide" is credited to you) |
| Staging | at the wood's edge the white stag steps out and stands (`Alert`, 3 s), a soft gold glint in the eye; two hunters walk toward the camp pointing back, the chief stands, the camp turns to the wood. Then the choice card. The two sides stand as `Life/ChoiceScenes.cs` places them: hunters with bows on one side, a kid with the elder on the other |
| Hunt it | B13.a with the white stag; on a hit the staged feast (B13.c) plays again, and its antlers (bigger, white-tipped) replace the first ones over the chief's door |
| Let it be | the stag walks slowly back into the wood; the hunters lower their bows; from then on it shows at B14.a now and then (1 dawn in 5, at the back, never a target) and a kid points every time |
| Let them decide | the chief's trait picks (as research 19 §6.1) |
| 3-s read | "a white deer at the wood's edge; everyone stops" |
| Cheat | **"White stag now"** |
| Tests | never raised while away; the "let it be" stag is never a hunt target |

---

### P9 status, 2026-12-01 (audit before the build)
The sim and planner side of P9 is built; most scenes are not. **Built:** the quadruped doll and gaits (signed off 2026-11-12),
`PondLife` reads the sim's flock (so "hard in code" items 1–2 below are done), the fish shadows (B70.b = B16.a), the shadow
darting to the hook (B16.e), the egg gathering (no charge), the kids feeding the ducks, the berry kid (B17.a), the dusk howl
(silent but once a visit), the wolf at the firelight's edge, the dog's guard and drive-off (#694), the pup scenes, and the sims of
the thief, the grey wolf's bone spot, the pack's kill and ravens, the trailing, the white wolf and the pen circling, with their
choices' words (W1–W16, approved 2026-11-08). **Missing (the build):** B15.a's charge, B15.b's fletcher and fletched arrows,
B15.c's ducklings; B16.b spearing, B16.c's smoke, `FishBiteRate` in the line's bites; B17.b–d; B18–B19 entirely; B20's chase,
kill and ravens; B21.a's silence and the kid's howl, B21.b's stick on the fire, B21.c's knock on wolves, B21.d's white wolf;
B22's thief, thorn ring, bone pile and grey wolf; B23's trailing wolf and the drive-off; B26's night and both outcomes; #447's
sounds (only the howl exists). **B15–B26 signed off by the owner 2026-12-01** (all Good; the town's racks go, see B17.c).

## B15. Ducks: eggs, feathers, ducklings, feeding (#428)

### B15.a Eggs and the mother duck's charge
*A gatherer wades in, comes up with an egg, and the mother duck chases them out, flapping.*
| | |
|---|---|
| When | spring, at most once a day, with a nest in the reeds (#421) |
| Approach | a gatherer with a `Basket` wades in knee-deep (the doll sinks 0.04 u; a `Ring` every step) to the nest |
| Act · Contact | bends (lean 35, 0.4 s) and lifts an `Egg` (a new prop, 0.025 u, white) → `hit`: the mother duck on the nest **stands up** (0.2 s), wings out |
| Answer | **the charge**: the duck rushes at the gatherer flapping (wing beat 6 Hz, a 0.03 u hop every 0.25 s, neck stretched out) for 1.5 s |
| Follow | the gatherer runs out of the water with the egg **held high** (arm x 165), knees up (bob 0.03 u), the duck flapping behind for 0.6 u; at the bank the duck stops, shakes its tail and swims back |
| End beat | on the bank the gatherer looks at the egg and laughs (`Laugh`); kids watching `Cheer` |
| Rule | eggs are taken only from a nest of 3 or more, so the ducks never drop below their floor (#422) |
| 3-s read | "a duck chases someone out of the reeds" |
| Cheat | **"Egg run now"** |
| Tests | P1 (the hand at the nest), P2 (the duck answers ≤ 0.2 s); the duck never touches the person (stays ≥ 0.05 u behind) |

### B15.b Feathers to arrows
| | |
|---|---|
| Beat | late summer, after the moult: the fletcher bends on the bank and picks up a feather (a small white `Pop` into the hand), holds it up to the light 1 s, puts it in the basket; 3–4 feathers in 6 s |
| Then | from the next day the hunters' arrows and quivers show white tips: **a visible upgrade** |
| 3-s read | "someone picking up feathers on the bank" |

### B15.c Ducklings in a line
| | |
|---|---|
| When | spring, after hatching (#421) |
| Ducks | the mother swims or waddles with 3–5 ducklings in a line behind her (0.025 u each, yellow-brown, 0.04 u apart, each following the one before with a 0.25 s lag) |
| Kid | when the line is on land within 1.5 u of a kid, the kid walks behind them **copying the waddle** (body roll ±10° at 2 Hz, arms out like wings, z ∓60), 0.15 u behind the last duckling; another kid laughs |
| End beat | the ducks reach the water and slide in; the kid stops at the edge and flaps the arms twice |
| 3-s read | "a kid waddling behind a line of ducklings" |
| Cheat | **"Ducklings now"** |

### B15.d Feeding the ducks
| | |
|---|---|
| Beat | 2–3 kids at the bank throw crumbs (berry-sized bits, h 0.08, T 0.35 s, onto the water: `Ring`s); the ducks **come fast** (paddling at 2×); when they climb out, one kid runs away from them (B2's runner), the others laugh |
| End beat | the ducks peck up the last crumbs; the kids walk off |
| 3-s read | "kids throwing food to the ducks" |

---

## B16. Fish: shadows, spearing, the rack, the line (#429)

### B16.a Fish you can see
| | |
|---|---|
| Look | dark fish shapes under the water: flat ellipses 0.05 × 0.015 u, 0.02 u below the surface (a darker tint of the water), up to 8 shown (placed-life.md: about one per 3 pond cells) |
| Motion | they drift in a loose school and turn together now and then (all within 0.3 s); dart 0.2 u when startled |
| Answer | `Flee` from a person in the water or a `Ring` within 0.3 u: they dart off and regroup 2 s later |
| Winter | fewer shown, slower |
| 3-s read | "there are fish in the pond" |

### B16.b Spearing (camp)
*Knee-deep, spear raised, very still; the strike and a splash; a wriggling fish held up, or a wet face.*
| | |
|---|---|
| Actors | a fisher with a `Spear`, knee-deep (sinks 0.04 u) |
| Wait | spear raised (arm x 150), head down (pitch −30), **still** 3–6 s while the shadows drift close |
| Act · Contact | the strike: arm x 150 → 40 in 0.12 s (`Snap`), lean 30 → `hit`: `Droplets` 8 and 2 `Ring`s; the fish near it dart |
| Hit (1 in 3) | the spear comes up with a fish on it, wriggling (`Wobble` 25°, 6 Hz, τ 0.5 s), held up high (`HoldUp`) for 1.2 s |
| Miss | the spear comes up empty; a `Droplets` puff aimed at the fisher's face; they shake the head (yaw ±20°, 4 Hz, 0.5 s) |
| End beat | the catch goes on the fish stick (`FishStick`, as B8's end), then to the rack (B16.c) |
| Timing | a strike every 8–14 s |
| 3-s read | "someone spearing fish in the shallows" |
| Cheat | **"Spear a fish now"** |
| Tests | P2, P3 (fish within 0.3 u flee), P8 |

### B16.c The smoking rack
| | |
|---|---|
| Look | two posts and a bar with fish hanging (reuse `ApartProps.FishRack`, `View/ApartProps.cs:69`) over a small smoky fire; grey `Steam` puffs drift up every 0.8 s |
| Beat | a grown-up hangs the day's fish one at a time (arm x 150, 0.6 s each; the fish `Pop`s onto the bar), then fans the smoke with a hand (arm z ∓80 ↔ ∓40 at 2 Hz, 2 s) |
| Where | at the camp's edge, outside the tent ring (so the meat thief in B22 can reach it without coming among the tents) |
| 3-s read | "fish hanging over smoke" |

### B16.d Kids splashing scatter the fish
| | |
|---|---|
| Beat | B3.a's splash (`View/Beats/KidPlay2.cs`); every `Droplets` or `Ring` within 0.3 u of a fish shadow sends it darting (B16.a); a kid points at the shadows going |
| 3-s read | "kids splashing, fish darting away" |

### B16.e The line waits for the fish
| | |
|---|---|
| Rule | **no fishing of any kind before fish are placed** (user, 2026-11-08). The planner's fishing (`Life/LifePlanner.Fish.cs`) and B8 (`View/Beats/FishBeats.cs`, `View/FishingView.cs`) run only once there is a fish stock; before that the bank is for water (B4), splashing (B3) and the ducks |
| After | B8 as built, but a bite needs a fish shadow within 0.3 u of the line's end: the shadow darts to the hook in 0.4 s just before the nibble, so the bite has a cause you can see |
| Tests | no fishing activity in a box with open water and no placed fish |

---

## B17. Small scenes for berries and rabbits (#430)

### B17.a The berry kid
*A kid picks with the gatherer, eats every second berry, gets a purple mouth; the grown-up takes the basket off them.*
| | |
|---|---|
| Beat | a kid beside a gatherer (B5.a) picks too (B5.c's reach); every 2nd berry goes in the mouth (arm x 135, chew bob 0.01 u at 8 Hz); after 3 eaten the kid has a **purple mouth** (a small dark-purple disc on the head, 0.015 u, until the next meal) |
| End beat | the gatherer looks at the kid and takes the kid's basket (B7.b hand-over); the kid shrugs, grinning |
| 3-s read | "a kid eating the berries they should be picking" |

### B17.b The songbird
| | |
|---|---|
| Beat | a songbird (0.02 u) lands on the bush being picked; the gatherer **shoos** it (arm z ∓90, two flaps, 0.5 s); it flies up 0.15 u, circles once and lands back on the bush; the gatherer's arms drop (a slump, 0.5 s) |
| Note | songbirds still come by themselves (research 18 §3.4) |
| 3-s read | "someone shooing a bird off a bush" |

### B17.c The drying mat
| | |
|---|---|
| Beat | late summer: a hide mat by a tent; a gatherer tips the basket onto it (B5.a's tip), kneels and spreads the berries with both hands (arms x 50 ↔ 70, side to side, 2 s); the berries are a purple patch that darkens over the days |
| End beat | in autumn the dried berries go into a `Sack` carried to the stash: the winter food |
| Town | **no mat in the town** (owner, 2026-12-01): the berries dry in the smokehouse's loft; the mat, the fish rack and the hide rack are taken down when the box becomes a town (#878) |
| 3-s read | "berries spread out to dry on a mat" |

### B17.d Rabbit snares
| | |
|---|---|
| Set | evening: a hunter kneels at a rabbit run at the meadow's edge and sets a loop (both hands at the ground, a 1.5 s fiddle); a small stake and loop stay (a prop, 0.03 u) |
| Check | next morning the hunter kneels and **lifts the loop**: mostly empty (2 in 3: a shrug, the loop reset), sometimes a rabbit (`HoldUp` 1.2 s, home on the shoulder as in B6) |
| Rule | a snare catch counts toward the rabbits' floor (`SimCore.HuntFloor` 2, `Sim/SimCore.Hunt.cs:15`) |
| 3-s read | "a hunter checks a snare" |

---

## B18. Village: the duck pen and the fish pond (#431)

At most two pens (decisions.md 2026-11-07: tame only what's needed); a small village may build one.

### B18.a The duck pen
| | |
|---|---|
| Build | 2–3 villagers drive stakes in a ring 0.4 u across at the pond's edge (`Hammer` strikes, `Chips`) and weave branches between them (both arms x 60 ↔ 80, 2 s per span); a gate of two stakes. Sign-off 2026-12-03: each span shows woven as its weave ends (the finished pen has its rails); a builder who waits watches (arms at rest), the stand-back is hands low at the hips |
| Life | evening: a kid with a `Stick` walks the ducks into the pen (the ducks waddle ahead in a line, the kid behind with the stick out); morning: the gate opens and they waddle to the water |
| Eggs | from now on from the pen: a villager reaches over the fence; no charge, the tame duck only quacks (two head jabs) |
| 3-s read | "ducks herded into a little fence" |

### B18.b The fish pond
| | |
|---|---|
| Build | a small pool dug beside the pond with the stick (`Dust`), joined by a short cut that is then closed with stones (`Jolt`); a villager moves 3–4 fish in with a basket (wade, scoop, carry, tip in: `Ring`s). Sign-off 2026-12-03: the digger watches the carrier (no long hands-on-hips: it read as a T-pose); the water shows once the cut is closed, level over a dug hollow with banks of turned earth, no reeds on it, the fish on the water |
| Life | a villager feeds it (B15.d's throw) and scoops one out now and then with a basket (a fish `Pop`s up, `Droplets`) |
| 3-s read | "someone scooping a fish from a small pool" |

---

## B19. The weir and the basket traps: the morning lift (#432)

*Every morning two villagers lift the basket at the weir: fish flapping inside, or nothing.*
| | |
|---|---|
| Build (once) | where the canal leaves the pond: a fence of stakes across the water (driven in, `Ring`s) with woven baskets set in the gap (research 18 §5.5) |
| The lift | each morning (view hour 7) two villagers wade knee-deep to the basket, bend (lean 35) and **lift it together** (both arms x 60 → 120, 0.8 s, `Back`); water pours out (`Droplets` 10, aimed down) |
| Answer | 2 in 3: 1–3 fish flap inside (each `Wobble` 30°, 8 Hz; one flips out in an arc and back in); 1 in 3: empty, and the two look at each other and shrug |
| End beat | they carry it to the bank between them and tip it into a basket (`Squash`); the trap goes back in (`Ring`) |
| Timing | 25 s |
| 3-s read | "two people lift a fish trap out of the water" |
| Cheat | **"Weir lift now"** |
| Tests | P5; fish only with a fish stock (B16.e); catches respect the fish floor (#422) |

---

## B20. The pack hunt, the ravens and the kill (#440)

*The wolves trot in a line at the wood's edge and test the herd with a rush; mostly the deer get away; sometimes an
old doe goes down behind a bush, and the ravens come.*
| | |
|---|---|
| When | a few times a game year, more in winter (research 19 §5); by day, so it can be seen |
| Approach | 2–3 wolves `Trot` in a line, 0.12 u apart, along the wood's edge toward the herd |
| Antic | at 1.2 u the deer lift their heads (`Alert`); the wolves stop, heads low, 1 s |
| Act | **the test**: the wolves rush (`Bolt`) 0.6 u; the herd `Bolt`s |
| Mostly (3 in 4) | the deer get away into the trees; the wolves slow, stop and **pant** (head bob 4 Hz, a small red tongue 0.01 u, 2 s), then trot back |
| Sometimes (1 in 4) | an old doe or a fawn lags; the wolves close in and pass **behind a bush or the trees' edge**; the doe goes down there, out of sight (no blood; the bush `Sway`s once). The wolves stay there, heads down |
| Answer: ravens | within 5 s, **2–3 ravens** (black, 0.03 u) circle above the spot (r 0.2 u, 0.35 u up, 4 s a circle), then land near it |
| End beat | after 20 s the wolves lie down by the kill; the ravens hop round them |
| People | anyone within 2.5 u `Turn`s; a hunter **points at the ravens** (the sign for B23.b) |
| Rule | a kill counts toward the deer's floor (#422); no chase is planned when the herd is at its floor |
| 3-s read | "wolves chasing deer at the wood's edge" |
| Cheat | **"Pack hunt now (catch / miss)"** |
| Tests | the kill point is hidden from the default camera by a bush or tree (a line-of-sight check; with no cover the chase always misses) |

---

## B21. The howl, the eyes, the knock, the white wolf (#441)

### B21.a The howl at dusk
*One wolf howls, the others join; at the fire everyone falls silent; a child howls back; the wolves answer.*
| | |
|---|---|
| When | most evenings (view hours 18–20); longer after a kill |
| Wolves | at the den one sits and howls (`SitHowl`), the others join 0.4–1.0 s apart; 4–6 s |
| People | everyone at the fire stops talking (chatter bubbles off for 4 s, `View/ChatterView.cs`) and `Turn`s toward the wood (the head only for those sitting) |
| The kid | 1 evening in 3: a kid stands, cups the hands to the mouth (both arms x 130) and **howls back** (head up 40°, 2 s); a grown-up pulls the kid down by the arm (0.5 s); 1 s later the wolves answer (a short `SitHowl`) and the kid grins |
| Sound | a howl chorus (#447); the picture reads without it |
| 3-s read | "wolves howl; the people at the fire turn and listen" |
| Cheat | **"Howl now"** |

### B21.b Eyes at the edge of the firelight
| | |
|---|---|
| When | some nights; more once the pack is bold (#437) |
| Beat | two pairs of eyes (P0's eye dots) glint at **the firelight's edge**, always outside the tent ring; the bodies stay dark |
| Answer | someone throws a stick on the fire (a `Log` arc, h 0.1, T 0.4 s): the fire `Flare`s (scale 1.3, `Sparks`); the eyes blink out, back off 0.3 u, and go |
| 3-s read | "eyes in the dark; someone feeds the fire" |
| Tests | no eye point inside the tent ring |

### B21.c The knock
| | |
|---|---|
| Beat | the Keeper's knock on the glass (exists: `View/GlassVoice.cs:401`, `Life/LifePlanner.Scenes.cs:335`) also reaches wolves within 2 u of the tap: `Alert` toward the glass for 0.3 s, then they **melt into the trees** (`Bolt`, 1.2 s) |
| Rule | the Keeper's only power over the wolves, and a gentle one (research 19 §9) |
| Tests | P3 (every wolf within 2 u answers) |

### B21.d The white wolf (a pure moment, no choice)
| | |
|---|---|
| When | once per box, in a winter after the pack's first pups |
| Beat | at dusk a white wolf stands on the highest ground at the wood's edge and howls (`SitHowl`, 5 s); the pack joins below; **everyone comes out** of the tents and stands looking (all `Turn`; a kid is lifted onto a grown-up's back, 0.6 s) |
| End beat | the white wolf turns and is gone into the trees; a book page |
| Rule | never hunted, no pelt (wolves are never killed) |
| 3-s read | "a white wolf howls on the hill; the whole camp watches" |
| Cheat | **"White wolf now"** |

---

## B22. The meat thief, the scraps choice and the grey wolf (#442): cut 2026-12-03 (owner)

*Cut 2026-12-03 (owner, the P9 sign-off: "do not see anything, just remove"; nothing reads at night). Nothing in the game plays
B22 now: the theft, the choice (6.1), the thorn ring at the rack, the bone pile and the grey wolf at the scraps, their cheats, tests
and clips were removed. The thorn weave and the torch stake live on in B26's thorn fence; the grey wolf's pale face stays as one
wolf's look in the pack. The rows below are kept as design history.*

### B22.a The meat thief
*A wolf slinks to the drying rack; a hunter shouts, everyone waves their arms and a torch; the wolf grabs a strip and
trots off, tail up.*
| | |
|---|---|
| When | at most once a season, at dusk; never when the stash is low (research 19 §4 rule 3) |
| Where | the drying rack (B16.c) or the hide frame (`View/CampView.cs:246-248`), **at the camp's edge**, outside the tent ring |
| Approach | a wolf comes out of the dark low (body pitch −10°, slow `Walk`) and stops twice |
| Antic | a hunter sees it, stands, **points and shouts** (arm x 90, two head jabs) |
| Act | everyone near stands and waves both arms (z ∓150 ↔ ∓100 at 3 Hz); one takes a burning stick from the fire and holds it up (a torch prop) |
| Answer | the wolf snaps a strip off the rack (a small brown strip `Pop`s into its mouth) and **trots off** with it into the dark, tail up |
| End beat | the people stand looking after it; one shrugs, one laughs |
| Rule | the wolf never comes within 0.3 u of a person; if someone walks at it, it leaves at once |
| 3-s read | "a wolf steals meat from the rack; the people shout and wave" |
| Cheat | **"Meat thief now"** |

### B22.b The choice: chase them off, or leave them the scraps? (staged)
| | |
|---|---|
| When | after the first theft, raised while you watch (visit-loop.md §2.4) |
| Staging | the rack with a strip missing; on one side the hunters with a torch and an armful of thorny branches; on the other the elder with a bowl of scraps at the camp's edge (the sides as `Life/ChoiceScenes.cs` places them) |
| Chase them off | the hunters lay a ring of thorny branches round the rack (B18.a's weave, 6 s) and set a torch stake by it, lit each night; the wolves howl from farther off (B21.a at the den only, no B21.b eyes for a season) |
| Leave the scraps | a **bone spot** at the camp's edge (outside the tent ring, ≥ 1.0 u from the fire): a small pile of pale bones; B22.c starts |
| Let them decide | the chief's trait picks (a bold chief shares, a careful one chases) |
| 3-s read | "thorns round the rack, or a pile of scraps for the wolves" |

### B22.c The grey wolf at the bone spot
| | |
|---|---|
| Who | **the grey wolf**: the boldest of the pack, recognisable by its pale silver face (P0) |
| Beat | at dusk the grey wolf comes to the bone spot, takes a bone and lies down 0.2 u from the pile to chew (head tilted, a gnawing bob); the people at the fire **sit still and watch**, talking in murmurs (small chatter bubbles); a kid edges two steps closer and is pulled back |
| Over time | it stays longer each visit and lies a little nearer the light (from 1.3 u to 1.0 u from the fire over a game year), never nearer |
| 3-s read | "a wolf chewing a bone near the camp while the people watch" |
| Tests | the bone spot and the grey wolf stay outside the tent ring and ≥ 0.3 u from any person |

---

## B23. Trailing the hunters, and the ravens' kill (#443)

### B23.a The wolf trailing the hunters
| | |
|---|---|
| When | on a deer hunt (B13.a) while the pack is bold |
| Beat | a wolf follows the hunters far behind (≥ 1.0 u) and stops when they stop; after a hit the hunters leave a **leftovers bundle** (a small wrapped brown bundle, no blood) where the deer lay; once they've gone with the pole, the wolf trots up and takes it |
| Later (the scraps path) | each hunt it trails a little closer (1.0 → 0.6 u) |
| 3-s read | "a wolf follows the hunters at a distance" |

### B23.b The ravens' kill: take it, or leave it? (staged choice)
| | |
|---|---|
| When | after a B20 kill with ravens, raised while you watch |
| Staging | the ravens circling over the wood; a hunter points; the hunters stand ready with bows on their backs and a pole; the choice card |
| Take it | the hunters walk over in a line; at 0.6 u from the wolves they **shout and wave** (B22.a's wave, a bow held up high); the wolves back off 0.5 u, stand, then trot away; the hunters carry the meat home on the pole (B13.b) |
| Leave it | the hunters stand at the wood's edge a moment, then walk home; the wolves eat; the pack is a little bolder |
| Rule | nobody touches a wolf and no wolf touches anyone: the planner keeps ≥ 0.3 u between them, and the wolves always leave |
| 3-s read | "hunters drive wolves off a kill" |
| Cheat | **"Ravens' kill now"** |

---

## B24. The lost pup and the pup at the fire (#444)

### B24.a The lost pup (staged choice)
*A child found a wolf pup alone by the den. Bring it home, or leave it with its mother?*
| | |
|---|---|
| When | spring, on the scraps path; on the chase path two springs later anyway (dogs are never closed off, decisions.md 2026-11-07) |
| Staging | in the wood a kid crouches by a tiny grey pup (P0's pup, 0.05 u) that tumbles toward them; the kid looks back at the camp; a parent walks over; the choice card |
| Bring it home | the kid **picks the pup up in both arms** (arms x 60, held at the chest) and walks home with it, the parent beside; at the fire everyone gathers and the kids crowd round. The dog arc starts (#438) |
| Leave it | the kid sets it down; the pup runs back toward the den (`Trot`, one tumble); the kid watches it go (`Turn` held 3 s). It can come again next spring |
| 3-s read | "a kid carries a wolf pup home" |
| Cheat | **"Lost pup now"** |

### B24.b The pup at the fire
| | |
|---|---|
| Its keeper | the kid who found it (a bond, research 19 §7): the pup follows them, 0.1 u behind (B7.c-style) |
| Scenes (one at a time; B11 counts them) | chews a hide (head shakes ±25° at 4 Hz); plays with the kids (`PlayBow`, and a kid bows back, arms down); sleeps curled by the embers (`SleepCurl`); **steals a fish** from the stash and runs with it in its mouth, a grown-up chases 0.5 u and gives up |
| A bit wild | it never fetches; now and then it growls at a grown-up near the meat (head low, 0.5 s) |
| 3-s read | "a pup playing with kids by the fire" |

---

## B25. The grown dog at the hunt and on guard (#445)

### B25.a At the hunt
| | |
|---|---|
| Flush | on a rabbit hunt (B6) the dog runs ahead into the grass; the rabbits `Bolt` (`RabbitHerd`'s scare, `Sim/Eco/RabbitHerd.cs:411`) toward the hunter, who gets the throw |
| Track the miss | after a deer-hunt miss (B13.a) the dog `Sniff`s where the deer stood, trots into the wood nose down, stops and **barks**; the hunters follow; 1 time in 3 it finds a lame deer, which then counts as a hit (the B13.b carry) |
| Look | the hide collar from stage 2; the generations' drift (P0) |
| 3-s read | "a dog runs ahead of the hunters" |

### B25.b On guard
| | |
|---|---|
| Beat | at night, when a wolf comes within 1.2 u of the camp (B21.b's eyes; B22.a's thief was cut 2026-12-03): the dog stands, faces it and **barks** (three head jabs, a 0.03 u hop forward each); the wild wolves `Alert` and turn back into the dark |
| Then | from the first guard on, the meat thief scenes stop (B22 cut 2026-12-03: nothing left to stop) |
| 3-s read | "a dog barking at the dark; the eyes go away" |
| Cheat | **"Wolves come near (guard)"** |

### B25.c A litter, and the old dog
| | |
|---|---|
| Pups | next spring 2–3 pups at the dog's side (`SleepCurl` against it, `PlayBow` with the kids); each is the next generation (P0's drift). With the cap of 1–3 dogs (#438), extra pups go with a kid to the box's edge and fade out there, with a history line ("taken in by the people apart") |
| Old dog | grey round the muzzle, lies by the fire more; one visit it is simply gone, with a history line (the existing old-age rule) |

---

## B26. The wolves at the duck pen (village, once) (#446)

*The wolves circled the duck pen last night. A thorn fence, or let the dogs keep watch?*
| | |
|---|---|
| When | once, the first night after the duck pen (B18.a) stands, if wolves are placed |
| Night | 2 wolves trot once round the pen 0.2 u from the fence (10 s); the ducks inside huddle in the middle (quacking head jabs); nothing is taken |
| Morning staging | villagers find tracks round the pen (paw prints, drawn like the rabbit tracks) and point; the choice card |
| A thorn fence | villagers weave thorny branches round the pen (B18.a's weave, darker and spiky) and set a torch stake by it at night |
| The dogs keep watch (only with dogs) | a dog sleeps by the pen gate (`SleepCurl`); seen once: the wolves come, the dog barks (B25.b), they turn back. Then it's routine |
| Rule | either way the pen is safe from then on; wolves never take from a guarded pen |
| 3-s read | "wolves circling the duck pen at night" |
| Cheat | **"Wolves at the pen now"** |

## B27. A path comes: the rack is taken down and set up again (#700)

*A path has grown over a rack. At a quiet hour two people lift the fish off, pull the poles, carry them a few steps and plant them again on free ground; the old spot is left bare.*

**Status: built on `vs/700-beat` (Life/RackMove.cs, LifePlanner.RackMove.cs, View/Beats/RackMoveBeats.cs, View/RackMoveView.cs); AnimLab clips `Tools/AnimBench/clips/700-fish-rack.json`, `700-hide-rack.json`; waits for the user's sign-off.** Built as: the crew start at dusk/night, or by day when empty, or at once with the cheat "Rack moves now"; the Lifter carries the ridge pole and the basket, the Carrier pulls and plants both frames; no walk-in beat of its own beyond a plain walk; the beat runs on the plan's clock in real seconds. The rule that decides *when* and *where* (never on a path cell, move at night or when empty, the nearest free angle) is built: `Life/RackSites.cs`. Until this beat exists the rack simply stands on its new spot at that moment. Applies to the fish rack (B16.c, `Life/FishRackSpot.cs`) and the hide rack (`Life/LifePlanner.Tents.cs`, `HideFrame`); the beat is the same, only the loads differ.

### B27.a The take-down and rebuild
| | |
|---|---|
| When | the first quiet hour after a path covers any cell of the rack (`RackSites`): at dusk or in the night block (`LifeClock` Evening, 17:00-20:00, or Night), or by day when the rack holds nothing. Never while someone is hanging or taking down. Once per move; two racks do it one after the other, never at the same time |
| Actors | 2 grown-ups: the rack-keeper (`Life/LifePlanner.FishChain.cs` `RackKeeper`, or the hide scraper) as `Lifter`, and the nearest idle grown-up as `Carrier`. Others in the block keep their own plans |
| Props | the rack in 3 parts: the ridge pole (`Pole`, 0.4 u, carried on the shoulder by two) and two A-frames (`Frame`, 0.14 u, one under each arm); fish and hides go to the basket first, or to the stash pile if the rack was dry |
| Antic | both turn to the rack and stop 0.12 u from it; the Lifter rubs the back of the neck (arm z 80, 0.4 s) and looks at the path, then at the rack, then at the free ground (3 head turns, yaw +-40, 0.3 s each): "here is the problem, there is the answer" |
| Take down | fish and hides come off one at a time (as the take-down beat, `FishRackSpot.TakeFraction`; arm x 150, 0.5 s each) into the basket. Then the ridge pole is lifted off both frames (`Back` ease, 0.6 s, the bar rises 0.1 u and **tips** 15 deg): the empty frames `Jolt` once. Each frame is pulled up (crouch 0.04 u, arm x 120 -> 40, `Snap` 0.15 s): the frame leaves the ground with a `Dust` puff and a small dark hole stays |
| Contact | the last frame leaving the ground: `hit` once, 3 `Dust` puffs, 4 `Grass` blades |
| Carry | Lifter takes the ridge pole on one shoulder (arm x 160), Carrier takes both frames (one under each arm, a slight lean back); they walk to the new spot at 0.25 u/s, in step (`Lead`/`Side`), 0.3-1.0 u. The basket is carried by whoever is free, or set down at the old spot and fetched |
| Plant | at the new spot: Carrier sets a frame down (crouch, `Squash` 0.2 s) and presses it in with both hands (`Jolt` 8 Hz tau 0.12 s, `Dust` 2); the second frame the same, 0.5 u apart (the bar's length) |
| Raise | both lift the ridge pole to the frames together (arm x 170, `Back` 0.5 s) and **drop it into place**: the bar `Jolt`s, the frames wobble 4 deg, 5 Hz, tau 0.2 s. The Lifter tugs it twice to test it |
| End beat | the fish or hides go back on, one at a time (the existing hang beat, `FishRackSpot.HangFraction`); the Lifter steps back with hands on hips (arm z 70) and nods, and the Carrier waves a hand at the old spot, now bare: "there, out of the way" |
| Old spot | the poles' holes show for the rest of the day (4 dark dots, 0.02 u), then the grass closes over them |
| Timing | take-down 5-6 s, carry 3-8 s by distance, plant 4 s, raise 3 s, re-hang by count: about 20 s real. Fits in one 0.5 view hour at dusk. By day it is allowed only when empty and then skips the hang |
| Close shot | start 2 u from the fire at the default camera; the old spot, the path and the new spot all in frame (they are within 1.2 u of each other) |
| 3-s read | "they took the rack down and put it up somewhere else" |
| De-sync | Carrier starts 0.3 s after the Lifter; the two walk with step offsets (0.9-1.1) as `Lead`/`Side` |
| Cheats | **"Path over the fish rack"** / **"Path over the hide rack"** (`View/SimDebugPanel.cs`, `// #700`), then "Bedtime: clock to 20:00" |
| Tests | P1 (a hand within 0.11 u of a pole at the lift and at the plant), P2 (the frames `Jolt` within 0.2 s of the lift and of the plant), P5 (one `EndBeat`: the re-hang), P8 (every contact held >= 0.1 s; offsets >= 0.025 u). Plan tests: the rack's new centre is never on a path cell (`RackPathTests`); only one rack beat at a time; nobody is tied to the rack by their own duty during it |

### B27.b If a move is hurried or unseen (rules, not a second beat)
| | |
|---|---|
| The Keeper is looking away or the box is paused | the beat still runs on the plan's clock; on return the rack is already planted (the view catches up as for every beat) |
| The game was closed | the rack simply stands on its new spot on load; no beat |
| No free nearby spot | it keeps its old spot, and the beat does not run (a rack on a path is better than none) |

## B28. Hanging out the washing: a line, cloths, and the taking-in (#705)

*She lifts a wet cloth from a basket, shakes it out, pins it to a line, smooths it flat, and steps to the next. When she goes the cloths stay, drying, for a while; then someone takes them in.*

**Status: spec only. Not built; waits for the user's sign-off, then an AnimLab clip, before it goes into `dev`.** Today `ActivityKind.HangWashing` (`Life/LifePlanner.Day.cs:976`, one of the four `DawnChores`; `ChoreProp` gives `Prop.Cloth`) plays `DollStyle.Hang` (`View/DollMotion.cs:508`, #543): both arms swing at x 140 +-25 over 1.6 s with a bundle in the hand and nothing to hang it on. A playtester saw someone miming cloth, and nothing left behind (private note feedback#61). The place is already `SlotSpots.HomeSpot.Line` (0.3 u along the wall from the door, 0.1 u out); this beat gives that place a prop. The same line serves the weaver's `Alt(... HangWashing ...)` (`LifePlanner.Work.cs:361`). Precedent for "left behind for the session": `View/CampBedrolls.cs` (#651).

### B28.a The line and the cloths (the prop)
| | |
|---|---|
| Line | a cord 0.55 u long between two dark-wood stakes 0.17 u high (0.014 u thick), so a doll's raised hand (arm x 150, reach about 0.2 u) reaches it. At the home's `Line` spot, **parallel to the wall**, 0.1 u out. One line per home, shared by housemates |
| Cloths | 4 (up to 5 in a big home), each a flat quad **0.11 w x 0.13 h u** hanging from the cord with a 0.012 u fold at the top, 0.03 u apart. Muted, no two neighbours alike: ochre, faded blue, undyed linen, dull rust. Never white (it reads as paper on grass, as the first bedrolls did), never saturated. One is small (a kid's shirt, 0.08 x 0.09 u) |
| Pins | a 0.015 u dark dot at each cloth's top corners |
| Basket | a low wicker basket (0.05 u) on the ground at the near stake, a wad of the cloth colours at the rim. Present only while the chore runs; the doer carries it in after |
| Where (rule) | the `Line` spot, swapped to the door's other side (`blockSide`) and then out in front when blocked, by the same checks as the kindling block. **Never on a path cell**: the path test #700 added (`CampSpots`, `Life/RackSites.cs`) applies, and a line whose cord would cross a path takes the other side of the door. Never under a tent's roof edge; never within 0.12 u of the fire, a rack or another line |
| On a phone | at the default camera 1 u is 120-140 px, so a cloth is about 14-16 px wide and 17-19 px tall (the small one about 11 px), the cord about 70 px: a row of coloured patches that reads as washing. **Trade-off:** a cloth is about 0.6 of a doll tall (a real shirt is nearer 0.3), so it is oversized; we pick the readable size over true scale, as the doll itself is oversized. Each cloth >= 0.11 u wide, the line clear of the tent's shadow; at a close zoom the cloths scale with the doll

### B28.b The beats (one doll, per cloth; 3 cloths in the dawn window)
| | |
|---|---|
| Approach | she arrives at the near stake with the basket (`PropSlot.Hand`) and sets it down (`Squash` 0.15 s), facing the line. The stakes and cord `Pop` into place (0.25 s) so the eye sees the line put up |
| Lift | bend to the basket (lean 25, 0.25 s), arm x 60 -> 110: the cloth comes up **wet and heavy**, sagging 0.03 u from her fingers (`Wobble` 12 deg, 3 Hz, tau 0.4 s) |
| Shake | stand, both arms x 130 -> 150 -> 130 (`Snap` 0.12 s): the cloth snaps out flat; `Droplets` of 3 |
| Reach | both arms x 160-170, the cloth up against the cord (`Out` 0.3 s); head back (pitch +10) |
| Contact | **pin**: right hand x 175 -> 150 (`Snap` 0.08 s), `hit`, the cloth latches to its pin dot with a one-frame `Jolt` of 0.01 u. A second pin 0.25 s later, `hit` again: the cloth is now a flat rectangle |
| Hold | 0.12 s, hand on the cloth (P8) |
| Smooth | one hand sweeps the cloth top to bottom (arm x 150 -> 100, 0.4 s, `Smooth`) while the other holds the cord; the fold flattens as it passes |
| Step | side step 0.1 u (0.3 s), back to the basket for the next cloth. After the last cloth: shake both hands dry (arm z 40, 2 Hz, 0.5 s) and take up the empty basket |
| End beat | the line **full, swaying** (4 deg, 0.6 Hz, tau 3 s); she looks at it, one nod (pitch -8), and carries the basket in or on to her next block. P5: one `EndBeat` |
| Timing | per cloth: lift 0.6 + shake 0.35 + reach 0.3 + pin 0.35 + smooth 0.4 + step 0.4 = 2.4 s real; 3 cloths 7 s. The chore today is 0.35-0.55 view hours (3.5-5.5 s at dawn's 10 s per hour): **stretch it to 0.7 h** when the home can have a line (`HomeChoreTurn`, still inside the home's dawn window); the 4th cloth only if the window is longer |
| De-sync | the doer starts 0.2-0.5 s late by key hash; cloth colour order is hashed by the home's key, so two lines differ |
| 3-s read | "someone pegging washing on a line" |

### B28.c States of the line
| State | When | Look |
|---|---|---|
| Empty line | no chore today, or taken in | **nothing drawn**: a bare cord is a line of pixels and a question. Stakes exist only while the chore runs and cloths hang |
| Going up | during B28.b | stakes and cord at the Approach, one cloth at each Contact |
| Hung | after she leaves | all cloths in place, swaying 4 deg at 0.6 Hz. Colour **dries**: 70% brightness wet to 100% dry, linear over the stay, so time passing reads |
| Taken in | the stay's end | B28.d |

### B28.d How long they stay, and who takes them in
| | |
|---|---|
| Stay | **1 view hour after she leaves** (about 16 s real at work hours; 60 game minutes), and never past 17:00. Fewer is a blink: one view minute is 0.27 s real, so "a few game minutes" read literally would look like a glitch. This is the shortest stay that reads as "left behind" |
| Who | the doer if she is home, else a **housemate** idle at the door (`Indoors` or door-sitting) at the stay's end: she walks out (0.6 s), plucks the cloths right to left (arm x 160 -> 60, 0.3 s each; each `Pop`s into the basket), carries them in; the stakes `Pop` out after the last. 3 cloths: about 4 s real |
| Nobody free | nobody in reach by the 2 h mark: **a quiet fade**: the cloths fold up (scale y 1 -> 0.2 over 0.8 s) and vanish with the stakes. Why: a plan never waits on laundry (it is a chore, not a duty), and a fade is kinder to the eye than a pop. The same fade covers a paused, hidden or unwatched box |
| Not seen | the beat runs on the plan's clock; on return the line is in whatever state the clock says (as B27.b) |

### B28.e Night, rain, winter
| | |
|---|---|
| Night | the line is **never** up at night: a dawn chore, in by 17:00. A line left overnight reads as forgotten |
| Rain, storm, snow | no hanging on a wet day (`Weather.KeeperRain`, `Storm`, `Snow`): that day's chore is `SweepStep` (the swap `WithWood` makes for kindling). If rain starts while cloths hang, the doer or a housemate takes them in at their next free moment (B28.d's taking-in, no hurry), else the quiet fade. Fog is dry: the line stays, cloths dimmed |
| Winter | no hanging (cloths freeze stiff): the chore is `SitOut` or `SweepStep` |
| Kids | a kid beside the doer may hand her the next cloth (B7.b) once per chore; never needed |

### B28.f Cheats, the AnimLab clip, tests
| | |
|---|---|
| Cheats | **"Laundry now"** (`View/SimDebugPanel.cs`, `// #705`): the home nearest the camera centre does the chore at once, with the stay shown at 16 s. **"Take in the washing"** (end the stay now) |
| Clip (AnimLab) | three shots, front view, default camera and a close zoom: (1) B28.b for two cloths in real time, ending on the full swaying line; (2) the hung line at 4 x speed: wet to dry, the walk out, the plucking and the carry in; (3) the fade. Plus a **still at the default camera, phone-size render (1179 x 2556)** to judge whether four patches read as washing, and prop renders of the line (front, side, from above) |
| Sign-off | the user sees: cloths on the line during the chore and after it; the pin, the smooth and the taking-in each once; a row of muted patches that reads as washing at the default camera |
| Tests | P1 (a hand within 0.1 u of the cord at each pin), P2 (the cloth `Jolt`s within 0.2 s of the pin), P5, P8 (contacts held >= 0.1 s; offsets >= 0.025 u). Plan tests: the line is never on a path cell; no hanging on rain, storm, snow or in winter; no line at 17:00; the taker is the doer or a housemate; the chore stays inside the dawn window |


### Placed life: hard in code

1. **There is no four-legged doll.** `RabbitDoll` (`View/RabbitDoll.cs`) is the model to copy; P0 is #425's work and
   B13, B14 and B20–B26 wait on it.
2. **`PondLife`'s ducks are view-only**, shown by pond size (`View/PondLife.cs:26`); B12.d and B15 need the sim's
   stock (#421), nests, ducklings and the pen.
3. **Fishing has no stock** (`Life/LifePlanner.Fish.cs`): B16.e gates it on placed fish, and a bite needs a visible
   shadow near the hook.
4. **New props:** `Bow`, `Arrow` (arc), `Pole`, `Egg`, `Antlers`, a torch, a snare, a bone pile, the drying mat, the
   weir's basket. One prop per doll (Hard in code item 8 below): the bow rides on the back while a hunter holds the
   pole.
5. **The tent ring must be a planner rule** for every wolf point (B21–B23, B26), tested like `Life/HugRules.cs`.
6. **Hidden kills** need a line-of-sight check from the default camera to cover between it and the kill (B20).
7. **The rack and the hide frame must stand at the camp's edge** so B22.a reaches them without crossing the tent ring;
   today the hide frame stands where the planner puts it (`View/CampView.cs:246-248`).

---

## Hard in code (for the B workers and the orchestrator)

1. **Bushes and trees are baked into the land's chunk meshes** (`View/BoxView.Eco.cs:69-124`), so one bush can't
   shake on its own. Cheapest: a global shader array of up to 8 shake centres (position, start time, strength); the
   vertex shader sways vertices near a centre. No `MaterialPropertyBlock` (SRP Batcher, research 17 §6.6).
2. **`Woods`, `Pond`, `ForestEdge` are one cell each** (`Life/SettlePlacePositions.cs:354-357`). Woodcutters (B10),
   fishers (B8), woods games (B3) and drawers (B4) need real tree and bank spots from the eco land.
3. **Peg dolls have no legs.** No kicks: the ball is tossed, running reads through bounce and lean.
4. **`FetchWater` is 0.2 h at dawn = 2 s** (`Day.cs:720`; dawn is 10 s per view hour). B4 needs 0.35 h.
5. **The hunt's timing and geometry**: Strike 0.06 h ≈ 1 s, lunge 0.125 u from the rabbit (`Hunt.cs:73, 237`). A throw
   needs a 0.4 u throw point and Strike ≈ 0.2 h. The stalked rabbit's sit-up is the view's today
   (`RabbitView.cs:296`); for the freeze it has to come from the plan.
6. **Pick cadence vs the sim**: the sim takes a berry every 5 s per picker (`BushView.cs:32`); the spec picks every
   2.5 s. Only every 2nd visual pick removes a dot, or the sim's rate changes (a balance call).
7. **Water is 0.08 u below the land** (`Terrain.cs:95`). A kneeling doll's hand reaches about ground level; the
   bucket needs a 0.06 u dip offset on the prop.
8. **One prop per doll** and missing meshes: ball (`PeopleView.cs:805`), bowl, root, fish in the basket, basket berry
   dots. Hand-overs swap props between dolls on one frame.
9. **Style changes only blend for hidden or lying poses** (`PeopleView.cs:441`): one-shot beats inside a style must do
   their own transitions.
10. **Offsets today are below a pixel** (talk bob 0.006, creep 0.01): every style that keeps a small offset needs × 2–3.

## Open questions for the user

1. **Hugs** between peg dolls: on or off? (B7.d, C3.a.) **Decided 2026-11-06: on, used in the game.**
2. **Hit-stop**: a 0.1 s freeze on the key beats (spear lands, fish yanked, tag, dip, found, tree lands), or none?
3. **A kid tumbles** in the rabbit chase (falls over in a puff of grass, gets up laughing): cute, or too much? **Decided 2026-11-06: sometimes (about 1 chase in 4).**
4. **Felling** (B10): build it now (keepers-hands §8.3 says yes) or wait until the town era needs it?
5. **The washing's stay** (B28.d): 1 view hour (about 16 s real) after she leaves, then a housemate takes it in or it fades. Is that "a few game minutes", or longer? And no hanging in rain, snow or winter: right?

---

## Batch 3 (2026-11-15): people and things, the fish, the nest

**Status: specs only. Nothing here is built. Each spec waits for the user's sign-off, then an AnimLab clip signed off, before
it merges** (decisions.md 2026-11-14 "People and things: animation sign-off"; the user again on 2026-11-15: "I will have to
approve the animations and assets"). The checklist to answer is [batch3-approvals.md](batch3-approvals.md).

**What this covers, and where each call was checked:**
- **#692** (camp gaps), **#693** (choice props), **#694** (dogs and wolves), **#695** (village and town): the uses approved in
  decisions.md 2026-11-14 "People and things: the uses (#691)" and listed in [people-and-things.md](people-and-things.md).
  The dropped ones are not specced: trying on the fur, measuring against saplings, knapping stones, throwing pebbles in the
  pond, feeding rabbits, imitating the waddle or the croak, life uses at the building site. Added by the user and specced:
  meat on a spit, feathers tied after good events, more quiet visits to the Keeper's tree.
- **#708**: decisions.md 2026-11-15 "A deeper pond seen through the glass": fish first, inside today's water wall, shadows
  from above. The deeper basin comes later.
- **#709**: decisions.md 2026-11-15 "The bird from the bushes": one nest in a placed thicket, one parent in spring, kids look,
  a gatherer takes an egg now and then, never the last, no hunting.
- The vine: decisions.md 2026-11-14 triage: folded into the forest-edge overgrowth, no separate vine (#685). "Vines" below
  means weeds and creeping seedlings.
- Wolves: decisions.md 2026-11-07: the people never kill a wolf; they drive them off with shouts, torches and fences; wolves
  never come in among the tents. Dogs capped at 1–3.
- Animal counts: `Sim/AnimalBudget.cs` (on the 6 × 6 land: rabbits 6, deer 5, ducks 4, fish 4, frogs 3, wolves 3 since #710, 2026-11-24). Nothing
  below adds a drawn animal except the nest's bird (B71, an open question).
- Stew pot look: signed off in the 2026-11-15 walkthrough (#676 comment). Feather pole and feedback#79: #566 comments.
- **S-ritual** (B72–B77, added after the 2026-11-15 approvals, row 217): the four yearly rituals (#721), the teller's manner
  (#717) and the pond family's boat (#714). Approvals rows 218–229.

Every number is [est] until AnimBench and AnimLab. Calls of mine that are more than a number are marked **[est]**.

### D. Shared rules for every batch 3 spec

> **Changed 2026-12-14 (#989, owner).** A life use takes only the truly free: a grown-up sitting out or stretching, a kid at play; not someone
> chatting, visiting, listening, singing or sitting together, and not a kid walking somewhere. They must be within about 1 u of the thing.
> After a use each person keeps to their own plan for about 75 s. At most 2 + people/8 uses play at once in the box, and at most two
> grown-up life uses start in one dusk. **Often** means most days, not every day: a use whose cast fails tries again after 20 s, three times
> at most in a day. Tests watch these happen (or not); they don't require them (docs/tooling.md, first rule).

| | |
|---|---|
| **The work still gets done** | A life use only takes free time: kids' `Play` blocks, grown-ups' `SitOut`, `Chat`, `Visit` and walks, or the B11 director's borrow (at most 0.5 view h, kids and idle grown-ups first). A work use replaces part of an existing block of the same work; it never adds a duty. Never during a meal, sleep, a hunt, a staged moment, a ritual or a choice. Test per issue: over 10 view days each role's work minutes stay within 5 % of today and no meal or sleep is lost [est] |
| **How often** | **Often**: most view days while the conditions hold (1 or more a day). **Sometimes**: about 1 view day in 3. **Rare**: a few times a game year, or on a trigger. B11 never runs the same use twice in a row, nor within 30 s. One batch 3 life use per thing at a time |
| **When** | Daylight unless the spec says dusk or night. Real seconds per view hour: dawn 10, work 16, midday 25, evening 16.7, night 5 (`Life/LifeClock.cs`) |
| **How it reads on a phone** | The default camera frames the camp: a doll is about 55 px tall on a 1179 × 2556 phone, so 0.01 u ≈ 2.5 px (Placed life intro above). Key offsets ≥ 0.025 u, arm swings ≥ 40°, new props ≥ 0.03 u unless the spec says. Every spec reads with the sound off (P4) |
| **Kids stay safe** | A kid never touches flames or a wolf, and never wades deeper than 0.04 u. A grown-up is within 0.6 u for any fire or water use |
| **Things left behind** | What a use leaves (a stone ring, a twig, a pebble stack, a feather, a gift) is a small prop with a cap per box, given per spec. Never on a path cell (the `Life/RackSites.cs` rule) |
| **Sound** | None unless the spec says. A new sound is CC0 (Kenney) and goes in `docs/assets-log.md` |
| **Cheats** | One block per issue in `View/SliceDebugPanel.cs` (beside "Feather pole: pray now"), tagged `// #692`, `// #693` and so on. A cheat starts the use now with the people nearest the camera's centre, and sets the season or hour when the use needs one |
| **AnimLab** | One AnimBench clip per spec (`Tools/AnimBench/clips/<issue>-<name>.json`), rendered in AnimLab (`Tools/animlab.sh`) and signed off by spec number. P1, P2, P5, P8 wherever there is a contact (§0.9) |
| **Reuse marks** | **R** = existing code as is · **R+** = existing code with a small change · **N** = new |

---

### #692 part 1: the fire, the stew pot, the feather pole

#### B29. The fire

##### B29.a Warm hands in winter
| | |
|---|---|
| Who · where · when | 1–3 people already sitting at the fire (`SitOut`, `Chat`, `ListenStory`), in winter and on snowy days. **Often** in winter: each sitter every 6–10 s by hash, never two within 0.5 s |
| Beats | lean in 10° (0.4 s `Smooth`); both arms out to the flames (x 75, z ∓10), held 1.2 s; **rub**: the arms swap x 75 ↔ 85 at 4 Hz for 0.8 s; a shiver (roll ±4° at 10 Hz, 0.3 s); arms pulled in (x 40), a self-hug 0.8 s. End beat: one `Steam` blob at the head, a breath in the cold |
| Props | none |
| On a phone | two stubs reaching to the flames (an arm is 0.075 u ≈ 19 px), the rub, the white breath against the dusk |
| Sound · cheat | none · **"Winter fire: warm hands"** (sets snow, seats 3 at the fire) |
| Reuse | R `Sit`, R `Steam`, R the fire's sitter list (`MealDirector` pokers). N the rub beat |

##### B29.b Kids poke sticks in the fire
| | |
|---|---|
| Who · where · when | 1–2 kids at the fire with a grown-up sitting within 0.6 u. Evenings, **sometimes**; not during the bowl round |
| Beats | the kid squats 0.2 u from the fire (squash 0.8) with a `Twig`; B9.c's poke at kid scale: raise x 120 (0.3 s), thrust x 60 (0.15 s `Snap`) → `hit`: 3 `Sparks` + a small `Flare` (1.15); the kid hops back 0.04 u, arms up (x 70), delighted. 2–3 pokes. Then the twig's tip glows and the kid draws circles in the air (arm x 100, circle r 0.03 u at 1.5 Hz, 1.5 s). The grown-up holds out a hand: B7.b hand-over of the twig, which goes into the fire (`Log` arc, h 0.05). End beat: the kid sits by them, a hand on the kid's head (arm x 110, 0.8 s) |
| Props | `Twig` (R); an ember dot on its tip, orange, 0.012 u (N) |
| On a phone | sparks and the hop back read as poking. The ember circle is about 15 px across: check it at the default zoom, × 1.5 if it doesn't read |
| Sound · cheat | none · **"Kids poke the fire"** |
| Reuse | R B9.c `PokeFire` at kid scale, R `Twig`, R B7.b. N the ember tip and the circles |

##### B29.c A berry on a stick
| | |
|---|---|
| Who · where · when | a kid (now and then a grown-up) at the fire, late-summer and autumn evenings, while the stash has berries. **Sometimes** |
| Beats | takes a berry from a stash basket (bend, 0.4 s); pushes it onto a `Twig` (both hands together x 70, 0.4 s; the berry `Pop`s onto the tip); holds it over the fire (arm x 95, lean 10) for 2.5 s while it darkens and swells (scale 1 → 1.3); a spark pops off it → `hit`; pulls it back, blows on it (head forward 0.015 u twice, 2 small `Steam` blobs), eats it (hand to mouth x 135, chew bob 0.01 u at 8 Hz, 0.6 s), then fans the mouth (hand x 130, z ±30 at 5 Hz, 0.6 s): hot! End beat: a grin (`Laugh`, 0.6 s) |
| Props | `Twig` (R) with a berry (the `Berry` arc mesh, r 0.022 u, R) |
| On a phone | a stick held into the flames, then a hand fanning the mouth |
| Sound · cheat | none · **"Berry on a stick"** |
| Reuse | R `Twig`, `Berry`, `Steam`, `Laugh`. N the hold-over-the-fire beat |

##### B29.d Meat on a spit after a hunt
| | |
|---|---|
| Who · where · when | the hunter whose catch it was, the cook, the people at the fire. The evening after a rabbit catch (B6) or a deer (B13; the first deer's feast B13.c already names a spit). Rabbit: 1 catch evening in 2, the other goes in the stew (#676) [est]. Deer: every deer evening |
| Beats | **Set-up** (dusk, ~4 s): the hunter pushes two forked sticks in either side of the fire (crouch, push down 0.02 u, `Snap` → 2 `Dust` and a `Jolt`, twice), then lays the bar with the meat across them (arm x 150 → 100, `Back` 0.5 s). **Turning**: a sitter at the bar's end turns it (arm x 80, a small circle z ±20 at 0.5 Hz); the meat turns once every 4 s; every 2 s a drip makes a spark and a `Flare` 1.1; the meat browns from pink-brown to rich brown over the first evening hour (16.7 s). **Done**: the cook lifts the bar off (both arms x 100, `Back`), sets it on a flat stone, tears a piece (arm x 60 → 100, `Snap` 0.15 s; a brown piece `Pop`s into the hand) and goes round the ring as in B9.b with a piece instead of a bowl. Kids crowd in and sniff (head up +15°, lean 10, 0.6 s). End beat: the hunter gets the first piece and holds it up a moment (x 140, 0.6 s); a small `Cheer` |
| Props | the spit: two forked sticks 0.12 u and a bar 0.22 u (N, the same as B13.c's); a rabbit on it (a brown oval 0.05 u with four leg stubs, N) or a deer haunch 0.07 u (N); a piece 0.02 u (N) |
| On a phone | the spit across the fire is a strong shape; a turn every 4 s and a flicker on each drip read as roasting. The piece is ~5 px: the pose carries it |
| Sound · cheat | none · **"Roast on the spit (rabbit / deer)"** |
| Reuse | R B9.b's round, R B7.b, R `Flare`. N the props, the set-up, the turning sitter, the browning |
| Note | on a spit night the pot stays cold (B30.e) [est] |

#### B30. The stew pot (look signed off 2026-11-15, #676; these are its uses)

Today the pot has its look (soot-dark, the stew by kind, steam, bubbles) and the cook stirs and tastes (B9.d). What's missing
(feedback#78 on #676): someone filling it, bowls ladled at supper, and **cold and off the fire when no meal is on**, so an idle pot
doesn't read as a mistake. **The pot's day [est]:** cold beside the fire in the morning → filled mid-afternoon → lifted onto the
fire → simmers and is stirred (B9.d, R) → ladled at supper → lifted off, cold for the night. On a "a basket each" supper (the small
choice) or a spit night it stays cold all day.

##### B30.a Fill the pot (work)
| | |
|---|---|
| Who · where · when | the cook and one helper (a water carrier), mid-afternoon (view 15–16 h), once on each pot day |
| Beats | **Water**: the helper comes with a full `Bucket` (B4's heavy walk), lifts it (both arms x 100, lean −5, `Back` 0.4 s) and tips it in (the bucket rolls 100° over 0.6 s) → `hit`: 4 `Droplets` at the rim, a water-coloured disc rises inside to 60 %. **Food**: the cook brings a `Basket` or `FishBasket` from the stash and tips it in (B5's tip: 3–5 bits arc in, 0.06 s apart); the disc turns to the stew's colour and the bits show (#676's look by kind). **Onto the fire**: cook and helper crouch either side (arms x 60), lift together (`Back` 0.5 s, the pot rises 0.06 u), side-step 0.15 u and set it on the fire stones (`Squash` 0.2 s, `Jolt`, a puff of `Sparks` from under). The simmer starts |
| Props | `Bucket`, `Basket`, `FishBasket` (R); the pot (R) gets a second spot beside the fire |
| On a phone | the pot is ~0.09 u (22 px); a bucket tipped over it and the two-person lift onto the fire read |
| Sound · cheat | none · **"Pot: fill it now"** |
| Reuse | R B4, R B5 `TipBasket`, R+ B27's two-person carry (`Lead` / `Side`). N the pot's two spots and the lift |

##### B30.b Ladle the bowls at supper (work)
| | |
|---|---|
| Who · where · when | B9.b's bowl-giver, every supper at the fire |
| Beats | before each hand-over the giver stands at the pot: the ladle in (arm x 60 → 30, lean 25, 0.3 s) → `hit`: a `Steam` blob, and the bowl in the left hand shows stew (a dot in the stew's colour, `Pop`); then the walk to the eater (B9.b). The ladle stays in the pot between dips |
| Props | a ladle, dark wood, 0.09 u (N); `Bowl` (R) |
| On a phone | a dip into the steaming pot, then a walk with a bowl |
| Sound · cheat | none · "Meal now" (exists) |
| Reuse | R B9.b, R `Bowl`. N the ladle and the dip. One prop per doll (Hard in code 8): the ladle belongs to the pot |

##### B30.c Kids peek in (life)
| | |
|---|---|
| Who · where · when | 1–2 kids while it simmers at dusk. **Sometimes** |
| Beats | the kid comes up behind the cook, stands on tiptoe (offset +0.03 u, squash 1.08, 0.3 s), leans over the rim (lean 20, head pitch −25) for 0.8 s; a `Steam` puff in the face → `Flinch` (back 0.04 u, 0.2 s), wipes the face (arms x 140 in turn, 0.5 s), sniffs (head up +15°, two bobs) and grins. If the cook is there she shoos with the stirring stick (arm z ∓60, two flaps, 0.5 s) and the kid runs off laughing. End beat: from 0.4 u the kid looks back and hops |
| Props | none |
| On a phone | a small doll on tiptoe over the pot, the jump back from the steam |
| Sound · cheat | none · **"Kids peek in the pot"** |
| Reuse | R `Flinch`, `Steam`, B17.b's shoo. N tiptoe-and-peek over a rim |

##### B30.d Someone sniffs and nods (life)
| | |
|---|---|
| Who · where · when | a grown-up passing the simmering pot within 0.3 u on their way (no detour). **Often** at dusk, at most one per 20 s |
| Beats | slows (0.2 s), turns to the pot (0.3 s), leans 15 toward it, sniffs (head up +10° twice, 0.15 s each, bob 0.01 u), a slow nod (lean 4 → 14 → 4, 0.4 s), pats the belly (arm x 40, z ∓20, two pats in 0.4 s), walks on. If the cook is there she nods back |
| Props | none |
| On a phone | the stop and the belly pat: "smells good" |
| Sound · cheat | none · **"Someone sniffs the pot"** |
| Reuse | R B7.a's nod. N the sniff (a short head beat for dolls) |

##### B30.e Cold and off the fire (state)
| | |
|---|---|
| When | no meal on: morning to mid-afternoon, after supper, a "basket each" day, a spit night |
| Look | the pot stands on three stones 0.15 u beside the fire ring, not on it; no steam, no bubbles; inside dark and empty (a flat dark disc 0.01 u under the rim); the ladle leans against it |
| Beats | after supper the cook scrapes it out (arm x 70, three circles in 1.5 s), and with a helper lifts it off the fire (B30.a's lift, backwards); a kid stacks the bowls beside it (B7.b, then `Squash` on the stack) |
| On a phone | no steam and set to one side: "not cooking now" |
| Sound · cheat | none · **"Pot: cold / cooking"** (toggle) |
| Reuse | R `MealDirector.DrawPot` (its `show` flag and the steam), R+ a second position. N the scrape |

#### B31. The feather pole (#566, with #691)

Today: one pole at the camp's edge; one or two prayer visits a day (`Life/LifePlanner.Prayer.cs`, `DollStyle.Pray`, clip
`566-feather-pole`); cheat "Feather pole: pray now". feedback#79 on #566: a player didn't know what the pole is, so the visits
must be seen in a normal visit.

##### B31.a A new feather after a good event
| | |
|---|---|
| Who · where · when | the chief (else the eldest) with the people the event is for: the couple after a marriage, the parent with a newborn, everyone near when the village is founded (the era moment). The next dusk after the event. **Rare** (a few a game year) |
| Beats | they walk to the pole (a couple walks together, B7.c); the chief holds the new feather up (`HoldUp`, x 160, 1.2 s) and it catches the light (a white flash star, 0.1 s); ties it on: both arms at the pole x 95, a fiddle (±10° at 4 Hz, 1.5 s) → `hit`: the feather `Pop`s on, the pole `Jolt`s, the old feathers flutter (`Sway` 8°, 6 Hz, τ 0.3 s). All of them `Pray` for 3 s; the person it is for touches it (arm x 110, 0.8 s). End beat: they step back and look up at it (`LookUp`, 1 s); a kid points at the new one |
| Props | a single feather, 0.06 u (N, the pole's feather shape scaled down); the pole drawn by feather count (R+, the pattern of `ConsequenceProps.Charms(count)`): new feathers spiral down from the top, 0.03 u apart, tilted out 30°. Colour by event [est]: white for a newborn, red for a marriage, ochre for the village. Up to 12 drawn; after that a new one recolours the oldest |
| On a phone | a feather ≈ 22 px at the props' 1.5 scale; over the years the pole fills up (the user: "the pole fills up over the years", #692) |
| Sound · cheat | a soft `Chime` at the tie [est] · **"Feather pole: tie a feather (newborn / marriage / village)"** |
| Reuse | R `Pray`, `HoldUp`, `LookUp`, B7.c, `Sway`. N the tie beat; sim: a saved list of the pole's feathers (kind, year) and the three event hooks (lane: sim) |

##### B31.b Kids dare each other to touch it
| | |
|---|---|
| Who · where · when | 2–4 kids playing within 1.5 u of the pole, by day. **Sometimes**; never during a prayer |
| Beats | the kids bunch up 0.4 u from the pole; one is pushed forward (a shove, arms x 80; the darer stumbles 0.05 u); creeps in (B6's creep at kid scale: a 0.04 u step in 0.4 s, still 0.5 s, 4 steps), looking back twice (yaw 150°, 0.3 s); reaches (arm x 100, lean 20), pulls back once (0.3 s), then touches → `hit`: the feathers flutter (`Sway` 8°); the kid squeals (hop 0.05 u, arms up x 160) and runs back; the others hop and laugh, and the next one creeps in. End beat: a grown-up near the pole turns to look (`Turn`) and the kids scatter |
| Props | none |
| On a phone | one small doll creeping toward the pole, the others bunched behind, then the run back |
| Sound · cheat | none · **"Kids dare at the feather pole"** |
| Reuse | R B6's creep (`HuntStalk`), `Laugh`, `Turn`, `Run`. N the dare group (roles `Darer` / `Egger`) |

##### B31.c Prayer visits you see in a normal visit (rate only)
No new animation. Raise the rate [est]: the midday visit every day (55 % today), the dusk one as now (80 %), so about 1.8 visits a
view day; and B11 may start one as a cheap story when the pole is in view and none has played for 3 real minutes.

---

### #692 part 2: the Keeper's tree visits

Today the Keeper's tree stands in its ring of stones (`View/KeeperTreeKit.cs`), carries the charms (#635), glows at night and is
never cut (decisions.md 2026-11-14 "Wood comes from the forest"). Nobody visits it. **The visit spot** is the stone ring's edge
plus 0.08 u, on the camera's side of the trunk where there is room, so the visit is seen.

##### B32.a Sit under it
| | |
|---|---|
| Who · where · when | 1–2 grown-ups on a midday `SitOut` or `Nap`, once the tree has a crown (stage 3 or more). **Sometimes**, more in summer |
| Beats | walk to the trunk, turn, back to it 0.06 u off, slide down to sit (squash 1 → 0.7, 0.6 s `Smooth`), lean back −10 on the bark. Idle: the head droops twice in 6 s (pitch −20 over 1 s, snaps up in 0.15 s); one leaf falls on them (`Leaves` 1) and they brush it off (arm x 120, z ∓40, 0.3 s). End beat: stand, `Stretch` (1 s), one pat on the trunk (arm x 90 → `hit`, crown `Sway` 3°) |
| On a phone | a doll sitting against the tree, nodding off |
| Sound · cheat | none · **"Keeper's tree: sit under it"** |
| Reuse | R `Sit`, `Nap`, `Stretch`, `Leaves`, the crown's sway. N the back-to-the-trunk sit |

##### B32.b Touch the bark in passing
| | |
|---|---|
| Who · where · when | anyone walking within 0.4 u of the trunk on their way (no detour over 0.3 u). **Often**, at most one per 30 s |
| Beats | a grown-up slows to 0.6×, the near arm out (z 60 → x 80, 0.3 s), the hand trailing along the bark for 0.6 s, a small nod (lean 8, 0.3 s), on. A kid slaps it instead (arm x 100, `Snap` 0.1 s → `hit`, the leaves shiver 2°) and runs on |
| On a phone | a hand out to the tree while walking |
| Sound · cheat | none · **"Keeper's tree: touch the bark"** |
| Reuse | R walk. N the trailing hand over a walk |

##### B32.c Kids circle it
| | |
|---|---|
| Who · where · when | 3–5 kids at play, tree stage 2 or more, by day. **Sometimes** |
| Beats | B2.e's ring round the trunk (r = the stone ring + 0.1 u), hands joined (arms z ∓70), skipping (hop 0.02 u at 2.5 Hz, 0.3 u/s), one round each way; then all run in and touch the trunk together (`hit`, crown `Sway` 3°) and fall back on their bottoms (squash 0.7 → sit, 0.3 s), laughing (1 s) |
| On a phone | a ring of small dolls round the tree |
| Sound · cheat | none · **"Kids circle the Keeper's tree"** |
| Reuse | R+ B2.e `RingGroup` (the centre is the tree), R `Laugh` |

##### B32.d The quiet visit after a death (the user's favourite)
| | |
|---|---|
| Who · where · when | the one closest to the dead (partner, else a grown kid, else a friend), alone. The first dusk after the death; once more at the first dusk of the next spring [est]. **A held moment** [est]: it waits up to two dusks for the Keeper to be watching, else plays unseen. Never two at once |
| Beats (~25 s) | **1 Walk** (4–6 s): from the fire, alone, 0.7× speed, head down (pitch −15), arms limp. The people at the fire turn and watch them go (`Turn`, 1.5 s); nobody follows. **2 Arrive**: at the ring's edge, look up at the crown (`LookUp`, 2 s). **3 Touch**: a step in, a hand flat on the bark (arm x 90, lean 10), held 3 s; the tree's dusk glow comes up a little (+0.1 for 4 s, `KeeperTreeKit`'s glow). **4 Sit**: B32.a's slide down against the trunk, arms in (x 40), head down, held 6–8 s; one leaf drifts down slowly (2 s) and stays on the shoulder. **5** If the box chose the tree to remember its dead (`remember:tree`): they stand, reach up on tiptoe (x 170, +0.02 u) and tie this death's charm (fiddle 1.2 s → `hit`: the charm `Pop`s onto the bough, #635's count + 1). Otherwise they rest the forehead on the bark (lean 25, 2 s). **6 End beat**: a long look up (2 s), then the walk back at normal speed, head level. Someone at the fire stands and walks out 0.3 u to meet them: a hug (B7.d) |
| On a phone | slow and still: one doll walking away from the fire at dusk to the glowing tree and sitting there alone. The leaf on the shoulder (5 px) is a bonus, not the read |
| Sound · cheat | the ambience dips 30 % for the visit [est]; no music · **"Keeper's tree: quiet visit (after a death)"** |
| Reuse | R walk, `LookUp`, `Sit`, `Turn`, B7.d, the charms (#635), the glow. N the visit plan (`LifePlanner.TreeVisits`, a held moment), the hand-on-bark and forehead poses |

##### B32.e The newlyweds walk to the tree
| | |
|---|---|
| Who · where · when | the couple, the dusk of their wedding after C3.a (or the next morning if it ended after dark). Every wedding |
| Beats | walk together hand in hand (B7.c); stand side by side facing the tree (2 s); both `LookUp`; each lays a hand on the bark at the same moment (arms x 90, 1.5 s); they turn to each other and hop together (0.03 u, the wedding's join); walk back as they came. (The marriage feather, B31.a, is the next dusk) |
| On a phone | two dolls hand in hand at the tree |
| Sound · cheat | none · **"Keeper's tree: newlyweds' visit"** |
| Reuse | R B7.c, `LookUp`. N only the plan |

##### B32.f A parent brings the newborn
| | |
|---|---|
| Who · where · when | a parent with the baby (the bundle at least 0.06 u, as C3.b), a morning in the first view days after a birth. At most one a game season [est] |
| Beats | walk with the bundle in the arms (x 60); stop at the ring; lift it toward the crown (both arms x 150, `Back` 1.5 s), a slow sway ±4°; a petal or a leaf drifts down past it (`Leaves` 1, blossom colour at stage 3–4): the tree's answer; cradle again (x 60). End beat: a small `Bow`, walk back |
| On a phone | the bundle held up under the tree; an echo of the newborn at the glass (C3.b) |
| Sound · cheat | none · **"Keeper's tree: newborn visit"** |
| Reuse | R C3.b's bundle and lift, `Leaves`, `Bow` |

##### B32.g The old one's afternoons there
| | |
|---|---|
| Who · where · when | the oldest person in the box once they are old (the age the old-age rule uses [est]), each afternoon (view 14–16 h) while they live. The last days can't be known ahead, so this is "while they are old" |
| Beats | a slow, bent walk (0.6×, lean 12); B32.a's sit against the trunk; dozing on and off. Now and then a kid brings a flower (B33.c) and hands it over (B7.b), sits beside them 4 s; the old one pats the kid's head (arm x 110). End beat: at dusk their grown kid (or another grown-up) takes both hands (arms x 80), pulls them up (`Back` 0.5 s) and walks them home slowly (B7.c). After they die, B32.d plays for their closest one |
| On a phone | the same old doll under the tree every afternoon: the player learns the habit |
| Sound · cheat | none · **"Keeper's tree: the old one sits there"** |
| Reuse | R B32.a, B7.b, B7.c, B33.c's flower |

##### B32.h The eldest tells the kids who planted it
| | |
|---|---|
| Who · where · when | the eldest grown-up and 2–4 kids, an afternoon, tree stage 3 or more. **Sometimes** (1 day in 4) |
| Beats | the kids sit in a half ring facing the eldest under the tree; the eldest pats the trunk (`hit`, crown `Sway` 2°), then **points up at the glass** (`Point`, arm x 150, toward the camera's side); the kids turn their heads up to the glass one after another (0.12 s apart, `LookUp`); one waves at the glass (`WaveSmall`). The eldest mimes the planting: crouches, pokes a finger into the ground (arm x 40, lean 35, 0.5 s), then rises with both arms slowly up (x 20 → 170 over 2 s, `Smooth`): it grew. The kids copy, arms slowly up, and laugh. End beat: one kid pats the trunk the way the eldest did; they scatter |
| On a phone | the point up at the glass and the kids' heads turning: the Keeper planted it. Closed world: the planter is the Keeper, nothing outside the box |
| Sound · cheat | none · **"Keeper's tree: the eldest tells the kids"** |
| Reuse | R `Point`, `LookUp`, `WaveSmall`, `Laugh`. N the planting mime |

---

### #692 part 3: grass, saplings, rocks, fallen branches

#### B33. Grass and tall grass

##### B33.a Roll in the grass
| | |
|---|---|
| Who · where · when | 1–3 kids at play on grass or tall grass, spring and summer. **Sometimes** (on a slope: B49.b) |
| Beats | the kid flops down (squash 0.7, 0.2 s, into `Lie`), rolls sideways three times (roll 0 → 360° in 0.4 s each, moving 0.05 u a roll), 4 `Grass` blades at each turn; stops on the back, arms out (z ∓90), giggles (bob 0.01 u at 9 Hz, 0.8 s); sits up with two green bits on the head (0.008 u dots, gone at the next meal). Tall grass flattens where they rolled for 3 s |
| On a phone | a small doll turning over and over, grass flying |
| Sound · cheat | none · **"Kids roll in the grass"** |
| Reuse | R `Lie`, `Grass` puff, R `GrassHide` flattening. N the roll |

##### B33.b Lie back and look up
| | |
|---|---|
| Who · where · when | 1–2 people (a kid with a parent, or a couple) on grass at midday in summer. **Sometimes** |
| Beats | sit, lie back (`Lie`, 0.6 s), hands behind the head (arms x 170, z ∓40), still 6–10 s; now and then one points straight up (1 s) and the other turns the head to look (0.3 s); a soft laugh together (bob). End beat: one sits up, stretches, holds out a hand; they go. They look up at the light over the box; nothing outside it is named |
| On a phone | two dolls lying side by side, an arm pointing up |
| Sound · cheat | none · **"Lie back in the grass"** |
| Reuse | R `Lie`, `Point`, `Stretch`. N hands-behind-the-head |

##### B33.c Pick flowers
| | |
|---|---|
| Who · where · when | a kid or a grown-up in tall grass with flowers (12 % of tall tufts carry one, `View/BoxView.Eco.cs:207`), spring and summer. **Sometimes** |
| Beats | walks slowly through the tall grass, bends at a flower (lean 35, 0.3 s), picks it (arm x 40 → 60, `Snap` 0.1 s → `hit`, 2 `Grass` blades) and stands holding it up. 2–3 picks make a little bunch. Then gives it away (B7.b): to a parent, a sweetheart, the old one at the tree (B32.g), or lays it on the remembering stone. The one who gets it sniffs it (B30.d's sniff) and tucks it behind the ear (the bunch moves to the head until night) |
| Props | `Flower`: a stem 0.04 u and a head 0.015 u in a `Palette.Flowers` colour; a bunch of 3 (N, unless the flower in `PairBeats` exists as a mesh: then R) |
| On a phone | a bright dot held up; the hand-over is the read. The baked flower dot stays in the grass [est: accepted] |
| Sound · cheat | none · **"Pick flowers"** |
| Reuse | R B7.b, `Mourn` with a flower. N or R the flower prop, N the pick |

##### B33.d Blow a grass whistle
| | |
|---|---|
| Who · where · when | a kid (sometimes two) on grass, not in winter. **Sometimes** |
| Beats | pulls a blade (bend, pull, `Snap`, 1 `Grass` blade); holds it between the hands at the mouth (both arms x 125, z ∓15); blows: lean −5, the head bobs forward 0.015 u, stretch 1.05, 0.4 s → `hit`: 2 short white lines burst at the hands (a `Steam`-like puff, N tint). Two duds (nothing comes out, a shrug), then it works: nearby kids turn (`Turn`) and cover their ears (arms x 150, z ∓60, 0.8 s), then laugh and all try |
| On a phone | hands at the face, the others' hands at the ears |
| Sound · cheat | a reed squeak: no CC0 one found yet; fallback the `Flute` cue pitched up [est] · **"Grass whistle"** |
| Reuse | R `Turn`, `Laugh`. N the blow and the ears |

#### B34. Saplings, seedlings, young trees (wild ones, from the earned seeds #724; never the Keeper's tree)

##### B34.a Water a sapling (work)
| | |
|---|---|
| Who · where · when | the morning water carrier on a dry day (no mist that day), when a wild seedling or young tree stands within 1.5 u of the camp. **Sometimes** |
| Beats | walks over with the `Bucket` after the dawn run (B4), stops 0.08 u from it, crouches, tips the bucket slowly (roll 70° over 1.2 s): 6 `Droplets` in 1 s aimed at the foot → `hit`: a darker wet patch `Pop`s on the ground (r 0.05 u, fades over a view hour) and the little tree perks up (scale y 0.9 → 1.05 → 1, `Back` 0.4 s). End beat: stands, looks at it, nods |
| On a phone | a bucket tipped over a small tree; the dark patch |
| Sound · cheat | none · **"Water a sapling"** |
| Reuse | R B4, `Droplets`. N the pour. View only: no growth change [est], so the balance holds |

##### B34.b Ring a sapling with stones (work, once per sapling)
| | |
|---|---|
| Who · where · when | a grown-up with a kid helping, the first view day a wild sapling stands within 1.5 u of the camp. Once per sapling, at most 4 rings in the box |
| Beats | the grown-up carries 3 stones in the arms (`Arms` slot), the kid one in the hand; each crouches and sets a stone into a ring r 0.06 u round the sapling (lean 30, arm x 40, 0.4 s → `Squash` on the stone + 1 `Dust`); 6 stones in two trips. End beat: both stand back; the kid hops |
| Props | stones in the arms (3 grey icos, N); the ring stays (R+, a smaller `KeeperTreeKit` stone ring) |
| On a phone | the ring echoes the Keeper's tree: "they look after it" |
| Sound · cheat | none · **"Ring a sapling with stones"** |
| Reuse | R+ the Keeper's ring. N the carry of stones and the set-down |

##### B34.c A child plants a twig beside it
| | |
|---|---|
| Who · where · when | a kid who watched B34.a or B34.b, right after it. **Sometimes** |
| Beats | picks up a `Twig` (bend, lift), crouches 0.06 u from the sapling, pushes it into the ground (both arms x 30, lean 35, down 0.02 u, `Snap` 0.15 s → `hit`, 1 `Dust`; the twig stands), pats the soil round it (arms x 40 in turn, 3 pats), "waters" it from the bucket's last drops (2 `Droplets`), and nods at it. The twig stays for a season (at most 4 in the box). No side-by-side height check (measuring against saplings was dropped) |
| On a phone | a kid crouched by a twig beside a little tree |
| Sound · cheat | none · **"A kid plants a twig"** |
| Reuse | R `Twig`. N the plant beat and the standing twig |

#### B35. Rocks and pebbles

There is no rock to sit on in the camp today (the box has the fire ring's stones, the remembering stone and the Keeper's
outcrops). **New [est]:** two low flat boulders at the camp's edge (0.07 u high, 0.12 u wide, `Palette.Rock` icos), placed by
the founders' camp on free ground, never on a path or a lot. A Keeper's outcrop near the camp counts too.

##### B35.a Sit on a rock
| | |
|---|---|
| Who · where · when | a grown-up resting between work, or two chatting (B7.a), by day. **Often** (it is a seat). Kids: **sometimes** |
| Beats | grown-up: walks up, turns, sits on top (offset +0.06 u, `Sit`). Kid: climbs on (hop 0.07 u, 0.4 s), stands on top, arms up wide (`PoseBig`, 1 s: king of the rock), jumps off (hop, `Bounce` landing, `Dust`) |
| On a phone | a doll sitting higher than the ground; a kid on top, arms up |
| Sound · cheat | none · **"Sit on a rock / kid on the rock"** |
| Reuse | R `Sit`, `PoseBig`, B7.a. N the boulders and the climb |

##### B35.b Stack pebbles
| | |
|---|---|
| Who · where · when | 1–2 kids, or an old one, on a rock or at the pond's bank. **Sometimes** |
| Beats | crouch; pick up a pebble (bend, arm x 40 → `hit`, it `Pop`s into the hand); set it on the stack (arm x 60, slow 0.5 s, a 0.3 s hold: balancing; the stack wobbles 3°, 4 Hz, τ 0.3 s). 1 → 5 pebbles, each smaller (0.02 → 0.012 u). On the fifth: a pause, both hands away slowly (arms out z ∓40, 0.6 s), then `Cheer`. 1 time in 3 it topples: the pebbles bounce and roll off (`BounceRoll`, `Dust`) and they laugh. The stack stays for the view day (at most 3 in the box) |
| Props | pebbles 0.012–0.02 u (N); the stack drawn by count (N) |
| On a phone | a 5-high stack is ~17 px; the slow hands-away is the read |
| Sound · cheat | none · **"Stack pebbles"** |
| Reuse | R `Cheer`, `Laugh`, `Arc.BounceRoll`. N the stack |

#### B36. Fallen branches (the deadfall under wild trees, `PropKind.Branch`)

##### B36.a Stick sword fight
| | |
|---|---|
| Who · where · when | 2 kids near the deadfall under a wild tree. **Sometimes** |
| Beats | each picks up a fallen branch (bend, lift) and snaps it to size over the knee (both hands x 70, `Snap` → `hit`, 2 `Chips`; half drops); en garde (arm x 110 pointing at each other, 0.5 s); then B3.b's duel as built (`PlayDuel`, `PlayBlock`). End beat: both sticks up high (x 170), then dropped back on the deadfall |
| On a phone | two small dolls with sticks crossing; the white flash at each cross |
| Sound · cheat | a light wood knock at each cross (`impactWood_light`, already in the project) [est] · **"Kids sword fight with sticks"** |
| Reuse | R B3.b, R `Twig` / `Branch`. N the snap-to-size and the en garde |

##### B36.b A stick horse
| | |
|---|---|
| Who · where · when | a kid with a long branch, by day. **Sometimes** |
| Beats | the branch held between the legs, front end up at the chest (arm x 60, the branch angled 30° down to the back) [est]; gallop: hop 0.03 u at 3 Hz, lean 10 forward, pitch rocking ±6° in step, round a 1–1.5 u loop in the camp; now and then it rears: stop, lean −15, the branch's front up (arm x 110), 0.4 s, and off again. A toddler toddles after (B2.d). End beat: the kid leans the "horse" against a tent (it stays a view hour) and pats it twice (arm x 90) |
| On a phone | the rocking hop with a stick reads as riding |
| Sound · cheat | none · **"Stick horse"** |
| Reuse | R `Branch`, B2.d. N the ride pose (a new hold for the branch) and the gallop |

---

### #692 part 4: animals

##### B37 Frogs: kids catch one and let it go
| | |
|---|---|
| Who · where · when | 1–2 kids at the bank where a frog sits (`View/PondLife.cs`, 2 by day), spring and summer. **Sometimes** |
| Beats | creep to the frog (B6's creep, 3 steps); pounce: lean 40, both arms down x 60, `Snap` 0.15 s → `hit`, 3 muddy `Droplets`; the frog is in the cupped hands (its transform moves there). The kid stands, holds the hands up to the face (x 130), peeks in (head −20, 0.6 s); the frog wriggles (`Wobble` 15°, 8 Hz); the friend leans in to see. Then the kid crouches at the water and opens the hands (arms apart z ∓50, 0.3 s): the frog hops in (`Flee`, R) with a `Ring`; the kid waves (`WaveSmall`). Miss (1 in 2): the frog hops in first, the kid flops (squash 0.6, 6 `Droplets`), sits up dripping and shakes off (B3.a's end beat); the friend laughs. No croak imitating (dropped) |
| On a phone | the pounce, the cupped hands held up, the frog hopping back into the water |
| Sound · cheat | none · **"Kids catch a frog"** |
| Reuse | R the frog and its `Flee`, R B6's creep, B3.a's shake. N the cupped hands and the frog in them |

##### B38.a Deer: watched grazing from the wood's edge
| | |
|---|---|
| Who · where · when | 1–3 people (a grown-up with kids), when the herd grazes within 1.5 u of the camp's edge, by day. **Sometimes**; never during a deer hunt or the dawn at the pond (B14.a) |
| Beats | they stop at the edge, 0.8–1.2 u from the deer (outside their alert radius), stand still side by side; the grown-up crouches beside a kid (squash 0.8) and points (arm x 90, 1.5 s); they watch 6–10 s, heads following the deer. A doe looks up (`Alert`): everyone freezes (B13's freeze) until she grazes. End beat: two slow steps back, then they turn and go |
| On a phone | a little group standing still, facing the deer, a pointing arm |
| Sound · cheat | none · **"Watch the deer"** |
| Reuse | R P0's `Alert` and `Graze`, B13's freeze, `Point` |

##### B38.b Deer: kids creep up and the deer bolt
| | |
|---|---|
| Who · where · when | 2–3 kids, the same conditions. **Rare** (1 day in 4); not in spring while fawns are small [est]; no hunt within 1 u that day |
| Beats | the kids crouch-creep in a line (B6's creep, kid scale) from 1.2 u; they freeze when a deer lifts its head (B13's freeze); at 0.6 u one kid giggles (laugh bob) or steps on a twig (1 `Chips` at the foot) → `hit`: the stag `Alert`s, then the herd `Bolt`s (white rumps); the kids jump up and run after them 0.3 u, arms out, stop, arms drop, look at each other; one shrugs and they all laugh. End beat: they walk back; a grown-up shakes the head at them (yaw ±20° at 4 Hz, 0.5 s) |
| On a phone | a row of crouched kids, then the deer bounding off |
| Sound · cheat | none · **"Kids creep up on the deer"** |
| Reuse | R B6 creep, B13 freeze, P0 `Alert` / `Bolt`, B6's shrug, `Laugh` |

##### B39.a Rabbits: a kid holds a kit
| | |
|---|---|
| Who · where · when | a kid at the meadow's edge in spring, while the rabbits have young. **Rare** (1 spring day in 3); no hunter within 1 u |
| Beats | the kid crouches very still (3 s); a kit hops up (a planned hop toward the kid); the kid scoops it slowly (both arms x 50 → 70, 0.8 s `Smooth`) and holds it at the chest (x 60), its ears twitching (8 Hz); strokes it (one arm x 70 ↔ 90, 3 strokes in 1.5 s); turns and shows it to another kid (arms out x 80). Sets it down (crouch, arms x 40): it hops back to its mother (2 hops). End beat: the kid waves after it |
| Props | a kit: the rabbit doll at 0.6 scale (N look, R doll) |
| On a phone | a kid holding a small rabbit at the chest |
| Sound · cheat | none · **"A kid holds a rabbit kit"** |
| Reuse | R `RabbitDoll`, `RabbitHerd` hops, `WaveSmall`. N the hold. A held kit is never hunted that day [est] |

##### B39.b Ducks: are they seen enough? (rate check, feedback#62 on #692)
No new animation: the duck uses are B15.a (the egg run, as built in #574: "Gather an egg now"), B2's chase and B15.d (crumbs). The
check: in a camp day with ducks, **at least one duck use is seen per view day, two on most days** [est]; B11 lists "feed the
ducks" (B15.d) as a cheap story when ducks are in view. If B15.d is not built yet, it is built as specced. Test: over 10 view days
with ducks placed, the planned duck uses per day are never 0. Cheat: **"Kids feed the ducks"** (if missing).

##### B39.c Fish: kids peer into the water and try to catch one by hand
| | |
|---|---|
| Who · where · when | 1–2 kids at the bank once fish are placed (B16.e), summer. **Sometimes** |
| Beats | the kid kneels at the edge (B4's kneel), leans far (lean 45), head down, watching the fish shadows (B70.b); a shadow drifts close; the hand goes down slowly (arm x 45 → 80, 1.2 s); a hold; the grab (`Snap` 0.1 s) → `hit`: 6 `Droplets` and a `Ring`, the fish darts (B70's dart); the hand comes up empty and dripping (2 drops); the kid looks at it, shakes it (z ±20 at 5 Hz) and laughs. 1 in 6 a splash in the face (B16.b's miss). They never catch one [est]: fishing is the grown-ups' work and the fish keep their floor |
| On a phone | a kid lying over the edge, the splash, the empty hand |
| Sound · cheat | none · **"Kids try to catch a fish by hand"** |
| Reuse | R B4 kneel, B16.b miss, `Laugh`. N the slow reach and grab |

---

### #692 part 5: the rest of the camp

Shorter specs, one table per thing. Columns: **Who · when · how often** · **Beats** (with timings) · **Props · reuse** · **Cheat**.
The read on a phone is in the beats' last words. None has a sound unless it says so.

#### B40. Tents
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B40.a Kids peek out | kids waking at dawn; **often** (at most once per tent a day) | a kid's head pops out of the door (lean out 0.04 u from inside, `Peek`), looks left and right (yaw ±30°, 1 s), ducks back in (0.2 s), pops out again and runs out. Reads: a head in the doorway | R `Peek`, R the indoor/door switch | **"Kids peek out of the tents"** |
| B40.b A toy or a charm on the tent | a kid or a parent; **rare** (once per tent, at most 2 things a tent) | reaches up to the door pole on tiptoe (arms x 160, +0.02 u), ties it (fiddle 1 s) → `hit`: it `Pop`s on and dangles (`Sway` in the wind); the door flap `Jolt`s; the kid flicks it (arm x 140) so it spins, and watches. Reads: a small coloured thing hanging at the door | N a small wooden figure 0.02 u, a string of beads 0.03 u; R `Sway` | **"Hang a toy on a tent"** |
| B40.c Sitting in the doorway at dusk | a grown-up (a kid may join), dusk (view 17–19); **often** (1–2 tents) | sits at the door, half in (0.03 u into the door), leans back −5, watching the fire; a kid comes and sits against them; an arm round the kid (arm z ∓70). At bedtime they go in. Reads: a doll in the lit doorway | R `Sit`, the door spot | **"Sit in the tent doors (dusk)"** |

#### B41. The stash pile
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B41.a Kids count the berries | 2 kids at the stash after a berry tip, autumn; **sometimes** | crouch at the baskets; one pokes each basket in turn (arm x 70, one poke every 0.5 s, a head bob with each, 5 pokes); at the end both throw their arms up (x 150): so many! and `Cheer`. Reads: pointing at each basket, then arms up | R `Cheer`, the stash's baskets | **"Kids count the stash"** |
| B41.b A snack sneaked and caught | a kid (now and then a grown-up), by day; **sometimes** | sidles up looking left and right (yaw ±40°, twice), reaches into a basket (arm x 60, lean 25), a berry or a strip `Pop`s into the hand, up to the mouth → `hit`: a grown-up at the stash turns (0.2 s) and points; the sneak freezes (`Freeze`, 0.5 s), eats it fast and runs; caught after 0.3 u by the arm (both stop); the grown-up laughs. End beat: a rub on the kid's head (arm x 110, 0.5 s). Reads: the freeze with a hand at the mouth | R `Freeze`, `Point`, `Run`, `Laugh` | **"Snack sneak at the stash"** |

#### B42. The racks (with feedback#58 on #692: people tending the racks, meat as well as fish)
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B42.a Tending the racks (work) | the rack keeper (`RackKeeper`, `Life/LifePlanner.FishChain.cs`) mid-morning; the hide scraper at the hide rack; **often** (once a work morning per rack) | fish rack: walks the bar, touches each piece (arm x 150, 0.3 s each; it sways 5°), turns one over (it flips 180° in 0.3 s), fans the smoke (B16.c, 2 s). Hide rack: scrapes (`ScrapeHide`, R), then tugs a corner taut (arm x 90, back 0.04 u; the hide `Jolt`s). **Meat on the rack**: after a hunt, brown meat strips (0.06 × 0.015 u) hang beside the fish [est: the same rack]. Reads: someone checking each hanging thing | R `HangFish`, `ScrapeHide`, B16.c. N meat strips (view) and a meat count on the rack (lane: sim) | **"Tend the racks now"**, **"Hang meat on the rack"** |
| B42.b Kids duck under the hide rack | kids in a tag or chase that passes the rack; **often** when a game is near | the runner ducks (squash 0.7, lean 25, 0.3 s) under the hides; a hide brushes the head (`Sway` 6°); out the other side with a hop. The scraper shoos (B17.b). Reads: a kid bobbing under the hides | R B2.a runners, R+ route through the rack | **"Kids run under the hide rack"** |
| B42.c Kids count the fish | 2 kids at the fish rack; **sometimes** | as B41.a, each poked fish swings. Reads: pointing along the row | R B41.a | **"Kids count the fish"** |
| B42.d A kid sneaks a fish | a kid at the fish rack; **rare** (1 day in 4), at most one fish a day | on tiptoe (+0.03 u) pulls a fish off the bar (it `Pop`s off), runs; the keeper chases 0.4 u, gives up with hands on hips (arms z 70) and laughs; the kid shares it with another kid behind a tent (both `Taste`). The rack's count drops by one [est]. Reads: a kid running with a fish | R `Taste`, `Run`, `Laugh` | **"A kid sneaks a fish"** |

#### B43. The thicket
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B43.a Hide in it | hide and seek (B3.c); **sometimes** | the thicket's bushes count as cover; the hider crouches 0.08 u inside the edge; the bush sways as they go in (6°) and when they peek (3°): the seeker spots the sway. Reads: a bush that moves | R+ B3.c's cover list, R the bush shake | "Kids play: hide and seek" (exists) |
| B43.b Peek at rabbits from it | 1–2 kids, rabbits within 1 u, by day; **sometimes** | lie on the belly at the edge facing the meadow, part a bush with both arms (x 90, z ∓40; the bush leans 4°, held) and watch 4–6 s; a rabbit sits up: the kids freeze; then slide back out. Reads: two heads at the edge of the bushes | R `Lie`, `RabbitHerd` sit-up | **"Peek at rabbits from the thicket"** |
| B43.c Berry-stained faces | kids after picking or tasting; **often** in berry season | B17.a's purple mouth on any kid who ate 3 berries; at the meal a parent wipes it off with a thumb (arm x 110, two rubs, 0.5 s) and it fades. Reads: purple dots on small faces | R B17.a | "Berry kid now" (B17.a's) |

#### B44. Wild trees (never the Keeper's tree)
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B44.a Climb a low branch | a kid at a grown wild tree; **sometimes** | reaches up (x 170), pulls up (0 → +0.09 u over 0.8 s, a wiggle roll ±10° at 6 Hz), sits on the low branch on the camera's side of the trunk (+0.09 u, 0.05 u out), swinging (roll ±5° at 1 Hz) 6–10 s, waves to a kid below; jumps down (hop, `Bounce`, `Dust`). The crown sways 6° at the climb and the jump. Reads: a doll up in the tree | R `Sit`, `Wave`, the crown shake (Hard in code 1). N the climb | **"Kid climbs a tree"** |
| B44.b Nap in the shade | anyone's midday `Nap`, summer; **often** | B32.a's sit against the trunk at a wild tree | R B32.a | **"Nap under a tree"** |
| B44.c Lean on the trunk | a grown-up chatting near a tree; **often** | during a chat (B7.a) one leans a shoulder on the trunk (roll 12°, 0.05 u off it) | R B7.a. N the lean | "Force chat" near a tree |

#### B45. The pond
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B45.a Skip stones | a kid or a grown-up at the bank; **sometimes**. **Ask:** the user dropped "throwing pebbles in the pond" but #692 keeps "skip stones" | picks a flat stone (bend, `Pop`), stands side-on to the water (squash 0.85), arm back low (x −30, z 60, 0.3 s), whips it forward (`Snap` 0.12 s) → `hit`: the stone skims low (h 0.02) and skips 3 times with a `Ring` each (0.25 s apart, 0.15 / 0.12 / 0.08 u), then sinks with a last ring. 3 skips or more: `Cheer`; a kid's goes plop (one ring, h 0.1) and they laugh. Frogs and ducks within reach flee (P3). Reads: a row of rings across the water | R `Ring`, `Arc`, `Cheer`. N the side-arm throw and the skipping arc | **"Skip stones"** |
| B45.b A leaf boat | a kid at the bank, summer; **sometimes** | folds a big leaf (both hands x 90, fiddle 1 s), crouches, sets it on the water (arm x 40, lean 35 → `hit`, `Ring`) and gives it a push; it drifts out 0.3–0.5 u (0.04 u/s), turning 20°/s; the kid walks along the bank after it; it stops against a lily pad or a duck pecks it [est]. It stays until night. Reads: a green fleck drifting, a kid following it | N the leaf boat 0.03 u; R `Ring`, the lily pads | **"Leaf boat"** |
| B45.c Feet in the water | 1–2 grown-ups on the bank, summer afternoons; **sometimes** | sit on the edge facing the water, sunk 0.02 u at the front, lean back −10; a slow bob 0.008 u at 1.5 Hz and a `Ring` at the front every 2 s (dolls have no legs: the rings are the feet [est]). Reads: someone sitting at the water's edge, rings at their feet | R `Sit`, `Ring` | **"Feet in the water"** |

#### B46. Mist puddles
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B46.a Look at their reflection | a kid after a mist; **sometimes** | kneels over a puddle (B4's kneel), head down −40, still 1.5 s; pulls a face (head roll ±15°, twice) and hops back laughing; a second kid joins, both lean over, heads 0.05 u apart. Reads: two kids bent over a puddle | R B4 kneel, `Laugh` | **"Kids look in a puddle"** |
| B46.b Race to the next one | 2–4 kids right after a mist with 3 or more puddles; **often** then | they run puddle to puddle (0.5 u/s); the first there stomps (`Stomp`, `Droplets` and `Ring`, B1.d), the others pile in; three puddles in a row. Reads: kids running and splashing from puddle to puddle | R `Stomp`, B1.d | "Puddles now", then **"Kids race the puddles"** |

#### B47. Reeds
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B47.a Cut reeds to weave (work) | a weaver on a weaving day; **sometimes** | wades in at the reeds (sunk 0.03 u), grabs a bunch (arm x 80), cuts low (arm x 80 → 40, `Snap` → `hit`; the tuft flattens like `GrassHide`, `Grass` blades in reed colour), carries an armful to the tent and weaves (`SitWeave`). Reads: an armful of pale stalks carried from the water | N a reed bundle (3 stalks 0.12 u, `Arms` slot); R `SitWeave`, R+ `GrassHide` | **"Cut reeds"** |
| B47.b Reed whistles | a kid; **rare** | as B33.d, a reed held like a flute (arms x 110 forward, hands 0.03 u apart). Sound as B33.d | R B33.d | **"Reed whistle"** |
| B47.c Hide in the reeds | hide and seek near the pond; **sometimes** | the reeds join the cover list; the hider crouches at the reeds' edge (sunk 0.02 u); the reeds sway as they go in | R+ B3.c | "Kids play: hide and seek" |

#### B48. The stream bed
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B48.a Follow it | 2–3 kids in a line; **sometimes** | walk along the stream bed's cells, the leader balancing (arms z ∓90, roll ±6° at 1 Hz), hopping across it twice (0.05 u). Reads: a line of kids following the hollow | R walk, `Hop` | **"Kids follow the stream"** |
| B48.b A little dam | 2 kids; **rare**; only when the bed holds water [est] | carry stones (B34.b's carry), set 5 across (`Squash`, `Droplets`), pat mud on (arms x 40, brown drops); a small pool shows behind it (r 0.06 u, a view day, view only); then one pushes a stone out: a gush (6 `Droplets`) and they cheer. Reads: kids crouched in the stream, a little pool | R B34.b, `Droplets`, `Cheer`. N the pool | **"Kids build a dam"** |

#### B49. The hill
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B49.a Sit on top at dusk | 1–3 grown-ups (a couple, friends), dusk (view 17–18) in summer; **often** with a hill | walk up, sit on the top facing the camp and the fire; chat quietly (B7.a); stay till the lamps come on. Reads: small dolls sitting on the skyline of the hill | R `Sit`, B7.a | **"Sit on the hill at dusk"** |
| B49.b Roll down it | kids at the top, camp or village; **sometimes** | lie down and roll down (B33.a's roll, faster: 0.25 s a roll, 6–8 rolls down the slope), `Grass` blades; at the bottom stand up dizzy (roll ±12° at 3 Hz, fading over 1.2 s), sit down hard, laugh, run back up. Reads: a doll tumbling down a slope | R B33.a, `Laugh` | **"Kids roll down the hill"** |

#### B50. Paths
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B50.a Hop and race | 2–3 kids; **sometimes** | race from one end of a path to the other (0.55 u/s); the winner jumps with arms up; or hop along it (0.03 u at 2.5 Hz). Reads: kids running along the worn line | R `Run`, `Cheer` | **"Kids race on the path"** |
| B50.b Meet and chat | two walkers whose ways cross on a path; **often**, at most one per 20 s in view; never on an urgent carry [est] | they stop and chat 4–6 s (B7.a), then go on | R B7.a | "Force chat" on a path |

#### B51. The remembering stone: a small gift on feast days
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B51 | 1–2 family members of a name on the stone, the morning of a feast (the festival, the harvest ritual, a wedding) and on the anniversary of the death [est: the box has no birthdays]; **rare** | walk with a gift (a flower, a small `Bowl` of berries, a pebble), kneel at the stone (B4's kneel), set it at the foot (arm x 40, lean 35 → `Pop` on the ground), touch the stone (arm x 90, 1 s), `Bow`, walk back. The gift stays a view day (at most 4). Reads: someone kneeling at the stone, a bright dot left at its foot | R `Mourn`'s flower, B4 kneel, `Bow` | **"A gift at the remembering stone"** |

#### B52. Lanterns at the tents
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B52.a Light each lantern at dusk (work) | the lamplighter (`LightLanterns`, today only at the gathering place); **often** (every dusk) | walks tent to tent with a burning stick (B29.b's ember tip on a `Stick`), reaches up to the lantern on each door pole (arm x 150) → `hit`: it lights (`NightLamps` per lamp) with one spark star; 1.5 s apart plus the walk. Reads: the tents' lights coming on one after another | N a small lantern on each tent's pole (0.03 u, or the `Lantern` piece scaled, R+); R `NightLamps` | **"Light the lanterns now"** |
| B52.b Kids chase moths | 1–2 kids at a lit lantern, summer, the first night hour (view 19–20); **sometimes** | 2–3 pale specks circle the lantern (r 0.04 u at 2 Hz); the kid jumps at them (hop 0.05 u, arms up x 170) and claps (both arms meet, `Snap` → `hit`); the specks scatter and come back. Reads: a kid jumping under a light [est: specks 0.016 u, pale yellow, or they vanish on a phone] | N a moth puff kind | **"Kids chase moths"** |

#### B53. Weeds and the forest edge (the vine folded in, #685)
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B53.a Pull a weed in the camp (work) | a grown-up; **sometimes**; only a seedling that crept onto a tent's door cell, the fire ring or a path in the camp [est]. Round the Keeper's tree and at the forest's edge the weeding stays the Keeper's (the tweezers, keepers-hands §5.5) | bend, grab (arm x 40), tug twice (lean 30 → 20 → 35, 0.2 s each), pull (lean → −10, `Back` 0.4 s → `hit`, 3 `Dust`; the seedling comes up with a dangling root, `Pop`), toss it to the edge (`Arc` h 0.08). The cell clears in the sim, at most one a view day [est]. Reads: a tug-of-war with a plant | N a weed-with-root prop; R+ the sim's pluck (`EcoModel.Overgrowth`) by the people | **"Pull a weed in the camp"** |
| B53.b Kids trip | a running kid crossing creeping seedlings at the forest's edge; **rare** | the tumble from B2.c (decided 2026-11-06: about 1 chase in 4), `Grass` puff, up laughing | R the B2.c tumble | "Kids chase rabbits: a kid tumbles" |
| B53.c A crown | a kid, summer; **sometimes** | twists weeds and flowers into a ring (both hands x 90, fiddle 1.5 s) and puts it on another kid's head (arm x 150); the crowned kid walks proudly (lean −8, chin up +10°). The crown stays until night. Reads: a green ring with bright dots on a small head | N a crown prop (green ring 0.05 u, 3 flower dots, `Head` slot) | **"Kids make a crown"** |
| B53.d Swing | a rope swing on a wild tree (Q3, the user 2026-11-15): its own spec below, **B53.d** | | | |


##### B53.d A rope swing on a wild tree (Q3: the user, 2026-11-15, "a rope swing on a wild tree"; **spec waits for sign-off**)
| | |
|---|---|
| Who · where · when | **The swing**: one per box, hung once the camp has a grown wild tree (stage 4) within 1.5 u of the fire with a low bough on the camera's side; never the Keeper's tree. **Hanging it** (work, once): a grown-up on a free afternoon (a `SitOut` borrowed, D rules), the first view day such a tree stands. **Swinging** (life): 1–2 kids at play, by day, not in rain, snow or winter [est]. **Sometimes** (about 1 view day in 3); B11 never twice within 30 s |
| Beats: hanging it (~8 s) | the grown-up walks to the tree with a coiled rope over the shoulder (`Arms` slot) and a plank under the arm; throws the rope over the bough: arm back x −30, up x 160 (`Snap` 0.15 s) → the rope's end arcs over (`Arc`, h 0.12) and drops on the far side (`Dust` 1); a second throw if the first misses (1 in 2 [est]); ties the two ends to the plank, crouched (both arms x 60, a fiddle ±10° at 4 Hz, 1.5 s); hangs on it once with both hands to test it (lean −15, squash 0.9, the bough dips 3°, 0.5 s) → `hit`: the crown `Sway` 3°. End beat: a step back and a nod at it (lean 8, 0.3 s) |
| Beats: swinging (a kid, 6–10 s) | walks to the plank, sits on it (`Sit`, offset +0.05 u, 0.4 s); both hands on the ropes (arms x 160, z ∓12); pushes off: lean back −20, the swing's arc ±25° at 0.5 Hz [est], the kid's legs-out kick at each front end (squash 1.05, lean −25, 0.15 s); a second kid pushes from behind (both arms x 90 → `Snap` forward at each back end, a step 0.03 u), then they swap. At the top of the last swing the rider jumps off forward (hop 0.06 u, arms up x 150, `Bounce` landing, `Dust` 2) and laughs. A lone kid pumps by leaning (±15° in time with the arc). End beat: the empty swing rocks to a stop (the arc decays τ 1.5 s) |
| Props | the swing (N): two ropes 0.16 u long (pale straw, 0.004 u thick) from the bough's underside to a plank 0.07 × 0.025 u, pivoting at the bough; drawn by the tree's view, it stays for good (a swing per box, never on a path cell). The coiled rope and the plank for the hanging (N, 0.03 u each) |
| On a phone | a doll moving back and forth under a tree, the pale ropes, the second kid's push. The rope at 0.004 u is under 1 px: drawn with a minimum width of 2 px [est], else the swing reads as a floating plank |
| Kids stay safe | a grown-up within 1 u while a kid swings [est]; the arc never over water, a path or the fire; the jump-off lands on open ground |
| Sound · cheat | a soft creak of the bough at each end of the arc (CC0, Kenney `impactWood_light` pitched down [est]) · **"Hang the swing"**, **"Kids on the swing"** (hangs it first if none) |
| Reuse | R `Sit`, `Arc`, `Dust`, `Laugh`, the crown shake (Hard in code 1), D rules borrow. N the swing prop and its pivot, the throw over the bough, the arc that carries the doll, the push |
| Tests | the swing only on a grown wild tree within reach (never the Keeper's tree, never over water or a path); one per box; the hanging plays once; over 10 view days the swinging uses only `Play` time and no kid swings without a grown-up within 1 u |
| AnimLab | `Tools/animlab/clips/692-b53d-hang-swing.json`, `692-b53d-swing.json` |

##### #692 part 5 notes (the user, 2026-11-16; decisions row 157): the nine clips sent back [est] where marked
- **No lantern poles in the camp.** B40.c (the doorway sit) and B52.a (the lantern round) are **houses-only** (`CampGeo5.HousesOnly`): never
  in the tent phase, not even by the cheat (the orchestrator's call for B52.a, flagged to the user). B52.b: the moths circle the fire's light
  (0.24 u out, to the side, 0.15 u up, specks 0.024 u) and a kid claps at them.
- **B40.b:** the toy or beads hang on the tent's canvas facing the camera, 0.2 u up; the kid ties them standing at the canvas.
- **B43.b:** the kids no longer lie on the belly (it read as falling): they creep up, crouch at the bush's two sides (lean 22), part the
  branches with one arm, freeze, creep back and giggle.
- **B44.a:** the seat is at least 0.18 u up (0.23 x the crown scale − 0.04, to 0.26), out along a bark bough 1.3 x the crown radius to the
  side as the camera sees it.
- **B44.c:** the leaner's back on the bark (lean back 12), the body's middle 0.058 u off the trunk's real face at the shoulder.
- **B46.a:** at the drawn puddle's rim (1.6 x its sim radius + 0.05), seen from the side, crouched and bent over, never flat.
- **B51:** the giver kneels outside the stone's drawn footprint (its renderers' bounds + 0.07).
- **B53.d:** a bark branch from the trunk out over the swing, the ropes tied under it; the swing follows the ride under way from the first push.

##### #692 part 5 retakes (2026-11-16): what changed so the clips read at phone scale (all [est], for the user's sign-off)
- **B40, B52, the tents' side:** a tent's uses (the peek, the toy, the doorway sit) and its lantern pole play on the side the home camera
  sees (yaw 28°): the door when it faces the camera within 60°, else the hem on the tent's wall turned just far enough toward the camera
  (`CampGeo5.ShownSide`). A doorway sit there watches the fire when it is in front, else out over the camp. Toys and beads hang on the
  pole's sides under the lantern (they hung inside it), 1.4 x.
- **B44.a:** the seat is 0.1 u under the crown (0.08–0.16 u, `ClimbSeatFor`), in box units after the kid's scale (+0.09 doll units read as
  barely off the ground); a short bark bough (0.14 u, out past the climber's side, a leafy tip) shows under the climber while the climb plays; the friend waves from beside
  the tree, not in front of it.
- **B44.b:** asleep against this tree's bark (the wild trunk's radius): leaning back −18, slumping forward and to the side (roll 14) every
  7 s, a slow breath, the arms folded in the lap (`NapPose`).
- **B44.c:** the leaner stands beside the trunk as the camera sees it and the other out to the side; the shoulder lean is 16°.
- **B45:** people stand at the drawn water's edge (0.035 u short of it), not at the bank cell's middle (up to 0.2 u up the slope).
  Reshoot2: the camp's water rings were drawn 0.06 x their scale under the given point (no ground given), under the raised pond: none ever
  showed. They now sit on the pond's surface at the spec's sizes.
- **B46.b:** each kid keeps a lane 0.065 u apart, side by side across the run.
- **B47.a:** the armful is seven green and straw stalks with brown cattail heads; one reed is green.
- **B53.a:** the weed in the hand is drawn 2 x. **B53.c:** the worn crown sits round the head (1.2 x the head's width, on its upper half).
- **B53.d:** dark rope (not straw on sand), 0.006 u wide (cap 0.01 u), up into the crown's underside; the plank 0.08 x 0.03 x 0.01 u,
  darker wood, lying across the swing; the rider sits on it (the sit no longer sinks through it).
  The swing hangs 0.14–0.2 u out from the trunk under the crown's edge (0.07–0.12 hid it on the bark).
- **B52:** the lamplighter and the moth kid stand beside the pole across the camera's view, not in front of the lantern; the dusk clips
  are shot with the first run's day hold off (real dusk).
- **B40.b, B40.c:** the tier stands beside the pole (not in front of it); the kid sits beside the grown-up across the camera's view.
- **B47.a:** the camera keeps with the weaver's armful to the tent.
- **B42:** the fish rack stays once it has stood (it popped out of view while the last fish went to the pile).

---

### #693: the choice props, a work use and a life use each

#693 asks for the **use pairs first**, for the user to sign off, then the build. The props and their stories are from
`Sim/DilemmaDefs.cs`, `Sim/SimCore.SmallChoices.cs` and `View/ConsequenceProps.cs` (what each looks like today). Each use below is
**sometimes** unless it says so, and plays only at the prop's own spot (`PropAnchor`).

#### B54.0 The pairs, for sign-off

| Prop (the choice that leaves it) | Work use | Life use |
|---|---|---|
| Feather pole (stories, small choices; one pole, #566) | tie a new feather after a good event (B31.a) | pray (built) · kids dare to touch it (B31.b) |
| Stack of berry baskets ("baskets first" in winter; "a basket each" supper) | gatherers take a basket from the stack in the morning and bring it back full | kids stack the baskets into a tower and it topples |
| Woodpile under a roof ("the woodpile" in winter) | logs stacked under the roof after chopping; fetched for the fire on wet days | when rain starts, 2–3 people squeeze under its roof; kids sit on the logs |
| Name stone ("a stone" to remember the dead) | a new name is cut when someone dies | kids trace the names with a finger and polish it with their sleeves (the callback line says so) |
| Charms on the Keeper's tree ("the tree" to remember) | tie the new charm (B32.d step 5) | kids flick the charms so they spin; passers touch one |
| Stew pot on stones ("one big pot" supper; the travellers' stew) | on "one big pot" nights the supper is cooked and ladled there (B30's beats at this pot) | when it's cold, kids drum on it with sticks |
| Axe in a stump (the travellers sent to camp apart) | wood is split on it | kids sit on it (the issue's example) |
| Headman's staff on a flat stone (the headman vote) | the headman takes it up for the walk round and the meeting, and puts it back | kids play headman with it while it lies there |
| Sacks of flour by the mill (young ones to the miller) | sacks carried from the mill to the homes and the bakery | a flour fight (the callback line says there was one) |
| Carved bird on a ridge pole (young ones to the roofers) | a roofer straightens and rubs it after a storm | kids flap their arms under it, flying |
| Long table with benches (a harvest feast) | the shared meal at it (the issue's example) | kids crawl under it during the feast; an old one naps on the bench after |
| Offering basket on a flat stone (an offering for the Keeper) | filled with the best food at feasts (the issue's example) | kids sit by it and watch the glass, waiting to see if the Keeper takes it |
| Little goat pen, gnawed at one corner (the pond family moved in with a goat) | the gnawed rail is mended | kids sit on the rails; one crawls through the gnawed gap |
| Crate of fish on the shore (the pond family sends fish) | the fish are moved from the crate to the rack | kids sit on the crate and wave across the pond to the family's shore |
| Peg with a name tag at a home (naming a baby) | each spring the parent ties the tag on with a fresh cord | the named child taps their own peg every morning on the way out |

No goat is drawn in the pen today. **Ask:** a goat in the pen would be a new animal kind and must take its share of
`AnimalBudget` (its comment: "never add a kind on top"); the pairs above work without one [est].
**Answered (Q7, 2026-11-15; the pen back 2026-11-16, "Bring a pen back"):** one goat in the pen, outside the animal budget, never
hunted, living only in the pen (sim: `SimCore.PenGoat`). The pen stands by the fire beside the pond family's boat.

#### B54.a–o The beats (short, after the pairs are signed off)

| # | Use | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|---|
| B54.a W | ~~Baskets: take and bring back~~ | **cut 2026-12-11 (#967):** the basket stack left the game (owner, feedback#134) | | |
| ~~B54.b L~~ | ~~Baskets: the tower~~ (removed 2026-11-16, the user's #693 notes) | 2 kids; **sometimes** | stack the baskets upside down, one on the other (arms x 120, then x 150 on tiptoe for the third); the tower wobbles (3°, 4 Hz) and falls (the baskets `BounceRoll`, `Dust`); the kids laugh and put them back side by side. Reads: a little tower that tips over | R+ the baskets mesh as 3 pieces | **"Kids stack the baskets"** |
| B54.c W | Woodpile: stack and fetch | the woodcutter after chopping; a fire-feeder on wet days; **often** | carries a `Log` and slides it onto the pile under the roof (arm x 60, push 0.04 u, `Jolt`); on a wet day someone takes one off and carries it to the fire | R `Log`, `StackWood` | **"Woodpile: stack / fetch"** |
| B54.d L | Woodpile: shelter from the rain | 2–3 people near it when rain starts; kids at play on dry days | in rain they hurry under the roof (`Run`) and stand pressed together (0.06 u apart), looking out at the rain, shoulders up (squash 0.95); on dry days kids sit on the low logs. Reads: people huddled under a little roof | R `Run`, `Sit` | **"Rain at the woodpile"** |
| B54.e W | Name stone: cut a new name | the toolmaker, the morning after a death in a box that chose the stone; **rare** | kneels, taps with a stone in the hand (`Hammer`'s stroke at small size, x 70 ↔ 100 at 2 Hz) → `hit` each tap: 1 `Chips` (grey); 6 s; a new row of name marks shows. Reads: someone tapping at the stone | R `Hammer`, `Chips`, the stone's rows by count (R+) | **"Name stone: cut a name"** |
| B54.f L | Name stone: trace and polish | 1–2 kids; **sometimes** | a kid runs a finger along a row (arm x 90, the hand moves 0.06 u sideways over 1 s, twice), then rubs the stone with the sleeve (arm x 100, circles at 2 Hz, 1.5 s); a grown-up nods. Reads: a kid's hand moving over the names | R B7.a's nod. N the trace | **"Kids trace the names"** |
| B54.g L | Charms: flick them | a kid passing under the tree; **sometimes** | jumps (hop 0.06 u, arm x 170) and flicks a charm → `hit`: it spins (yaw 720° easing out over 1.5 s) and the others sway; the kid watches it spin. Reads: a jump at the bough, a spinning charm | R the charms (#635). N the spin | **"Kids flick the charms"** |
| B54.h W | Big pot: the together supper | on a "one big pot" night; **rare** | B30.a–e run at this pot instead of the camp pot; everyone sits round it | R B30 | "Meal now" on a big-pot night |
| B54.i L | Big pot: drumming | 1–2 kids when it's cold; **sometimes** | sit at it with two `Twig`s, drum (arms x 90 ↔ 60 at 4 Hz in turn) → `hit` each beat: the pot `Jolt`s; a grown-up claps along or puts a hand over it (arm x 80) to stop them. Reads: sticks going on the pot | R `Twig`, `Jolt` | **"Kids drum on the pot"** |
| B54.j W | Axe stump: split wood | the woodcutter; **often** where the stump stands | sets a short log on the stump (arm x 60), pulls the axe out (lean −10, `Back` 0.3 s), splits (`Chop`, contact → 2 halves fall either side, `Chips`), sets the axe back in (`Jolt`). Reads: wood split on a stump | R `Chop`, `Chips`, `Log` | **"Split wood at the stump"** |
| B54.k L | Axe stump: kids sit on it | a kid at play, while the axe is in it (never touched) | sits on its edge beside the axe handle, swinging (roll ±5° at 1 Hz); a friend sits on the other edge | R `Sit` | **"Kid sits on the stump"** |
| B54.l W | Staff: the headman takes it up | the headman at the start of the walk round (`WalkRound`) and the meeting; **often** | bends, takes it from the stone (arm x 60 → 100), walks with it (`Hand`, planted at each step: arm x 30 ↔ 40), leans on it at the meeting; puts it back after | N the staff as a hand prop (the prop's mesh, R) | **"Headman takes the staff"** |
| B54.m L | Staff: kids play headman | 2–3 kids while it lies on its stone; **sometimes** | one picks it up and struts (lean −10, chin up, steps with the staff planted); the others `Bow` in a wave; the headman comes, stops, hands on hips (arms z 70) and laughs; the kid puts it back fast. Reads: a kid with a stick and others bowing | R `Bow`, `Laugh` | **"Kids play headman"** |
| B54.n W | Flour: carry the sacks | a villager from the mill to the bakery and homes; **often** in the village | a `Sack` on the shoulder (`Shoulder` slot), the heavy walk (B4's), set down at the door (`Squash`, a small white `Dust`) | R `Sack`, B4 heavy walk | **"Carry flour"** |
| B54.o L | Flour: the flour fight | 3–4 kids at the split sack; **rare** (once a game year) | one scoops a handful (arm x 40 → 120) and throws (`Arc` h 0.06, a white `Dust` burst on the one it hits); everyone joins; white blotches stay on them until the evening wash. Reads: white puffs and kids chasing | R `Arc`, `Dust` (white), B2.a runners. N the flour blotches | **"Flour fight"** |
| B54.p W | Roof bird: straighten it | a roofer the morning after a storm; **rare** | leans a short ladder (N, 0.18 u) on the ridge pole, climbs 2 rungs (+0.06 u), sets the bird upright (it tips from 20° to 0°, `Back` 0.3 s) and rubs it with a cloth (arm x 150, circles 1 s). Reads: someone up a ladder at the bird | N ladder; a cloth (B28's colours) | **"Storm: straighten the roof bird"** |
| B54.q L | Roof bird: flying | 1–2 kids under it; **sometimes** | arms out (z ∓90) flapping (z ∓90 ↔ ∓60 at 3 Hz), running a circle under it, looking up at it. Reads: kids flapping round the pole | R `Run` | **"Kids fly under the bird"** |
| B54.r W | Long table: the shared meal | everyone, the harvest feast night (and the harvest ritual each year, decisions.md 2026-11-14 research 21) | tables carried out (`CarryTables`, R), bowls passed down both sides (B9.b along a line instead of a ring), everyone eats (B9.a) | R B9, `CarryTables` | "Festival" / **"Long table meal now"** |
| B54.s L | Long table: under it, and the nap | kids during the meal; an old one after | two kids crawl under the table end to end (squash 0.6, lean 30, 0.15 u/s) and pop out the far end laughing; after the meal an old one lies on a bench (`Lie`, 6 s) | R `Lie`, `Laugh`. N the crawl | **"Kids under the long table"** |
| B54.t W | Offering basket: filled at feasts | the chief or a kid the chief sends, a feast morning; **rare** | carries the best basket up (`Basket`), lifts the cloth (arm x 80), tips the food in (B5's tip), lays the cloth back, `Bow`s to the glass | R `TipBasket`, `Bow` | **"Fill the offering basket"** |
| B54.u L | Offering basket: waiting for the Keeper | 2–3 kids, the afternoon after it was filled; **sometimes** | sit in a row by it, chins in hands (arms x 120 to the face), looking up at the glass; now and then one lifts the cloth to check (it's still full), shrugs; if the Keeper taps the glass now, they all jump and point. Reads: kids sitting by a basket, staring at the glass | R `Sit`, `LookUp`, the knock (`GlassVoice`) | **"Kids wait by the offering"** |
| B54.v W | Goat pen: mend the rail | a grown-up; **sometimes** | kneels at the gnawed corner, binds a new rail on (fiddle 1.5 s, `Hammer` 3 taps → `Chips`); the corner looks whole for a season, then gnawed again [est] | R `Hammer`. N a swap of the rail mesh | **"Mend the goat pen"** |
| B54.w L | Goat pen: rails and the gap | kids; **sometimes** | two sit on the top rail swinging (roll ±5°); one crawls through the gnawed gap (squash 0.6, 0.15 u/s) and out the other side, then waves | R `Sit`. N the crawl (B54.s's) | **"Kids at the goat pen"** |
| B54.x W | Fish crate: to the rack | the rack keeper; **often** when the crate is full | lifts fish one by one into the `FishBasket` (arm x 40 → 100, each fish `Pop`s), carries it to the rack (`HangFish`, R) | R `FishBasket`, `HangFish` | **"Fish crate to the rack"** |
| B54.y L | Fish crate: wave across the pond | 1–2 kids; **sometimes** | sit on the crate facing the pond and the family's shore hut, then stand and wave big (`Wave`, both arms); if someone at the shore hut is out, they wave back (`ApartLife`'s wave, R). Reads: kids waving across the water | R `Wave`, the apart-camp waves | **"Kids wave across the pond"** |
| B54.z W | Name post: re-carve the name (2026-11-16 notes: the peg and tag became a carved name post by the door) | the named child's parent, a spring morning each year; **rare** | stands at the post's face (0.13 u out), a knife in the hand: short downward scrapes (arm x 98 → 80 at 3 Hz, 2.5 s) → a few chips every 0.33 s; the carved mark shows freshly cut (pale) for the day; a step back and a nod. Reads: someone scraping at a post, chips flying, the pale mark | R `Stick` as the knife, `Chips`. N the post (a short square post, notches, a carved ring-and-stroke mark on both faces) | **"Re-carve the name post"** |
| B54.zz L | Name post: the kids' heights (notes) | the named kid and a parent (or an older kid); **sometimes** on spring mornings [est] | the kid stands with the back to the post, straight, a little on tiptoe, facing out (2.2 s); the grown-up beside lays a hand on the kid's head (arm x 150) and scratches a line on the post there (three short strokes → a pale scratch stays; at most 3, each a little higher); the kid steps out, turns, looks at it, cheers; the grown-up laughs. Reads: a kid against a post, a hand on the head, a new line | R `Look`, `Cheer`, `Laugh`. N the height scratches | **"Kids measure their height"** |

---

### #694: dogs and wolves in the people's day

The wolves' and dogs' own sides are B20–B26 (specced, #437–#447). Dogs exist in the sim (`Sim/SimCore.Dogs.cs`, cap 1–3) but
are not drawn yet (#444, #445 open); the P0 quadruped (`View/QuadDoll.cs`, `QuadKind.Dog`, `Pup`) is built. These are the people's
parts. The rules stay: **no wolf is ever killed or touched; at least 0.3 u between a wolf and a person; wolves never come in among
the tents** (decisions.md 2026-11-07).

##### B55.a Driving the wolves off: shouts and torches
| | |
|---|---|
| Who · where · when | the 2–3 grown-ups nearest the fire, when a wolf comes within 1.2 u of the camp's edge at dusk or night (B21.b's eyes; B22.a's thief and the scraps path were cut 2026-12-03). Every time it happens; at most once a night |
| Beats | one stands and points (arm x 90) with two head jabs (a shout); another takes a burning stick from the fire (a torch: B29.b's ember tip, bigger, with a small flame; `Sparks` float off it every 0.3 s); together they walk 0.3 u toward the wolf, **never closer than 0.6 u**, waving both arms and the torch (arm x 150 ↔ 170 at 3 Hz), shouting (head jabs); the wolf `Alert`s, backs off 0.2 u, turns and trots into the dark. End beat: they stand 2 s looking after it; the torch goes back in the fire (`Log` arc) |
| Props | torch: a `Stick` with a flame tip 0.03 u (N) |
| On a phone | at night, the torch's sparks and the waving arms against the dark; the wolf's eye dots leaving |
| Sound · cheat | none (the howl is #447's) · **"Wolves come near: drive them off"** |
| Reuse | R B22.a's wave, P0 `Alert` / `Trot`. N the torch and the walk-out. Planner test: every wolf point stays outside the tent ring and ≥ 0.6 u from the people driving it off |

##### B55.b Holding the kids close
| | |
|---|---|
| Who · where · when | every kid outdoors within 1 u of a grown-up, when wolves are seen: the howl (B21.a), eyes at the firelight's edge, or a wolf in view within 2 u of a kid by day. **Often** while wolves are near |
| Beats | the grown-up walks to the kid and puts an arm round them (arm z ∓70 across the back); the kid presses in (0.04 u apart); both face the wolves; a toddler is picked up (C3.b's carry, arms x 60). Held until the wolves are gone, plus 2 s; then the arm drops and the kid runs off |
| On a phone | grown-ups and kids drawn together into pairs, all facing one way |
| Sound · cheat | none · **"Wolves in view: hold the kids close"** |
| Reuse | R B12.f's hand on the shoulder, C3.b's carry, `Turn`. N the gather-in |

##### B56. Dogs with the people (once dogs are drawn, #444/#445)
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B56.a On the hunt | the hunter and the dog, every hunt with a grown dog (B25.a) | before: the hunter whistles (hand to the mouth, x 130, two head jabs) and the dog runs to heel; after a catch the hunter crouches and pats it (arm x 60, two pats); the dog's tail wags at 4 Hz. Reads: the pat on the dog | R B25.a, P0 tail | (B25's) **"Dog: hunt now"** |
| B56.b On guard | a grown-up at the fire when the dog barks at night (B25.b) | stands, looks into the dark (2 s), then scratches the dog's head (arm x 50, 1 s) and sits again | R B25.b | "Wolves come near (guard)" (B25's) |
| B56.c Fetch | a kid and a grown dog (from stage 2; the pup never fetches, B24.b), by day; **sometimes** | the kid throws a `Twig` (B2.b's throw, `Arc` h 0.12, T 0.5 s); the dog runs, head down 0.2 s, the stick in its mouth, runs back and drops it at the kid's feet, then `PlayBow`; the kid cheers; 3 throws. Reads: the stick flying and the dog running after it | R `Arc`, B2.b's throw, P0 `PlayBow`. N stick-in-mouth | **"Dog: fetch"** |
| B56.d A kid rides a big one | a small kid on a big grown dog (generation 2 or more) [est], by day; **rare** | the kid sits on its back (+0.1 u, hands forward x 60), the dog walks 0.4 u slowly, the kid bobs; an older kid walks beside, a hand out to them (arm x 70); the dog lies down (`LieDown`) and the kid slides off laughing. Reads: a kid on a dog's back [est: a 0.145 u kid on a 0.10 u dog looks silly and sweet; the user judges on the clip] | R P0 `Walk`, `LieDown`. N the ride | **"Dog: a kid rides"** |
| B56.e Sleeping by the fire | the grown dog every night | `SleepCurl` at the fire ring's edge, 0.25 u from the fire (never in it); people step round it (`CrowdAvoid`, R+); now and then (**rare**) a kid lies down with the head on it before bedtime (`Lie`, 4 s) | R P0 `SleepCurl`, R+ `CrowdAvoid` | **"Dog by the fire"** |

---

### #695: the village and the town

The village and town come after the camp (people-and-things.md, order confirmed 2026-11-14). Same rules (D), same short tables.
Building site: work only (the user dropped both life uses), so nothing new there.

**Built, part 1 (2026-11-16, `View/Beats/VillageScenes.cs` + `View/CampLife.Village.cs`; clips `Tools/animlab/clips/695-*.json` wait for sign-off):**
B57.a–j, B58.c, B58.f, B58.g, B58.j, B58.k. **Blocked** (no such thing can stand in a living-land box: the smithy, the kiln, the potter,
the pasture, the beekeeper's meadow and the dug channels that bridges cross all come from the Keeper's shaping gifts, which the living land
does not have): B58.a, B58.b, B58.d at a pasture (built at the goat pen, 2026-11-16), B58.e, B58.h, B58.i. Calls marked [est] in the code:
the harvest dance on calendar month 10 with its own cheat ("Harvest dance": "Start a ritual now" is the Keeper Doll's relic ritual); the
scarecrow stands the growing season; a home shows one thing per 10 years of age; no pebble in the town's fountain; the lumber mill stands
in for the timber yard.

#### B57. Fields, homes, well, windmill, timber
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B57.a Kids run between the rows | 2–3 kids, summer, crops up; **sometimes** | tag (B2.a) along the furrows only (the paths between rows), ducking (squash 0.8) where the crop is tall; the farmer straightens up and waves them out (arm z ∓60, two flaps). Reads: heads bobbing along the rows | R B2.a, B17.b's shoo | **"Kids run in the fields"** |
| B57.b A scarecrow made together | 2 grown-ups and the kids, spring after sowing; **rare** (once a year per field) | one plants a cross of two poles (push in, `Dust`, `Jolt`); a kid hands up a bundle of straw (B7.b); the other ties it on (fiddle 1.5 s) and puts an old hat on top (arm x 170) → `Pop`; everyone steps back and laughs; a bird lands on it (B17.b's songbird) and they laugh harder. It stays all season | N scarecrow (a cross, a straw body, a hat; 0.2 u) | **"Make a scarecrow"** |
| B57.c The harvest dance | everyone at the last harvest day (the harvest ritual, decisions.md 2026-11-14) | B2.e's ring on the cut field round the last sheaf (`Sheaf`), 12–16 s; the end jump all together | R B2.e, `Sheaf`, C3.d's end | "Start a ritual now" |
| B57.d Homes mended and dressed | the household, over the years (with #686: two looks per era) | once a season someone mends: a short ladder against the wall (B54.p), hammer taps (`Hammer`, `Chips`); and adds one thing that stays: a flower box, a painted door, a string of drying herbs (each `Pop`s on, at most 3 per home) | R `Hammer`, B54.p's ladder; N the 3 extras | **"Mend and dress a home"** |
| B57.e Gossip at the well | 2–3 grown-ups who came for water; **often** in the morning | they set their buckets down (`Squash`) and talk (B7.a, the laugh at the end) 6–10 s before carrying them home; one leans on the well's rim (roll 10°) | R B4, B7.a | **"Gossip at the well"** |
| B57.f A pebble down the well | a kid; **sometimes**. (The user dropped pebbles into the pond, but kept this one in #695) | climbs the rim on tiptoe (+0.03 u), drops a pebble (arm x 90, the hand opens), then leans over with a hand at the ear (arm x 120 to the head), waits 1.5 s → `hit`: a tiny ring shows deep down [est] and the kid jumps back delighted. Reads: a kid leaning over the well, hand at the ear | R the pebble (B35.b). N the listen pose | **"Kid drops a pebble down the well"** |
| B57.g Watching the sails | 1–2 kids by the windmill; **sometimes** | sit and watch, the head turning round with the sails (yaw follows the sail tip, a full turn of the head would break: ±30° nods in step) | R `Sit` | **"Kids watch the sails"** |
| B57.h Racing the sails' shadow | 2 kids, sunny days; **sometimes** | run with the sail's shadow as it sweeps the ground, trying to stay inside it; jump when it passes. Reads: kids running in a circle round the mill's foot | R `Run`, the sails' angle (R) | **"Kids race the sails' shadow"** |
| B57.i Sit on the log pile | grown-ups at the timber yard on a break; **often** | sit on the stacked logs (+0.06 u), chat (B7.a), a drink from a cup (B9.a's hand to the mouth) | R `Sit`, B7.a | **"Break on the log pile"** |
| B57.j Balance on a log | a kid; **sometimes** | walks along a lying log (+0.03 u), arms out (z ∓90), wobbling (roll ±8° at 2 Hz), jumps off the end (`Bounce`, `Dust`), arms up | R `Bounce`. N the balance walk | **"Kid balances on a log"** |

#### B58. Workshops, bakery, pasture, streets, bridges, fences
| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B58.a Kids watch the sparks | 1–2 kids at the smithy or kiln door; **sometimes** | stand at 0.3 u, flinch at each strike's `Sparks` (back 0.02 u), then edge closer again; the smith waves them back (arm z ∓60) | R `Hammer`'s sparks, `Flinch` | **"Kids watch the smith"** |
| B58.b Showing off a new pot | the potter, after a firing; **sometimes** | carries the new pot out held high (`HoldUp`, x 140), turns it in the hands (yaw 180° over 1 s); passers stop and nod (B30.d's nod); one taps it (arm x 80 → `hit`, a tiny `Jolt`) | R `HoldUp`. N a held pot prop (R `Pot`) | **"Show off a new pot"** |
| B58.c Waiting for a crust | 2–3 kids at the bakery door, morning; **often** | stand in a row, rocking on the toes (bob 0.015 u at 2 Hz); the baker comes out and hands one a crust (B7.b), the others crowd; they share it (B7.b again) and eat (B9.a) | R B7.b, B9.a | **"Kids wait for a crust"** |
| B58.d Petting the goats | kids at the pasture fence; **sometimes** | reach over the rail (arm x 100, lean 20), pat a goat's head (two pats); the goat butts gently (it steps in 0.03 u) and the kid stumbles back laughing | R the herd (Pasture), N the pat answer | **"Kids pet the goats"** |
| B58.e Running from a bee | a kid near the hives, summer; **sometimes** | a bee (a yellow speck 0.012 u with a wobble path) circles the kid's head; the kid flaps both arms (z ∓90 at 6 Hz) and runs 0.6 u in a zigzag; the beekeeper laughs. Reads: a kid running and flapping by the hives | N a bee speck; R `Run`, `Laugh` | **"Bee chases a kid"** |
| B58.f Hopscotch | 2–3 kids in a street; **sometimes** | a grid scratched on the street (a 6-square mark, N, stays a view day); a kid hops along it (0.03 u at 2.5 Hz), turns at the end, hops back; the others wait and clap | N the grid mark | **"Kids play hopscotch"** |
| B58.g Stopping to talk | two people who meet in a street; **often** (as B50.b) | stop, chat (B7.a), go on | R B7.a | "Force chat" |
| B58.h Leaning on the bridge rail | 1–2 grown-ups at dusk; **sometimes** | lean on the rail (lean 20, arms x 70 on it), looking at the water 6–10 s | R `Bridges` | **"Lean on the bridge"** |
| B58.i Racing sticks under the bridge | 2 kids; **sometimes** | each drops a `Twig` off the upstream rail (`Ring`), both run to the other side and lean over; the sticks drift out (0.05 u/s); the first one out wins: a jump, arms up. Reads: two kids running across the bridge and pointing down | R `Twig`, `Ring`, `Cheer` | **"Race sticks under the bridge"** |
| B58.j Fixing a fence | a grown-up; **sometimes** | kneels at a leaning post, pushes it straight (lean 20, `Back` 0.4 s), taps it in (`Hammer`, 3 taps, `Chips`) | R `Hammer` | **"Fix a fence"** |
| B58.k Leaning on and climbing the fences | grown-ups lean (arms x 70 on the top rail) to watch the animals; kids climb and sit on the top rail; **often** | as B54.w | R B54.w | **"Kids on the fence"** |

#### B59. Jetty, orchard, quarry, dyer, watermill, outbuildings (one job and one life use each)

**Built, part 2 (2026-11-17, `vs/695-village-b`):** B59.k and B59.l at a family's barn (a hay heap drawn beside it [est]); clips `Tools/animlab/clips/695-b59*.json` wait for sign-off. **Blocked:** B59.a–j (the jetty, orchard, quarry, dyer and watermill only answer the Keeper's shaping gifts, which the living land does not have).

| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B59.a Jetty W: tie up the boat | the boat's rower after a trip | kneels at the post, loops the rope (fiddle 1.5 s), pulls it tight (lean −10, `Back`); the boat bumps the jetty (`Jolt`, `Ring`) | R the boat (#404) | **"Tie up the boat"** |
| B59.b Jetty L: sit at the end | 1–2 people, summer evenings; **sometimes** | sit at the end facing the water (as B45.c, the rings at the feet); a kid jumps off into the water (B3.a's big jump) | R B45.c, B3.a | **"Sit at the end of the jetty"** |
| B59.c Orchard W: pick apples | pickers, late summer and autumn; **often** in season | reach up (arm x 160, on tiptoe), twist (roll the hand, 0.3 s) → `hit`: the apple `Pop`s into the hand, into the `Basket` (`Arc` h 0.05); the tree sways 4° | N an apple dot (red, 0.02 u); R B5.a's pick | **"Pick apples"** |
| B59.d Orchard L: an apple on the head | a kid under an apple tree; **rare** | an apple drops (`Arc` from the crown) onto a napping kid's head → `hit`: the kid jumps up (hop 0.05 u), looks up, then eats it | R `Arc`, B9.a | **"Apple drops on a kid"** |
| B59.e Quarry W: cut stone | the stonecutter (`CutStone` exists) | as built, plus the block is levered out and rolled on logs by two (B27's pair carry) | R `CutStone` | (exists) |
| B59.f Quarry L: slide down the gravel | kids; **sometimes** | sit at the top of the spoil heap and slide down (offset down the slope over 1 s, `Dust` trail), laugh, climb back up | R `Dust`, `Laugh`. N the slide | **"Kids slide down the gravel"** |
| B59.g Dyer W: dye cloth | the dyer | dips a cloth in a vat (arms x 60 → 20, lean 30, `Droplets` in the vat's colour), lifts it dripping, hangs it on a line (B28's line, the cloths in strong dye colours) | R B28 (the washing line), N vats' colours | **"Dye cloth"** |
| B59.h Dyer L: coloured hands | a kid who helped; **sometimes** | the kid's hands come up blue (two dots on the arm ends); they press them on a spare cloth: two blue prints `Pop` on it; they show it off (`HoldUp`) | N hand-print marks | **"Kid's blue hands"** |
| B59.i Watermill W: the sacks | the miller | carries grain in (`Sack`, heavy walk) and flour out (B54.n) | R B54.n | **"Watermill: carry sacks"** |
| B59.j Watermill L: watching the wheel | 1–2 kids on the bank; **sometimes** | sit facing the wheel; one drops a leaf (B45.b's boat) above it and they watch it go round and out | R B45.b | **"Kids watch the wheel"** |
| B59.k Outbuildings W: hay and the animals | the household at the barn or byre, mornings | pitches hay from a heap into the byre (arm x 40 → 140 with a `Bundle`, `Grass` bits fly), sets a bucket down for the animals (`Squash`) | R `Bundle`, `Grass` puff | **"Barn chores"** |
| B59.l Outbuildings L: jumping in the hay | 2 kids; **sometimes** | climb onto the hay heap and drop back into it (squash 0.6 on landing, `Grass` bits fly, the heap dents 0.02 u and springs back) | N the heap's dent | **"Kids jump in the hay"** |

---

### #708: the fish, seen from above and through the glass (B70)

**Decided** (decisions.md 2026-11-15, the walkthrough's ★): fish first, inside today's water wall, seen from the side where the
pond meets a pane, and as shadows from above; no new transparent layer (the playtest phones already run at 25–30 fps,
`docs/design/pt1b-proposals.md` #708); the deeper basin waits. Today no fish is drawn after the arrival: B16.a was specced but not
built (`SimCore.EcoFishShown` has no view; only the arrival's bag uses `LifeLooks.FishShape`).

**What is there to draw on:** where pond cells meet a pane, `BoxView.Eco.WaterWall` (`View/BoxView.Eco.cs:291`) draws a flat face
on the glass from the water line down to the soil cut: lighter at the top, `waterDeep` lower down. Its height is the water's depth
at that edge (pond water sits 0.08 u under the land). The pond reaches the glass in the approved opening (memory: "pond to
glass"); the front pane faces the default camera, the side panes show at an angle.

##### B70.a The count (no new animals)
The fish drawn are the sim's: `EcoFishShown()`, capped by `AnimalBudget.Fish` (4 on the 6 × 6 land since #710 2026-11-24, via `SimCore.FishShownCap`).
**Each fish is drawn once**: as a shadow from above, or, when its swim takes it within 0.15 u of a wall, as a side fish on the
wall. **At most 2 on the walls at once** [est], so the glass shows a glimpse, not a tank show. No fish before fish are placed (B16.e).

##### B70.b Shadows from above (B16.a, built now)
| | |
|---|---|
| Look | `LifeLooks.FishShape` (R): a flat body 0.045 × 0.014 u with a forked tail, lying on the water at +0.001 u, in the water's colour darkened to 55 % (`waterDeep` × 0.55), **opaque** (the arrival's 0.55-alpha `Shadow` material is not reused) |
| Motion | a loose school drifting at 0.03–0.05 u/s on a wander inside the pond's cells (0.06 u from the bank); the school turns together now and then (all within 0.3 s); each fish's tail wags ±12° at 2.5 Hz (the tail triangle turns about its root) |
| Answer | a `Ring` or `Droplets` within 0.3 u, or a person in the water: dart 0.2 u away in 0.25 s, regroup after 2 s (B16.a, B16.d, B39.c). B16.e: before a bite, one fish darts to the hook in 0.4 s |
| Winter, ice | half the speed; under ice they still show, dimmer (`waterDeep` × 0.7) [est] |
| On a phone | 0.045 u ≈ 11 px: a dark sliver moving on the water. Five of them in a loose group read as "fish" |

##### B70.c A fish seen through the glass
| | |
|---|---|
| Look | a side-view fish (N, `LifeLooks.FishSide`): a lens-shaped body 0.05 × 0.018 u, a forked tail 0.014 u, a dorsal fin tick, a paler belly line (`water` × 1.1) and a light eye dot; the body in `waterDeep` × 0.55. Total ≈ 0.065 u (16 px on the front pane at the default camera). Drawn flat on the wall face, 0.001 u outside it (toward the glass), opaque, kept inside the wall's outline: at least 0.015 u under the water line and 0.01 u above the soil cut |
| Where | only where a wall is at least 0.06 u tall (shallower edges: no side fish there) [est] |
| Hand-off | a shadow that reaches a wall cell shrinks away on the surface (scale 1 → 0, 0.3 s) while the side fish grows in on the wall below it (0 → 1, 0.3 s), at the same x; going back up is the reverse. The eye reads "it went down there" [est] |
| Motion | along the wall at 0.05–0.08 u/s, tail ±15° at 3 Hz, a bob ±0.005 u at 0.5 Hz, at 30–80 % of the wall's depth; every 6–12 s it hangs still for 1 s (a fin flutter: the dorsal tick ±10° at 6 Hz), then darts 0.1 u in 0.25 s. At the wall's end it turns: scale x 1 → 0 → −1 over 0.4 s (a flat flip, cartoon) |
| Answer | a `Ring` above it within 0.3 u (a splash, a fisher's yank, a skipped stone): it darts along the wall and down to 80 % depth |
| Winter, ice | slower (× 0.5) and low (70–90 % depth); under ice the wall's top shows the ice edge (#618) and the fish stay below it |
| On a phone | the front pane's water band sits low in the default frame; a 16 px dark fish sliding along it, then turning, reads as "a fish behind the glass". At the fish's arrival zoom (`LifeArrivalView.WaterZoom`) it is about twice that |
| Sound · cheat | none · **"Fish: show them at the glass"** (camera to the pond's pane, 2 fish sent to the wall), **"Fish: startle"** |
| Reuse · new | R `WaterWall` (where the walls are, their heights), R `FishShape`, R `Ring` hooks. N `FishSide` mesh, a pooled `FishView` (5 transforms, one mesh, one opaque material in the SRP Batcher, no `MaterialPropertyBlock`) |
| Tests | drawn fish ≤ `AnimalBudget.Fish`; ≤ 2 side fish; no side fish outside a wall's outline or on a wall under 0.06 u; none with a fish stock of 0; each fish drawn once (never shadow and side at the same time except during the 0.3 s hand-off) |

**People:** kids peer in and try by hand (B39.c); the fishers' bite waits for a shadow at the hook (B16.e). The people never see
the side view (they are inside); it is the Keeper's.

---

### #709: the nest in the thicket (B71)

**Decided** (decisions.md 2026-11-15, the walkthrough's ★, and the correction comment on #709): nest and eggs, no hunting; one nest
in the placed thicket, one parent in spring, kids look, a gatherer takes an egg now and then, never the last. Today the bird comes
down once at the first bush (`View/BushView.cs`'s sign: a grey box bird, scale 1.8, fly in, sit, fly off) and is never seen again.

**Which thicket [est]:** thickets are becoming a list (#728, landscaping §8.2). The nest goes in **the first thicket**, the disc
founded from the first bush: the bird first came down there, so the story follows through. If that disc is gone or under 6 bushes,
next spring the nest moves to the oldest disc with 6 bushes or more. Inside the disc: the bush on the camera's side nearest the
camp, at least 0.3 u from any path, never one being picked at that moment.

**The count:** the bird is not an `AnimalBudget` kind, and neither is the sign bird today. pt1b-proposals (#709, the ★ the user
chose) said the nest "costs no animal slots". **Ask:** keep the bird outside the budget, or take one slot from the frogs.

**Sim built (lane A, `vs/709-nest-sim`):** `EcoState.nest`, `EcoModel.Nest.cs`, `SimCore.Nest.cs`, `LifePlanner.Nest.cs`. Q4, Q5 and Q6 take their defaults, each one value: `AnimalBudget.NestBirdSlots` (0 = outside the budget), `EcoTuning.nestChicks` (2; 0 = the eggs just go), `EcoTuning.nestWhichThicket` (0 = oldest thicket with 6+ bushes; 1 = the biggest). The nest stays through the winter as an empty nest (`nestWinterGone` false). Eggs are laid in one go the second month of spring (2 to 3); the view shows them one a day if it wants (B71.a).

##### B71.a The nest and the eggs (the asset)
| | |
|---|---|
| Nest | built in code: a shallow bowl of 10 twigs (thin boxes in bark and straw colours) in a ring, outer r 0.03 u, 0.012 u high, × 1.5 like the props (r 0.045 u ≈ 11 px); sits in the bush's crown, front side, 0.06 u up; open on top, so the default camera's 34° pitch sees in |
| Eggs | 0–4 small icos 0.012 u (× 1.5 = 0.018 u ≈ 5 px), pale blue-green with a darker speck; they sit in the nest's hollow |
| Through the year | **spring**: built (B71.b), eggs come one a view day from day 3 to 4 eggs (fewer if taken); **late spring** [est, an option]: two chicks hatch (fluff dots 0.015 u, beaks up, a peep bob at 3 Hz), stay 3 view days and fly off with the parent; **summer, autumn**: the empty nest stays; **winter**: it's gone (blown down) and a new one is built next spring |
| On a phone | an 11 px brown ring on the bush with pale dots in it; the bird on it is the real read |

##### B71.b The bird's spring visit
| | |
|---|---|
| When | the first spring dawn each year, while the thicket stands. Then the bird stays through spring |
| Beats | flies in as the sign bird does (`BushView`'s fly-in, R) with a twig in its beak (a 0.02 u line), lands on the bush, drops the twig in (`Pop`); three trips that first morning (the nest grows 0.6 → 0.8 → 1). From the eggs on it **sits**: body 0.01 u lower, fluffed (scale 1.1), head turning (yaw ±40° every 2 s). Every 20–40 s it gets up, flies a small circle (r 0.3 u, as B17.b's songbird) and comes back 6–10 s later. End of spring: it leaves for good (the fly-off, R) |
| On a phone | the same grey bird as at the first bush, now sitting on a nest: "it stayed" |
| Sound · cheat | a few chirps from `BirdSong` (R) when it lands [est] · **"Nest: spring now (bird and eggs)"**, **"Nest: next stage"** |
| Reuse | R the sign bird's meshes and flight (`BushView`), R B17.b's circle. N the nest, eggs, sitting pose, the yearly stages (sim: a nest record in `EcoState`, saved; lane: sim) |

##### B71.c Kids look in
| | |
|---|---|
| Who · where · when | 1–3 kids, spring days while there are eggs. **Sometimes** (1 day in 2); never while a gatherer is there |
| Beats | they creep up quietly (B6's creep, 3 steps), stand on tiptoe (+0.03 u) and peer in (lean 25, head −30), still 2 s; one counts the eggs (pokes the air three times, arm x 70, not touching); if the bird is on the nest it `Alert`s (head up, wings half out): the kids step back two steps, hands behind their backs (arms x −20), and watch from 0.3 u. A grown-up beckons them away (arm x 60 → 100, twice). End beat: they tiptoe off, then run |
| On a phone | small dolls on tiptoe at a bush, very still |
| Sound · cheat | none · **"Kids look at the nest"** |
| Reuse | R B6 creep, B30.c's tiptoe peek, B41.a's count poke. Rule: the kids never touch the nest or the eggs |

##### B71.d A gatherer takes an egg
| | |
|---|---|
| Who · where · when | a gatherer picking at that thicket in spring (B5.a), when the nest has **2 eggs or more** and the bird is off it. At most 2 eggs a spring [est]; **never the last**; never while kids are looking |
| Beats | the gatherer notices (head turn, 0.3 s), sets the basket down (`Squash`), reaches in carefully (arm x 100, slow 0.6 s, lean 25) → `hit`: one egg `Pop`s from the nest into the hand; holds it up to the light (x 140, 0.8 s); lays it gently on top of the berries (arm x 60). The bird comes back and scolds: lands on the bush, hops toward the gatherer with wings out flapping (6 Hz, 1 s), never touching (≥ 0.05 u); the gatherer backs away with the basket and a small apologetic `Bow`. End beat: at the stash the egg rolls out with the berries (B5's tip, R); food + 1 |
| On a phone | the reach into the bush and the little bird flapping at the gatherer (a tiny echo of the duck's charge, B15.a) |
| Sound · cheat | two sharp chirps on the scold (`BirdSong`, R) [est] · **"Take a nest egg"** |
| Reuse | R B5.a, B5's tip, B15.a's charge (smaller), `Egg` (B15.a's prop), R+ the duck egg's sim path (`SimCore.TakeEgg`, `LifePlanner.Eggs.cs`) as `TakeNestEgg`. No hunting of the bird: it is never a hunt target |

---

### Rituals and the teller (S-ritual, B72–)

**Status: built on `vs/ritual-b72` (S-ritual Editor pass, 2026-11-17), waiting for the clips' sign-off.** Plans: `Life/MomentStagePlan.Rituals.cs`
(`RitualPlanTests`); poses: `View/Beats/RitualBeats.cs`; targets and what they leave: `View/CampLife.Rituals.cs`; B75.b and B77:
`View/Beats/RitualScenes.cs`; B76: `View/CampLife.Teller.cs`, `View/Beats/TellerBeats.cs`. Calls made in the build are marked [est] in place.
The user asked for these on 2026-11-15 (approvals row 217: "Rituals and the teller's manner need
staging specs"). Each waits for its OK on the approvals page (rows 218–229), then its AnimLab clip is signed off before it
merges. **Every number in this section is [est]** until AnimBench and AnimLab.

**What is built today:**
- **The rituals' sim** (`Sim/SimCore.Rituals.cs`, #721). `RitualKind` has four: the berrying walk (autumn, calendar month 8),
  the harvest feast (9), the offering (9) and stacking the woodpile (10). A box keeps at most one of berrying and woodpile
  (`camp_winter`) and one of feast and offering (`village_harvest`). The lead is `RitualLead`: the town's priest for the
  offering, else the era's leader, else the eldest adult. `RitualKid` names one kid a year. The lines grow by era: in a
  village that keeps the feast, the berrying walk ends at the long table; in the town the tavern sets the feast table and
  the priest carries the offering. The offering goes to `OfferingPlace`: the Keeper's tree, else "the tallest tree" (W721.c).
  In spring the line `ritual_offering_empty` says the basket was found empty.
- **The rituals' view.** Each plays as a held moment (`MomentKind.Ritual`, `Life/LifePlanner.HeldMoments.cs`, 50 s budget).
  Today `MomentStagePlan.Build` stages all four as the festival (`plan.Festival(cast)`, `Life/MomentStagePlan.cs:207`), led by
  the ritual's lead. The caption is `RitualKind.Caption` (`View/Moments/StagedMoments.cs`). The people's lines are
  `PeopleVoice.MomentLines` (`View/ShowMe/Core/PeopleVoice.Moments.cs`); two lines there wait for these beats: "Not that
  bush, that bush." and "Don't look back, it's rude."
- **The teller** (#717, W717). `Life/LifePlanner.Day.cs` makes the Keeper's pick tonight's teller (`SimCore.StoryTellerOn`),
  and the fire keeper is never the teller. The telling runs from `TellFrom` 18.3 to `TellSlowUntil` 19.7 (slow) or
  `TellShortUntil` 18.85 plus `LaughHours` 0.15 (short). The teller plays `StoryTell` (`DollStyle.Speech`); everyone else
  plays `ListenStory` with the kids at the front (`ListenToTheTeller`), then `LaughPoint` after a short one. The four lines
  are `PeopleVoice.TellerLines`. The comment at `TellFrom` says the manners' gestures wait for this spec.
- **Cheats that exist:** SimDebugPanel "Rituals (#721)": "Play berrying / woodpile / feast / offering now"
  (`StagedMoments.DebugPlayRitualNow`). SliceDebugPanel: "Story tonight: slow" and "Story tonight: short".

**How each ritual is built (B72–B75).** Each ritual gets its own plan in `MomentStagePlan` (`Berrying`, `Woodpile`, `Feast`,
`Offering`) in place of `Festival` (R+ `Build`'s switch). The plan keeps the pure plan's rules (R): everyone starts from
where they stand; the gathering takes at most `MaxGather` 16 s; `GoAt` spreads the set-off; no sim dice (`Hash01`); every
member is released by `Duration`; the planner, the view and AnimBench run the same plan. **N:** `MomentGeometry` gets each
ritual's targets (the bushes, the woodpile and the chopping spot, the long table's pose, the tree's visit spot), filled by
`StageHeldMoment`. New `StageBeat`s are named per spec; each gets its pose in `View/Beats/MomentBeats.cs` and its symbol in
`RitualBubbles.ForHeldMoment` (R+). `HeldMomentSeconds(MomentKind.Ritual)` becomes one value per ritual (R+): berrying 55 s,
woodpile 45 s, feast 50 s, offering 45 s.

**Shared rules.** D holds (kids safe, cheats, AnimLab, reuse marks). On top of D: `RitualLead` leads every beat that has a
leader; the year's `RitualKid` gets the kid's beat when there is one; B11's director never starts anything in a ritual's cast.
Where a ritual has no target (no bushes in reach, no woodpile, no tree), today's festival stand-in plays.

#### B72. The berrying walk (every autumn; was `camp_winter` "the baskets", on its own since 2026-12-10)

*Everyone walks out to the bushes together, picks and eats, walks home in a line with full baskets and holds up purple fingers.*

| | |
|---|---|
| Who · where · when | the lead, then every free grown-up and kid up to `MaxFestival` 16; the year's berrying moment (month 8). The target: berry bushes with berries (the thicket's bushes or `BushCell`s), up to 6, nearest the camp first. A bush more than 2.5 u from the fire is skipped [est] |

| Beat | What | Time |
|---|---|---|
| 1 Baskets | in the gathering everyone brings their own `Basket` (#967, 2026-12-11: the basket stack the lead handed out from is gone). The lead holds one up (x 140, 0.6 s): a Sun over the lead | 6–10 s |
| 2 Walk out | a loose line behind the lead, 0.14 u apart, ±0.04 u sideways by hash; empty baskets swing (arm z ±10 in step with the stride); 1–2 kids run 0.3 u ahead and back once | by distance, ≤ 8 s |
| 3 Pick | at the bushes they spread out, 2–3 to a bush, starting 0.8 s apart by slot; B5.a's pick every 2.5 s (reach, bush `Sway` 11°, a berry arcs into the basket), 4 picks each. Kids eat every other berry (B5.c's `TasteBerry`), so their baskets fill slower. Once, the lead points a picker on to the next bush (`Point`, arm x 90, 0.5 s): "Not that bush, that bush." | 12 s |
| 4 Purple fingers | from each picker's second pick their hand dots turn purple (a 0.012 u dot at each arm's end); a kid who ate 3 berries gets B17.a's purple mouth | (with 3) |
| 5 Walk home | the line forms again with the lead at the back; full baskets held in front in both hands (arms x 70), B4's heavy walk at × 0.85; Notes over 2–3 walkers | by distance, ≤ 8 s |
| 6 Tip | at the stash they tip one after another down the line, 0.4 s apart (`TipBasket` as built: 3–5 berries arc onto the pile, pile `Squash`). **Village that keeps the feast:** they set the full baskets on the long table instead (`Squash`, berry dots on top), and each eats one (B9.a's hand to the mouth, once) | 6 s |
| 7 End beat | everyone holds both hands up to the glass, palms out (arms x 160, z ∓30) for 1 s; two kids put their hands side by side (0.04 u apart), look, and laugh (`Laugh` 0.6 s) | 2 s |

| | |
|---|---|
| A child's first walk | a kid in their first autumn walking with the rest (age 3–4) holds a parent's hand all the way (B7.c) and carries a small basket (`Basket` × 0.7). At the bush it eats every berry it picks; at the stash the parent drops two berries from their basket into the kid's, and the kid tips those (research 21 §7.1's later hook) |
| Props | `Basket` (R), the small basket (R+ × 0.7), purple hand dots (N; the same dot as B59.h's blue hands, with a colour), B17.a's purple mouth (R). The purple fades at supper (B43.c's wipe, R) |
| How it reads on a phone | a line of 6–12 dolls going out to the bushes; several bushes shaking at once reads as "everyone picking"; the hands-up is a row of raised arms (an arm ≈ 19 px). The purple dots are about 3 px: the pose carries the end beat, the colour is a bonus |
| Kids safe | the walk crosses no water and passes no fire; kids stay within 0.6 u of a grown-up |
| Sound · cheat | none · R "Play berrying now"; N **"Berrying: end at the long table"** (keeps the feast too and sets the village), **"Berrying: a kid's first walk"** |
| Reuse | R the plan's gather and `Travel`, B5.a `PickBerry`, B5.c `TasteBerry`, `TipBasket` (`View/Beats/BerryBeats.cs`), B7.b (`View/Beats/PairStage.cs` `HandOver`), B7.c, B4's heavy walk, B17.a, B43.c, `Point`, `Laugh`, `RitualBubbles` (Sun, Notes). N `MomentStagePlan.Berrying`, beats `HandOut`, `WalkLine`, `ShowHands`; the purple dots |
| AnimLab | `Tools/AnimBench/clips/721-berrying.json` (8 grown-ups, 4 kids, 3 bushes, the stash) |

#### B73. The log line (every autumn, before the snow; was `camp_winter` "the woodpile", on its own since 2026-12-10)

*A line passes logs hand to hand onto the woodpile while someone mends its roof; the lead sets the last log on top.*

| | |
|---|---|
| Who · where · when | the lead, up to 8 free grown-ups and up to 4 kids; the year's woodpile moment (month 10). From the woodcutter's chopping spot (where `Chop` and `StackWood` work) to the woodpile under its roof (`ConsequenceKind.WoodpileRoof`). Month 10 comes before the first snow, so it never plays in snow |

| Beat | What | Time |
|---|---|---|
| 1 The heap | in the gathering each grown-up brings one `Log` from the chopping spot (C3.d's bring, R: `Travel` carrying `Prop.Log`) and drops it on a heap 0.5 u from the woodpile (lean 30, `Squash`, `Dust`): 6–8 logs | 8–14 s |
| 2 The line | the grown-ups stand in a line from the heap to the pile, 0.15 u apart, facing across it, every other one 0.03 u to the side (a zigzag reads better than a straight row); the lead stands last, at the pile | 1 s |
| 3 Pass it along | the first lifts a log (lean 30 → 0, `Back` 0.3 s). Each passer turns to the giver (yaw −70°, arms x 80, 0.25 s), takes it (`Pop`), swings to the next (yaw +70°, 0.3 s `Snap`) → `hit`: the log moves on (`Pop`). 0.65 s a hop; a new log starts every 1.2 s, so 2–3 logs are in the line at once and the arms go in a wave. "Pass it along!" | 8 logs ≈ 14 s |
| 4 Onto the pile | the lead takes each log and slides it onto the pile under the roof (B54.c: arm x 60, push 0.04 u, `Jolt`); the pile `Pop`s 1.03 with each | (with 3) |
| 5 The roof | at the same time one grown-up outside the line leans the short ladder (B54.p's) on the roof, climbs 2 rungs (+0.06 u), lays a thatch bundle on it (`Bundle`, arm x 150 → `Pop`) and taps it down (`Hammer`, 3 taps → `Chips` in straw colour); the roof's sag goes (tilt 4° → 0°, `Back` 0.3 s) | 6 s |
| 6 The kids' line | the kids pass `Twig`s in a short line of their own beside the big one (0.1 u apart) into a basket at the pile's foot. One kid hugs the biggest twig and won't pass it (arms x 60 round it, turns away yaw 90°, 1 s): "That one's mine. I'm keeping it."; the next kid laughs and they go on | (with 3) |
| 7 A dropped log | in 1 ritual in 2, by hash: a passer fumbles (arms x 80 → 40, 0.15 s), the log drops (`Bounce`, `Dust`), the next one hops back 0.04 u with arms up (x 70): "Mind your toes."; both laugh (`Laugh` 0.6 s) and it goes on | 2 s |
| 8 End beat | the lead sets the last log on top (both arms x 120, slides it on, the pile `Squash`es) and pats it twice (arm x 90); everyone claps (B2.e's end clap, `Clap` 1 s); the kids sit on the low logs (B54.d's dry-day sit) | 3 s |

| | |
|---|---|
| Props | `Log` (R), the woodpile under its roof (R, `Pieces.Woodpile` in the prop), the short ladder (N in B54.p, shared), a thatch bundle (R `PropKind.Bundle`), `Twig` (R `PropKind.Twig`), a basket (R) |
| How it reads on a phone | a zigzag row of 6–8 dolls with a log moving down it and the arms swinging in a wave: "passing logs along". The doll on the ladder is a second, slower read. A log is 0.1 u (25 px) |
| Kids safe | kids pass twigs only, never logs, 0.15 u off the big line; nobody stands under the ladder |
| Not staged here | the village hook "every new roof gets its first log from it" belongs to a building's raising, later |
| Sound · cheat | none · R "Play woodpile now"; N **"Log line: drop a log"** |
| Reuse | R C3.d's bring, B7.b's hand-off shortened to a swing, B54.c, B54.p, B54.d, B2.e's clap, `Hammer`, `Chips`, `Bounce`, `Dust`, `Laugh`. N `MomentStagePlan.Woodpile`, beats `PassLog`, `Fumble`, `MendRoof`; the zigzag line |
| AnimLab | `721-log-line.json` (7 grown-ups, 3 kids, the heap, the woodpile) |

#### B74. The long table: the harvest feast (`village_harvest` "a feast"; every autumn; extends B54.r)

*Everyone brings something to the long table, it gets one board longer, the first bowl is served, bowls go down both sides,
they eat, raise their bowls together and sing.*

B54.r (the shared meal) and B54.s (under it, and the nap) are signed off. This spec stages them as the feast's held moment;
beats 5, 7 and 10 below **are** B54.r and B54.s, built once. No second long-table meal.

| | |
|---|---|
| Who · where · when | everyone up to `MaxFestival` 16; the year's feast moment (month 9). At the long table by the fire (`ConsequenceKind.LongTable`, `PropAnchor.Fire`), its long side across the screen so the far bench faces the camera [est]. Town with a tavern, on the line's tavern years: the table stands in front of the tavern's door and the tavern keeper carries the bowls (`Serve`, R) |

| Beat | What | Time |
|---|---|---|
| 1 Gather | everyone walks to the table with a `Bowl` or a `Basket` (C3.d's bring); baskets go on the table (`Squash`, berry dots on top) | 8–14 s |
| 2 One more board | every year after the first: two grown-ups carry a new board (B27's pair carry, `Lead` / `Side`) to the table's foot, lay it on (arms x 80 → 60, `Squash`) and one taps it on (`Hammer`, 3 taps, `Chips`); the table is one board longer: "One more seat this year." | 4 s |
| 3 Sit | everyone sits on the benches from the head down, 0.07 u apart, both sides; the lead at the head; kids beside their parents. More people than seats: the last kids sit on the ground at the foot | 2 s |
| 4 The first bowl | the lead ladles at the pot (B30.b's dip) and gives the first bowl to the eldest (B7.b); the eldest lifts it (x 120, 0.5 s) | 3 s |
| 5 Down the sides | bowls pass hand to hand down both benches (B9.b along a line: turn, hand over, 0.5 s a hop, both sides at once) | 4–5 s |
| 6 Budge up | the last one in (the latest `GoAt`) comes to the bench; its sitters shuffle along 0.04 u in a wave from the head, 0.1 s apart (a sideways hop 0.015 u each), and the late one sits: "Budge up, there's room." | 2 s |
| 7 Eat | B9.a, out of step; 2 kids crawl under the table end to end (B54.s); "Who made this? It's good." | 10 s |
| 8 Bowls up | everyone raises their bowl at once (x 140, `Back` 0.4 s, held 0.6 s), in step on purpose (P6 exempt, as C3.d's jump); a Sun over the lead | 1.5 s |
| 9 The song | `Sing` along the benches: a sway (roll ±6° at 0.5 Hz) that runs down each bench, each 0.15 s after the one before; Notes over 3–5 | 6 s |
| 10 End beat | they stand from the foot end; the bowls are stacked at the head (B30.e's stack); the oldest stays and lies down on the bench (B54.s's nap, `Lie`) | 3 s |

| | |
|---|---|
| The table grows | the long table (R+ its mesh) is 0.44 u plus 0.04 u a board, one board a year since the first feast (the count the `harvest_feast_seats` callback already reads), at most 12 boards (0.92 u). After 12 the year's board replaces the oldest: a pale new board among grey ones |
| Props | the long table (R+), a board 0.04 × 0.1 u in the table's wood (N), `Bowl`, `Basket` (R), the pot's ladle (B30.b) |
| How it reads on a phone | a long table seen across with two rows of dolls; the bowls going up together; the sway running down a bench. One board is 10 px: a single year doesn't show, a few years do |
| Kids safe | the crawl stays under the table; a kid seated on the ground at the foot keeps D's fire rule (a grown-up within 0.6 u, never at the flames) |
| Sound · cheat | none (the song is `Sing`'s own, R) · R "Play feast now", R "Long table meal now" (B54.r); N **"Feast: add a year's board"** |
| Reuse | R B54.r, B54.s, C3.d's bring, B27's pair carry, B30.b, B30.e, B7.b, B9.a, B9.b (`View/Beats/MealBeats.cs`), `Hammer`, `Sing`, `Lie`, `Serve`; `CarryTables` (R) for an extra table when a town's cast outgrows it. R+ the table by boards. N `MomentStagePlan.Feast`, beats `AddBoard`, `Budge`, `BowlsUp`, `SongSway` |
| AnimLab | `721-feast.json` (12 people with 4 kids, the table at 6 boards) |

#### B75. Carrying the offering to the tree (`village_harvest` "an offering")

##### B75.a The carry (every autumn)

*The lead carries the best basket in both arms to the Keeper's tree, the kids carry a small one behind, and everyone bows to
the glass.*

| | |
|---|---|
| Who · where · when | the lead carries (`RitualLead`: the priest in the town); the year's `RitualKid` and one more kid carry the small basket; the people behind as in the Ask below. The year's offering moment (month 9). **Following the 2026-11-16 note** (the offering basket's home is the foot of the Keeper's tree, `ConsequencePropsView.OfferingAtTree`; redrawn in the #693 notes): the lead lifts the best basket at the camp's stash (else in front of the fire) and carries it to the offering basket at the tree's foot, kneeling at it on the side they come from (0.12 u out). There is no stone to start from |
| Before the tree stands | (`KeeperTreeGrown` false, W721.c) the tallest wild tree: the grown tree with the biggest crown, the nearest the camp on a tie, its trunk plus 0.12 u on the camera's side; the best basket is set down there (no offering basket to tip it into). No grown tree at all: they set it down in front of the camp and look up (beats 1, 5 and 6 only) |

| Beat | What | Time |
|---|---|---|
| 1 Lift | at the stash the lead squats (squash 0.8, 0.3 s) and lifts the best basket in both arms against the chest (arms x 90, lean −5, `Back` 0.5 s): "Gently. It's for the Keeper."; the two kids lift the small one between them | 1.2 s |
| 3 The walk | the careful walk: speed × 0.75, stride × 0.7, almost no bounce (0.002 u), the basket never swings. The two kids follow 0.2 u behind, the small basket between them, one hand each on it (arms x 70, B7.c's pair). The rest walk behind in pairs (B7.c), 0.2 u apart. The Doll symbol (R) over the lead | by distance, ≤ 14 s |
| 4 Fill at the tree | the lead kneels at the offering basket (B4's kneel), lifts its cloth (arm x 80), tips the best basket in (B54.t, `TipBasket`) and lays the cloth back; the kids set the small basket 0.08-0.12 u beside it and each drops one berry in (arm x 60). Before the tree stands: the best basket is set down (arm x 40, lean 35) | 3 s |
| 5 To the Keeper | everyone looks up at the glass (`LookUp`, 1 s), then bows in a wave, nearest the basket first, 0.12 s apart (C3.c's bow wave); the lead bows last; a Sun over the lead | 3 s |
| 6 Still | they stand quiet for 2 s; one leaf falls from the crown (`Leaves` 1) | 2 s |
| 7 Walk back | they turn and walk back. One kid turns to look back (yaw 150°, 0.3 s); a grown-up puts a hand on its head (arm x 110) and turns it forward again (0.5 s): "Don't look back, it's rude." Released to their day 2 s into the walk | 3 s |

| | |
|---|---|
| A far tree | a walk longer than 14 s starts part way: the cast is placed along the route, already walking (the plan's `Travel` from a point on the route) |
| The basket's stay | the offering basket stands at the tree all year (its home since the 2026-11-16 note): full under its cloth from the offering until the spring line, the kids' small basket beside it (× 0.6); empty after the spring line (B75.b's look) until the next offering. Read from the chronicle, so a reload keeps it. B54.u's kids wait by it there |
| Props | the offering basket as a carried prop (R+ `ConsequenceMeshes` "offering_basket"), the small basket (R+ `Basket` × 0.6), the cloth (R, the prop's top) |
| How it reads on a phone | one doll walking slowly with a basket held in both arms, two small dolls and a small basket behind, then the bow wave at the tree |
| Kids safe | no water or fire on the way; the kids walk behind the lead, never ahead |
| Sound · cheat | none · R "Play offering now"; N **"Offering: before the tree (tallest tree)"** |
| Reuse | R B54.t, `TipBasket`, B4's kneel, B7.c, C3.c's bow wave, `LookUp`, `Leaves`, B32's visit spot (`View/KeeperTreeKit.cs`), `OfferingPlace`, the `PeopleVoice` lines. R+ the basket's second spot. N `MomentStagePlan.Offering`, beats `CarryCareful`, `LookBack`; the careful walk |
| AnimLab | `721-offering.json` (the lead, 2 kids, 4 behind, the Keeper's tree) |

**Ask:** who walks to the tree: everyone behind the lead every year, or only the lead and the kids while the rest watch from
the fire? My pick: the lead, the kids and up to 4 grown-ups in the camp and the village; the whole town behind the priest (the
town's line says so).

##### B75.b The empty basket in spring (once a year)

| | |
|---|---|
| Who · where · when | the morning after the `ritual_offering_empty` line (month 3): the first kid who passes the tree (B32.b's passers), else the lead at midday. Over the winter, a kid passing now and then lifts the cloth to check (B54.u): "Is it empty yet?" |
| Look | it empties in the dark with nobody within 1 u and the camera elsewhere, never in view: the line says nobody saw who emptied it. Empty: the cloth lies flat in the basket (0.02 u lower), no food at the rim. The kids' small basket empties too |
| Beats | the kid lifts the cloth (arm x 80, lean 20), freezes (`Freeze` 0.5 s), lifts the empty basket high (`HoldUp`, x 150, 1 s) and runs to the fire with it held up; 2–3 grown-ups there look up at the glass (`LookUp`, 1 s) and one nods slowly (B7.a's nod). End beat (following the 2026-11-16 note): the first of them takes it from the kid and carries it back to the foot of the Keeper's tree with B75.a's careful walk and sets it down there, empty [est: in the same scene, not "later that day"] |
| How it reads on a phone | a kid running with an empty basket held high, the grown-ups at the fire looking up |
| Sound · cheat | none · N **"Offering: empty it now (spring)"** |
| Reuse | R B54.u, `Freeze`, `HoldUp`, `Run`, `LookUp`, B7.a's nod, B75.a's walk. N the empty look |
| AnimLab | `721-offering-empty.json` |

#### B76. The teller's manner at the fire (W717)

*The Keeper's pick tells tonight's story: slow, with all the voices, or short, for a laugh.*

| | |
|---|---|
| Who · where · when | the Keeper's pick (`tellerPicked`), the evening the story choice is answered; everyone at the fire listens (`ListenToTheTeller`). The fire keeper (`dayFireKeeper`) is never the teller and keeps poking the fire through it (B9.c) |
| Where | the teller stands behind the fire as the camera sees it, 0.22 u from its centre (the festival lead's spot, `TossReach`), facing the camera and lit by the fire. The listeners sit in a half ring on the camera's side: kids in front at 0.4 u from the fire, grown-ups behind at 0.55 u. The standing teller shows over the seated heads |
| Kids safe | no kid comes closer than 0.33 u to the fire, even on "come closer"; grown-ups sit within 0.6 u (D) |
| Today | `StoryTell` plays `DollStyle.Speech`. A new `DollStyle.Tell` (N) replaces it for the picked teller, by manner |
| Lines | each of `PeopleVoice.TellerLines` shows once, as a bubble at the beat named below; the listeners keep the Eye symbol (R, `ListenStory`) |

##### B76.a Slow, with all the voices (18.3 → 19.7 view h ≈ 23 s at 16.7 s a view hour)

| Beat | What | Time |
|---|---|---|
| 1 Hush | the teller lifts both hands, palms out (arms x 120, z ∓30, 0.6 s), and waits; the kids shuffle in 0.03 u | 2 s |
| 2 The voices | two voices in turn, 3 s each. **The big one:** tall (squash 1.08), chin up +10°, arms wide (z ∓70), a slow heavy bob 0.015 u at 1 Hz, turned yaw +25°. **The small one:** low (squash 0.85), lean 15, hands together at the chest (x 90), head tilted (roll 12°), a quick bob 0.008 u at 3 Hz, turned yaw −25°. Each switch is a 0.3 s `Snap` turn | 6 s |
| 3 The wind | "And then the wind said... no, wait. Let me do the wind." The teller stops (`Freeze` 0.4 s), wags a finger (arm x 110, z ±15 at 4 Hz, 0.6 s), then sweeps both arms over the head (z ∓150 ↔ ∓110 at 0.8 Hz) with a body sway (roll ±8°) for 2.5 s. The kids copy with their arms up, swaying (roll ±5°) a beat late | 4 s |
| 4 The voices again | one more round of the two voices | 3 s |
| 5 The scary part | "This next part is the scary part. Come closer." The teller crouches (squash 0.8, lean 25) and beckons (arm x 80 → 110, twice, 0.5 s each); the kids scoot in 0.04 u and press together (0.04 u apart); a grown-up puts an arm round the nearest kid (B55.b's arm). Still for 1.5 s. Then the jump: arms flung up (z ∓160), hop 0.04 u, 0.12 s `Snap` → `hit`: the kids `Flinch` back 0.03 u, then laugh (`Laugh` 0.6 s) | 5 s |
| 6 End beat | the hands come down slowly, palms down (arms x 60 → 30, 1 s), then a `Bow` (0.6 s); the grown-ups nod (B7.a's nod, twice); one kid throws an arm up (x 170) and hops: again! | 3 s |

| | |
|---|---|
| How it reads on a phone | one standing doll over a row of seated heads: tall, then small, arms over the head for the wind, the crouch and the jump. The kids' flinch runs through the front row. The voices' height change is 0.023 u (6 px) plus the arms: check it at the default zoom, and make it squash 1.12 / 0.8 if it doesn't read |
| Cheat | R "Story tonight: slow" |
| Reuse | R `TellFrom`, `TellSlowUntil`, `ListenToTheTeller`, `PeopleVoice.TellerLines`, `Freeze`, `Flinch`, `Laugh`, `Bow`, B7.a's nod, B55.b's arm, B9.c. N `View/Beats/TellerBeats.cs` (the two voices, the wind, the crouch and jump, the kids' copy and scoot), `DollStyle.Tell` |
| AnimLab | `717-teller-slow.json` (the teller, the fire keeper, 3 kids, 3 grown-ups) |

##### B76.b Short, and gets a laugh (18.3 → 18.85 view h ≈ 9 s, then the laugh, 0.15 h ≈ 2.5 s)

| Beat | What | Time |
|---|---|---|
| 1 Listen | one arm up, a finger raised (x 140, 0.4 s); a quick look round (yaw ±30°, 0.6 s) | 1 s |
| 2 Quick telling | B7.a's talker beat at speed: a beat every 0.8 s, an open hand to the left, then the right, bob 0.015 u | 4 s |
| 3 The woodpile | only where the woodpile stands: the teller mimes sitting down (squash 0.75, 0.3 s) and jumping up (hop 0.06 u, arms up x 160, 0.12 s `Snap`), then points at the woodpile (`Point`, arm x 90); every listener's head turns to it (0.3 s, 0.05 s apart). "So nobody sat on the woodpile again. The end." No woodpile: two more talker beats | 2 s |
| 4 The end | both arms out wide, palms up (z ∓80, x 60), a quick bow (0.4 s) → `hit`: the listeners laugh (`LaughPoint` → `Laugh`, as built); the kids rock back (lean −20, 0.4 s) | 2 s |
| 5 End beat | a hand on the chest (arm x 100, z 20) and two slow nods, mock-serious: "That's the whole story. It's true, too."; a second, bigger laugh (bob 0.02 u); the teller laughs too | 2.5 s |

| | |
|---|---|
| How it reads on a phone | a short burst of big gestures, then the whole fire laughing at once; the heads turning to the woodpile point the eye at it |
| Cheat | R "Story tonight: short" |
| Reuse | R `TellShortUntil`, `LaughHours`, `LaughPoint`, B7.a's talker, `Point`, `Bow`, `PeopleVoice.TellerLines` (the woodpile line gated as built). N the mime and the head-turn wave (`TellerBeats`) |
| AnimLab | `717-teller-short.json` (the same cast, the woodpile in view) |

**Ask:** on evenings nobody was picked, the eldest still tells the winter story (`StoryTell`, `DollStyle.Speech`). Give that
teller the slow manner's gestures too, or keep `Speech` so only the Keeper's pick tells it this way? My pick: keep `Speech`.

#### B77. The pond family's boat (W714.i; approvals row 216)

The boat lies upside down by the fire, flat, apart from the stew pot (decisions.md 2026-11-15, the boat row; the model is
Kenney's rowing boat, `ConsequenceMeshes.KenneyBoat`). The callback says the children use it as a house. Nobody uses it today,
so it needs a work use and a life use (people use everything).

| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B77.a W Sort the catch on it | a fisher back from fishing (B8), the pond family's first; **often** on fishing days | lays the `Rod` along the hull (arm x 120 → 90, `Pop`; the rod rests on the keel), sits on the hull's end (+0.04 u), sorts the catch from the `FishBasket` (`SortBasket`, 4 s), takes the rod and goes on to the rack. Reads: a doll sitting on the boat with a basket, a rod across it | R `Rod`, `FishBasket`, `SortBasket` (`View/Beats/ChoreBeats.cs`), `Sit` | **"Boat: sort the catch on it"** |
| B77.b L The kids' house | 2–3 kids, by day; **sometimes** | one kid crouches behind the far side (squash 0.7); another walks up and knocks on the hull (`Knock`, arm x 90, two taps → `hit`, the boat `Jolt`s 1°); the hidden one pops up over the keel (`Peek`, +0.04 u) and waves them round; they sit on it side by side (+0.04 u), swinging (roll ±5° at 1 Hz), 6–10 s. In rain they crouch in its lee (as B54.d's shelter). Reads: a kid knocking on the boat, a head popping up behind it | R `Knock`, `Peek`, `Sit`, `Wave`, B54.d | **"Boat: kids play house"** |

AnimLab: `714-boat-sort.json`, `714-boat-house.json`. Kids safe: the boat lies on clear ground off the mud
(`SimCore.ConsequenceProps`' boat spot); the kids stay on land beside it, and D's water and fire rules hold.

---

### Batch 3: assets needed

Every new thing is **built in code** in the house style (`MeshBuilder`, the box's `Palette`, low-poly, no textures), like the
props, the dolls and the quadruped today; no pack is needed. The CC0 packs below are fall-backs to look at for shape, only if the
user wants a model instead (free only, KayKit / Kenney, logged in `docs/assets-log.md`; "check" = confirm the pack has it before
any import).

| Asset | Spec | Size (u) | Source | Licence |
|---|---|---|---|---|
| Ember tip / torch flame on a stick | B29.b, B52.a, B55.a | 0.012 / 0.03 | built in code | — |
| Spit (2 forked sticks, a bar), rabbit on it, deer haunch, meat piece | B29.d (and B13.c) | 0.12–0.22; 0.05; 0.07; 0.02 | built in code (fall-back: Kenney Food Kit, check) | CC0 |
| Ladle | B30.b | 0.09 | built in code | — |
| The pot's second spot (cold, beside the fire) | B30.e | — | built in code (the pot is R) | — |
| A single feather; the pole drawn by feather count | B31.a | 0.06 | built in code (the pole's feather, R+) | — |
| Flower, bunch of 3, flower crown | B33.c, B53.c | 0.04 / 0.05 | built in code (R if `PairBeats`' flower is a mesh) | — |
| Grass bits on a head | B33.a | 0.008 | built in code | — |
| Stones in the arms; a sapling's stone ring | B34.b | 0.02 each | built in code (R+ the Keeper's ring) | — |
| A planted twig | B34.c | 0.05 | built in code (`Twig`, R) | — |
| Two sitting boulders at the camp's edge | B35.a | 0.07 h × 0.12 w | built in code (fall-back: Kenney Nature Kit rocks, check) | CC0 |
| Pebbles; a pebble stack by count | B35.b, B57.f | 0.012–0.02 | built in code | — |
| A branch held as a horse (a new hold) | B36.b | — | `Branch` (R), a new prop pose | — |
| A frog in cupped hands | B37 | — | the pond's frog (R) | — |
| A rabbit kit | B39.a | 0.6 × the rabbit | `RabbitDoll` at a smaller scale (R+) | — |
| Meat strips on the rack | B42.a | 0.06 × 0.015 | built in code | — |
| A toy figure, a bead string at a tent | B40.b | 0.02–0.03 | built in code | — |
| A lantern on each tent's pole | B52.a | 0.03 | built in code or the `Lantern` piece scaled (R+) | — |
| Moth specks (a puff kind) | B52.b | 0.016 | built in code | — |
| A leaf boat | B45.b, B59.j | 0.03 | built in code | — |
| A reed bundle | B47.a | 0.12 | built in code | — |
| A little pool behind the dam | B48.b | r 0.06 | built in code | — |
| A gift at the stone (flower, bowl, pebble) | B51 | — | R (`Bowl`, the flower, the pebble) | — |
| A weed with its root | B53.a | 0.04 | built in code | — |
| Choice props pulled apart into pieces (baskets, staff as a hand prop) | B54.b, B54.l | — | R+ `ConsequenceProps` meshes | — |
| A short ladder | B54.p, B57.d | 0.18 | built in code | — |
| A goat in the pen (only if the user wants one) | B54 note | P0 size | the P0 quadruped (`QuadDoll`, a new look) | — |
| Flour blotches, blue hand prints | B54.o, B59.h | dots | built in code | — |
| Scarecrow | B57.b | 0.2 | built in code | — |
| Home extras (flower box, painted door, herbs) | B57.d | 0.04–0.08 | built in code (fall-back: KayKit Medieval Hexagon details, already in the project) | CC0 |
| Hopscotch grid mark | B58.f | 0.15 | built in code | — |
| Bee speck | B58.e | 0.012 | built in code | — |
| Apple | B59.c | 0.02 | built in code (fall-back: Kenney Food Kit, check) | CC0 |
| Side-view fish (`FishSide`) | B70.c | 0.065 | built in code (fall-back for the silhouette: Kenney Fish Pack, 2D, check) | CC0 |
| Fish shadow (`FishShape`) | B70.b | 0.045 | R (`LifeLooks.FishShape`) | — |
| Nest, eggs, twig in the beak, chicks (option) | B71 | r 0.045; 0.018; 0.02; 0.015 | built in code | — |
| Sound: a grass/reed squeak | B33.d, B47.b | — | none found on Kenney yet; fall-back: the `Flute` cue pitched up | CC0 if found |
| Sound: a wood knock on the sticks | B36.a | — | Kenney Impact Sounds (`impactWood_light`, already in the project) | CC0 |
| Sound: bird chirps | B71 | — | `BirdSong` (R, in code) | — |
| Purple hand dots (a coloured hand dot, shared with B59.h's blue) | B72 | 0.012 | built in code | — |
| A small basket (the kids') | B72, B75.a | × 0.6–0.7 of `Basket` | R+ `Basket` scaled | — |
| A thatch bundle on the woodpile's roof | B73 | 0.06 | R `PropKind.Bundle` in straw colour | — |
| The long table by boards; a new board | B74 | 0.44 + 0.04 a board (max 0.92); board 0.04 × 0.1 | R+ the long table mesh; board built in code | — |
| The offering basket as a carried prop; its spot at the tree; the empty look (cloth flat) | B75 | the prop's size | R+ `ConsequenceMeshes` "offering_basket" | — |

---

### Batch 3: open questions for the user (also at the end of the approvals page)

1. **Skip stones** (B45.a): you dropped "throwing pebbles in the pond", but #692 still lists "skip stones". Keep it?
2. **Pebble down the well** (B57.f): #695 keeps it. Keep it?
3. **The swing** (B53.d): there is no hanging vine now (folded into the overgrowth). Drop it, or a rope swing on a wild tree?
4. **The nest's bird and the budget** (B71): outside `AnimalBudget` (as the ★ proposal said), or one slot from the frogs?
5. **Chicks** (B71.a): two chicks for the last days of spring, or the eggs simply gone when the bird leaves?
6. **Which thicket** holds the nest (B71): the first one (my pick), or the biggest?
7. **A goat in the goat pen** (B54): no goat (my pick), or a goat that takes a budget slot?
8. **People pull weeds in the camp** (B53.a): only at the tent doors, the fire and the camp's paths, so the Keeper's tweezers keep
   the rest. Right?
9. **Sitting rocks** (B35): two new boulders at the camp's edge. OK, or only the Keeper's outcrops?
10. **The quiet visit as a held moment** (B32.d): it waits for you up to two dusks. Or let it play whenever it falls?
11. **Feather colours** (B31.a): white newborn, red marriage, ochre village. OK?
12. **A kid on a dog's back** (B56.d): fine, or too silly?
13. **How often** (D): "often / sometimes / rare" as defined. Any thing you want seen more?

Answered 2026-11-15 (decisions.md "Batch 3 approvals"). Added with S-ritual (approvals rows 228–229):

14. **Who walks the offering to the tree** (B75.a): everyone, or the lead and the kids? My pick: the lead, the kids and up to
    4 grown-ups in the camp and village; the whole town behind the priest.
15. **The unpicked evening teller** (B76): give the eldest's winter story the slow manner's gestures too, or keep `Speech`?
    My pick: keep `Speech`.

## B78. New events (#722): the first three, for sign-off (2026-11-24)

Draft specs for the three events suggested first in `docs/design/new-events.md` (§1.1–1.3). Each one is staged by
CampLife (a `CampScene`, like the rituals' uses). Each gets a cheat and an AnimLab clip, and is built only after the user
picks it. Every number is [est] until the clip.

| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B78.a The tree's first fruit | the nearest free kid, a summer day once the Keeper's tree is grown; **once** a box (and the life use: a kid picks one in later summers, the same fall) | the kid stops under the tree and looks up (`LookUp`, 1 s); the one red fruit lets go up in the crown with a leaf, falls 0.45 s, bounces once (0.012 u) and lies at their feet; they bend down (squash 0.8, lean 35) and pick it up (`hit` → in the hand; 2026-11-25 review: a fruit hanging at kid height looked wrong); runs to the fire holding it up (both arms x 150, `KidRun`); at the fire it goes round: each grown-up there bends and takes a bite (`Nod`, 0.6 s each), the last bite to the youngest. Reads: a kid holding up something red, people leaning in to it | `Fruit` (new: a red sphere 0.018 u, a leaf); R `LookUp`, `Pick`, B75.b's held-high run | **"Tree: first fruit"** |
| B78.b Two marks on the tree | the newly-weds, the dusk after a wedding while the tree is grown; **once** per couple, up to 8 pairs | the couple walk to the tree side by side; one cuts a short mark at hand height (arm x 70, the `Knife`, three small strokes → `hit` each, a `Chip` puff); the other cuts one beside it; they step back together and look at the two marks (`Stand`, 1.5 s); kids watch from a step back (`Peek`). Reads: two people at the trunk with a small knife, then two pale notches | `TreeMark` (new: a pale notch 0.012 × 0.004 u on the bark, a pair per couple, stacked); R the knife and the strokes from the name cut (#693) | **"Tree: a couple's marks"** |
| B78.c The second stone | two grown-ups and the family of the one lost, when the name stone is full (nine names) and a tenth is due; **once** | two grown-ups roll a blank rough stone in from the camp's edge, from the side away from the first (both push, lean 25°, hands on its side; it lies along its length and tips over its edges a quarter each 0.8 s, flat, on edge, flat, whole turns, `Push`); they go to its top half, one each side, bend and lift it up on its foot over 1.3 s beside the first (`Lift`, the stone `Jolt`s as it stands, in its own standing turn: no snap); the cutter cuts the new name (the runestone's cut, #693 `NameCut`); the family stands round with heads down (`Mourn`, as B32.a), clear of where it lay; the camera holds on both stones. Names are cut in as dark grooves, each its own runes (2026-11-25 review: no painted-white rows, no repeated name); the new stone has no names until the cut; it stands on the side of the first with no tree canopy in front of it (else the tree hid the cut). Reads: a stone rolled in, set up, a name cut | `Runestone` (the #693 runestone, a second one, a different seed); R `NameCut`, `Push`, B32.a's mourners | **"Stone: fill it"** |

**Assets needed:**
- `Fruit` and `TreeMark`: built in code in the house style.
- The second stone: the existing runestone mesh with another seed.

**Kids safe:**
- the fruit is picked from the ground, never by climbing;
- the knife stays with the grown-ups;
- the stone is rolled only by grown-ups, with the kids kept back 0.3 u.

## B79. The ball game at the pond and in a dry hollow (#744, 2026-11-24)

The user's pick (options 3 and 4): a missed ball (B2.b) that ends on the pond is waded for; in a dry hollow it rolls to the bottom.
Land as before, and the frozen pond, are unchanged. [est] until the clip.

| # | When | Beats | Props · reuse | Cheat / clip |
|---|---|---|---|---|
| B79.a The wade-in | a miss whose bounce-and-roll ends on the drawn pond | the ball comes down on the water (a small splash and a ring) and floats a third under; the nearest kid runs to the edge and wades in ankle-deep (`sink` 0.02, only while on the water) to stand beside it; picks it up (`PlayCatch`), shakes it (`PlayShake`, 0.6 s), runs back to their spot | the ball; R B4's wading, `PlayShake` | `NaturalUses.BallInThePond_AndTheDryHollow_Frames` (pond) |
| B79.b The roll into the hollow | a miss that stops on dry ground sloping down into a dip (a drop over 3 cm within 0.6 u) | the ball rolls on down (0.35 u/s, easing to a stop, spinning) to the bottom; the fetcher runs down after it, picks it up there, runs back | the ball; the roll is the game's own | the same test (the dried pond's hollow) |

## B80. New events (#722), batch 2

The one new scene of the second batch (`docs/design/new-events.md` §5.1). It is staged by CampLife (a `CampScene`, as B78) as the
held Story moment of its line. The other batch-2 events reuse what exists: the four asks (4.1–4.4) are the choice scene; the
Keeper's child's wedding (5.2) is the wedding moment with its line on the caption; the singer's song (2.2) is a card until its own
spec. Every number is [est] until the clip.

| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B80.a The Keeper's child comes of age | the child the Keeper named, the year they turn grown-up (with work), the eldest free grown-up as the elder, up to 3 free people at the fire watching; **once** per person | the two come to the fire's camera side and stand face to face across the camera, 0.22 u apart (the elder carries the tool); the elder nods (0.8 s); B7.b's hand-over (`Giver` / `Taker`: held out, the hands meet, the tool changes hands at the contact → `hit`, the taker lifts it to look); the child holds it up (right arm x 150, a small hop 0.015 u, 1.4 s) while the elder and the seated watchers nod; the child walks off with it toward work, the elder sits down at the fire (1.5 s). Reads: an old one gives a young one a tool at the fire, and the young one holds it up | the job's tool, already in the prop kit: `Rod` (fisher), `Axe` (woodcutter, hunter, toolmaker, mason, smith), `Basket` (every other job); R B7.b `PairStage.HandOver`, `NodPose`, `Sit` | **"People: the Keeper's child grows up"** |

**Assets needed:** none (the tools are the existing props).

**Kids safe:** the tool goes from a grown-up to a grown-up (the child has just come of age); the kids watching sit at the fire.

### B80, batch 3 (`docs/design/new-events.md` §1.4, §2.1–2.4, §3.2, §3.3)

Staged by CampLife (a `CampScene`, as B78) as the held Story moment of each line, except B80.d, which rides the ritual's own
held moment. Builders: `View/Beats/StoryScenes.Batch3.cs`; casting, what stays and the life uses: `View/CampLife.Stories3.cs`.
Every number is [est] until the clip.

| # | Who · when · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B80.b The antlers passed | {old} (the old chief; one of their family if {old} has died or is busy) and {new}, the new chief, right after the new-leader moment of the seat change while the antlers hang; **once** a box (later passes: the antlers just follow) | the carrier walks to the old post at the old door and looks at it (0.6 s); both arms up to the post's top (x 150) and lifts the antlers off (`hit` at 0.7 s), down to the carry (x 110); carries them high in front to {new}'s door (`Walk` x 0.85); sets them on the post there (arms up x 150, `hit` at 0.6 s, a dust puff); {new} has come to their door and watches (`Look`), nods as they go up; a nod each, the carrier walks off. The old post stays empty. Reads: someone carries the antlers from one door to another | the antlers off their post (DeerHuntStage's own antlers, drawn in the hands) and the empty post (the antlers' post alone); R `Look`, `NodPose`, B13.d's antlers | **"Chief: pass the antlers"** |
| B80.c The tinkerer's bucket | the first grown-up tinkerer, once people fetch water from the pond (the living land's pond holds water); **once** a box | sits by the fire with a bucket and bends a spout onto it (ChoreBeats' `Mend`, seated, 4 s, a chip now and then; `hit`: the spout is on); holds it up to look (arm x 110, 1 s); walks to the pond's edge and dips it full (crouched, the arm x 58, a ring); tips it (B34.a's pour, the bucket rolled 10° left) and the water lands 0.1 u off to the **left** (a wet patch, `hit`); looks at where it went, laughs. Up to two watchers come and stand on the right; just before the pour they step a little further right; everyone laughs. Reads: a new spout, a pour that goes sideways, everyone standing to one side | `SpoutBucket` (new: the bucket with a bent spout on its rim, full and empty). **Stays:** the tinkerer carries it on their water runs (their eldest child after them), and their pours in the watering uses (B80.e, B80.g) land to the left; R `Mend`, B34.a's `PourPose` | **"Trait: the tinkerer's bucket"** |
| B80.d The singer's song | the first grown-up singer, the first ritual played while they live; **once** a box (the song every year after) | no scene of its own: it rides the ritual's own held moment. The singer starts the tune: the first 5 s, music notes (`RitualSymbol.Notes`) over the singer alone; the ritual's own bubbles after; the last 5 s, notes over everyone it can show (the singer first, at most 5): by the end everyone joins in. The song's line is that moment's caption (its first year); every later year the singer still gets the notes first, and the caption has the song's name (4.3). Reads: one person singing, then everyone | none: #276's wordless bubbles; R the ritual's held moment, `RitualBubbles` | **"Trait: the singer's song"** |
| B80.e The gardener's flowers | the first grown-up gardener, once the name stone stands; **once** a box | walks to the stone with a small bunch in hand (`Bunch`); kneels outside the ring at three spots from the camera's side round (`KneelPose`); at each presses two flowers into the ground (the hand down x 60, 0.6 s, a grass puff, the flower `hit`): six in a ring r 0.15 round the stone; stands back, looks at it (1.4 s), nods. **Morning use (life):** someone carries a bucket to the ring and pours a little on the camera's side (B34.a's pour), looks, nods (the crooked bucket's water lands to the left). Reads: someone planting flowers round a stone; later, watering them | `FlowerRing` (the PickFlowers tip's flower, six round the stone, stays); R `KneelPose`, B34.b's ring layout, B34.a's pour | **"Trait: the gardener's flowers"**, **"Stone: water the flowers"** |
| B80.f The joker's face | the first grown-up joker, once the woodpile stands; **once** a box | walks to the woodpile's front (0.26 u out) and picks a log (`Look`, 0.6 s); carves a grin into its end: two rounds of B78.b's cut (arm x 70, three strokes each, a chip puff each, the cutting stone in hand); the face shows (`hit`); steps back and laughs, hands on the hips. Up to two kids come and lean in to watch a step back either side (`Peek`, 0.16 u behind the carver), and laugh when it shows. **Life use:** a kid passing pats the face log (arm x 90, 0.6 s, a jolt), grins and runs on. Reads: a grin on a log, kids laughing at it | `FaceLog` (new: two dark eyes and a curved mouth on the top log's ends: the woodpile's look bit, kept when logs are laid on top, where it goes back on top); R B78.b's cut, `Peek`, `HipsPose` | **"Trait: the joker's face"**, **"Woodpile: a kid pats the face"** |
| B80.g The dry spell | {who}, a grown-up, the first dry spell (most of the grass thirsty, #687) with the Keeper's tree planted; **once** a box; then each evening of a later dry spell (life), their eldest child after them | walks to the pond's edge with an empty bucket and dips it full (crouched, the arm x 58, a ring); carries it to the Keeper's tree (B34.a's carry); crouches and tips it at the trunk's foot (B34.a's pour, a wet patch `hit`, a leaf stirs); looks up at the crown (`LookUp`, 1.2 s), nods, goes. Up to two grown-ups look up at the glass for rain where they stand (#687's sky look: 2.6 s, then the slow head shake), one after the other. Reads: in brown grass, someone carries water to the tree while others look up | the bucket (`Bucket`, `BucketEmpty`; the tinkerer's if it is theirs); R B34.a, #687's `SkyLook`. It changes no sim numbers | **"Weather: the dry spell"**, **"Tree: the waterer's evening bucket"** |
| B80.h The first snow | {kid}, the kid the line names (else the nearest free kid), up to three free people near them, the day of the box's first snow; **once** a box | {kid} stops, tips the head back (`LookUp`, 1.4 s), catches a flake on the tongue (a little hop, the head snaps forward, `hit`) and laughs; the others copy, one after another (0.5 s apart); then {kid} and one more (a kid first) bend over a small ball of snow and roll it along the ground 0.22 u into its spot by the fire (`RollPose`, 3.2 s; it grows from 0.015 to 0.045 u, a little powder); {kid} lifts the head onto it from the ground (arms x 120); everyone steps back, the kids hop and clap, the grown-ups laugh. Reads: tongues out at the snow, then a snow figure | `SnowFigure` (new: two white balls, `MeshBuilder.Ico`, two pebble eyes; by the fire toward the front glass, until the thaw); the snowball game starts beside it; R `LookUp`, `ClapJumpPose` | **"Weather: the first snow"** |

**Assets needed (batch 3):**
- `SpoutBucket`, `FaceLog`, `SnowFigure`: built in code in the house style.
- The carried antlers and the empty post: DeerHuntStage's own antlers mesh, without and with its post.
- The flowers at the stone: the PickFlowers tip's flower.

**Kids safe (batch 3):**
- the cutting stone stays with the grown-up; the kids watch from 0.16 u behind the carver;
- nobody climbs: the snow figure's head goes on from the ground, the face log is patted from the ground;
- the buckets are carried by grown-ups (the event's and the watering uses).

## B81. A statue of the founder (#776, 2026-11-25)

**Status: approved by the user 2026-11-26.** (The four answers are in B81.6.) Built in #776 (no Unity run yet: every number is [est] until the clip). Direction it serves:
decisions.md 2026-11-25, "lean into watching people age and die" (what a person leaves behind, who carries it on). Source: the first
outside playtest (private notes; paraphrased): the people could raise a statue of the founder, especially of the one the Keeper
kept pinned for a long time.

### The one thing, in a sentence
Some years after the person the Keeper watched longest has died, and the village is grown, the people raise a small stone figure of
them on the green: they carve it in one morning, the family lay the first flowers, and from then on the figure is a place the people
use, for the child's climb, the old one's rest and the yearly flowers.

### B81.0 Who, when, who decides (rules, not a beat)
| | |
|---|---|
| **Who it is** | The notable with the **most pinned hours** (`SimCore.PinnedHours`, at least `pinLegendHours` = 24 h, the legend rule of chronicle-and-history.md §4.1). If nobody was pinned that long: **the founder**, the first notable of the box (the lowest notable id of the first generation) [est: open question 1]. Never the Keeper's own doll (the relic stays by the shrine or on the green) |
| **When it is raised** | all of: that person has **died** (`Notable.alive` false); **at least one game year** has passed since their `diedMonth` (the quiet visit at the Keeper's tree, B32.h, comes first and is not replaced); the box is a **village or a town** (the era has changed, so the green exists) and has **12 or more people** [est: "a grown village"]; the day is a **morning in spring or summer** with no ritual, choice or other held moment playing. If the pinned person is not yet dead when the village is grown, nothing happens until they die (and never before: no statue of the living) |
| **Who decides** | **The people, by a rule: the sim, no Keeper choice** (one choice per visit; the user's "seen, not read"). The Keeper learns it by seeing it: the held scene plays while watched, or, when away, the book's line and a card ("Show me" plays the scene's echo, the fly-to as usual). The sim only sets `statueFor = notableId` and `statueMonth`; the raising is the view's held Story moment (as B78) |
| **How often** | **Once per box.** If the pinned person changes later and dies, nothing more is raised (the first stands); a second person's death only gets the anniversary flowers if they were pinned for a day (B81.c uses whoever the statue is for) |
| **Where** | **On the green**, on open ground, in the ring 0.4–0.9 u from the green's centre (`Settlement.GreenX/GreenZ`), preferring the side that shows from the default camera (toward the front glass, yaw 28°). Footprint **0.14 × 0.14 u**, **kept clear 0.2 u all round** (like `Life/RackSites.cs`: not on a path cell, not within 0.25 u of the well, the fire, a door, the name stone or the Keeper's post; paths and `PlaceOnGround` route round it, nothing grows or is built on those cells). It faces the green's centre; if that points away from the front glass it turns to 45° so its face still shows. If no cell fits, it goes to the nearest open ground within 1.4 u (`ApartSpots.AwayFromGreen`), never on a path |
| **How it persists** | saved as two numbers in `SimState` (`statueFor`, `statueMonth`); the spot is recomputed from the settlement the same way every load (deterministic), so no cell list is stored. Old saves: none |

### B81.1 What it looks like (code-built style kit, no imported assets)
`PropKind.FounderStatue`, built by a new `PegDoll.Statue(MeshBuilder mb, Vector3 at, float s, Notable who)` in the way of
`PegDoll.KeeperDoll`: low-poly boxes, prisms and icos, the **name stone's grey** (`Palette` stone tones), one flat colour per part.

| Part | Build | Size (box units) |
|---|---|---|
| Plinth, lower step | `mb.Box`, stone, a little chipped (a corner box missing) | 0.14 × 0.03 × 0.14 |
| Plinth, upper step | `mb.Box`, stone, a shade lighter | 0.09 × 0.03 × 0.09, on the lower step |
| The figure | the founder's own peg doll in stone: `mb.Prism` body (6 sides), `mb.Ico` head (as `PegDoll`), **one stone grey for all, no skin or tunic colours**; a doll about **1.3 × a person's height** (0.28 u) so it reads from the camp frame (0.28 u ≈ 70 px at 55 px per 0.213) | feet at the plinth's top (0.06 u up), total height 0.34 u |
| Its tell | what they were: the job's tool in one hand (`Axe`, `Rod`, `Basket`, `Hoe` from the existing prop kit, carved in the same stone) or, for a chief, the antlers' post's crook; a kind person: the hand held out (palm up); no job: both hands at the sides. Pick by `Notable.job` / `trait` | tool ≥ 0.03 u |
| Wear (view only) | winter: a snow cap on the head and shoulders (a white `Ico` 0.04 u, a look bit like the woodpile's); autumn: two leaves on the plinth's step; none otherwise | |
| The raising's stages | three look bits on the same prop: block (a plain box 0.06 × 0.1 × 0.06 on the plinth), rough (the block with the head and shoulders cut in: a prism + ico), carved (the full figure). The carving scene steps through them (`hit` on each) | |
| Name | none carved on it: the figure's name is on the person's card and in the book, and the tap on the statue (as on any prop with a history) opens that person's card as for a person remembered | |

Closed-world: the stone is "the green's stone"; no outside place or "monument" word in a caption. Caption (held moment, once):
*"{who} is made of stone now, on the green."* [est; the writing guide wins, docs/research/21].

### B81.2 The raising, the one held scene (staged by CampLife as a `CampScene`, as B78; Story moment)
Cast: up to 6 free people: a **mason** or the best-fit worker (a stonecutter; else a woodcutter or toolmaker) as the carver; one more
grown-up as the helper; **the founder's family** if any are alive (the person's partner, children, grandchildren: up to 3, kids too);
anyone else free at the green watches (at most 3 more). Ends with everyone back in their day. ~26 s of real time at scene speed.

| # | Beats | Props · reuse | Cheat |
|---|---|---|---|
| B81.a The raising | **1 Block (0–6 s):** the carver and the helper roll a block onto the plinth (B78.c's roll-in: both crouched at the block, pushing, `Push` loop, a dust puff at the stop, `hit` when it seats); the helper steps away wiping the hands. **2 Carving (6–16 s):** the carver circles the block once (`Walk`, 3 s), stands at the camera-facing side and works with B78.b's cut: three rounds of three strokes (arm x 70, a chip puff each, `hit` per round); at the first `hit` the block becomes the rough form, at the second the head shows, at the third the figure and its tell. The family stand in a half ring on the **camera's side**, 0.3 u back, and look at the block (`Look`); kids peek round the grown-ups' legs (`Peek`). **3 Done (16–20 s):** the carver steps back (1.2 s), looks at it, hands on the hips (`HipsPose`), then at the family; the oldest family member (or the carver) nods slowly (0.8 s). **4 The first flowers (20–26 s):** the nearest kid or the founder's youngest descendant carries a small bunch (`Bunch`, the PickFlowers flower) to the foot, kneels (`KneelPose`), lays it on the lower step (`hit`), stands, touches the plinth with one hand (1.2 s); the others come one by one and put a hand on it; then all step back and the scene ends. Reads: two roll a block, one carves a stone person, the family come close and lay flowers | `FounderStatue` (the 3 stages, stays); R B78.c's roll-in, B78.b's cut, B34.b's kneel, B30.d-style nods, `Bunch`, `Peek`, `HipsPose`. N the three look bits | **"Statue: raise now"** |

### B81.3 How the people use it (each a life use unless marked; all free-time only, D "The work still gets done")
The statue has **one work use** too (the core rule asks for both): **W** the town's sweepers brush the green round it (B58-style
sweep, 5 s, on the weekly clean); **L** the rest below. Times are view hours.

| # | When · who · how often | Beats | Props · reuse | Cheat |
|---|---|---|---|---|
| B81.b Kids climb the base | a kid (5+), daylight (not winter ice days), **sometimes**; a grown-up within 0.6 u | the kid walks to the plinth's camera-facing side, reaches up (x 170), pulls up onto the lower step (0 → +0.03 u over 0.5 s, a wiggle roll ±10° at 6 Hz), steps onto the upper step (+0.06 u in all, 0.4 s) and stands against the figure's leg with one arm round it (x 90 toward it); looks up at the face (`LookUp`, 1 s), waves to a kid below (`Wave`); hops down (squash, `Bounce`, `Dust`). Max one kid on it at a time; **never on the figure** (feet on the steps only, 0.06 u up). Reads: a small doll hugging a stone doll's leg | R B44.a's climb and `Sit`, `Wave`, `LookUp`; N the two-step climb | **"Statue: kids climb"** |
| B81.c Flowers on the anniversary | the **calendar day of the person's death**, each year, morning, **once a year**; the nearest living family member or, with no family, the oldest grown-up free; plus up to 2 who come and stand | walks to the foot carrying a bunch (`Bunch`; winter: a fir sprig, `Bunch` tinted dark green); kneels (`KneelPose`), lays it at the foot (`hit`), a hand on the figure's foot (1.4 s, head down), stands; the two others come and stand a step back with the head bowed (z 12°, 3 s), then each lays a hand on the plinth. The bunch stays on the lower step **until night**, then gone. Reads: someone brings flowers to the stone and others stand still | N nothing new (the raising's bunch); R `KneelPose`, `Bunch`, `Visit`-style bow of B32.h's quiet visit | **"Statue: flowers (anniversary)"** |
| B81.d Sit at its foot | a grown-up, an **old** one first (age ≥ 60 or `job` "elder"), midday or evening, **often**; weather: not in rain or on a snow day | walks to the plinth's side facing the green (not the camera's), turns, sits on the lower step with the back against the plinth (`SitOut` pose, 6–14 s, head up at the figure now and then: `LookUp` 1.2 s, a slow nod once); a second person sometimes sits beside (`Chat` pair, B50.b's meet): they talk, the first points up at the figure (arm x 110, 0.8 s). Then gets up (a hand on the knee) and goes. Reads: an old one rests against the stone and looks up at it | R `Sit`, `SitOut`, `LookUp`, `Chat`, the stump-sit's get-up | **"Statue: sit at its foot"** |
| B81.e A nod in passing | **any grown-up** whose walk crosses the green within 0.5 u of the statue, **often** (about 1 in 3 crossings; not the first crossing of a day for the same person) | slows to a stop's-worth (walk x 0.6 over 0.6 s), turns the head to it (0.4 s), small nod (head down 15°, 0.5 s, up 0.3 s); someone who **knew them** (alive when the founder was) also touches the plinth in passing (hand out x 70, 0.4 s) and goes on; the others do the nod only; kids who never knew them just run past (they have the climb). Never stops the walk longer than 1.5 s in all. Reads: a small bow to a stone as someone goes by | R the existing head `Look` and nod, `Walk` slowing | **"Statue: a nod in passing"** |
| B81.f The green's sweep (work) | the weekly clean of the green (B58-style sweepers): the sweeper brushes the plinth's feet last (2 strokes, 3 s) and leaves it clear | R the sweep | with the sweepers' own cheat ("Sweep the green") |

**Not in this spec (to stay small):** a festival wreath on the statue (the festival could hang one: a follow-up row), birds on its head,
the figure changing with the era. All could be later polish rows.

### B81.4 Debug cheats (the "Statue (#776)" block in `View/SliceDebugPanel.cs`, one block, tagged `// #776`)
- **"Statue: raise now"**: jumps to a village box if the box is smaller (like "Jump: a village box"), picks the person
  (most-pinned, else the founder; if both are alive it marks the pinned one dead a year back), clears busy moments
  (`HeldMomentStage.DebugEndPlaying`), and starts B81.a on the green now. Names the person in the result line.
- **"Statue: stand it"**: puts the finished statue on the green with no scene (the setup for the cheats below).
- **"Statue: kids climb"**, **"Statue: flowers (anniversary)"**, **"Statue: sit at its foot"**, **"Statue: a nod in passing"**: each makes
  sure the statue stands, then starts that use now with the people nearest the camera's centre (an old person for the sit, a living
  family member for the flowers).
- **"Statue: skip to the anniversary"**: advances the box to the person's death day, morning.
- **"Founder: die now"**: kills the most-pinned (or founder) notable so the rule can fire (with "skip a year" below).
- **"Statue: skip a year"**: moves `diedMonth` a year back so the rule's wait is over.
- **"Statue: remove"**: clears it (the reset), so the raising can be replayed.

### B81.5 Assets, safety, tests
- **Assets needed:** none imported. `FounderStatue` (plinth, three stages, figure with a tell) built in code, house style; the bunch and tools are existing props.
- **Kids safe:** climbing only the two steps (0.06 u), never the figure, one at a time, a grown-up within 0.6 u; the carver's cutting stone stays with the grown-up, kids watch from 0.3 u back.
- **Tests (when built):** pure: the rule (`StatueRules.Who`, `.Ready`: most-pinned over founder, a year after death, village and 12 people, never while alive), the spot finder (never on a path, 0.2 u clear ring, same spot every load); PlayMode: the raising scene plays in a village box and leaves the statue, each use plays (`Playing(use)` then free), the work minutes stay within 5 % over 10 view days (D); AnimLab: one clip per beat (`Tools/AnimBench/clips/776-statue-*.json`).
- **Screenshot check:** a close shot at 750×1334 of the statue and the family at the raising, and of a kid on the base.

### B81.6 Open questions for the user (answered by the user 2026-11-26, all four as the starred option)
1. **Who is "the founder"** when nobody was pinned a day: **the first notable of the box** (decided).
2. **Wait after death:** **one game year** (decided).
3. **The caption's wording:** **kept**: "{who} is made of stone now, on the green." (checked against docs/research/21: closed world, no outside place, no "monument").
4. **A festival wreath** on the statue every year: **later**, as a follow-up row (not in #776).

## B82. The last evening: a goodbye before an elder dies (#789, 2026-11-26)

**Status: spec approved by the user 2026-11-26 (★ for all three questions: every elder with kin or a friend nearby, the dog at their feet, the one caption). The four new clips still need the user's sign-off before merge.** **Built offline on `vs/789-last-evening` (2026-11-26): the rule `Sim/LastEveningRules.cs` + `SimCore.LastEvening.cs`, the scene `View/Beats/LastEveningScenes.cs`, `CampLife.LastEvening.cs`, the cheats; AnimBench clips `789-hand-on-shoulder`, `789-lean-on-knee`, `789-help-up`, `789-pair-walk`. Not built yet: the fire's 10 % dip, the 0.3 h quiet after, the dog at the door next morning.** No Unity was run. Every number is [est] until the clip. Source:
`docs/research/23-ageing-and-death.md` §3 B and §4 (chosen 2026-11-26). It pairs with #788 (last days: the elder walks slower and sits
longer in the final ~2 years, family beside them): this beat is the last evening of that window. Writing rule: closed world, nobody
says or hints at anything outside the box; no grim, no gore, no lying or fallen pose.

### The one thing, in a sentence
On the dusk before the night an elder dies, they sit at the fire with their people close round them (a hand on a shoulder, a kid
against their knee, the dog at their feet), look up at the first stars, and are walked slowly home by the family; the dawn after is
the existing quiet-visit and mourning chain (B32.h), unchanged.

### B82.0 Rules (not a beat)
| | |
|---|---|
| **Trigger** | **Never a timer and never a countdown.** The sim already decides an elder's death (the existing age roll). This beat only attaches to a death the sim has already set for that night: at dusk of that day `SimCore` stamps `lastEveningFor = notableId` (the death itself is not moved, no number shown). Needs: an elder (age ≥ `Config.elderAge`, 45 today), alive, and **at least one free person who is kin or a friend** (`PersonCardOf` ties: partner, child, grandchild, sibling, or a `friend` link). No such person: no scene, the death happens as today |
| **How often** | **Only while the Keeper is watching, and at most once per visit.** It is a rare gift, not a rule every death gets: the sim never plays it unseen, and most elder deaths pass without it (the dawn death card and B32.h as today). When the Keeper is watching at dusk and one or more elders are in their last evening, **one** is chosen (the pinned one first, else the one with the most kin or friends free) and the others get nothing. After it has played, no other last evening plays for at least **two game years** [est], so it can never read as a scheduled die-off of the elders one night after another. Never while another held moment, ritual or choice is playing; if one is, it is skipped, not queued (user, 2026-11-26) |
| **Who decides** | The people, by the rule: no Keeper choice (one choice per visit). The Keeper learns it only by seeing it: **nothing plays or is reported while the Keeper is away** (no return card for it) |
| **Where: the fire** | **At the fire**, on the elder's own stool/log (the spot #788 gives them). Why: it is where the whole village is, it shows from the default home view with no fly-to, the light is warm and low at dusk, and the family can sit round in a ring (B50-style). Their own door is a hidden doorway in the home view; the Keeper's tree already carries the *after* (B32.h's visit at the next dusk) and must not be used twice. The **door** is only the exit (beat 5) |
| **Who takes part** | the elder; up to **4 kin/friends** nearest the fire (partner first, then children, grandchildren, then friends; at most 2 kids, each only if a grown kin is also there); **the elder's own dog** if they have one (the dog code's keeper link; else any grown dog lying by the fire). Anyone else free at the fire carries on their evening and may turn to look (`Look`) |

### B82.a The last evening (one held scene; staged by CampLife as a `CampScene`, as B78/B81; ~30 s of real time at scene speed, at dusk)
| # | Beats | Props · reuse |
|---|---|---|
| 1 Gather (0–8 s) | the elder is already sitting on the stool (#788's longer sit; if not, they walk slowly to it, `Walk` x0.5). The kin come from where they are, one by one, 1–2 s apart, and sit on the ground or logs **close** to the elder (0.12–0.2 u, half ring on the camera's side), `SitWithOld` for each; the partner takes the place next to the elder. Nobody speaks; no caption yet. The dog gets up, comes at a walk and lies down across the elder's feet (head on paws, `Lie`) | stool, logs, fire. R `SitWithOld`, `Sit`, `Lie`, B50-style ring. N nothing |
| 2 The hand (8–16 s) | the partner (or the nearest grown kin), **sitting side by side with the elder (0.11 u), both facing the fire**, puts a hand on the elder's shoulder (new `HandOnShoulder`, **v2**: the near arm out sideways at shoulder height and laid across the elder's near shoulder, z 95 and x 12, eased in 0.8 s and held; the body leans in, roll 10); the elder lifts their own hand and lays it over it (arm up 1 s, `hit` softly when they touch). A kid creeps in and leans a head on the elder's knee (new `LeanOnKnee`: kid sits, head tilted 25 degrees onto the knee); the elder's other hand rests on the kid's head, then strokes once (a slow x 20 wag, 1 s). The dog's tail thumps twice (1.5 Hz). Reads: a small ring of dolls leaning in to one old doll, the fire in the middle | R B7.d's hug family. N `HandOnShoulder`, `LeanOnKnee` |
| 3 The stars (16–23 s) | the elder looks up at the sky over the fire (`LookUp`, 3 s, slow; **v2**: the whole doll leans well back, lean −32, the head going back with the body, the hands back on the seat, arms x −40), a small slow nod (head x 10, 1 s); the kin look up too, one after the other (0.4 s apart; **v2**: lean −24, the free hands back); the fire's light dips 10 % for the scene (a view tint, like B32.h's glow). The first star comes out (the night sky's existing star pop). A hold (3 s): everyone still, the fire the only motion | R `LookUp`, the fire, the stars, B7.a's nod. N nothing |
| 4 Rising (23–27 s) | the elder pats the dog (arm down, 0.6 s); the partner and one kin stand and help them up: one on each side (**v2**: 0.11 u off, facing the fire as the elder does), **arms linked**: each helper's near arm down and out under the elder's arm (new `HelpUp`, **v2**: z 60, x 15, leaning in), the elder's arms going out over both helpers' shoulders as they come up (z 75); the elder pushes up from the stool with a small sway, 1.2 s. The kid takes the elder's other hand | N `HelpUp` (a pair pose) |
| 5 Home (27–30 s + the walk) | the elder walks **at their own slow pace** to their door (tent in a camp, house in a village or town) with the kin on each side (**v2**: 0.1 u off, the arms kept linked the whole way: the elder's over their shoulders, theirs under the elder's) and the kid holding a hand a step behind, the dog a step behind (#788's frail walk, about x0.4 of normal). At the door the elder turns once (`Turn` 0.8 s), waves to the fire (**v2: big and slow**, the arm high over the head, z 150 swung ±25 at 0.6 Hz, 2.4 s; was a small 1 s `Wave`) and goes in. The kin stand at the door (1.5 s, `Look`), then walk back to the fire one by one and sit (`Sit`); the dog lies down at the door. The scene ends; the fire stays quiet for about 0.3 view h (no chatter plans), then the evening goes on | R `Walk` (frail), `Turn`, `Wave`, `Sit`. N the pair-walk pacing |

**v2 (2026-11-27, after the first in-box clips; the user: "all with your default").** From the fire's side the camera saw mostly the tops of heads,
and four motions did not read: the hand on the shoulder, the helpers' arms, the wave and the look at the stars. What already read stays (the gather
one by one, sitting close, the caption, the walk home as one huddle, the elder going in, the dog lying down; the rarity). The changes, all [est]
until the user signs off the clips again:
- **The hand:** the partner sits side by side with the elder (0.11 u, was 0.085 and turned to them), both facing the fire; the arm goes out
  sideways at shoulder height across the elder's shoulder (z 95, x 12, was x 60, z 20), the body leaning in (roll 10).
- **The help up:** the helpers stand 0.11 u off (was 0.08); each near arm under the elder's arm (z 60, x 15, was x 25, z 55); the elder's arms
  go out over both helpers' shoulders (z 75, new). On the walk home the helpers keep 0.1 u off (was 0.07) and the arms stay linked (the helper's
  z 60, was x 30, z 40 turned in 10; the elder's z 75 over them); the kid walks a step behind.
- **The wave:** big and slow: the arm high over the head (z 150 swung ±25 at 0.6 Hz) for 2.4 s (was the small `WaveSmall`, z 115 ±15, 1 s).
- **The stars:** the elder leans back 32 (was 14) with the hands back on the seat (arms x −40); the kin lean back 24 (was 12). The doll's
  head is part of its body, so the head goes back with it.
- **The clips** are filmed from the family's front (the camera beyond the fire, 24–32 degrees up, at most 40 degrees round) and the walk home
  from in front of them, at portrait phone size. A fifth AnimBench clip, `789-wave`, joins the four.

**Tester fix (2026-11-27, staging only; the motions are unchanged).** From the player's own camera the family's backs showed and the scene was a
speck: (1) it now takes the #783 lean like every held scene (`HeldMomentLean.BeginScene`; the cheat skips the cooldown so the camera never eases out
between the scene it ended and this one); (2) the elder sits on the **far side of the fire from the camera**, facing between the fire and the camera,
the partner side by side, the others at their sides or in front (never behind them); the seat turns round the fire, or goes a little farther out
(0.28 to 0.45 u), to keep the racks' legs and the front glass's top edge off the family; (3) the wave is on the side of the tent the camera sees.
In a year-1 camp there is no fire yet (`CampFireStage.None`), so the scene plays in the dusk light: no fire or lantern exists to light it.

### How it ends
The elder goes in through their own door alive. **Nothing is shown of the death**: in the night the sim removes them (no lying pose, the tent is
never entered by the camera). At the next dawn the existing chain runs unchanged: the death card, then B32.h's quiet visit at the
Keeper's tree at the next dusk, and the stool left empty a day (research 23 C, a separate issue). The dog, if any, lies at the door in
the morning.

### What the player sees from the home view
The fire at dusk: one old doll on a stool, three or four dolls sitting in close and a small one against the knee, a dog across their
feet; they all look up; two stand and walk the old one slowly to a tent. On a phone the read is the ring closing in, the look up, and
the slow walk with people on each side; the hand on the shoulder (a 3 px arm) and the kid on the knee are bonuses.

### Caption
**One line, only if watched**, at beat 3: *"{who} looks up at the stars with {partner/family}."* [est; the writing guide wins, docs/research/21]. It names no death and no ending.

### Reuse and new
- **Reused:** `SitWithOld`, `Sit`, `Lie`, `LookUp`, `Look`, `Turn`, `Wave`, `Walk` (the frail speed from #788), B7.a's nod, B7.d's hug family, B50-style rings, the stool, the dog code's keeper link, the night sky, B32.h (after).
- **New clips (4, small poses):** `HandOnShoulder`, `LeanOnKnee`, `HelpUp` (the pair), the pair-walk pacing. Each gets a clip in AnimLab (`Tools/AnimBench/clips/789-*.json`) before merge; no new prop, no new mesh.

### Debug cheats (one block "Last evening (#789)" in `View/SliceDebugPanel.cs`, tagged `// #789`)
- **"Last evening: play now"**: picks the oldest elder with kin (else makes one: ages a person to 62 and sets a partner), clears busy moments (`HeldMomentStage.DebugEndPlaying`), jumps to dusk and plays B82.a. The result line names who.
- **"Last evening: elder with no kin"** (the no-scene path: the elder just dies in the night), **"Last evening: with a dog"** (gives them a grown dog first), **"Last evening: two elders at once"** (two elders in their last evening: only one scene plays).

### Tests (when built)
Pure: the rule (`LastEveningRules.Ready`: stamped only on a death already set, needs elder + kin or friend, once per death, never two the same night, only while watched, once per visit, two game years apart, never moves the death). PlayMode: the scene plays at the fire and ends with the elder at their door and everyone back in their day; with the Keeper away nothing plays; with two elders ready only one plays; a second one within two game years never plays. AnimLab: one clip per new pose, asserting motion (the arm or head actually moves).

### B82.9 Open questions for the user
1. **Which elders get it?** Every elder death with kin or a friend nearby (★, it is rare and natural), or only the pinned one (fewer scenes, but unpinned deaths feel flatter)?
2. **The dog:** include the elder's own dog at their feet (★, the strongest cheap image and it reuses the dog code), or leave dogs out of this beat?
3. **Caption:** the one line at the stars (★, so the scene is felt even on a muted glance), or none (the scene alone, seen not read)?

---

## B83. Where the town gathers: the green, the square, the church (#861, 2026-12-01)

**Status: signed off by the owner 2026-12-01** (with the bigger church square); next AnimBench, then the AnimLab clips signed off, then merge. Every number is
[est]. The owner's call (decisions.md 2026-12-01, #861): *"the green sometimes, a bigger square as the town grows (the centre
upgrading, #686; the founder's statue stands there), then the church; the church changes with its rituals (decorations put up,
people inside and outside, doing things: setting up tables as for the other rituals, dancing outside, waiting outside)."*

### The one thing, in a sentence
As the box grows, the people's meeting place grows with it: the camp sits at its fire, the village on its green, the town on a
paved square round the founder's stone; and once a church stands, the big days happen there: the church is dressed, the tables
come out in front of it, the people go in, wait at its door and dance outside.

### What is there today (code, `dev` at 4b994d0)
- `gather` (`Life/LifePlanner.cs:411`): the fire in a camp; the green's fire pit or the well in a village; **the market's door** in
  a town. Evenings, the teller, kids' play, rest-day chats, supper and the festival all go to `gather`.
- The green turns to cobbles in a town with a market (`View/SimLayout.cs:280`); the 3 stalls stand on its rim and the shops are
  built into the rim (#114). That is why the square "fills up" (#861's report): the gathering is at the market, among the stalls.
- The church (village era, pop 24) has the rest-day service (`Listen` at 10.5 h, the dolls hidden at the door), weddings
  (`Scenes.cs:36`; but the *staged* wedding still centres on the fire, `HeldMoments.cs:168`), the priest's shrine work and the
  churchyard. No ritual is staged at the church; nothing about it changes on a ritual day; nobody waits or dances outside it.

### B83.0 Which gathering goes where (rules, not a beat)
| Occasion | Camp | Village | Town | Town with a church |
|---|---|---|---|---|
| Evening sit and chat, the teller, supper, kids' play | the fire | **the green** (the fire pit, as now) | **the square** (the green's centre, paved; no longer the market door) | the square |
| Small everyday groups ("the green sometimes") | the fire | the green | **the green's grass edge** round the square: 1 evening in 3 in spring and summer the chatting pairs, the old and the kids' games take the grass ring, the teller stays on the square | same |
| Festival, the year's moments, the ruling, a crowd scene | the fire | the green | the square | the square |
| The rituals (feast, offering, berrying, woodpile) | as built (B72–B75) | as built | as built | **at the church** (B83.c): it is dressed, the long table stands in front of its door, the dance is in front of it |
| Weddings | the fire | the green | the square | **the church**: wait outside, in, out, petals, dance (B83.d); the staged wedding moves there too (fixes `HeldMoments.cs:168`) |
| The rest-day service | none | none | none | the church (exists), now seen: B83.b |
| Funerals | the cairn (exists) | the cairn | the cairn | the churchyard (exists) |

- **The square** is the green's centre once the box is a town (the stalls leave for their own plaza, B84, so the square is clear).
  The founder's statue (B81) stands on it. **"A bigger square as the town grows":** the paving widens in two steps: a town, the
  green's 0.42 u (as now); a grown town (pop 34+ [est]), 0.55 u, **only over free cells** (never under a lot, a yard, a path's
  edge or the statue's clear ring), so no building ever moves. Between the paving and the first lots stays a ring of grass: the
  green's edge of the table above. This is the first step of the centre upgrading first (#686); the rest of #686 stays its own issue.
- A gathering point is never inside a lot or a footprint (as `DanceClearTests` today). **The church square (owner, 2026-12-01:
  "the church needs a bigger plaza"):** the church gets its own paved square in front of its door, **about 1.1 × 0.9 u** [est],
  room for the long table (0.92 u at 12 boards), the dance ring (r 0.4) and the two waiting rows at once. It is an open lot
  (`LotKind.ChurchSquare`, appended), placed with the church (`Placer`: the church only goes where its square fits too; homes
  and fields go round it). Old saves with a church get it once on load (the settle migration of B84.0) where the ground in front
  of the door is free; where it isn't, the church day falls back to the town square (the tables and dance there; the going in
  still at the door).
- Nothing new for the camp or the village: they keep their fire and green.

### B83.a Dressing the church (the morning of a church day)
*Two grown-ups hang a garland over the church door and string bunting from the tower to two poles; a kid hands up the flowers.*
| | |
|---|---|
| When · who | the morning of a ritual or a wedding at the church (view hour 8), 2 grown-ups + 1 kid; the priest watches from the door |
| Beats | **1** the two carry a garland between them (a green rope with flower dots, 0.5 u, slung between their hands, B27's pair carry) to the door; **2** each reaches up at one side of the door (arm x 165, 0.6 s) and the garland `Pop`s onto the door frame (`hit`); **3** the kid runs a bunch of flowers to one of them, who tucks it in the middle (`Squash`); **4** two bunting poles go up 0.4 u out from the door on each side (B83's own, reusing `FestivalLayout`'s pole and bunting mesh), the bunting strung from the tower to each (one doll walks the line out, the bunting unrolls behind it, 2 s each) |
| What stays | the garland, the bunting and two lanterns at the door, **until the next morning**; then one grown-up takes them down into a basket (the beats backwards, 6 s) |
| Look (new pieces) | garland: a sagging tube of 8 boxes in leaf green with 5 flower dots in the season's colours (`Palette`); in winter, evergreen with red berries. Lanterns: the tent-door lantern (B40) at the door |
| 3-s read | "they are dressing the church for a big day" |
| Cheat | **"Church: dress it now"**, **"Church: undress"** |

### B83.b Inside and outside: the service
*People walk in through the open door, the windows light up; latecomers hurry; a fidgety kid slips out and plays by the door.*
| | |
|---|---|
| When | the rest-day service (exists, 10.5 h), and the first part of every church day (B83.c, B83.d) |
| Going in | the door **opens** (the door box swings 80°, 0.5 s); people arrive in twos and threes and go in one at a time (a step through the door, the doll hidden as today's `Indoors`); the windows' light goes up (the church's lamp phase to full) while anyone is inside |
| Late | the last one hurries (walk 1.6 ×, a small hop at the step) |
| Inside | not drawn (no interior): a song is shown by Notes rising from the door and the windows, and the door stays open |
| Outside (the kid) | 1 service in 2: a kid comes out alone after 6 s, sits on the step, then plays by the door (a hop game, B2); a parent comes out, takes the kid's hand and both go back in |
| End beat | the door: people come out in a stream (0.3 s apart), stand about at the forecourt in small groups and chat (B7) for 10–20 s, then go |
| 3-s read | "people going into the church; a kid slipping out" |
| Cheat | **"Church: service now"** |

### B83.c A ritual at the church (the feast, the offering, the berrying and the woodpile, in a town with a church)
The rituals keep their beats (B72–B75, built); what changes is **where they start and end**:
| Ritual | At the church |
|---|---|
| The feast (B74) | the long table stands on the forecourt, its long side to the camera, the dressed door behind it. **#986 (B93, owner 2026-12-13, reversing 2026-12-12's Q2): the long table is carried out for the feast and the pot supper and put away after, in a village and a town alike; where the supper table has its place (B93.0) the setting up below carries it there (from the church, or with no church yet from the nearest barn or house), and the putting away is this setting up backwards (`ChurchScenes.TableAway`, clip `986-table-away`).** Its beats unchanged, plus **setting up** before beat 1: four grown-ups carry the table out in two halves (B27's pair carry), set them end to end (`Squash`, `hit`), and the benches after (one doll each); the kids carry the bowls. After the song: **dancing outside** (the ring dance, `RingBeat`, on the forecourt, 8 s) while two clear the table |
| The offering (B75) | starts at the church: B83.b's going in (short: 6 s), then the priest comes out first with the basket and the town walks behind to the Keeper's tree (as built) |
| The berrying, the woodpile | as built; their end at the long table (when the town keeps the feast) is at the church's table |
| Waiting outside | while the first ones are inside, those who came late or have small kids **wait outside**: they stand in a loose row by the door (0.1 u apart), shift their weight (P6 out of step), a baby on a hip, a kid swinging on a parent's hand; they go in at the next stream, or the ones inside come out to them |
| 3-s read | "a big day at the church: the door dressed, tables out front, people dancing in front of it" |
| Cheats | **"Ritual at the church now"** (the box's own ritual), plus the existing "Play {ritual} now", which use the church when one stands |

### B83.d A wedding at the church
*The guests wait in two lines at the door; the pair go in; they come out together, petals fly, everyone dances outside.*
| Beat | What | Time |
|---|---|---|
| 1 Waiting | the guests stand in two rows from the door, a path between them (0.15 u wide); the kids at the front | 6 s |
| 2 In | the pair walk the path together and go in, the priest before them; the guests follow (B83.b's going in) | 6 s |
| 3 Inside | Notes from the door; two kids outside peek round the door frame | 4 s |
| 4 Out | the pair come out first, hand in hand (B7's hold); the guests are back in their rows and throw petals (the wedding's existing petal throw) | 4 s |
| 5 Dance | the ring dance on the forecourt with the pair in the middle (`RingBeat`, the wedding plan's own) | 8 s |
| | Uses the wedding's existing plan and beats; only the place and beats 1–3 are new. Cheat: **"Wedding at the church now"** |

### B83.e The square in use
- The everyday evening (sit, chat, the teller's ring, supper) moves from the market's door to the square, round the statue's
  clear ring; the kids' games use the paving; on warm evenings the grass edge (B83.0).
- The statue's own uses (B81.3) stand; nothing new is added to it.
- Cheat: **"Square: next size"** (the town's paving to the grown size and back), **"Gather: show the spot"** (draws the spot each
  gathering kind picks today, for the tester).

### B83.f Tests (when built)
- Plan: the gather spot by era and buildings (camp fire, village green, town square, the church's forecourt for rituals and
  weddings when a church stands, the square as the fallback); never the market's door in a town; never inside a lot; the grass
  edge only in spring and summer and about 1 evening in 3.
- Layout: the grown square's paving never covers a lot, yard, path edge or the statue's clear ring; no building moves.
- The church day: the garland and bunting stand outside every footprint; the long table and the dance ring on the forecourt are
  clear of lots (as `DanceClearTests`); the dressing comes down the next morning.
- Beats: P1 (hands at the door frame at the garland's `hit`), P2, P5, P8. Clips (AnimLab): the dressing, the service with the
  kid, the feast at the church (set up, eat, dance), the wedding at the church, an evening on the square.

---

## B84. The market plaza: the stalls get their own square, and the people shop (#862, 2026-12-01)

**Status: signed off by the owner 2026-12-01.** Every number is [est]. The owner's call (decisions.md 2026-12-01, #862): *"the
stalls get their own plaza, and the people shop there (browse, buy, carry the goods home, kids hang about)."*

### The one thing, in a sentence
In a town the stalls leave the green for a small plaza of their own beside the market hall; in the mornings people come with
baskets, look along the stalls, buy something, and carry it home, while kids hang about the fruit stall.

### What is there today (code, `dev` at 4b994d0)
- The **market hall** is a lot (village era, pop 15), placed off the green's rim (`Encyclopedia.cs:113`).
- The **stalls** are 3 view-only pieces (`View/SimLayout.cs:594`, `TownStalls = 3`) on an arc of the green's rim, in a town; their
  goods follow the stock (`View/StallProps.cs`, `Sim/TownStalls.cs`). They are recomputed on every layout build, not saved.
- The **shops** (town, up to 3) are lots built into the green's rim, facing the centre (`Placer.cs:91-100`, #114).
- **Shopping:** rest days only, half the homes, 11.5 h, a basket, a ring round the market's door (`Day.cs:932`,
  `PeopleView.cs:1433`). No buying, no carrying home, no kids. Two stallholders per market mind the stalls (`MindStall`).

### B84.0 The plaza (rules, not a beat)
| | |
|---|---|
| What | **an open lot of its own**, `LotKind.Plaza` (added at the end of the enum, as the saves need), about **0.7 × 0.6 u**, packed earth with a cobbled middle (the square's `Cobble` clearing, smaller). *Look changed 2026-12-02 (owner, decisions.md, #861 step 3): earth while it's a village market; paved once it's a town — the plaza is drawn only in a town, so it is paved all over like the squares (no earth floor, no dirt fringe), the stalls on the paving* |
| When | in a town, the first time the market hall stands and the box is a town (the stalls appear then today); one per box |
| Where | **beside the market hall's door**, the hall on one side of it; **off the green** (green distance 0.6–1.2 u, never on green cells), on a path, on flat ground (slope ≤ 0.3), kept off the wood (as #865); placed through `Placer` like any lot, so homes and fields go round it |
| The stalls | **3 to 5** stalls (3 as now, +1 at pop 34 and +1 at pop 46 [est]) on three sides of the plaza, counters facing in; the fourth side open to the path. They stay view pieces built from the plaza lot (so nothing new is saved for them); their goods follow the stock as now. **Capped at what fits the plaza (owner, 2026-12-03; no bigger plaza):** the population's count only while every counter stands inside the plaza with a person's width (0.1 u) between any two, at least 1 (`TownStalls.PlazaStalls(pop, w, d)`): a full 0.72 x 0.62 plaza holds 4 (the back row flush with the back edge), a shrunk 0.61 x 0.53 one (every town in seeds 1, 7, 11, 23) 2, one on each side wall. Keepers past the last counter mind the market hall's own stall |
| The green | from the plaza's day on, **no stalls on the green**: the square is the town's gathering place (B83) |
| The shops | new shops prefer to face the plaza (`nearKinds` Plaza) instead of the green's rim; the green's rim is no longer offered to shops. Shops already built stay where they are |
| Old saves | lots are saved and never re-placed, so: a town that loads with a market hall and no plaza **gets its plaza once on load** (a settle migration, `SettleState.Version` 1 → 2), placed by the same rule on free ground; its stalls move there at once (they are view pieces). If no ground fits, the stalls stay on the green's rim as today and the planner shops there. Nothing already built moves |

### B84.1 Who shops, and when (rules)
- **Mornings, any day:** one grown-up of about one home in three goes each morning (9–12 h) [est], so a town of 30 shows 2–4
  shoppers at a time. The rest day keeps its bigger trip (half the homes, 11.5 h) and adds the kids (B84.e).
- A shopper leaves with an empty basket and **comes home with goods** (B84.d); what they buy matches a stall's stock (produce,
  pots, bread when a bakery stands). An empty stall: they look, shrug, go to the next.
- The work still gets done (D rule): shopping is free time.
- The stallholders (2 per market, as now; 1 more per extra stall) set out the goods at 8 h and pack up at 16 h.

### B84.a Setting out (morning, the stallholder)
| | |
|---|---|
| Beats | the stallholder carries a crate (`Goods`) from the hall to the stall (walk), sets it on the counter (`Squash`), lifts the goods out one by one onto the counter (3 lifts, arm x 90 → 60, each a goods dot `Pop`s onto the counter), stands behind the counter, hands on it |
| End of day | the same backwards at 16 h: the goods back into the crate, the crate to the hall; the counter left bare |
| 3-s read | "a stallholder setting out their stall" |

### B84.b Browsing
*A shopper walks along the stalls, stops, picks something up, looks at it, puts it back.*
| | |
|---|---|
| Beats | the shopper walks the stalls slowly (walk 0.7 ×), stops at a counter (0.12 u in front), leans in (lean 20, 0.4 s), picks one item up (a goods dot into the hand, `Pop`) and holds it up to look (arm x 120, 1 s; head tilt), then puts it back (`Squash`) and moves on; 1 or 2 stalls of this |
| The stallholder | leans toward the shopper as they stop (lean 15), and spreads a hand over the goods (arm z ∓60, 0.6 s) |
| 3-s read | "someone looking over the goods at a stall" |

### B84.c Buying
| Beat | What | Time |
|---|---|---|
| 1 Point | at the chosen stall the shopper points at the goods (arm x 90) | 0.6 s |
| 2 Hand over | the stallholder lifts it and hands it across the counter (B7.b's hand-over, the goods dot moves hand to hand) | 1 s |
| 3 Pay | the shopper puts a small coin on the counter (a tiny gold dot `Pop`s onto it, `hit`); the stallholder sweeps it in (arm z, 0.4 s) | 1 s |
| 4 Into the basket | the goods go into the basket (`Squash`; the basket gets a dot, B5's basket dots) | 0.5 s |
| 5 A nod each | both nod (B30.d's nod), the shopper turns away | 0.6 s |
| | **Haggling** (exists, the merchant's `Haggle`): 1 buy in 4 has a short back-and-forth first: two head jabs each, the shopper's hand up flat, the stallholder's arms out, then the nod. Cheat: **"A buy at the stalls now"** |

### B84.d Carrying it home
| | |
|---|---|
| Beats | the shopper walks home with the **full basket** on the arm (the basket held lower, a heavier walk: bob × 0.8); bread sticks out of the basket when bought; flour (from the bakery's stall) as a `Sack` on the shoulder; at the home door they go in and the goods are gone from the basket |
| 1 trip in 3 | they meet someone on the way and stop to show what they bought (lift the basket, x 100, 1 s; the other leans in and nods) |
| 3-s read | "someone carrying their shopping home" |

### B84.e The kids hang about
*Kids loiter by the fruit stall; one reaches for an apple and is shooed off, or given one.*
| | |
|---|---|
| Who · when | 2–3 kids, mornings when they are free and on the rest day; at the plaza at most one group |
| Beats | they wander in, sit on the plaza's edge or a crate (sit, legs dangling), watch the buying (heads turning with the hand-overs); one sneaks to the produce stall and reaches (arm x 100, slow); **1 in 2** the stallholder **shoos** them (B17.b's shoo, the kid runs back laughing); **1 in 2** the stallholder holds out one piece and the kid takes it and runs back to the others to share it (B7.b) |
| Also | they chase each other round the stalls (B2's tag, kept on the plaza) or play under the counters (B54.s's under-the-table) |
| 3-s read | "kids hanging round the market stalls" |
| Cheat | **"Kids at the stalls now"** |

### B84.f Cheats, tests, the people-and-things row
- Cheats (one block "Market plaza (#862)" in `View/SliceDebugPanel.cs`, tagged `// #862`): **"Plaza now"** (place it on this
  town), **"Shoppers now"** (3 shoppers browse, buy and carry home), **"A buy at the stalls now"**, **"Kids at the stalls now"**,
  **"Stalls: set out / pack up"**; the existing "Stalls" stock cycle stays.
- Tests: the plaza is never on the green, never on a lot or yard, on a path, flat; one per box; it comes with the town's market;
  an old town save gets one plaza once and nothing else moves; the stalls stand round the plaza with the counters facing in and
  no stall on the green afterwards; no new shop takes the green's rim; shoppers only in the morning or on the rest day; every
  buy ends at the shopper's home with the basket emptied; the kids' reach never takes from an empty stall. Clips (AnimLab): a
  morning at the plaza (set out, browse, buy, carry home), the kids at the fruit stall (both endings).
- people-and-things.md: a **Market plaza** row (W set out, mind the stall, haggle, pack up · L browse, buy, carry home, show the
  shopping, kids loiter, beg a fruit, tag round the stalls).

---

## B85. House upgrades: the material pile, the roofing beat, the first new roof of each era (#897, 2026-12-04)

**Status (2026-12-09): the 8 AnimLab renders signed off by the owner 2026-12-09 (all Good); L.b and L.c skipped. Earlier: spec approved by the owner 2026-12-04; the 8 AnimBench clips approved 2026-12-04 (`Tools/AnimBench/clips/897-*`,
the beats in `View/Beats/HouseUpgradeScenes*.cs`). The Editor phase (the rafter layer and dark inside on the house meshes, CampLife
wiring, cheats, one AnimLab render per clip) is on branch `vs/897-editor`.** Every number is [est] until the AnimLab render.
**2026-12-08: built in the game** (`View/CampLife.HouseUpgrade.cs`): the pile by the door, the five beats through `HouseUpgradeScenes.*`
(gates B85.0; S.a/S.b through `HeldMomentLean`), the done mark completes the look once, the off-camera trace until dusk, L.a with a short
drawn fence (the clip's) [est: owner call]. Not built: L.b (a neighbour brings a bundle) and L.c (kids on the pile): no approved clip.
Set C's hander brushes ~0.17 u off the low turf wall (limit 0.11, vertical: the panel target is low): left as is, owner call. The AnimLab
renders wait for the owner's sign-off before the merge.
Original status: spec only, waits for the owner's sign-off; every number [est] until AnimBench and
AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab render per
approved clip → merge. Sources: decisions.md 2026-12-04 ("The upgrade is watched: materials pile by the door first, then a short
roofing beat ...; the first upgrade of each era is a staged moment"; and "catch-ups (tent → hut) are ordinary beats with no card; each
era's staged first is the first house to get the era's second look"), research 24 §4.5 (A for every upgrade, C for the first of each
era), #853 (rare first), research 16 §4 (moments wait for the Keeper). The looks themselves are #894 (set A) and #895 (set C), drawn
from `F:/GameDev-media/686-houses/houses.py`.

### The one thing, in a sentence
When a house's turn comes, a pile of its new roof stands by its door; then one person hands the material up a ladder, another puts
the new roof on in three strips from the eave up, a brush pass gives the walls their new colour, and the household comes out to look.
The first new roof of each era is done by the neighbours, passing the bundles hand to hand.

### B85.0 The sim it reads (merged in #893, `Sim/Settle/Settlement.HouseLooks.cs`; rules, not a beat)
| | |
|---|---|
| **Who is next** | `Settlement.LookPending` (a `Lot`, or null): one home at a time, the one nearest the green. `LookPendingSince` is the month it became pending. `NextLookOf(lot, out era, out look)` says what it becomes; `IsCatchUp(lot)` says it is behind the box's era (its next look is the era's **first** look: tent → hut, hut → town house); `LookPendingIsEraFirst` says it will be the **first second look of the era** (the staged first; never a catch-up) |
| **When the view finishes it** | the beat's done beat calls `CompletePendingLook()`: the lot takes its look, and the era's first writes its chronicle line (`SimCore.HouseLookLine`). Until then the house is drawn in its **old** look with the beat's strips and wall panels laid over it as view overlays, so the swap at the end has no pop |
| **When nobody watched** | the month step completes it off-camera: a catch-up after **2 game months** (`CatchUpPendingMaxMonths`; about **10 real minutes**, one game year being one real hour), a second look after **9 game months** (`PendingMaxMonths`; about **45 real minutes**). Catch-ups come one every 3 game months (15 real minutes) after an era change, centre first; second looks at most one a game year (one an hour) |
| **Which beat** | by the step the lot takes (table B85.1): a second look in the village or town → **R.a**; a camp tent's second look → **R.c**; a catch-up camp → village → **R.b**; a catch-up village → town → **R.d**. If `LookPendingIsEraFirst`: the staged first, **S.a** (village, town) or **S.b** (camp) |
| **When it may play** | daylight (view hours 8 to 16), no rain or snow, not during a meal, sleep, a held moment, a ritual or a choice (D, "The work still gets done"), and **only while the house is on screen** with its door side toward the camera (the HomeMend rule, `dot(front, toCam) ≥ −0.2`). The ordinary beats never move the camera: they are life, seen if the Keeper is looking there. The staged firsts are held moments and take the camera (B85.3) |
| **Who** | the household's grown-ups first (`settle.homes` head and partner); else the nearest free grown-ups (`VGrown`, as HomeMend). Needs two (R.c needs one). If they are not free, it waits for the next free block; the sim's own wait is the backstop |

### B85.1 The material pile (by the door while the house is pending)
**Where:** on the ground beside the door, on the side the ladder will go (the camera-facing long side), 0.06 u off the wall and 0.08 u
to the side of the door frame, never across the door or on a path cell (the `Life/RackSites.cs` rule). If that spot is a path, the
other side of the door. **Size:** about 0.1 × 0.08 u, 0.05–0.07 u high (25–30 px on the phone), built in code from flat-colour boxes
and prisms. The ladder lies along its top from the start (it is the ladder of the beat).

**How it appears:** it is state, not an event, so it shows the same whether the player watched or not (offline-safe; research 24 §4.5).
The view draws it whenever `LookPending` is the lot, sized by how long it has waited: **two items** at first, **a third** once a third
of the wait has passed, **full** (four items) at two thirds. The middle step is where a neighbour brings a bundle if anyone is watching
(B85.6 L.b); unwatched, the item just stands there. If the lot becomes pending while on screen, the first two items `Pop` on one after
the other (0.3 s apart), no carry (a carry per house would be too much for a thing that comes every 15 minutes in a catch-up wave).
It shrinks by one item per roof strip during the beat and is gone at `CompletePendingLook`. View only: nothing saved beyond `LookPending`.

| Step (era · set) | Kind | Pile | Strip colours (old → new) | Wall pass | Ladder |
|---|---|---|---|---|---|
| Camp, tent a → b (A and C) | second look; the camp's first is S.b | a pot of ochre (R `Pot`, tinted), a rolled pelt (R `Pelt`), a short hurdle (N, 0.1 × 0.06 u) | no roof (the band) | R.c's band round the tent, ochre | none |
| Camp → village, A (tent → wattle hut) | catch-up, R.b | woven hurdle panels (N, 2 leaning) + straw bundles (R `Bundle`, `ThatchOld`) | none → old thatch | daub slapped on, ochre-brown | short 0.18 (2 rungs) |
| Camp → village, C (tent → turf hut) | catch-up, R.b | turf squares stacked (R+ `Block`, green top, loam sides) + 2 poles (R `Pole`) | none → turf (`GrassB`) | turf laid in three courses | short (1 rung) |
| Village a → b, A (wattle hut → timber frame) | second look; S.a if the era's first | **straw bundles**, fresh gold (`Thatch`), tied with a dark band | `ThatchOld` → `Thatch` | limewash brush, daub → pale plaster | the B54.p ladder drawn to the eave (0.3 u, 4 rungs) |
| Village a → b, C (turf hut → plank longhouse) | second look; S.a if the era's first | **shingles in tied stacks** (R+ `Block`, thin, `Shingle`) + 2 planks | turf → `Shingle` | tar brush, turf-brown → `Tar` planks | the same (0.24 u, 3 rungs) |
| Village → town, A (hut or frame → jettied house) | catch-up, R.d | **tiles in stacks** (`Terracotta`) + 2 squared timbers (R `Log`) | thatch → `Terracotta` | limewash | **tall** 0.52 u (N, 7 rungs) |
| Village → town, C (→ red board house) | catch-up, R.d | **tiles in stacks** + a pot of red (`FaluRed`) | turf or shingle → `Terracotta` | red paint, white trims | tall |
| Town a → b, A (jettied → stone and slate) | second look; S.a if the era's first | **slates in stacks** (`Slate`) + 2 dressed stones (R+ `Block`, `RockLight`) | `Terracotta` → `Slate` | the ground floor tapped into stone (`Hammer`, grey `Chips`), three panels | tall |
| Town a → b, C (red boards → ochre boards on stone) | second look; S.a if the era's first | **slates in stacks** + a pot of ochre | `Terracotta` → `Slate` | ochre brush on the upper floor | tall |

Value contrast old → new is what reads on the phone: dark old thatch to fresh gold, green turf to grey shingle, orange tile to grey
slate, brown daub to pale limewash. Each pair is checked on the AnimLab shot at 750 × 1334.

### B85.2 The ordinary beats (life; no camera move, no caption, no card)

#### R.a The roofing beat (a second look in the village or town; also the base of R.b and R.d) · ~33 s
Cast: the **roofer** (the household head, else the first free grown-up) and the **hander** (the second). Where: the camera-facing
long side; the ladder at the eave 0.12 u to the side of the door, the pile at its foot.

| # | Time | Beats | Reuse |
|---|---|---|---|
| 1 The ladder | 0–3.5 s (town 0–5 s) | the hander walks to the pile, lifts the ladder off it (`FiddleHandsPose` 0.7 s, lean 20) and swings it up against the eave (the ladder rotates 70° → 0° over 0.5 s, `Back` 0.3 s, a `Dust` at its foot). The roofer climbs, 0.25 s a rung (`VillageGeo.RungUp` per rung, HomeMend's climb with both arms x 120), and at the top steps sideways onto the slope (0.4 s, a small `Bounce`) | R HomeMend's set-up and climb; R+ the B54.p ladder drawn at the eave's height + 0.04 (village 0.16–0.34 u) |
| 2 Strip 1, the eave | 3.5–9.5 s | **hander:** at the pile, lean 30 and lift an item (0.8 s, it `Pop`s from the pile to the shoulder, `PropSlot.Shoulder`), climb two rungs (0.7 s), **hand it up** (arms x 160, 0.4 s → the item jumps to the roofer's hands, `Pop`; B7.b's hand-off, upward). **roofer** (N `RoofStand`, below): takes it (arms x 150 → 60, 0.4 s), lays it (lean +20, arms push out 0.04 u, 0.5 s, `Jolt`), **three taps** (`Hammer`, arm x 110 → 145, 0.6 s each, `Chips` in the new material's colour) → `hit` on the third: **the strip swaps**: the old band goes in a puff of `Chips` in the old colour and the new band `Pop`s (scale 0.9 → 1.06 → 1, `Back` 0.35 s). The hander climbs down during the taps | R HomeMend's taps, B7.b, `Bundle`, `Pop`, `Chips`. N `RoofStand`, the hand-up, the strip swap |
| 3 Strip 2, the middle | 9.5–15.5 s | the roofer shuffles up the slope to the next band (two small steps, 0.5 s, up by a third of the slope's rise); the same hand-up, lay, taps, swap | as 2 |
| 4 Strip 3, the ridge | 15.5–21.5 s | the same; the ridge roll or ridge tiles come with the third strip. The roofer never stands on the ridge: the last band is worked from just under it, arms up (x 150) | as 2 |
| 5 Down | 21.5–24 s | the roofer shuffles down to the eave and climbs down (0.2 s a rung); **the ladder stays leaning** (taken away at dusk, unseen: the same as the offline trace) | R the climb, reversed |
| 6 The walls | 24–29 s | the hander takes the bucket (R `Bucket`) and the brush (R+ `Broom` at 0.6 length: a limewash brush) from the pile, dips (arm x 40, 0.4 s, `Droplets`), and brushes the camera-facing wall in **three vertical panels**, left to right: up and down twice per panel (arm x 90 → 150 → 90, 1.2 s), a side step of 0.06 u between panels; each panel's colour wipes top to bottom behind the brush (0.6 s, two `Droplets` in the new colour). The far walls change with the third panel. Town A (stone): the roofer taps the ground floor instead (three panels, `Hammer` 2 taps each, grey `Chips`, the stones `Pop` in) while the hander brushes the upper floor. Otherwise the roofer stands back 0.15 u and watches (`HipsPose`) | R `Bucket`, `Droplets`, `HipsPose`, `Hammer`, `Chips`. N the brush loop, the panel wipe |
| 7 Done | 29–33 s | **`CompletePendingLook()`**: the rest of the new look comes in at once under a low `Dust` puff at the base (0.4 s): footing, frame posts, chimney, windows, door, yard bits (bench, barrel). The household members at home (up to 3, kids too) come out of the door one by one (0.5 s apart), step 0.15 u out, **look up** at the roof (`LookUp` 1.2 s); one nods (`NodPose`) at the roofer, who nods back. All go back to their day | R `LookUp`, `NodPose`, the door walk |

**N `RoofStand`** (the one new pose; AnimBench first): feet at the roof's height under the doll (`offset.y` = the roof surface there,
from the look's eave and ridge heights: village 0.2–0.45 u, town 0.48–0.7 u); lean **+12 into the slope**, squash 0.9 (bent knees read
as a crouch), the near arm down on the roof (x 40) when not working, the body square to the slope's fall line. It stands on the
camera-facing slope, 0.08 u in from the gable on the ladder's side, so the roofer is never hidden behind the ridge. **New look work
(with #894/#895):** `Pieces` draws each roof in **three height bands** (eave, middle, ridge), so the view can show the old roof above the
line and the new one below it (the strips are the new roof's own bands, not a separate mesh); the walls likewise in three vertical
panels for the wipe. Both roof slopes swap together (the far one is not seen).

**The taps, head first (owner 2026-12-04, with the hammer-grip fix):** a hammer held head first reaches ~0.2 u, and on a 50–62° slope
the surface up the fall line is out of reach. So the roofer lays and taps **beside them**: turned across the slope toward the roof's
middle, on the level line of their band, 0.2 u off and 21° to the right-arm side (`RoofGeo.TapReach`/`TapSide`, `CampPose.StrikeStand`);
between strips they face up the slope again. R.d's timbers are tapped on the front wall 0.17 u beside the ladder at the new wall plate;
town A's stone taps stand a hammer's reach off the panel (`StakeReach`). AnimBench's `headFirst` and `hitNear` pass on every tap.

**How it reads on a phone:** a doll up a ladder handing something up, a doll crouched on the roof tapping, and the roof's colour
climbing in three steps from the eave. The colour steps are the read (each band 40–60 px wide); the taps and the hand-up are the motion.
Then the wall turns pale behind a brush.

#### R.b Tent to hut (catch-up camp → village) · ~31 s
The same pair. The tent has no roof to swap, so the hut goes up where it stood.

| # | Time | Beats | Reuse |
|---|---|---|---|
| 1 Tent down | 0–5 s | one pulls two pegs (crouch, squash 0.8, arm x 40 tug, `Jolt`, 0.6 s each); the hide slumps (the tent squashes to 0.15 of its height over 0.8 s, `Dust`); both crouch and roll it (arms x 50, 1 s), carry it to the pile and drop it (`Squash`): it is a rolled `Pelt` now | R+ the tent's raise (B40) reversed; R `Pelt`. N the slump |
| 2 Walls | 5–15 s | **A:** each carries a woven hurdle panel from the pile and stands it on the hut's line (lean 20, `Pop`), three panels round the camera side (the back walls come with the third); then both slap daub on (arm x 60 → 30, three slaps each, brown `Mud` flecks; the wall turns from wattle to daub in two halves). **C:** each carries a turf square and lays it (lean 30, `Squash`): the wall rises a third per course, three courses, `Grass` bits | R `Squash`, `Mud`, `Grass`. N the hurdle panel, the course rise |
| 3 The roof | 15–27 s | R.a's strips 1–3, 4 s each (the short ladder has one or two rungs, so the hand-up is quick); A: old-thatch bundles, C: turf squares (green `Grass` bits as the chips) | R R.a |
| 4 In | 27–31 s | **`CompletePendingLook()`** (the hut's door, smoke hole and woodpile come in under the `Dust` puff); the household's kids run in first through the new door (`Run`, gone), the grown-ups follow; the last turns at the door and looks at where the tent stood (`Look` 1 s) | R `Run`, `Look` |

No brush pass here (the daub and the turf are the walls).
AnimBench (2026-12-04): the work overlaps like a building site. The roofer stands the first wall part, the hander (nearer the pile) the
second and third; **A:** each slaps daub on the half they stood as soon as it stands. The roofer, free first, brings the ladder as the
last wall part stands and climbs; the hander hands up from **one rung** (the short ladder). Strips ~4.3 s each [est]; the done beat at
~34–36 s and the clip ~39–41 s, against the ~31 s above (the walks between the pile, the walls and the ladder take the rest).

#### R.c The painted band (a camp tent's second look) · ~14 s
One grown-up of the household. Dips the brush in the ochre pot (arm x 40, 0.4 s), walks round the camera side of the tent painting the
band in **three arcs** (arm x 90, a sideways sweep z ±40, 1.2 s each, a side step round the tent between them; each arc appears behind
the brush with ochre `Droplets`), hangs the rolled pelt over the door (arms x 150, `Pop`), stands the hurdle on the weather side (lift,
`Squash`, `Pop`), steps back and nods. `CompletePendingLook()` at the nod. A kid of the household, if near, dips a finger and adds a
dot to the band (arm x 70, 0.6 s, a dot `Pop`s; it stays, a view-only mark on that tent) [est]. Reuse: R+ R.a's brush loop, `NodPose`.
AnimBench (2026-12-04): the pelt lies between the last arc and the door, the hurdle just past the last arc, and the weather side is
at the tent's side (not behind it), so each walk is a step or two; the nod is a step back toward the camera. ~15 s from the dip to the
nod [est].
Note: the camp's second look needs the era to be 8 game years old (`EraYearsBeforeSecondLook`), so many boxes never see it.

#### R.d Up a storey (catch-up village → town) · ~44 s
The hut or longhouse becomes a two-storey town house, so the roof cannot just be swapped. The same pair, the **tall ladder** (N, 0.52 u).

| # | Time | Beats |
|---|---|---|
| 1 The ladder | 0–5 s | as R.a 1, the tall ladder (7 rungs) |
| 2 Old roof off | 5–10 s | the roofer pulls the old roof off **ridge to eave** in three bands (1.5 s each: arms x 150 → 60, a pull; the band goes in a puff of the old colour, an old bundle `Arc`s down onto the pile) |
| 3 The upper storey | 10–18 s | the hander hands up two squared timbers (R.a's hand-up with a `Log`); for each the roofer, standing on the top rungs, sets it (arms x 120, `Jolt`) and taps three times: first the corner posts `Pop` up, then the upper walls (plain wood) |
| 4 New roof | 18–36 s | R.a 2–4 at the new height (tiles) |
| 5 Walls, done | 36–44 s | R.a 6 (limewash for A; red with white trims for C), then R.a 7 |

Open question 2 asks whether this variant is worth its length.

#### The opened house: rafters over a dark inside (owner 2026-12-04, after the AnimBench clips)
The owner on the clips: they "look fine", but "when you remove the roof, or you show just the walls, you can see that the house behind
is empty". Chosen: **rafters + a dark inside**. An opened house reads as a building site, never an empty shell.

- **Under every roof** there are **rafters** (at the gable pitch, 5 across the length [est], from the eave's edge to the ridge) and
  **battens** (one across each of the three bands, plus the ridge beam). Under them, a **dark inside**: a dark ceiling at the wall plate
  (the boards of the floor above), dark fill under the roof (the far slope's underside, the gables' inner faces), and a dark **floor**
  with the walls' inner faces where there is no roof frame yet.
- **When they show** (`RoofPlan.Shell(t)` in `View/Beats/HouseUpgradeScenes.cs` says which, per moment; tests read it):
  - **R.d:** each old band pulled off (ridge first) leaves its rafters bare over the dark attic; the old rafters stay until the corner
    posts pop up (~4.5 s [est]: the skeleton reads), then the upper floor shows as dark boards at the old eave; the upper walls bring the
    new roof's bare rafters, which read ~4.5 s before the first strip covers them.
  - **R.b:** while the walls rise, the dark floor and the walls' inner faces; from the third wall part, the bare rafters over a dark
    attic, ~4 s before the roofer climbs on and the strips cover them.
  - **R.a, S.a (and R.b, R.d):** a strip swaps in place, so the roof is never open, except under a strip while it **pops in** (scale
    0.9 → 1.06 → 1, `Back` 0.35 s): its band's rafters and the dark inside show in the gap.
  - Never through a finished roof or wall.
- **What the game's house meshes must provide (Editor phase):** each look's `Pieces` builder gives every roof a **rafter layer** (rafters +
  battens per height band, under the band's own mesh) and a **dark interior** (ceiling at the wall plate, the dark fill under the roof, a
  floor), both hidden by default. **`CampLife` shows them from `RoofPlan.Shell`** when strips are off or not yet on (and under a popping
  strip), and hides them again when the roof is whole. #894/#895's builders (`View/PiecesHouseLooks.cs`, `View/PiecesHouseSetC.cs`, on
  the combined branch `vs/894-895-houses`) **don't have them yet**: they need the two layers before the Editor phase of #897.
- **AnimBench** draws the same from the house's `rafters` / `inside` / `popBand` channels (`render.py`, the `house` kind), from those
  channels alone.

### B85.3 The staged first: the first new roof of each era (rare first, #853)
`LookPendingIsEraFirst`: the first home of the era to take its **second** look (the first new roof; it stands by the green, since the
nearest home goes first). Once per era per box, so at most three times in a box's life (camp, village, town). **A held moment**, staged
by CampLife as a `CampScene` like B81 and B82: the director plays it ahead of common moments (#853: a first beats a wedding), and it
takes the #783 lean (`HeldMomentLean.BeginScene`) toward the house's camera side, so the line, the ladder and the door all show. If the
Keeper is away it waits like any held moment, up to the sim's 9-month wait (open question 4); on return it is the **welcome moment**.

#### S.a The first new roof (village and town) · ~52 s
Cast: the **roofer** and the **hander**, two neighbours, the best-fit free grown-ups (a woodcutter or builder first) [est]; up to **6
neighbours** in the line; up to **3 kids** with small bundles; **the eldest** free grown-up beside the line; **the household**, who do
not work: if at home they are inside, if out at work they walk home for the end (open question 1). Where: the first's pile is
**bigger** (6–8 items) and stands 0.6–0.8 u out from the door toward the green, on open ground, so the line has room; the ladder as R.a.

| # | Time | Beats | Reuse |
|---|---|---|---|
| 1 Gather | 0–7 s | the neighbours come from where they are, 1–2 s apart; the hander sets the ladder and the roofer climbs (R.a 1); the neighbours stand in **a zigzag line** from the pile to the ladder's foot, 0.15 u apart, every other one 0.03 u to the side (B73 2); the kids stand at the pile; the eldest at the line's head | R B73's line (`MomentStagePlan.Woodpile` spacing) |
| 2 Pass it along | 7–31 s | **B73's `PassLog` with the pile's items instead of logs**: each passer turns to the giver (yaw −70°, arms x 80, 0.25 s), takes it (`Pop`), swings to the next (yaw +70°, 0.3 s) → `hit`; 0.65 s a hop, a new item every 1.2 s, so the arms go in a wave. The hander, two rungs up, takes each from the last in line and hands it up (R.a 2). The roofer lays and taps; **a strip swaps every 8 s** (eave, middle, ridge). **The kids** run the small ones (the item at 0.6 scale) from the pile to the ladder's foot one at a time (`Run`, set down with `Squash`, run back); 1 time in 2 by hash, one drops it and it bursts in a puff of straw (a clatter of `Chips` for slates), the kid jumps back with arms up and the next passer laughs (B73 7, `Laugh` 0.6 s). **The eldest** points up at each new strip as it pops (`PointPose` raised to x 150, 0.8 s) and nods | R `PassLog`, B73 6–7, `Run`, `Laugh`, `PointPose`, `NodPose`; R.a's hand-up and strips |
| 3 The walls | 31–38 s | the roofer comes down (R.a 5); **two** brush the wall now (the hander and the first in line), from the middle outward, one panel each, then the last together (R.a 6, 2.3 s a panel). The line breaks into **a half ring on the camera side**, 0.3–0.5 u from the wall | R R.a 6 |
| 4 Done | 38–42 s | **`CompletePendingLook()`** (the rest of the look in under the `Dust` puff; the chronicle line is written now). Everyone steps back 0.05 u and **looks up** (`LookUp` 1.5 s, one after another 0.2 s apart, not all at once) | R `LookUp` |
| 5 The household comes out | 42–52 s | the household come out of the door one by one (0.6 s apart: the head, the partner, the old one, the kids; if they were out, they walk in from the street and stop at the door), step out 0.2 u, turn and look up at the roof (`LookUp` 1.5 s). The head turns to the neighbours and **claps once**; everyone claps (B2.e's end clap, `Clap` 1 s). A kid of the house runs once round the house (`Run`, 3 s) while the neighbours drift back to their day, one patting the roofer on the back (arm x 90, 0.4 s). **Caption** here (B85.4) | R `Clap`, `Run`, B2.e |

**How it reads on a phone:** a zigzag row of six dolls with things moving down it in a wave to a ladder, kids running beside it, the
roof's colour climbing in three steps, then a family coming out of a door and everyone clapping. The line is the read (it is the B73
log line); the roof steps are the payoff.

#### S.b The first painted band (camp) · ~24 s
R.c played as a held moment, with everyone free (at most 8) in a half ring on the camera side. The household paints the three arcs;
**every kid of the camp** comes up in turn and dabs a dot on the band (arm x 70, 0.6 s, a dot `Pop`s; at most 4); the eldest hangs the
pelt over the door; everyone claps (B2.e's end clap). `CompletePendingLook()` at the clap, then the caption. This matches the merged
camp line ("painted a band round their tent, and everyone came to look").

### B85.4 Words (the chronicle line; writing-events.md)
Told once, on one surface: **watched**, it is the held moment's caption at S.a 5 or S.b's clap, and the History line; **away**
(completed off-camera after the wait), the return card. Catch-ups and ordinary second looks have **no** line, card or bubble.

The merged line (`SimCore.HouseLookText`) is: *"{who}'s family put a new roof on their hut, and the neighbours came out to watch. It
was the first new roof in the village."* It says the neighbours watched; in S.a they do the work. Proposed instead [est]:

- Village, set A: *"The neighbours passed straw up to {who}'s roof, hand to hand. It was the first new roof in the village."* (19 words)
- Village, set C: the same with *"shingles"*; town: *"slates"* and *"in the town"*.
- No head alive: *"... up to the {family} family's roof ..."*, else *"... up to a family's roof ..."* (never "someone").
- Camp (S.b, unchanged): *"{who}'s family painted a band round their tent, and everyone came to look. It was the first in the camp."*

Checklist: names a person and a thing in this box (the roof, the straw); one picture (the hand-to-hand line); closed world; it says
"roof", so the era's word for a home (hut, house) never clashes; under 30 words; no dashes; British spelling. Gated on the state: a roof
that exists, in the material its set uses.

### B85.5 Offline, traces, and how many beats a visit
- **The pile is the promise.** A house pending while the Keeper is away shows its pile on return (B85.1).
- **On return:** the pending house (at most one: the sim keeps one at a time) plays its beat the next time it is on screen in daylight,
  dry, with free people. That is the **one roofing beat per visit** from the backlog. A staged first pending on return is the welcome
  moment instead.
- **Finished while away** (the sim's wait ran out): the house shows its new look, plus **a trace until the first dusk after the
  return**: **loose material on the ground** (3–5 flecks, 0.02 u, in the old roof's colour: straw, turf crumbs, tile chips) in a 0.2 u
  fan under the camera-facing eave, and **the ladder left leaning** at the eave. At dusk both go (unseen). Traces on at most **3
  houses**, the most recent changes [est]. Next morning a household grown-up **sweeps** the flecks at the door (the homes' existing
  sweep; no new clip).
- **Finished off-camera while the Keeper watches** (the house was off screen when its wait ran out): the same trace, no beat. If the
  house *is* on screen at that moment (say it rained all along), the view plays the trace only: the ladder `Pop`s in, leaning, the
  flecks fall in a `Dust` puff and the look swaps under the puff (0.4 s). Never a silent pop.
- **During a long watch:** a house that becomes pending while the Keeper watches plays its beat when it can (open question 3).

### B85.6 People use everything (the pile, the ladder, the beat)
| # | When · who · how often | Beats | Reuse | Cheat |
|---|---|---|---|---|
| L.a Kids watch from the fence | during any roofing beat (R.a–d; S.a has its own kids' line): 1–2 free kids within 1.5 u; **often** | they sit on the top rail of the nearest fence or hurdle within 0.6 u of the house (B58.k's sit), else on the ground 0.3 u off, never nearer the ladder than 0.25 u; they look up at the roofer (`LookUp`), and at each strip's pop **cheer** (arms up x 170, a bounce 0.03 u, 0.5 s); at the done beat they hop down and run off | R B58.k, `LookUp`, `Cheer` | **"Roofing: kids watch from the fence"** |
| L.b A neighbour brings a bundle | while a house is pending, at the pile's third-of-the-wait step, if the house is on screen; a free grown-up from the nearest other home; **sometimes** (else the item just appears) | walks over with one item on the shoulder (C3.d's bring), drops it on the pile (lean 30, `Squash`: the pile grows), and if someone of the household is at the door they stop and talk (B50.b's meet, 4 s, the laugh at the end) | R C3.d, B50.b | **"Roofing: a neighbour brings a bundle"** |
| L.c Kids on the pile | while a house is pending; a kid (3+), daylight, a grown-up within 0.6 u; **sometimes** | climbs onto the pile (+0.04 u, a wiggle roll ±8°, 0.5 s) and sits on it swinging the legs (`Sit`, 4–8 s); or two kids play king of the pile (one pushes the other off: a stumble back and a laugh, B2.c's tumble) | R `Sit`, B2.c | **"Roofing: kids on the pile"** |
| W The sweep | the morning after a beat or a trace | the household sweeps the flecks at the door (the homes' existing sweep) | R | with "Roofing: off-camera trace" |

Kids stay safe: never on the ladder or the roof, never under the eave being worked (chips fall there), 0.25 u from the ladder's foot.

### B85.7 Debug cheats (one block "House upgrades (#897)" in `View/SliceDebugPanel.cs`, tagged `// #897`, beside #893's cheats)
- **"Play the roofing beat"**: makes the home next in line pending (`Settlement.DebugPendingNow`, whatever its age and the pace), sets
  daylight and dry weather, ends busy moments (`HeldMomentStage.DebugEndPlaying`), moves the camera to the house (a Show-me fly-to) and
  plays its variant (R.a, R.b, R.c or R.d by B85.0). The result line names the house, its set and the step ("A: wattle hut → timber
  frame"). If it is the era's first, it plays S.a or S.b and says so.
- **"Stage the first upgrade"**: clears the era's first flag and makes the nearest home whose next look is the era's **second** look
  pending (finishing any waiting catch-ups first), then plays S.a (S.b in a camp). Needs a small sim debug, `Settlement.DebugStageEraFirst()`
  (clear the era's bit in `lookFirstEras`; pick the nearest home in the era's first look). Press again: it replays on the next house.
- **"Roofing: material pile now"**: `DebugPendingNow` only, the pile at its full size (to judge it).
- **"Roofing: tent to hut"**, **"Roofing: up a storey"**: jump to a box where that catch-up is next (a fresh village with tents left; a
  fresh town with huts left: the era moves on, the homes keep their look) and play R.b or R.d.
- **"Roofing: off-camera trace"**: completes the pending house as if the Keeper were away (`CompletePendingLook` with no beat) and
  leaves the trace (B85.5).
- **"Roofing: kids watch from the fence"**, **"Roofing: a neighbour brings a bundle"**, **"Roofing: kids on the pile"**: B85.6.

### B85.8 Reuse, new, AnimBench, tests
- **Reused:** HomeMend's (B57.d) set-up, climb and taps; the B54.p ladder; `Hammer`, `Chips`, `Pop`, `Dust`, `Jolt`, `Squash`,
  `Droplets`, `Mud`, `Grass`; B7.b's hand-off; B73's line (`PassLog`), kids' line, fumble and laugh; C3.d's bring; B50.b; B58.k; B2.e's
  clap; `LookUp`, `NodPose`, `PointPose`, `HipsPose`, `Run`, `Sit`; the props `Bundle`, `Bucket`, `Broom`, `Pot`, `Pelt`, `Log`, `Pole`,
  `Block`; `HeldMomentLean` and the CampScene staging.
- **New:** the pose `RoofStand` and its shuffle; the hand-up (B7.b upward, arms x 160); the brush loop and the panel wipe; the tent
  slump; the hurdle panel and the turf course; the tall ladder (0.52 u) and the ladder drawn at any length; the pile (built in code per
  row of B85.1); `Pieces` roofs in three height bands and walls in three panels (with #894/#895); the rafter layer and the dark
  interior under every roof ("The opened house", B85.2; not in #894/#895's builders yet); the trace flecks.
- **AnimBench can show:** every doll's motion and timing (the climb as `offset.y`, `RoofStand` on a raised `offset.y`, the hand-up, the
  taps, the brush strokes, the line's wave, the kids' run, the household's look-up), the hand-offs as `arc` objects between hands, and
  the strips and items as plain objects with `showAt`/`hideAt`. **It lacks:** houses and roofs (no drawn kind: any other kind is a grey
  dot), the ladder, the roof slope (the ground is flat, so the roofer floats at its height), the wall wipe, the pile's look, the door.
  Proposed small extension (no game change): two drawn kinds in `render.py`, `house` (a box with a prism roof, state `strips` 0–3 and
  `wall` 0–3, in the old and new colours) and `ladder` (a lean and a length). Then the clips below read without the Editor; the real
  look is AnimLab's.
- **Clips (AnimBench, then one AnimLab render each):** `897-roofing-thatch` (R.a, set A village), `897-roofing-town` (R.a, tall ladder,
  the stone taps), `897-tent-to-hut` (R.b, A and C), `897-up-a-storey` (R.d), `897-camp-band` (R.c), `897-first-roof` (S.a: 6 neighbours,
  3 kids, the eldest, the household), `897-kids-fence` (L.a). Each asserts motion (the roofer's taps hit the roof band; the hand-up arcs
  land in the roofer's hands).
- **Tests (when built):** pure: the variant picker (era, set, `IsCatchUp`, `LookPendingIsEraFirst` → R.a/b/c/d or S.a/b, and the pile's
  items), the pile's size by `LookPendingSince`, the beat's order (strips eave to ridge, `CompletePendingLook` called once, at the done
  beat), R.a within 25–35 s. PlayMode: the cheat plays the beat and the house ends in its next look; the staged first writes one chronicle
  line, and a second staged first in the same era never plays; a house finished off-camera shows the trace until dusk; work minutes stay
  within 5 % (D).
- **Screenshot check:** at 750 × 1334: the pile by a hut's door; R.a mid strip 2 (two colours on one roof); S.a's line; the trace.

### B85.9 Open questions for the owner (answered by the owner 2026-12-04, all five as the starred option)

**Status: spec approved by the owner 2026-12-04 (★ for all five). The clips still need the owner's sign-off in the AnimLab review before merge.**

1. **Who roofs the first new roof?** ★ The neighbours (two on the ladder and roof, the rest in the line), and the household comes out
   (or comes home) at the end to see it: the surprise is the read. Or: the household roofs it and the neighbours pass the bundles.
2. **Into the town (a hut becomes a two-storey house):** ★ its own variant R.d (old roof off, the upper storey goes up, the new roof on;
   ~44 s, the change reads). Or: the ordinary R.a with the upper storey appearing under a dust puff at the start (~33 s, cheaper, but
   the house jumps).
3. **During a long watch:** ★ every house whose turn comes while the Keeper watches plays its beat, no closer than 10 real minutes
   apart [est] (a catch-up wave brings one every 15 minutes; second looks one an hour). Or: strictly one roofing beat per visit, the rest
   finish with the trace even while watched.
4. **The staged first while the Keeper is away:** ★ keep the merged wait (9 game months, about 45 real minutes), then it finishes
   off-camera and the return card tells it. Or: hold it longer for the Keeper (the era's other new roofs wait behind it, since one house
   waits at a time).
5. **The chronicle line:** ★ the new wording in B85.4 ("The neighbours passed straw up to {who}'s roof, hand to hand. It was the first
   new roof in the village."), which matches S.a. Or: keep the merged line ("... and the neighbours came out to watch ...").

**Not in this spec (to stay small):** the meal outside the house after the first (research 24 C; a later row), the time-lapse showing a
beat, new roofs for the taverns and shared buildings, sound (none: every beat reads with the sound off).

## B86. People use the house pieces: tavern seats, the ale stake, barrels, the home woodpile, the hurdle, the mead hall porch, the inn gallery (#894, #895 follow-up, 2026-12-04)

**Status:** clips approved by the owner 2026-12-04 (all 8). Next: Editor build, then AnimLab.

**Status: spec only, waits for the owner's sign-off.** Nothing is built and no clip exists; every number is [est] until AnimBench and
AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab render per
approved clip → merge. Sources: the owner's ask (2026-12-04: specs for how people use the new house pieces); CLAUDE.md "People use
everything"; the people-and-things rows marked **needs animation** / **gap** for #894 and #895 (on `vs/894-895-houses`); the pieces as
drawn on that branch (`View/PiecesHouseLooks.cs`, `View/PiecesHouseSetC.cs`, head `9c8809f1`); decisions 2026-12-04 (hammer strikes
land head first); "seen, not read" (2026-11-06: literal, cute, watched live).

### The one thing, in a sentence
In the evening the drinkers fill the tavern's bench with a cup each and a kid swings their legs on its end; when a brew is ready the
keeper hangs a fresh green bush on the ale stake and people turn in at the door; by day the homes fetch wood from their pile and mend
their hurdle; in the town people lean on the inn's gallery rail and wave down to a friend.

### B86.0 Where the pieces stand (as drawn; box units at the fit cap k = 0.85, a smaller lot draws them smaller)
The front is the door side (the lot's −z). Distances are from the lot's middle along the front (− left, + right) and out from the wall.

| Piece | Set · era | Where | Size, height | Spots it gives |
|---|---|---|---|---|
| **Tavern bench** | A village hall and A town inn | along the front wall **under the left window**, 0.03 u out (village x −0.17, town x −0.145); the door is just right of the middle | 0.17 u long, seat 0.038 u high | 2 seats, 0.07 u apart (B74's spacing) |
| **Mead hall benches** | C village | one each side of the porch along the front wall, 0.03 u out, x ±0.26 | 0.11 u long each | 1 grown-up each, or 2 kids |
| **Mead hall porch** | C village | over the open double door: two posts at x ±0.085, 0.07 u out; a shingled lean-to from 0.19 u high at its edge (0.11 u out) to 0.25 u at the wall | 0.24 u wide | 2 post-lean spots (outside each post), 2–3 shelter spots (between the posts, either side of the door), 2 kid step spots on the footing's lip (0.034 u high) beside the door |
| **Inn bench** | C town | under the gallery, before the big window (x −0.15), 0.04 u out | 0.12 u long | 1–2 seats |
| **Inn gallery** | C town | across the front at the upper floor, on posts (none before the door at x +0.07) | floor 0.23 u up, **0.085 u deep**, 0.49 u wide; rail 0.06 u above the floor | 3 rail spots (x −0.15, 0, +0.15), 0.12 u apart; 1 street spot below each, 0.15 u out |
| **Ale stake** | A village hall (over the door), C mead hall (x +0.17, right of the porch) | a pole out from the wall at the eave, the bush at its tip ~0.1 u out | A: the bush's underside ~0.25 u up; C: ~0.2 u | 1 keeper spot under it; 1–2 kid jump spots |
| **Barrels** | A village (front right corner: two standing, one on top), A town (front right: one standing, one on top), C mead hall (one, by the right bench, 0.085 u out) | inside the lot (the Editor pass, 2026-12-04) | 0.06 u a barrel, a stack 0.12 u | 1 tap spot, 1 perch (a standing barrel's top), 1 hide spot at the stack's gable side |
| **Home woodpile** | A wattle hut (beside the right gable, mid depth, open); A timber frame (beside the left gable, **under a lean-to roof** 0.115 u high); C turf hut (in front, right of the door, along the wall) | 0.04–0.08 u off the wall | 2 rows of logs, 0.055 u high, ~0.09 × 0.1 u | 1 fetch/stack spot at its open end; 1–2 sit spots on top (not under the A frame's lean-to); 1 kid climb |
| **Hurdle fence + veg patch** (owner 2026-12-04) | A wattle hut only (C's turf hut lost its hurdle to the lot) | **closes a small kitchen garden beside the hut's left side**: #894's run (0.1 u off the wall, front to back) is its hut side; the street, far and back sides close it (the patch ~0.2 × 0.25 u, x −0.29 … −0.51, 0.03 … 0.31 u behind the front; cabbage and bean rows on dark soil). **The patch is not in #894's `v1_wattle` piece yet: it is added in the Editor phase** | each side 0.22–0.27 u long, top 0.06–0.077 u | 1 mend spot (the street side's middle stake, outside); 2 lean spots (one each side of the street side's middle: the weeder inside, the passer outside); 1 kid hop point on the street side; 1–2 weed spots in the rows |

**Scale note (checked against every reach below):** a grown-up doll is 0.213 u (0.256 at full-box zoom), a kid 0.145 u; a tavern door
is ~0.15 u. The dolls are bigger than the houses, so hands hang at ~0.055 u: a hurdle or the gallery rail is at **hand height**, not
elbow height ("hands on the rail", lean 10–15, never forearms); a grown-up on tiptoe touches ~0.25 u (the A ale stake's bush is just in
reach, the C bush easily). **Two AnimLab checks before build:** heads under the mead hall porch (stand close to the wall, where it is
0.25 u; if heads poke through, raise the porch 0.04 u in #895), and a doll on the inn gallery (0.085 u deep, a doll is 0.11 u wide: if
it hangs over or clips the eave, deepen the gallery to 0.12 u in #895).

**What changed since the people-and-things rows were written:** the Editor pass (2026-12-04) replaced set A's trestle table with a bench
under the window (the table stood 0.1–0.16 u in the street) and dropped the lying barrel (the barrels are now a corner stack). This spec
works with the pieces as they are; open questions 2 and 3 ask whether to bring the table and a lying barrel back.

### B86.1 Rules for every use here (rules, not beats)
- **Life, not staging.** None of these takes the camera, a caption or a card. Each plays only for people the plan already put there
  (the tavern evening, a home's chore, a walk past), seen if the Keeper is looking. **No text anywhere** (no bubble, no chronicle line),
  so writing-events.md has nothing to check.
- **Not staged-looking:** at most **one** life beat per piece at a time, and the same beat never twice in a row at one piece; each beat
  starts 0–6 s (random) after its people arrive, so two taverns or two homes never move in step.
- **Hours and weather:** evening uses run view hours 17–20 (50 real s); day uses 8–16. Rain: the benches empty, the mead hall's people
  shelter (b.3), the gallery empties, kids leave the woodpile and the hurdle. Winter: the benches still fill (people sit huddled, squash
  0.95, as B54.d); nobody perches on a snowy barrel.
- **Kids stay safe:** never on the gallery's rail, never on a barrel stack, never on the A frame's lean-to, never in a rolling barrel's
  path (0.2 u clear).
- **Fit under (#935, owner 2026-12-08):** every door and roofed spot of these pieces declares its room (`HouseFront.AddRoofs` from
  `Pieces.HouseSpotsOf`: the door's top or the eave over its step, the mead hall porch's underside, the inn gallery's door; the ale bush
  on brew day): a doll there eases (1/s) down to the room less 0.008 u, **never under 85 %** (`PegDoll.MinFitSize`); small roof touches
  past that are accepted. Kids barely change. A shop keeper inside the opening keeps B90's deeper fit. No beat changes for it.
- **The door stays clear:** no seat, lean or hide spot within 0.06 u of a door's edge; the people at the door (`SlotSpots.Door`) fill
  the fan in front as today.
- **Offline:** nothing here is state except the ale stake's bush (B86.c): its colour comes from the days since the last brew day, so a
  returning Keeper sees a green or a brown bush whether or not the hanging was watched.

### B86.a Seats at the taverns (set A bench; the mead hall's benches and the inn's bench use the same beats)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| a.1 L **Sit and drink** | evening drinkers (`ActivityKind.Drink`: today 22 % of free grown-ups, plus the night owls); the first to arrive take the seats, the rest stand in the door fan as today; **often** (every tavern evening with drinkers) | walks up, turns its back to the wall (0.3 s), sits (`Sit`: offset.y +0.038, squash 0.85, 0.3 s `Back`); a mug in the right hand (`Prop.Mug`); every 4–7 s, out of step with the neighbour, a sip: arm x 30 → 110, head back 10°, 0.6 s hold, down (B9.a's hand to the mouth); between sips chats with the one beside (B7.a, yaw ±25° toward them). Once an evening a pair **clinks**: both raise mugs (arm x 120, 0.3 s) toward each other → `hit` (2 `Droplets` spill), then sip together. The last to leave stands and stretches (`Stretch` 1 s) | R `Sit`, B9.a, B7.a, `Stretch`, `Droplets`, `Prop.Mug`. N the seat spots (B86.8), the clink (two arms to one point) | **"Tavern: fill the bench"** (2 drinkers sit now; sets evening) |
| a.2 L **A kid on the bench end** | a kid 3+ whose parent drinks on that bench, early evening (17–18.5) only; **sometimes** (about 1 tavern evening in 3) | climbs onto the free end (two hops: +0.02, +0.038, 0.4 s), sits, **swings the legs** (B54.k's swing: roll ±5° at 1.5 Hz plus a 0.01 u bob), looks up at the parent; once the parent hands down the mug for one sip (B7.b's hand-off, kid arms x 100, a sip, then a big shudder: squash 0.9 ↔ 1 twice in 0.4 s; the parent laughs, `Laugh` 0.6 s); hops down and runs off after 8–12 s. No free end: the kid leans on the parent's knee instead (B82's `LeanOnKnee`) | R `Sit`, B54.k, B7.b, `Laugh`, `LeanOnKnee`. N the shudder (a tiny squash beat) | **"Tavern: kid on the bench"** |
| a.3 W **The keeper sets out the mugs** | the tavern's server (`CrowdServer`) or the innkeeper, at the start of the evening `Serve` (18.0–18.3); **often** (every tavern evening) | comes out of the door with three mugs in the arms (`PropSlot.Arms`), walks to the bench, sets them on it one by one (lean 25, arm x 60, each `Pop`s onto the seat, 0.4 s apart), wipes the seat with a cloth (arm x 60, side to side ±0.04 u, 2 passes, 1 s), goes in. Each drinker who sits takes one (arm x 40, it jumps to the hand) | R `Serve`'s walk, `Pop`, `Prop.Cloth`. N the 3 mugs on the seat (view-only objects), the wipe | **"Tavern: set out the mugs"** (plays set, then clear) |
| a.4 W **…and clears them** | the same server at closing (21.5–22, the night owls gone); **often**, but at night (dim): the beat most likely to go unseen | walks the bench, picks up each mug left (arm x 50, it jumps to the arms), tips a forgotten drop out of the last (roll 60°, 1 `Droplets`), in at the door | R as a.3 | with a.3 |
| a.5 W+L **The trestle out** (open question 2) | the server and one drinker, warm dry summer evenings only; **sometimes** (about 1 summer evening in 3) | at 17.5 the pair carry the trestle table out (B27's pair carry, `CarryTables`) and set it 0.12 u in front of the bench, along the wall, with a second bench on its far side; the drinkers sit **two to a side** (B74's sit and budge-up); mugs on the table; at closing the pair carry it in. Never on a path cell (`Life/RackSites.cs` rule): if the front is a path, no table that evening | R B27, `CarryTables`, B74, a.1–a.4. N the evening table spot | **"Tavern: table out tonight"** |

**The mead hall and the inn:** a.1–a.4 as above; one grown-up per mead hall bench (or two kids side by side), two on the inn's bench. The
inn's bench sits in the gallery's shade: drinkers below and leaners above (B86.g) are the town's evening picture.

### B86.b The mead hall porch (set C village tavern)
There is no porch floor: "the porch's edge" is the stone footing's lip at the open door, under the porch roof.

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| b.1 W **Sweep under the porch** | the innkeeper's morning sweep (`SweepStep`, exists) moves under the porch; **often** (most mornings) | sweeps the step in two passes, left of the door then right (the existing sweep), then knocks the broom on a post twice (arm x 90 → 60, the post `Jolt`s, a small `Dust`) | R `SweepStep`, `Dust`. N the broom knock | **"Mead hall: sweep the porch"** |
| b.2 L **Lean on a porch post to chat** | an evening drinker with a mug, beside someone on the nearer bench (or two standing drinkers); **often** | stands at the post's outer side and **leans a shoulder on it** (roll 12° toward the post, lean −5, the near arm hanging x 20, the mug hand at x 70), chats with the one on the bench (B7.a, turned toward them), sips as a.1; after 10–15 s pushes off the post (roll back, `Back` 0.3 s) | R B7.a, B9.a. N **`PostLean`** (one small pose: a shoulder against a vertical; AnimBench first) | **"Mead hall: lean on the porch"** |
| b.3 L **Shelter under the porch** | anyone outside within 0.8 u when rain starts, day or evening; **sometimes** (when rain starts) | hurries in (`Run`); two stand either side of the door between the posts, pressed close (0.06 u apart), shoulders up (squash 0.95), looking out at the rain (B54.d as it is); a third squeezes in last and the others budge (B74's 0.04 u hop). When the rain stops one holds a hand out past the eave (arm x 90, 0.8 s), and they go | R B54.d, B74's budge, `Run` | **"Mead hall: rain under the porch"** (sets rain) |
| b.4 L **Kids on the porch's edge** | 1–2 kids while their parents drink, early evening; **sometimes** | sit on the footing's lip beside the door (`Sit`, +0.034 u), legs swinging (as a.2), chins in hands (B54.u's pose, arms x 120 to the face), watching the street; when a grown-up comes to the door they lean aside to let them pass (lean 15 away, 0.3 s) and back | R `Sit`, a.2's swing, B54.u | **"Mead hall: kids on the step"** |

The mead hall's benches play a.1–a.4.

### B86.c The ale stake (set A village hall, set C mead hall)
The bush says "ale here": fresh green on brew day, browning through the season. **State (view only):** the bush's colour lerps `LeafB`
→ a dry brown (`Thatch` and `Bark` mixed) over the days since the tavern's last brew day. Brew day comes once a season (open question 4),
on the first dry evening of the season's second month [est], read from the box's day (no new save field).

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| c.1 W **Hang a fresh bush** (brew day) · ~12 s | the innkeeper (else the brewer, else the server), brew day at 17.2, before opening; **rare** (once a season: about every 15 real minutes) | comes out with a green bush in the arms (`PropSlot.Arms`, two leaf blobs, 0.05 u) and sets it down; **A: steps up onto the bench's right end** (+0.038, 0.4 s), the bush is then in reach; **C: on tiptoe** from the ground. Reaches up (offset.y +0.02, both arms x 170), **unhooks the old brown bush** (it drops: `Arc` h 0.03 to the ground, a few brown `Grass` bits), lifts the fresh one and **ties it on** (`FiddleHandsPose` at x 170, 1.2 s) → `hit`: the bush `Pop`s green (scale 0.9 → 1.1 → 1, `Back` 0.35 s) and shakes (yaw ±8°, 0.6 s); steps down, looks up at it with **hands on hips** (`HipsPose` 1 s), picks up the old bush and tosses it onto the nearest woodpile or in at the door | R `FiddleHandsPose`, `HipsPose`, `Pop`, `Arc`, `Grass`. N the bush as its own piece (drawn by the view at the stake's tip, not baked into the tavern mesh), its colour by days | **"Ale stake: brew day now"** (c.1, then c.2 and d.3) |
| c.2 L **People look up and turn in** | grown-ups walking within 1 u of the tavern in the 30 s after c.1, and that evening anyone passing; **often on brew day**, never otherwise | stops (0.2 s), **looks up** at the bush (`LookUp` 1 s), nods (`NodPose`) and **turns in at the door** (walks to the door fan: a `Drink` that evening). Sim: on brew day the tavern's evening share goes 0.22 → 0.35 [est] (`tav` in `LifePlanner.StyleOf`), so the bench fills and the door fan is busy. The first one in gets the first mug (d.3) | R `LookUp`, `NodPose`, the walk. N the brew-day bump in `StyleOf` (a small sim change) | with c.1 |
| c.3 L **Kids jump to touch the bush** | 1–2 kids passing or playing in front, by day or early evening; **sometimes** (at most once a view day per tavern) | stands under it, looks up (`LookUp` 0.6 s), **jumps** (crouch: squash 0.8, 0.2 s; hop 0.06 u, one arm x 175, 0.35 s up): the first try misses by a hair (the hand stops 0.01 u under the leaves); the second → `hit`: the bush **bobs** (pitch 10° → 0, `Back` 0.5 s, 2 leaf bits fall); the kid lands (`Squash`) and runs off laughing. A second kid misses twice and is lifted by a grown-up within 0.4 u (B82's `HelpUp`) to touch it. Set C's bush is lower: one try is enough | R `LookUp`, `Squash`, `Laugh`, `HelpUp`. N the bush bob | **"Ale stake: kids jump for the bush"** |

**Town:** the town taverns hang a sign, not a stake (0.3 u up, out of reach): no c.* there.

### B86.d Barrels (set A village and town, set C mead hall)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| d.1 W **Roll a full one in** | the brewer's existing `RollBarrel` from home to the tavern; **often** (the brewer's work days) | the roll now ends at the stack, not the door: the brewer stops the barrel with a hand (arm x 40, `Jolt`), **tips it upright** (both arms x 90 → 40, lean 30; the barrel turns 90° over 0.5 s, `Back` 0.3 s, `Dust`) and pats its top twice (arm x 60, 0.25 s each). The stack shows one extra barrel standing beside it for the day (view only; gone at night: it went in) | R `RollBarrel` (`PropSlot.Front`), `Jolt`, `Dust`. N the tip upright, the day's extra barrel | **"Barrels: roll a full one in"** |
| d.2 W **Roll one to the door** | the innkeeper's existing morning `RollBarrel`, now from the stack to the door; **often** (most mornings) | tips the day's extra barrel onto its side (d.1 reversed; else lifts the top one off the stack: arms x 120 → 60, 0.5 s, `Squash` as it lands), rolls it along the front to the door (lean 25, arms x 70, `PropSlot.Front`, at walk speed) and **in at the door** (both `Hidden`) | R `RollBarrel`, d.1 reversed | **"Barrels: roll one to the door"** |
| d.3 W **Tap one** (brew day) | the innkeeper right after c.1; **rare** (once a season) | rolls the new barrel out to the door and stands it on end beside the door frame; sets a spigot to it (fiddle 0.8 s) and **knocks it in with a mallet** (`Hammer` with a short mallet: the head leads down and lands first, `hit` on the head's contact; 2 strikes, 0.6 s each; the barrel `Jolt`s 1°, a spurt of 3 `Droplets`); draws the first mug (bends, arm x 30, 4 `Droplets` into it, 1 s) and holds it out to the first drinker in (c.2), who takes it (B7.b), sips (B9.a) and **nods** (`NodPose`); those watching clap once (`Clap` 0.6 s). The keeper rolls it in at dusk | R `Hammer` (head first), `Droplets`, B7.b, B9.a, `NodPose`, `Clap`. N the spigot (a 0.012 u peg) | with c.1 |
| d.4 L **Perch on a barrel** | a drinker when the bench is full (instead of the door fan), evening, dry, not winter; **sometimes** (1 evening in 3) | sets the mug on the stack, hops up onto a standing barrel (+0.06 u, both hands on its rim, 0.4 s, `Squash` 0.9), sits, takes the mug back and sips as a.1; now and then the heels drum the barrel (a 0.01 u bob twice at 4 Hz, the barrel `Jolt`s 1°). Never the stacked one. The mead hall's one barrel by the right bench is a seat the same way | R `Sit`, a.1. N the barrel perch spot | **"Barrels: perch on one"** |
| d.5 L **Kids hide behind them** | 2–3 kids playing hide and seek near the tavern (the existing game); **sometimes** | the stack is a **cover**: the hider crouches at its gable side (squash 0.6), **peeks round** (`Peek`, lean 20 sideways, 0.5 s) and ducks back as the seeker looks; found, pops up (hop 0.04 u, arms up x 160, `Laugh`) | R the hide-and-seek game (`PlayHide`, `PlayPeek`, `PlayFound`), `Peek`. N the stack as a `covers` spot | **"Barrels: kids hide"** |

### B86.e The home woodpile (set A wattle hut and timber frame, set C turf hut)
The homes' wood chores exist (`StackWood`, `ChopKindling` at `SlotSpots.HomeSpot.Block`, 0.3 u along the wall from the door). When the
house look draws a pile, **the Block spot moves to the pile's open end** (0.06 u off it, facing it), so the chores happen at the pile.

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| e.1 W **Fetch an armful for the fire** | a household grown-up (or a kid 8+) at the evening chore (17.5–18.2), cold or wet days and every winter evening; **often** in winter, **sometimes** otherwise | walks to the pile's end, bends (lean 35, squash 0.9), lifts **three logs one by one** into the arms (arm x 60 → 80, each `Log` `Pop`s into `PropSlot.Arms`, 0.35 s apart), straightens with a small stagger back (0.02 u, 0.3 s), walks in at the door (`Hidden`); soon after, the smoke at the smoke hole or chimney thickens for 10 s (the existing smoke × 1.5). The pile's top row shows one log fewer per two fetches; e.2 and each dawn refill it | R B54.c's fetch, `Log`, `PropSlot.Arms`. N the pile's top-log count (view only, 3–5) | **"Woodpile: fetch an armful"** |
| e.2 W **Stack the split logs** | the household's chopper after `ChopKindling` (exists); **often** | gathers the split halves from the block (2 trips, arms as e.1), **lays them on the pile one at a time** (arm x 60, a push 0.04 u, the pile `Jolt`s, 0.5 s each), squares the end with two pats (arms x 50, 0.25 s each); the top row refills | R B54.c (`StackWood`), `Jolt` | **"Woodpile: stack the logs"** |
| e.3 L ~~Sit on it~~ **dropped** | (none) | **Dropped by the owner 2026-12-08:** the hut's roof edge is too low over the pile (it stands against the wall under the eave and can't move, the huts fill their lots), so a grown-up sitting on its top has no headroom. Only e.1 (fetch) and e.2 (stack) stay | (none) | (no cheat) |
| e.4 L ~~Kids climb it~~ **dropped** | (none) | **Dropped by the owner 2026-12-08:** the hut's eave leaves no headroom over the pile (it stands against the wall under the eave and can't move, the huts fill their lots). On the top the kid's head went into the thatch (round 2); sitting upright on the low outer log the head still reaches the eave (round 3 needed a 32° forward hunch, rejected as "45°, looking down"). No kid play at the woodpile; only e.1–e.3 stay | (none) | (no cheat) |

No rain shelter here: the home piles have no roof a doll fits under (B54.d stays the camp woodpile's).

### B86.f The hurdle fence round the veg patch (set A wattle hut)
**Owner 2026-12-04:** the hurdle closes the household's small veg patch beside the hut (cabbage and bean rows); every use is about the patch:
it is mended so animals stay out, chatted over by the one weeding inside, and hopped into by kids who get waved off the cabbages.

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| f.1 W **Mend a hurdle** | a household grown-up, by day; **sometimes** (once a season per hut, and after a storm) | the patch's street-side middle stake leans (animals would get in): B58.j as it is, from outside the patch: kneels at the stake (squash 0.75), pushes the leaning stake straight (lean 20; the stake 12° → 0°, `Back` 0.4 s), **taps it in** (`Hammer` with a stone or mallet: the head lands first, `hit` on its contact; 3 strikes, 0.5 s each; bark-coloured `Chips`). Before it is mended the view draws the middle stake leaning 12° and the band sagging [est] | R B58.j, `Hammer`, `Chips`. N the leaning-stake state (view only) | **"Hurdle: mend it"** (leans it first) |
| f.2 W **Lean a new one in** | a household grown-up, spring, once a year per hut; **rare** | carries a fresh woven panel on the back (B85's hurdle panel, pale wattle), pulls the faded middle panel out (lean 30, arms x 60, a pull 0.6 s; it lies on the ground), **leans the new one in** (arms x 90, set down, `Squash`, `Pop`) and taps its two stakes (f.1's strikes, 2 each): the run's middle third turns from old dark to fresh pale; the old panel goes onto the woodpile (`Arc`) | R B85's panel, f.1's taps, `Arc`, `Pop`. N the panel swap (one third of the run) | **"Hurdle: a new panel"** |
| f.3 L **Chat over it from the patch** | two grown-ups: the household one **weeding inside the patch** (the Weed activity's move, `Pick`) and a neighbour or passer-by in the street, by day or early evening; **often** | the passer comes up to the fence; the weeder straightens from the row (lean 25 → 0, a hand to the back, 0.8 s: the weeding's end beat) and comes over; each stands at the middle, one either side, **hands on the top** (arms x 30, lean 15 over it: the top is at hand height), chats 6–10 s (B7.a), a shared laugh to end (both lean back 10, `Laugh`), then the passer goes on and the weeder goes back to the row (`Pick` 2.5 s, straightens) | R B58.k's lean, B7.a, `Laugh`, the Weed move (`Pick`). N the up-from-the-row straighten | **"Hurdle: chat over it"** |
| f.4 L **Kids hop into the patch** | 1–2 kids at play near the hut; **sometimes** | runs at the street side, **hands on the top** (arms x 40), hops over (hop 0.08 u, lean 30, roll 15°, 0.4 s), lands among the cabbages (`Squash`); the grown-up weeding there (if any) straightens, **looks and waves them off** (right hand up, flapping out, x 100, z 20 ↔ 60 at 3 Hz, a head shake, 1.4 s) while the kid looks up; the kid hops back out and runs home, the grown-up goes back to the row. The second kid sits on the top instead and swings (B58.k's sit), then slides off the street side. 1 time in 4 the first clips the top: the hurdle **wobbles** (roll 6° → 0, `Back` 0.6 s) and the kid looks back guiltily (yaw 150°, 0.4 s) | R B58.k, B54.w, `Squash`, `Pick`. N the hop over, the hurdle wobble, the wave-off | **"Hurdle: kids climb over"** |

B58.j/k fit as they are once they can pick a hurdle: the work is giving them the hurdle's spots (B86.8). The weeding in the patch is the
existing `ActivityKind.Weed` at a home spot in the patch (its move is `Pick`); the Editor phase adds the patch to `v1_wattle` and the spot.

### B86.g The inn gallery (set C town inn)

#### g.0 The way up (**the main open question**, Q1)
The gallery has no stair. Options:
- **★ A gallery door, the stair inside implied.** The middle upper window (x 0) becomes a glazed door (a #895 piece change: the window's
  frame runs down to the gallery floor; its pane lights at night like the windows). People go **in at the street door**, are `Hidden`
  ~4 s (the stair inside), and **step out of the gallery door** (the pane darkens as it opens, the doll steps 0.05 u out, `Back` 0.3 s).
  Down is the reverse. Reads: in downstairs, out upstairs. No climbing pose, no lot room needed.
- An outside stair at a gable end: reads best (a doll climbing in view), but the inn's lot has no room beside the hall (the Editor pass
  moved the barrels for the same reason), and a stair along the front would block the bench or the door.
- A ladder at the gallery's end (B54.p's): cheap, but reads as a building site, not an inn.
- No door: a doll pops onto the gallery. A teleport, against "seen, not read".

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| g.1 W **Air the blankets** | the innkeeper, mornings (9–11), dry days; **sometimes** (1 morning in 2) | steps out of the gallery door with two folded cloths over the arm, **shakes each out over the rail** (both arms x 100 ↔ 60, 3 shakes at 3 Hz, a small `Dust` puff below), **drapes it over the rail** (arms x 90; the cloth `Pop`s hanging 0.06 u down the front, each a different `Tunics` colour); at noon takes them in (the reverse). Two coloured squares on the gallery all morning are the read | R `Prop.Cloth`, the washing cloths' look (B28), `Dust`. N a cloth over a rail | **"Inn gallery: air the blankets"** |
| g.2 L **Lean on the rail with a cup** | evening drinkers at the inn (`Drink`): the first two of the evening go up (the rest take the bench and the door fan); dry, not winter; **often** (most dry evenings, 1–2 people) | out at the gallery door, to a rail spot, **hands on the rail** (arms x 25, lean 10), mug in hand, looking down at the street (head pitched 15° down), sips as a.1 every 5–8 s; two side by side chat (B7.a). They go in at 19.5 by the gallery door | R B58.h's rail lean, B9.a, B7.a. N the gallery spots (offset.y 0.23) | **"Inn gallery: lean on the rail"** |
| g.3 L **Wave down to a friend** | a gallery leaner whose friend or kin walks within 1 u below; **sometimes** (at most once an evening) | the one below stops, **looks up** (`LookUp` 0.8 s) and **waves** (`Wave`); the leaner waves back down (arm x 150, head pitched down, 1 s) and **raises the mug** (arm x 120); the friend raises an empty hand as if holding one (arm x 120): both hold 0.4 s (a toast across the height) and laugh (`Laugh`); the friend sits on the bench below, or goes in at the door and 4 s later steps out on the gallery (g.0) | R `LookUp`, `Wave`, `Laugh`. N the toast at a distance (two arms raised together) | **"Inn gallery: wave to a friend"** |
| g.4 L **Kids at the gallery** | 1–2 kids of a drinker up there, early evening; **sometimes** | sit on the gallery floor behind the rail (`Sit`, offset.y 0.23), faces between the balusters (`Peek`, head forward 0.02 u), **wave at people below** (`WaveSmall`); someone below waves back. Never on or over the rail. After 8–12 s the parent beckons (arm x 70, a curl 0.3 s) and they go in | R `Sit`, `Peek`, `WaveSmall` | **"Inn gallery: kids wave down"** |

Below the gallery, the inn's bench plays a.1–a.4 in its shade.

### B86.8 Sim slots and spots (what the plan and the view need)
All spots are **pure numbers from the pieces' own builders** (the mesh's constants, as `HomeLookFace` / `SetCFace` already give a home's
door and window): a new `Pieces.TavernFace(PieceData, out TavernFace)` and new fields on `HomeFace`. No new save data.

| Spot | Count | From | Used by |
|---|---|---|---|
| Tavern seats (benches) | A: 2; mead hall: 1 + 1 (kids 2 + 2); inn: 2 | the bench's centre and length; facing out | a.1, a.2; the plan's `Drink` slots fill **seats first**, then `SlotSpots.Door` as today |
| Barrel perch | A village 1, mead hall 1 | a standing barrel's top | d.4 |
| Barrel tap / hide | 1 each | the stack's door side / gable side | d.3, d.5 (a `covers` spot for hide and seek) |
| Ale stake keeper / jump | 1 / 2 | under the bush (A: the bench's right end is the step) | c.1, c.3 |
| Porch post-lean / shelter / step | 2 / 3 / 2 | the posts; between them either side of the door; the footing's lip | b.2–b.4 |
| Gallery rail / street below / gallery door | 3 / 3 / 1 | the rail line; 0.15 u out below each; the middle upper window | g.1–g.4; the plan sends the evening's first two `Drink` people up |
| Woodpile end / top | 1 / 1–2 | the pile's open end; its top (not under a lean-to) | e.1–e.2 (e.3 and e.4 dropped 2026-12-08); **`HomeSpot.Block` moves here** when the look has a pile |
| Hurdle middle (hut side, far side) / climb point | 2 / 1 | the run's middle, 0.05 u either side; its back third | f.1–f.4 |

**Sim changes (small):** the brew-day bump in `LifePlanner.StyleOf` (c.2). `Drink`, `Serve`, `SweepStep`, `RollBarrel`, `StackWood`,
`ChopKindling`, `SitOut` keep their kinds; only where they stand changes. Nothing else in `Sim/`. The life beats are view-side scenes in
`View/CampLife.Village.cs` + `View/Beats/VillageScenes.cs` (B57/B58's home), started for people already planned there.

### B86.9 How often, rare firsts, held moments
| Use | How often | Seen in a 10–15 min visit |
|---|---|---|
| a.1 sit and drink, a.3–a.4 mugs, b.1 sweep, d.2 roll to the door, e.2 stack | every evening or day it applies | always, if the Keeper looks there |
| b.2 post lean, f.3 chat over the hurdle, g.2 gallery lean, e.1 fetch (winter) | most evenings or days | usually |
| a.2 kid on the bench, a.5 table out, b.3 rain shelter, b.4 kids on the step, c.3 jump for the bush, d.4 perch, d.5 hide, f.1 mend, f.4 climb over, g.1 blankets, g.3 wave, g.4 kids at the gallery | 1 day in 2 to 1 in 3, at most one a view day per piece | one or two of them |
| c.1 brew day (+ c.2, d.3) | once a season per village tavern (~15 real min) | about one a visit |
| f.2 a new hurdle panel | once a year per hut (~1 real hour) | rarely |

**No held moments** and no camera move here. **One rare first** (#853): the first brew day after a village tavern stands plays the full
set (c.1, d.3, up to 4 people turning in, c.3's jump), calling a passer-by over with a wave (`Wave`) if nobody is near; still no camera
move. Later brew days play c.1 always and c.2, c.3, d.3 only with the people who happen to be there.

### B86.10 Debug cheats (one block "House pieces (B86)" in `View/SliceDebugPanel.cs`, tagged `// B86`, beside #897's)
Every cheat flies the camera to the nearest matching piece (a Show-me fly-to), sets the hour and weather it needs, and names the piece in
its result line; with no such piece in the box it says so and points to the set cheats (`SimCore.DebugSetHouseSet`, exists).
- Taverns: **"Tavern: fill the bench"**, **"Tavern: kid on the bench"**, **"Tavern: set out the mugs"** (set, then clear), **"Tavern: table out tonight"** (if Q2 ★).
- Mead hall: **"Mead hall: sweep the porch"**, **"Mead hall: lean on the porch"**, **"Mead hall: rain under the porch"**, **"Mead hall: kids on the step"**.
- Ale stake: **"Ale stake: brew day now"** (c.1 + c.2 + d.3), **"Ale stake: kids jump for the bush"**, **"Ale stake: brown bush"** (the season's end, to judge the faded colour).
- Barrels: **"Barrels: roll a full one in"**, **"Barrels: roll one to the door"**, **"Barrels: perch on one"**, **"Barrels: kids hide"**.
- Woodpile: **"Woodpile: fetch an armful"**, **"Woodpile: stack the logs"** (e.3's "Woodpile: sit on it" and e.4's "Woodpile: kids climb it" dropped 2026-12-08).
- Hurdle: **"Hurdle: mend it"**, **"Hurdle: a new panel"**, **"Hurdle: chat over it"**, **"Hurdle: kids climb over"**.
- Inn gallery: **"Inn gallery: air the blankets"**, **"Inn gallery: lean on the rail"**, **"Inn gallery: wave to a friend"**, **"Inn gallery: kids wave down"**.

### B86.11 Reuse, new, AnimBench, tests
- **Reused:** `Sit`, B9.a (the sip), B7.a, B7.b, B27 / `CarryTables`, B74's sit and budge, B54.c (stack, fetch), B54.d (shelter), B54.k
  (the kid's swing), B54.u (chin in hands), B57.i (sit on logs), B58.h (the rail lean), B58.j (fix a fence), B58.k / B54.w (lean on and
  sit on a fence), B50.b, B85's hurdle panel, `RollBarrel`, `SweepStep`, `Serve`, the hide-and-seek game (`PlayHide`, `PlayPeek`,
  `PlayFound`), `LookUp`, `NodPose`, `HipsPose`, `FiddleHandsPose`, `Wave`, `WaveSmall`, `Peek`, `Laugh`, `Cheer`, `Clap`, `Stretch`,
  `Hammer` (head first), `LeanOnKnee` and `HelpUp` (B82); puffs `Droplets`, `Chips`, `Dust`, `Grass`; props `Mug`, `Cloth`, `Log`,
  `Twig`, `Barrel`.
- **New, motion (all small, AnimBench first):** `PostLean`; the clink and the toast at a distance (two arms to one point); the kid's
  shudder after a sip; the balance pose on the woodpile; the barrel tipped upright; the hop over a hurdle.
- **New, look (view only):** the ale stake's bush as its own piece, coloured by days since the brew; 3 mugs on a bench; the woodpile's
  top-log count; the hurdle's leaning stake and fresh middle third; the day's extra barrel; the spigot; cloths over the gallery rail.
- **New, pieces (#895):** the inn's gallery door (Q1 ★); a higher porch and a deeper gallery only if the B86.0 checks fail.
- **New, sim:** the brew-day bump in `StyleOf`.
- **AnimBench can show:** every doll's motion and timing (sitting as `offset.y`, the gallery as a raised `offset.y`, the sips, the jump
  at the bush, the climb, the hop over), hand-offs as `arc` objects, and mugs, logs, the bush and the cloths as plain objects with
  `showAt` / `hideAt`. **It lacks:** benches, barrels, a stake, a hurdle, a woodpile, a porch, a house front (grey dots today). Proposed
  small extension (no game change), alongside B85's `house` and `ladder`: drawn kinds `bench` (a plank at a height), `barrel` (standing
  or lying), `post` (a vertical), `rail` (a horizontal at a height: the hurdle, the gallery rail), `pile` (stacked logs).
- **Clips (AnimBench, then one AnimLab render each):** `b86-tavern-evening` (a.1 + a.2 + a.3), `b86-brew-day` (c.1 + c.2 + d.3),
  `b86-bush-jump` (c.3), `b86-barrels` (d.1 + d.2 + d.4), `b86-porch` (b.2 + b.3 + b.4), `b86-woodpile` (e.1; e.4 dropped 2026-12-08), `b86-hurdle`
  (f.1 + f.3 + f.4), `b86-gallery` (g.0 in and out, g.2, g.3). Each asserts motion: the mallet's head lands on the spigot and on the
  stake; the kid's hand reaches the bush on the second jump; each sip brings the mug to the head.
- **Tests (when built):** pure: the spots from `TavernFace` / `HomeFace` stay inside the lot, off path cells and 0.06 u clear of the
  door; `Drink` fills seats before the fan; the bush's colour by days; one brew day a season. PlayMode (one class, the cached village
  box): each cheat plays its beat and its people end free; the gallery door hides and shows the doll; no doll stands inside a wall.
- **Screenshot check (750 × 1334):** a full A bench with a kid on its end; the mead hall porch in rain; the A village stake green and
  brown; the inn gallery with two leaners and a waver below; a kid on top of a woodpile.

### B86.12 Open questions for the owner (answered by the owner 2026-12-04, all four as the starred option)

**Status: spec approved by the owner 2026-12-04 (★ for all four). The clips still need the owner's sign-off before the build.**

1. **How do people get up to the inn's gallery?** ★ A gallery door: the middle upper window becomes a glazed door; people go in at the
   street door and step out upstairs ~4 s later (the stair is inside, implied). Or: an outside stair at a gable (reads best, but the
   lot has no room); or a ladder at the gallery's end (reads as a building site).
2. **The trestle table (the Editor pass swapped it for a bench under the window):** ★ the bench every evening, and on warm summer
   evenings (about 1 in 3) the server carries the trestle out in front and in again at closing, so "two to a side" is there without a
   table standing in the street. Or: the bench only (the long table stays the feast's, B74).
3. **The lying barrel (the Editor pass made the barrels a corner stack):** ★ no lying barrel; people perch on a standing barrel (d.4),
   and a barrel lies only while it is rolled (d.1–d.3). Or: put one lying barrel back beside the stack as a seat.
4. **How often is brew day (the fresh bush)?** ★ once a season per village tavern (about every 15 real minutes), the bush browning in
   between. Or: once a game month (every 5 minutes: no longer an event), or once a year (an hour: most visits never see it).

**Not in this spec (to stay small):** the town taverns' signs (out of reach; no use beyond the look), the homes' own front benches (a
later row), sound (none: every beat reads with the sound off).

## B88. People use the church looks: the graves and the visible bell (#923, 2026-12-06)

**Status: spec only, waits for the owner's sign-off.** Nothing here is animated yet and no clip exists; every number is [est] until
AnimBench and AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab
render per approved clip → merge. Sources: decisions.md 2026-12-07 (the church follows the lean: A log church → Norman church, C small
stave church → tiered stave church; a bigger lot; **2-4 graves on every church lot and a visible bell**, no lychgate); research 36; the
meshes as built on `vs/923-church` (`View/PiecesChurch.cs`, spots in `Sim/Settle/ChurchLooks.cs`); B83 (the church day, the service,
the funerals at "the churchyard"); "seen, not read" (2026-11-06).

### The one thing, in a sentence
After a death the family stand at the graves beside the church at dusk and lay a flower; on quiet days someone straightens a
cross or pulls the grass off a mound, and the old come to stand a while; the bell people see in the tower is the bell the
shrine-keeper rings at dawn.

### B88.0 Where the graves and the bell are (as drawn on a 0.52 × 0.76 lot, k 1.04, x stretch 1.12)
Front = the door side (the lot's −z); x from the lot's middle (− left, the camera's side in the design view).

| Look | Graves | Mourners' spot (built, #923) | The bell |
|---|---|---|---|
| **A village** (log church) | 3 wooden crosses on mounds: front-left pair (x −0.18, z −0.32 and −0.22), front-right one (x +0.19, z −0.29) | just off the left side edge beside the left pair (0.05 u out), the mourners fanned facing the graves | 2 small bells in the tower's side openings, 0.31 u up |
| **A town** (Norman church) | 4 headstones down the left side (x −0.23, z −0.11 / −0.01 / +0.09) and one right (x +0.23, z −0.06), a yew at the back right | off the left side edge by the middle stone | the belfry pairs, 0.6 u up, bells in the front and left pairs |
| **C village** (small stave church) | 3 crosses: both front corners (x ±0.2, z −0.31) and one behind the left (z −0.23) | off the left side edge by the front-left pair | in the open ridge turret, 0.7 u up, seen from every side |
| **C town** (tiered stave church) | 3 crosses: both front corners and one at the back left (x −0.23, z +0.29) | off the left side edge by the front-left cross | in the ridge tower's front opening, 0.75 u up |

**Scale note:** a grown-up doll is 0.213 u, a kid 0.145 u; a cross is 0.055 u, a headstone 0.05 u: knee height. Nobody reaches the
bell (it is 3× a doll's height); it is a look, rung by the life that already exists (b.1).

### B88.1 Rules for every use here (rules, not beats)
- **Life, not staging.** No camera, caption, card or text. The graves are a quiet place: never a kid's game spot, never a gathering
  spot (the church square is that), no dance or table within 0.15 u.
- **The graves are not people's graves.** No name, no count of the dead, no sim state: the 2-4 graves are part of the look (owner:
  2-4 on every church lot). A death does not add one. ★ (Q2)
- **Not staged-looking:** at most one grave beat at a time per church; the same beat never twice in a row; starts 0-6 s after the
  doll arrives.
- **Weather:** rain, no tending (b.2) and the visit (b.3) is short (one beat, then home); snow, the mourners still come (a.1), and
  the tending is brushing snow off a cross (b.2's variant).
- **Offline:** nothing here is state. A returning Keeper never sees "missed" grave beats.

### B88.a The funeral at the graves (built in #923: the place; the beats here)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| a.1 L **Mourning at the graves** | the existing `SceneKind.Mourning` (17.2-18.6 h, the day after a death) in a box with a church: the family and friends; **rare** (each death) | they walk to the mourners' spot and stand fanned facing the graves (built: `PeopleView` fans them round the spot, faces on the graves); heads down (pitch 12°), a hand to a neighbour's shoulder (B7.b's reach), the eldest steps forward, kneels at the nearest grave (`Kneel` 0.5 s), lays a flower (`Prop.Flower`, `Pop` onto the mound) and stands; one by one they turn away in pairs | R `Mourn`'s stand, `Kneel`, B7.b, `Prop.Flower`, the echo flower (`EchoScenes`). N the kneel-and-lay at a grave spot | **"Church: mourn at the graves"** (a death's mourning now) |
| a.2 L **The flower stays** | after a.1 | the flower lies on the mound until the next morning, then is gone (as the echo flower at the cairn) | R the echo flower | with a.1 |

### B88.b Tending and visiting the graves (new)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| b.1 W **The bell at dawn** (open question 1) | the existing `RingBell` (5.6-5.9 h, the shrine-keeper, a hand bell `Prop.Bell`) in a box with a church: **often** (every day) | ★ today's hand-bell beat unchanged, at the church door (the shrine place): the keeper swings the hand bell (`DollStyle.Bell`) under the tower; the tower's bell is a look only. **The town churches: the bell rope (B88.c, #926)** | R `RingBell`, `DollStyle.Bell` | the existing ring-bell cheat |
| b.2 W **Tending a grave** | the shrine-keeper or the oldest grown-up, a free daytime slot (9-16 h), dry weather; **sometimes** (about 1 day in 3 in a box with a church) | walks to a grave, kneels (`Kneel`), pulls grass off the mound (arm x 40, 3 tugs, a `Grass` puff each), straightens a leaning cross (both hands on it, roll −8° → 0, `Squash` 0.95 on the hit), sits back on the heels, brushes the hands (B57's dust-off), stands; winter: brushes snow off the cross arm (2 sweeps, `Snow` puff) | R `Kneel`, `Grass`, `Snow`, B57 dust-off. N the straighten (two hands to one point, a tiny roll on the cross) | **"Church: tend a grave"** |
| b.3 L **Visiting** | an old one (`LifeStage.Old`), the rest-day afternoon (13-16 h) after the bench sit (#861); **sometimes** (about 1 rest day in 2) | walks slowly to the mourners' spot, stands facing the graves with the hands folded (arms x 20 crossed in front, 6-10 s), a slow nod, sometimes (1 in 3) a younger family member comes and takes the arm, and they walk back together (B7's hold) | R B7's hold, the old walk (0.7 ×). N the folded-hands stand | **"Church: visit the graves"** |
| b.4 L **A kid is shushed** | during b.3 or a.1, a kid of the family hops on a mound; **rare** (1 visit in 5 with a kid) | the kid hops (B2's hop), the nearest grown-up turns (yaw 40°), a finger to the lips (arm x 150, 0.6 s), the kid stops, takes their hand | R B2, the shush is new (a pose: hand to the face) | with b.3 |

### B88.c The bell rope for the town churches (#926, 2026-12-08)

**Status: the 2 AnimLab renders signed off by the owner 2026-12-09 (both Good; the bell lip crossing the opening a little is accepted, the red sally with cream bands is fine). Spec and AnimBench clips signed off by the owner 2026-12-08 (all six ★ answers in B88.c.4; decisions.md); built in game, Editor pass done 2026-12-09; AnimLab renders** (`F:/GameDev-media/anims-1209/926/animlab/`, look shots `.../926/shots/`). **Editor pass fixes (2026-12-09):** the bell and the rope's top drawn on the church piece's own ground (they hung 0.02 u low on a sloped lot); the bell's swing sign matched to the clips (+ tilt to the right seen from in front); the sally red between cream bands on the hook and in the hands (all red vanished on the stave church's red door post); passers-by keep off the door while it rings (`CampLife.KeepBellClear`, 0.26 u); `ChurchBellGeo` in its own file. Open for the owner: at ±40° the 1.4× bell's lip crosses the opening's jamb at the top of each swing (B88.c.4 Q3). Checked: rest parts and beat parts hand over with no double and no gap (both looks, 10 h and 6 h); the dawn hook fires by itself in a town box with the Priest, no hand bell; the kid holds its spot right of the door through the rings and walks home; 6.0 h light reads (dim, warm, lit windows). Also seen: on church days the dressing's left lantern post stands just behind the keeper's spot. Branch `vs/926-bell-rope` (no PR):
the beat is game code in `View/Beats/ChurchBellScenes.cs` (pure builder, the #897/B87 pattern), the clips `Tools/AnimBench/clips/b88c-norman`
and `b88c-stave` are written from it by `Tools/AnimBench.Tests/ChurchBellClipTests` (review media: `F:/GameDev-media/anims-1209/926/`).
**Built offline 2026-12-08 (no Editor yet):** the swinging bell (1.4×, pivot at the hanger), the rope at rest and the hook in `PiecesChurch`
(`BellRope`: the bell and the rope are hour parts, `CampLife` leaves them out while the beat's things swing and carry them);
`CampLife.ChurchBell.cs` plays the beat in the keeper's `RingBell` slot in the town looks (PeopleView drops the hand bell there), the kid
1 dawn in 3 on dry spring/summer days from the keeper's house (back home after); cheats "Church: ring the bell rope now / (kid along) /
status"; AnimLab requests `Tools/animlab/clips/926-b88c-*.json`; `ChurchBellRopePlayTests`. The build moved two points to match the meshes
(the clips were rewritten, the motion unchanged): the Norman bell is the hanger of the front-left belfry bell (0.613 up), and the stave
rope's rest bends over the aisle roof's eave to a hook on the door frame's left post. Every number [est] until the AnimLab render. Order (CLAUDE.md animation rule): this spec → owner sign-off →
AnimBench until the motion is liked → one AnimLab render per approved clip → merge. Sources: decisions.md 2026-12-07 (B88: keep the hand
bell now, a bell-rope beat for the town churches as its own issue); the meshes as built in #923/#935 (`View/PiecesChurch.cs`,
`Sim/Settle/ChurchLooks.cs`); B87.c (the market bell: the same rope-and-pull kit); "seen, not read" (2026-11-06).

#### The one thing, in a sentence
At dawn in a town, the shrine-keeper unhooks the rope that hangs out of the little window over the church door and pulls it four times:
up in the tower the bell swings and a bronze note puffs each time, the rope rises and takes the keeper's arms with it, and on the last pull
it lifts them off their feet for a moment; then they hook it back and look up at the bell. Sometimes a kid stands by the door with the
hands over the ears.

#### B88.c.0 Where the rope and the bell are (design space as `ChurchLooks`: x right, y back, the door at −y; at a 0.52 × 0.76 lot, k 1.04, x stretch 1.12)

| Look | The rope hangs from | Its end at rest | The bell that swings | Where the keeper pulls | The kid |
|---|---|---|---|---|---|
| **A town** (Norman church) | the round window over the door (tower front, 0.375 up → 0.39) | on an iron hook left of the door (x −0.058, 0.13 up: hand height) | the front belfry pair's left bell (`ChurchLooks` bell: x −0.032, 0.6 up), seen from the camera | left of the door, 0.05 out from the tower's face, side-on to the wall and facing along it toward the rope (the pull in profile; the rope never behind the body) | right of the door, 0.1 out |
| **C town** (tiered stave church) | the slit in the nave's front gable (0.35 up → 0.36); it lies over the two porch roofs | hanging off the walkway roof's eave left of the door (x −0.055, 0.13 up) | the bell in the ridge tower's front opening (0.72 up → 0.75) | as above, 0.075 out (clear of the walkway roof's eave, 0.1 up: head height) | as above |
| **A / C village** | no rope: the hand bell (b.1) | | | | |

**Scale:** a grown-up's hands reach ~0.2 u up standing; the hook is at 0.13 (in reach), the window 3× the hands' height: the keeper never
reaches the top, only the rope's end with its sally (a red and cream grip, 0.04 long).

#### B88.c.1 Rules (rules, not beats)
- **Town only.** A box whose church look is A town or C town plays the rope in place of the hand bell; the villages keep b.1 unchanged
  (their bells are too small to read swinging). The Sim does not change: the same `RingBell` slot (5.6-5.9 h, the shrine-keeper), the same
  place (the church).
- **Seen, not read.** No caption, no text, no sound needed: the swing, the bronze notes and the rope's rise carry it.
- **The rope is outside and always drawn**, hooked beside the door between rings (★ Q1): no door-open state, the church day's door beats
  (B83.b) are untouched; the hook sits left of the door, clear of the B83 garland (over the door) and the lanterns (right).
- **Weather:** rain and snow ring the same (the keeper rings every dawn); the kid only comes in dry weather.
- **Offline:** nothing here is state. A returning Keeper never sees a "missed" ring.

#### B88.c.2 The beats

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| c.1 W **The bell rope at dawn** | the existing `RingBell` (5.6-5.9 h) of the shrine-keeper (`RoleType.Priest`) in a town box with a church: **often** (every day) | walks to the spot left of the door, turns side-on to the wall; **unhooks** the rope (the hands down to the hook, x 70, the hit at 0.35 s, then up over the head, x 155; 0.8 s); **four pulls** (★ Q2), each 1 s: **down** 0.4 s (arms 155/172 → 55, a knee bend: squash 0.94, lean 8; the bell swings out to +40° ★ Q3, the ring: a bronze note puffs over the bell) and **the rope's rise** 0.6 s (the arms go up with it to 172, the heels lift 0.008 at the top; the bell swings back to −32°); **the last rise lifts the keeper** 0.022 off the ground (★ Q4) and drops them back with a small squash; the bell settles (+12°, then still, 1.1 s); **hooks the rope back** (0.8 s, the rope carried to the hook); a step back, **a look up at the bell** (lean −18, 1.3 s) and a dust of the hands; goes about the day. At the door: ~7.8 s | R B87.c's rope and pull (`MarketPartScenes.Bell`: the rope's end in the hands, the bell piece's swing, the bronze note `CampFxKind.Chime`), `HouseUse`/`HouseThing`. N the unhook and hook, the rise on tiptoe, the lift, the bell as its own piece in `PiecesChurch`, the rope from a window (`HouseThing.hangFrom`) | **"Church: ring the bell rope now"** (a town church; a village one: the hand bell) |
| c.2 L **A kid covers the ears** (★ Q5) | during c.1: a kid of the keeper's household (or the nearest awake kid), dry weather, spring and summer; **sometimes** (1 dawn in 3) | walks along to the spot right of the door; from the first ring **the hands over the ears** (arms x 150, z ∓60, a look up), a scrunch at each ring (squash 0.93, 0.25 s); when the bell settles the hands come down and **a hop**; follows the keeper away | R `CampScenes3.EarsPose`'s hold (new as `BellKidEars`: the scrunches and the hop) | **"Church: ring the bell rope (kid along)"** |

Built as one pure builder, `ChurchBellScenes.BellRope(keeper, at, ChurchBellRope, after, kid, kidAt, t0)` with `ChurchBellRope.Of(look, lot,
outward, w, d)` for the spots (only the town looks have one: `ChurchBellRope.Has`). Effects (`ChurchBellFx`, count base 600): `RopeOff`,
`RopeOn`, `Ring` (value: which pull) for the view to swing the bell piece; a `Chime` at each ring.

#### B88.c.3 Reuse, new, AnimBench, tests
- **Reuse:** B87.c's whole kit (the rope's end held in both hands, the bell's tilt steps, the bronze note), `HousePieceScenes.Who`, the ears
  hold, the `RingBell` slot.
- **New, motion:** the unhook and hook, the rope's rise on tiptoe, the lift on the last rise, the kid's scrunch and hop.
- **New, look (after sign-off):** in `PiecesChurch` the swinging bell becomes its own small mesh with its pivot at the hanger (Norman: the
  front-left belfry bell; tiered: the ridge tower's bell), plus the rope (a thin line from the window to the hook, over the porch eaves in C)
  with its sally and the iron hook. The view swings the bell on `Ring` as WindView/the market hall swing theirs.
- **AnimBench (drawn, draft):** `b88c-norman` (keeper + kid), `b88c-stave` (keeper alone). render.py draws a `townchurch` (the Norman tower
  and nave, or the tiered stave church's walkway, aisles, nave and ridge tower; a stand-in, not the look) and the rope's sally.
- **Tests (AnimBench, pass):** the clips match the builder; every principle passes (hitNear 0.03 u at the unhook; react); nobody stands
  inside the tower, nave or walkway; the bell swings out once per pull (4); the rope's end stays in the hands and travels ≥ 0.09 u down and
  up; the last rise lifts the keeper; the rope ends on its hook and the bell still; the kid's hands go over the ears; only the town looks
  have a rope; the hook in reach, the keeper in front of the door's face and clear of the stave eave, the bell ≥ 0.6 up.
- **Tests (PlayMode, when built):** the cheat in a cached town box with each town look plays the beat and frees the keeper; in a village box
  the hand bell plays; the bell piece is back at rest after the beat.

#### B88.c.4 Open questions for the owner (★ = recommended, used in the draft clips)
1. **Where the rope hangs:** ★ outside, out of the little window over the door, its end hooked beside the door: the whole rope, the pull and
   the bell are seen together, and no door-open state is needed. Or: inside the tower, the keeper ringing in the open doorway (truer, but
   the rope hides in the dark door and the church needs a door that opens outside the church days).
2. **How many pulls:** ★ four (about 4.5 s; the draft's "4 swings at 1 Hz"). Or three (the market bell's count: the two bells read the same)
   or six (a longer peal, ~6.5 s).
3. **The bell's swing:** ★ ±40° (the market bell swings 25°, but the church bell is up at 0.6-0.75 and small on a phone) and the swinging
   bell drawn ~1.4× its #923 size (Norman r 0.0095 → 0.013) so the swing reads. Or 25° at today's size.
4. **The lift on the last pull:** ★ yes, 0.022 u, once per ring (the rope "takes" the keeper up; one cute beat). Or no lift: a plain pull.
5. **The kid:** ★ 1 dawn in 3, dry spring and summer days, a kid of the keeper's house (else the nearest awake kid): hands over the ears,
   a hop at the end. Or never (dawn: the kids are asleep), or every dawn.
6. **The tiered stave church's rope:** ★ out of the slit in the nave's front gable, lying over the two porch roofs to the walkway's eave by
   the door. Or down the roof's camera side from the ridge tower (longer, it lies along the steep roof).

**Not in this spec:** the village churches (the hand bell stays, decided 2026-12-07), a peal on church days or for a death (a later
issue if wanted), sound.

### B88.8 Sim slots and spots
- **Built (#923):** `ChurchLooks.MournLocal` (the mourners' spot: the graves' spot pushed 0.05 u past the nearer lot edge) →
  `SettlePlacePositions` `Remembering` index 1; index 2 is the church's middle, so `PeopleView` fans the mourners away from the church
  and faces them on the graves (`MournFan` 2.6 rad, `MournR` 0.12 u).
- **New (b.2):** one grave spot per grave (`ChurchLooks.Spec.graves`, lot frame) → a `Place.Land(PlaceKind.Remembering, 3 + i)` stand
  spot 0.06 u off the grave on the walkable side; the tend activity picks one at random. Every spot off path cells, off the door's
  0.06 u, and inside the box.

### B88.9 Debug cheats (one block "Church graves (B88)" in `View/SliceDebugPanel.cs`, beside #923's "Church look" row)
**"Church: mourn at the graves"**, **"Church: tend a grave"**, **"Church: visit the graves"**; the existing ring-bell cheat for b.1.

### B88.10 Reuse, new, AnimBench, tests
- **Reuse:** `Mourn`, `Kneel`, `Prop.Flower`, the echo flower, `RingBell` / `DollStyle.Bell`, B7's hold and reach, B2's hop, the
  `Grass` and `Snow` puffs, B57's dust-off.
- **New, motion (AnimBench first):** the kneel-and-lay at a grave; the cross straightened (two hands to one point); the folded-hands
  stand; the shush.
- **AnimBench can show** every doll's motion; it lacks a grave (proposed drawn kind `grave`: a mound with a cross or a stone).
- **Clips:** `b88-mourn` (a.1), `b88-tend` (b.2, summer and winter), `b88-visit` (b.3 + b.4). Each asserts motion: the flower leaves the
  hand at the mound; the cross's roll goes −8° → 0 at the hands' hit.
- **Tests (when built):** pure: every grave stand spot inside the box, off path cells, 0.06 u clear of the door; the tend picks only
  graves of the look drawn. PlayMode (the cached village box with a church): each cheat plays its beat and its people end free; no doll
  stands inside the church's walls.

### B88.11 Open questions for the owner
1. **The bell:** ★ keep today's hand-bell beat (b.1) now and make the bell rope (B88.c) its own later issue for the town churches. Or:
   the bell rope now (a bell mesh of its own and a door-open state, bigger); or the hand bell only, the tower's bell never moves.
2. **Graves and deaths:** ★ the 2-4 graves are the look, a death adds none (no state, no clutter as the town ages). Or: a new cross per
   death up to a cap (the yard fills: state and a save change).
3. **Where the mourners stand:** ★ just outside the church's lot by the camera-side graves (built: always reachable, never inside the
   church's walls). Or: in among the graves on the lot (closer, but the plan's walking would need the lot opened as walkable).
4. **The C looks' bunting:** ★ tied to the nave's front gable (built: the stave churches' turret sits mid-roof, too far back for a
   string from the square's poles). Or: to the turret (long strings across the roof).
5. **The tending:** ★ the shrine-keeper or the oldest grown-up, about 1 day in 3. Or: only on the remembering day after a death.

**Not in this spec:** the lychgate (owner: none), the yew's own use (a shade spot later), sound.

## B89. People use the new mills: turning the post mill into the wind, setting the cloths from the stage, kids on the ladder (#924, 2026-12-06)

**Status (2026-12-07, #930, branch `vs/930-mill-anims`): signed off 2026-12-07, built in game, AnimLab renders wait for the owner's
sign-off** (`F:/GameDev-media/anims-1207/b89/animlab/`; live requests `Tools/animlab/clips/930-b89*.json`; offline: `Tools/AnimBench/clips/b89-*`; the beats in `View/Beats/MillScenes.cs`, the uses in `View/CampLife.Mill.cs`, the mill's turn and
cloths in `View/WindView.cs`, the wind's swing in `Life/WindDrift.SwingAt`). Built differently from this spec: the dusk furl runs
17.4-17.9 h from CampLife (not a planner slot at 19.0-19.5 h: the first bedtimes are 19.2 h and no use starts after 18.2 h); the miller
pushes with his hands on the bar, facing along the way round (not his back to it); a second helping kid pushes on the miller's back; b.3
(the wave from the stage) and c.2's miller calling up are not built. Every number is [est] until the AnimLab render.
Original status: spec only, waits for the owner's sign-off; every number [est] until AnimBench and
AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab render per
approved clip → merge. Sources: the owner's mill picks (decisions.md 2026-12-07: "the turn-into-the-wind beat comes later", specced after
the port); research 37 §7 (the new uses the options offer); the pieces as ported on `vs/924-mills` (`View/PiecesMills.cs`);
B57.g/B57.h (the kids' sail uses, built in #695); `OpenSails` (dawn, `LifePlanner.Work.cs`); "seen, not read" (2026-11-06).

### The one thing, in a sentence
When the wind swings round, the miller puts a shoulder to the post mill's tail pole and walks the whole mill round to face it, a kid or
two pushing beside him; in the town the miller climbs to the smock's stage at dawn and sets the cloths sail by sail; and village kids sit on
the mill's ladder to watch the sails go round.

### B89.0 Where the parts stand (as drawn; lot units, the lot's middle is the mill's post, −z is the front where the sails are)

| Part | Mill | Where | Height | Spots it gives |
|---|---|---|---|---|
| **Tail pole** | post mill (village) | from under the body's back (0, 0.32, 0.085) down to the right-hand back corner (`Pieces.PostTailEnd` (0.1, 0.1, 0.15)), a push bar across its end | its end at 0.1 (a grown-up's hip) | the push spot just outside the end (0.12, 0, 0.19), facing along the bar; a helper's spot 0.05 to its side |
| **Ladder** | post mill | the back, from the door sill (y 0.34, z 0.125) to the ground at `Pieces.PostLadderFoot` z 0.166; 6 rungs 0.05 apart up the slope, 0.1 wide | rungs 0.05–0.29 | the bottom rung (a seat for 1–2 kids, 0.05 up), the 2nd and 3rd rungs (a climber's feet) |
| **Back door** | post mill | over the ladder's top, 0.07 × 0.14 | sill 0.34 | the miller goes in and out of the body here (the climb is at the back) |
| **Sack spot** | post mill | the front-left corner (−0.13, −0.14), (−0.085, −0.15) | ground | `MillWork`'s place stays the lot's door point at the front (unchanged) |
| **Stage** | smock mill (town) | a ring round the smock at y 0.16 (`Pieces.SmockStageY`), corners 0.19 out (`SmockStageR`), rails 0.05 high | floor 0.174 | 8 standing spots on it (one per side); the sails' tips pass 0.19 above the ground in front, so the front spot reaches each sail's lower end |
| **Winch** | smock mill | on the stage at the back (−0.01, 0.19, 0.152), the cap's tail pole ends on the back rail | 0.19 | the cap-turning spot (B89.a.3) |
| **Sail tips** | both | the post mill's lowest tip 0.22 above the ground, the smock's 0.19 (`MillLookTests`) | — | a sail's lower end is reachable from the ground only at the smock's stage and the post mill's ladder top |

### B89.1 Rules for every use here (rules, not beats)
- **The mill turns only in a beat, and stays turned.** Today the mill is fixed to its lot's yaw. B89.a needs the post mill's body and
  sails (and the smock's cap and sails) to leave the chunk mesh and turn as one, like the sails do now (`WindView`): a "mill body" mesh
  posed with a slow yaw about the post (the smock: about its axis, the cap only). The yaw is view state (`WindView`), saved nowhere: a
  reload faces the lot's front again. No sim data.
- **The wind's direction is new** (`WindDrift` has only a strength). Proposed: a slow direction drift by the box seed, a change every
  1–3 game days [est]; when it has drifted more than 35° from the mill's facing, the next free miller turns it.
- Nobody stands under the turning body or in the sails' sweep while the mill turns: the walk of the pole's end (a circle of r 0.19 about
  the post) is kept clear first, as B57.h keeps its circle.
- Kids join a work beat only as helpers who copy the grown-up (B85's rule), and never climb above the 3rd rung.

### B89.a Turning the mill into the wind (the tail pole; later, specced now)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| a.1 W **Into the wind (post mill)** | the miller (`RoleType.Miller`), by day, when the wind has swung (B89.1); **sometimes** (1–2 a game week; about one a visit) | walks to the pole's end, looks up at the sails (`LookUp` 0.6 s), lifts the push bar off its rest (arm x 70, 0.3 s), turns his back to it, leans in (lean 25, `Push`'s set), and **walks the pole round**: the pole's end follows a circle of r 0.19 about the post, 20–40° in 3–5 s (short steps, a little bob each); the body and sails turn with it (the yaw eases in and out, `Easing.InOutSine`); a creak is a 1-frame squash of the body (0.98, the house beat's settle). Sets the bar down, wipes the brow (a new 0.6 s pose: the forearm across the forehead), looks up once more | R `Push`, `LookUp`, `Easing`. N the mill body mesh and its yaw (B89.1), the pole's end as a hand target, the brow wipe | **"Mill: turn into the wind"** (sets a wind 40° off and plays it now) |
| a.2 W+L **Kids help push** | 1–2 kids near the mill when a.1 starts; **sometimes** (1 turn in 2 when kids are near) | run up, put both hands on the pole beside the miller (`HelpUp`'s two-hand reach, a kid's arm height 0.07), push with him in step (lean 30, the same circle, 0.05 inside him); one slips and sits down at the end (`Sit` 0.4 s, then up) and laughs (`Laugh` 0.6 s) | R a.1, `HelpUp`, `Laugh`. N — | with a.1 ("… with kids" if two are free) |
| a.3 W **The cap round (smock mill)** | the town's miller, the same trigger; **sometimes** | climbs to the stage (the door, then appears on the stage after ~3 s: the stair is inside, implied), walks round the stage to the winch, cranks it (a new crank: arm circles, r 0.02, 1.2 Hz, 4–6 s); the cap and sails turn 20–40° about the smock's axis, the tail pole's end sliding along the back rail; down and out of the door | R the stage walk (B89.b). N the cap mesh and its yaw, the crank | **"Mill: turn the cap"** |

### B89.b Setting the sail cloths from the stage (smock mill)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| b.1 W **Set the cloths at dawn** | the town's miller, `OpenSails` (5.7–6.3 h) moves from the door onto the stage; **often** (every working dawn) | climbs to the stage (as a.3); the sails stand still (WindView holds them, `Held` for this mill only) with one sail's lower end at the front; reaches up (arm x 150, `LookUp`), **unrolls the cloth** down the lattice (the sail's canvas grows from a furled strip to full over 1.2 s, top to bottom), ties it at the tip (arm x 90, two little tugs 0.2 s); steps back; the sails creep a quarter turn (2 s) to bring the next sail down; four times; then the sails are let go and start turning with the wind | R `OpenSails`'s time slot, `LookUp`, the reach. N the furled and set cloth (per sail, view-only: the canvas box scaled along its length), holding one mill's sails | **"Mill: set the cloths"** (dawn, plays it now) |
| b.2 W **…and furl them at dusk** | the same miller, a new `CloseSails` slot (19.0–19.5 h) [est]; **often** | the reverse: the sails slowed and held, each cloth rolled up the lattice (1 s), tied; the mill stands bare at night (a bare lattice reads as "closed" at 30 px) | R b.1. N the dusk slot | **"Mill: furl the cloths"** |
| b.3 L **A wave from the stage** | the miller on the stage, when a kid or a friend passes below; **sometimes** | stops, leans on the rail (B58.h's rail lean, arms on the rail 0.05 up), waves (`Wave` 0.8 s); the one below waves back | R B58.h, `Wave` | with b.1 |

The post mill has no stage: its miller keeps `OpenSails` at the front under the sails (as today), reaching the lowest sail's end from the
ground only when it hangs lowest (0.22 up: a grown-up's reach is ~0.26); B89.b is the smock's.

### B89.c Kids on the ladder (post mill)

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| c.1 L **Sit on the bottom rung and watch** | 1–2 kids 4+, by day, the mill idle (no a.1, the miller not climbing); **sometimes** (B57.g's rate, and B57.g picks the ladder 1 time in 3 when the ladder is on the camera's side) | climb onto the bottom rung (one hop +0.05, 0.3 s), sit facing out (the ladder's back), the head follows the sails over the body as in B57.g (±30° nods in step with the turn); swing the legs (B54.k); after 8–12 s hop down | R B57.g's nods, `Sit`, B54.k. N the rung seat (offset.y 0.05) | **"Kids on the mill's ladder"** |
| c.2 L **Climb to the 3rd rung and back** | one kid 6+, when c.1 is playing; **rarely** (1 in 4 of c.1) | climbs two rungs (B85's ladder climb, hands and feet alternate, 0.4 s a rung), looks out over the box (`LookUp` then a slow head turn ±40°), the miller (if near) calls up with a raised arm (`HipsPose` then `Point` down), the kid climbs down backwards and jumps the last rung (`Hop`) | R B85's ladder climb, `Point`, `HipsPose`, `Hop` | with c.1 ("… climb up") |

### B89.8 Sim slots and spots
All spots are **pure numbers from the builder** (`Pieces.PostTailEnd`, `PostLadderFoot`, `SmockStageY`, `SmockStageR`, the hubs), so a
new `Pieces.MillFace(PieceData, out MillFace)` (push spot, ladder rungs, stage spots, winch) reads them; no new save data.
**Sim changes (small):** the wind's direction (B89.1; `Life/WindDrift.cs`, pure and seeded), `OpenSails` on the stage for a town mill,
a dusk `CloseSails` slot (b.2), a "turn the mill" activity for the miller when the wind has swung (a.1, a.3). Nothing in the placement:
the mill's lot stays 0.36 square.

### B89.9 How often
| Use | How often | Seen in a 10–15 min visit |
|---|---|---|
| b.1 set the cloths, b.2 furl them | every working dawn and dusk (town) | if the Keeper looks at dawn or dusk |
| a.1 / a.3 turn into the wind | 1–2 a game week | about one |
| a.2 kids help, b.3 the wave, c.1 the ladder | 1 in 2 to 1 in 3 of their trigger | one or two |
| c.2 the climb | 1 in 4 of c.1 | rarely |

**No held moments, no camera move.** **One rare first** (#853): the first turn into the wind after a box's mill stands plays with a kid
helping if any kid is in the village (a.2), and the chronicle has no line (the mill's building line already exists).

### B89.10 Debug cheats (one block "Mill uses (B89)" in `View/SliceDebugPanel.cs`, beside #924's "Mill looks" row)
Each flies to the box's windmill, sets the hour it needs and says so when the box has no mill ("Jump: a village box" first):
**"Mill: turn into the wind"** (a.1, a.2 if kids are free), **"Mill: turn the cap"** (a.3; a town box or "Mill: smock mill"),
**"Mill: set the cloths"** (b.1), **"Mill: furl the cloths"** (b.2), **"Kids on the mill's ladder"** (c.1, c.2 with a second press).

### B89.11 Reuse, new, AnimBench, tests
- **Reused:** `Push`, `LookUp`, `HelpUp`, `Laugh`, `Sit`, `Wave`, `Point`, `HipsPose`, `Hop`, B57.g's nods, B54.k's swing,
  B58.h's rail lean, B85's ladder climb, `OpenSails`.
- **New, motion (AnimBench first):** walking a pole round a circle while leaning on it (a.1), the brow wipe (a.1), the crank (a.3), the
  reach and unroll (b.1).
- **New, look (view only):** the mill body / cap as its own mesh with a yaw (B89.1); the furled cloth per sail (b.1).
- **AnimBench can show** the dolls' motion and the pole's end as an `arc` object; **it lacks** the mill: a small `mill` drawn kind (a box
  on a post, a pole, four sail lines) would do, as B86 proposed `bench`/`post`/`rail`.
- **Clips:** `b89-into-the-wind` (a.1 + a.2), `b89-cap` (a.3), `b89-cloths` (b.1), `b89-ladder` (c.1 + c.2). Each asserts motion: the
  pole's end stays on its circle and the body's yaw follows it; the cloth grows on the sail the miller reaches.
- **Tests (when built):** pure: the push spot and the rung seats stay inside the lot's ring (`VillageGeo.ShadowMinR`); a.1 fires only
  after a swing of 35°+; b.1's held sails turn again. PlayMode (the cached village and town boxes): each cheat plays and its people end
  free; the mill's yaw is back to the lot's front after a reload.

### B89.12 Open questions for the owner (★ = recommended)
1. **What turns when the miller pushes the tail pole?** ★ The whole post mill (body, sails, pole) swings 20–40° about its post and stays
   there until the next turn (the body leaves the chunk mesh like the sails: one more draw call per mill). Or: only a nod (the pole
   moves a little, nothing turns; cheaper, but it reads as pushing a stuck pole).
2. **Does the wind get a direction?** ★ Yes: a slow seeded drift (a change every 1–3 game days), the mill turned when it is 35°+ off; the
   kids' shadow race and the smoke could use it later. Or: no direction; the miller turns the mill once a game week at random.
3. **Setting the cloths:** ★ the town miller sets them from the stage at dawn and furls them at dusk (b.1 + b.2: the sails stand bare at
   night). Or: dawn only (today's `OpenSails`), the cloths always set.
4. **Kids on the ladder:** ★ the bottom rung as a seat (c.1) and, rarely, a climb to the 3rd rung that the miller calls them down from
   (c.2). Or: the seat only, no climbing on a work ladder.

**Not in this spec:** the watermill (no box contains one: its uses wait until the channel shaping returns), sacks hoisted by the lucam,
sound (none: every beat reads with the sound off).
## B87. People use the new market: the propped shutter, the fish rack, the market bell (#922, 2026-12-06)

**Status (2026-12-07): spec signed off; built in game on `vs/928-932-anims` (MarketPartScenes, CampLife.Trades, cheats "Market parts (B87)"); the stall shutters and CV1's fish follow the hours (8-16 h; the catch 7-16 h). AnimLab renders (F:/GameDev-media/anims-1207/b87/animlab/) wait for the owner's sign-off.** Was: **Status: spec only, waits for the owner's sign-off.** Nothing is built and no clip exists; every number is [est] until AnimBench and
AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab render per
approved clip → merge. Sources: research 35 §5 (the new parts and their uses); decisions 2026-12-06 (market looks wave 1: AV1/CV1 in
the village, AT1/AT2 or CT1/CT2 in the town, stalls AS1/AS2/CS1/CS2 mixed 70/30); the pieces as ported on `vs/922-market`
(`View/PiecesMarket.cs`); B84 (the plaza's day: setting out at 8 h, packing up at 16 h, buying, the kids); B86's style.
**Not used:** the market cross (AV2 was not chosen), so no steps to sit on and no speaker on market day.

### The one thing, in a sentence
At 8 h a stallholder rings the hall's bell and the town's stalls open: each one props its shutter up over the counter and sets out the
goods; at 16 h the shutters come down again; in a C village the market store's keeper hangs the morning's fish on the rack by its gable.

### B87.0 Where the parts stand (as drawn; box units at scale 1 on a 0.54 × 0.40 lot, a bigger lot draws the same size)
The front is the counter or door side (−z). Heights from the ground.

| Part | Where | Size, height | Spots it gives |
|---|---|---|---|
| **Propped shutter, stalls** | AS2 and CS1: hinged at the stall's roof edge over the counter, propped out at about 104° on two thin props from the counter's front corners | 0.27 u wide, 0.085 u out; its edge ~0.235 u up (a grown-up's head is 0.213: it passes 0.02 over) | 1 prop spot (the stallholder, behind the counter, reaching up and out) |
| **Propped shutter, CV1** | the store's counter hatch (front, middle), the lower shutter folded down as the counter (top 0.1), the upper propped up at 62° | 0.21 u wide; hinge ~0.145 u up, the edge ~0.2 u | 1 spot behind the hatch (inside, seen through it) or before it |
| **Propped shutters, CT2** | three booth fronts under one roof, each a shutter counter with its upper board propped | 3 × ~0.15 u wide, edges ~0.2 u up | 1 prop spot per booth; the keeper walks out of the end door (right gable, B84.a's crate) |
| **Fish rack** | CV1: beside the right gable, outside the store (x +0.24 lot-local, turned 90°: its bar runs front to back), on the lot | a bar on two posts ~0.18 u up, 0.16 u long; 5 fish hang from it as drawn | 1 hang spot at its front end; 1 kid look spot in front |
| **Market bell, AT1** | a timber louvre on the ridge, the bell inside (seen through the louvre holes); a rope down the hall's back corner [new, view] | louvre top ~0.72 u | 1 ring spot at the rope's foot (the hall's left back corner, inside the lot) |
| **Market bell, CT1** | a white turret on the ridge with a shingle spire, the bell in its open belfry | belfry ~0.68 u, spire top 0.8 u | the same: 1 ring spot at the rope's foot |
| **Bell lantern, AT2** | an open lantern on the hipped slate roof (no bell drawn, ★ Q2) | top ~0.78 u | none unless Q2 changes |

**Scale note:** a grown-up doll is 0.213 u, a kid 0.145; hands hang at ~0.055 u, a grown-up on tiptoe touches ~0.25 u. The shutters'
edges are all inside that reach (the props are pushed up from behind the counter, never climbed to). The bells are far out of reach:
the ring is a rope pull.

### B87.1 Rules for every use here
- **Life, not staging.** No camera, caption, card or text. Each beat plays for people the plan already put there (B84's stallholders at
  8 h and 16 h, the C village's fish carrier), seen if the Keeper is looking.
- **The stalls never move in step:** each stall's shutter goes up 0–8 s (random) after its keeper arrives; the bell rings once, first.
- **Rain:** the shutters stay up (they are the stall's roof edge); the fish come in off the rack (taken down early, B87.b).
- **Night and rest:** outside 8–16 h a stall's shutter is drawn **down** (★ Q1), closing the counter's front; the CT2 booths too.
- **Kids stay safe:** never under a shutter while it is moving, never on the fish rack, never on a hall's roof.
- **Offline:** nothing is state. The shutters' up or down is the hour; the fish on the rack follow the day's catch (B42's rack count).

### B87.a The propped shutter (stalls AS2, CS1; CV1's hatch; CT2's three booths)
| | |
|---|---|
| Setting out (8 h, before B84.a's crate) | the stallholder stands behind the counter, reaches up with both arms (x 150, 0.4 s), pushes the shutter up from its hanging-down place (it turns from 0° to 104° in 0.8 s, ease-out, a small `Squash` at the top), then sets the two props one after the other (arm z ∓40, 0.3 s each; each prop `Pop`s in); dusts the hands (B54.c's clap-off, 0.4 s). Then B84.a as signed off |
| Packing up (16 h, after B84.a's crate goes back) | the same backwards: takes the props out (0.3 s each), holds the shutter's edge (arms x 150) and lets it down slowly (104° → 0°, 1 s, ease-in), a small `Dust` puff as it closes |
| CV1 | the same at the hatch, from inside: the keeper's head and arms seen through the hatch; the shutter goes up to 62° |
| CT2 | the keeper comes out of the end door with the crate (B84.a), props the three booths' shutters one after the other (left to right), then sets out the goods |
| AS1, CS2 (canvas) | no shutter: the stallholder **tugs the canvas straight** (arm x 140, a 3° `Jolt` of the canvas, 0.4 s) instead |
| 3-s read | "the stall opening (or closing) for the day" |

### B87.b The fish rack (CV1)
| | |
|---|---|
| Morning (after the boats, B42's rack keeper) | the keeper carries the `FishBasket` from the shore to the rack, hangs fish one by one on the bar (B54.x's `HangFish`, arm x 150, each fish `Pop`s and sways 5°); 2–4 fish, the day's catch above what is eaten |
| Selling | a shopper at the store's counter points at the rack (arm x 90 toward it); the keeper takes one fish down (arm x 150 → 60, the fish moves hand to hand, B84.c's hand-over) |
| Evening or rain | the keeper takes what is left down into the basket and carries it inside (the store's hatch) |
| Kids | a kid stops in front of the rack, pokes a fish (arm x 100; it swings 10°), runs off giggling (`Laugh`); 1 day in 3 |
| 3-s read | "fish drying at the market store" |

### B87.c The market bell (AT1, CT1)
| | |
|---|---|
| Who · when | the first stallholder to arrive, at 8 h, every market day (every day the plaza opens) |
| Beats | walks to the rope at the hall's back corner, takes it in both hands (arms x 150), pulls three times (each pull: arms down to x 60 with a knee bend, `Squash` 0.95, 0.35 s; 0.25 s back up); the bell in the louvre / belfry swings ±25° with each pull (a view-only rotation of the bell piece); a small `Notes` puff over the belfry each ring [N: a ring mark, the music note puff recoloured bronze] |
| Who looks | people within 1 u turn their heads to the hall (`LookUp`, 0.5 s) and the stallholders walk to their stalls (B87.a starts) |
| 3-s read | "someone ringing the bell to open the market" |
| AT2 | ★ Q2: no bell, the lantern stays a lantern; the first stallholder **claps twice** at the plaza's edge (`Clap`) instead |

### B87.8 Spots and pieces (what the view needs)
All spots are pure numbers from the builders' constants (as `Pieces.MarketDoorLocal` gives CT2's end door now): a new
`Pieces.MarketParts(MarketLook, w, d, out MarketParts)` (bell rope foot, fish rack hang spot, hatch spot) and the stall's shutter hinge
from `StallDesign`. The shutter and the bell become their own small pieces (a hinged mesh each, rotated by the view) so their motion
does not rebuild the chunk. **No new save data, no Sim change:** the bell is rung by whoever plays B84.a's 8 h beat first.

### B87.9 How often
| Use | How often | Seen in a 10–15 min visit |
|---|---|---|
| a. shutters up / down | twice a market day per stall | yes, if the Keeper is there at 8 h or 16 h |
| b. fish on the rack | every morning in a C village with a catch | usually (the rack stays full till evening) |
| b. kid pokes a fish | 1 day in 3 | sometimes |
| c. the bell | once a market day | about one a visit |

### B87.10 Debug cheats (one block "Market parts (B87)" in `View/SliceDebugPanel.cs`, beside "#922 Market looks")
Every cheat flies the camera to the part, sets the hour it needs and names the look; with the wrong look it says which one to force
(the "#922 Market looks" row exists).
- **"Market: ring the bell now"** (AT1, CT1), **"Stalls: shutters up"**, **"Stalls: shutters down"**, **"CT2: prop the booths"**,
  **"Fish rack: hang the catch"**, **"Fish rack: kid pokes a fish"**.

### B87.11 Reuse, new, AnimBench, tests
- **Reused:** B84.a–c, B42 / B54.x (`HangFish`, `FishBasket`), `LookUp`, `Clap`, `Laugh`, B54.c's clap-off, the hand-over (B7.b),
  puffs `Dust`, `Notes`.
- **New, motion (AnimBench first):** the two-handed push up and the slow let-down of a shutter; the rope pull with the knee bend.
- **New, look (view only):** the shutter as a hinged piece with a down pose (the counter's front closed); the bell as a swinging piece;
  the bell rope; the fish on the rack as a count.
- **AnimBench can show:** the doll's reach and timing, the shutter as an `arc` object turning about its hinge, the bell as a swinging
  object, the fish with `showAt` / `hideAt`. **It lacks:** a stall and a hall (grey dots today); a small `board` kind (a plank hinged at
  one edge) would do.
- **Clips:** `b87-shutter-up` (a + B84.a's start), `b87-shutter-down`, `b87-bell` (c, then the stallholders walk to the stalls),
  `b87-fish-rack` (b: hang, sell one, the kid). Each asserts motion: the hands reach the shutter's edge before it turns; the bell
  swings with each pull; each fish `Pop`s on the bar.
- **Tests (when built):** pure: the rope foot and the rack spot inside the lot and off the door; the shutter's swing stays inside the
  stall's footprint and StallFrontReach and clears a grown-up's head when up; down outside 8–16 h. PlayMode (the cached town box):
  each cheat plays its beat and its people end free.

### B87.12 Open questions for the owner (★ = recommended)
1. **The shutters at night:** ★ drawn down outside 8–16 h (the counter closed: the market visibly shut at night, the shutter's use read
   twice a day); or always up (as the approved renders show; no motion, the use is only the set-out tug).
2. **AT2's lantern:** ★ no bell (it stays a lantern, lit at night as drawn; AT2's market opens with a clap); or draw a bell in it and
   ring it like AT1 (one more swinging piece, the same beat).
3. **Who rings the bell:** ★ the first stallholder at 8 h (no new person, no Sim change); or the town's elder / reeve (a notable's daily
   job: reads as "the market is opened by the town", needs a Sim slot).
4. **The fish rack's catch:** ★ the C village's own fish (B42's rack keeper also serves the market store); or only on the rest day
   (a market-day sign, rarer).

**Not in this spec:** the hall's upper room (AT1, CT1: lit on evenings, nobody seen; a later gathering may use it), sound (none).

## B90. People use the shop counter: shutters down at 8 and up at 16, serving over it, a neighbour leans on it, kids shooed off (#925, 2026-12-07)

**Status (2026-12-07): spec signed off; built in game on `vs/928-932-anims` (ShopCounterScenes, CampLife.Trades, cheats "B90 Shop counter"); the counters follow the hours (8-16 h, the bakery hatch 7-14 h). AnimLab renders (F:/GameDev-media/anims-1207/b90/animlab/) wait for the owner's sign-off.** Was: **Status: spec only, waits for the owner's sign-off.** Nothing is built and no clip exists; every number is [est] until AnimBench and
AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab render per
approved clip → merge. Sources: the owner's trades call (decisions.md 2026-12-07 "Trades looks": every design used, the shop opening a
lit window at night); research 38 (the trades: the medieval shop's two shutters, the lower one folded down as the counter, the upper one
propped out as a canopy); CLAUDE.md "People use everything"; the counters as drawn on `vs/925-trades` (`View/PiecesTrades.cs`:
`Counter`, `ShutterCanopy`, `TradeLookFace`); B86's style and rules; "seen, not read" (2026-11-06).

### The one thing, in a sentence
At eight the shopkeeper unbolts the shutters and the lower one swings down onto its brackets as the counter, goods are set out on it;
people stop and are served over it (a coin across, a parcel back); a neighbour leans on its end to talk; kids who hang on it are shooed
off; at four the goods go in and the shutter swings up and is barred, and at night the opening is a warm lit window.

### B90.0 Where the counters stand (as drawn; lot units at the trades' render lots, shop 0.38 × 0.36, bakery 0.46 × 0.42)
The front is the door side (the lot's −z). x from the lot's middle (− left, + right); z from the lot's middle (the front wall's z is
given). A doll's chest is ~0.12 u up (a grown-up is 0.213 u), its hands hang at ~0.055 u.

| Counter | Design | Middle (x, z) · top · length | The door | Spots it gives |
|---|---|---|---|---|
| **Shop A1** (jettied, awning) | town, set A option 1 | (−0.059, −0.114) · **0.070** up · 0.152 long, 0.05 deep | x +0.104 (the wall at −0.092) | 1 keeper spot behind (inside, unseen: the keeper stands in the opening), 2 customer spots before it (x −0.10, −0.02, 0.07 u out), 1 lean spot at its left end |
| **Shop A2** (stone, shutters) | town, set A option 2 | (−0.067, −0.117) · **0.042** · 0.148 | x +0.094 | as A1; the upper shutter is propped out over it (a canopy 0.1 u up) |
| **Shop C1** (red boards, awning) | town, set C option 1 | (−0.062, −0.114) · **0.067** · 0.138 | x +0.090 | as A1 |
| **Shop C2** (store, porch) | town, set C option 2 | (−0.074, −0.122) · **0.043** · 0.134 | x +0.101, under the porch | as A1; plus the porch bench (0.154, −0.134), a seat for the leaner's partner |
| **Bakery hatch** (A1, A2, C1, C2) | town bakeries | x −0.116 … −0.125, z −0.103 … −0.112 · 0.044–0.074 · 0.10 long | x +0.011 … +0.026, **right of the hatch** (#925 moved it) | 1 customer spot; the bench of loaves before the hatch (x −0.095 … −0.116, z −0.17 … −0.18) |
| **Village shop** (A, C) | the set's village home with a counter under its front window | (−0.072, −0.110) A · (−0.091, −0.102) C · 0.08–0.09 · 0.07 long | x +0.061 A · +0.036 C | 1 customer spot, no lean spot (too short) |

**Scale note:** the dolls are bigger than the shops. A counter at 0.04–0.07 u is a doll's **hip to waist**, not elbow height: a grown-up
leaning on it bends (lean 15–20) with forearms flat, a kid's chin is just over the town counters (a kid is 0.145 u). The stone shops'
(A2, C2) counters are low (0.042): there a customer bends more to take a parcel. **One AnimLab check before build:** the keeper in the
opening is seen from the box camera (the opening is 0.12–0.13 u high; a doll is taller: the keeper stands **in** the opening, the head
under the lintel or the awning; if the head clips the awning in A1/C1, the keeper stays a step back and only the arms come out).

### B90.1 Rules for every use here (rules, not beats)
- **Life, not staging.** No camera, caption or card; each plays only for people the plan already sent to the shop (`ActivityKind.Shop`
  or a visit), seen if the Keeper is looking. **No text** (no bubble, no chronicle line).
- **Hours:** the counter is down **8:00–16:00 view time** and up otherwise (★ Q1). Up = the shutter closed over the opening, by day
  plain wood; at night the opening's window light shows round its edges (#896: the opening is a lamp). Down = the counter with its goods.
- **One beat per counter at a time;** the same beat never twice in a row; each starts 0–6 s (random) after its people arrive.
- **Rain:** serving goes on under the awning or the canopy (A1, C1, A2); C2's customers stand under the porch; leaners go home.
- **Kids stay safe:** never behind the counter, never on the awning or canopy; a shooed kid runs **away from the street**.
- **State:** none new. Down or up is the hour; the goods on the counter are drawn with it. Offline nothing changes.

### B90.a The shutters: counter down at 8, up at 16

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| a.1 W **Open up** · ~6 s | the shopkeeper (the lot's household grown-up, else any grown-up of the shop's family), 8:00 ± 0.3 h; **every day** the shop's keeper is home | comes out of the door, walks to the opening, **lifts the bar** (both arms x 100, a 0.02 u lift, 0.4 s), **swings the lower shutter down** (one hand on its top edge, arm x 60 → 20 as it falls 90° onto the brackets, `Back` 0.3 s, a small `Dust` and the counter `Jolt`s 1°); A2: then pushes the upper shutter up and out and sets its prop (arms x 160, 0.6 s, the canopy `Pop`s into place); goes in by the door and **appears in the opening** (step to the keeper spot, `Hidden` off) and sets out the goods one by one (arm x 50 forward, each good `Pop`s onto the counter, 0.35 s apart) | R `Jolt`, `Dust`, `Pop`, the door walk, `Hidden`. N **the shutter swing** (the counter mesh in two states and a 0.5 s hinge: a view-only part, like B86's bush) | **"Shop: open up now"** |
| a.2 W **Shut up** · ~6 s | the same keeper, 16:00 ± 0.3 h; **every day** | in the opening, takes the goods in one by one (each `Pop`s away into the arms); comes out, lifts the counter (both hands under its edge, arms x 20 → 100, lean 10, 0.5 s) and **swings it up** shut (`Back` 0.3 s, a knock: the wall `Jolt`s); A2: unprops and lowers the canopy first; drops the bar in (arms x 100 → 80, `hit` on the bar's seat); tugs it once to check (lean −5, 0.2 s); goes in | R a.1 reversed. N as a.1 | **"Shop: shut up now"** |
| a.3 W **The bakery's hatch** | the baker, 7:00 (before the shop: bread is early, ★ Q2) and 14:00 when the bread is sold; **every day** | a.1 and a.2 at the hatch, the goods being loaves from the oven side; at opening the baker also sets the bench of loaves (B58's loaves: three, `Pop` one by one) | R a.1, a.2, B58 | **"Bakery: open the hatch"** |

### B90.b Serving over the counter

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| b.1 W **Serve a customer** · ~5 s | a grown-up on a `Shop` errand (today they walk in at the door); with the counter down they stop at a customer spot instead; **often** (most shop visits 8–16) | the customer walks up, faces the counter; the keeper leans out (lean 15, `Hidden` off if not already); the customer **points** at a good (arm x 80 toward it, 0.5 s), the keeper **picks it up** (arm x 60, it jumps to the hand) and **holds it out**; the customer **puts a coin down** (arm x 50, a tiny gold `Coin` `Pop`s on the counter, 0.3 s) and **takes the good** (B7.b's hand-off over the counter: the arc 0.04 u high); the keeper sweeps the coin in (arm x 40 → 20, the coin away); a **nod** each (`NodPose`), the customer walks off with it (`PropSlot.Hand`) | R B7.b, `NodPose`, `PropSlot.Hand`. N the point at a good; the `Coin` (a 0.012 u disc, view only) | **"Shop: serve someone"** |
| b.2 W **A queue of two** | two customers within 0.3 u at once; **sometimes** | the second waits a step behind (0.07 u), shifts weight (B74's idle sway), looks at the goods; when b.1 ends steps up. Never more than two: a third walks on and comes back later | R B74's idle sway, b.1 | with b.1 (**"Shop: two customers"**) |
| b.3 W **The bakery's first bread** | the morning's first two customers at the bakery hatch (7:00–8:00); **often** | as b.1 with a loaf; the customer sniffs it (head down to it, 0.4 s, a happy squash 0.95 ↔ 1) before walking off; B58.c's kids wait by the door for the crust (it stays as it is, at the new door) | R b.1, B58.c | **"Bakery: first bread"** |

### B90.c A neighbour leans on the counter to chat

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| c.1 L **Lean and talk** · 10–20 s | a grown-up walking past (`Walk`, `Visit`) who knows the keeper (same street or kin), counter down, no customer; **sometimes** (about once a view day per shop) | stops, turns to the counter's left end, **leans on it** (lean 18, both forearms flat on it: arms x 70, the hands meeting, the hips back 0.02 u), the keeper leans out on the other side (lean 10); they chat (B7.a turned to each other, a `Laugh` once from either); a customer coming: the leaner **straightens and steps aside** (0.05 u, 0.3 s) to let them be served and leans back after; leaves with a small wave (`WaveSmall`). C2: the partner sits on the porch bench meanwhile | R B7.a, `Laugh`, `WaveSmall`, the step aside (B86.1's door rule). N **`CounterLean`** (forearms flat on a low top; AnimBench first, it differs from B58.h's rail lean: lower and forward) | **"Shop: a neighbour leans to chat"** |

### B90.d Kids shooed off

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| d.1 L **Hang on the counter** · ~8 s | 1–2 kids playing in the street near a shop with the counter down, no customer; **sometimes** (at most once a view day per shop) | a kid runs up, **hangs on the counter's edge** (both arms x 120 over it, the chin on the hands, the feet off the ground: offset.y +0.01, a slow swing ±4° at 1 Hz), looks along the goods; a second kid reaches for one (arm x 90 toward it, 0.5 s) | R B54.u's chin on hands, B54.k's swing. N the hang (a kid's arms over a low top, feet up) | **"Shop: kids on the counter"** |
| d.2 L **…and shooed off** | the keeper, 2–3 s after d.1 starts | the keeper leans out and **shoos**: both hands flap at them (arms x 60 ↔ 90 at 3 Hz, 0.8 s, a head shake ±10°); the kids drop off (`Squash` on landing), run off a few steps (`Run` 0.3 u, away from the street), **turn and look back**, one **giggles** (`Laugh` 0.5 s); 1 time in 3 the keeper then holds out something small (an apple, a crust: arm x 60) and the bolder kid runs back for it (B7.b at kid height) and away again | R `Squash`, `Run`, `Laugh`, B7.b. N **the shoo** (two hands flapping outward; AnimBench first) | with d.1 |

### B90.9 How often, at a glance
a.1 / a.2 every day per shop (twice a day: the town's clock in the shops); b.1 most visits in hours; c.1 about once a view day per shop;
d.1 + d.2 at most once a view day per shop. On a busy street (3+ shops in view) the beats stagger (B90.1), so the street never opens in
step.

### B90.10 Cheats (the debug panel, a "#925 Trade looks" row already exists for the looks; these go in a new "B90 Shop counter" row)
**"Shop: open up now"**, **"Shop: shut up now"**, **"Bakery: open the hatch"**, **"Shop: serve someone"**, **"Shop: two customers"**,
**"Bakery: first bread"**, **"Shop: a neighbour leans to chat"**, **"Shop: kids on the counter"** (each on the shop or bakery nearest
the middle of the screen, sets the hour if needed). The looks: **"This trade: next look"** (A1 → A2 → C1 → C2), **"All trades: A1 … C2"**
already exist (#925), so every design can be judged with every beat.

### B90.11 Reuse, new, AnimBench, tests
- **Reused:** B7.a, B7.b, B54.k, B54.u, B58 (the loaves), B58.c (the crust-wait at the new door), B74's idle sway, `NodPose`, `Laugh`,
  `WaveSmall`, `Run`, `Squash`, `Jolt`, `Dust`, `Pop`, `Hidden`, `PropSlot.Hand`.
- **New, motion (small, AnimBench first):** `CounterLean`; the shoo; a kid hanging on a low top; the point at a good.
- **New, look (view only):** the counter in two states (down with goods / up as a closed shutter) and the hinge swing between them; the
  `Coin`. Today the counter is drawn down at all hours (#925): a.* make it follow the hour.
- **Spots:** `Pieces.TradeLookFace` already gives the counter's middle, top and length and the door per design (#925); the customer,
  keeper and lean spots derive from it (0.07 u out, the ends ± length/2).
- **AnimBench can show:** the motions and timings, the hand-offs (`arc`), goods and the coin as plain objects. **It lacks:** a counter
  (a plank at a height: B86's proposed `bench` kind covers it) and a shutter (a `rail` that turns). Clips: `b90-open-shut` (a.1 + a.2),
  `b90-serve` (b.1 + b.2), `b90-lean` (c.1), `b90-shoo` (d.1 + d.2). Each asserts motion: the coin lands before the hand-off; the shutter
  ends flat at the counter's height.
- **Tests (when built):** pure: the counter is down exactly 8–16; the spots stay inside the lot and 0.06 u clear of the door; a `Shop`
  visit in hours ends at a customer spot. PlayMode (the cached town box): each cheat plays its beat and its people end free.

### B90.12 Open questions for the owner

1. **The shop hours:** ★ counter down 8–16 every day (the brief's hours), the opening a lit window at night. Or: closed on the day of
   rest (B83's church day) too; or open until dusk in summer.
2. **The bakery's hours:** ★ the hatch opens earlier (7–14: bread is early and sold out by afternoon). Or: the shops' 8–16.
3. **Who keeps the shop:** ★ the lot's household (a grown-up of the family that lives above it; the town homes over a shop are its
   family's). Or: the shop's worker the sim already has (a `BuildingType.Shop` job; today `LifePlanner` sends them to work at the market,
   `PlaceKind.Market`), who would then keep the counter instead, walking in each morning.
4. **The coin:** ★ a tiny gold coin on the counter (seen, cute; there is no money in the sim: it is a look only). Or: no coin (a nod and
   the parcel), to keep the box free of money.

**Not in this spec:** the village shop's counter beyond b.1 (it is short and rare: villages seldom build a shop), the guildhall (a
separate row: its tower door and banners), sound.

## B91. The smokehouse and the tannery: the town takes over the racks' work (#878, 2026-12-09)

**Status: DRAFT — awaiting owner sign-off.** Nothing is built and no clip exists; every number is [est] until AnimBench and AnimLab.
The look is not picked yet either: the spots below are for **option A of each building** (the recommended look: the smoke hut, the
tanners' yard), with what moves if the owner picks B in B91.11. Order (CLAUDE.md animation rule): the owner picks the looks and
signs off this spec → the port to `Pieces` → AnimBench until the motion is liked → one AnimLab render per approved clip → merge.
Sources: the owner's call (decisions.md 2026-12-01: in the town the fish rack, the hide rack and the drying mat go; a smokehouse and a
tannery take their work); research 25 (references, §3–§6 the uses, §8 the questions); the proposal renders and their script
(`F:/GameDev-media/building-looks/smokehouse-tannery/`, `smoketan.py`, `renders.md`); the rack beats this moves (B16.c, B17.c, B27,
B42.a–d); B86/B90's style and rules; "seen, not read" (2026-11-06).

### The one thing, in a sentence
In the town the catch no longer goes to a rack by the tents: the fisher carries the basket to the smokehouse, where the smoker splits
and salts the fish at a table, hangs the rods inside the smoking hut and keeps its fire going, and the berries dry on a tray in its
loft; the hides go to the tanners' yard by the water, where they soak in a row of pits, are scraped over a sloping beam and dry
laced on square frames; and the kids find both places too interesting (the smoke to run through, the smell to make faces at).

### B91.0 Where things stand (option A of each, lot units on a 0.46 × 0.40 lot)
The front is the lot's −z (the camera side); x from the lot's middle (− left, + right), z from the lot's middle. A grown-up is 0.213 u,
a kid 0.145 u; a doll's hands hang at ~0.055 u. Doors are drawn ≥ 0.18 u high, so #935's shared headroom rule never takes a doll under
85 % here.

| Building | Part | Where (x, z) · height | Spots it gives |
|---|---|---|---|
| **Smokehouse A** (the smoke hut) | the hut | x −0.175 … 0.045, z −0.055 … 0.165; walls 0.21, the ridge ~0.45; **the door** in the front gable at x −0.065 (0.09 wide, 0.185 high), open | 1 door spot (just inside: the hang and the check), 1 fire spot (inside the door, crouched at the embers, z −0.02) |
| | the loft hatch | in the front gable over the door, ~0.3 up; the ladder's foot at (0.01, −0.14) | 1 ladder spot (a grown-up climbs 3 rungs to the tray) |
| | splitting table | (0.125, −0.125) · top 0.074 · 0.125 long | 1 smoker spot behind it (facing the camera), the fish basket at its foot |
| | brine tub · salt sack | (−0.15, −0.135) · rim 0.04 · sack (−0.195, −0.08) | 1 spot at the tub |
| | the draining rod | two forked sticks at (−0.12 … −0.03, −0.15), 0.1 up | 1 spot (the rod is lifted off and carried in) |
| | the warm-wall bench | along the left wall, x −0.205, z −0.08 … 0.09, seat 0.045 | 3 seats, facing left (the camera's side) |
| | alder logs · chip basket | along the right wall (0.085, −0.02 … 0.07) · basket (0.085, −0.085) | the fire's fuel: pick up one log, one handful |
| **Tannery A** (the tanners' yard) | the three pits | lime (−0.172, −0.075), bark (−0.07, −0.075), liquor (0.032, −0.075); 0.086 square, the rim 0.026 up | 1 spot at each pit's front rim; the bark pit's rim is the tread spot |
| | the scraping beam | low end (0.075, −0.175) on the ground, high end (0.2, −0.135) at 0.095 on two legs | 1 scraper spot at the high end, facing +x and down the slope (Jost Amman's pose) |
| | two stretching frames | (0.05, 0.13) and (0.158, 0.11), upright, leaning back 6–8°; the hide's middle ~0.12 up | 1 lacing spot before each |
| | the lean-to | x −0.205 … −0.025, z 0.075 … 0.185, the eave 0.215; two hides hang from its pole; the bench inside (−0.115, 0.15), seat 0.045 | 2 seats; the hides are the hide-and-seek cover |
| | bark heap · block and mallet | (0.11, 0.0), ~0.04 high · block (0.19, −0.03) | 2 seats on the heap (L6); 1 spot at the block |
| | folded leather · the long pole | pile (0.0, 0.03) · the pole leans on the lean-to's right post | the take-down spot |
| | the water | behind the lot (+z), the pond's edge | the wash spot (L5) at the bank behind the frames |

### B91.1 Rules for both buildings (rules, not beats)
- **Town only.** Both stand from the town era (★ Q4: one of each per town). In the town there is **no fish rack, no hide rack and no
  drying mat** (★ Q3: the hide rack goes too); their work beats play here instead (B91.a, B91.c), and the racks leave on the day the town
  comes (B91.e, ★ Q7).
- **Who:** no new job card (★ Q5). The **smoker** is the fish chain's rack keeper (`RackKeeper`) carried on; the **tanner** is the hide
  scraper of B42.a carried on; helpers are any grown-up of the tanner's or smoker's household.
- **Life, not staging.** No camera, caption or card, no bubble or chronicle line; each plays only for people the plan already sent
  there, seen if the Keeper is looking.
- **The smoke shows while fish hang** (as #429): slow grey puffs from both gable gaps and two along the ridge, thicker for 10 s after the
  fire is fed (a.5). No fish hanging: one thin puff now and then (the embers kept in).
- **One beat per building at a time;** the same beat never twice in a row; each starts 0–6 s (random) after its people arrive.
- **Kids stay safe:** never inside the hut, never up the ladder, never on a pit's rim (except the dare's peek from the front rim,
  d.2), never on a frame; a shooed kid runs **away from the water**.
- **Rain:** the smoking goes on (the fire is inside); the yard work under the sky waits; the tannery's people sit under the lean-to.
- **The meat thief** (#442, B22) was cut on 2026-12-03 (owner); nothing of it moves here.
- **The C village market's fish rack** (B87) is a village thing and is not touched.
- **State:** the counts are the racks' today (`FishDry`, `HidesDrying`, the mat's months); a beat never moves a count except a.7, a.8,
  c.8 and b.1 (one fish, as B42.d).

### B91.a The smokehouse: work
3-s read: **"they hang fish in a smoking hut and keep its fire going"**.

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| a.1 W **Catch in** · ~4 s + the walk | the fisher, after each fishing block; **every catch** | walks the `FishBasket` from the pond to the splitting table (the FishChain carry, its destination moved from the rack to the table), sets it down at the table's foot (arms x 40 → 10, the basket `Jolt`s) | R the FishChain carry (`FishDest` = the smokehouse) | **"Catch to the smokehouse"** |
| a.2 W **Split** · 1 s a fish, 3–5 fish | the smoker, at the table after a.1 | takes a fish from the basket (arm x 40 → 80, it jumps to the hand), lays it on the table, **three quick strokes** with the knife (arm x 100 ↔ 70 at 3 Hz, 1 s), the fish `Pop`s flat and open (the split shape: two halves) | N **the split** (small: an arm beat and a prop swap) | **"Split and salt now"** |
| a.3 W **Salt** · ~2 s | the smoker, after a.2 | carries the split fish to the tub, drops them in (a `Ring` on the water); or a hand into the sack and a sprinkle over the table (B17.c's spread at half the swing) | R `Pop`, `Ring`, B17.c's spread | with a.2 |
| a.4 W **Hang** · 0.6 s a fish | the smoker, after the salt (and the morning after a.1 if late) | lifts the draining rod off its forked sticks, carries it in (`Hidden` at the door's middle), **inside the door hangs** it (arm x 150, 0.6 s a fish, the fish `Pop`s onto the front row), out again | **R HangFish (B16.c)** | **"Hang the rods now"** |
| a.5 W **Feed the smoke** · ~6 s | the smoker, morning and evening while fish hang | crouches at the fire spot inside the door, puts in an alder log from the stack (carried from the right wall), then a handful of chips from the basket; the smoke thickens 10 s (the puff rate ×2); stands and **fans** (B16.c's fan, 2 s) | **R `FeedFire` (ChoreBeats.Feed) + B16.c's fan** | **"Feed the smoke now"** |
| a.6 W **Check** · ~3 s | the smoker, once a day | lifts one fish off a rod, presses it with a thumb (arm x 90, the fish squashes 0.9), sniffs it (head down, three quick nods), nods and hangs it back; 1 time in 3 it goes into the basket instead (done) | R the dog's `Sniff` on a doll [est], `NodPose` | **"Check a fish"** |
| a.7 W **Take down** · 0.4 s a fish | the smoker, when `FishDryOn` > 0 | **TakeDownFish** into the basket at the door, carries it to the stash / the town's store | **R TakeDownFish (B16.c, B42.a)** | **"Take down the smoked fish"** |
| a.8 W **Meat** · ~5 s | a hunter, after a deer hunt's carry home (B13.b) | brings meat strips over the shoulder to the hut, hangs them on the middle rod beside the fish (arm x 150, 0.5 s a strip; brown strips 0.06 × 0.015 u, as B42.a) | R B42.a's meat on the rack, moved | **"Meat to the smokehouse"** |
| a.9 W **Berries to the loft** · ~8 s; **sack** · ~6 s | a gatherer, the mat's months (`SpreadMonth` late summer; `SackMonth` early autumn) | climbs the ladder 3 rungs with the basket (+0.09 u, 0.4 s a rung), **tips** it onto the tray in the hatch (B5.a's tip) and **spreads** (B17.c, 2 s, from the ladder: arms only); the tray's purple darkens over the days. Autumn: fills the `Sack` at the hatch, comes down the ladder with it on the shoulder, carries it to the stash | **R B17.c**, B5.a's tip; the ladder climb from B54.p | **"Berries to the loft now"** (press again: **"Sack the loft"**) |

### B91.b The smokehouse: life

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| b.1 L **A kid sneaks a fish** | a kid near the take-down basket by the door; **rare** (1 day in 4), at most one fish a day | B42.d as built: on tiptoe takes one from the basket, runs; the smoker turns, chases 0.4 u, gives up hands on hips and laughs; the kid shares it with another kid behind the hut (both `Taste`) | **R B42.d**, moved | **"Kid sneaks a fish (smokehouse)"** |
| b.2 L **Kids run through the smoke** | two kids playing near, a still day, the smoke thick (after a.5); **sometimes** | they chase each other through the plume at the front gable, **flap their arms in it** (arms z 70 ↔ 20 at 3 Hz, 1 s), one stops and coughs (three small bows, 0.6 s), both `Laugh` and run on | R `Run`, `Laugh`. N **the flap and the cough** (small) | **"Kids run through the smoke"** |
| b.3 L **The warm wall** | grown-ups, cold months (late autumn to early spring), evenings; **often** in winter | sit on the bench along the hut's side, hands out to the wall (arms x 60, palms on it, 1 s, then in the lap); an old one dozes (B44.b's nap against the wall) | R `Sit`, B44.b | **"Warm wall now"** |
| b.4 L **A smoked fish shared** | the smoker at a.7, someone sitting on the bench; **sometimes** | the smoker holds one fish out (B7.b's hand-over), the sitter tears it in two (both hands apart, 0.3 s, the fish splits), gives half back; both eat (`Taste`) | R B7.b, `Taste`. N the tear (a prop split) | **"Share a smoked fish"** |
| b.5 L **The smell** | anyone walking past within 0.3 u while the smoke is thick; **sometimes** | stops at the yard's edge, lifts the head, sniffs (three quick nods up), smiles (`NodPose`), walks on | R `Sniff` + `NodPose` | **"Sniff the smoke"** |
| b.6 L **The pup** | the town's dog, if one lives there, fish on the table; **rare** | creeps to the table, front paws up; the smoker shoos (B90.d's shoo), the dog drops and trots off (B56's "shooed off the meat") | **R B56**, B90.d's shoo | **"Pup at the fish table"** |

### B91.c The tannery: work
3-s read: **"they soak hides in pits, scrape them on a beam and stretch them on frames"**.

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| c.1 W **Hide in** · ~3 s + the walk | a hunter, after a hunt that brings a hide (`HidesDrying` +1) | carries the rolled hide on the shoulder (`Hide` prop) to the lime pit, **drops it in** (arms x 120 → 40, a `Ring`, the white top ripples) | R `Ring`. N the shoulder roll (the `Hide` prop rolled) [est] | **"Hide to the pit"** |
| c.2 W **Stir the lime** · ~3 s | the tanner, mornings | takes the long pole from the lean-to, pushes and turns the hides (two-handed, lean forward 20 and back, 1 Hz, 3 s; a `Ring` each push) | R the cook's stir (B30), scaled to the pole | **"Stir the lime"** |
| c.3 W **Lift and drape** · ~2 s | the tanner, when a hide is due | the pole hooks a hide out (`Back` ease, 0.5 s), it drips (a `Ring` under it), the tanner hauls it over the beam's high end (arms x 130 → 60) | N the lift (a pole-and-hide prop beat) | with c.4 |
| c.4 W **Scrape at the beam** · 6 s | the tanner, after c.3; **every work morning** while a hide is in | leans over the beam, the two-handed knife in both hands, **long strokes down the slope** (arms x 120 → 60, 1 Hz, 6 s); tufts of hair fall (a `Chips` puff in `Hide` brown each stroke) | **R ScrapeHide (B42.a)**, the `Hammerstone` swapped for the two-handed knife | **"Scrape at the beam now"** |
| c.5 W **Bark** · ~5 s | a helper, a few times a day | breaks a bark slab on the block with the mallet (`Hammer`, `Chips`), gathers the pieces in an armful and tips them into the bark pit (B5.a's tip) | R `Hammer`, `Chips`, B5.a's tip | **"Bark into the pit"** |
| c.6 W **Tread the pit** · ~3 s | the helper, sometimes after c.5 | steps onto the bark pit's front rim and treads in place (knees up, slow, 4 steps, 0.7 s each), the brown top dents (a small `Squash` on the patch) | N the tread (from the walk cycle) [est] | **"Tread the pit"** |
| c.7 W **Stretch** · ~4 s | the tanner, when a hide comes out of the liquor | lifts it with the pole (as c.3), carries it to a frame, **laces the four corners** (a hand to each corner, 0.5 s each), the hide snaps flat (`Jolt`) | R `Jolt`; built from B16.c's hang | **"Stretch a hide"** |
| c.8 W **Take down** · ~3 s | the tanner, when dry | unlaces it, folds it twice (arms in, 0.4 s each, the hide `Pop`s smaller), lays it on the folded pile; the pile is carried to the stash / the weaver's and cooper's workshop row when there are three | R the hide rack's folded pile and take-down | **"Take down the leather"** |

### B91.d The tannery: life

| # | When · who · how often | Beats | Reuse · new | Cheat |
|---|---|---|---|---|
| d.1 L **Noses pinched** | kids walking past within 0.3 u; **often** · grown-ups **sometimes** | kids put both hands to the face (arms x 150, elbows in), run past the yard, stop beyond it and `Laugh`; a grown-up only walks a little faster, head turned away (yaw 25 for 1 s). Fond, never at the tanner (★ Q6) | R `Run`, `Laugh`. N hands to the face | **"Kids hold their noses"** |
| d.2 L **The dare** | 2–3 kids; **sometimes** | one creeps to the lime pit's front rim (B31.b's creep), peers in (lean 25, 1 s), jumps back when the tanner turns; the others cheer (arms up, hop) | **R B31.b** (and #404's dare) | **"Kids' dare at the pits"** |
| d.3 L **Drum on a hide** | a kid, a dry hide on a frame; **sometimes** | taps the stretched hide with both hands (B54.i's drum at 4 Hz, the hide `Jolt`s each tap), another kid hops in place; the tanner shoos them (B90.d's shoo) | **R B54.i**, B90.d | **"Kid drums on a hide"** |
| d.4 L **Hide and seek** | kids in a hide-and-seek game; **sometimes** | the hider ducks behind the hanging hides in the lean-to (B42.b's duck-under, then still); the hides sway when found | **R B42.b**, the game's cover | **"Hide behind the hides"** |
| d.5 L **The tanner washes** · ~5 s | the tanner, end of the work day | kneels at the bank behind the frames, scrubs the arms (arms x 60 ↔ 40, 2 Hz, 2 s, `Droplets`), sniffs one arm, pulls a face (a head shake ±10°), scrubs again | R `Droplets`, B4's kneel at the water. N the arm sniff [est] | **"Tanner washes up"** |
| d.6 L **Break on the bark heap** | the tanner and a helper, midday; **often** | sit on the bark heap with a cup, chat (B57.i at the mill's log pile) | **R B57.i** | **"Break on the bark heap"** |
| d.7 L **Show the leather** | a neighbour passing; **sometimes** | the tanner holds up a finished piece from the pile (arms x 110, 1 s), the neighbour feels it (arm x 60, a rub) and nods | R `NodPose`, B58's show-off [est] | **"Show the leather"** |
| d.8 L **Sit on the bench** | anyone tired from the yard, or the tanner's household in the evening; **sometimes** | sit on the bench under the lean-to, under the hanging hides, chat (B7.a) | R `Sit`, B7.a | **"Sit at the tannery"** |
| d.9 L **The dog** | a dog, if any, scraps under the beam; **rare** | sniffs under the beam, is shooed (B90.d), trots off | R B56, B90.d | with b.6 (**"Pup at the fish table"** picks the nearest) |

### B91.e The day the racks go (★ Q7: build it)
At the first quiet hour after the town's smokehouse stands, two grown-ups take the rack down as in **B27** (the rack is taken down and set
up again, `RackMoveBeats`): they lift the last fish off into the basket, pull the poles and **carry them to the smokehouse**, where the
bar becomes a rod in the hut (it is drawn there from then on). The same for the hide rack to the tannery (the pelts over the shoulder,
laced onto the frames: c.7) and the mat rolled up and carried up the ladder to the loft (a.9's climb). Never all three at once: one a day,
the fish rack first. Offline (the town came while away): the racks are simply gone. Reads: "the rack is being carried to the new
building". Cheat: **"Town comes: the racks move"**.

### B91.9 How often, at a glance
a.1–a.4 with every catch; a.5 twice a day while fish hang; a.6 once a day; a.7 when dry; a.9 twice a year. c.2 and c.4 every work morning
with a hide in; c.5–c.7 a few times a day; c.8 when dry. Life: b.3 and d.6 often (in their season or at midday), d.1 often for kids, the
rest sometimes or rare, at most once a view day each per building.

### B91.10 Cheats (a new "B91 Smokehouse and tannery" row in the debug panel, `// #878`)
**"Smokehouse now (jump to a town)"**, **"Tannery now (jump to a town)"**, then a.1–a.9, b.1–b.6, c.1–c.8, d.1–d.8 as named above, and
**"Town comes: the racks move"**. Each acts on the building nearest the middle of the screen and sets the hour or the season if the beat
needs it. The camp's **"Smoke the rack now"**, **"Drying mat now"**, **"Tend the racks now"** and **"Path over the hide rack"** answer in
a town with a pointer to these (as `CampLife.Berries.cs` already does for the mat). The looks: **"This building: next look"** (A in set A
colours → A in set C colours → B …) so every option can be judged with every beat until the port picks one.

### B91.11 If the owner picks B
- **Smokehouse B** (the chimney smokehouse): the hang, the check and the take-down happen **at the hearth hatch** on the chimney's front
  (x 0.125, z −0.01, the rods 0.11–0.17 up) instead of inside a door; a.5 feeds the hearth from the front, and the smoke rises only from
  the chimney's top (~0.62 up); a.9 is done **in the slatted lean-to** on the left (no ladder: the trays at 0.04–0.12 up, the spread at
  arm's height); b.2 (run through the smoke) has no low smoke to run through: it becomes **kids watch the plume** (necks back, point up);
  b.3's warm wall is the chimney's foot (no bench drawn yet: one would be added).
- **Tannery B** (the tanner's house): c.1–c.2 at two **round vats** (x 0.15, z −0.13 and 0.165, −0.035) instead of three pits; c.4 at the
  beam under its little roof (x 0.1 … 0.2, z 0.07 … 0.13); c.5–c.6 have no bark pit (bark goes into a vat; no tread); **c.7 and c.8 move
  indoors**: the hides are carried in at the door and reappear on the loft's rail (0.4 up), a step the camera does not see; d.2's peek is
  at a vat's rim, d.3 has no frame (cut), d.4 has no lean-to (cut); d.8's bench is by the door.

### Open questions (research 25 §8; the defaults ★ are mine)
1. **The village gap** (the fish rack already stops at the village): ★ **the rack smokes in the village too** until the smokehouse comes
   (a one-word change to `FishRackOn`), so the camp's rack grows into the village's and then moves into the smokehouse on B91.e's day.
   Or: the village eats fresh fish and the smokehouse is the first smoking since the camp.
2. **The tanner workshop** (the town already draws one): ★ **the tannery replaces it**; the workshops are weaver and cooper.
3. **The hide rack in the town:** ★ **it goes with the town**, like the fish rack and the mat.
4. **One of each, or more?** ★ **one of each per town.**
5. **Who works there:** ★ **no new job card**: the rack keeper becomes the smoker and the hide scraper the tanner.
6. **The smell** (d.1): ★ **in tone**: kids pinch their noses and laugh, grown-ups only walk a little faster; never aimed at the tanner.
7. **The move day** (B91.e): ★ **build it** (B27 exists; it tells the player where the work went).

**Not in this spec:** the port to `Pieces`, the placement rules in `Sim/Settle` (research 25 §5: the smokehouse by the fishers' shore and a
little apart from the homes; the tannery at the town's edge by the water, far from the well and the square), the save migration, sound.

---

## B92. The village fair dance: small rings and couples (#979, 2026-12-12)

*From the village on, nobody dances one big ring round a fire any more: the green and the plaza in front of the church door fill
with a little fair, small rings and couples dancing to the same tune, a few people clapping at the edge.* Owner, 2026-12-12
(research 39 §4). The camp keeps B2.e's big ring round its fire.

| | |
|---|---|
| Who | the dancers split into **couples** (2) and **small rings** (3 to 5), alternating couple, ring, couple...: 7 → couple, ring of 4, watcher; 8 → couple, ring of 4, couple; a leftover 1 becomes a **watcher**, a leftover 3 a ring of 3. In the game the planner puts partners together and the kids in a ring of their own |
| Where | the groups spread from the middle outwards on a sunflower spiral, 0.6 u apart, so no two touch; the watchers stand on the outside, facing the middle |
| The tune | one 0.5 s beat for everyone (one tune), 24 beats of dancing, then all stop and clap together (`Cheer`, 1.5 s, the end beat), then again |
| Small ring | B2.e's ring at r = 0.17 + 0.02 × (n − 3) u: hands joined (arms out, z ∓95), a hop on each beat, turns 40°/s and reverses every 4 beats; **each ring steps in with arms up on its own bar** (each ring 4 beats after the one before), so the rings never all do the same thing at once |
| Couple | face to face, right hands joined (right arms x 70), turning round each other (orbit r 0.08 u, 90°/s, a small hop 0.015 u); every 8 beats they **step apart** to orbit r 0.13 and back (2 beats, arms out to the joined hand); every 16 beats **a twirl** (each couple's figures 4 beats after the one before): the orbit stops, the lead lifts the joined hand high (right arm x 160) and the other turns once under it (360° in 2 beats) |
| Watcher | stands at the edge facing the middle, claps on every other beat (`Cheer` arms, small), and cheers with the rest at the end |
| 3-s read | "a village fair: people dancing in little groups and pairs" |
| Cheat | **"Fair dance now"** (the village's dance at the plaza in front of the church door, else the green) |
| Replaces | B2.e's big ring for `Dance` in a village or a town (weddings' and feasts' dancing, the festival); the camp keeps B2.e |
| Clips | `979-fair-dance` (8 dancers: 2 couples, a ring of 4) and `979-fair-dance-7` (a couple, a ring of 4, a watcher). **Approved** by the owner, 2026-12-12 ("perfect for the dance"); AnimLab look check once it is wired into the village |

## B93. The village supper at the long table, the pot on its cooking stand (#986, #979 follow-up, 2026-12-12)

**Status (2026-12-12): signed off by the owner** ("Clips are good, go with your picks": the four clips approved, every ★ answer in B93.12
taken). Clips `979-stand-light`, `979-lay-bowls`, `979-ladle-call`, `979-table-snow` (the poses: `View/Beats/SupperTableScenes.cs`).
**Changed 2026-12-13 (owner: the table needs to be put away):** Q2 reversed. The table is out only for the pot supper and the feasts,
carried out before by B83.c's carry-out and put away after by the same carry backwards (new clip `986-table-away`, **signed off by
the owner 2026-12-13**: putting the table away is fine); the stand and the pot stay out (Q1, Q3 unchanged), with the embers, the rake, warm hands and the drum. The table's
own uses happen only while it is out (B93.d), and the snow sweep moves to a snowy pot night (B93.e).
Was: spec only. Every number is [est] until AnimLab. Order (CLAUDE.md animation rule): this spec → owner sign-off → AnimBench until the motion is liked → one AnimLab
render per approved clip → merge. Sources: research 39 §4 (the fire's uses, signed off 2026-12-12: "the big-pot supper → the long
table on the new plaza part, with the pot on its own small cooking stand"); #979 as merged to dev via #985 (no fire on the village
green; the cook stirs at home; the pot supper is eaten on the green for now); B30 (the stew pot's day), B9 (meals), B54.r/s (the
long table), B74 (the feast at the long table), B83.c (the table on the church square), B92 (the fair dance on the forecourt).

**Today (dev, 133b7e79):** on a "one big pot" night (#589, `SupperPick.Pot`) everyone eats on the green at `gather`, but there is
no pot to see: `MealDirector` draws its pot only beside a camp fire, `CampLife.Props`'s `BigPotAt` is camp only, and the village
cook (`LifePlanner.Work.cs`, `CrowdCook`) stirs at `p.home` all day. A pot supper with no pot and no table reads as a crowd
standing on the grass.

### The one thing, in a sentence
On a big-pot night in a village or a town, the pot simmers on its cooking stand on the church's forecourt, the kids lay the bowls
along the long table, the cook bangs the ladle on the pot and everyone sits down both sides and passes the bowls along.

### B93.0 Where the table and the stand stand (rules, not a beat)
| | |
|---|---|
| Where | on the **church forecourt** (`Settlement.ChurchForecourt`: the strip from the church door to the green's rim, kept from the founding, so it is there **before the church is built** too), or on the church square it becomes once the church stands (`ChurchSquareLotId`, up to 1.1 u wide where the ground is free) |
| The door lane | a lane 0.15 u wide from the church door (or the kept ground's door spot) straight to the green's rim stays clear: the table stands beside it, never across it, so the church days, the wedding rows (B83.d) and the walk in and out keep their way |
| The table | the long table of B74 (one table: the feast's table is this table), **out only for the pot supper and the feasts** (owner 2026-12-13; see "The table's hours" below), its long side along the forecourt's long side, as near the camera's side of the lane as fits [est]. 0.44 u plus B74's boards, up to 0.92 u, 0.1 u wide, a bench along each side (0.04 u wide, 0.05 u off the table) |
| The stand | the cooking stand at the table's **head** (the end toward the green), 0.12 u off it: three iron legs 0.14 u high over a ring of five stones (r 0.06 u), the pot hung under the apex (the pot is B30's, R, the same size) |
| Fit | if the forecourt is too short for the table along it (the shortest kept forecourt is 0.22 u deep), the table turns to lie across the forecourt's green end, the lane still open past its foot; if even that doesn't fit, it stands on the green's rim beside the forecourt [est]. **Old centres** (a box founded before #979, no kept ground): on the old church square if there is one, else on the green beside the well, clear of the well's ring |
| Look first | the build starts with top-down renders over the reported seed and two others (table, stand, lane, the well's ring), signed off before any clip or test batch |
| The table's hours (owner 2026-12-13) | **carried out** by four grown-ups and two kids (B83.c's setting up, `ChurchScenes.TableOut`, R) at 16.6–17.9 h on a pot day and 9–10.5 h on a feast day, from where it is kept: the church (its door) or, with no church yet, the nearest barn, house or hall; **put away** after (B83.c backwards, `ChurchScenes.TableAway`, N: the benches in one each, then the halves in their pairs, the inner one leading through the door) from 19.8 h once nobody sits at it, else the next morning 7–10 h, else it is simply in by mid-morning. A supper or a feast that starts without it stands it at once (as the church's dressing). A long table the camp chose is this table: it stands at this place while the table is out and is in otherwise |
| Camp | unchanged: the camp keeps its pot by the fire (B30) and its bowls round the fire (B9). The table and the stand come with the village (the day the fire leaves the green) |

### B93.1 Rules for every use here
- **Life, not staging.** No camera, caption, card or text: the beats play for the people the plan already sends there.
- **The pot lives on the stand** from the village on (★ Q1): cold and empty with the ladle leaning on it (B30.e's look) when no meal
  is on, so B30.a–e and the big pot's uses (B54.h, B54.i) all play at the stand as they play beside the camp fire.
- **The embers** under the pot glow only while it cooks (from the fill to the end of the supper), then die over one game hour
  [est]: a small glow and a thin smoke, no flames higher than the stones. **The green still has no fire** (#979): this is a pot's
  ember ring, not a gathering fire; nobody sits round it.
- **The table is out only for the pot supper and the feasts** (owner 2026-12-13, Q2 reversed), the benches with it; otherwise the
  forecourt has only the stand on it. On a snowy pot night snow settles on the table set out for it and is brushed off before the
  bowls (B93.e).
- **The plain supper stays at home** ("a basket each" and the ordinary evenings): the table is only the big-pot supper's place,
  plus its own life uses below.
- **Kids stay safe:** never inside the stone ring, never under the stand; a kid at the pot is B30.c's peek (on tiptoe beside it, the
  cook there).

### B93.a The pot night: fill, light, stir (work)
| | |
|---|---|
| Who · where · when | the cook (`CrowdCook`) and one helper, on a big-pot day; the fill at 15–16 h (B30.a's hours) |
| Beats | **1 Water** from the well (on the green, a short walk): B30.a's bucket tip, at the stand. **2 Food** from the stash: B30.a's basket tip. **3 Light**: the cook kneels at the stone ring, pushes an armful of sticks under the pot (`ChoreBeats.Feed`, R), blows twice (lean 40, head down, 0.3 s each, a `Sparks` puff the second time) and the embers glow. **4 Stir**: B9.d's stir and taste at the stand (R: `MealDirector`'s stir, steam at each stir, a taste every fourth), the cook between the stand and its home's other chores until supper (the day's work at home stays as #979 built it) |
| 3-s read | "they are cooking supper outside today" |

### B93.b Laying the bowls (life, the kids' job)
| | |
|---|---|
| Who · where · when | 1–2 kids, at 18.0–18.2 h on a pot night (before the kids' play at 18.2) |
| Beats | a kid takes the bowl stack from beside the stand (B30.e's stack) in both arms (arms x 88, in), walks to the head seat of its side, turns to the table and **side-steps** seat to seat along the bench (0.45 s a step, still facing the table); at each seat **both hands, the stack in them, reach out over the bench** to the table top (x 88 → 105, a lean 12, 0.36 s) and the top bowl `Pop`s onto the seat (a kid's shoulder is at the table top's height, so the reach is forward, not down). With two kids, one a side, the second 0.7 s later; then round the table's foot and a wave (the end beat). Approved clip `979-lay-bowls` |
| 3-s read | "the table is being laid" |

### B93.c The call and the supper (work and life)
| | |
|---|---|
| Who · where · when | everyone on the pot night, from 18.4 h: they wait on the green (the kids play) until the call, walk in at 18.45 h, eat until 19.0–19.25 h (bedtime permitting), then the song and the talk at the table until 19.2–19.5 h, then back to the green (`LifePlanner.SupperCallHour`, `SupperEatUntil`). (2026-12-13 Editor run: #589's eating *ended* at 18.6 h, before anyone had walked in, so after the call they stood at the seats and nobody ate; a feast night that is a pot night eats at the table too, not on the green). The supper holds the box from 18.0 to 19.5 h (`LifePlanner.PotSupperOn`): a held moment, a story or a hug neither starts in it nor runs into it, and waits for the end of supper (`HeldMomentStage.BusyReason`; a moment on the green at 18.5 h had pulled the walkers off to watch) |
| Beats | **1 The call**: the cook bangs the ladle on the pot's rim three times (arm x 150 → 95, the contact at the rim, `hit`, the pot `Jolt`s 0.01 u, 0.3 s a bang), then lifts it high (x 160); people within 1.5 u turn to the stand (`LookUp`'s head turn, 0.4 s) and walk in. **2 Sit**: B74 beat 3 (from the head down, 0.07 u apart, both sides, kids beside their parents). **3 Ladle**: B30.b at the stand; the first bowl to the eldest (B74 beat 4). **4 Down the sides**: B54.r's bowls passed hand to hand down both benches (B9.b along a line). **5 Eat**: B9.a, out of step. **6 Song**: on the nights #589 already rolls a song (35 %), B74's sway down the benches (`SongSway`, R). **7 End**: they stand from the foot end; a kid stacks the bowls at the stand (B30.e); the cook scrapes the pot (B30.e's scrape); the old one sometimes stays and naps on the bench (B54.s) |
| Too many for the benches | B74's rule: the last kids sit on the ground at the table's foot; grown-ups past the seats stand at the stand's side with their bowls, or sit on the forecourt's benches (B83's benches on the church square's rim) [est]. No second table on an ordinary pot night (B54.r's `CarryTables` stays the feast's) |
| 3-s read | "the whole village eating together at one long table" |

### B93.d The table while it is out (life and work)
Owner 2026-12-13: these happen only while the table is out (a feast day from the morning's carry-out, a pot evening between the
carry-out and the bowls); the sort is not built.
| Use | Who · when | Beats | Reuse |
|---|---|---|---|
| **The old at the table** (L) | 2 old ones, warm afternoons (14–17 h), **sometimes** | they sit across from each other at the table's foot and chat (seated `Chat`, R); now and then one taps the table to make a point (arm x 70, `hit`, 2 taps) | R seated `Chat`, the bench sit (#693) |
| **Kids under the table** (L) | 2 kids, any dry afternoon, **sometimes** | B54.s's crawl end to end and out laughing, or a kids' house under it (B77.b's knock-and-peek, R) | R B54.s, B77.b |
| **Sort the basket at the table** (W) | a gatherer back with a full `Basket`, mornings, **sometimes** | sets it on the table end (`Squash`), sorts (`Prepare`, 4 s), carries it on to the stash | R `Prepare`, `Basket` (the camp's sort, `CampHandWork`) |
| **A rest on the bench** (L) | a grown-up walking past alone, **sometimes**, at most one at a time | sits on the bench's end facing the green (`SitOut`, 6–10 s), looks out, goes on | R `SitOut` |

### B93.e The stand and the table in the cold (life and work)
| Use | Who · when | Beats | Reuse |
|---|---|---|---|
| **Warm hands at the embers** (L) | 2–3 grown-ups after a winter pot supper, while the embers still glow | stand round the stone ring, standing, B29.a's warm hands (arms out, the rub, the breath), go home one by one | R B29.a (standing, not seated) |
| **Drum on the cold pot** (L) | kids, winter days or snow, **sometimes** | B54.i's pot drum (`TryPotDrum`), at the stand | R |
| **Brush the snow off** (W) | a grown-up on a **snowy pot night**, after the snow has settled on the table set out for supper and before the bowls (owner 2026-12-13: the table is no longer out overnight) | sweeps the table top with the forearm (arm x 80, z ∓50, three sweeps, 1.2 s; `Dust` in snow white), then the near bench, and sits a moment | R `Sweep`'s arm, `Dust`. N the forearm sweep |
| **Rake the ash** (W) | the cook, the morning after a pot night, **sometimes** | kneels at the stone ring and rakes the ash out with a stick (`Sweep` with `Stick`, 1.5 s, a grey `Dust` puff) | R |

### B93.8 Spots and pieces (what the sim and the view need)
- **Sim / Life (pure, offline):** a table spot and a stand spot from the forecourt (a new `Settlement.SupperTable(out table, out
  stand)` [est name], following B93.0's fit and the old-centre fallbacks); the bench seats (B74's head-down order). The pot night's
  eaters go to the seats instead of `gather` (`LifePlanner.Day.cs`, the #589 pot branch, grown-ups and kids); `CrowdCook` on a pot
  night works at the stand from the fill to the end of the supper (`LifePlanner.Work.cs`), at home on the other days, as now.
- **View:** `MealDirector` draws its pot at the stand from the village on (as `BigPotAt` does for the camp's big pot), hot on a pot
  night, B30.e's cold look otherwise; the stand (three legs and the stone ring, built in code) and the ember glow; the long table is
  B74's mesh (R+) standing every day; snow on it as on the other props.
- **No new save data** (the spots come from the kept ground, which is saved, #979 settle v6).

### B93.9 How often
| Use | How often | Seen in a 10–15 min visit |
|---|---|---|
| a–c the pot night | each "one big pot" pick (#589: tonight and tomorrow) | when the Keeper picked the pot |
| d the old at the table | 1 warm afternoon in 3 | sometimes |
| d kids under it / a rest on the bench / the sort | sometimes each | usually one of them |
| e warm hands, pot drum, snow, ash | winter / the morning after | in winter, often |

### B93.10 Debug cheats (a new "#979 Long table (B93)" row in `View/SliceDebugPanel.cs`, beside "Fair dance now")
Every cheat flies the camera to the table and sets the hour it needs; in a camp it says "needs a village".
- **"Village supper at the long table now"** (sets tonight's pick to the pot, `DebugSupper(SupperPick.Pot)`, and plays a → c from
  the fill), **"Long table: the call and the bowls now"** (skips to c), **"Long table: kids lay the bowls"**, **"Long table: the old
  chat"**, **"Long table: kids under it"**, **"Cooking stand: warm hands"**, **"Long table: brush the snow off"**,
  **"Long table: show the spot"** (outlines the table, the stand, the benches and the door lane). The existing "Long table meal now"
  (B54.r) and "Kids peek in the pot" / "Someone sniffs the pot" (B30) play at the table and the stand in a village.

### B93.11 Reuse, new, AnimBench, tests
- **Reused:** B30.a–e, B9.a/b/d, B29.a, B54.h, B54.i's pot drum, B54.r, B54.s, B74 beats 3, 4, 9, 10 (the sit, the first bowl, the sway, the
  end), B77.b, `ChoreBeats.Feed`, `Prepare`, `SitOut`, seated `Chat`, `LookUp`, `Dust`, `Sparks`, `Steam`.
- **New, motion (AnimBench first):** the blow on the embers (a.3); the bowls laid along the table (b); the ladle banged on the pot
  (c.1); the forearm sweep of the snow (e).
- **New, look (view only):** the cooking stand and its stone ring, the ember glow; the long table standing every day on the forecourt.
- **Clips:** `979-supper-table` (c: the call, the sit, the bowls down both sides, the eat, the end; 10 eaters), `979-lay-bowls` (b),
  `979-stand-light` (a.3 and the stir), `979-table-snow` (e's sweep). Each asserts motion: the ladle meets the rim on each bang;
  every bowl `Pop`s at a seat before anyone sits; a bowl reaches each seat down the line.
- **Tests (when built):** pure (SimTests/EditMode, several seeds, the reported seed among them): the table, its benches and the
  stand never on a lot, a footprint, a yard, a path's edge, the well's ring or the door lane; old centres fall back as B93.0 says.
  Life: on a pot night in a village every eater's supper spot is a seat or the overflow, none at `gather`; the cook is at the
  stand from the fill to the end; a camp is unchanged (`FireAndSupperTests`). PlayMode (the cached village box): each cheat plays
  its beat and its people end free; the slice smoke.

### B93.12 Open questions for the owner (★ = recommended; **all four ★ taken, owner 2026-12-12**)
1. **Where the pot lives:** ★ on the stand all the time (cold between suppers, B30.e's look; every pot use plays there, as at the
   camp fire); or at the cook's home, carried out to the stand on a pot night and back after (B30.a's two-person lift; the stand
   stands empty between).
2. **The table every day or only on the night:** (**reversed 2026-12-13: only for the pot supper and the feasts, put away after**) ★ out every day (the feast's table is this table; it gets its board a year on the
   forecourt, and the old, the kids and the sort use it on other days; B83.c's carry-out is then only for a town's second table);
   or trestles and boards stacked against the church wall, set up by four grown-ups for each pot night and feast (B83.c's carry,
   more work seen, the forecourt clear for the fair dance and the wedding rows on other days).
3. **The embers:** ★ a small glow and a thin smoke under the pot while it cooks (the stand reads as cooking); or no fire at all, the
   pot carried out already hot from the cook's hearth (keeps "no fire on the green" to the letter, but a cold stand under a
   steaming pot is odd).
4. **The town:** ★ the same as the village (the forecourt is paved into the town's centre, the table on it); or the town's pot
   supper at the square (B83.0's town gathering place), the table carried there.

**Not in this spec:** the camp's supper (unchanged), the "a basket each" supper (at home, unchanged), sound (none).

## B94. Missing someone: a season after a death (#1012, 2026-12-16)

**Status (2026-12-16): reuse only, no new motion.** Every beat below plays poses already signed off, so it merges on green tests and
is shown in the build's clip (owner rule, 2026-12-15: sign-off only for new looks or animations). Spec: people-and-narrator.md §B5
("Loss"). Code: `SimCore.MissingNow` (who), `LifePlanner.Meetings.cs` (`GraveVisit`, `ComforterOf`, `MissingSit`). Cheat: debug panel
**Ties: a friend dies**.

Who: a grown person whose partner, child, parent or friend died under a season (3 months) ago. The day of the death is B7's Mourning
scene, as now. Then:

| Beat | Who, when | What it looks like | Poses |
|---|---|---|---|
| B94.a At the graves | the one missing someone, the first evening after the death and every other one of the season, when the evening sits start (after the talk and supper), for about 25 minutes; then the evening sit; alone | walks to the graves beside the church (in a camp, the remembering place), stands head down; family bring a flower | R `Mourn` (B7.b), the flower when they are family |
| B94.b Sitting alone | the same, the evenings they are on the green | sits at the spot couples and friends sit in the evening, alone, from 19:06 until they go home | R `SitOut` |
| B94.c Someone comes to sit | someone of their household, else a close friend, else a friend, every other evening of the season | that person walks over and sits beside them (B6's side-by-side spots) until the first of them goes home | R `SitTogether` |

After the season the person goes back to their own evenings, and the tie to the one who died is let go: it no longer holds the friend's
place on the card or in the planner, so a new friendship can start.

**Not in this spec:** a new grave or a stone for each death (the graves stay as drawn, B88), talking or lines (the narrator's, #1013).

## B95. The goat pen holds a nanny and her kid, and the family tend them (#1034, 2026-12-17)

**Status (2026-12-18): spec; the four questions answered by the owner (B95.7). People's motions signed off (owner 2026-12-18, "Looks good": AnimBench clips 1034-milk, 1034-feed, 1034-lead; `View/Beats/GoatScenes.cs`). The goats' motions signed off too (owner 2026-12-18, "Looks good, build it": QuadReel clips goat-kid-look, goat-kid-follow, goat-kid-suckle, goat-rear-up, goat-milk-stand, goat-tether-graze). Built 2026-12-18: `View/Beats/GoatScenes.cs` (the scenes), `View/CampLife.Goat.cs` (the goats, the rope and stake, when each beat happens), `SimCore.PenKid` / `ConsequenceProp.kidMonth`; cheats as B95.5.** Owner's pick on #1034: B (a nanny goat and her kid) with A's care (the
family seen tending them). The pen keeps its size (owner: it is small, and that is fine). Replaces "one goat" in B54 (Q7, 2026-11-15):
both goats stay outside the animal budget and are never hunted. Sim: `ConsequenceKind.GoatPen`, `SimCore.PenGoat`. View:
`View/CampLife.Goat.cs` (`QuadDoll`, `QuadKind.Goat`). Who tends them: the pond family who brought them ("a home here",
`village_hill_family`); when none of them is free, a free grown-up as now (B54.v).

### B95.1 Rules for every beat here
- The goats are the family's: care is done by that family first, the kids' jobs by their kids.
- Inside the pen there is room for two goats and one person at a time (the pen is small): a grown-up goes in only to milk; the rest is done
  over the rail or outside it.
- Nothing here wakes anyone or holds a call (bell, supper): it fits into free time and the morning chores.
- The goats mostly stay in the pen and are fed over the rail; they go out to graze only now and then (owner), never in winter.

### B95.2 The beats

| Beat | Who, when | What it looks like | Poses |
|---|---|---|---|
| B95.a The kid (look and idle) | always, beside the nanny | a goat at 0.55 the nanny's size [est], lighter coat, no horns or beard, a short upright tail; keeps within a body length of her, turns when she turns; now and then (every ~25 s [est]) a stiff-legged hop on the spot (all four feet off, 0.03 u, 0.35 s); sometimes (one rest in three) noses under her flank to suckle, tail flicking | **N** the kid's look (QuadDoll Goat, scaled, horns/beard off); **N** follow; **N** the hop; **N** the suckle (head low under the flank, tail flick 4 Hz) |
| B95.b Milking at dawn (work) | a grown-up of the family, most dawns, after waking and before the morning work, ~1 view hour [est] | walks over with a pail, steps in through the gap, kneels at the nanny's side and milks (hands alternate, 2 per second, ~6 s); the nanny stands chewing; the kid pushes in once and is moved aside with a hand; the grown-up walks home carrying the pail level | R `Bucket` (carry), R `Kneel`; **N** milking hands (alternate pull, 2 Hz); **N** the nanny's still stand (chewing) |
| B95.c Feeding over the rail (work) | a kid of the family (else a grown-up), late afternoon on days the goats stay in (rain, winter) | carries an armful of greens or hay to the rail, drops it over; both goats come; the nanny eats, the kid goat rears up with its front feet on the rail to reach the arms, and is pushed down gently | R `Bundle` (carry), R `TipBasket` (the drop); **N** the goat's rear-up on the rail (front feet up, 1.2 s) |
| B95.d Out to graze and back (work, the kids' job) | a kid of the family, **now and then** (owner, B95.7: the goats mostly stay in), spring to autumn on dry days: out in the morning, back in the late afternoon | the kid leads the nanny on a rope to a stake on the grass a short way off (within 0.6 u of the pen [est]); the goat kid trots loose behind her; the kid taps the stake in (3 taps) and ties her; the pen stands empty until the evening, when the kid leads her back in the same way | R `Hammer` (small, 3 taps); **N** leading on a rope (one arm back, rope drawn between hand and the goat's neck, the goat follows at 0.6 the walk pace); **N** the nanny grazing on the tether (head down, small steps round the stake) |
| B95.e Kids and the goat kid (life) | the family's or any kids, **sometimes**, while the goats graze out (B95.d) | two kids crouch near the goat kid; it hops sideways away (B95.a's hop) and they chase it a few steps, laugh, and it comes back to its mother | R `Run`, R `Laugh`, R `Squash` (crouch) |
| B54.v, B54.w, B58.d (already built) | as now | the rail mended; kids on the rails and through the gap; a kid pets a goat over the rail (now either goat; the kid goat butts like the nanny) | as built |

### B95.3 Spots and pieces
- The stake spot: on grass, outside the pen, on the camera side, not on a path or a lot; the pen's own `PropSpot` gives it.
- A pail (small wooden bucket, reuse the `Bucket` mesh at 0.7) and a rope (a thin line drawn between the hand and the goat while leading
  or tethered).
- The sim stores nothing new beyond the kid's presence: `PenGoat` becomes the pen's goats (nanny and kid). Old saves with one goat get the
  kid the next spring (no line in the history) [est].

### B95.4 How often
Milking: most dawns. Feeding: days the goats stay in (most days). Grazing out and back: **sometimes**, dry days from spring to autumn (owner, B95.7). Kids and the goat kid:
**sometimes** (as B54.w). The existing pen uses keep their rates.

### B95.5 Debug cheats (the goat pen's row in `View/SliceDebugPanel.cs`)
"Goat pen with its goats" (the existing cheat, now nanny and kid), "Milk the goat", "Feed the goats", "Goats out to graze",
"Goats back in", "Kids chase the goat kid".

### B95.6 Reuse, new, AnimBench, tests
- New motion: the kid's look, follow, hop and suckle (B95.a); the nanny's still stand and rear-up (B95.b, c); milking hands (B95.b);
  leading on a rope and grazing on the tether (B95.d).
- People's new motion (milking hands, leading) is stepped in AnimBench first; the goats' motion in QuadReel (`QuadMotion` poses are code).
  Then one AnimLab clip per beat for the sign-off: `Tools/animlab/clips/1034-*.json`.
- Tests: a SimTests check that both goats stay outside the budget and are never hunted, and the old-save kid; Life tests that watch a
  grown box with the pen and see each care beat happen (no forcing).

### B95.7 Open questions for the owner (★ = recommended; **answered 2026-12-17: ★ for 1, 2 and 4; 3: now and then**)
1. **Does the kid grow up?** ★ No: it stays a kid (the pen is too small for a third goat, and there is never a herd). Or it grows over a
   few years and a new kid comes.
2. **Who milks?** ★ A grown-up of the family, most dawns. Or anyone free.
3. **Grazing out:** ★ every dry day from spring to autumn, tethered near the pen. Or only now and then, and the goats mostly stay in.
4. **An old box with one goat:** ★ the kid appears the next spring, quietly. Or it appears with a short history line ("a kid was born in
   the goat pen").

---

## B96. The hunt goes for the group (#1078, 2026-12-22) (**signed off by the owner 2026-12-22**)

Feedback: the hunt reads well until the spear lands, then the rabbit that was standing somewhere else appears under it. Owner,
2026-12-21: stalk the **group**, throw at the one that is closest when he is close enough, where it really is.

**Cause, measured** (`HuntGapProbe`, two seeds, two days each, normal days and days with the rabbits startled before the stalk): the day's hunts
are planned in the morning with a rabbit and a spot, but rabbits that are scared off (by the day's earlier throws, a knock) live somewhere else
afterwards. In 12 of 21 throws the spear went 2.6 to 4.5 u from where that rabbit was drawn, and on a hit it jumped there. With the late choice: 18
hunts, 14 throws, all at the rabbit as drawn, no jump over 0.12 u in a frame; 4 times nobody was in reach and he went home (B96.2).

### B96.1 The beats (B6's own poses and times are kept)

| Moment | Hunter | Rabbits |
|---|---|---|
| Walk-out | as B6, toward where the group will be | they mind everyone else as usual, but not the hunter or the kid with him |
| The stalk starts | he turns to the **closest rabbit as drawn** (within 1.3 u) and creeps at it: B6's steps and freezes | the group (within 1.2 u of it) grazes, hops and sits up at its own times; the one he looks at sits up when he freezes |
| The wind-up (0.8 s before the spear leaves) | he looks again: the **closest within 0.8 u** is the one; no more switching | the chosen one lands its hop and grazes where it stands; the others carry on |
| The throw | at that rabbit, where it is drawn | the others bolt when the spear leaves the hand (B6) |
| It lands | hit or miss as the plan had it | hit: it falls where it stood. Miss: the spear stands beside it, it freezes, then bolts |

Nothing new is animated: it is which rabbit, and where, chosen late. When the hunt happens and whether it is a catch stay with the sim.

### B96.2 Edge cases

| Case | What happens |
|---|---|
| The group scattered before he arrives | he creeps to where they were and looks again at the wind-up; a rabbit within 0.8 u gets the throw |
| Nobody within reach at the wind-up | no throw: he looks about (1.8 s), lowers the spear and walks home with it. The day's catch is lost, as with a miss; no second try |
| One rabbit left | it is a group of one |
| The closest is behind a bush or in tall grass, or in the middle of a hop | the next one, if it is about as near (within 0.25 u, 0.12 u); else that one |
| Two equally close | the first one chosen is kept: nothing switches once the wind-up starts |
| The second try after a miss (#680) | it starts at the pulled spear and chooses again the same way; if the first throw took its rabbit, it goes for another |
| A kid tagging along | as B6; the group does not mind the kid either |
| Two hunters at once | a rabbit one of them is already creeping at is not the other's |
| The box is opened mid-hunt | the plan is made again from the same seed, and he chooses at the next of the two moments; the sim's count is settled once, as before |
| Speed-up or a skipped day | the plan's own rabbit is taken, unseen |

### B96.3 Cheats

The debug panel's hunt row as it is ("Start a hunt", "catches", "misses", "miss, then try again", slow motion), and "Startle all" during the
walk-out for the scattered group. `LifePlanner.LateAim = false` is the old hunt, to compare.

---

## B97. The poke: too near for a throw (#1092, 2026-12-22) (**signed off by the owner 2026-12-22**)

Owner, 2026-12-22: "during the hunt when it's too close, poke it instead of throwing". Before, a hunter who ended up 0.1 to 0.25 u from the rabbit
still threw, and the spear flew a hand's width. Clips: `1092-poke-catch`, `1092-poke-near`, `1092-poke-miss` (AnimBench).

| Moment | Hunter | Rabbits |
|---|---|---|
| When | at the wind-up the closest rabbit is under 0.28 u away (further: B6's throw) | as B96 |
| Draw (0.45 s) | from the crouch half up, the spear raised over the shoulder (arm 142), its point turned down at the rabbit (-32), the free hand out toward it | it grazes on |
| Hold (0.30 s) | still, a little further back (lean -10) | |
| Jab (0.10 s) | the arm drives down and forward, lean 22; the nearer the rabbit, the steeper the spear (-23 at 0.29 u to -44 at 0.19 u); nearer than that he takes a step back with the draw | |
| Contact (0.85 s) | the point goes in, on the ground at the rabbit; the hit's puff there | a hit: it hops and falls (B6). A miss: the point is in the ground 0.07 u beside it; it freezes and bolts. The others bolt |
| Lean (0.35 s) | he stays on the spear | |
| Back (0.40 s) | he pulls it back and stands up | |
| After a hit | a step up to it, the spear in his hand, and B6's lift, hold-up and walk home | |
| After a miss | B6's shrug and stamp with the spear in his hand, then home, or the second try (#680) from where he stands: nothing to fetch | |

Cheat: "Hunt: stab the rabbit" (with "catches" / "misses" and slow motion as they are).

---

## B98. One soup: one pot over the fire, one set of rules (#1101, 2026-12-22) (**rules, look and motion signed off by the owner 2026-12-22**)

Feedback: people in a wedding jump about to dodge the soup; the big pot is there whatever the supper choice was, and it is never on the
fire. Owner, 2026-12-22: "one pot over the fire", and "a unified behavior of what happens at any time to the soup". Replaces B30.e's cold spot,
B54.h (the big pot) and the look of B30's hot spot; B30's other beats move to the new place. Hours and sizes are [est].

**Why it is wrong today**
- There are two pots. The cook's stands 0.13 u beside the fire even when it counts as "on the fire". The big one is a thing a choice leaves.
- Two choices leave the big pot: "the stew kept going", and taking the travellers in. In the reported box it came with the travellers, so
  "a fresh one each time" could not remove it. It is drawn full of stew all day, every day.
- The supper pick lasts two evenings, then nothing remembers it.
- With nobody seen filling it, the small pot turns full and hot by itself at 18.4 h.
- A held moment's ring keeps clear of buildings only. The wedding ring closed round the big pot.

### B98.1 The rules
1. **One pot per box.** No choice adds another. An old save's big pot is dropped on load (as #967 did with the baskets).
2. **When there is soup, the pot hangs over the flames** on a tripod standing round the fire's stones. It never cooks beside the fire.
3. **The soup is always in one of five states**, worked out from the hour and the box. Everything reads that one answer: the pot's look, the
   steam, the cook, the bowls, the kids, the bubbles and captions.
4. **While you watch, it changes only in somebody's hands.** Open the game at any hour and it is already as it should be.
5. **The Keeper's supper pick stays** until the Keeper picks again. Before any pick, supper is fresh each day.

### B98.2 The five states
| State | Where | Inside | Fire | Steam |
|---|---|---|---|---|
| **Away** | upside down by the stash, the bowls stacked beside it | empty, clean | as usual | none |
| **Filling** | hung over the fire | water, then food tipped in | low | none yet |
| **Cooking** | over the fire | full, bubbling | flames under the pot | full |
| **Serving** | over the fire | goes down as the bowls go out | flames | full |
| **Kept warm** | over the fire | what is left, still | embers | a thin wisp |

### B98.3 The day
| Hour | Fresh each time | Kept going |
|---|---|---|
| Night | away | kept warm |
| Morning | away; the fire is bare | kept warm; an early riser takes a bowl from it |
| 7 to 15 | away; kids may drum on it | kept warm; the cook stirs now and then, passers sniff and taste |
| 15 to 16 | two carry it to the fire; water, then food: **filling** | topped up with water and food where it hangs: **filling** |
| 16 to 18.4 | **cooking** | **cooking** |
| 18.4 to 19.3 | **serving**: families carry their bowls home, a few stay | **serving**: bowls round the fire |
| After supper | scraped, carried off, turned over: **away** | **kept warm** |

### B98.4 What is in it
- Chosen once, when food goes in, and it stays that until the next filling: rabbit, fish, berries, or thin when food is short (#676's looks).
- Fresh starts from clean water every day. Kept going starts from yesterday's leftovers, so it never looks empty.

### B98.5 When something else happens
| Case | What the soup does |
|---|---|
| Meat on the spit tonight | the spit has the fire. Fresh: the pot stays away. Kept: two set it down on the stones beside the fire, still full, and hang it back after |
| A wedding, a feast, any held moment | it stays as it is. Nobody fills, carries or scrapes until the moment ends. Rings and aisles keep clear of the fire and of **every** thing the Keeper's choices left, not only buildings |
| No fire yet, or the fire is out | away |
| Food is short | thin soup, in both ways |
| Nobody free to help | the cook carries it alone, empty |
| The hour is skipped, or the game was closed | rule 4: the state for that hour, with no catching up on view |
| The camp becomes a village | the same pot and the same states, on the cooking stand by the long table (B93). Fresh: cold and empty on the stand. Kept: warm on its embers. The table still comes out only for the shared supper and the feasts |

### B98.6 What else changes
- **The travellers' gift.** They no longer leave a pot. They tie a bundle of their herbs to the tripod.
- **Kids at the pot (B30.c).** It is over a fire now, so they stretch from outside the stones and the cook shoos them; no leaning over the rim.
- **The cook** stands outside the stones and stirs with a long ladle.
- **Drumming (B54.i)** moves to the pot turned over by the stash.
- **The choice** still comes at most twice in a box.

### B98.7 Motion, lines and models: reuse first
Owner, 2026-12-22: there are animations, lines and a pot already. Keep and improve them; build only what is missing.

| What exists | Now |
|---|---|
| B30.a fill: the bucket, the basket, the two-person lift | **adapt**: carried empty from the stash and hung over the fire first, then water and food go in where it hangs. Kept going: the same scene without the carry |
| B54.h the cook on a block of wood with the long ladle | **reuse** as the way to stir the hung pot (it was made for a tall pot with a tripod); the big pot itself goes |
| B9.d stir and taste, short stick | **village stand and home only** |
| B30.b the ladle and the bowls | **adapt**: the giver stands outside the stones, a longer ladle |
| B30.c kids peek | **adapt**: on tiptoe outside the stones, no leaning over the rim; the steam, the flinch, the shoo and the hop stay |
| B30.d someone sniffs and nods | **adapt**: from outside the stones; also at the kept-warm pot by day |
| B30.e scrape, lift off, the kid's bowl stack | **adapt**: carried to the stash; **new** last beat: the two turn it over |
| B54.i kids drum | **reuse** on the pot turned over by the stash |
| Bowls carried home (fresh evenings) | **reuse** the supper-at-home walk with a full `Bowl` instead of a `Basket` |
| The pot, the stew by kind, bubbles, steam, bowls, ladle | **reuse**; the pot a little bigger, hung from three poles (**new**); an upside-down pose (**new**) |
| B93 the village stand and its scenes | **reuse** as they are |
| Spoken lines ("The soup's very clear today", "The soup's hot and nobody's lost", "This stew is the best yet", the ladle dance, made up over soup) | **keep all** |
| The supper choice's words | **keep**, but "by the fire" becomes "over the fire", and the fresh hint says the bowls go home |
| The travellers' line about their strange stew | **keep**; their thing becomes the herbs on the poles |

### B98.7b The scenes as built (`View/Beats/SoupScenes.cs`; clips `1101-*` in AnimBench; **signed off by the owner 2026-12-22**, "all good, build it")
| Clip | What happens |
|---|---|
| `1101-fill` | the cook stands the three poles over the fire while the helper turns the pot upright; they carry it in on a pole, from the front, lift it over the flames on their toes and let it swing onto the cord; the helper slings a bucket of water in, the cook throws the food in a piece at a time |
| `1101-fill-alone` | the same with nobody free: the cook hugs the empty pot over and hangs it |
| `1101-top-up` | kept going: only the water and the food |
| `1101-stir` | up on the block of wood beside the fire, the long ladle round and round, a taste, a nod |
| `1101-serve-fire`, `1101-serve-home` | the cook fills each bowl from the block and hands it down; they sit by the fire with it, or carry it home |
| `1101-peek` | the kid stretches, jumps three times, gets the steam, wipes, is shooed with the ladle, runs, hops |
| `1101-sniff` | B30.d's sniff and nod from outside the stones |
| `1101-away` | scraped, carried to the stash on the pole, heaved up on its rim and over; the kid stacks the bowls, the helper folds the poles away |
| `1101-drum` | B54.i as it was, on the pot upside down |
| `1101-spit-aside`, `1101-spit-back` | the kept pot set down in front of the fire, still full, the poles folded away; hung back after |

The cook's block stands behind the pot and to one side, so the camera sees both. Walks go round the fire and the block.

### B98.8 Build notes
- One pure function in `Life` (box, hour → state, level, kind, place). `MealDirector`, `CampLife`, the planner and the village stand read it;
  `BigPotAt`, `PotState` and the 18.4 h switch go.
- Built: `Life/Soup.cs` (the rules), `View/CampLife.Soup.cs` (which scene brings the pot there, who does it, the cheats) and
  `View/MealDirector.Soup.cs` (the drawing). The poles, the block and the bowls stand for the home camera's side and do not turn with it.
- The five states set the pot straight only after a jump of the clock or in a new box; otherwise a scene does it.
- Fresh evenings in the camp: a `ScrapBowl` on the doorstep instead of a basket; the village keeps its basket.
- Cheats: "Soup: away / filling / cooking / serving / kept warm", "Supper: kept going / fresh", "Wedding now" with every choice's thing standing.
- Tests: the same answer for the same hour however you got there; never two pots; no held ring touches a Keeper's thing.

### B98.9 For the owner
| # | Question | ★ Suggested |
|---|---|---|
| Q1 | After "kept going", does everyone eat together every evening? | ★ The first two evenings everyone does, as now. After that the usual mix, with the pot always there |
| Q2 | Is fresh the normal way before you choose? | ★ Yes |
| Q3 | Do the travellers leave herbs on the tripod instead of a pot? | ★ Yes |
| Q4 | Is this the look: three wooden poles over the fire, the pot between the old two in size? | ★ Yes. Pictures: `docs/design/results/b98/soup-over-the-fire.jpg` (still to do in the build: embers instead of flames while kept warm, no sparks through the soup) |
