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

echo
echo "All Unity checks passed. Screenshots: $out/start.png (east), $out/west.png (west), contact.png, spotted.png, revealed.png, selected.png, selected-five.png, moved.png"
