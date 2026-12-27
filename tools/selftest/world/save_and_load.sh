#!/bin/bash
# Saves a world with a ship in the tunnel, then loads it in a second run (test 124): bash save_and_load.sh <plugin dll>
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; export LANE="${LANE:-Saves}"; OWN="$ROOT/obj/testworld$LANE/WormholeDrive"; mkdir -p "$OWN"
run() {
  rm -f "$OWN"/selftest.txt "$OWN"/selftest.done; printf '%s' "$2" > "$OWN/selftest.run"
  bash "$HERE/run.sh" "$1" 9000 ${3:+"$3"} > /dev/null; grep -hE "FAIL|TEST DONE" "$OWN/selftest.txt" || echo "$2: NO RESULT"
  grep -q "TEST DONE: 1 passed, 0 failed" "$OWN/selftest.txt"
}
DLL="$(realpath "$1")"; rm -rf "$ROOT/obj/testworld$LANE/AppData/SaveGames/Self-test tunnel"* # (the game would number the new one instead)
run "$DLL" "Saved inside" && run "$DLL" "Loaded inside" "Self-test tunnel"
