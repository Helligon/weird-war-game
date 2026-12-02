---
id: FOW
title: Fog of war
status: decided
phase: unassigned
tags: [campaign, map]
related: ["[[map-and-locations]]", "[[cards]]", "[[standard-roster]]"]
updated: 2026-12-03
---

# Fog of war

## Summary
The campaign map has fog of war. Terrain is always visible; STs and enemy Brigades are hidden unless within sight. Each Section type has a sight range of 1–3 hexes.

## Rules
- **FOW-001** (`decided`): The campaign map MUST have fog of war.
- **FOW-002** (`decided`): Fog of war MUST NOT hide terrain.
- **FOW-003** (`decided`): Fog of war MUST hide STs and enemy Brigades outside the player's sight.
- **FOW-004** (`decided`): Each Section type MUST have a sight value of 1–3 hexes (P-FOW-01).
- **FOW-005** (`decided`, DEC-130, DEC-135): The Recon Card MUST reveal a chosen hex and all its neighbours (see [[cards]]). Whatever Recon shows MUST be remembered after the reveal ends (FOW-008), the same as anything else the viewer has seen. (DEC-135) While a Recon reveal lasts (FOW-008), a hex shown only by it MUST count as a hex the viewer can see when clearing a remembered Brigade position (FOW-020). So a Brigade that leaves a revealed hex while the reveal lasts has its remembered position cleared.
- **FOW-006** (`decided`): A Brigade's sight MUST be the best sight value among its Sections.
- **FOW-007** (`decided`): Owned locations MUST give sight of the hexes around them: HQ 3, FOB 2, Major ST 2, Command ST 1, Supply ST 1 (P-FOW-03).
- **FOW-008** (`decided`): The Recon reveal MUST last for the rest of the current turn and through the enemy's next turn. The reveal then ends, but the sightings MUST be kept (DEC-130): a location Recon showed MUST be remembered as last seen (FOW-009), and an enemy Brigade it showed MUST keep its label number (FOW-018) and its last-seen values (FOW-019), and the hex of any enemy Brigade it showed MUST be kept as in FOW-020.
- **FOW-009** (`decided`, see FOW-013, FOW-014): Once spotted, an ST, FOB or HQ MUST stay shown on the map with its last-known owner.
- **FOW-010** (`decided`): FOBs and enemy HQs MUST be hidden by fog of war, like STs.
- **FOW-011** (`decided`): Real-time battles MUST NOT have fog of war.
- **FOW-012** (`decided`, DEC-120, revised by DEC-127, DEC-129): An enemy Brigade that is **spotted** MUST show its Faction, its hex, its Section count and a label. A Brigade is spotted when it is in view of any of the viewing Faction's own locations (HQ, ST, FOB, depot) or revealed by a Card such as Recon, but is not within the sight range of one of the viewer's Brigades. The label MUST be "<Faction name> <number>", for example "Central Powers 2". A spotted Brigade MUST NOT show its Sections, SP or title, and the label MUST reveal nothing else. When a spotted Brigade goes out of view, its hex MUST stay shown as its last known hex (FOW-020, DEC-131). (DEC-129 replaces the 2026-12-01 decision that a seen enemy Brigade never shows its Sections or title: that now holds for the spotted level only.)
- **FOW-017** (`decided`, DEC-129): An enemy Brigade within the sight range of one of the viewer's own Brigades is **identified**. The viewer MUST see its Sections, its title and its normal Brigade name, marked as an enemy. Its SP MUST stay hidden. When it goes out of identifying range, it stays on the map at its last known hex (FOW-020, DEC-131). The sight range is the same as for spotting a hex: the best sight value among the viewing Brigade's Sections (FOW-006).
- **FOW-018** (`decided`, DEC-129): Labels MUST be numbered per Faction, in the order the viewing Faction first saw each of that Faction's Brigades. A label MUST be fixed for each Brigade for each viewing Faction, and the viewer MUST remember it, even after the Brigade is identified and its normal name is shown. Each Brigade belongs to one Faction.
- **FOW-019** (`decided`, DEC-129): After a Brigade has been identified, the viewer MUST keep the last values it saw (name, Sections, Section count) and its last known hex (FOW-020). They MUST be updated only when the Brigade is back within identifying range (FOW-017). Out of that range the Brigade MUST show these last-seen values. A Brigade that was never identified MUST show its label only.
- **FOW-020** (`decided`, DEC-130, widened by DEC-131): An enemy Brigade the viewer has seen MUST stay on the viewer's map at its last known hex until it is spotted somewhere else. This holds however it was seen: by a Brigade's own sight, by a location's view, or by a Card such as Recon. DEC-131 widens this from Recon only, and replaces the interim choice that a Brigade's hex shows only while it is in view.
- **FOW-013** (`decided`, DEC-120): A Brigade MUST spot locations in **every hex along its path** while it moves, not only where its move ends.
- **FOW-014** (`decided`, DEC-120): A remembered location (FOW-009) MUST keep its **type** as well as its owner, so an upgrade made out of sight stays hidden.
- **FOW-015** (`decided`, DEC-120): The reserve and CP of other Factions MUST be hidden unless a Card reveals them.
- **FOW-016** (`decided`, DEC-120): A pending battle MUST be seen by both Factions in it, and by no one else.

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
- Q-FOW-07 (answered → FOW-007): 2 hexes.
- Q-FOW-03 (answered → FOW-008): This turn and the enemy's next turn.
- Q-FOW-04 (answered → FOW-009): It stays, with its last-known owner.
- Q-FOW-05 (answered → FOW-011): No.
- Q-FOW-06 (answered → FOW-010): Yes.
- Q-FOW-08 (answered → FOW-009): Yes.
