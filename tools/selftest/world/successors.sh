#!/bin/bash
# A world saved before two generators were replaced, loaded with others in their place, saved, and loaded once more (SuccessorTests.cs):
# bash successors.sh <plugin dll>. Then the same with successors made of other parts (OtherPartsTests.cs). In between: without the list the same world must lose them, or the test would show nothing.
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; export LANE="${LANE:-Successors}"; D="$ROOT/obj/testworld$LANE"; OWN="$D/WormholeDrive"
DLL="$(realpath "$1")"; NEW="$D-plugin"; SAVES="$D/AppData/SaveGames"; mkdir -p "$OWN"; rm -rf "$SAVES"/Self-test* "$NEW"*
run() { # <plugin> <test> [world]
  rm -f "$OWN"/selftest.txt "$OWN"/selftest.done "$OWN"/plugin.log; printf '%s' "$2" > "$OWN/selftest.run"
  bash "$HERE/run.sh" "$1" 9000 ${3:+"$3"} > /dev/null; grep -hE "FAIL|TEST DONE" "$OWN/selftest.txt" || echo "$2: NO RESULT"
  cp "$OWN/selftest.txt" "$OWN/$4.txt"; cp "$OWN/plugin.log" "$OWN/$4.log"
  grep -q "TEST DONE: 1 passed, 0 failed" "$OWN/selftest.txt"
}
run "$DLL" "Saved before generators" "" saved || exit 1
python "$HERE/replaced.py" "$(dirname "$DLL")" "$NEW-1" WormholeDriveIndustrial > "$D-list1.txt" && python "$HERE/replaced.py" "$NEW-1" "$NEW-2" WormholeDriveStationCage > "$D-list2.txt" || exit 1
COPY="$NEW-2/$(basename "$DLL")"; LIST="$(tr -d '\r\n' < "$D-list1.txt");$(tr -d '\r\n' < "$D-list2.txt")"
cp -r "$SAVES/Self-test generators" "$D-before"; cp "$OWN/saved-generators.json" "$D-before.json"
echo "- without the list (must fail: the blocks are lost)"
run "$COPY" "Loaded with others" "Self-test generators" unlisted && { echo "NOT LOST: this proves nothing"; exit 1; }
rm -rf "$SAVES"/*; cp -r "$D-before" "$SAVES/Self-test generators"; cp "$D-before.json" "$OWN/saved-generators.json"; rm -rf "$D-before" "$D-before.json"
echo "- with the list"
WORMHOLE_SELFTEST_SUCCESSORS="$LIST" run "$COPY" "Loaded with others" "Self-test generators" listed || exit 1
grep -h "replaced" "$OWN/listed.log" | sed 's/^/  /'
echo "- saved again, and without the list"
LAST="$(ls -t "$SAVES" | head -1)"; run "$COPY" "Loaded once more" "$LAST" again || exit 1
echo "- successors made of other parts"
run "$DLL" "Saved with generators" "" parts || exit 1
WORMHOLE_SELFTEST_SUCCESSORS="$(cat "$OWN/successors.txt")" run "$DLL" "Loaded with successors that" "Self-test parts" otherparts
