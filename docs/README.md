# Aquarium Civilization — Discovery Phase

Working concept: an idle civilization builder in a glass box. The civ lives and grows on its own
(including offline). You log in, watch what the little people are doing, and — like a real
aquarium — you have to look after it (clean up, keep it healthy) or it degrades.

## Phase order
1. **Research** (done): gather documentation on technology, idle design and reference games.
2. **Working method**: pick engine/stack, tools, repo layout, workflow.
3. **Game definition** (current): pillars, core loop, what the player sees, what "cleaning" means, scope.
4. **Planning**: prototype goals, milestones.

## Research documents
| # | File | Topic |
|---|------|-------|
| 00 | [research/00-synthesis.md](research/00-synthesis.md) | **Start here**: cross-cutting conclusions |
| 01 | [research/01-technology.md](research/01-technology.md) | Engines (Unity / Godot / web), agent simulation, offline progress, saves, desktop overlay |
| 02 | [research/02-idle-design.md](research/02-idle-design.md) | Idle/incremental design theory, pacing, good vs shallow idle games, monetization |
| 03 | [research/03-aquarium-references.md](research/03-aquarium-references.md) | Caretaking/neglect loops, god games, emergent narrative, competitors |
| 04 | [research/04-agentic-unity.md](research/04-agentic-unity.md) | Unity CLI + Pipeline, MCP bridges, batchmode, agent workflow |
| 05 | [research/05-github-cicd.md](research/05-github-cicd.md) | GameCI builds, Play/TestFlight deploy, LFS, costs |
| 06 | [research/06-assets.md](research/06-assets.md) | Asset kits (KayKit/Synty/Quaternius/Kenney), crowd animation, AI asset tools |
| 11 | [research/11-music-playback.md](research/11-music-playback.md) | When and how background music starts and pauses (Minecraft-style sparse music), proposal for the game |
| 12 | [research/12-wordless-communication.md](research/12-wordless-communication.md) | How the people talk without words: symbol bubbles, babble, gesture; recommendation for #144 and the knock `!` (#161) |
| 13 | [research/13-lighting.md](research/13-lighting.md) | Lighting today, a real night and dusk under URP on a phone, glass/frost/UI at night; recommendation and variants for #175 and #113 |
| 14 | [research/14-dilemmas-and-living-land.md](research/14-dilemmas-and-living-land.md) | Meaningful play: the Keeper's dilemmas, and a living land (biomes, species, generation, expansion); prototypes P7/P8 |
| 15 | [research/15-barren-to-living-box.md](research/15-barren-to-living-box.md) | P8 groundwork: a box that starts barren and grows (rain → grass → rabbits → wood → ponds), real-ecology rules, the Ecology Lab spike |
| 16 | [research/16-visit-loop-events-and-choices.md](research/16-visit-loop-events-and-choices.md) | Events you see, choices you own: storytellers, presence-gated moments, why a choice should wait instead of lapsing; the "hold, stage, ask" model |
| 17 | [research/17-readable-life-animations.md](research/17-readable-life-animations.md) | Life you can watch: inventory of every people animation today, principles (the verb touches its target, the target answers), upgrades by impact |
| 18 | [research/18-placed-life-and-ecosystems.md](research/18-placed-life-and-ecosystems.md) | Life you place: the Keeper stocks the box once the land is ready (thicket, rabbits, deer, ducks, fish), the ecosystems ladder, what the people do with each species |
| 19 | [research/19-wolves-and-the-first-dogs.md](research/19-wolves-and-the-first-dogs.md) | Wolves you place: real wolf behaviour, how other games do wolves, the no-harm rules, the scenes and choices, and the arc from scraps and a lost pup to the camp's dogs |
| 21 | [research/21-writing-events.md](research/21-writing-events.md) | Writing the tank's events and history: the AgentGameTemplate event research, every player-facing line rated (Named, Matters, Remembered, Seen, World fit), what to weed out, the new events, issues #713 to #723 ([full inventory](research/21-writing-events-inventory.md)) |
| 24 | [research/24-buildings-age.md](research/24-buildings-age.md) | Buildings age with the town (#686): what reads too modern in today's houses, how other games and real villages show houses improving, two looks per era, the centre-first upgrade rule, how the upgrade is watched |
| 25 | [research/25-smokehouse-and-tannery.md](research/25-smokehouse-and-tannery.md) | Smokehouse and tannery for the town era (#878): real smokehouses and tanneries, how games make them read, two options per building, work and life uses, cheats, placement |
| 26 | [research/26-show-me.md](research/26-show-me.md) | Show me on stories (#688): what the fly-to does today (camera and echo aim apart, kinds that land on nothing), how games make jumps pay off, options A-D |
| 27 | [research/27-forest-tending.md](research/27-forest-tending.md) | What the tweezers tend in a forest (#330): the sapling half settled by #724/the spade; the Keeper's tree shoots (C1) reshaped, options and costs |
| 28 | [research/28-keeper-interactions.md](research/28-keeper-interactions.md) | More ways the Keeper and the people meet (#54): what exists, ~25 game references, 18 ranked ideas, top 5 (held finger and tap-wave already half built) |
| 29 | [research/29-relics-audit.md](research/29-relics-audit.md) | Relics audit for P10 (#448): every relic job kept/moved/dropped, the removal checklist with file:line, jobs with no home |
| 30 | [research/30-house-map.md](research/30-house-map.md) | The house map for P10 (#449): one house for every box, room order and table (finds, bugs, hazards, glimpses), the cat's rules |
| 31 | [research/31-item-catalogue.md](research/31-item-catalogue.md) | P10 item catalogue (#450): 18 equipment, 31 decorations in room sets, special items (doll, mask, breadcrumb, cat's bell), names per belief stage, carry-over, the scale problem |
| 32 | [research/32-p10-art-plan.md](research/32-p10-art-plan.md) | P10 art plan (#454): build in code (kits as blockout only), postcards as a rendered 3D set, rooms, bugs and the cat, worn gear slots, decorations by size, airship options |
| 33 | [research/33-vine-into-overgrowth.md](research/33-vine-into-overgrowth.md) | The vine folds into the forest-edge overgrowth (#685): code audit, the fly-buzz sound finding, the removal plan and checklist |
| 34 | [research/34-expedition-upgrades.md](research/34-expedition-upgrades.md) | What drives expedition power (#451, owner: not party size): games' dispatch upgrades, candidates, the lab rerun party-neutral; recommends the airship's hold built from salvage |
| 37 | [research/37-mill-looks.md](research/37-mill-looks.md) | Mill looks (building looks wave 1): post mill → smock mill ladder for the windmill, shared shape with A/C colours by the box's lean, the A and C watermills, the weir fits; Blender proposals in `F:/GameDev-media/building-looks/mills/` |

## Design documents
| File | Topic |
|------|-------|
| [design/game-definition.md](design/game-definition.md) | Pillars, loops, care mechanic, progression, concept variants (draft) |
| [design/prototype-plan.md](design/prototype-plan.md) | Prototype hypotheses, A/B pairs, metrics, test protocol, order (draft) |
| [design/keepers-hands.md](design/keepers-hands.md) | The Keeper's hands: a box that starts barren, misting/planting/snipping/digging, care rebuilt on the land, the kit button (draft) |
| [design/placed-life.md](design/placed-life.md) | Placed life (P9): the jar, readiness and the ladder, populations and floors, the thicket, deer, ducks, fish, wolves and dogs, the life slot (draft, #416) |
| [design/visit-loop.md](design/visit-loop.md) | The visit loop: moments that wait to be seen, one owned choice per visit, animations that show what's happening (draft) |
| [design/animation-specs.md](design/animation-specs.md) | Beat sheets for every Visit loop animation (B1-B11, staged moments) and the shared beat vocabulary (draft, #356) |
| [design/one-handed-controls.md](design/one-handed-controls.md) | One-handed play: Clean button so one finger always moves (built) |
| [design/ui-inventory.md](design/ui-inventory.md) | Every UI piece: objects, connections, states, flows, docs against code (#105) |
| [design/people-talk.md](design/people-talk.md) | Where the people's words show: every line, caption, bubble and mark today, and the options for one rule (#327, for the user to pick) |
| [design/people-and-narrator.md](design/people-and-narrator.md) | Why the villagers do what they do and who says what: day clock, reasons, shared calls, tasks, households and friendships, meetings, troubles shown, the narrator (spec, #998, signed off) |
| [game-design-practices.md](game-design-practices.md) | Mobile/idle design checklist the tester agent judges against (draft) |

## Working docs
| File | Topic |
|------|-------|
| [tooling.md](tooling.md) | Unity CLI/Pipeline facts, stuck-dialog fixes, lessons log (append as you learn) |
| [ci.md](ci.md) | CI checks, `main` ruleset, Actions security measures |
| [workflow.md](workflow.md) | How slice work is defined (issues), tracked (Slice board) and run (lanes, Editor lock, multi-agent loop) |
| [open-questions.md](open-questions.md) | Everything waiting on a decision by the user, kept current |
| [testflight.md](testflight.md) | iOS builds via CI, app identity, tester groups, secrets |
| [feedback.md](feedback.md) | In-app feedback and surveys → GitHub issues → Playtest Feedback project; issue format |

## Open questions
See [decisions.md](decisions.md) (to be filled in as we answer them).
