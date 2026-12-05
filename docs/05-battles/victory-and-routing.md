---
id: VIC
title: Victory and routing
status: decided
phase: unassigned
tags: [battle]
related: ["[[commands]]", "[[veterancy]]", "[[cross-faction-units]]"]
updated: 2026-12-05
---

# Victory and routing

## Summary
A battle is won by destroying or routing every enemy Unit. There is no time limit.

## Rules
- **VIC-001** (`decided`): A side MUST win when every enemy Unit is destroyed or routed. (DEC-174) A Section counts as routed as soon as it starts routing; any still routing when the battle ends count as escaped. (DEC-175) Officers and heroes do not count: a side loses once all its Sections are destroyed or routed. A side with a reinforcement still to arrive MUST NOT lose.
- **VIC-002** (`decided`): Routing Units MUST try to leave the map by their own side's edge, or die trying.
- **VIC-003** (`decided`): Routed Units that escape MUST survive with low health and a morale penalty (P-VIC-01). They are not destroyed.
- **VIC-004** (`decided`): Battles MUST have no time limit (the only timer is for reinforcements; see [[deployment]]).
- **VIC-006** (`decided`, DEC-101): Once a side has won, the battle MUST end. It no longer advances and accepts no further commands, so the recorded command log matches the battle.
- **VIC-007** (`decided`, DEC-104): If the last Units of both sides are destroyed or routed at the same moment, the battle MUST end in a draw: neither side wins, and the outcome is `Draw`. This closes Q-VIC-04.
- **VIC-008** (`decided`, DEC-137): When a battle on the campaign map ends in a draw (VIC-007), both Brigades MUST stay where they are, with no capture change and no win or loss morale change; VIC-009 still applies (DEC-175).
- **VIC-009** (`decided`, DEC-169): Each Section that routs and escapes MUST lower its Brigade's base morale a little (P-VIC-03), whether its side won or lost. This is the morale penalty of VIC-003, on top of MOR-015.
- **VIC-005** (`proposed`): Pursuing routing Units SHOULD be worthwhile, especially to stop veterans escaping.

## Parameters
| ID | Name | Status |
|---|---|---|
| P-VIC-01 | Escaped-rout health (at most 25% of full, rounded up to a whole number, DEC-175) and morale penalty (open) | placeholder |
| P-VIC-02 | Rout threshold (see P-MOR-02) | decided |
| P-VIC-03 | Brigade base morale lost per escaped routed Section: 2 points | placeholder |

## Open questions
- Q-VIC-01 (answered → [[morale]]): Morale model and rout chance.
- Q-VIC-02 (answered → MOR-012): Yes.
- Q-VIC-03 (answered → TRN-010 to TRN-016): Defenders retreat away from the attack (TRN-017, DEC-141), attackers stay put, and a defender that can't retreat is destroyed.
- Q-VIC-04 (answered → VIC-007): A draw: neither side wins, and the outcome is `Draw`.

## Out of scope
- Anti-stalemate supply drain: **deferred** ([[future-ideas]]).
