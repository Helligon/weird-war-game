---
id: SCR
title: Campaign screen
status: decided
phase: unassigned
tags: [campaign, ui]
related: ["[[demo-scenario]]", "[[fog-of-war]]", "[[bombardment]]", "[[platform-and-tech]]"]
updated: 2026-12-11
---

# Campaign screen

## Summary
The first playable campaign screen in Unity. One person plays whichever side's turn it is. It must not look like a developer debug tool, and a guest must always have a way forward.

![The approved mockup](campaign-screen-mockup.png)

## Rules
### General
- **SCR-001** (`decided`, DEC-151): The screen MUST read the game from the core and send commands. It MUST NOT hold any rules (DLV-012, DLV-013). It MUST be a new Unity project under `src/`, using UI Toolkit for panels, with the map drawn from code, and nothing from `prototypes/` (TEC-013, TEC-015, TEC-020).
- **SCR-002** (`decided`, DEC-151): It MUST run as a standalone Mac app, full screen.

### What the player can do
- **SCR-003** (`decided`, DEC-151): The player MUST be able to select an own Brigade and see its Sections, health, SP and supply state.
- **SCR-004** (`decided`, DEC-151): An own HQ or FOB MUST be selectable, with its own panel, including its attack on an adjacent Brigade (MAP-043). (DEC-154) The panel MUST show the base's health. A seen enemy base's health MUST be shown too.
- **SCR-005** (`decided`, DEC-151): The Bombard button MUST show only for an HQ (BOM-003) or a Brigade with an Artillery Section (BOM-008).
- **SCR-006** (`decided`, DEC-151): The player MUST be able to move, form a Brigade (roll, re-roll with holds, confirm), reinforce, resupply, play and discard Cards, and end the turn. Cards include any Card that can be dealt, with its targets and any follow-up (CRD-031).
- **SCR-007** (`decided`, DEC-151): In a battle, each side's choices MUST be asked on screen and the result typed into a form. (DEC-166) Once auto-resolve is built, the offer MUST be shown (BIN-005), the typed result form MUST remain for a fought battle until real battles exist, and the result and a short summary MUST be shown after an auto-resolve (BIN-023). Until then the offer is not shown. (DEC-159) The result form MUST be a neutral screen that both players look at together, listing every Section of every Brigade in the battle, both sides. This is an exception to FOW-016 and SCR-014. (DEC-177) Real battles now exist, so players no longer see the typed result form; it remains only as a developer launch option.
- **SCR-008** (`decided`, DEC-151): When the other side must choose, the view MUST switch to that side with a clear banner, and switch back afterwards.
- **SCR-009** (`decided`, DEC-151): The screen MUST show the winner when the game ends, and offer a restart. Restart MUST make the game ready for the next person.

- **SCR-023** (`decided`, DEC-159): When a side picks where to retreat, the screen MUST mark every hex that looks possible from what that side can see, so the marks do not give away a hidden enemy. Picking a marked hex that is really blocked MUST be refused with a line (SCR-012).

### Layout and feedback
- **SCR-010** (`decided`, DEC-151): A top bar MUST show whose turn it is, SP, the upkeep projection next to SP with Brigades about to suffer desertion highlighted (UPK-012), CP and End turn.
- **SCR-011** (`decided`, DEC-151): The map MUST be on the left and a side panel on the right with the selection, its action buttons and the hand of Cards.
- **SCR-012** (`decided`, DEC-151): A bottom bar MUST show one plain line saying what to do now, or why a command was refused: the core's reason with rule IDs removed. (DEC-154) A reason MUST name Brigades as the screen does ("1ST INF"), not by internal id. Parameter IDs need not be removed.
- **SCR-013** (`decided`, DEC-151): A short log of recent events MUST show only the current side's own actions and results, so it cannot leak through fog (FOW-001). (DEC-154) It MUST also show what the enemy did to that side, such as shelling, a base attack or sabotage, without revealing anything fog hides.
- **SCR-014** (`decided`, DEC-151): The view MUST be that of the side whose turn it is (FOW-001), except as in SCR-008. A key MUST toggle revealing the whole map. There is no hand-over screen.
- **SCR-015** (`decided`, DEC-151): The selected Brigade MUST have corner brackets. (DEC-161) The area it can reach MUST have a thin, dim gold outline round its outer edge only, and a very faint tint, explained in the bottom bar. (DEC-162) The outline MUST be a little thicker than one pixel block, and each hex the Brigade can move to MUST have a gold dot at its centre. Fog MUST be darkened and dithered.
- **SCR-016** (`decided`, DEC-151): (DEC-161) The map MUST zoom between two or three fixed steps; the control and the steps are the builder's choice. A map bigger than the screen MUST scroll by drag and arrow keys. The view MUST jump to the selected Brigade and to the side whose turn it is. The bars and side panel MUST stay put.

- **SCR-024** (`decided`, DEC-161): The hand heading MUST show how many Cards are held out of the hand limit (P-CRD-03), such as "CARDS 5/8".
- **SCR-025** (`decided`, DEC-161): Hovering on the upkeep figure MUST show the side's SP picture: income by source, then upkeep by Brigade, then the net change. It MUST say that upkeep comes out of each Brigade's own SP, not the reserve (UPK-007).
- **SCR-026** (`decided`, DEC-174): A hex with trenches that the viewing side can see or remembers (CRD-028) MUST show simple trenches drawn on the map.

### Look
- **SCR-017** (`decided`, DEC-151, revised by DEC-164): The screen MUST use the retro pixel style and dark muted palette of the mockup, with hard-edged (unsmoothed) art. The font MUST be Silkscreen (Open Font Licence). (DEC-164) Hexes, lines and figures MUST be scaled by the largest amount at which a 1280x720 layout fits the screen, whole number or not. Text MUST NOT be stretched with them: it MUST be drawn at screen resolution at the largest size the pixel font is sharp at that is no bigger than its layout size times that scale. The picture MUST fill the screen: 1280x720 is the smallest layout, and spare space MUST show more map and a taller side panel, with no letterbox bars.
- **SCR-018** (`decided`, DEC-151): Hexes MUST be flat-topped, drawn in 2-pixel blocks, with blocky mountain and wave symbols and a distinct bridge symbol. HQs, FOBs and Strategic Territories MUST be shown as flags with short names. (DEC-157) A flag MUST be in its owner's Faction colour, and gold when neutral. A Major Strategic Territory's flag is named "MAJOR".
- **SCR-019** (`decided`, DEC-151): Every Brigade MUST be the same meeple-style figure in its Faction's colour. Its type is shown only by the label and side panel.

### Labels
- **SCR-020** (`decided`, DEC-151): An own Brigade's label MUST be an ordinal plus a short title ("1ST INF", "2ND ART", "3RD HVY", "1ST COMB"; "SUP" for Support, "STR" for Strange). The number MUST stay with the Brigade and MUST NOT change when another is lost. (DEC-152) There is one count per side across all titles, and a number is never reused.
- **SCR-021** (`decided`, DEC-151): Enemy labels MUST show only what fog allows: a spotted Brigade its Faction name and number (FOW-012), an identified one its normal name marked as an enemy (FOW-017). The mockup's blue "1ST COMB" does not follow this and is not to be copied. (DEC-154) An identified enemy's name includes its number, like an own Brigade's. (DEC-157) An enemy shown at its last known hex MUST be faded with an eye symbol over it. The mark for an identified enemy is the builder's choice.
- **SCR-022** (`decided`, DEC-151): (DEC-161) A label MUST be the side panel's text size and stay within the hex width. (DEC-162) Hovering over any Brigade MUST show its full name, as far as fog allows (SCR-021). A label too long for a hex MUST be shortened on the map and shown in full in the side panel.

## Parameters
None.

## Interactions
- [[demo-scenario]]: the game the screen first runs.
- [[fog-of-war]]: what the view may show.

## Edge cases
- Exact colours, sprite pixels, the battle and forming form layouts, the reveal key, log wording and the log's place in the side panel are left to the builder.

## Open questions
None.

## Out of scope
- AI opponent, sound, animation, Brigade assault on a base (MAP-035), menus, save and load buttons, Windows or web builds, real-time battles, setup screens, transferring Sections, upgrading FOBs.
