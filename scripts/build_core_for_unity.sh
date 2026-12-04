#!/usr/bin/env bash
# Builds WeirdWar.Core and WeirdWar.Screen and copies them, with the core's Data/, to where Unity loads
# them (TEC-016). Run before opening src/WeirdWar.Unity and after any change to either project.
# Nothing it writes is committed.
set -euo pipefail
src="$(cd "$(dirname "$0")/../src" && pwd)"
out="$src/WeirdWar.Screen/bin/unity"
dest="$src/WeirdWar.Unity/Assets/WeirdWarDlls"

rm -rf "$out"
(cd "$src" && dotnet build WeirdWar.Screen -c Release -o "$out" --nologo)

# Overwrite in place so Unity keeps its .meta files; drop data files that no longer ship.
mkdir -p "$dest/Data"
cp "$out/WeirdWar.Core.dll" "$out/WeirdWar.Screen.dll" "$dest/"
for old in "$dest/Data/"*; do
  [[ -e "$old" && "$old" != *.meta && ! -e "$out/Data/$(basename "$old")" ]] && rm -f "$old" "$old.meta"
done
cp "$out/Data/"* "$dest/Data/"
