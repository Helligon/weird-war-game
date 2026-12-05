---
id: DAI
title: Default Section behaviour
status: decided
phase: unassigned
tags: [battle, ai]
related: ["[[commands]]", "[[ai-opponents]]"]
updated: 2026-12-05
---

# Default Section behaviour

## Summary
With no orders, Sections behave very simply, so that players are encouraged to give orders.

## Rules
- **DAI-001** (`decided`, revised by DEC-099): A Section with no orders MUST move to engage the enemy and take nearby cover. Nearby cover means cover within P-DAI-01. A Section MUST NOT back away to reach cover, and leaves cover only to close to firing range.
- **DAI-002** (`decided`): Default behaviour MUST stay deliberately simple, to encourage the player to give orders.
- **DAI-003** (`decided`): A Section that starts in, or is in, defences (e.g. trenches at an ST) MUST hold its position by default.
- **DAI-004** (`decided`): A Section given Stop MUST hold its position, and SHOULD fire at enemies in range.
- **DAI-006** (`decided`, revised by DEC-096): By default, a Section MUST target the nearest enemy in range, preferring one that is attacking it. Enemy officers and heroes count as enemies.
- **DAI-005** (`decided`, DEC-094): By default, an officer or hero that the player is not controlling SHOULD Protect the nearest friendly Section.
- **DAI-007** (`decided`, DEC-116): An Officer under AI control MUST be weaker than one the player controls, for example slower to aim, less accurate or more cautious, so that playing the Officer yourself wins. (DEC-174) In the first version it does so with wider spread and a slower rate of fire.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-DAI-01 | Nearby cover distance (DAI-001) | 25 m (Spike 2 placeholder) | proposed |
| P-DAI-02 | Protect distance: how far in front of the protected Section an uncontrolled officer stands (DAI-005, DEC-102) | 6 m (Spike 2 placeholder) | proposed |
| P-DAI-03 | Time between an uncontrolled officer's shots (DAI-005, DEC-102) | 2 s (Spike 2 placeholder) | proposed |
| P-DAI-05 | Extra spread of an uncontrolled officer's shots, in tenths of a degree (DAI-007) | 30 | placeholder |
| P-DAI-06 | An uncontrolled officer's firing interval, as a percentage of its weapon's (DAI-007) | 200 | placeholder |

## Edge cases
- **Spike 2 balance (DEC-104, for the SP2-44 learning note):** the AI Officer currently decides battles, because its 80 m rifle outranges a Section's 30 m range. No rule changes. The SP2-44 learning note MUST cover this, with the other spike stand-ins (DEC-099, DEC-102).

## Open questions
- Q-DAI-01 (answered → DAI-006): Nearest in range, preferring attackers.
