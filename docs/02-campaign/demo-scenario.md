---
id: DEM
title: Demo scenario
status: decided
phase: unassigned
tags: [campaign, content]
related: ["[[campaign-screen]]", "[[bombardment]]", "[[map-and-locations]]"]
updated: 2026-12-04
---

# Demo scenario

## Summary
A ready-made campaign for Alex to show people how far the project has got, and to test the campaign himself.

## Rules
- **DEM-001** (`decided`, DEC-151): The demo MUST use a new hand-made map of at least P-DEM-02 hexes, with a river and bridge, mountains and Strategic Territories.
- **DEM-002** (`decided`, DEC-151): It MUST have two Factions, each with an HQ and several Brigades of different titles, close enough to meet within a few turns. The HQs MUST be far apart.
- **DEM-003** (`decided`, DEC-151): Each side MUST start with a Brigade that has a field gun Section (ROS-008), so a game can be won by marching guns into range and shelling the enemy HQ. (DEC-157) That Brigade has exactly one field gun Section, so a win takes three shots.
- **DEM-004** (`decided`, DEC-151): The demo MUST have its own parameter values and leave the game's own untouched. HQ health (P-MAP-09) is P-DEM-01: three shots from one gun Section, or two from two. HQ bombardment range (P-BOM-06) stays 4. The target must still be in view (BOM-007), so another Brigade usually has to spot. (DEC-156) FOB health in the demo is P-DEM-03.
- **DEM-005** (`decided`, DEC-151): The demo MUST start already set up and be the same every time (fixed seed). The starting position MUST be built in a supported way, not with the tests' internal shortcut.
- **DEM-006** (`decided`, DEC-152): HQs and FOBs MUST NOT recover health in the demo, an exception to MAP-038. Brigade healing on a base (MAP-039) is unchanged.
- **DEM-007** (`decided`, DEC-152): A scenario's data MAY define each side's starting Brigades and where they are, an exception to MAP-021 and BRG-038. They MUST be applied as logged setup commands (DLV-013). The demo uses this (DEM-005). (DEC-156) Scenario Brigades start at full health with P-BRG-09 SP and are led by Generic Officers. Only a scenario may place Brigades. A scenario Brigade MAY have 1 to 5 Sections: the forming minimum (HIE-005) does not apply.
- **DEM-008** (`decided`, DEC-158): In the demo only, a Brigade MUST move at most P-DEM-04 hexes in a turn, an exception to SUP-024, counted as the Slow cap is (SUP-025): in total across split moves, with a Forced March on top. SP is unchanged (P-BRG-09). The game's own parameters have no such limit.
- **DEM-009** (`decided`, DEC-159): In the demo only, each side MUST have P-DEM-05 SP in its reserve on its first turn, so a small Brigade can be formed at once.

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-DEM-01 | HQ health in the demo | 12 | placeholder |
| P-DEM-02 | Minimum demo map size, in hexes (width by height) | 20x12 | decided |
| P-DEM-03 | FOB health in the demo | 8 | placeholder |
| P-DEM-04 | Most hexes a Brigade moves in a turn in the demo | 6 | placeholder |
| P-DEM-05 | Reserve SP on each side's first turn in the demo | 30 | placeholder |

## Interactions
- [[campaign-screen]]: runs this scenario.

## Edge cases
None.

## Open questions
None.

## Out of scope
- Setup screens.
