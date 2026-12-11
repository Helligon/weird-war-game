---
id: REG-P
title: Parameters register
status: decided
tags: [register]
updated: 2026-12-11
---

# Parameters register

Every tunable value in one place, generated from the **Parameters** tables in the feature notes (the note is the source of truth). Values marked `open` or `proposed` MUST be implemented as configurable data with placeholders, never hard-coded.

| ID | Name | Value | Status | Note |
|---|---|---|---|---|
| P-DEM-01 | HQ health in the demo | 12 | placeholder | [[demo-scenario]] |
| P-DEM-02 | Minimum demo map size, in hexes (width by height) | 20x12 | decided | [[demo-scenario]] |
| P-DEM-03 | FOB health in the demo | 8 | placeholder | [[demo-scenario]] |
| P-DEM-04 | Most hexes a Brigade moves in a turn in the demo | 6 | placeholder | [[demo-scenario]] |
| P-DEM-05 | Reserve SP on each side's first turn in the demo | 30 | placeholder | [[demo-scenario]] |
| P-FOW-01 | Sight per Section type | 1–3 hexes | decided (range), open (per type) | [[fog-of-war]] |
| P-FOW-02 | Recon reveal duration | Current turn + the enemy's next turn | decided | [[fog-of-war]] |
| P-FOW-03 | Location sight radius (per-type format, TEC-017; keys in the order `hq`, `fob`, `major`, `command`, `supply`) | hq=3 fob=2 major=2 command=1 supply=1 | decided | [[fog-of-war]] |
| P-MAP-01 | FOB-loss bonus | Half of the first FOB upgrade cost (base of P-MAP-03), in SP + CP, rounded up; may need tweaking | decided | [[map-and-locations]] |
| P-MAP-02 | Territory radius: sight minus `minus`, at least `min` (per-type format, TEC-017; keys in the order `minus`, `min`) | minus=1 min=1 | decided | [[map-and-locations]] |
| P-MAP-03 | Supply ST→FOB upgrade cost. Keys (TEC-017), in this order: `sp` (standard SP cost), `cp` (CP cost of the first upgrade), `cpStep` (CP added for each upgrade the Faction has ever made, at least 1). CP cost = `cp` + `cpStep` × upgrades ever made (MAP-012) | standard SP + rising CP | decided (values open) | [[map-and-locations]] |
| P-MAP-04 | Starting map size | ~50×30 hexes (50 wide, 30 tall) | decided | [[map-and-locations]] |
| P-MAP-07 | Major ST bombardment defence | – | open | [[map-and-locations]] |
| P-MAP-08 | Defender morale/defence bonus by ST type, also used for a base and Dig in (CRD-028) (DEC-139) | +10 percentage points morale, +10 percentage points defence; Major ST the same for now (MAP-030, DEC-140). Written `morale=10 defence=10`, keys in that order (TEC-017) | placeholder | [[map-and-locations]] |
| P-MAP-09 | HQ and FOB health | – | open | [[map-and-locations]] |
| P-MAP-10 | Assault damage (normal vs heavy weaponry) | very low / proper | decided (principle), open (values) | [[map-and-locations]] |
| P-MAP-11 | HQ/FOB health recovery per turn: a fraction of maximum health, rounded up, at least 1 (MAP-038) | placeholder in the data | open | [[map-and-locations]] |
| P-MAP-12 | Brigade healing on a friendly HQ/FOB per turn: a fraction of maximum health, rounded up, at least 1 (MAP-039) | placeholder in the data | open | [[map-and-locations]] |
| P-MAP-13 | SP cost of an assault | – | open | [[map-and-locations]] |
| P-MAP-14 | FOB SP income per turn | = Supply ST income | proposed | [[map-and-locations]] |
| P-MAP-15 | Garrison Section SP cost | – | open | [[map-and-locations]] |
| P-RES-01 | Base SP income per turn | – | open | [[resources]] |
| P-RES-02 | Base CP income per turn | – | open | [[resources]] |
| P-RES-03 | CP cap / decay | – | proposed | [[resources]] |
| P-RES-04 | SP / CP bonus per ST: one bonus for all ST types for now; MAY be split per type later using the per-type format (TEC-017) | – | open | [[resources]] |
| P-RES-05 | Starting SP reserve | 5 | decided | [[resources]] |
| P-RES-06 | Starting CP | 0 | decided | [[resources]] |
| P-RES-07 | SP added to the reserve by the Gain SP Card (RES-007) | 10 | placeholder | [[resources]] |
| P-SUP-00 | Supply capacity of a **5-Section** Brigade | Enough for 10 hexes of movement + 1 battle (to be tuned once map scale is known) | decided | [[supply]] |
| P-SUP-09 | Supply profile per Section type (capacity contribution, consumption per hex) | – | open | [[supply]] |
| P-SUP-10 | Slow movement cap (hexes per turn) | 2 (placeholder) | open | [[supply]] |
| P-SUP-11 | Undead rot losses per turn | – | open | [[supply]] |
| P-SUP-12 | Undead grace period (turns without battle before rotting) | 2 | decided | [[supply]] |
| P-SUP-01 | Well Supplied threshold | 75% | decided | [[supply]] |
| P-SUP-02 | Overextended threshold (fraction of capacity) | 25% | decided | [[supply]] |
| P-SUP-03 | Standard march cost | ~30% (re-derive from hex costs) | proposed | [[supply]] |
| P-SUP-04 | Battle SP cost | ~20% | proposed | [[supply]] |
| P-SUP-05 | Well Supplied bonus (morale, reload) | +10 morale points (auto-resolve); reload open | placeholder | [[supply]] |
| P-SUP-07 | Overextended morale penalty | -10 morale points | placeholder | [[supply]] |
| P-SUP-08 | Resupply range around the HQ and owned Supply STs, Major STs and FOBs | Same or adjacent hex | decided | [[supply]] |
| P-SUP-13 | SP saved per hex when moving through your own territory (SUP-029) | – | open | [[supply]] |
| P-TRN-01 | Extra starting Cards for the second player | 1 | decided | [[turn-structure]] |
| P-TRN-02 | SP cost of attacking an adjacent enemy hex (TRN-036); at least 1 | 1 (placeholder) | proposed | [[turn-structure]] |
| P-UPK-01 | Upkeep inside perimeter | 0 | decided | [[upkeep-and-desertion]] |
| P-UPK-02 | Upkeep outside perimeter | whole SP per turn by title (e.g. Infantry 1, Artillery 2) | decided (examples), open (full table) | [[upkeep-and-desertion]] |
| P-UPK-03 | Desertion health loss range, as a share of maximum health (UPK-005). Keys (TEC-017), in this order: `min`, `max`; stored as fractions (TEC-018) | min=0.10 max=0.20 (centred on 15%). Example: with 20 maximum health and 0.10 to 0.20, a loss of 2, 3 or 4 is equally likely | placeholder | [[upkeep-and-desertion]] |
| P-BRG-01 | Sections per Brigade. Keys (TEC-017), in this order: `min` (Sections when formed), `max` (maximum Sections) | min=3 max=5 | decided | [[brigades]] |
| P-BRG-02 | SP cost per Section type | – | open | [[brigades]] |
| P-BRG-03 | Re-roll cost in CP (BRG-003). Keys (TEC-017), in this order: `base` (cost of the first re-roll), `step` (CP added for each re-roll already made while forming this Brigade) | base=1 step=1 | placeholder | [[brigades]] |
| P-BRG-04 | Major bonus threshold | 4 Sections of the same type | decided | [[brigades]] |
| P-BRG-05 | Starting Brigade size | 3 Sections | decided | [[brigades]] |
| P-BRG-07 | Starting supply of a new Brigade | small | decided (principle), open (value) | [[brigades]] |
| P-BRG-09 | Starting SP of each Faction's starting Brigade | 90 | decided | [[brigades]] |
| P-BRG-08 | Free re-rolls from the Card | – | open | [[brigades]] |
| P-BRG-06 | Bonus Section cap (Card or officer bonus) | +1 | decided | [[brigades]] |
| P-HIE-01 | Max Units per Section, by type | `riflemen=5 shotgunners=5 snipers=4 sappers=3 heavy-infantry=3 medic=3 field-gun=3` | placeholder | [[hierarchy]] |
| P-HIE-02 | Health per Unit, by type, and an Officer's health (`officer`) | `riflemen=2 shotgunners=2 snipers=1 sappers=2 heavy-infantry=4 medic=2 field-gun=3 officer=6` | placeholder | [[hierarchy]] |
| P-HIE-03 | Share of damage an ordinary weapon does to an armoured target: 25% (DEC-166) | – | placeholder | [[hierarchy]] |
| P-HIE-04 | Defence value per Section type: the share taken off a hit, as a fraction (HIE-014, TEC-018, DEC-170). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun` | `riflemen=0.10 shotgunners=0.10 snipers=0.05 sappers=0.10 heavy-infantry=0.30 medic=0.05 field-gun=0.00` | placeholder | [[hierarchy]] |
| P-HIE-05 | Defence added by low cover against a shot that crossed it, or on a target inside it (HIE-017), in percentage points | 20 | placeholder | [[hierarchy]] |
| P-ROS-01 | Field gun Section values (TEC-017; keys in the order `cost`, `guns`, `health`, `sight`, `capacity`, `consumption`): SP cost, guns per Section, Section health (3 per gun), sight, supply capacity, supply per hex | cost=20 guns=3 health=9 sight=1 capacity=30 consumption=2 | placeholder | [[standard-roster]] |
| P-ROS-02 | Medic healing rate and reach | Auto-resolve: 1 health per round, own Brigade. Battle: 6 health a minute within 15 m | placeholder | [[standard-roster]] |
| P-TAG-01 | Threshold for "Strange Brigade" | – | 4 Sections (decided) | [[unit-tags]] |
| P-VET-01 | Number of ranks | 3 | proposed | [[veterancy]] |
| P-VET-02 | XP / battles per rank | – | open | [[veterancy]] |
| P-VET-03 | Trait pool and magnitudes | – | open | [[veterancy]] |
| P-VET-04 | Veterancy chance (winners / losers) | – | open | [[veterancy]] |
| P-BIN-01 | Retreat SP cost, voluntary retreat only (DEC-138) | 1 | placeholder | [[battle-initiation]] |
| P-BIN-03 | Attack value per Section type | – | open | [[battle-initiation]] |
| P-BIN-04 | Most that auto-resolve damage varies either way | 20% | placeholder | [[battle-initiation]] |
| P-BIN-05 | Most rounds in an auto-resolve | 6 | placeholder | [[battle-initiation]] |
| P-BIN-06 | Morale lost by each friendly Section when one is destroyed | 10 points | placeholder | [[battle-initiation]] |
| P-BIN-07 | Auto-resolve round in which reinforcements join | 2 | placeholder | [[battle-initiation]] |
| P-BIN-02 | Retreat morale penalty (DEC-138) | Same as a beaten defender's base morale loss (P-MOR-07, a placeholder: 10 percentage points, DEC-140) | placeholder | [[battle-initiation]] |
| P-BMP-01 | Infantry time to cross the map | 60–90 s | decided | [[battle-maps]] |
| P-BOM-01 | Bombardment range by source | Keys, in order: `fieldgun` (TEC-017). field gun 5 (placeholder), mortar 2 (example) | decided (examples), open (full list) | [[bombardment]] |
| P-BOM-02 | Damage and morale effect | Keys, in order: `damage`, `morale`, `fieldgun` (TEC-017, DEC-148). `damage` is the HQ's. `morale` applies to both shooters, in percentage points, placeholder 10. `fieldgun` is damage per surviving field gun Section, placeholder 4 (BOM-008, DEC-151) | open | [[bombardment]] |
| P-BOM-03 | SP cost per bombardment | Keys, in order: `hq`, `fieldgun` (TEC-017). Less than a battle; placeholder 2 SP for a field gun Brigade (DEC-151). A Brigade pays from its own SP, an HQ from the reserve | decided (principle), open (value) | [[bombardment]] |
| P-BOM-04 | HQ bombardment cooldown | 1 turn | decided | [[bombardment]] |
| P-BOM-05 | Damage reduction on ST / Major ST; the ordinary ST share is also used for trenches (BOM-028, MAP-061) | – | open | [[bombardment]] |
| P-BOM-06 | HQ bombardment range | – | open | [[bombardment]] |
| P-CMD-01 | Max queued waypoints per Section | 2 | decided | [[commands]] |
| P-CMD-02 | Max Sections per side in battle | 12 | decided | [[commands]] |
| P-CMD-04 | Next-to-cover distance: a waypoint this close to a cover object's edge counts as next to it (CMD-005, DEC-100) | 3 m (Spike 2 placeholder) | proposed | [[commands]] |
| P-CMD-05 | Weapon range, per weapon, in metres (CMD-021, DEC-116). Keys (TEC-017), by weapon, in this order: `rifle`, `shotgun`, `sniper-rifle`, `machine-gun`, `pistol`, `gun`, `officer-rifle`. Carried by: riflemen and sappers `rifle`, shotgunners `shotgun`, snipers `sniper-rifle`, heavy infantry `machine-gun`, medic `pistol`, field gun `gun`, Officers `officer-rifle` | `rifle=100 shotgun=30 sniper-rifle=200 machine-gun=80 pistol=25 gun=250 officer-rifle=100` | placeholder | [[commands]] |
| P-CMD-06 | Rate of fire, per weapon, in firings a minute for each Unit (CMD-022, DEC-116). Keys as P-CMD-05 | `rifle=15 shotgun=20 sniper-rifle=8 machine-gun=120 pistol=30 gun=6 officer-rifle=15` | placeholder | [[commands]] |
| P-CMD-07 | Spread, per weapon: the furthest a shot strays to either side of its aim, in tenths of a degree (CMD-022, DEC-116). Keys as P-CMD-05 | `rifle=15 shotgun=60 sniper-rifle=3 machine-gun=40 pistol=40 gun=10 officer-rifle=15` | placeholder | [[commands]] |
| P-CMD-08 | Spread added while moving, in tenths of a degree (CMD-023, DEC-116) | `50` | placeholder | [[commands]] |
| P-CMD-09 | Sprint speed, per unit type, in centimetres per second (CMD-024, DEC-116). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun`, `officer` | `riflemen=300 shotgunners=300 snipers=280 sappers=280 heavy-infantry=200 medic=300 field-gun=150 officer=300` | placeholder | [[commands]] |
| P-CMD-10 | Walking speed, per Section type and for Officers, in centimetres per second (DEC-170). Keys (TEC-017), in this order: `riflemen`, `shotgunners`, `snipers`, `sappers`, `heavy-infantry`, `medic`, `field-gun`, `officer` | `riflemen=150 shotgunners=150 snipers=150 sappers=150 heavy-infantry=120 medic=150 field-gun=100 officer=150` | placeholder | [[commands]] |
| P-CMD-11 | Shots per firing, per weapon, e.g. shotgun pellets (HIE-016). Keys as P-CMD-05 | `rifle=1 shotgun=6 sniper-rifle=1 machine-gun=1 pistol=1 gun=1 officer-rifle=1` | placeholder | [[commands]] |
| P-CMD-12 | Radius of a Unit or Officer as something a shot can hit, in centimetres (HIE-012) | `40` | placeholder | [[commands]] |
| P-CMD-13 | Damage per shot, per weapon (HIE-016). Keys as P-CMD-05 | `rifle=2 shotgun=1 sniper-rifle=3 machine-gun=1 pistol=1 gun=6 officer-rifle=2` | placeholder | [[commands]] |
| P-CMD-14 | Gap between neighbouring Units of a Section, which stand in a line across its facing, in centimetres (HIE-001, HIE-012) | `200` | placeholder | [[commands]] |
| P-CMD-15 | Protect distance: how near a protecting Section keeps to the Section it guards, centre to centre, in centimetres (CMD-010, DEC-170) | `500` | placeholder | [[commands]] |
| P-CMD-16 | Radius of a ground area targeted from the tactical view, in metres; weapon range limits it (CMD-009). Data key: `ground-area-radius` | `10` | placeholder | [[commands]] |
| P-DAI-01 | Nearby cover distance (DAI-001) | 25 m (Spike 2 placeholder) | proposed | [[default-ai-behaviour]] |
| P-DAI-02 | Protect distance: how far in front of the protected Section an uncontrolled officer stands (DAI-005, DEC-102) | 6 m (Spike 2 placeholder) | proposed | [[default-ai-behaviour]] |
| P-DAI-03 | Time between an uncontrolled officer's shots (DAI-005, DEC-102) | 2 s (Spike 2 placeholder) | proposed | [[default-ai-behaviour]] |
| P-DAI-05 | Extra spread of an uncontrolled officer's shots, in tenths of a degree (DAI-007) | 30 | placeholder | [[default-ai-behaviour]] |
| P-DAI-06 | An uncontrolled officer's firing interval, as a percentage of its weapon's (DAI-007) | 200 | placeholder | [[default-ai-behaviour]] |
| P-DEP-01 | Terrain → pattern weights: the matching pattern of DEP-003 70%, the other three 10% each | – | placeholder | [[deployment]] |
| P-DEP-02 | Max Brigades per side (= 2) | – | decided | [[deployment]] |
| P-DEP-03 | Overextended reinforcement timer (longer than P-DEP-05; DEC-111 removed the separate Low tier and the longest-timer row; its number, 04, is not reused): 120 s | – | placeholder | [[deployment]] |
| P-DEP-05 | Well Supplied / Supplied reinforcement timer (short): 60 s | – | placeholder | [[deployment]] |
| P-DEP-06 | Deployment-zone depth | – | 15–20% of map depth (decided) | [[deployment]] |
| P-DEP-07 | Overextended pattern: spacing of Sections in Caught on the march, in metres (DEP-002, DEC-177) | `5` | placeholder | [[deployment]] |
| P-DEP-08 | Overextended pattern: smallest gap between Sections in Scattered, in metres | `3` | placeholder | [[deployment]] |
| P-DEP-09 | Overextended pattern: spacing of Sections in Bunched, in metres | `3` | placeholder | [[deployment]] |
| P-DEP-10 | Overextended pattern: gap between the two groups in Split, in metres | `30` | placeholder | [[deployment]] |
| P-MOR-01 | Default Brigade base morale, out of 100 (DEC-142) | 50 | placeholder | [[morale]] |
| P-MOR-02 | Rout threshold | 20% | decided | [[morale]] |
| P-MOR-03 | Rout chance formula | 100 − 5 × morale | decided | [[morale]] |
| P-MOR-04 | When the rout chance is rolled | On each event that lowers morale | decided | [[morale]] |
| P-MOR-05 | Morale change per event (catalogue) | The event table above; "nearby" is 20 m | placeholder | [[morale]] |
| P-MOR-06 | Natural morale recovery rate | 1 percentage point per second | placeholder | [[morale]] |
| P-MOR-07 | Base morale change after a win / loss (DEC-139) | 10 percentage points, up after a win and down after a loss (DEC-140) | placeholder | [[morale]] |
| P-MOR-08 | How near cover must be for a routing Section to detour to it (MOR-012) | 25 m | placeholder | [[morale]] |
| P-MOR-09 | How long after a hit, or a near shot, a Section still counts as taking fire (MOR-014) | 5 s | placeholder | [[morale]] |
| P-MOR-10 | How long a routing Section under fire waits in cover before running on (MOR-012) | 3 s | placeholder | [[morale]] |
| P-PCH-01 | Leaderless morale penalty: 20 percentage points, on top of the loss for the death itself | – | placeholder | [[player-character]] |
| P-VIC-01 | Escaped-rout health (at most 25% of full, rounded up to a whole number, DEC-175) and morale penalty (open) | – | placeholder | [[victory-and-routing]] |
| P-VIC-02 | Rout threshold (see P-MOR-02) | – | decided | [[victory-and-routing]] |
| P-VIC-03 | Brigade base morale lost per escaped routed Section: 2 points | – | placeholder | [[victory-and-routing]] |
| P-ARO-01 | Battles as ARO | 5 | decided | [[aro-progression]] |
| P-ARO-02 | Bonus options per victory | 3–4 | decided | [[aro-progression]] |
| P-ARO-03 | Lesson learned per loss | +1–2% to several stats | decided | [[aro-progression]] |
| P-ARO-04 | Upgraded-bonus chance by difficulty | – | open | [[aro-progression]] |
| P-HER-01 | Max heroes per Brigade | 1 | decided | [[heroes]] |
| P-HER-02 | Max heroes per Faction | 3 | decided | [[heroes]] |
| P-HER-04 | Hero Card cost escalation | – | open | [[heroes]] |
| P-HER-03 | Multiplayer hero roster size | 5 | decided | [[heroes]] |
| P-OVT-01 | Veterancy bonus cap | +20% | decided | [[officer-veterancy]] |
| P-OVT-02 | Officer veterancy ranks and bonus list | – | open | [[officer-veterancy]] |
| P-OFF-01 | Bonus slots | 3 | decided | [[officers]] |
| P-OFF-02 | Wounded duration (turns) | 3 | decided | [[officers]] |
| P-OFF-03 | Multiplayer officer roster size | – | open | [[officers]] |
| P-OFF-04 | Roster cooldown after Brigade wiped out | 3 turns | decided | [[officers]] |
| P-CRD-01 | Starting hand size | 5 | decided | [[cards]] |
| P-CRD-02 | Cards drawn per turn | 1 | decided | [[cards]] |
| P-CRD-03 | Hand limit | 8 | decided | [[cards]] |
| P-CRD-04 | Multiplayer deck minimum | – | open | [[cards]] |
| P-CRD-05 | Multiplayer deck maximum | – | open | [[cards]] |
| P-CRD-06 | Forced march distance | 3 hexes | decided | [[cards]] |
| P-CRD-07 | Rousing Speech morale bonus | +20 percentage points (DEC-140, DEC-149) | placeholder | [[cards]] |
| P-CRD-09 | Sections in the random small Brigade (BRG-008); 3 = the minimum in P-BRG-01 | 3 | placeholder | [[cards]] |
| P-CRD-10 | Dig in CP cost (CRD-028) | 1 | placeholder | [[cards]] |
| P-CRD-08 | CP cost and copies per Card. Note (DEC-126): Alex aims for about 30 Cards in a final deck, duplicates included. This is an aim, not a decided value. | Placeholders (DEC-149): Rousing Speech 2 copies at 1 CP; Dig in 2 copies at 1 CP (P-CRD-10); (DEC-150) random small Brigade 1 copy at 1 CP. Other Cards not set | open | [[cards]] |
| P-MUL-01 | Players (lite) | 2 | decided | [[multiplayer]] |
