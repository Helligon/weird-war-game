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
