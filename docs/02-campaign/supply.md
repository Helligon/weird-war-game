---
id: SUP
title: Supply
status: decided
phase: unassigned
tags: [campaign, economy, battle-modifier]
related: ["[[resources]]", "[[upkeep-and-desertion]]", "[[deployment]]", "[[map-and-locations]]"]
updated: 2026-12-04
---

# Supply

## Summary
Each Brigade carries SP up to its **supply capacity**. SP is spent to move. A Brigade's remaining SP, relative to its capacity, sets its **supply state**, and the state changes how it fights. Resupply only happens on or next to the Faction's own HQ or an owned Supply ST, Major ST or FOB, or by Card.

## Rules
### Capacity and states
- **SUP-001** (`decided`): Each Brigade MUST have a supply capacity (its supply train) (P-SUP-00).
- **SUP-002** (`decided`): Supply state MUST be measured relative to capacity, so bigger Brigades need more SP to stay effective.
- **SUP-003** (`decided`, revised by DEC-111): There MUST be three supply states, derived from SP relative to capacity (the Low state is removed):

| State | Condition | Effect in battle |
|---|---|---|
| Well Supplied | SP > P-SUP-01 of capacity | Bonus to morale and reload speed (P-SUP-05) |
| Supplied | between thresholds | None |
| Overextended | SP < P-SUP-02 of capacity | Morale penalty (P-SUP-07) **and** loses choice of deployment (see [[deployment]]) |

- **SUP-004** (`decided`): The UI MUST clearly show each Brigade's supply state.

### Movement
- **SUP-005** (`decided`, revised by DEC-104): A Brigade MUST spend SP to move. It can move as far as its SP allows. Every Section type MUST consume at least 1 SP per hex (P-SUP-09), including future undead, which will be the minimum. A Section type with a capacity contribution of 0 is invalid.
- **SUP-029** (`proposed`, DEC-113): Moving through the moving Faction's own territory (MAP-016, MAP-027) SHOULD cost less SP per hex than moving outside it, by P-SUP-13. How this fits the minimum of 1 SP per hex in SUP-005 is not decided.
- **SUP-015** (`decided`): A Brigade MUST only spend SP from its own supply, never directly from the reserve (see UPK-007).
- **SUP-006** (`decided`, revised by DEC-110): A Brigade's SP MUST NOT go below 0. A Brigade moves as far as its SP lets it: the path is walked hex by hex, and the Brigade stops on the last hex it could pay for. An attack is paid for the same way (TRN-036, DEC-141).
- **SUP-007** (`decided`, revised by DEC-111): A Brigade that attacks or defends in a battle with SP below P-SUP-02 of its capacity MUST be Overextended for that battle (SUP-003). SP below 0 is not possible (SUP-006).
- **SUP-008** (`decided`): **Design target:** a Brigade at full capacity MUST be able to move a standard distance, fight, and move the same distance back with SP left over, so it is not penalised every time it attacks.
- **SUP-009** (`proposed`, battle cost deferred to the battle-results Feature by DEC-104): Placeholder budget to meet SUP-008: standard march ≈ 30% of capacity (P-SUP-03), battle ≈ 20% (P-SUP-04). Full → march (~70%, Supplied) → battle (~50%) → march back (~20%, Overextended).
- **SUP-010** (`proposed`, deferred to the battle-results Feature by DEC-104): A battle SHOULD consume SP (ammunition) (P-SUP-04). A battle MUST NOT take a Brigade's SP below 0 (SUP-006).
- **SUP-011** (`proposed`): Terrain SHOULD change movement cost (mud and no-man's-land more expensive, rail cheaper).

### Resupply
- **SUP-012** (`decided`, revised by DEC-104): A Brigade MUST only receive SP from the reserve when near the Faction's own HQ or an owned Supply ST, Major ST or FOB (P-SUP-08), **or** through the Resupply Card, which works anywhere. A location that is not owned MUST NOT resupply.
- **SUP-013** (`decided`, revised by DEC-104): Supply STs and Major STs MUST be resupply points on the map, alongside the HQ and FOBs (there is no separate "supply depot"). They start neutral and MUST be captured before use. Command STs MUST NOT resupply.
- **SUP-016** (`decided`): A **5-Section** Brigade at full capacity MUST be able to move 10 hexes and fight one battle (P-SUP-00). This will be tuned once map scale and SP values are known.

### Brigade size and Section supply profiles
- **SUP-019** (`decided`): Larger Brigades MUST have a higher maximum capacity **and** a higher SP cost per hex. Smaller Brigades MUST have both lower.
- **SUP-020** (`decided`): Section types MAY carry supply modifiers. Examples: Sections with fewer Units (e.g. Snipers) cost less supply; undead don't need feeding in the traditional sense, so they use less.
- **SUP-021** (`decided`): Model: each Section type has a supply profile (capacity contribution, consumption per hex) (P-SUP-09). A Brigade's capacity is the sum of its Sections' contributions, and its cost per hex is the sum of their consumption. This produces SUP-019 and SUP-020 automatically.

### Undead
- **SUP-024** (`decided`): Brigades MUST NOT have a general hexes-per-turn cap; SP is the limit. Only Sections with the **Slow** tag (see [[unit-tags]]) impose a movement cap (P-SUP-10). (DEC-158) The demo is an exception (DEM-008).
- **SUP-025** (`decided`, revised by DEC-145): A Brigade MUST move as fast and as far as its slowest Section. (DEC-145) The Slow cap (P-SUP-10) MUST be checked against the whole ordered path, even when an unseen enemy would cut it short (TRN-041).
- **SUP-022** (`decided`): Undead Sections (Thralls/Ghouls, Vampires) MUST use supply more slowly. Thralls/Ghouls MUST have the Slow tag (P-SUP-10); Vampires MUST NOT. Individual unit designs are to come later. Example flavour: an all-undead Brigade has high capacity and doesn't need feeding, so it lasts a long time, but it moves slowly.
- **SUP-023** (`decided`): Undead Sections MUST suffer losses ("rot away") when their Brigade has gone more than P-SUP-12 consecutive turns without a battle (P-SUP-11). Fighting a real-time battle counts as feeding and resets the count; bombardment does not (BOM-020).
- **SUP-017** (`decided`, revised by DEC-104): "Near" the HQ or an owned Supply ST, Major ST or FOB MUST mean the same hex or an adjacent hex (P-SUP-08).
- **SUP-018** (`decided`): Resupplying MUST cost nothing extra (no action, move or fee beyond the SP transferred). It is limited only by being near the HQ or an owned Supply ST, Major ST or FOB.
- **SUP-014** (`decided`, reinstated by DEC-065): The Field depot Card MUST place a full Supply ST on or next to one of the player's own Brigades (CRD-023; revised by DEC-124) (it earns SP and is a resupply point). It is permanent and capturable. The Card is **single use** and MUST be removed from the deck after playing.
- **SUP-026** (`decided`): A Supply ST from the Field depot Card MUST behave like any other Supply ST: it generates SP and resupplies Brigades.
- **SUP-028** (`decided`, DEC-110): A resupply command MUST move the smallest of three amounts: the amount requested, the Brigade's room below its capacity, and the Faction's reserve. It MUST be rejected only if that smallest amount is 0, for example when the Brigade is full or the reserve is empty, or if the Brigade is not near a resupply point (SUP-012).
- **SUP-027** (`decided`, DEC-104, revised by DEC-119): An enemy Brigade standing on an owned ST, FOB or the HQ MUST block resupply from that location, the same way TRN-016 blocks income from an ST or FOB. The Faction MAY still resupply from its other locations.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-SUP-00 | Supply capacity of a **5-Section** Brigade | Enough for 10 hexes of movement + 1 battle (to be tuned once map scale is known) | decided |
| P-SUP-09 | Supply profile per Section type (capacity contribution, consumption per hex) | – | open |
| P-SUP-10 | Slow movement cap (hexes per turn) | 2 (placeholder) | open |
| P-SUP-11 | Undead rot losses per turn | – | open |
| P-SUP-12 | Undead grace period (turns without battle before rotting) | 2 | decided |
| P-SUP-01 | Well Supplied threshold | 75% | decided |
| P-SUP-02 | Overextended threshold (fraction of capacity) | 25% | decided |
| P-SUP-03 | Standard march cost | ~30% (re-derive from hex costs) | proposed |
| P-SUP-04 | Battle SP cost | ~20% | proposed |
| P-SUP-05 | Well Supplied bonus (morale, reload) | +10 morale points (auto-resolve); reload open | placeholder |
| P-SUP-07 | Overextended morale penalty | -10 morale points | placeholder |
| P-SUP-08 | Resupply range around the HQ and owned Supply STs, Major STs and FOBs | Same or adjacent hex | decided |
| P-SUP-13 | SP saved per hex when moving through your own territory (SUP-029) | – | open |

## Interactions
- [[deployment]]: Overextended deployment patterns, and reinforcement timing by supply state.
- [[battle-initiation]]: proposed rule that Overextended Brigades cannot retreat.
- [[upkeep-and-desertion]]: ongoing SP drain.
- [[cards]]: Resupply and Gain SP Cards.

## Edge cases
- A Brigade at 0 SP stays at 0 (SP never goes negative, SUP-006) and is Overextended.
- A path whose last hex holds a friendly Brigade is accepted when running out of SP (SUP-006) stops the Brigade earlier, on an empty hex. Only a move that would end on the occupied hex is rejected (TRN-020, DEC-113).
- With the placeholder budget (SUP-009), a Brigade that marches out, fights and marches back ends Overextended. This is a balance point for later.

## Removed parameters
- Parameter 06 of the P-SUP series (the Low penalty, e.g. slower reloads) was struck by DEC-111 when the Low state was removed. Its number is not reused. (check_docs.py cannot read a struck parameter ID, so it is written without the full ID.)

## Open questions
- Q-SUP-10: Should the number of hexes a Brigade moves per turn be capped, so that SP is not the only limit? To be trialled later. SUP-024 (no general cap) stands until then (DEC-113).
- Q-SUP-11: P-SUP-03 and P-SUP-04, and possibly the P-SUP-02 threshold, will be tuned in a balancing session against SUP-008 and SUP-009 (DEC-111, DEC-113).
- Q-SUP-01 (answered → SUP-016): Capacity = 10 hexes of movement + 1 battle, to be tuned later.
- Q-SUP-05 (answered → SUP-019, SUP-020): Yes. Bigger Brigades have more capacity and higher cost per hex, and Section types have modifiers.
- Q-SUP-06 (answered → SUP-024): No general cap; only Slow-tagged Sections.
- Q-SUP-07 (answered → SUP-022): Thralls/Ghouls and Vampires.
- Q-SUP-08 (answered → SUP-023): They rot unless they fought a battle that turn.
- Q-SUP-09 (answered → SUP-023): 2-turn grace period, tunable.
- Q-SUP-02 (answered → SUP-017): The same hex or an adjacent hex.
- Q-SUP-03 (answered → SUP-012): Yes.
- Q-SUP-04 (answered → SUP-018): Free; limited only by proximity.

## Out of scope
- Supply drain per minute of battle as an anti-stalemate tool: **deferred** (see [[future-ideas]]).
