---
id: SPK2
title: "Spike 2 learning note: third-person battle, tactical view and command log"
status: decided
phase: unassigned
tags: [prototype, learning]
related: ["[[platform-and-tech]]", "[[player-character]]", "[[multiplayer]]", "[[commands]]", "[[default-ai-behaviour]]", "[[spike-1-learnings]]", "[[decision-log]]"]
updated: 2026-11-27
---

# Spike 2 learning note: third-person battle, tactical view and command log

> [!important] Confirmed by Alex
> Story SP2-44. Alex confirmed the answers to Q-PCH-01 and Q-MUL-05 on 2026-11-27 and gave his feel input, which replaces the earlier prompts below. The decisions are recorded in the decision log as DEC 113 to DEC 117 (branch `docs/cc1-spike2-answers`, written without hyphens here until that branch is merged) and DEC-118. The rules and questions that follow from them live in the feature notes, not here.

## Summary
Spike 2 (Feature #33, milestone M0.2, TEC-005, DEC-094) built a small real-time battle in Unity: the player's officer plus 1 friendly Section against 1 enemy Section, on one hand-made greybox map. The player walks and shoots as the officer in third person, opens a paused tactical view to give the Section commands, and plays to a win, loss or draw. The battle simulation is plain C# with no Unity references, driven by commands, and writes a step-numbered JSON command log. A replay from that log was a stretch goal and was done, with limits (see Q-MUL-05 below). The code under `prototypes/spike-2-battle/` stays throwaway (TEC-013); what carries forward is the lessons below, not the code.

## What was built
- **Core (plain C#, netstandard2.1).** Battle map, Sections and Units counted from health, an Officer, seeded ranged fire, default Section behaviour, Section orders, the officer AI, the battle end and the command log. 240 core tests passed at the last Story merge (SP2-43, after merging SP2-42), and 28 Unity EditMode tests.
- **Commands (SP2-35, SP2-40, SP2-41).** Move, Stop, Clear waypoints, Target and Fall back, plus the officer's move, aim and fire (PCH-009). All go through one `BattleState.ApplyCommand`, which returns accepted or rejected with a reason (DLV-013).
- **Third person (SP2-39).** WASD, mouse-look and a click to fire a hitscan rifle, with a follow camera.
- **Tactical view (SP2-41).** Tab opens a top-down view and pauses the battle. Click a Section to select it, click the ground to place waypoints, click an enemy Section to Target it.
- **Officer on AI (SP2-42).** Resuming the battle in the tactical view hands the officer to a default AI that Protects the nearest Section. The hand-over is itself a logged command.
- **Battle end and log (SP2-43).** The battle ends when a side has no living Unit, and the log is written once, with the outcome.
- **Process.** Each Story had its own PR, a reviewer pass and a manual script written for a beginner.

## Q-PCH-01 findings: controls, camera and weapon handling
Q-PCH-01 is answered (DEC-118, confirmed by Alex on 2026-11-27). This section uses Alex's own feedback from playing the spike and facts from the PRs.

### What felt good
- Alex: "Shooting and movement of the Officer is great." This covers WASD movement at the placeholder officer speed and the hitscan rifle with a click per shot.
- The SP2-42 and SP2-43 manual Unity checks all passed (2026-11-27).

### What felt bad, or went wrong
- **Flickering cover and squares.** Alex reported that in Play mode the cover terrain and the Unit squares flickered and disappeared. It was not a performance problem: he plays on a MacBook Air M5. The cause (SP2-39, PR 54) was that the flat layers use a transparent shader, which Unity draws in order of distance from the camera. That order flips as the third-person camera moves, so the large ground mesh was sometimes drawn over the cover and the squares. The fix is a fixed `sortingOrder` per layer: ground, edges, cover, Unit squares, Officer, rifle bar, tracer. A test fails when the two sorting lines are removed.
- **Game view Scale bottomed out at 2x.** To get Scale 1x, "Low Resolution Aspect Ratios" must be unticked. On Alex's latest test that box was forced ticked, so it depends on the display. This is an editor setup point, not a game finding.
- **Balance, not feel.** The AI-controlled officer decides battles (see Balance below).

### Facts about the stand-in controls (from the PRs)
- Officer move sets a walking direction, not a distance. The officer keeps walking until a new move command, and the core cuts the direction to length 1, so a client cannot go faster than the stats speed (PR 52).
- A held key sends one command, not one per frame. Turning the mouse while holding a move key sends an aim and a move command each frame, because the world direction changes with the aim (PR 52).
- The rifle has no rate of fire (one shot per click), no hit roll for the player, no moving penalty and ignores cover (DEC-099).
- While the battle is paused, all officer input is ignored. This is a Unity-side choice, not a core rule (PR 52).
- The mouse is captured when you click the Game view and freed with Esc.

### Alex's feel input
- **Camera.** It "felt okay for a first go". The rotation feels robotic, like a tank turret, so try an eased curve instead of linear turning. Distance and height are good; revisit them with 3D. There is no vertical movement yet, which is fine for the prototype.

- **Tactical view.** "Great." Alex likes the commands and how they are shown. They need visual polish later. Add a red line from the selected Section to its target, and name labels.

- **Switching.** All good. Alex wants a sweeping camera transition instead of a cut.

- **Rifle.** It needs a rate of fire, a spread and a moving penalty on accuracy and spread.

- **Walking speed.** "Hard to gauge but feels right." Add sprint for all units, at varying speeds, with no firing while sprinting.

### Answer to Q-PCH-01 (confirmed by Alex)
Alex confirmed: **keep the Spike 2 third-person scheme as the starting point for production** (WASD movement, mouse-look aiming, click to fire a hitscan rifle, fixed-order drawing for a flat map), because he rated the movement and shooting as great. Camera and tactical-view handling are answered by his feel input above: eased camera turning, a sweeping view switch, a red target line and name labels, with height and vertical movement coming with 3D. The rifle needs a rate of fire, a spread and a moving penalty, and all units can sprint (DEC-118). Tuning values (officer speed, range, damage, hit radius) stay placeholders until the stats work in Q-ROS-01.

## Q-MUL-05 evidence: is a deterministic, command-driven battle viable?
Q-MUL-05 is answered (DEC-118, confirmed by Alex on 2026-11-27). This is the evidence from the code, the tests and the PRs. The replay was attempted and done as a stretch goal (PR 58, TEC-005). It ran in-process, on one machine and one build only.

### What the core does
- **One game clock and fixed steps.** Only `BattleState.Step()` advances time, in fixed steps of 0.1 s of battle time. `Tick(double)` is internal and for tests only. Nothing in the core reads a wall clock. Pause is simply not stepping, and the speed buttons (x1, x5, x20) only change how many steps Unity runs per frame. The frame accumulator can run one step fewer at an exact boundary, but the remainder carries on and cannot affect determinism, because the log holds step numbers, never frame time (PR 52).
- **Everything the player does is a command.** Section orders, officer move, aim and fire, and the officer hand-over to and from the AI all go through `ApplyCommand`. A rejected command is not logged.
- **A step-numbered log.** Each accepted command is stamped with the step count at which it was applied. The written file has a header (`stepSeconds`, `steps`, `outcome`) and one entry per command (`step`, `time`, `command`). The time is the step times the step length, never wall-clock time. The wall-clock stamp is only in the file name, outside the core.
- **Replay and divergence.** `BattleState.Replay(log, steps)` applies each step's commands in log order and then calls `Step()`. It throws when a command that was accepted when logged is rejected now, when a step is outside the battle, or when steps are out of order. Tests cover each case. The written log is read back and compared with the commands issued, and a log made with a different step length is refused.
- **The logged officer hand-over.** Whether the officer is under AI is core state, set only by a logged `officerControl` command. The AI reads only core state, so a replay needs no view. A test fails if the hand-over commands are removed from the log. The view sends the hand-over when its mode changes (Enter, Exit, Run or Pause). It is not a third-person action, so PCH-009 and PCH-008 are unchanged.
- **Seeded rolls.** The battle owns one seeded random source (SplitMix64, with its values pinned in a test). Section volleys and the AI officer's shots (DEC-102) roll on it. A replay of a battle of volleys matches only with the same seed; seeds 2 to 6 differ.

### What the tests showed
- A replay of a written and read-back log reached the same end state (health, positions, step count, command count) for a battle with Section orders and officer move, aim and fire.
- The same held for a battle of volleys with seeded accuracy, for a battle where the officer was AI-controlled for some steps (with both hits and misses), and for a 600-step battle with scripted officer commands.

### What it does not show
- **Cross-platform determinism.** No battle hash was compared between the Mac and Linux CI. Spike 1 did this for the campaign state. Spike 2 did not.
- **A self-contained log.** The log does not store the seed or the map, so a replay needs the same setup from outside (seed 1 by default).
- **Silent divergence.** Replay throws only on a rejected command. A replay that stays valid but ends in a different state is found only by comparing end states, which the tests do and the log does not. There is no per-step state hash.
- **Networking.** No network, latency, second client, late join or rollback was tried.
- **Scale.** One Section against one Section is small.

### Float concerns
The battle core uses `double` for positions, speeds, aim, hit chances and the step length, and calls `Math.Cos`, `Math.Sin` and similar functions in 11 places. TEC-019 now bans floating-point numbers in hashed campaign state (DEC-104). It covers campaign state, so it does not bind the battle core as written. The same reasoning applies if a battle state is ever hashed or replayed on different machines: basic IEEE arithmetic is repeatable, but trigonometry may differ between runtimes and platforms. The seeded random source is integer-based, with one conversion to a double for the roll. The step length 0.1 is not exact in binary, and the log stores the time as a rounded decimal.

### Answer to Q-MUL-05 (confirmed by Alex)
Alex accepted: **a deterministic, command-driven battle is viable, and production battle work is built that way** (a command-driven core with one game clock, fixed steps, a step-numbered log and seeded random). The spike shows the shape works for a battle with a player-controlled officer, Section orders and an AI hand-over. Which network model sits on top (a server that runs the simulation while clients send commands, or lockstep) is **not** answered by this spike and is decided later. These four follow-ups are open questions (DEC 117, branch `docs/cc1-spike2-answers`):
1. Decide the number type for battle state that is hashed or compared across machines (integers or fixed-point, in the spirit of TEC-019), or decide that only one machine simulates and floats are acceptable.
2. Put the seed, the map and the data version into the log header, so a log is self-contained.
3. Add a per-step or periodic state hash to the log, so a silent divergence is found.
4. Run a cross-platform check (Mac and Linux CI) of a battle hash, as Spike 1 did for the campaign.

Alex accepted "viable, build it command-driven" as the answer to Q-MUL-05, with the network model decided later.

## Balance: the AI officer decides battles
- The officer's rifle range (80 m) is much longer than the riflemen's range (30 m). This was kept on purpose for the feel test (DEC-099). The Edge cases entry in [[default-ai-behaviour]] records it, and DEC-108 asks this note to cover it. No rule changes.
- Letting the AI play was the best tactic. An always-hitting AI officer beat the enemy alone, so a seeded hit roll was added (DEC-102, P-DAI-04, placeholder 0.5).
- It still dominates. With the live data and the player Section holding and not firing, the officer alone destroyed the enemy Section in 197 of 200 seeded battles (median about 32 s of battle time) and died in the other 3 (PR 59).
- Doing nothing loses. With no input at all, the enemy wins at about 56.8 s of battle time (seed 1, core simulation, not played by hand). The officer AI runs only while the battle runs inside the tactical view, so pressing Tab changes that result.
- **Reading.** The range gap plus the AI's accuracy make the officer a strong unit that needs no player. For production, the range gap, the officer's role in a fight and how much an uncontrolled officer should do (DAI-005, CMD-010) are balance questions for Alex and the Balance agent.

- **Alex's answer.** Range belongs to the weapon, not to the Officer, Section or Unit. An AI-controlled Officer must be weaker than one the player controls, so that playing the Officer yourself wins (DEC-118).

## Stand-ins: keep, change or drop
These come from the Feature body (#33) and DEC-087, DEC-094, DEC-096, DEC-098, DEC-099, DEC-100, DEC-101, DEC-102 and DEC-108. Each recommendation is for Alex to confirm. "Keep" means carry it into production work until a real design replaces it. "Change" means the idea is right but the stand-in must be redone. "Drop" means do not carry it.

### Commands
| Stand-in | Recommendation | Reason |
|---|---|---|
| Commands are plain data and go through one `ApplyCommand` (DLV-013) | Keep | It worked for validation, logging and replay. |
| The JSON command format with `MiniJson` and `CommandSerialiser` | Change | Fine for a spike. Production needs a versioned format and a tested library. |
| `Waypoint` as a whole-metre point on the map (it began as a hex stand-in) | Change | The map and position types need a real definition with the battle map design. |
| A Move given after Fall back cancels the Fall back (DEC-100) | Change | Accepted only for the spike. Decide the real rule in [[commands]]. |
| Clear waypoints keeps a pending Stop (DEC-100) | Keep | It matches the intent and the tests pass. Confirm it as a rule. |
| Tactical view click rules (5 m pick radius, click an enemy to Target, right click deselects, no Target button) | Keep | A UI stand-in that worked. Revisit when there are more Section types. |
| Leaving the tactical view always resumes, and Run/Pause also works inside the view | Change | Needed to test CMD-004. Decide whether a battle starts paused and how resume works. |
| The OnGUI panel with Run, Pause, Reset and Speed | Drop | Debug UI. Production needs a real HUD. |
| P-CMD-03 (moving accuracy loss) and P-CMD-04 (next to cover) | Keep | Tunable placeholders loaded by parameter ID (DLV-014). |

### Default AI
| Stand-in | Recommendation | Reason |
|---|---|---|
| Cover: walk at the nearest enemy, step into cover within P-DAI-01 that is no farther from the target, no cover-to-cover hopping | Change | Simple on purpose (DAI-002). Production needs real cover choice. |
| "Attacking it" means whoever last fired at the Section (DEC-099) | Keep | Simple and readable. Revisit with morale and suppression. |
| Targeting ties: Sections by id, then Officers | Keep | Needed for determinism. Any fixed order will do. |
| Time between volleys, 2 s (DEC-099) | Change | A placeholder for a real rate of fire per weapon. |
| One position per Section; Units have no position of their own | Change | Fine for the spike. Units in a Section need positions for cover and fire. |

### Officer
| Stand-in | Recommendation | Reason |
|---|---|---|
| Officer rifle: no hit roll for the player, no moving penalty, ignores cover, no rate of fire (DEC-099) | Change | It plays well but is not a weapon model. Alex decided it needs a rate of fire, spread and moving penalty (DEC-118). |
| Officer speed, rifle range, damage and hit radius are unnumbered placeholders (DEC-099) | Change | Placeholders until the feel and balance decisions. |
| The officer's 80 m rifle outranging the riflemen's 30 m (DEC-099) | Change | It makes the AI officer decide battles (see Balance). |
| Officer move is "set direction" and keeps walking until stopped (PR 52) | Keep | Worked with a held key and with the log. |
| AI officer: protect distance (P-DAI-02), fire interval (P-DAI-03), hit chance (P-DAI-04), "in front" and "beside" as simple points (DEC-102) | Change | Proposed placeholders. The officer's behaviour needs real design. |
| The AI runs only while the battle runs in the tactical view, and pausing hands the officer back | Change | A consequence of CMD-004 as built. Decide when the AI officer should act. |
| The enemy has no officer; a Section may kill the player's officer; no respawn; no morale penalty when the officer dies (DEC-094, DEC-099) | Keep | Needed to test PCH-006 and tactical-only play. Morale comes with its own Feature. |

### Fire model
| Stand-in | Recommendation | Reason |
|---|---|---|
| One hit roll per Unit per volley, fixed damage (DEC-098) | Change | A placeholder for a real fire model (accuracy, damage, ammo). |
| Riflemen range, accuracy, speed and Section size as data placeholders (P-HIE-01 and P-HIE-02 are open) | Change | Numbers wait for Q-ROS-01. Keep them in data. |
| No line of sight and no cover effect on hit chance | Change | The cover model needs real design. |
| Section size counted from health (HIE-004, HIE-010) | Keep | It worked and is already a rule. |

### Battle end
| Stand-in | Recommendation | Reason |
|---|---|---|
| A simultaneous wipe-out is a draw (DEC-101) | Keep | Now a decided rule (VIC-007, DEC-108), which answers Q-VIC-04. |
| The battle ends at once, no longer steps and rejects commands (VIC-006, DEC-101) | Keep | Keeps the log identical to the battle. A decided rule. |
| No time limit, no morale or rout (VIC-004, DEC-094) | Keep | Morale, rout and time limits belong to later Features. |
| The log is written once, when the battle ends | Change | A crash would lose it. Production should write as it goes. |

### Data and format
| Stand-in | Recommendation | Reason |
|---|---|---|
| One hand-made greybox map (100 x 60 m, 5 cover discs), no generation, no deployment (BMP-001 and BMP-009 not built) | Keep | The right size for the spike. Generation and deployment are their own Features. |
| Metres as the map unit, player on the west edge and enemy on the east | Keep | Worked and fits P-BMP-01 (60 to 90 s crossing). Record it in [[battle-maps]] when that note is designed. |
| Two data files (`stats.json`, `parameters.json`) with different key styles | Change | Use one data layer keyed by parameter ID (DLV-014). |
| The log holds no seed, map or data version | Change | A log needs to be self-contained for replay and networking. |
| Step length as a double (0.1 s) and a rounded `time` in the log | Change | Decide the number type for battle state (see Q-MUL-05). |

### Unity and tooling
| Stand-in | Recommendation | Reason |
|---|---|---|
| Legacy Input Manager (no package added) | Change | Unity warns it is marked for deprecation. Production uses the Input System package (approved by Alex, see below). |
| Flat greybox sprites on the transparent `Sprites/Default` shader | Keep | Fine for the spike. Keep the fixed `sortingOrder` values. |
| Battle core built into `Assets/Plugins/WeirdWarBattleCore` by a manual `dotnet build` | Change | The step is easy to forget (see below). |
| The scene is built by an editor script and kept as plain YAML (TEC-014) | Keep | Worked in Spike 1 and Spike 2. |
| Unity tests run in batch mode on a temporary copy of the project | Keep | The editor cannot run tests while it has the project open. |

## What was harder than expected
- **Draw order.** With a moving camera, ordering transparent flat layers by distance is unstable. Set the order yourself.
- **The core DLL had to be rebuilt after pulling.** Without that, Unity failed with a compile error (`BattleOutcome` not found), because the Unity project loads a prebuilt DLL that did not match the sources. This is a workflow lesson: automate the build, or check that the plugin is up to date.
- **Game view setup.** The Scale slider bottomed out at 2x until "Low Resolution Aspect Ratios" was unticked, and on Alex's latest test that box was forced ticked. The manual scripts in the PRs spell out the setup, and they need to keep doing so.
- **Two Stories touching the same files.** SP2-42 and SP2-43 both changed `BattleState` and `BattleStateView`. The PRs listed the shared seams, and SP2-43 was updated after SP2-42 merged.

## Unity input: approved for production
Unity warns that the legacy Input Manager is marked for deprecation. **Alex approved:** keep it for the spike, and use the Input System package (`com.unity.inputsystem`) from day one in production (DEC 117, branch `docs/cc1-spike2-answers`).



## Carry forward (as lessons, not code)
- **Architecture.** Keep a plain C# battle core with one clock and fixed steps, one `ApplyCommand`, a step-numbered log and seeded random. Keep replay as a test tool that throws on divergence.
- **Log content.** Put the seed, the map and the data version in the log, and a periodic state hash (see Q-MUL-05).
- **Number type.** Settle integers or fixed-point for battle state before production battle code (TEC-019 covers campaign state; the same question applies to battles).
- **Draw order.** Give flat, layered, transparent renderers a fixed `sortingOrder` from the start (PR 54).
- **DLL build step.** Automate the core build, or add a check that fails with a clear message when the plugin is older than the sources. Revisit a local package for the production project, as noted in [[spike-1-learnings]].
- **Input System.** Start production on the Input System package, not the legacy Input Manager (approved by Alex).
- **Game view setup.** In test scripts, keep spelling out: Game tab, Free Aspect, untick "Low Resolution Aspect Ratios" if it is shown or forced on, Scale 1x, click once in the Game view to capture the mouse, Esc to free it.
- **Manual scripts in PRs.** Keep them, written for a non-expert. The flicker was found by playing.
- **Stand-ins.** Review each stand-in above before the matching production Feature is ticketed.
- **Balance.** Treat the officer's range and the AI's accuracy as a balance question, not a bug (see Balance).

## Out of scope
Morale and rout, procedural maps, deployment, Heavy and Artillery Sections, Target ground, orders to officers, multiplayer, art and audio were out of Spike 2 (Feature #33).
