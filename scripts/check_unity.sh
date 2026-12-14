#!/usr/bin/env bash
# Local checks for the campaign screen (CI has no Unity licence). Needs a logged-in Mac session, and the
# Unity editor must not have src/WeirdWar.Unity open. Exits non-zero on any failure.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
project="$root/src/WeirdWar.Unity"
out="$project/Logs/check"
unity="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}"

rm -rf "$out" "$project/Builds"
mkdir -p "$out"

step() { echo; echo "== $*"; }

step "dotnet test"
(cd "$root/src" && dotnet test WeirdWar.slnx --nologo)
python3 -m unittest discover -s "$root/scripts" -p 'test_check_screenshot.py'

step "Build the DLLs for Unity"
"$root/scripts/build_core_for_unity.sh"

step "Unity EditMode tests"
if ! "$unity" -batchmode -nographics -projectPath "$project" -runTests -testPlatform EditMode \
    -testResults "$out/editmode.xml" -logFile "$out/editmode.log"; then
  echo "EditMode tests failed: $out/editmode.log and $out/editmode.xml"
  grep -E "error CS|<message>" "$out/editmode.log" "$out/editmode.xml" 2>/dev/null | head -20 || true
  exit 1
fi
grep -m1 -o '<test-run [^>]*' "$out/editmode.xml" | grep -o ' \(total\|passed\|failed\|skipped\)="[0-9]*"' | tr -d '\n'
echo
if grep -m1 '<test-run ' "$out/editmode.xml" | grep -q ' total="0"'; then
  echo "No EditMode tests ran"; exit 1
fi

step "Mac build"
if ! "$unity" -batchmode -nographics -quit -projectPath "$project" \
    -executeMethod WeirdWar.Unity.Editor.MacBuild.Build -logFile "$out/build.log"; then
  echo "Build failed: $out/build.log"; exit 1
fi
app="$project/Builds/WeirdWar.app"
[[ -d "$app" ]] || { echo "No app at $app"; exit 1; }
codesign --verify --deep --strict "$app"

step "Screenshot from the built app"
"$root/scripts/screenshot.sh" "$out/start.png"
"$root/scripts/screenshot.sh" "$out/west.png" second-turn
"$root/scripts/screenshot.sh" "$out/contact.png" contact
"$root/scripts/screenshot.sh" "$out/spotted.png" spotted
"$root/scripts/screenshot.sh" "$out/revealed.png" contact -reveal
# A mouse click sent through the Input System; the app fails if it does not select that hex.
"$root/scripts/screenshot.sh" "$out/selected.png" start -click 3,7
"$root/scripts/screenshot.sh" "$out/selected-five.png" start -click 3,5
# Select, then click an outlined hex: the move is made and the Brigade stays selected.
"$root/scripts/screenshot.sh" "$out/moved.png" start -click 4,6 -click 6,5
# Zoomed in: the map as it starts, and a click through the zoom.
"$root/scripts/screenshot.sh" "$out/zoomed.png" start -zoom
"$root/scripts/screenshot.sh" "$out/zoomed-selected.png" start -zoom -click 3,7
# Bombard targeting from the HQ, and a gun Brigade with nothing to shell.
"$root/scripts/screenshot.sh" "$out/targeting.png" spotted -click 2,6 -press bombard
"$root/scripts/screenshot.sh" "$out/gun-targeting.png" gun-target -click 2,5 -press bombard
"$root/scripts/screenshot.sh" "$out/no-target.png" start -click 2,5 -press bombard
# The HQ panel with its attack, the targets marked, and a seen enemy HQ.
"$root/scripts/screenshot.sh" "$out/base.png" base-attack -click 2,6
"$root/scripts/screenshot.sh" "$out/base-targeting.png" base-attack -click 2,6 -press attack
"$root/scripts/screenshot.sh" "$out/enemy-hq.png" enemy-hq -click 17,5
"$root/scripts/screenshot.sh" "$out/few-turns.png" few-turns
"$root/scripts/screenshot.sh" "$out/desertion.png" desertion
# SCR-026: trenches under a Brigade, and left on the hex after it has gone.
"$root/scripts/screenshot.sh" "$out/dug-in.png" dug-in
"$root/scripts/screenshot.sh" "$out/dug-in-left.png" dug-in-left
# Forming a Brigade at the HQ: the count picker, a roll with a Section held and re-rolled, the form closed with
# the roll waiting, and the new Brigade confirmed.
"$root/scripts/screenshot.sh" "$out/form.png" start -click 2,6 -press form -press form-count-5
"$root/scripts/screenshot.sh" "$out/rolled.png" start -click 2,6 -press form -press form-count-5 -press form-roll -press form-hold-0 -press form-reroll
"$root/scripts/screenshot.sh" "$out/forming.png" start -click 2,6 -press form -press form-roll -press form-close
"$root/scripts/screenshot.sh" "$out/formed.png" saved -click 2,6 -press form -press form-roll -press form-close -press form -press ok:form-confirm
# Resupply: the amount picker, and the Brigade after confirming.
"$root/scripts/screenshot.sh" "$out/resupply.png" resupply -click 2,5 -press resupply -press amount-less
"$root/scripts/screenshot.sh" "$out/resupplied.png" resupply -click 2,5 -press resupply -press play
# Cards: a confirmation, one played, a Brigade target being picked, and one with no valid target.
"$root/scripts/screenshot.sh" "$out/card-confirm.png" start -press card-0
"$root/scripts/screenshot.sh" "$out/card-played.png" start -press card-0 -press play
"$root/scripts/screenshot.sh" "$out/card-targeting.png" start -press card-5
"$root/scripts/screenshot.sh" "$out/card-refused.png" start -press card-3
# Hex Cards and Forced March: Recon and Field depot targets; a march picked in two steps, halted by an unseen enemy,
# then the further order being picked and sent.
"$root/scripts/screenshot.sh" "$out/recon.png" start -press card-4
"$root/scripts/screenshot.sh" "$out/depot-targets.png" march -press card-4
march=(-press card-5)
"$root/scripts/screenshot.sh" "$out/march-pick.png" march "${march[@]}"
march+=(-press hex:8,2)
"$root/scripts/screenshot.sh" "$out/march-to.png" march "${march[@]}"
march+=(-press hex:10,3)
"$root/scripts/screenshot.sh" "$out/march-halted.png" march "${march[@]}"
march+=(-press march)
"$root/scripts/screenshot.sh" "$out/march-order.png" march "${march[@]}"
# The Cards with follow-ups: Call In The Big Guns picked and played, and Random small Brigade drawn,
# held and re-rolled, closed, reopened and confirmed.
guns=(-press card-3)
"$root/scripts/screenshot.sh" "$out/guns.png" big-guns "${guns[@]}"
guns+=(-press gun-count-5 -press gun-section-field-gun -press gun-section-riflemen -press gun-section-medic -press gun-section-medic -press gun-section-snipers)
"$root/scripts/screenshot.sh" "$out/guns-picked.png" big-guns "${guns[@]}"
"$root/scripts/screenshot.sh" "$out/guns-played.png" big-guns "${guns[@]}" -press play
draw=(-press card-7 -press play)
"$root/scripts/screenshot.sh" "$out/draw.png" random-brigade "${draw[@]}"
draw+=(-press form-hold-0 -press form-reroll -press form-close)
"$root/scripts/screenshot.sh" "$out/draw-waiting.png" random-brigade "${draw[@]}"
"$root/scripts/screenshot.sh" "$out/draw-confirmed.png" random-brigade "${draw[@]}" -press form -press ok:form-confirm
# Attacking and the battle choices: the red mark, the defender's view, picking a retreat, the view coming back,
# a reinforcement choice, and the result form of a fought battle.
battle=(-click 8,6)
"$root/scripts/screenshot.sh" "$out/attack-marked.png" contact "${battle[@]}"
battle+=(-press hex:10,4)
"$root/scripts/screenshot.sh" "$out/defend.png" contact "${battle[@]}"
"$root/scripts/screenshot.sh" "$out/retreat-picking.png" contact "${battle[@]}" -press retreat
"$root/scripts/screenshot.sh" "$out/retreated.png" contact "${battle[@]}" -press retreat -press hex:11,4
battle+=(-press fight)
"$root/scripts/screenshot.sh" "$out/defender-reinforce.png" contact "${battle[@]}"
battle+=(-press reinforce-0)
"$root/scripts/screenshot.sh" "$out/attacker-reinforce.png" contact "${battle[@]}"
battle+=(-press reinforce-0)
LAYOUT=result "$root/scripts/screenshot.sh" "$out/fought.png" contact -typed-result "${battle[@]}"
# A fought battle: which side to play, the deployment screen, a Section placed and a point refused, the battle itself, then the campaign again once it is decided and Continue
# is pressed.
fight=(-click 8,6 -press hex:10,4 -press fight -press reinforce-0 -press reinforce-0)
LAYOUT=result "$root/scripts/screenshot.sh" "$out/side-choice.png" contact "${fight[@]}"
fight+=(-press side-1)
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/deploy.png" contact "${fight[@]}"
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/deploy-placed.png" contact "${fight[@]}" -press deploy-place
# DEP-001: deploy-place above calls the view's Update directly and so never goes through the pointer. These send real Input
# System mouse clicks to a Section and then to the zone (at three window shapes, as a quick tap, and on a Section's name)
# and fail unless the Section moved or was selected. Run with -window, so the check for the usual size is skipped.
"$root/scripts/screenshot.sh" "$out/deploy-clicked.png" contact "${fight[@]}" -press deploy-click -window 1280x720
"$root/scripts/screenshot.sh" "$out/deploy-clicked-laptop.png" contact "${fight[@]}" -press deploy-click -window 2880x1864
"$root/scripts/screenshot.sh" "$out/deploy-clicked-wide.png" contact "${fight[@]}" -press deploy-click -window 3440x1440
"$root/scripts/screenshot.sh" "$out/deploy-tapped.png" contact "${fight[@]}" -press deploy-tap -window 1280x720
"$root/scripts/screenshot.sh" "$out/deploy-named.png" contact "${fight[@]}" -press deploy-label -window 1280x720
fight+=(-press deploy-finish)
LAYOUT=officer "$root/scripts/screenshot.sh" "$out/campaign-battle.png" contact "${fight[@]}"
"$root/scripts/screenshot.sh" "$out/campaign-after.png" contact "${fight[@]}" -press charge -press battle-continue
# Auto-resolve: offered, answered by the attacker, settled with its summary and no result form, then dismissed.
offer=(-click 8,6 -press hex:10,4 -press offer)
"$root/scripts/screenshot.sh" "$out/offered.png" contact "${offer[@]}"
offer+=(-press reinforce-0)
"$root/scripts/screenshot.sh" "$out/answer.png" contact "${offer[@]}"
offer+=(-press accept)
"$root/scripts/screenshot.sh" "$out/accepted.png" contact "${offer[@]}"
offer+=(-press reinforce-0)
LAYOUT=result "$root/scripts/screenshot.sh" "$out/auto-resolved.png" contact "${offer[@]}"
"$root/scripts/screenshot.sh" "$out/summary-closed.png" contact "${offer[@]}" -press summary-continue
# The result form filled in and confirmed.
battle+=(-press result-more-0-0 -press result-more-2-0 -press result-more-2-0 -press result-outcome-1)
LAYOUT=result "$root/scripts/screenshot.sh" "$out/result.png" contact -typed-result "${battle[@]}"
"$root/scripts/screenshot.sh" "$out/result-done.png" contact -typed-result "${battle[@]}" -press ok:result-confirm
# The winner screen, and the starting position again after pressing restart on it.
"$root/scripts/screenshot.sh" "$out/won.png" won
"$root/scripts/screenshot.sh" "$out/restarted.png" won -press restart
# Real button presses with the mouse; the app fails if one does nothing.
"$root/scripts/screenshot.sh" "$out/ended.png" start -press end-turn
"$root/scripts/screenshot.sh" "$out/discarded.png" few-turns -press card-0 -press end-turn
# SCR-017: windows at non-whole and wider shapes, filled with no bars; the button presses must still work.
"$root/scripts/screenshot.sh" "$out/fill-laptop.png" few-turns -window 2880x1864 -press card-8 -press end-turn
"$root/scripts/screenshot.sh" "$out/fill-wide.png" contact -window 3440x1440
"$root/scripts/screenshot.sh" "$out/fill-hd.png" contact -window 1920x1080
"$root/scripts/screenshot.sh" "$out/fill-selected.png" start -window 2880x1864 -click 3,7
"$root/scripts/screenshot.sh" "$out/fill-zoomed.png" start -window 2880x1864 -zoom -click 3,7
"$root/scripts/screenshot.sh" "$out/fill-result.png" contact -typed-result -window 3440x1440 -click 8,6 -press hex:10,4 -press fight -press reinforce-0 -press reinforce-0
# The greybox skirmish: as set up, some way in, and decided.
"$root/scripts/screenshot.sh" "$out/skirmish.png" start -skirmish -overview
"$root/scripts/screenshot.sh" "$out/skirmish-advance.png" advance -skirmish -overview
# The picker of the player's Officer, then, after a real click on the second, the battle from behind it.
"$root/scripts/screenshot.sh" "$out/skirmish-picker.png" start -skirmish
LAYOUT=officer "$root/scripts/screenshot.sh" "$out/skirmish-officer.png" start -skirmish -press choose-1
# The tactical view, from straight above, with a Section selected.
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/skirmish-tactical.png" start -skirmish -press choose-1 -tactical
# Orders: two waypoints drawn, Stop pressed with the mouse and a third waypoint refused.
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/skirmish-orders.png" start -skirmish -press choose-1 -tactical -orders
# A targeted enemy with its red line, and Protect waiting for an ally.
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/skirmish-target.png" start -skirmish -press choose-1 -tactical -target
# The uncontrolled Officer selected, with its red target line and Protect waiting.
LAYOUT=battle "$root/scripts/screenshot.sh" "$out/skirmish-officer-target.png" start -skirmish -press choose-1 -tactical -officer -target
# CMD-028: the step a shot struck, with its tracer and the hit marker.
LAYOUT=shots "$root/scripts/screenshot.sh" "$out/skirmish-shot.png" shooting -skirmish -overview
# PCH-015: from behind the second Officer, the enemy behind the tall block at x -44 is not drawn.
LAYOUT=officer "$root/scripts/screenshot.sh" "$out/skirmish-hidden.png" start -skirmish -press choose-1
LAYOUT=battle-over "$root/scripts/screenshot.sh" "$out/skirmish-over.png" over -skirmish -overview

echo
echo "All Unity checks passed. Screenshots: $out/start.png (east), $out/west.png (west), contact.png, spotted.png, revealed.png, selected.png, selected-five.png, zoomed.png, zoomed-selected.png, moved.png, targeting.png, gun-targeting.png, no-target.png, base.png, base-targeting.png, enemy-hq.png, form.png, rolled.png, forming.png, formed.png, resupply.png, resupplied.png, card-confirm.png, card-played.png, card-targeting.png, card-refused.png, recon.png, depot-targets.png, march-pick.png, march-to.png, march-halted.png, march-order.png, guns.png, guns-picked.png, guns-played.png, draw.png, draw-waiting.png, draw-confirmed.png, attack-marked.png, defend.png, retreat-picking.png, retreated.png, defender-reinforce.png, attacker-reinforce.png, fought.png, side-choice.png, deploy.png, deploy-placed.png, campaign-battle.png, campaign-after.png, offered.png, answer.png, accepted.png, auto-resolved.png, summary-closed.png, result.png, result-done.png, won.png, restarted.png, few-turns.png, desertion.png, dug-in.png, dug-in-left.png, ended.png, discarded.png, fill-laptop.png, fill-wide.png, fill-hd.png, fill-selected.png, fill-zoomed.png, fill-result.png, skirmish.png, skirmish-picker.png, skirmish-officer.png, skirmish-tactical.png, skirmish-orders.png, skirmish-target.png, skirmish-officer-target.png, skirmish-advance.png, skirmish-shot.png, skirmish-hidden.png, skirmish-over.png, deploy-clicked.png, deploy-clicked-laptop.png, deploy-clicked-wide.png, deploy-tapped.png, deploy-named.png"
