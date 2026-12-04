# Campaign screen manual test script

Looks and feel are signed off by Alex only. Build first with `scripts/check_unity.sh`; the app is `src/WeirdWar.Unity/Builds/WeirdWar.app`.

- [ ] Double-click the app: it opens full screen and shows whose turn it is.
- [ ] Cmd+Q closes it.
- [ ] Compare with the mockup (`docs/02-campaign/campaign-screen-mockup.png`): top bar, side panel, bottom bar, colours, font.
- [ ] On the laptop screen (not 16:9) there are letterbox bars and text edges are hard, not blurred.
- [ ] Hex shape, size and symbols match the mockup; the bridge is clearly a bridge and the two kinds of water read as water.
- [ ] Fog is obviously darker and dithered.
- [ ] No unseen enemy HQ or territory flag shows.
- [ ] Figures match the mockup and the two sides' colours differ clearly.
- [ ] Labels are readable and none spills past its hex.
- [ ] An identified enemy is clearly an enemy.
- [ ] An enemy at its last known hex is faded with an eye over it (`open src/WeirdWar.Unity/Builds/WeirdWar.app --args -situation contact`).
- [ ] The reveal key (R) shows everything and toggles back.
- [ ] Click a Brigade: the one under the pointer is selected, near the top and the bottom of the map, full screen with letterbox bars.
- [ ] Corner brackets on the selected Brigade match the mockup.
- [ ] Panel matches the mockup (name in gold, `SP 34  SUPPLIED`, Section rows with segmented health bars); a five-Section Brigade is still readable.
- [ ] Drag and arrow keys scroll smoothly enough, with no way to lose the map off screen.
- [ ] Selecting jumps to the Brigade.
- [ ] Select a Brigade: outlines are obvious and the bottom bar explains them.
- [ ] Click an outlined hex: it moves there and the fog updates.
- [ ] Click somewhere it cannot go: nothing breaks and the next step is clear.
- [ ] Play 5 turns each: End turn always works, discarding when asked.
- [ ] End turn and the Cards respond under the pointer, full screen with letterbox bars.
- [ ] The view and jump go to the side whose turn it is.
- [ ] The hand reads well with 5 and with 9 Cards (`--args -situation few-turns`).
- [ ] The log reads plainly and never mentions anything you could not see.
- [ ] A Brigade about to desert is obvious next to the upkeep figure (`--args -situation desertion`).
- [ ] Select a gun Brigade, press Bombard: targets are obvious and there is a way to back out (CANCEL or Esc) (`--args -situation gun-target`).
- [ ] Shell a spotted enemy: the log reports it (`--args -situation spotted`).
- [ ] Select your HQ: Bombard is offered.
