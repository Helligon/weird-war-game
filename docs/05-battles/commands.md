---
id: CMD
title: Commands and tactical view
status: decided
phase: unassigned
tags: [battle, controls]
related: ["[[default-ai-behaviour]]", "[[player-character]]", "[[hierarchy]]"]
updated: 2026-12-12
---

# Commands and tactical view

## Summary
The player gives orders to Sections from a tactical view. The command set is deliberately small and simple.

## Rules
### Tactical view
- **CMD-001** (`decided`): The player MUST enter a tactical view to give commands.
- **CMD-002** (`decided`): In single-player, the tactical view MUST pause the battle. (DEC-175) The player MUST be able to resume time from within that view, and pause it again.
- **CMD-003** (`decided`): In multiplayer, the tactical view MUST NOT pause the battle (it stays live).
- **CMD-004** (`decided`): While the player is in the tactical view, their character MUST keep fighting under AI control (see [[player-character]]).

### Commands
- **CMD-005** (`decided`) **Move:** the player selects a Section and gives it 1 or more waypoints, up to P-CMD-01. A Move with no waypoints MUST be rejected (DEC-097). A waypoint next to cover (within P-CMD-04) MUST make the Section take that cover on arrival.
- **CMD-006** (`decided`, revised by DEC-173) **Stop:** a queued final order meaning "hold this ground". The Section MUST carry out its waypoints first, then hold its final position. With no waypoints, it MUST stop on the spot. (DEC-173) A Move ends a hold. A Move given while a Stop is pending adds its waypoints to the queue, and the Stop stays last.
- **CMD-007** (`decided`, revised by DEC-173) **Clear waypoints:** the player MUST be able to clear a Section's waypoints explicitly. This is the only way to cancel queued movement. The Section does not go on to the cleared waypoints and returns to default behaviour, unless a Stop is pending, in which case it holds where it is (CMD-006, DEC-100). A Section that is already holding keeps holding.
- **CMD-008** (`decided`) **Target:** the player selects an enemy Section for a Section to attack. Moving to waypoints and stopping MUST take priority over targeting.
- **CMD-009** (`decided`, revised by DEC-172) **Target ground:** Target MUST also accept an area of ground, for any Section. In the first version, artillery fires directly like other weapons; arcing fire and area blasts come later.
- **CMD-010** (`decided`, revised by DEC-173) **Protect:** the player selects an allied Section to guard. The protecting Section MUST keep in front of it, between it and the nearest enemy, at the Protect distance (P-CMD-15), and engage the nearest enemy it can reach without leaving that place. It walks and does not sprint to keep up, so a faster ward may leave it behind. (DEC-174) With no enemy left, it moves to the nearest cover. (DEC-175) A Section that is being protected MUST NOT protect another: an order that would break this MUST be refused.
- **CMD-011** (`decided`, revised by DEC-096) **Fall back:** the Section MUST clear its queued waypoints, move towards its own side's map edge in good order, and hold there. This is not a rout.
- **CMD-012** (`decided`, DEC-094): Without a Stop at the end of its orders, a Section reaching its last waypoint MUST return to its default behaviour (see [[default-ai-behaviour]]).

### Selection
- **CMD-018** (`decided`): Officers and heroes the player is not controlling MAY be given orders in the tactical view, with the same commands as Sections.
- **CMD-019** (`decided`, revised by DEC-172): Sections MAY fire while moving, with wider spread (P-CMD-08). Heavy and Artillery Sections MUST NOT fire while moving.
- **CMD-020** (`decided`, DEC-096): A Move given to a Section that already has queued waypoints MUST add its waypoints to the queue, up to P-CMD-01 in total. A Move that would go over P-CMD-01 MUST be rejected.
- **CMD-016** (`decided`): Commands MUST be given to one Section at a time. There is no group selection. A command that names a Section that does not exist, or targets one, MUST be rejected (DEC-097).
- **CMD-017** (`decided`): Design assumption: a side has at most about 10, and up to 12, Sections in a battle (2 Brigades × 5 Sections; P-CMD-02), plus up to 2 officers, 2 heroes and a Garrison Section (MAP-051), so group selection isn't needed. (The +1 Section bonus, BRG-022, can take this to 12.)

### Abilities
- **CMD-013** (`decided`): Sections MUST NOT have abilities that the player triggers.
- **CMD-014** (`decided`): Sections MAY have passive or automatic abilities (e.g. a Medic auto-heal, a creature's fear aura, Sappers laying mines automatically).

### Formations
- **CMD-015** (`decided`): There MUST be no formations (may change later; see [[future-ideas]]).

### Weapons and sprinting
- **CMD-021** (`decided`, DEC-116): Range MUST belong to weapons (P-CMD-05), not to Officers, Sections or Units.
- **CMD-022** (`decided`, DEC-116): Every rifle MUST have a rate of fire (P-CMD-06) and a spread (P-CMD-07).
- **CMD-023** (`decided`, DEC-116, revised by DEC-172): Moving MUST widen spread (P-CMD-08). There is no separate accuracy penalty.
- **CMD-024** (`decided`, DEC-116, revised by DEC-123): Every unit, Officers included, MUST be able to sprint. Sprint speed MUST vary by unit type (P-CMD-09). Sprint MUST be a mode on the move order, not a separate command.
- **CMD-025** (`decided`, DEC-116): A unit MUST NOT fire while sprinting.

### Tactical view display
- **CMD-026** (`decided`, DEC-116): In the tactical view, targeting an enemy Section (CMD-008) MUST show a red line from the selected Section to the target.
- **CMD-027** (`decided`, DEC-116): Sections and Officers MUST have name labels.
- **CMD-028** (`decided`, DEC-179): Every shot fired in a battle, by either side, MUST be drawn as a short-lived tracer from the shooter's weapon, and a shot that hits MUST show a small hit marker on its target. This is shown to the player but changes nothing in the battle.
- **CMD-029** (`decided`, DEC-179): In third person the screen MUST show whether the Officer's weapon is ready to fire or still waiting for its next shot (CMD-022).
- Sound for shots is deferred to a later audio Feature (DEC-179).

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-CMD-01 | Max queued waypoints per Section | 2 | decided |
| P-CMD-02 | Max Sections per side in battle | 12 | decided |
| P-CMD-04 | Next-to-cover distance: a waypoint this close to a cover object's edge counts as next to it (CMD-005, DEC-100) | 3 m (Spike 2 placeholder) | proposed |
| P-CMD-05 | Weapon range, per weapon, in metres (CMD-021, DEC-116). Keys (TEC-017), by weapon, in this order: `rifle`, `shotgun`, `sniper-rifle`, `machine-gun`, `pistol`, `gun`, `officer-rifle`. Carried by: riflemen and sappers `rifle`, shotgunners `shotgun`, snipers `sniper-rifle`, heavy infantry `machine-gun`, medic `pistol`, field gun `gun`, Officers `officer-rifle` | `rifle=100 shotgun=30 sniper-rifle=200 machine-gun=80 pistol=25 gun=250 officer-rifle=100` | placeholder |
| P-CMD-06 | Rate of fire, per weapon, in firings a minute for each Unit (CMD-022, DEC-116). Keys as P-CMD-05 | `rifle=15 shotgun=20 sniper-rifle=8 machine-gun=120 pistol=30 gun=6 officer-rifle=15` | placeholder |
| P-CMD-07 | Spread, per weapon: the furthest a shot strays to either side of its aim, in tenths of a degree (CMD-022, DEC-116). Keys as P-CMD-05 | `rifle=15 shotgun=60 sniper-rifle=3 machine-gun=40 pistol=40 gun=10 officer-rifle=15` | placeholder |
| P-CMD-08 | Spread added while moving, in tenths of a degree (CMD-023, DEC-116) | `50` | placeholder |
| P-CMD-09 | Sprint speed, per unit type, in centimetres per second (CMD-024, DEC-116). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun`, `officer` | `riflemen=300 shotgunners=300 snipers=280 sappers=280 heavy-infantry=200 medic=300 field-gun=150 officer=300` | placeholder |
| P-CMD-10 | Walking speed, per Section type and for Officers, in centimetres per second (DEC-170). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun`, `officer` | `riflemen=150 shotgunners=150 snipers=150 sappers=150 heavy-infantry=120 medic=150 field-gun=100 officer=150` | placeholder |
| P-CMD-11 | Shots per firing, per weapon, e.g. shotgun pellets (HIE-016). Keys as P-CMD-05 | `rifle=1 shotgun=6 sniper-rifle=1 machine-gun=1 pistol=1 gun=1 officer-rifle=1` | placeholder |
| P-CMD-12 | Radius of a Unit or Officer as something a shot can hit, in centimetres (HIE-012) | `40` | placeholder |
| P-CMD-13 | Damage per shot, per weapon (HIE-016). Keys as P-CMD-05 | `rifle=2 shotgun=1 sniper-rifle=3 machine-gun=1 pistol=1 gun=6 officer-rifle=2` | placeholder |
| P-CMD-14 | Gap between neighbouring Units of a Section, which stand in a line across its facing, in centimetres (HIE-001, HIE-012) | `200` | placeholder |
| P-CMD-15 | Protect distance: how near a protecting Section keeps to the Section it guards, centre to centre, in centimetres (CMD-010, DEC-170) | `500` | placeholder |
| P-CMD-16 | Radius of a ground area targeted from the tactical view, in metres; weapon range limits it (CMD-009). Data key: `ground-area-radius` | `10` | placeholder |

## Removed parameters
- ~~P-CMD-03~~ (moving accuracy loss): removed by DEC-172. Hits are decided by geometry (HIE-012), so moving only widens spread (P-CMD-08).

## Open questions
- Q-CMD-01 (answered → CMD-016): No. Single-Section orders only.
- Q-CMD-02 (answered → CMD-018): Yes.
- Q-CMD-03 (answered → CMD-019): Yes, at reduced accuracy; Heavy and Artillery can't.
