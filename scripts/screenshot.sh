#!/usr/bin/env bash
# LAYOUT=result checks for the battle result form instead of the usual frame.
# Usage: scripts/screenshot.sh <out.png> [situation] [-reveal] [-click column,row]...
# Runs the already built app, which saves a PNG and quits, then checks the PNG. Needs a logged-in Mac session.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
app="$root/src/WeirdWar.Unity/Builds/WeirdWar.app"
png="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
situation="${2:-start}"
log="${png%.png}.log"
binary=("$app/Contents/MacOS/"*)

rm -f "$png"
# The alarm stops a hung app (macOS has no "timeout" command).
if ! perl -e 'alarm shift; exec @ARGV' 120 "${binary[0]}" -screenshot "$png" -situation "$situation" "${@:3}" -logFile "$log" >/dev/null; then
  echo "The app did not exit cleanly: $log"; exit 1
fi
if grep -q "Exception" "$log"; then
  echo "The app logged an exception: $log"; exit 1
fi
[[ -f "$png" ]] || { echo "No screenshot written: $log"; exit 1; }
# A letterboxed window is not the size the check expects; there the button presses are the check.
[[ " $* " == *" -window "* ]] || python3 "$root/scripts/check_screenshot.py" "$png" ${LAYOUT:+"--$LAYOUT"}
