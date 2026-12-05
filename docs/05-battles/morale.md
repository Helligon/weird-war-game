---
id: MOR
title: Morale
status: decided
phase: unassigned
tags: [battle, campaign, forces]
related: ["[[supply]]", "[[victory-and-routing]]", "[[player-character]]", "[[officers]]", "[[brigades]]"]
updated: 2026-12-05
---

# Morale

## Summary
Morale is a percentage. Each Brigade has a base morale that events on the map change. Each Section starts every battle at its Brigade's base and then has its own morale during the battle. Below a threshold, a Section has a growing chance to rout.

## Rules
### Values
- **MOR-001** (`decided`): Morale MUST be a percentage (0–100%).
- **MOR-002** (`decided`): Each Brigade MUST have a base morale value (P-MOR-01).
- **MOR-003** (`decided`): Each Section MUST have its own morale value during battle.
- **MOR-004** (`decided`): At the start of each battle, every Section's morale MUST be set to its Brigade's base morale.

### What changes morale
- **MOR-005** (`decided`): Events MUST change morale both in battle (Section morale) and on the campaign map (Brigade base morale) (P-MOR-05).
- **MOR-006** (`decided`): Supply state, officer and hero deaths, and overextension MUST be among the things that change morale. They are not the only ones.
  - Well Supplied → morale bonus (SUP-003).
  - Overextended → morale penalty (SUP-003).
  - All officers and heroes dead → large morale penalty (PCH-005).
- **MOR-019** (`decided`, DEC-171): The first version's morale events MUST be those in the event table below, with their values in P-MOR-05 and P-MOR-06. The campaign map changes base morale for nothing else yet.
- **MOR-017** (`decided`, DEC-165): Being shot at without losses MUST NOT lower morale in the first version.
- **MOR-018** (`proposed`): A Section SHOULD lose morale while pinned, meaning 2 or more enemy Sections are firing on it at once (Alex's idea, for later).

| Event | Who it affects | Change (percentage points) |
|---|---|---|
| The Section takes casualties | That Section | −1 for each 2% of its full health lost |
| A friendly Section nearby is destroyed | Sections within 20 m | −10 |
| A friendly Section nearby routs | Sections within 20 m | −5 |
| An enemy Section you fired on is destroyed or routs | The Sections that fired on it | +5 |
| A friendly officer or hero dies | All Sections on that side | −10 |
| The last officer and hero die (PCH-005) | All Sections on that side | −20 more (P-PCH-01) |
| Brigade is Well Supplied at the start (SUP-003) | Starting morale | +10 |
| Brigade is Overextended at the start (SUP-003) | Starting morale | −10 |
| Natural recovery, while not taking fire (MOR-013, MOR-014) | That Section | +1 per second, up to its starting value (P-MOR-06) |
| Recovering in cover near a friendly officer or hero (MOR-012) | That Section | recovery doubled |

### Routing
- **MOR-007** (`decided`): A Section whose morale is below the rout threshold (P-MOR-02) MUST have a chance to rout. At or above the threshold, the chance MUST be 0%.
- **MOR-008** (`decided`): The chance to rout MUST grow as morale falls towards zero. Formula: **chance = 100 − 5 × morale** (in %) when morale is below 20%, otherwise 0% (P-MOR-03).

| Section morale | Chance to rout |
|---|---|
| 45% | 0% |
| 20% | 0% |
| 19% | 5% |
| 10% | 50% |
| 4% | 80% |
| 0% | 100% |

- **MOR-010** (`decided`): The rout chance MUST be rolled only when a morale-changing event affects the Section (e.g. taking casualties, officer death), not on a timer. (DEC-175) Only an event that lowers morale rolls it.
- **MOR-011** (`decided`): The rout formula and threshold are expected to be tuned and MUST be data-driven (P-MOR-02, P-MOR-03).
- **MOR-012** (`decided`): A routing Section MUST be able to rally if its morale climbs back above the rout threshold (P-MOR-02). It needs to reach cover to recover morale. Being near a friendly officer or hero SHOULD help it recover. (DEC-174) If cover lies within 25 m and roughly on its way (P-MOR-08), the Section MUST detour to it and wait there to recover; otherwise it keeps running. (DEC-175) A Section that takes fire while waiting there MUST give it P-MOR-10 to stop, and run on only if it is shot at again in that time (DEC-176).
- **MOR-013** (`decided`): A Section's morale MUST naturally recover over time, up to that Section's current maximum (P-MOR-06).
- **MOR-014** (`decided`): A Section's current maximum MUST be the morale it started the battle with (its Brigade base). Recovery MUST only happen while the Section is not taking fire.
- **MOR-015** (`decided`, revised by DEC-140, DEC-143 and DEC-145): After a battle, the Brigade's base morale MUST rise a little if it won and fall if it lost (P-MOR-07). The change MUST be in percentage points of base morale, not a share of the current value, and the fall after a loss MUST be the same size as the rise after a win. (DEC-143) A voluntary retreat is the exception: the attacker gets no rise (BIN-016). (DEC-145) A reinforcing Brigade's (BIN-009, BIN-010) base morale MUST also rise or fall with its side's win or loss.
- **MOR-016** (`decided`): Morale MUST be capped at 100%.
- **MOR-009** (`decided`): A Section that routs MUST behave as described in [[victory-and-routing]] (VIC-002, VIC-003).

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-MOR-01 | Default Brigade base morale, out of 100 (DEC-142) | 50 | placeholder |
| P-MOR-02 | Rout threshold | 20% | decided |
| P-MOR-03 | Rout chance formula | 100 − 5 × morale | decided |
| P-MOR-04 | When the rout chance is rolled | On each event that lowers morale | decided |
| P-MOR-05 | Morale change per event (catalogue) | The event table above; "nearby" is 20 m | placeholder |
| P-MOR-06 | Natural morale recovery rate | 1 percentage point per second | placeholder |
| P-MOR-07 | Base morale change after a win / loss (DEC-139) | 10 percentage points, up after a win and down after a loss (DEC-140) | placeholder |
| P-MOR-08 | How near cover must be for a routing Section to detour to it (MOR-012) | 25 m | placeholder |
| P-MOR-09 | How long after a hit, or a near shot, a Section still counts as taking fire (MOR-014) | 5 s | placeholder |
| P-MOR-10 | How long a routing Section under fire waits in cover before running on (MOR-012) | 3 s | placeholder |

## Edge cases
- A Section's morale is clamped between 0% and 100% (Q-MOR-04).
- The formula reaches exactly 0% at the threshold (20%), so it joins the "no chance" zone smoothly.

## Open questions
- Q-MOR-01 (answered → MOR-010): Rolled on each morale-changing event.
- Q-MOR-02 (answered → MOR-015): Win up, lose down.
- Q-MOR-03 (answered → MOR-012): Yes, by reaching cover and recovering morale.
- Q-MOR-06 (answered → MOR-014): Yes to both.
- Q-MOR-04 (answered → MOR-016): Capped at 100%.
- Q-MOR-07 (answered → MOR-015, DEC-140): 10 percentage points of base morale; a loss lowers it by the same amount.
- Q-MOR-05 (answered → MOR-019): The event table above.
