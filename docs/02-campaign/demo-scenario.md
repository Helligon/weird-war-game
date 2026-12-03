---
id: DEM
title: Demo scenario
status: decided
phase: unassigned
tags: [campaign, content]
related: ["[[campaign-screen]]", "[[bombardment]]", "[[map-and-locations]]"]
updated: 2026-12-03
---

# Demo scenario

## Summary
A ready-made campaign for Alex to show people how far the project has got, and to test the campaign himself.

## Rules
- **DEM-001** (`decided`, DEC-151): The demo MUST use a new hand-made map of at least P-DEM-02 hexes, with a river and bridge, mountains and Strategic Territories.
- **DEM-002** (`decided`, DEC-151): It MUST have two Factions, each with an HQ and several Brigades of different titles, close enough to meet within a few turns. The HQs MUST be far apart.
- **DEM-003** (`decided`, DEC-151): Each side MUST start with a Brigade that has a field gun Section (ROS-008), so a game can be won by marching guns into range and shelling the enemy HQ.
- **DEM-004** (`decided`, DEC-151): The demo MUST have its own parameter values and leave the game's own untouched. HQ health (P-MAP-09) is P-DEM-01: three shots from one gun Section, or two from two. HQ bombardment range (P-BOM-06) stays 4. The target must still be in view (BOM-007), so another Brigade usually has to spot.
- **DEM-005** (`decided`, DEC-151): The demo MUST start already set up and be the same every time (fixed seed). The starting position MUST be built in a supported way, not with the tests' internal shortcut.
- **DEM-006** (`decided`, DEC-152): HQs and FOBs MUST NOT recover health in the demo, an exception to MAP-038. Brigade healing on a base (MAP-039) is unchanged.
- **DEM-007** (`decided`, DEC-152): A scenario's data MAY define each side's starting Brigades and where they are, an exception to MAP-021 and BRG-038. They MUST be applied as logged setup commands (DLV-013). The demo uses this (DEM-005).

## Parameters
| ID | Name | Value | Status |
|---|---|---|---|
| P-DEM-01 | HQ and FOB health in the demo | 12 | placeholder |
| P-DEM-02 | Minimum demo map size, in hexes (width by height) | 20x12 | decided |

## Interactions
- [[campaign-screen]]: runs this scenario.

## Edge cases
None.

## Open questions
None.

## Out of scope
- Setup screens.
