---
id: BRG
title: Brigades
status: decided
phase: unassigned
tags: [forces, campaign]
related: ["[[hierarchy]]", "[[unit-tags]]", "[[officers]]", "[[cards]]", "[[map-and-locations]]"]
updated: 2026-12-03
---

# Brigades

## Summary
A Brigade is the army piece on the campaign map. You start with a random Brigade, form more at FOBs by buying Sections with SP, and are rewarded for building Brigades of similar Sections.

## Rules
### Starting Brigade
- **BRG-001** (`decided`): Each Faction MUST start with one Brigade of **3 random Sections from the standard roster** (P-BRG-05), led by a Generic Officer or an unlocked officer of the player's choice. The officer is picked and the Brigade rolled through the setup commands (BRG-038).
- **BRG-002** (`decided`, revised by DEC-124): The player MAY re-roll individual Sections in the starting Brigade. These re-rolls MUST be free: the CP cost of BRG-003 applies only when forming a Brigade during play. They are setup commands, with holds (BRG-038, BRG-037).
- **BRG-003** (`decided`, revised by DEC-119, DEC-124 and DEC-128): When forming a Brigade during play, re-rolls MUST be paid in CP. The cost MUST be a base plus a fixed step for each re-roll already made while forming this Brigade, like the FOB upgrade cost (P-BRG-03). There is no hard limit. (DEC-128) The `step` of P-BRG-03 MUST be at least 1, so the cost always rises.
- **BRG-024** (`decided`, revised by DEC-144 and DEC-146): A Card MUST give a number of free re-rolls when forming a Brigade (P-BRG-08). (DEC-139) Free re-rolls from the Card MUST be kept until the next confirm. Playing the Card twice MUST add the counts. Setup re-rolls MUST NOT be affected. (DEC-144) They MUST NOT apply to the random small Brigade Card (BRG-008). (DEC-146) Confirming a random small Brigade MUST NOT use up unused free re-rolls.
- **BRG-038** (`decided`, DEC-125, revised by DEC-127 and DEC-128): Choices made before the game starts MUST be commands too (DLV-013). A **setup phase** MUST run through these commands: **pick officer** (the starting Brigade's officer, BRG-001, OFF-022), **roll** the starting Brigade, **re-roll** it (free, with holds, BRG-002, BRG-037) and **confirm**. Every setup command MUST go in the command log, so a save or a network join needs only the seed and the log, plus the game definition (DEC-127, CMP-014). The game definition is the map, the parameters and the list of officers the player has unlocked. It MUST NOT be stored in the command log. During setup the roll MUST be made at the Faction's HQ, re-rolls MUST be free and nothing MUST be charged (BRG-040). Setup uses the same roll, re-roll and confirm commands as forming a Brigade during play (BRG-037). A confirm with no officer picked MUST use a Generic Officer (OFF-022). (DEC-128) The pick is optional: a confirm that names an officer is accepted even when there was no pick. A confirm that names a different officer than the pick MUST be rejected. An explicit `generic` at confirm means the Generic Officer; if the Faction already picked a named officer, a confirm that says `generic` MUST be rejected as a conflict. (DEC-152) A scenario may instead define the starting Brigades (DEM-007).
- **BRG-004** (`decided`): Cards MAY improve the quality of the starting Brigade.
- **BRG-036** (`decided`, DEC-104): The starting Brigade MUST start with P-BRG-09 SP. This is separate from the small supply of a newly formed Brigade (BRG-025, P-BRG-07).
- **BRG-040** (`decided`, DEC-127): The starting Brigade's Sections MUST cost no SP, because the Brigade is given, not bought. This applies to the setup confirm only; confirming a Brigade formed during play still pays the Sections' SP (BRG-037, BRG-034).

### Forming new Brigades
- **BRG-005** (`decided`): A new Brigade MAY be formed at an FOB or the HQ by spending SP.
- ~~BRG-006~~ (revised by DEC-077): Forming a Brigade is **not** shopping.
- **BRG-031** (`decided`): A Brigade formed normally (at the HQ or an FOB, BRG-005) MUST get a **random** selection of Sections (re-rolls apply, BRG-003). For now the draw MUST be even over all Section types (DEC-125). Weighted draws may come with Faction rosters.
- **BRG-034** (`decided`, revised by DEC-119): Each Section MUST have a fixed SP cost (`spCost`), so a re-roll never changes the price (P-BRG-02). A Section's `spCost` MUST be at least 1.
- **BRG-035** (`decided`, DEC-119): The player MUST choose how many Sections (3 to 5, P-BRG-01) the random Brigade has, and MUST pay for that many.
- **BRG-037** (`decided`, DEC-119, revised by DEC-124, DEC-127 and DEC-128): Forming a Brigade MUST take three commands: **roll**, which stores the rolled Sections in the state; **re-roll**, which MAY be repeated, where the player MAY **hold** any rolled Sections and a re-roll replaces only the Sections that are not held; and **confirm**. The Sections' SP MUST be paid at confirm, not at roll. Rolling and re-rolling MUST cost no SP, only the CP for re-rolls (BRG-003). (DEC-124) The same commands are used at setup (BRG-038), where the roll is at the HQ, re-rolls are free and nothing is charged (DEC-127, BRG-040). (DEC-128) A re-roll that holds every rolled Section MUST be rejected.
- **BRG-039** (`decided`, DEC-125, revised by DEC-146 and DEC-147): A Faction MUST hold at most one pending roll at a time. If the player no longer owns the location (HQ or FOB) where a pending roll was made, the roll MUST be dropped automatically. There MUST be no cancel command. (DEC-146, DEC-147) The draw of the random small Brigade Card is the exception: it has no location (BRG-008), so losing an HQ or FOB MUST NOT drop it. It still counts as the one pending roll (DEC-144).
- **BRG-032** (`decided`, revised by DEC-139): The **Call In The Big Guns** Card (working title) MUST let the player form a Brigade by choosing its Sections. (DEC-139) The Sections MUST be chosen from the standard roster, which for this Card means the standard selection of Sections from the core set plus the player's Faction set. The Sections' SP (BRG-034) MUST be paid from the reserve. The player MUST be able to choose the Brigade's officer, unless choosing a special Brigade that has a named officer in it. (DEC-152) Until Q-BRG-18 is answered, the Card offers every Section type, including the field gun (ROS-008).
- **BRG-033** (`decided`): **Named Brigade** Cards MUST "call in" a special pre-built Brigade with its own identity and bonuses. Working titles: Barnum's Brigade, Haig's Heroes, Australian Light Brigade, Helsing's Hunters, 5th Kaiservolk, Grand Duke's Guard, The Red Baron, Billy's Crack Shots, Angels of Mannequin Hill.
- **BRG-007** (`decided`): Each new Brigade MUST be assigned an Officer from the player's available officers (see [[officers]]).
- **BRG-008** (`decided`, revised by DEC-137, DEC-142, DEC-143, DEC-144 and DEC-147): A Card MAY create a random small Brigade (see [[cards]]). (DEC-137) "Small" MUST be a fixed number of Sections from a parameter (P-CRD-09). The player MUST NOT choose the size (unlike BRG-035). The Brigade MUST be placed at an own HQ or FOB as in forming (BRG-026). (DEC-147) The draw MUST NOT be tied to a location: playing and re-rolling choose none, and the player MUST choose any own HQ or FOB at confirm. (DEC-143) Playing the Card MUST show a draw, which the player either confirms or re-rolls for CP at the same cost as a normal Brigade re-roll (BRG-003). The Sections' SP (BRG-034) MUST be paid from the reserve at confirm, and the confirm MUST be rejected if the reserve cannot pay. (DEC-143 replaces "no re-rolls" and payment when the Card is played.) (DEC-144) The player MAY hold Sections on a re-roll (BRG-037). Free re-rolls (BRG-024) MUST NOT apply: the CP cost applies as normal. The draw MUST count as the Faction's one pending roll (BRG-039). The Card MUST be used up when the Brigade is confirmed, not when it is played (an exception to CRD-025).
- **BRG-042** (`decided`, DEC-142, revised by DEC-143, DEC-144, DEC-146 and DEC-147): For the random small Brigade Card (BRG-008), the player MUST choose the officer. (DEC-147) The HQ or FOB MUST be chosen at confirm, not before (BRG-008). The drawn Sections MUST stay the same until the Brigade is confirmed, unless the player pays to re-roll (BRG-008). (DEC-144) The Sections are decided when the Card is played, and MUST stay with the Card until the Brigade is confirmed or they are re-rolled, or the Card is discarded (BRG-043).
- **BRG-043** (`decided`, DEC-146, revised by DEC-147): While the draw of the random small Brigade Card (BRG-008) is unconfirmed, the Card MUST stay in the player's hand and count toward the hand limit (CRD-006). It MUST NOT be played again for a new draw. (DEC-147) Losing an HQ or FOB MUST NOT affect the draw, which has no location until confirm (BRG-008); it stays the one pending roll (BRG-039). This replaces placing the same draw at another HQ or FOB after a location is lost. The Card MAY be discarded (CRD-020). Discarding it MUST drop the draw. If the Card is later drawn from the deck again, it MUST behave as if played for the first time, with new Sections.
- **BRG-025** (`decided`): A new Brigade MUST start with a small amount of supply (P-BRG-07). This SP MUST be free: it is not taken from the reserve. Only the Sections' SP cost (BRG-034) is paid from the reserve (DEC-125). Topping it up is a normal resupply.
- **BRG-026** (`decided`): A new Brigade MUST appear on the FOB/HQ hex, or on a free adjacent hex if that hex is occupied. If there is no free hex, the Brigade cannot be formed there.
- **BRG-027** (`decided`): All standard-roster Sections MUST be available from the start. Faction-specific Sections MUST be unlocked through the campaign (which ones and when: to be set during unit and campaign design).
- **BRG-028** (`decided`, revised by DEC-119): There MUST be no hard cap on the number of Brigades per Faction (SP cost limits it; Generic Officers are unlimited, OFF-022; may be revisited).
- **BRG-029** (`decided`): There MUST be no limits on which Sections can go together in a Brigade.
- **BRG-009** (`decided`): Sections from any nation within the same Faction MAY be mixed in one Brigade.

- **BRG-016** (`decided`): Sections MAY be moved between Brigades. Officers stay with their Brigade (OFF-015).
- **BRG-017** (`decided`, revised by DEC-122): Sections MUST only move between Brigades on adjacent hexes, and moving MUST NOT cost SP.
- **BRG-019** (`decided`): If a Brigade's maximum capacity drops, it MUST keep any SP above the new maximum (**overflow**). Once its SP falls below the new maximum, it MUST NOT be resupplied above it again.
- **BRG-020** (`decided`): The 3-Section minimum MUST apply only when forming a new Brigade. An existing Brigade MAY drop below 3 Sections (through losses or transfers).
- **BRG-021** (`decided`): 5 Sections MUST be the hard maximum per Brigade, including through transfers (P-BRG-01).
- **BRG-022** (`decided`, revised by DEC-121): A Card and/or an officer bonus MAY raise a Brigade's maximum by 1 (P-BRG-06). The maximum MUST be raised by +1 at most in total, even with both a Card and an officer bonus. The bonus MUST be permanent: it stays when Sections leave the Brigade and ends only when the Brigade disbands.
- **BRG-023** (`decided`, revised by DEC-125): A Brigade left with 0 Sections MUST be disbanded. When the player chooses the disband, such as transferring every Section away, the officer MUST return to the roster straight away. Desertion that takes a Brigade to 0 Sections is not a chosen disband: it counts as the Brigade being wiped out (UPK-004, OFF-014, OFF-017).
- **BRG-018** (`decided`): Sections MUST NOT hold SP. They draw on the SP of the Brigade they belong to, which is owned by that Brigade's officer. A moving Section takes no SP with it.

### Brigade type bonuses
- **BRG-010** (`decided`, revised by DEC-124): The game MUST encourage Brigades of similar Sections (e.g. Artillery Brigade, Infantry Brigade, Heavy Brigade; titles: BRG-030, which supersedes any other name).
- **BRG-011** (`decided`): A Brigade with several Sections of the same class MUST get a class bonus. Example: several Artillery Sections → accuracy bonus.
- **BRG-012** (`decided`, revised by DEC-078): Brigade **titles replace bonus tiers**. A Brigade gets its title's bonus (BRG-030). The **major** bonus MUST only apply with 4 or more Sections of the same type (P-BRG-04). Majors are reachable with one Section of something else, e.g. an Artillery Brigade with a Heavy infantry, cavalry or Sapper Section for protection or repairs.
- ~~BRG-013~~ (withdrawn by DEC-078): Support Sections take up slots and count like any other Section. A Brigade that is mostly Support Sections is a **Support Brigade**.
- **BRG-014** (`decided`, examples; full list later): Example bonuses:

| Class | Minor | Major |
|---|---|---|
| Artillery | Accuracy (decided example) | + Range |
| Infantry | Cheaper upkeep / faster on map | + Morale holding |
| Heavy | Damage resistance | + Counts as heavy weaponry vs HQ |

- **BRG-015** (`decided`): Brigade type MUST affect campaign-map traits (e.g. Artillery Brigades slower and hungrier; Infantry Brigades cheap and flexible). This comes from Section supply profiles (SUP-021).

### Brigade titles
- **BRG-030** (`decided`, revised by DEC-119): Brigades MUST get a title from their composition. "Type" means the class (Infantry, Heavy, Artillery, Support, TAG-001). When several titles fit, the most specific MUST win: Strange first, then Combined, then the majority-class title.
  - **[Type] Brigade** (e.g. Artillery Brigade) when **more than half** its Sections are that class.
  - **Combined Brigade** when it has 3 or more different types of Section, or an equal split of 2 types.
  - **Support Brigade** when more than half its Sections are Support.
  - **Strange Brigade** only with **4 or more Strange Sections** (deliberately special; not the more-than-half rule, TAG-004).
  - Support Sections MUST count the same as any other Section when working out titles.
  - Each title MUST have its own bonuses (to be finalised later). A full list of titles is to come later.

### Spreading health
- **BRG-041** (`decided`, DEC-133): When a Brigade's health is gained or lost as a whole, the amount MUST be spread evenly across the Brigade's Sections as whole numbers, as desertion does (UPK-005). This covers Brigade healing on a friendly HQ or FOB (MAP-039), the Heal Brigade Card, bombardment damage (BOM-015, BOM-017) and an HQ's or FOB's attack on a Brigade (MAP-036). When the amount does not divide evenly, the leftover points MUST be handed out one point each: for healing, to the most damaged Sections first; for damage, to the least damaged Sections first. Ties MUST be broken by Section order. There MUST be no random draw. (DEC-134) When healing, points that a nearly full Section cannot use MUST pass to the next most damaged Section, so no healing is wasted. (DEC-137) When damage is larger than a Section's health, the leftover points MUST pass to the next least damaged Section, mirroring healing, so a Brigade MAY be wiped out.

Note (DEC-130, not a rule): for now a Brigade's name is its title. Real naming is to be designed later: a name chosen by the player, or drawn from a list.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-BRG-01 | Sections per Brigade. Keys (TEC-017), in this order: `min` (Sections when formed), `max` (maximum Sections) | min=3 max=5 | decided |
| P-BRG-02 | SP cost per Section type | – | open |
| P-BRG-03 | Re-roll cost in CP (BRG-003). Keys (TEC-017), in this order: `base` (cost of the first re-roll), `step` (CP added for each re-roll already made while forming this Brigade) | base=1 step=1 | placeholder |
| P-BRG-04 | Major bonus threshold | 4 Sections of the same type | decided |
| P-BRG-05 | Starting Brigade size | 3 Sections | decided |
| P-BRG-07 | Starting supply of a new Brigade | small | decided (principle), open (value) |
| P-BRG-09 | Starting SP of each Faction's starting Brigade | 90 | decided |
| P-BRG-08 | Free re-rolls from the Card | – | open |
| P-BRG-06 | Bonus Section cap (Card or officer bonus) | +1 | decided |

## Interactions
- [[unit-tags]]: class and origin tags drive type bonuses.
- [[supply]]: capacity may scale with Brigade size.

## Open questions
- Q-BRG-17 (answered → BRG-041): Leftover points go one each, to the most damaged Sections first when healing and the least damaged first when damaging; ties by Section order; no random draw.
- Q-BRG-18: Call In The Big Guns (BRG-032, DEC-139): which Sections make up the core set and each Faction set; are Faction-specific Sections offered before they are unlocked (BRG-027); does this meaning of "standard roster" also apply elsewhere (BRG-001, ROS-001); and which special Brigades have a named officer, and how are they chosen (Q-BRG-16, BRG-033)? (DEC-140: to be decided when Faction Sections are designed.)
- Q-BRG-19 (answered → BRG-008, BRG-042, DEC-143): The draw is confirmed or re-rolled for CP at the normal cost; SP is paid at confirm and the confirm is rejected if the reserve cannot pay.
- Q-BRG-20 (answered → BRG-008, BRG-024, DEC-144): Holds are allowed; free re-rolls do not apply; the draw counts as the one pending roll.
- Q-BRG-21 (answered → BRG-024, DEC-146): No. Confirming a random small Brigade does not use up unused free re-rolls.
- Q-BRG-22 (answered → BRG-008, BRG-039, BRG-043, DEC-147): The draw has no location; any own HQ or FOB is chosen at confirm. It still counts as the one pending roll (DEC-144).
- Q-BRG-16: Alex wants to return to Brigade creation to add features, such as pre-made special Brigades that cost more than a standard Brigade.
- Q-BRG-01 (answered → BRG-025 to BRG-029): Forming rules.
- Q-BRG-02 (answered → BRG-016): Sections can move between Brigades.
- Q-BRG-06 (answered → BRG-017, BRG-018): Adjacent, free; Sections hold no SP.
- Q-BRG-07 (answered → BRG-019, BRG-020): Overflow is kept until spent; the minimum of 3 applies only at formation.
- Q-BRG-08 (answered → BRG-021, BRG-022): 5 is the maximum; a Card or officer bonus can add 1.
- Q-BRG-09 (answered → BRG-023): Disbanded; the officer returns to the roster.
- Q-BRG-03 (answered → BRG-028): No hard cap.
- Q-BRG-04 (answered → BRG-029): None.
- Q-BRG-05 (answered → BRG-003): Rising cost, no hard limit.
- Q-BRG-10 (answered → BRG-031 to BRG-033): Normal forming is random; Call In The Big Guns lets you choose; named Brigade Cards exist.
- Q-BRG-12 (answered → BRG-005): HQs and FOBs only.
- Q-BRG-13 (answered → BRG-034): Fixed cost per Section. (Choosing the number of Sections is proposed in BRG-035.)
- Q-BRG-11 (answered → BRG-030): Titles from majority or mix, each with its own bonuses.
- Q-BRG-14 (answered → BRG-012): Titles replace tiers; major bonus only at 4 of the same type.
- Q-BRG-15 (answered → BRG-030): Strange needs 4+; Support counts normally; Support Brigade exists.
