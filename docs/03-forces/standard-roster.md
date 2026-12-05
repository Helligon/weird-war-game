---
id: ROS
title: Standard roster
status: decided
phase: unassigned
tags: [forces, content]
related: ["[[unit-tags]]", "[[factions-overview]]", "[[vehicles]]"]
updated: 2026-12-05
---

# Standard roster

## Summary
Every Faction has access to a standard set of Section types. Faction-specific Sections are added on top (see the faction notes).

## Rules
- **ROS-001** (`decided`): Every Faction MUST have access to the standard roster below.
- **ROS-002** (`decided`): The standard roster MAY be extended ("possibly some others").

| Section | Role | Class | Status |
|---|---|---|---|
| Riflemen | All-rounder | Infantry | decided |
| Shotgunners | Close range | Infantry | decided |
| Snipers | Long range | Infantry | decided |
| Sappers | Anti-armour | Support | decided (class proposed; the Sapper class is deferred to the battle-results Feature, DEC-104) |
| Heavy infantry | Mechanised armoured infantry | Heavy | decided |
| Medic | Healing / damage reduction | Support | decided |
| Machine gunners | Suppression | Infantry | proposed |
| Flamethrowers | Area denial, trench clearing | Infantry | proposed |
| Mortar team | Light artillery | Artillery | proposed |
| Field gun | Basic artillery | Artillery | decided |
| Light armoured car | Basic vehicle | Heavy | proposed |

- **ROS-008** (`decided`, DEC-151): The **field gun** MUST be a standard roster Section of class Artillery, with the values in P-ROS-01. Like any roster Section it can turn up in randomly formed Brigades (BRG-031). This does not decide the mortar team, which stays `proposed`.

### Medic
- **ROS-003** (`decided`): Medics MUST reduce damage taken and/or heal Units during battle.
- **ROS-004** (`decided`): Medic effects MUST be passive or automatic (no player-triggered abilities; see [[commands#Abilities]]).
- **ROS-009** (`decided`, DEC-165): Friendly Sections near a Medic MUST slowly regain health while not under fire (P-ROS-02). A destroyed Section MUST NOT be revived. (DEC-175) In any battle, a Medic MUST NOT heal a Section above the health it started that battle with.
- **ROS-005** (`proposed`): A Medic SHOULD reduce desertion losses for its Brigade.

### Other role notes (proposed)
- **ROS-006** (`proposed`): Snipers MAY target officers to break morale.
- **ROS-007** (`proposed`): Sappers MAY lay mines and wire automatically.

## Parameters
- Stats per Section type (health, Units per Section, damage, range, speed, SP cost) are **open** and will be defined in a later balance pass. The field gun has placeholders:

| ID | Name | Value | Status |
|---|---|---|---|
| P-ROS-01 | Field gun Section values (TEC-017; keys in the order `cost`, `guns`, `health`, `sight`, `capacity`, `consumption`): SP cost, guns per Section, Section health (3 per gun), sight, supply capacity, supply per hex | cost=20 guns=3 health=9 sight=1 capacity=30 consumption=2 | placeholder |
| P-ROS-02 | Medic healing rate and reach | Auto-resolve: 1 health per round, own Brigade. Battle: 6 health a minute within 15 m | placeholder |

## Open questions
- Q-ROS-01: Final standard roster, including artillery and vehicles (the field gun is decided, ROS-008; other artillery and vehicles are not).
- Q-ROS-02 (answered → ROS-009, DEC-165): Slow healing of nearby friendly Sections.
