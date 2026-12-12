# Campaign screen manual test script

The whole of the campaign screen so far, in order. Looks and feel are signed off by Alex only.

## Build and launch

Needs a logged-in Mac session, the .NET SDK (`src/global.json`), python3 and Unity 6000.3.29f1, with the editor not holding the project open. Run from the repo root.

1. Build (this also runs the .NET tests, the Unity EditMode tests and the screenshot checks, but not `check_docs.py` or the other script tests): `scripts/check_unity.sh`
2. Launch: `open src/WeirdWar.Unity/Builds/WeirdWar.app`, or double-click that app in Finder.
3. Quit with Cmd+Q.

To start in a prepared position, quit first, then run `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -situation <name>`. The names used below are `contact`, `spotted`, `gun-target`, `base-attack`, `enemy-hq`, `few-turns`, `desertion`, `saved`, `resupply`, `march`, `big-guns`, `random-brigade` and `won`.

Keys: R reveals the whole map and back, arrow keys scroll, Esc cancels bombard, attack, march or Card targeting and resupply, and closes the forms.

## 1. First launch and looks
- [x] Run the whole of this script from a fresh build.
- [x] Double-click the app: it opens full screen and shows whose turn it is.
- [x] Cmd+Q closes it.
- [x] Compare with the mockup (`docs/02-campaign/campaign-screen-mockup.png`): top bar, side panel, bottom bar, colours, font.
- [x] On the laptop screen (not 16:9) there are letterbox bars and text edges are hard, not blurred.

## 2. Map
- [x] Hex shape, size and symbols match the mockup; the bridge is clearly a bridge and the two kinds of water read as water.
- [x] Fog is obviously darker and dithered.
- [x] No unseen enemy HQ or territory flag shows.
- [x] Figures match the mockup and the two sides' colours differ clearly.
- [ ] Labels are readable and none spills past its hex.
- [x] The reveal key (R) shows everything and toggles back.
- [x] An identified enemy is clearly an enemy (`-situation contact`).
- [x] An enemy at its last known hex is faded with an eye over it (`-situation contact`).

## 3. Selecting and moving
- [x] Click a Brigade: the one under the pointer is selected, near the top and the bottom of the map, full screen with letterbox bars.
- [x] Corner brackets on the selected Brigade match the mockup.
- [x] Panel matches the mockup (name in gold, `SP 34  SUPPLIED`, Section rows with segmented health bars); a five-Section Brigade is still readable.
- [x] Drag and arrow keys scroll smoothly enough, with no way to lose the map off screen.
- [x] Selecting jumps to the Brigade.
- [x] Select a Brigade: outlines are obvious and the bottom bar explains them.
- [x] Click an outlined hex: it moves there and the fog updates.
- [x] Click somewhere it cannot go: nothing breaks and the next step is clear.

## 4. Turns, Cards and log
- [x] Play 5 turns each: End turn always works, discarding when asked.
- [x] End turn and the Cards respond under the pointer, full screen with letterbox bars.
- [x] The view and jump go to the side whose turn it is.
- [x] The hand reads well with 6 Cards (east at first launch) and with 9 (`-situation few-turns`).
- [x] The log reads plainly and never mentions anything you could not see.
- [x] A Brigade about to desert is obvious next to the upkeep figure (`-situation desertion`). With more than four, only their numbers are listed (no demo position reaches this).

## 5. Bombardment
- [x] Select a gun Brigade, press Bombard: targets are obvious and there is a way to back out (CANCEL or Esc) (`-situation gun-target`).
- [x] Select your HQ: Bombard is offered.
- [x] With nothing to shell, pressing Bombard says so plainly.
- [x] Shell a spotted enemy: the log reports it (`-situation spotted`).

## 6. Bases
- [x] Select your HQ (`-situation base-attack`): its panel shows its health, and ATTACK sits beside BOMBARD without crowding it.
- [x] Press ATTACK: the enemy at the gates is plainly marked, and there is a way to back out (CANCEL or Esc).
- [x] Click the marked enemy: the log reports the attack and ATTACK goes. Ending a turn without pressing it attacks nothing.
- [x] With the HQ still reloading after a bombard, ATTACK is still offered while an enemy is adjacent.
- [x] Select the enemy HQ in sight (`-situation enemy-hq`): its health shows and no button does. Once out of sight it says so.
- [x] A FOB, once you have one, has the same panel (no BOMBARD).

## 7. Forming a Brigade
- [x] Select your HQ and press FORM: the Section counts are clear, and so is how to back out.
- [x] Pick a count and press ROLL: the rolled Sections and their SP costs read well, with five Sections too.
- [x] Click a Section to hold it, then re-roll: the held one stays and the others may change. CP drops and the cost shown goes up.
- [x] After playing a Free re-rolls Card, the re-roll button says free and how many are left.
- [x] Press CLOSE, select something else, then press FORMING: the same roll is back. Esc and a map click also close it.
- [x] With a roll waiting that you cannot pay for, the bottom bar keeps its usual HQ and no-selection hints. In `-situation saved`, roll, close and click empty ground: the bar says a rolled Brigade is waiting.
- [x] Pick the officer (only GENERIC in the demo) and press CONFIRM: the new Brigade is on the map (`-situation saved`, as the demo starts with too little SP).
- [x] With too little SP, or too little CP to re-roll, the bottom bar says why.
- [x] A FOB, once you have one, forms the same way.

## 8. Resupply and Cards
The steps below cover every Card. Where no situation is named and the Card is not in hand, end turns (discarding others) until it is drawn.

- [ ] Select a Brigade by your HQ that is short of SP (`-situation resupply`, the 2ND): RESUPPLY is offered. Pick an amount and confirm: its SP and the reserve in the top bar change, and the log says so.
- [ ] A Brigade that is full, or far from any resupply point, has no RESUPPLY button.
- [ ] Click Draw 2, Free re-rolls or Gain SP: it asks before playing. CANCEL and Esc both back out; PLAY plays it and the log names it.
- [ ] Click Extra Section, Heal Brigade or Rousing Speech: only Brigades it can be used on are marked; click one to play it.
- [ ] Click Resupply (the Card): pick a marked Brigade, then the amount, then PLAY.
- [ ] Click Hasty Repairs, Fortified Position or Sabotage: only valid locations are marked; click one to play it.
- [ ] Click Continuous Shelling after a shot: the HQ or gun Brigade is marked. Where both share a hex, the side panel asks which.
- [ ] A Card with no valid target, or too little CP, is not played and the bottom bar says why.
- [ ] Click Call In The Big Guns (`-situation big-guns`): pick a count, click Section types to add them and picked ones to take them out. PLAY shows only once the count is picked; the new Brigade is on the map by the HQ and the Card is gone.
- [ ] Clicking the count already picked keeps the Sections picked.
- [ ] In that form, Section types that cannot be added are grey and do nothing, and only affordable counts are offered. CANCEL, Esc and a map click back out with the Card kept.
- [ ] With too little SP for even the cheapest Brigade, the Card is not played and the bottom bar says why.
- [ ] Click Random small Brigade (`-situation random-brigade`) and press PLAY: the drawn Sections and their cost show. Hold one and re-roll: the held one stays and CP drops.
- [ ] Press CLOSE: the Card is still in the hand and FORMING shows. FORMING and clicking the Card both reopen the same draw, also after a turn each.
- [ ] Press CONFIRM: the Brigade is by the HQ and the Card is gone. With a FOB as well, the AT button switches between them and the map follows.
- [ ] While the draw waits, FORM is not offered; discarding the Card (hand over the limit) drops the draw.
- [ ] Judge the looks: the Call In The Big Guns form is long; it must stay inside the side panel with five Sections picked.
- [ ] Click Recon, Dig in, Bridgelayer, Field depot or New FOB: only valid hexes are marked; click one to play it (`-situation march` holds Dig in, Bridgelayer and Field depot; Recon is dealt at the start; New FOB is in the west hand at `-situation second-turn`).
- [ ] Click Forced march (`-situation march`): your Brigades are marked. Click the 2ND, then a destination: it marches there in one go. Clicking another Brigade before the destination switches to it.
- [ ] Again from a fresh launch, but send the 2ND to the upper of the two red hexes furthest right, beyond the bridge (an unseen enemy stands there): it stops on the bridge, the Card is gone, and the bottom bar says 1 march hex is left.
- [ ] Press MARCH: destinations are marked; CANCEL and Esc back out. Pick one: it moves with no second Card, and MARCH goes once nothing is left.
- [ ] After a halt, ending the turn removes the further order.
- [ ] With the demo's 6 hexes used up, Forced march still moves the Brigade.
- [ ] Judge the looks: Recon marks the whole map red.
- [ ] With the hand over the limit, clicking a Card discards it.
- [ ] Judge the looks: the red marks on a helpful Card, and the amount buttons.

## 9. Attacking and battle choices
- [x] Select east's 1ST (`-situation contact`): the enemy it can attack is marked red, beside the gold outlines.
- [x] Click the red hex: the banner says the view has switched to West, the top bar says West chooses, and the map, hand and log are West's.
- [ ] West is offered FIGHT, RETREAT, with the retreat's cost, and OFFER AUTO-RESOLVE.
- [x] Press RETREAT: the hexes are marked, and the attacker's red brackets go until you pick or back out; CANCEL and Esc back out. Pick one: the view comes back to East with a banner, and East's log says the enemy retreated. A map click clears the banner.
- [x] Again, press FIGHT: West is asked for a reinforcement or none, then the view comes back and East is asked the same.
- [x] East's panel then says West chose to fight, and the attacker's hex has red brackets. If a West Brigade joined, the panel says so and its hex has red brackets too.
- [x] After both, the result form covers the screen: every Section of every Brigade on both sides, with its health, and a reinforcing Brigade marked JOINED. No hand, SP, map or log shows.
- [x] CONFIRM shows only once EAST WINS, WEST WINS or DRAW is picked; the picked one is framed.
- [x] The + and - buttons set each Section's loss, from 0 to its health.
- [x] Press CONFIRM: the form goes, the view is East's, losses are taken (a Section with a loss equal to its health is gone) and the log says who won.
- [x] Again with EAST WINS: the West Brigade retreats and the East one moves into its hex.
- [x] With four or more reinforcement candidates the buttons sit three to a row, above CARDS (no demo position reaches this).
- [x] During a battle, map and Card clicks change nothing, and END TURN is refused in plain words.
- [x] A Forced march ending on a marked enemy also starts a battle.
- [x] Judge the looks: the banner, the battle panel and the result form.

Auto-resolve (restart, then attack again as above):

- [ ] Press OFFER AUTO-RESOLVE: West's panel says it offered, and West is asked for a reinforcement or none. No odds or likely losses show anywhere before the battle is settled.
- [ ] The view comes back to East with a banner: East is offered ACCEPT AUTO-RESOLVE and INSIST ON FIGHTING.
- [ ] Press ACCEPT AUTO-RESOLVE, then pick a reinforcement or none: no result form shows. The summary covers the screen: who attacked whom, who won or a draw, and for every Brigade on both sides each Section's loss, marked DESTROYED or ROUTED where it applies. The bottom bar says what to do.
- [ ] A Brigade wiped out in the battle is still in the summary.
- [ ] Map clicks, dragging and zoom do nothing under the summary.
- [ ] Press CONTINUE: the summary goes, the view is East's, losses are taken and the log says who won. It does not come back.
- [ ] Again, press INSIST ON FIGHTING: after the reinforcement the typed result form shows, and no summary follows CONFIRM.
- [ ] If an auto-resolved battle wins the game, the summary shows first and the winner screen after CONTINUE (no demo position reaches this).
- [ ] Judge the looks: the summary.

## 10. Winning and restarting
- [ ] Play a whole game to a win by shelling the enemy HQ: march east's gun Brigade, the 2ND SUP, to within five hexes of it, keep it in sight (another Brigade close by helps), then Bombard it each turn.
- [ ] The winner screen says plainly who won, and the next step is obvious (`-situation won` goes straight there).
- [ ] On the winner screen the arrow keys, dragging and R do nothing, and END TURN looks dead.
- [ ] Scroll, select something or press R during a game, win it, then press RESTART: it looks exactly like a first launch.

## 11. Sharp text and pixels (SCR-017, SCR-022)
- [ ] (Replaced by section 16, DEC-164.)
- [ ] Text in the bars, side panel, log and map has even, hard-edged letters, also after dragging the map.
- [ ] Clicking near the edge of a hex, near the top and bottom of the map, selects the hex under the pointer.
- [ ] Map labels are the side panel's text size and readable (`-situation contact`, and `start` with a Brigade selected). Judge wide names such as 4TH COMB, which reach the hex's slanted edges.
- [ ] A Brigade on a Territory: its label and the flag name below do not run together.
- [ ] The log, now larger and showing fewer lines, reads well with 6 and with 9 Cards (`-situation few-turns`).

## 12. Reach highlight (SCR-015)
- [ ] Select a Brigade: the area it can reach has one thin, dim gold line round its outer edge, with no lines between reachable hexes or round the Brigade's own hex.
- [ ] The tint is very faint, but with the outline the reach is still clear on grass, river, mountain and fogged hexes.
- [ ] The bottom bar still explains the outline.
- [ ] With an enemy in reach (`-situation contact`), the red target hexes still stand out beside the gold line.

## 13. Hand limit and SP breakdown (SCR-024, SCR-025)
- [ ] The hand heading reads CARDS n/8; with too many Cards (`-situation few-turns`) it also says DISCARD ONE and fits the panel.
- [ ] Hovering the upkeep figure shows income by source, upkeep by Brigade, the net change and the note about Brigades' own SP.
- [ ] Moving the pointer off the figure removes the panel; it also works after an action redraws the screen.
- [ ] The panel is readable, fits on screen and covers nothing once gone.

## 14. Map zoom (SCR-016, SCR-017, SCR-022)
- [ ] Press Z, or turn the mouse wheel or swipe on the trackpad: the map steps between normal and double size, keeping the same middle. The bars and side panel do not move.
- [ ] At double size the pixels and text are hard-edged; long labels show in full. Judge whether two steps are enough and the control is easy to find.
- [ ] At both sizes a click selects the hex under the pointer, drag and arrow keys scroll and stop at the map edges, and selecting a Brigade centres it.
- [ ] Trackpad zooming does not feel too eager.
- [ ] On the result form and the winner screen, Z and the wheel do nothing.

## 15. Reach dots and name hover (SCR-015, SCR-022, DEC-162)
- [ ] Select a Brigade: the outline is a touch thicker than before and the same shape. Judge the thickness.
- [ ] Every hex it can move to has a gold dot at its centre; no other hex has one. Dots read on grass, river, bridge, mountain, fog and flag hexes.
- [ ] Point at any Brigade, own or enemy (`-situation contact`, `-situation spotted`): its full name shows, and goes when the pointer leaves its hex or the map. The title is spelled out ("3RD SUPPORT" for "3RD SUP").
- [ ] At both zoom steps, and after scrolling or zooming with the pointer still, the name is right and stays inside the map.
- [ ] A spotted or remembered enemy shows no more than its label does.

## 16. Scaled art, sharp text (SCR-017, SCR-022, DEC-164)
This replaces the letterbox step in section 11.
- [ ] Full screen on the laptop: the picture fills the screen with no bars; there is more map above and below than at 16:9 and a taller side panel.
- [ ] Lettering in the bars, side panel, log, map and hover box is even and hard-edged, also after dragging and at both zoom steps. Judge whether the text size is acceptable beside the larger art.
- [ ] Hexes, lines and figures are hard-edged. Judge whether any line looks uneven.
- [ ] On a wider monitor or a resized window the layout follows: more map, nothing overlaps or is cut off.
- [ ] Clicks, hover, drag, arrow keys and the jump to a selected Brigade are right at every size and both zoom steps.
- [ ] The result form and winner screen sit properly (`-situation contact`, `-situation won`).

## 17. Greybox skirmish (FOW-011, CMD-027, VIC-001)
Start with `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -skirmish -overview` (Cmd+Q quits). This is the fixed view of the whole map, with no controls.
- [ ] The two sides (blue yours, red the enemy), low (pale, flat) and tall (dark, high) cover, and both edges can be told apart at a glance.
- [ ] Officers stand out: taller, with a yellow marker.
- [ ] Labels are readable and not badly overlapping, and each moves with its Section.
- [ ] Both sides are shown from the start; a destroyed Section's label goes.
- [ ] `--args -skirmish -situation over` shows the result in the middle and nothing moves.
- [ ] Without `-skirmish` the campaign starts as before.

## 18. Officer in third person (PCH-001, PCH-010, PCH-012, TEC-020)
Start with `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -skirmish`. W, A, S, D move, the mouse turns, left click fires, left Shift sprints, Esc frees the mouse and a click takes it back. Shots have no visual or sound effect yet.
- [ ] Movement, aiming and shooting feel as good as Spike 2.
- [ ] Turning feels like a person, not a tank turret.
- [ ] The mouse is captured and freed as expected, also after Cmd+Tab away and back.
- [ ] The camera is behind and above the Officer, and the aim line shows where it points.
- [ ] An enemy behind tall (dark, high) cover vanishes with its label as the cover comes between it and the camera, and shows again as you move clear; low cover never hides one; your own side is always shown; the tactical view (also while it sweeps) shows everyone (PCH-015).
- [ ] Movement looks smooth enough (the battle runs 30 steps a second).

## 19. Choosing the Officer (PCH-002)
Start with `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -skirmish`.
- [ ] Before anything moves, a panel over the whole-map view offers Officer 1 and Officer 2, each with its Brigade's Sections.
- [ ] The picker makes it clear which Officer is which on the map.
- [ ] Nothing moves or fires until one is chosen, however long you wait.
- [ ] Click one: the view goes behind that Officer, and the mouse is captured without firing a shot. Again from a fresh launch with the other.
- [ ] The other Officer is run by the AI.

## 20. Tactical view (CMD-001, CMD-002, CMD-017, PCH-011)
Start with `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -skirmish` and choose an Officer. Tab switches the view; in the tactical view a left click selects one of your Sections. With one selected, a left click on the ground adds a waypoint (hold Shift to sprint), X stops, C clears waypoints, F falls back (or use the buttons at the left) and a right click deselects. A left click on an enemy Section targets it; G then a click targets ground; P then a click on one of your Sections protects it. A left click on your other Officer (the one you did not choose) selects it; it takes the same orders as a Section.
- [ ] The sweep feels smooth and not too slow.
- [ ] The top-down view is easy to read, with your edge at the bottom.
- [ ] Nothing moves while the view is paused or sweeping, and the battle carries on once the camera is back.
- [ ] The selected Section's label stands out; right-clicking clears it.
- [ ] Holding W while pressing Tab does not leave the Officer walking afterwards.
- [ ] Selecting and ordering is quick and clear.
- [ ] Waypoint lines and the selection are easy to see.
- [ ] Pressing an order button does not also add a waypoint.
- [ ] A third waypoint shows why it was refused.
- [ ] The red line to a targeted Section is clear against the ground and units.
- [ ] After G or P, it is clear that a click is awaited.
- [ ] Your other Officer is easy to click and order; your own Officer cannot be selected.
- [ ] An Officer is easy to pick out and click when standing among Sections.
- [ ] The red line from your other Officer to its target is clear.

In the tactical view, Space (or the button at the right) resumes and pauses time.
- [ ] It is clear whether time is running.
- [ ] While time runs, your Officer moves and fires on its own; Tab gives it back to you.
- [ ] Pressing the time button does not also add a waypoint.
- [ ] If both your Officers die (hard to force), the tactical view opens, paused, Tab does nothing, and Sections can still be ordered with time running or paused.
- [ ] (CMD-028) Every shot, by either side's Sections and Officers and by yours, shows a short pale tracer from the shooter, also in the tactical view; a shot that strikes a Unit or an Officer shows an orange marker there a little longer, and a miss shows none.
- [ ] (CMD-029) In third person a small bar at the foot of the screen says READY (green) when you can fire. After a shot it says RELOAD with the seconds left and fills (amber) until you can fire again; holding Shift to sprint shows NOT READY (red) and a click then fires nothing. It is not shown in the tactical view.

## 21. Fighting a campaign battle (BIN-029, SCR-007, BMP-007)
In the campaign, attack an enemy Brigade and have the defender choose Fight; name any reinforcements or none.
- [ ] A screen both players can look at asks which side to play, and neither side's cards show.
- [ ] Picking a side opens the deployment screen at once: the map from above, your zone as a strip along your own edge, and nothing moving or firing.
- [ ] The zone is easy to tell from the ground, and cover inside it still shows.
- [ ] Clicking one of your Sections marks it; clicking in the zone moves it there; clicking outside says why not; right click deselects.
- [ ] The deploy panel says the battle waits and to press FINISH DEPLOYING, and the button is large and yellow, under the text.
- [ ] FINISH DEPLOYING goes behind your Officer, the zone goes, and the other side fights back.
- [ ] A battle where the sides come from north and south (a map longer than it is wide) is framed well, also in the tactical view (Tab).
- [ ] A battle at an ST shows it beside the battlefield, named, and nobody can walk to it.
- [ ] When the battle is decided, the result and Continue show, the mouse is free, and Continue returns to the campaign with the losses applied.
- [ ] A second battle in the same game opens cleanly.

## 22. Notes and Feedback
- resolution too small still - fonts aren't showing well. I am thinking a map zoom function would be good.
- hex highlighting for movement is too much - it should be more muted.
- the number of cards you're allowed in your hand is not visible anywhere - can we add "5/8" after where it says "CARDS"
- upkeep is unclear - on hover it should list the items affecting it and their gain/loss values
- BUG: East had a Brigade adjacent to HQ and I attacked it which worked fine. It gives me the option to bombard it as well and then says I can't becaiuse bombardment costs 2SP and The Reserve has 0 - however, the reserve has 11SP currently
- POSSIBLE BUG: Should an Brigade be able to move onto an enemy HQ hex?