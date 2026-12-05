---
id: HIE
title: Force hierarchy
status: decided
phase: unassigned
tags: [forces]
related: ["[[brigades]]", "[[officers]]", "[[unit-tags]]"]
updated: 2026-12-05
---

# Force hierarchy: Unit → Section → Brigade

## Summary
These names loosely follow WW1 conventions. A **Unit** is one fighter, a **Section** is a group of Units, and a **Brigade** is a group of Sections led by an Officer.

```mermaid
flowchart TD
    B[Brigade: 3–5 Sections + Officer] --> S1[Section]
    B --> S2[Section]
    B --> O[Officer: separate Unit]
    S1 --> U1[Unit]
    S1 --> U2[Unit ...]
    S2 --> U3[Single Unit, e.g. landship]
```

## Rules
- **HIE-001** (`decided`): A Unit MUST be a single fighting member.
- **HIE-002** (`decided`): A Section MUST be a group of one or more Units of the same type.
- **HIE-003** (`decided`): Section size MUST vary by type, down to a single Unit (e.g. a landship or large creature).
- **HIE-004** (`decided`): Section size MUST be derived from the Section's health. Losing health removes Units; healing restores them.
- **HIE-005** (`decided`): A Brigade MUST be formed with `min` to `max` Sections (P-BRG-01: 3 to 5, maximum 5) plus an Officer. Afterwards it MAY drop below 3 (BRG-020).
- **HIE-006** (`decided`): An Officer MUST be a separate Unit, not part of a Section.
- **HIE-009** (`decided`): A hero, if present, MUST be a separate Unit that does not count towards the Section limit (HER-015).
- **HIE-010** (`decided`): Unit count MUST be health rounded **up**, so a Section with any health left shows at least 1 Unit.
- **HIE-011** (`decided`, DEC-142): Every Section MUST have a defence value, which determines the damage taken when an attack hits and gets through armour. (DEC-165) The mechanics are HIE-012 to HIE-015.
- **HIE-012** (`decided`, DEC-165, revised by DEC-173): Whether a shot hits MUST be decided by geometry, not by a hit chance: the weapon's spread (CMD-022), wider when moving (CMD-023), sets where it goes, and it hits whatever it reaches. What cover does to a shot is HIE-017. The officer's rifle and AI fire MUST use the same model.
- **HIE-013** (`decided`, DEC-165): Every weapon and every target MUST be either soft or armoured. An ordinary weapon MUST do very little damage to an armoured target (P-HIE-03); an anti-armour weapon gets through. (DEC-166) Heavy infantry, and later vehicles, are armoured. Sappers and field guns are anti-armour.
- **HIE-014** (`decided`, DEC-165): A defence value MUST take a percentage off the damage of a hit that gets through (P-HIE-04). "+10 percentage points defence" (P-MAP-08) adds to that percentage.
- **HIE-015** (`decided`, DEC-165): Damage MUST come off the Section's shared health, whichever Unit was struck (HIE-004).
- **HIE-016** (`decided`, DEC-165): Differences between close-range and long-range weapons MUST come only from range, rate of fire, spread and damage per shot (a shotgun fires several pellets). Damage MUST NOT fall off with distance.
- **HIE-017** (`decided`, DEC-173): Cover MUST be either low or tall. Tall cover MUST stop every shot that reaches it, from either side. Low cover MUST NOT stop shots; a target next to it (P-CMD-04) hit by a shot that crossed it MUST get extra defence (P-HIE-05), added to its defence as HIE-014 does. (DEC-175) A target inside low cover MUST get the bonus against shots from outside it, and a shooter standing inside a low block MUST NOT give its target the bonus from that block. (DEC-176) A shooter only next to a block does not take that bonus away, so two sides close to one wall both keep it.
- **HIE-018** (`decided`, DEC-173): A shot MUST pass through Units and Officers of the shooter's own side. There is no friendly fire.
- **HIE-007** (`decided`): Commands are given to Sections, not individual Units (see [[commands]]).
- **HIE-008** (`proposed`): Damage to a single-Unit Section SHOULD be shown on the model itself (smoke, limping, plates falling off).

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-HIE-01 | Max Units per Section, by type | `riflemen=5 shotgunners=5 snipers=4 sappers=3 heavy-infantry=3 medic=3 field-gun=3` | placeholder |
| P-HIE-02 | Health per Unit, by type, and an Officer's health (`officer`) | `riflemen=2 shotgunners=2 snipers=1 sappers=2 heavy-infantry=4 medic=2 field-gun=3 officer=6` | placeholder |
| P-HIE-03 | Share of damage an ordinary weapon does to an armoured target: 25% (DEC-166) | – | placeholder |
| P-HIE-04 | Defence value per Section type: the share taken off a hit, as a fraction (HIE-014, TEC-018, DEC-170). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun` | `riflemen=0.10 shotgunners=0.10 snipers=0.05 sappers=0.10 heavy-infantry=0.30 medic=0.05 field-gun=0.00` | placeholder |
| P-HIE-05 | Defence added by low cover against a shot that crossed it, or on a target inside it (HIE-017), in percentage points | 20 | placeholder |

## Edge cases
- A Section whose health falls to 0 is destroyed.
- Rounding: how health maps to whole Units (Q-HIE-01).

## Open questions
- Q-HIE-01 (answered → HIE-010): Round up.
- Q-HIE-02 (answered → HIE-012, DEC-165): Geometry decides hits; soft or armoured; defence takes a percentage off; damage on shared Section health.
