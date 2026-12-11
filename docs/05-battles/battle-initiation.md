---
id: BIN
title: Battle initiation
status: decided
phase: unassigned
tags: [battle, campaign]
related: ["[[supply]]", "[[deployment]]", "[[campaign-mode]]", "[[multiplayer]]"]
updated: 2026-12-11
---

# Battle initiation

## Summary
A battle starts when a Brigade attacks an enemy Brigade by moving onto its hex. Everything else waits until it is settled. Depending on the mode, the battle is either played in real time or auto-resolved.

## Rules
- **BIN-001** (`decided`): A battle MUST start when a Brigade engages an enemy Brigade or attacks a defended location.
- **BIN-002** (`decided`): The supply state of each Brigade MUST be fixed when the battle starts (see [[supply]]).
- **BIN-003** (`decided`): Auto-resolve MUST always be available in the campaign.
- **BIN-004** (`decided`, revised by DEC-141 and DEC-143): In 2-player mode, auto-resolve MUST only happen if both players agree: after an offer, the attacker accepts or insists on fighting, before naming reinforcements. In single-player the human player MUST always choose between fighting and auto-resolve, whether attacking or defending. (DEC-143) When the human attacks and the AI defender does not retreat (BIN-005), the human MUST then choose fight or auto-resolve, ignoring any AI offer, and then name a reinforcement (BIN-010).
- **BIN-029** (`decided`, DEC-175): When a campaign battle is fought in real time, the players MUST choose on Fight which side is played; the AI plays the other.
- **BIN-005** (`decided`, revised by DEC-141): The **defender** MUST first pick one of:
  1. **Fight**: play the battle in real time.
  2. **Retreat**: only with P-BIN-01 SP, not Overextended (BIN-006) and with a usable hex (TRN-017). The defender picks the hex, the attacker moves into the vacated hex (TRN-011), and the retreating Brigade takes a morale hit (P-BIN-02).
  3. **Offer auto-resolve**.
- **BIN-006** (`decided`): An Overextended Brigade MUST NOT be able to retreat.
- **BIN-010** (`decided`, revised by DEC-141): The attacker MAY then likewise name one friendly Brigade **adjacent to the attacked hex** as reinforcements.
- **BIN-009** (`decided`, revised by DEC-141): Unless it retreats, the defender MAY then name one friendly Brigade **adjacent to the attacked hex** as reinforcements (max 2 Brigades per side, DEP-005).
- ~~BIN-011~~ (struck, DEC-141): the attacker picks the defender by moving onto it.
- ~~BIN-012~~ (struck, DEC-141): no Brigade can be disbanded while a battle is unsettled (BIN-014).
- ~~BIN-013~~ (struck, DEC-141): no Sections can be moved while a battle is unsettled (BIN-014).
- **BIN-014** (`decided`, DEC-141, revised by DEC-144): From the attack until the battle is settled, every command that is not one of this battle's choices or its result MUST be rejected, including ending the turn. (DEC-144) This includes a discard for the hand limit: the battle's choices and result are allowed first, and the discard follows the battle (CRD-020). No Card is drawn during a battle (CRD-008).
- **BIN-015** (`decided`, DEC-141): A reinforcing Brigade MUST NOT move on the campaign map as a result of the battle.
- **BIN-016** (`decided`, DEC-142, revised by DEC-143): After a defender's voluntary retreat (BIN-005), the attacker MUST count as having fought a battle that turn (TRN-031). (DEC-143) The attacker MUST NOT get the winner's morale rise (MOR-015); only the retreating side loses morale (P-BIN-02).
- **BIN-017** (`decided`, DEC-143): Until real battles exist, either Faction in the battle MAY send the placeholder battle result. (DEC-177) Real battles now exist; the placeholder result remains only as a developer launch option.
- **BIN-018** (`decided`, DEC-143, revised by DEC-145): A reinforcing Brigade (BIN-009, BIN-010) MUST count as having fought that turn, so it cannot move again that turn (TRN-031). (DEC-145) A Brigade that has already fought this turn MAY still join a later battle as reinforcement. It still MUST NOT move (BIN-015, TRN-031). (DEC-154) A Brigade that has bombarded this turn MAY still join a battle as reinforcement.
- **BIN-007** (`proposed`): Battles between AI Factions SHOULD always be auto-resolved.
- **BIN-008** (`proposed`): Auto-resolve SHOULD use a single combat formula, which also serves as the balance reference.

### Auto-resolve
- **BIN-019** (`decided`, DEC-166): Auto-resolve MUST be worked out in a few rounds of simple sums: each round each side deals damage from its Sections' attack values (P-BIN-03), reduced by armour and defence (HIE-013, HIE-014), until one side loses. It MUST give the same result a battle result form gives: a winner or a draw, and each Section's losses.
- **BIN-020** (`decided`, DEC-166): Each side's damage MUST vary by up to P-BIN-04 either way, drawn from the game's seeded random numbers, so a replay gives the same result.
- **BIN-021** (`decided`, DEC-166): A side MUST lose by morale breaking, as in a real battle: losses lower Section morale, Sections can rout (MOR-007, MOR-008), and a side with no Section left standing loses. Routed Sections survive (VIC-003).
- **BIN-022** (`decided`, DEC-166): Auto-resolve MUST also count Brigade morale and supply state (MOR-004, SUP-003), the defender's territory, base and trench bonuses (P-MAP-08, CRD-028), and reinforcing Brigades, which MUST join after the first round or two. Officer bonuses (OFF-007) MUST count once officers have them.
- **BIN-023** (`decided`, DEC-166): The player MUST NOT be shown a likely outcome before agreeing. After the battle they MUST see the result and a short summary.
- **BIN-024** (`decided`, DEC-167): Each round each Section MUST pick one enemy Section at random (seeded) to shoot, preferring ones it can hurt: anti-armour Sections go for armoured targets.
- **BIN-025** (`decided`, DEC-167): If no side has lost after P-BIN-05 rounds, the side with less total health left MUST lose, and retreats as a beaten side does (TRN-013, TRN-015). Equal totals MUST be a draw (VIC-008).
- **BIN-026** (`decided`, DEC-167): A Section MUST lose morale in proportion to the health it loses (a quarter of its health costs 25 points), and a smaller amount when a friendly Section is destroyed (P-BIN-06).
- **BIN-027** (`decided`, DEC-167): After a round in which a Section took no damage, a Medic in its Brigade MUST give it a little health back (ROS-009, P-ROS-02). A destroyed Section MUST NOT be revived.
- **BIN-028** (`decided`, DEC-168): Damage MUST be rounded to the nearest whole health point, and a hit that gets through MUST do at least 1.
- (DEC-168) In BIN-022, the defender's territory bonus means the Strategic Territory bonus (MAP-030). Plain ground in the defender's own territory gives no bonus.
- (DEC-169) Confirmed: reinforcements join in round P-BIN-07 and a side cannot lose before they arrive; routed Sections do not count towards health left at the round limit (BIN-025) and cannot rally during auto-resolve; a damaged Section hits as hard as a full one; "a quarter of its health" (BIN-026) means of full health, and a destroyed Section costs the whole side morale; a Medic heals 1 a round up to the health it started with, itself included, and Medics do not stack; both sides see the enemy's losses in the summary; a typed result is still accepted after both agree.
- (DEC-169) A defender gets the territory or base bonus (MAP-030) by standing there, held or not. Reinforcing Brigades get none.

```mermaid
flowchart TD
    A[Brigade moves onto enemy hex] --> D{Defender}
    D -->|Retreat| RT[Attacker moves in]
    D -->|Fight or offer auto-resolve| RD[Defender names reinforcements]
    RD --> RA[Attacker answers any offer, then names reinforcements]
    RA --> R[Real-time battle or auto-resolve]
```

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-BIN-01 | Retreat SP cost, voluntary retreat only (DEC-138) | 1 | placeholder |
| P-BIN-03 | Attack value per Section type | – | open |
| P-BIN-04 | Most that auto-resolve damage varies either way | 20% | placeholder |
| P-BIN-05 | Most rounds in an auto-resolve | 6 | placeholder |
| P-BIN-06 | Morale lost by each friendly Section when one is destroyed | 10 points | placeholder |
| P-BIN-07 | Auto-resolve round in which reinforcements join | 2 | placeholder |
| P-BIN-02 | Retreat morale penalty (DEC-138) | Same as a beaten defender's base morale loss (P-MOR-07, a placeholder: 10 percentage points, DEC-140) | placeholder |

## Open questions
- Q-BIN-01 (answered → BIN-019, DEC-166): Rounds of simple sums with a little seeded luck; a side loses when its morale breaks.
- Q-BIN-05 (answered → TRN-008): The attacker picks the defender by moving onto it.
- Q-BIN-06 (answered → BIN-014): No. A battle is settled before anything else happens.
- Q-BIN-08 (answered → TRN-041): The Brigade stops before the unseen enemy, and no battle starts.
- Q-BIN-09 (answered → TRN-017): No exception for an HQ; the one retreat rule applies everywhere.
- Q-BIN-10 (answered → BIN-016, DEC-143): No; only the retreating side loses morale.
- Q-BIN-07 (answered → BIN-012, BIN-013): A disbanded Brigade cancels the pending battle; a Brigade in a pending battle cannot give or receive Sections.
- Q-BIN-02 (answered → BIN-005, BIN-006): Defender chooses Fight / Retreat / Offer auto-resolve.
- Q-BIN-03 (answered → BIN-009): The defender picks one adjacent friendly Brigade to join.
- Q-BIN-04 (answered → BIN-010): Yes, the same as the defender.
