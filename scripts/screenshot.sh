#!/usr/bin/env bash
# LAYOUT=result checks for the battle result form instead of the usual frame.
# With -skirmish it checks the battle picture instead; LAYOUT=officer the view from behind the Officer.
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
# -ApplePersistenceIgnoreState: after a crash (#523) macOS would otherwise hold the next run on a "reopen windows?" box.
status=0
perl -e 'alarm shift; exec @ARGV' 120 "${binary[0]}" -screenshot "$png" -situation "$situation" "${@:3}" -logFile "$log" -ApplePersistenceIgnoreState YES >/dev/null || status=$?
if (( status != 0 )); then
  # #523: Unity has segfaulted while shutting down, after the screenshot was written. The cause is not known. Only that
  # is let through (139 is SIGSEGV), and the checks below still apply.
  if (( status == 139 )) && grep -q "^Screenshot .* written to " "$log"; then
    echo "WARNING (#523): ignoring a segfault after the screenshot was written: $log"
  else
    echo "The app did not exit cleanly (status $status): $log"; exit 1
  fi
fi
if grep -q "Exception" "$log"; then
  echo "The app logged an exception: $log"; exit 1
fi
[[ -f "$png" ]] || { echo "No screenshot written: $log"; exit 1; }
# A -window run is not the size the check expects; there the button presses are the check.
[[ " $* " == *" -skirmish "* ]] && LAYOUT="${LAYOUT:-battle}"
[[ " $* " == *" -window "* ]] || python3 "$root/scripts/check_screenshot.py" "$png" ${LAYOUT:+"--$LAYOUT"}
