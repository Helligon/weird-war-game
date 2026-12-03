---
id: CRD
title: Cards
status: decided
phase: unassigned
tags: [cards]
related: ["[[resources]]", "[[supply]]", "[[brigades]]", "[[map-and-locations]]", "[[fog-of-war]]", "[[heroes]]"]
updated: 2026-12-03
---

# Cards

## Summary
Cards are one-off effects played on the campaign map by paying CP. They work like a deck and hand: you start with 5, draw 1 per turn, and can hold up to 8. A Card's rarity comes from how many copies are in the deck and its CP cost, not from cooldowns or play limits. There's a shared core of Cards plus faction-only Cards.

## Rules
### Deck and hand
- **CRD-003** (`decided`): Cards MUST use a deck-and-hand model.
- **CRD-004** (`decided`): Each player MUST start the game with 5 Cards in hand (P-CRD-01).
- **CRD-005** (`decided`): Each player MUST draw 1 Card per turn (P-CRD-02).
- **CRD-006** (`decided`): The hand limit MUST be 8 (P-CRD-03). Whenever a hand holds more than P-CRD-03 Cards, the player MUST discard down to P-CRD-03, first thing in the Actions phase (TRN-005, CRD-020, DEC-126).
- **CRD-007** (`decided`): A "Draw 2" Card MUST exist.
- **CRD-014** (`decided`): A player with a full hand MUST still draw, then discard down to P-CRD-03 at the start of the Actions phase (CRD-006, TRN-005, DEC-126).
- **CRD-015** (`decided`, revised by DEC-121): When the deck is empty at a draw, the discard pile MUST be shuffled back in to form a new deck. The reshuffle MUST happen at the next draw, not the moment the deck empties.
- **CRD-016** (`decided`): In the campaign, the player's deck MUST contain every Card they have unlocked (this may change).
- **CRD-018** (`decided`): The player who goes second MUST start with 1 extra Card (TRN-033).
- **CRD-017** (`decided`): Card unlocks MUST carry over between campaigns.

### Playing Cards
- **CRD-001** (`decided`): Playing a Card MUST cost CP. A Card MAY also cost SP if its text says so.
- **CRD-008** (`decided`, revised by DEC-121 and DEC-144): Cards MUST only be played on the campaign map, never during a battle. While a battle is unsettled no Card can be played (BIN-014, DEC-141). (DEC-144) No Card MUST be drawn during a battle.
- **CRD-009** (`decided`): There MUST be no limit on Cards played per turn and no cooldowns. Rarity comes from the number of copies in the deck and from CP cost.
- **CRD-010** (`decided`): A Card MAY have play conditions, e.g. "only on a Brigade on a Supply ST/HQ/FOB" or "only on a Brigade that has been in battle this turn".

- **CRD-019** (`decided`, DEC-114, revised by DEC-121 and DEC-126): The **Bridgelayer** Card MUST place a bridge (MAP-054) on a single river hex. The chosen river hex MUST be on or next to one of the player's own Brigades, which means it is visible. "A passable land hex on each side" MUST mean two neighbours on opposite sides of the river hex that are both passable land. A hex that already has a bridge MUST be rejected. One bridge spans one river hex. A river neighbour, bridged or not, MUST NOT count as passable land, so the Card cannot bridge a river that is two hexes wide (MAP-056). The bridge's owner is set by MAP-057.
- **CRD-020** (`decided`, DEC-121, revised by DEC-126 and DEC-144): When a hand holds more than P-CRD-03 Cards, the owner MUST pick which Cards to discard. Every other command MUST be rejected until the hand holds P-CRD-03 or fewer Cards (CRD-006, CRD-014). Each discard command MUST remove exactly one Card. A discard when the hand holds P-CRD-03 or fewer Cards MUST be rejected. (DEC-144) While a battle is unsettled, this battle's choices and its result MUST still be accepted (BIN-014), and the discard MUST happen after the battle.
- **CRD-021** (`decided`, DEC-121): The Resupply Card MUST work like the resupply command (SUP-028): it moves the smallest of the amount asked, the Brigade's room and the reserve. It has no range limit, and an adjacent enemy MUST NOT block it.
- **CRD-022** (`decided`, DEC-121, revised by DEC-126 and DEC-143): The Forced March Card MUST be one move of up to P-CRD-06 hexes, on top of normal movement and free of SP, played all at once (except after an unseen-enemy halt, CRD-031). It MAY end in an attack (TRN-008); the attack uses one of the P-CRD-06 hexes and costs no SP (DEC-141). These hexes MUST NOT count toward the Slow cap (P-SUP-10).
- **CRD-031** (`decided`, DEC-143, revised by DEC-144 and DEC-146): When a Forced March path runs into an enemy Brigade the player cannot see, the march MUST halt as in TRN-041, and the Card MUST still be spent. The player MAY then give a further order using the unspent Forced March hexes, for example to move round the enemy. (DEC-144) The unspent hexes MUST last until the end of the player's turn, and the further order MAY end in an attack (CRD-022). The game MUST NOT reroute the Brigade automatically. (DEC-146) The unspent hexes MUST be P-CRD-06 minus the hexes walked, even if the halted order was shorter than P-CRD-06. They MUST be used in exactly one further order. If another unseen enemy halts that order, the player MAY order again with the hexes still left. A later halted Forced March on the same Brigade MUST replace the earlier unspent hexes. A Brigade that has fought since the halt MUST NOT use them.
- **CRD-032** (`decided`, DEC-150): A Card MUST NOT be placed on a hex the player cannot currently see. The placement MUST be rejected for the same reason whatever is on that hex, so the rejection reveals nothing unseen (FOW-021).
- **CRD-023** (`decided`, DEC-121, revised by DEC-124): The Field depot and New FOB Cards MUST be placed on or next to one of the player's own Brigades. The hex MUST be passable, with no location and no enemy Brigade on it, and MUST NOT be a river hex, bridged or not (MED-007). The New FOB also has to be within the player's territory (MAP-011).
- **CRD-024** (`decided`, DEC-121): For the Sabotage Card, "one turn" MUST last until the owner's next Income phase. The player MUST be able to see the target (FOW-003). The target MAY be an ST **or an FOB**. (DEC-130) If the sabotaged ST or FOB is captured before its owner's next Income phase, the pause MUST end when the location changes owner, and the new owner MUST be paid normally. This only matters with 3 or more Factions. (DEC-135) If the sabotaged FOB is levelled (MAP-010), the pause MUST end: the location becomes a neutral Supply ST (MAP-041), which cannot be sabotaged.
- **CRD-025** (`decided`, DEC-121, revised by DEC-144 and DEC-146): A played Card MUST go to the discard pile after its effect has run, not before. (DEC-144) The random small Brigade Card is the exception: it MUST be used up when its Brigade is confirmed (BRG-008). (DEC-146) Until then it stays in the hand, and it MAY be discarded (BRG-043).
- **CRD-026** (`decided`, DEC-121): If the deck cannot deal every Faction's starting hand (CRD-004, CRD-018), that MUST be an error at game start.
- **CRD-027** (`decided`, DEC-121): If the deck and the discard pile are both empty, nothing MUST be drawn and the turn MUST go on.
- **CRD-029** (`decided`, DEC-140): The Heal Brigade Card MUST NOT be played on a Brigade already at full health; the play MUST be rejected.
- **CRD-030** (`decided`, DEC-142): The Rousing Speech Card MUST be played only on the player's own Brigade. A play on a Brigade at 100% morale (MOR-016) MUST be rejected.

### Card pools
- **CRD-028** (`decided`, DEC-137, revised by DEC-138, DEC-142, DEC-143, DEC-144, DEC-146 and DEC-149): The Dig in Card MUST place trenches on a hex, and the player MUST have a Brigade of their own standing on the target hex when the Card is played. The trenches belong to the hex, not to a Brigade, and MUST last for the rest of the game. Any Brigade defending on that hex, of any Faction, MUST get the same defensive bonus as a Brigade defending in a base (the ST defender bonus, MAP-030, P-MAP-08). If the hex changes owner, the trenches MUST stay, for the next Brigade that stands on the hex. The Card MUST cost P-CRD-10 CP. (DEC-149) The target MUST be a passable terrain hex with no HQ, FOB, ST or bridged river; any other target MUST be rejected. (DEC-142) The Card MUST be rejected on a hex that already has trenches. (DEC-144) The trenches MUST NOT be owned by any Faction; they are treated as a terrain feature. A Faction MUST first see them only when the hex is in its territory (MAP-016, MAP-027) or sight range. (DEC-144 replaces the earlier rules on who sees trenches, including that their owner always sees them.) The bonus MUST apply to a defender only, and MUST NOT stack with a base bonus. Trenches also increase defence against bombardment (BOM-028). (DEC-143) (DEC-146) Once a Faction has seen trenches, it MUST remember them like a location (FOW-009), including when the hex is out of its territory and sight. (DEC-143) The rule against stacking MUST cover every ST bonus (Supply, Command and Major) as well as a base bonus. A reinforcing Brigade (BIN-009, BIN-010) MUST NOT get the trench bonus, because it is not on the attacked hex.
- **CRD-011** (`decided`): There MUST be a shared core of Cards available to every Faction, plus faction-only Cards (e.g. turning enemies into Thralls for the Central Powers; calling in a seconded Section for the Entente).
- **CRD-012** (`decided`): Cards MUST be unlocked through the campaign. Completing the campaign MUST unlock all Cards.
- **CRD-013** (`decided`): In multiplayer, each player MUST build a deck before the match, within a minimum and maximum size (P-CRD-04, P-CRD-05).

## Card list
| Card | Effect | Cost | Pool | Status |
|---|---|---|---|---|
| Gain SP | Adds a fixed amount of SP (P-RES-07) to the reserve (RES-007) | CP | Core | decided |
| Resupply | Resupplies a Brigade **anywhere**, ignoring the usual need to be near a Supply ST, HQ or FOB. Works like the resupply command (CRD-021) | CP | Core | decided |
| Heal Brigade | Heals a Brigade anywhere by 50% of its **maximum** health (not above full), spread across its Sections (BRG-041); cannot be played on a Brigade at full health (CRD-029) | CP | Core | decided |
| Field depot | Places a full Supply ST (earns SP, resupply point, capturable) where a Brigade stands (placement: CRD-023). **Single use: removed from the deck after playing** | CP | Core | decided |
| New FOB | Places an FOB on or next to one of your Brigades and within your territory (no ST needed; placement: CRD-023, MAP-011). **Single use: removed from the deck after playing** | CP (standard) | Core | decided |
| Random small Brigade | A small random Brigade of P-CRD-09 Sections, placed at any own HQ or FOB chosen at confirm; the draw is confirmed or re-rolled for CP, and the Sections' SP is paid from the reserve at confirm; the Card stays in the hand until then and is used up at confirm (BRG-008, BRG-043, DEC-147) | CP | Core | decided |
| Extra Section | +1 to a Brigade's Section cap, permanent, +1 at most in total (BRG-022) | CP | Core | decided |
| Starting Brigade boost | Improves the starting Brigade | CP | Core | decided |
| Choose a hero | The player chooses a hero from their unlocked heroes, who joins any Brigade **immediately**, wherever it is; costs more each time (HER-018) | CP | Core | decided |
| Draw 2 | Draw 2 Cards | CP | Core | decided |
| Forced march | One move of up to 3 hexes (P-CRD-06) on top of normal movement, free of SP, played all at once; the hexes don't count toward the Slow cap. It may end in an attack, which uses one of the hexes (CRD-022). An unseen enemy halts it, and the unspent hexes may be used in one further order (CRD-031) | CP | Core | decided |
| Rousing Speech | + morale for one of your own Brigades (P-CRD-07, CRD-030) | CP | Core | decided |
| Sabotage | Pauses an enemy ST's or FOB's income until the owner's next Income phase (CRD-024) | CP | Core | decided |
| Dig in | Places permanent trenches on the hex of an own Brigade (passable terrain; no HQ, FOB, ST or bridged river). Any Brigade defending on that hex gets the base defensive bonus (CRD-028) | CP | Core | decided |
| Recon | Reveals a hex and all its neighbours through fog of war; the reveal ends, but what it showed is remembered (FOW-008, FOW-020; see [[fog-of-war]]) | CP | Core | decided |
| Hasty Repairs | Restores 25% of an HQ's or FOB's **maximum** health (MAP-040), rounded up, at least 1; targets only your own HQ or FOB; cannot be played on a base at full health | CP | Core | decided |
| Fortified Position | Restores 50% of an HQ's or FOB's **maximum** health (MAP-040), rounded up, at least 1; targets only your own HQ or FOB; cannot be played on a base at full health | CP | Core | decided |
| Continuous Shelling | Reloads an Artillery Brigade, an HQ or a Bomber Squadron (deferred with air units), letting it fire again. The extra shot still costs SP. Rejected if there is nothing to reload (BOM-031) | CP | Core | decided |
| Free re-rolls | Gives a number of free re-rolls when forming a Brigade (P-BRG-08), kept until the next confirm; playing twice adds the counts (BRG-024) | CP | Core | decided |
| Call In The Big Guns | Form a Brigade by **choosing** its Sections and officer; SP paid from the reserve (BRG-032) (working title) | CP | Core | decided |
| Bridgelayer | Places a bridge (MAP-054) on a single river hex that has passable land on opposite sides (CRD-019) | CP | Core | decided |
| Named Brigade Cards | Call in a special named Brigade with its own bonuses: Barnum's Brigade, Haig's Heroes, Australian Light Brigade, Helsing's Hunters, 5th Kaiservolk, Grand Duke's Guard, The Red Baron, Billy's Crack Shots, Angels of Mannequin Hill (working titles) | CP | Faction-specific? | decided |
| Turn enemies | Converts routed enemy infantry into Thralls | CP | Central Powers | proposed |
| Seconded Section | Calls in a Section from the other Entente Faction | CP | Entente | proposed |
| Defector | Gives a defected enemy Section | CP | – | proposed |

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-CRD-01 | Starting hand size | 5 | decided |
| P-CRD-02 | Cards drawn per turn | 1 | decided |
| P-CRD-03 | Hand limit | 8 | decided |
| P-CRD-04 | Multiplayer deck minimum | – | open |
| P-CRD-05 | Multiplayer deck maximum | – | open |
| P-CRD-06 | Forced march distance | 3 hexes | decided |
| P-CRD-07 | Rousing Speech morale bonus | +20 percentage points (DEC-140, DEC-149) | placeholder |
| P-CRD-09 | Sections in the random small Brigade (BRG-008); 3 = the minimum in P-BRG-01 | 3 | placeholder |
| P-CRD-10 | Dig in CP cost (CRD-028) | 1 | placeholder |
| P-CRD-08 | CP cost and copies per Card. Note (DEC-126): Alex aims for about 30 Cards in a final deck, duplicates included. This is an aim, not a decided value. | Placeholders (DEC-149): Rousing Speech 2 copies at 1 CP; Dig in 2 copies at 1 CP (P-CRD-10); (DEC-150) random small Brigade 1 copy at 1 CP. Other Cards not set | open |

## Edge cases
- With three or more Factions, only the second Faction gets the extra starting Card (TRN-033). Revisit this when games with 3 or more Factions are designed (DEC-121). This is a note, not a rule.

## Open questions
- Q-CRD-14 (answered → CRD-028, DEC-138): Dig in: an own Brigade must stand on the target hex; trenches last for good; enemy Brigades defending on the hex get the bonus too (DEC-142); the bonus equals the base defender bonus; cost 1 CP for now; trenches stay when the hex changes owner. The bonus size is the P-MAP-08 placeholder (DEC-139, DEC-140).
- Q-CRD-13: What data shape do the faction-only Card pools (CRD-011) take? To be decided when the first Faction Card is built (DEC-121).
- Q-CRD-15 (answered → CRD-028, DEC-143): Seen trenches are remembered like a location and the owner always sees them; no stacking covers every ST; reinforcements get no bonus.
- Q-CRD-16 (answered → CRD-031, DEC-144): Until the end of the player's turn; the further order may end in an attack.
- Q-CRD-17 (answered → CRD-028, DEC-144): Trenches have no owner; a Faction sees them only when the hex is in its territory or sight range.
- Q-CRD-18 (answered → CRD-028, DEC-146): Seen trenches are remembered like a location, out of territory and sight.
- Q-CRD-19 (answered → BRG-043, DEC-146): The Card stays in the hand and counts toward the hand limit; it can be discarded, which drops the draw. If the location is lost, the same draw can be placed at another own HQ or FOB without paying CP again. (The location part is superseded by DEC-147.)
- Q-CRD-01 (answered → CRD-003 to CRD-006): Deck and hand.
- Q-CRD-02 (answered → CRD-009): No limits or cooldowns; rarity comes from copies and CP.
- Q-CRD-03 (answered → CRD-011): Shared core plus faction Cards.
- Q-CRD-04 (answered → Card list): Heal Brigade works anywhere, for 50%.
- Q-CRD-05 (answered → CRD-008): Campaign map only.
- Q-CRD-06 (answered → Card list): 50% of maximum health.
- Q-CRD-07 (answered → CRD-014): Draw, then discard.
- Q-CRD-08 (answered → CRD-016): Every unlocked Card (may change).
- Q-CRD-09 (answered → CRD-015): Shuffle the discards back in.
- Q-CRD-10 (answered → CRD-017): Yes.
- Q-CRD-11 (answered → Card list): 3 hexes.
- Q-CRD-12 (answered → Card list): Free, on top of normal movement, ignores Slow; it may end in an attack (CRD-022, DEC-141).
