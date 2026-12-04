---
id: BOM
title: Bombardment
status: decided
phase: unassigned
tags: [battle, campaign]
related: ["[[battle-initiation]]", "[[map-and-locations]]", "[[vehicles]]", "[[brigades]]", "[[fog-of-war]]", "[[morale]]"]
updated: 2026-12-04
---

# Bombardment

## Summary
A second type of combat besides the standard battle. A bombardment is **one-sided**: the attacker fires at a target from range and the target cannot fire back. It is calculated instantly on the campaign map. Any Brigade with Artillery can bombard, and so can HQs. FOBs cannot bombard. HQs and FOBs have health (their garrison): bombarding an FOB to 0 levels it, and bombarding an HQ to 0 wins the game.

## Rules
### General
- **BOM-001** (`decided`): There MUST be two types of combat: the **standard battle** ([[battle-initiation]]) and the **bombardment**.
- **BOM-002** (`decided`): In a bombardment, the target MUST NOT be able to fire back.
- **BOM-006** (`decided`): A bombardment MUST be calculated instantly on the campaign map, with a short shelling animation over the target hex. No real-time battle is played. (DEC-152) The animation is left out of the demo and built later.
- **BOM-007** (`decided`): The target MUST be visible to the attacker, either in line of sight (within the player's sight, [[fog-of-war]]) or revealed by Recon.

### Who can bombard
- **BOM-003** (`decided`): Artillery and HQs MUST be able to bombard a target several hexes away (P-BOM-01). FOBs MUST NOT bombard; they can only attack adjacent enemies (MAP-036).
- **BOM-008** (`decided`): Any Brigade with at least one Artillery Section MAY bombard. Bombardment strength MUST increase with each extra Artillery Section.
- **BOM-032** (`decided`, DEC-152): Each surviving Artillery Section MUST deal its full bombardment damage, whatever its health. A Brigade's shot MUST cost the same SP (P-BOM-03) however many Artillery Sections it has.
- **BOM-009** (`decided`): Range MUST depend on artillery type (e.g. mortars 2 hexes, field guns 5) (P-BOM-01). (DEC-151: the field gun's range changed from 3 to 5.)

### Cost and timing
- **BOM-010** (`decided`): Bombarding MUST cost the Brigade SP (shells), less than a battle (P-BOM-03).
- **BOM-011** (`decided`): Bombarding MUST end that Brigade's movement for the turn. The Brigade MAY move into position before firing.
- **BOM-012** (`decided`): An HQ MAY bombard once, then MUST wait a 1-turn cooldown (reloading) before firing again, so at most every other turn (P-BOM-04). Its shells MUST come from the reserve.

### Targets and effects
- **BOM-013** (`decided`): Valid targets MUST be enemy Brigades, HQs and FOBs. Supply, Command and Major STs MUST NOT be targets (there is no garrison to hit).
- **BOM-014** (`decided`): A Brigade on an ST MUST take less bombardment damage; on a Major ST, less still (MAP-029) (P-BOM-05).
- **BOM-015** (`decided`): Bombardment MUST reduce the target's health **and** lower its Brigade base morale, so the effect carries into its next battle ([[morale]]) (P-BOM-02). (DEC-133) The health lost by a Brigade is spread across its Sections (BRG-041).
- **BOM-017** (`decided`): Bombardment MAY wipe out a Brigade. (DEC-133) Its damage is spread across the Brigade's Sections (BRG-041).
- **BOM-016** (`decided`): Bombardment MUST reduce an enemy HQ's or FOB's health (MAP-032). An FOB at 0 health becomes a Levelled FOB (MAP-010). An HQ at 0 health loses its owner the game (MAP-004). (Replaces the earlier rule "bombard before capturing".)
- **BOM-019** (`decided`): Bombarding an HQ or FOB with an enemy Brigade on it MUST hit both. The Brigade gets its usual defence bonus, so it takes reduced damage.
- **BOM-025** (`decided`, DEC-137): An HQ's bombardment MUST count as heavy weaponry against bases (MAP-042), so it does full damage (P-BOM-02). A Brigade standing on an HQ or FOB MUST get the same damage reduction as on an ST (BOM-014, P-BOM-05): HQs and FOBs count as STs for that reduction.
- **BOM-026** (`decided`, DEC-142): When the named target is a Brigade on an HQ or FOB, the base MUST be hit too. The Brigade gets its defence bonus for being in a base (BOM-019, BOM-025).
- **BOM-027** (`decided`, DEC-142): The bombardment morale drop (BOM-015) MUST NOT be reduced on an ST, HQ or FOB.
- **BOM-028** (`decided`, DEC-142, revised by DEC-143): Trenches (CRD-028) MUST increase a Brigade's defence against bombardment. (DEC-143) They MUST reduce its bombardment damage by the same share as an ordinary ST (P-BOM-05). This MUST NOT be combined with a base or ST reduction (BOM-014, BOM-025, BOM-030).
- **BOM-029** (`decided`, DEC-142, revised by DEC-143): A bombardment of a hex that holds anything of the attacker's own (a base, an ST, a Brigade or a Garrison Section, MAP-047) MUST be rejected. (DEC-143) An own ST with no Brigade on it counts. A Brigade or HQ MUST NOT bombard its own hex: the target MUST be at least adjacent.
- **BOM-030** (`decided`, DEC-142): On a Major ST, the ST and Major ST damage reductions (BOM-014) MUST multiply, and the result MUST be rounded down once. The values of P-BOM-05 and P-MAP-07 MUST be chosen so that a Brigade on a Major ST takes less damage than on another ST.
- **BOM-031** (`decided`, DEC-142, revised by DEC-143): Playing Continuous Shelling on an HQ that is not on cooldown (BOM-012) MUST be rejected, and no CP is spent. (DEC-143) It MUST also be rejected, with no CP spent, on an Artillery Brigade that has not fired this turn, and the player MUST be notified of that rejection.
- **BOM-021** (`decided`): Brigades MAY also assault an adjacent HQ or FOB in a one-sided auto-resolved attack, but do little damage without heavy weaponry (MAP-035).
- **BOM-022** (`decided`): The **Continuous Shelling** Card MUST reload an Artillery Brigade, an HQ or a Bomber Squadron, letting it fire again (ignores the cooldown; see [[cards]]).
- **BOM-023** (`decided`): A Brigade MUST bombard at most once per turn. Continuous Shelling gives it a second shot that turn. (DEC-153) Each further Continuous Shelling gives another shot, so there is no limit of two.
- **BOM-024** (`decided`): Every bombardment, including the second shot, MUST cost SP (BOM-010).
- **BOM-033** (`decided`, DEC-153): A Brigade that has already fought a battle this turn MUST NOT bombard.
- **BOM-034** (`decided`, DEC-154): A Section that has fired or fought this turn MUST NOT fire again from another Brigade, for example after a transfer.
- **BOM-035** (`decided`, DEC-156): Playing Continuous Shelling on a Brigade that has no gun able to fire (its Artillery Sections have all fired or fought from another Brigade, BOM-034) MUST be rejected, and no CP is spent.
- **BOM-020** (`decided`): Bombardment MUST NOT count as feeding for undead (SUP-023); only real battles do.
- ~~BOM-018~~: withdrawn. STs are not bombardment targets (BOM-013).

### Air (deferred)
- **BOM-004** (`deferred`): Bomber air units MAY bomb an adjacent hex in a one-sided attack.
- **BOM-005** (`deferred`): Fighter air Brigades MAY attack other air Brigades.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-BOM-01 | Bombardment range by source | Keys, in order: `fieldgun` (TEC-017). field gun 5 (placeholder), mortar 2 (example) | decided (examples), open (full list) |
| P-BOM-02 | Damage and morale effect | Keys, in order: `damage`, `morale`, `fieldgun` (TEC-017, DEC-148). `damage` is the HQ's. `morale` applies to both shooters, in percentage points, placeholder 10. `fieldgun` is damage per surviving field gun Section, placeholder 4 (BOM-008, DEC-151) | open |
| P-BOM-03 | SP cost per bombardment | Keys, in order: `hq`, `fieldgun` (TEC-017). Less than a battle; placeholder 2 SP for a field gun Brigade (DEC-151). A Brigade pays from its own SP, an HQ from the reserve | decided (principle), open (value) |
| P-BOM-04 | HQ bombardment cooldown | 1 turn | decided |
| P-BOM-05 | Damage reduction on ST / Major ST; the ordinary ST share is also used for trenches (BOM-028, MAP-061) | – | open |
| P-BOM-06 | HQ bombardment range | – | open |

## Open questions
- Q-BOM-01 (answered → BOM-006): Calculated instantly, with an animation.
- Q-BOM-02 (answered → BOM-008, BOM-009): Any Brigade with Artillery; range by type.
- Q-BOM-03 (answered → BOM-010, BOM-011): Costs SP; ends movement.
- Q-BOM-04 (answered → BOM-012): Once, then a 1-turn cooldown.
- Q-BOM-05 (answered → BOM-013, BOM-014, BOM-016): Brigades, plus HQs and FOBs before capture.
- Q-BOM-06 (answered → BOM-015): Lowers health and morale.
- Q-BOM-07 (answered → BOM-016): Bombard until 0 health; no direct capture.
- Q-BOM-08 (answered → MAP-032, BOM-016): HQs and FOBs have health (garrison).
- Q-BOM-09 (answered → BOM-013): STs aren't targets.
- Q-BOM-10 (answered → BOM-019): Both; the Brigade gets reduced damage.
- Q-BOM-11 (answered → BOM-020): Only real battles.
- Q-BOM-12 (answered → BOM-003): Moot; FOBs don't bombard.
- Q-BOM-13 (answered → BOM-023, BOM-024): Once per turn; Continuous Shelling gives a second, also paid in SP.
- Q-BOM-14 (answered → BOM-003): No. FOBs only attack adjacent enemies.
- Q-BOM-15 (answered → BOM-028, DEC-143): The same share as an ordinary ST, not combined with a base or ST reduction.
- Q-BOM-16 (answered → BOM-029, DEC-143): Yes, both count.
- Q-BOM-17 (answered → BOM-031, DEC-143): Yes, rejected with no CP spent, and the player is notified.
