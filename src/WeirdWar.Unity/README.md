# Campaign screen (Unity)

Presentation and input only. Rules are in `../WeirdWar.Core`; view models, text and layout go in `../WeirdWar.Screen` (plain C#, tested with `dotnet test`).

Unity 6000.3.29f1. Run these from the repo root. The editor must not have the project open for batchmode runs.

| Task | Command |
|---|---|
| Before opening the project, and after any change to the core or `WeirdWar.Screen` | `scripts/build_core_for_unity.sh` |
| All checks: `dotnet test`, DLLs, EditMode tests, Mac build, screenshots | `scripts/check_unity.sh` |
| Plain C# tests only | `cd src && dotnet test WeirdWar.slnx` |
| Screenshot of a situation from the last build | `scripts/screenshot.sh /path/to/out.png [situation] [-reveal] [-click column,row]` |

To play: `scripts/check_unity.sh`, then `open src/WeirdWar.Unity/Builds/WeirdWar.app` (full screen; Cmd+Q quits). To test by hand, follow `MANUAL-TEST.md`.

- When the game has a winner (or a draw), a box over the map says so and offers RESTART, which starts the demo afresh (SCR-009).
- Results, logs and the screenshots are in `Logs/check/` (not committed). The app is `Builds/WeirdWar.app`.
- Running the app, including for screenshots, needs a logged-in Mac session. CI has no Unity licence, so Unity checks run locally only.
- `-skirmish` starts the greybox battle instead of the campaign, played from behind your Officer: `open src/WeirdWar.Unity/Builds/WeirdWar.app --args -skirmish`. `-overview` shows the whole map instead, with no controls. With it, `-situation` is `start`, `advance` or `over`, and `scripts/screenshot.sh <out.png> <situation> -skirmish` checks the battle picture.
- App arguments: `-screenshot <path>` renders in a window (1280x720 unless `-window` says otherwise), saves a PNG and quits; `-situation <name>` picks the position; `-reveal` starts with the whole map revealed.
- `-click column,row` (screenshot runs) clicks that hex with the mouse first (repeat it to click several in order), and fails if a Brigade is not then selected there.
- `-press name` (screenshot runs, after any clicks) presses a button with the mouse (`end-turn`, `card-0`...) and fails if nothing happens. `-window 1280x900` sets the window size, to try other screen shapes (SCR-017).
- Cards are buttons only while the hand is over the limit; clicking one discards it (SCR-006).
- In play, click a Brigade to select it; drag or use the arrow keys to scroll, and press Z or use the mouse wheel to zoom (SCR-003, SCR-016).
- With a Brigade selected, click a gold-outlined hex to move it there (SCR-006, SCR-015). The bottom bar says what to do (SCR-012).
- In play, R toggles the reveal of the whole map (SCR-014).
- Add a situation in `../WeirdWar.Screen/Situations.cs`, built from real commands only.
- EditMode tests are in `Assets/Tests/EditMode`.
