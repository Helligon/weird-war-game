---
id: TRN
title: Turn structure
status: decided
phase: unassigned
tags: [campaign]
related: ["[[resources]]", "[[supply]]", "[[upkeep-and-desertion]]", "[[battle-initiation]]"]
updated: 2026-12-04
---

# Turn structure

## Summary
How a campaign turn flows. Players take alternating turns; each turn runs through the phases below.

## Rules
- **TRN-001** (`decided`): Each turn, a Faction MUST receive SP and CP income (see [[resources]]).
- **TRN-002** (`decided`): During a turn, a player MAY distribute SP from the reserve to Brigades, form Brigades, play Cards and move Brigades. The commands in code so far are: end turn, distribute SP, move Brigade, transfer Section (`transferSection`), upgrade FOB (`upgradeFob`), play Card, discard (`discard`), roll Brigade (`rollBrigade`) and confirm Brigade (`confirmBrigade`) (DEC-126).
- **TRN-003** (`decided`, revised by DEC-141): **Contact** MUST happen only when a Brigade is ordered onto a hex that holds an enemy Brigade. Contact MUST start a battle (see [[battle-initiation]]). Being next to an enemy Brigade MUST have no effect.
- **TRN-004** (`decided`): Brigades MUST pay upkeep each turn (see [[upkeep-and-desertion]]).
- **TRN-006** (`decided`): The campaign map MUST be turn-based. Battles MUST be real-time.
- **TRN-007** (`decided`): Campaign turns MUST alternate: each player takes a full turn in sequence.
- **TRN-008** (`decided`, revised by DEC-141): An attack MUST be a move whose last hex holds the enemy Brigade. The Brigade MUST walk to the hex before it, and the battle starts at once with each Brigade on its own hex. One order MAY march several hexes and attack. The hex the Brigade attacks from MUST NOT be occupied by a friendly Brigade (TRN-020).
- **TRN-041** (`decided`, DEC-141, revised by DEC-143 and DEC-145): When a path runs into an enemy Brigade the player cannot see, the moving Brigade MUST stop before it, pay only for the hexes walked and now see it. No battle starts; the player decides whether to attack. (DEC-143) If the hex before the enemy holds a friendly Brigade, the mover MUST stop on the last free hex before that (TRN-020). For Forced March see CRD-031. (DEC-145) Whether the player cannot see the enemy Brigade MUST be judged when the order is given.
- **TRN-009** (`decided`, revised by DEC-104): A Brigade MUST capture an ST by staying on it for a turn: it ends its owner's turn on the ST and is still there at the start of its Faction's next turn. The capture MUST be completed only by the **same** Brigade that started it. An HQ MUST NOT be captured by standing on it. An HQ falls when its health reaches 0, however that happens (MAP-004, BOM-016, MAP-035). (DEC-134) If both HQs reach 0 health in one action, the Faction that dealt the damage wins. (DEC-136) If neutral damage (damage with no Faction as its source) takes both HQs to 0 health in one action, the game is a draw: nobody wins. (DEC-138) If one HQ reaches 0 health from neutral damage and the other from a Faction's damage in the same action, that Faction wins.
### Battles over an ST being captured or held
- **TRN-010** (`decided`): If a Brigade on an ST is attacked, the battle MUST be fought as usual.
- **TRN-011** (`decided`, revised by DEC-141): When the defender leaves its hex, by losing or by retreating, the attacker MUST move into it, at no SP cost. On an ST it begins capturing (TRN-009).
- **TRN-012** (`decided`): If the defender wins, it MUST stay on the hex, and any capture in progress MUST carry on uninterrupted (it completes at the start of the defender's next turn).
### After a battle
- **TRN-013** (`decided`, revised by DEC-141 and DEC-145): A defeated defender MUST retreat (TRN-017). (DEC-145) Battle losses MUST be applied before the beaten defender retreats.
- **TRN-017** (`decided`, revised by DEC-141): A retreat, whether voluntary (BIN-005) or after a defeat, MUST go to a passable hex next to the defender that is neither the hex the attack came from nor a hex next to that one. This leaves three hexes. A beaten defender's retreat is free; a voluntary retreat costs P-BIN-01 SP.
- ~~TRN-018~~ (struck, DEC-141): retreats are no longer towards a base (TRN-017).
- **TRN-019** (`decided`, revised by DEC-141): For a voluntary retreat the defender MUST pick the hex. After a defeat the hex MUST be picked at random from the usable ones, using the seeded random source.
- **TRN-020** (`decided`, revised by DEC-104): Two Brigades MUST NOT share a hex, friendly or not. A move MUST NOT end on an occupied hex. A moving Brigade MAY pass through a hex occupied by a friendly Brigade, as long as the move does not end there. (DEC-141)
- **TRN-039** (`decided`, DEC-126, revised by DEC-127 and DEC-128): A Brigade with 0 SP MAY always move 1 hex, as long as there is a passable hex to move to, so it can at least try to limp home (SUP-006). (DEC-127) This limp move applies only at exactly 0 SP, not when the Brigade merely cannot afford the next hex. It MAY be used once per turn and moves 1 hex. (DEC-141) It MAY be used to attack an adjacent enemy Brigade, and that attack costs no SP (TRN-036): the risk is the attacker's. The hex MUST count toward the Slow cap (P-SUP-10). (DEC-128) At exactly 0 SP, an order for more than 1 hex MUST be rejected; the player MUST order exactly 1 hex. A Brigade that spends its last SP moving MAY still limp 1 more hex in the same turn, because the limp is once per turn at exactly 0 SP.
- **TRN-021** (`decided`, revised by DEC-141): A retreating Brigade MAY pass through a friendly Brigade: it carries on in the same straight line to the first free hex, at no extra cost.
- **TRN-022** (`decided`, revised by DEC-141): If that line reaches an impassable hex (TRN-023) before a free one, the retreat hex is not usable.
- **TRN-023** (`decided`, revised by DEC-104): A hex MUST be impassable if it is impassable terrain, the map edge, or occupied by an enemy Brigade. An impassable hex MUST block the whole path through it, not only a move that ends on it.
- **TRN-024** (`decided`): Impassable terrain for ground Brigades MUST include mountains, sea and rivers, except a river hex with a bridge (MAP-054, DEC-114).
- **TRN-025** (`proposed` by Alex, tentative): Marsh MAY also be impassable.
- ~~TRN-026~~ (superseded by MAP-054, DEC-122): A river hex with a bridge SHOULD be passable. MAP-054 now decides that a bridge makes a river hex passable.
- **TRN-027** (`proposed`): A Brigade SHOULD only be able to enter a hex that **every** one of its Sections can enter (in line with SUP-025, slowest Section).
- **TRN-028** (`decided`): Enemy Brigades MUST block air movement, just as they block ground movement. An air Brigade MAY only enter an enemy-occupied hex to attack it.
- **TRN-014** (`decided`, revised by DEC-141): A defeated defender with no usable retreat hex (TRN-017) MUST be destroyed.
- **TRN-015** (`decided`, revised by DEC-110): A defeated attacker MUST stay on the hex it attacked from: the hex where contact stopped it (TRN-008), or the hex it stood on for an attack from an adjacent hex (TRN-036). It does not move.
- **TRN-016** (`decided`): An ST or FOB MUST give its owner no income while an enemy Brigade is on its hex.
- **TRN-005** (`decided`): Each player's turn MUST run in this order:
  1. **Start of turn:** resolve captures (TRN-009); then HQ and FOB recovery (MAP-038) and Brigade healing on a friendly HQ or FOB (MAP-039), DEC-134; count down timers (wounded officers, roster cooldowns).
  2. **Income:** SP to the reserve, CP to the player. STs and FOBs with an enemy Brigade on them pay nothing (TRN-016). Income comes from STs and FOBs; the HQ is exempt and always pays (MAP-024, RES-011).
  3. **Draw:** draw 1 Card (CRD-005, CRD-014).
  4. **Actions.** First thing, before any other command, the player discards down to P-CRD-03 if the hand is over the limit (CRD-006, CRD-020, DEC-126). Then, in any order: resupply, form Brigades, move Sections between Brigades, play Cards, move and attack (battles happen immediately), bombard.
  5. **End of turn:** upkeep and desertion (see [[upkeep-and-desertion]]); undead rot check (SUP-023).

```mermaid
flowchart LR
    A[Start: captures, timers] --> B[Income]
    B --> C[Draw Card]
    C --> D[Actions: any order]
    D --> E[End: upkeep/desertion, undead rot]
```

- **TRN-029** (`decided`): SP MUST be deducted immediately as a Brigade moves.
- **TRN-030** (`decided`): A Brigade's movement MAY be split across the Actions phase (e.g. move, resupply, move again). SP is the only limit.
- **TRN-031** (`decided`): A Brigade that has fought a battle MUST NOT move again that turn.
- **TRN-032** (`decided`): A Brigade formed this turn MAY move straight away.
- **TRN-033** (`decided`): The first player MUST be chosen at random. The second player MUST start with 1 extra Card (P-TRN-01).
- **TRN-034** (`decided`, DEC-104): The first player MUST receive income on turn 1, like every later turn (TRN-005).
- **TRN-036** (`decided`, revised by DEC-141): An attack MUST cost P-TRN-02 SP on top of the cost of the hexes walked. P-TRN-02 MUST NOT be set below 1. A Brigade that cannot pay both MUST NOT attack; it moves as far as its SP allows (SUP-006). The exceptions are the limp move (TRN-039) and Forced March (CRD-022).
- ~~TRN-037~~ (struck, DEC-141): replaced by BIN-014: nothing else happens while a battle is unsettled.
- **TRN-038** (`decided`, DEC-121): The first player MUST draw a Card on turn 1, like every later turn (TRN-005, CRD-005), so their turn-1 hand is P-CRD-01 + P-CRD-02 Cards.
- **TRN-035** (`decided`, DEC-104): The turn number MUST count Faction turns, not rounds: each Faction's turn adds 1, so turn 1 is the first player's and turn 2 is the second player's.
- **TRN-040** (`decided`, DEC-127): Turn 1 MUST begin only after setup has ended, that is after every Faction has confirmed its starting Brigade (BRG-038). The first player's turn-1 income (TRN-034) and first Card draw (TRN-038) MUST happen only then. TRN-034 and TRN-038 still say the first player gets income and a draw on turn 1; this rule only says when turn 1 starts.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-TRN-01 | Extra starting Cards for the second player | 1 | decided |
| P-TRN-02 | SP cost of attacking an adjacent enemy hex (TRN-036); at least 1 | 1 (placeholder) | proposed |

## Edge cases
- A path whose last hex holds a friendly Brigade is accepted when the Brigade runs out of SP (SUP-006) before reaching it and stops earlier on an empty hex. Only a move that would actually end on the occupied hex is rejected (TRN-020, DEC-113). An attack from a hex held by a friendly Brigade is still rejected (TRN-008).
- (DEC-145) The TRN-041 case of a friendly Brigade on the hex before an unseen enemy cannot happen: every Section has a sight of at least 1 (FOW-004), so an adjacent friendly Brigade always sees that enemy.
- (DEC-161) A Brigade MAY move onto an enemy HQ hex. Standing there blocks resupply from it (SUP-027); it does not capture it (TRN-009).
- (DEC-160) A hidden enemy cannot block a retreat: every hex a retreat line checks is next to the retreating Brigade or a friendly one it passes through, so it is always seen (FOW-004). This corrects the DEC-145 note that a rejected pick may reveal an unseen enemy. SCR-023 stays as a safeguard.

## Open questions
- Q-TRN-10 (answered → TRN-039): A Brigade with exactly 0 SP may move 1 hex, once per turn. It may attack an adjacent enemy for no SP (DEC-141), and the hex counts toward the Slow cap (DEC-127).
- Q-TRN-05 (answered → TRN-017): 1 hex, free after a defeat, away from the attack (DEC-141).
- Q-TRN-06 (answered → TRN-020, TRN-021): No sharing; a retreating Brigade passes through a friendly one, moving 1 extra hex.
- Q-TRN-07 (answered → TRN-023): Terrain, the map edge, enemy Brigades.
- Q-TRN-08 (answered → TRN-024): Mountains, sea, rivers; marsh maybe.
- Q-TRN-09 (answered → TRN-028): No; enemies block air travel unless the air Brigade is attacking them.
- Q-TRN-01 (answered → TRN-005): Phase order decided; upkeep at the end of the turn.
- Q-TRN-04 (answered → TRN-010 to TRN-012): Fought as usual; the winner holds the hex.
- Q-TRN-02 (answered → TRN-007, TRN-008): Alternating turns; battles happen immediately.
- Q-TRN-03 (answered → TRN-009): Stay on it for a turn.
