---
id: FOW
title: Fog of war
status: decided
phase: unassigned
tags: [campaign, map]
related: ["[[map-and-locations]]", "[[cards]]", "[[standard-roster]]"]
updated: 2026-12-12
---

# Fog of war

## Summary
The campaign map has fog of war. Terrain is always visible; STs and enemy Brigades are hidden unless within sight. Each Section type has a sight range of 1–3 hexes.

## Rules
- **FOW-001** (`decided`): The campaign map MUST have fog of war.
- **FOW-002** (`decided`): Fog of war MUST NOT hide terrain.
- **FOW-003** (`decided`): Fog of war MUST hide STs and enemy Brigades outside the player's sight.
- **FOW-004** (`decided`): Each Section type MUST have a sight value of 1–3 hexes (P-FOW-01).
- **FOW-005** (`decided`, DEC-130, DEC-135): The Recon Card MUST reveal a chosen hex and all its neighbours (see [[cards]]). Whatever Recon shows MUST be remembered after the reveal ends (FOW-008), the same as anything else the viewer has seen. (DEC-135) While a Recon reveal lasts (FOW-008), a hex shown only by it MUST count as a hex the viewer can see when clearing a remembered Brigade position (FOW-020, DEC-132). So a Brigade that leaves a revealed hex while the reveal lasts has its remembered position cleared.
- **FOW-006** (`decided`): A Brigade's sight MUST be the best sight value among its Sections.
- **FOW-007** (`decided`): Owned locations MUST give sight of the hexes around them: HQ 3, FOB 2, Major ST 2, Command ST 1, Supply ST 1 (P-FOW-03).
- **FOW-008** (`decided`): The Recon reveal MUST last for the rest of the current turn and through the enemy's next turn. The reveal then ends, but the sightings MUST be kept (DEC-130): a location Recon showed MUST be remembered as last seen (FOW-009), and an enemy Brigade it showed MUST keep its label number (FOW-018), its Faction and its last known hex as in FOW-020. Recon never identifies a Brigade (DEC-132), so the viewer MUST NOT keep a Section count or any other last-seen values (FOW-019) for it.
- **FOW-009** (`decided`, see FOW-013, FOW-014): Once spotted, an ST, FOB or HQ MUST stay shown on the map with its last-known owner.
- **FOW-010** (`decided`): FOBs and enemy HQs MUST be hidden by fog of war, like STs.
- **FOW-011** (`decided`, DEC-179): Real-time battles MUST NOT have fog of war. Tall cover hiding enemy figures from the player's third-person camera is not fog of war (PCH-015).
- **FOW-012** (`decided`, DEC-120, revised by DEC-127, DEC-129): An enemy Brigade that is **spotted** MUST show its Faction, its hex, its Section count and a label. A Brigade is spotted when it is in view of any of the viewing Faction's own locations (HQ, ST, FOB, depot) or revealed by a Card such as Recon, but is not within the sight range of one of the viewer's Brigades. The label MUST be "<Faction name> <number>", for example "Central Powers 2". The Faction name is the Faction's display name from the map data, or its Faction id if the map gives none (DEC-132). A spotted Brigade MUST NOT show its Sections, SP or title, and the label MUST reveal nothing else. When a spotted Brigade goes out of view, its hex MUST stay shown as its last known hex until FOW-020 clears it (DEC-131, DEC-132). (DEC-129 replaces the 2026-12-01 decision that a seen enemy Brigade never shows its Sections or title: that now holds for the spotted level only.)
- **FOW-017** (`decided`, DEC-129): An enemy Brigade within the sight range of one of the viewer's own Brigades is **identified**. The viewer MUST see its Sections, its title and its normal Brigade name, marked as an enemy. Its SP MUST stay hidden. When it goes out of identifying range, it stays on the map at its last known hex until FOW-020 clears it (DEC-131, DEC-132). The sight range is the same as for spotting a hex: the best sight value among the viewing Brigade's Sections (FOW-006).
- **FOW-018** (`decided`, DEC-129): Labels MUST be numbered per Faction, in the order the viewing Faction first saw each of that Faction's Brigades. The Faction name in a label is the Faction's display name, a property of the map data (FOW-012, DEC-132). A label MUST be fixed for each Brigade for each viewing Faction, and the viewer MUST remember it, even after the Brigade is identified and its normal name is shown. Each Brigade belongs to one Faction.
- **FOW-019** (`decided`, DEC-129): After a Brigade has been identified, the viewer MUST keep the last values it saw (name, Sections, Section count) and its last known hex while FOW-020 keeps one. They MUST be updated only when the Brigade is back within identifying range (FOW-017). Out of that range the Brigade MUST show these last-seen values, even after its position has cleared (FOW-020). A Brigade that was never identified MUST show its label only.
- **FOW-020** (`decided`, DEC-130, widened by DEC-131, revised by DEC-132): An enemy Brigade the viewer has seen MUST stay on the viewer's map at its last known hex until it is spotted somewhere else, or until the position clears. This holds however it was seen: by a Brigade's own sight, by a location's view, or by a Card such as Recon. When the viewer can see a remembered Brigade's last known hex and the Brigade is not there, the remembered position MUST clear: the Brigade is no longer shown at a hex, but the viewer MUST keep its label and its last-seen values (FOW-018, FOW-019). It MUST show at a hex again when it is spotted again. This also applies to a Brigade that was destroyed or disbanded out of sight. DEC-132 replaces DEC-131's rule that the hex stays until the Brigade is spotted elsewhere.
- **FOW-013** (`decided`, DEC-120): A Brigade MUST spot locations in **every hex along its path** while it moves, not only where its move ends.
- **FOW-014** (`decided`, DEC-120): A remembered location (FOW-009) MUST keep its **type** as well as its owner, so an upgrade made out of sight stays hidden.
- **FOW-015** (`decided`, DEC-120): The reserve and CP of other Factions MUST be hidden unless a Card reveals them.
- **FOW-016** (`decided`, DEC-120, revised by DEC-142, DEC-143 and DEC-145): An unsettled battle (BIN-014) MUST be seen by the two Factions in it, and by no one else. Each MUST see the attacker and defender Factions, both hexes and its own Brigade. Supply states and the enemy Brigade's id MUST be hidden from it in this view of the battle. (DEC-143) Of the other side's reinforcing Brigade (BIN-009, BIN-010), each MUST see its hex and that it joined, and nothing more. (DEC-145) Both Factions in the battle MUST also see the defender's choice when it is Fight or Offer auto-resolve (BIN-005), and the attacker's answer to an offer (BIN-004). (DEC-159) The campaign screen's battle result form is an exception (SCR-007).
- **FOW-021** (`decided`, DEC-149): When a command is rejected because the Brigade it names is an enemy's, the reason MUST be the same as for an unknown Brigade, so the rejection reveals nothing unseen. This covers every command, including the Heal Brigade and placement Cards.
- **FOW-022** (`decided`, DEC-154): A Faction MUST always see when its own HQ, FOB or ST is taken from it, even out of sight: its map MUST then show the change.
- **FOW-023** (`decided`, DEC-155): When a command targets a location the player cannot see, the refusal MUST be the same whatever stands there and whoever owns it, so it reveals nothing unseen. This includes the Sabotage Card (CRD-024).

> [!note] Later
> Certain Sections may later raise a Brigade's sight range. This is a note, not a rule.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-FOW-01 | Sight per Section type | 1–3 hexes | decided (range), open (per type) |
| P-FOW-02 | Recon reveal duration | Current turn + the enemy's next turn | decided |
| P-FOW-03 | Location sight radius (per-type format, TEC-017; keys in the order `hq`, `fob`, `major`, `command`, `supply`) | hq=3 fob=2 major=2 command=1 supply=1 | decided |

## Open questions
- Q-FOW-01 (answered → FOW-006): The best of its Sections.
- Q-FOW-02 (answered → FOW-007): HQ 3, FOB 2, ST 2.
- Q-FOW-09 (answered → FOW-007): Sight by location type; Supply and Command STs 1, Major ST 2.
- Q-FOW-10 (answered → FOW-016, DEC-143): Its hex and that it joined, nothing more.
- Q-FOW-07 (answered → FOW-007): 2 hexes.
- Q-FOW-03 (answered → FOW-008): This turn and the enemy's next turn.
- Q-FOW-04 (answered → FOW-009): It stays, with its last-known owner.
- Q-FOW-05 (answered → FOW-011): No.
- Q-FOW-06 (answered → FOW-010): Yes.
- Q-FOW-08 (answered → FOW-009): Yes.
