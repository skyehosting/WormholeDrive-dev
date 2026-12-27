#!/bin/bash
# The self-test in a world of its own on this PC, without the game: bash run.sh <plugin dll> <seconds of game time at most> [world, such as \$Content:EmptyWorld]
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; DATA="$ROOT/obj/testworld$LANE"; mkdir -p "$DATA"
export WORMHOLE_SELFTEST_AT_ONCE=1; cd "$DATA" && timeout "${LIMIT:-100}" "$HERE/bin/Release/net9.0-windows/testworld.exe" "$(cygpath -m "$DATA")" "$(cygpath -m "$1")" "$2" ${3:+"$3"} > "$ROOT/obj/testworld$LANE.txt" 2>&1; echo "exit $?"
