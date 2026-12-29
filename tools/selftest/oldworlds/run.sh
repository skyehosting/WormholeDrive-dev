#!/bin/bash
# Worlds of older versions, loaded with a new build: every generator in them has to stand as it stood (world/OldWorld.cs).
#   bash run.sh <plugin dll>                   every world in here, two at a time (about 15 s). Says NOT AS IT WAS and fails if one isn't.
#   bash run.sh make <version> <plugin dll>    puts one of that version in here, with one of each of its generators: once for every version that is made public.
#                                              <version>-projection (before 0.14.0 only): the same with two projections of generators that a player with a newer version left there.
# A world is saved by the game itself in the test world (../world), from an empty one, so nothing of anybody is in it; what it makes is searched for that all the same.
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; NAME="Old world"
# (A user folder of its own: 0.8.32 opens its log in the user's as soon as it is loaded.)
OWN="$ROOT/obj/oldworlds-user"; mkdir -p "$OWN/AppData/Roaming" "$OWN/AppData/Local"; OWN="$(cygpath -w "$OWN")"
# lane, what to do, plugin, seconds on the clock, [world]
world() { LANE=$1 LIMIT=$4 WORMHOLE_TESTWORLD_OLD=$2 USERPROFILE="$OWN" APPDATA="$OWN\\AppData\\Roaming" LOCALAPPDATA="$OWN\\AppData\\Local" bash "$HERE/../world/run.sh" "$3" 60 ${5:+"$5"} < /dev/null; }

hold() {
  local version="$1" dll="$2" lane="Old$1" try; local data="$ROOT/obj/testworld$lane" said="$ROOT/obj/testworld$lane.txt"
  for try in 1 2 3; do
    rm -rf "$data"; mkdir -p "$data/AppData/SaveGames" "$data/WormholeDrive"; cp -r "$HERE/$version/$NAME" "$data/AppData/SaveGames/"; cp "$HERE/$version"/stands.json "$data/WormholeDrive/"; [ ! -f "$HERE/$version/shown.txt" ] || cp "$HERE/$version/shown.txt" "$data/WormholeDrive/"
    world "$lane" hold "$dll" 60 "$NAME" > /dev/null
    if grep -q "^OLD WORLD OK" "$said"; then sed -n "s/^OLD WORLD OK/OLD WORLD OK $version/p" "$said"; rm -rf "$data"; return 0; fi
    # (What is wrong stays wrong; only a run that says nothing, hung or dropped, gets another try.)
    if grep -q "^FAIL|" "$said"; then sed -n "s/^FAIL|/NOT AS IT WAS in a world of $version: /p" "$said" | head -12; return 1; fi
    echo "OLD WORLD $version STUCK OR DROPPED (try $try of 3)"
  done
  echo "NOT AS IT WAS: a world of $version did not load in three tries: $( (sed -nE 's/^ *---> //p' "$said"; grep -E "^FATAL|rror:" "$said"; echo "it said nothing (obj/testworld$lane.txt)") | head -1 | sed -E 's/^([A-Za-z0-9]+\.)+//' | cut -c1-300)"; return 1
}

dotnet build "$HERE/../world" -c Release --nologo -v q > "$ROOT/obj/build-testworld.txt" || { cat "$ROOT/obj/build-testworld.txt"; echo "NOT AS IT WAS: the test world doesn't build"; exit 1; }
if [ "$1" = make ]; then
  DATA="$ROOT/obj/testworldMake"; rm -rf "$DATA"; case "$2" in *-projection) MODE=shown;; *) MODE=save;; esac; world Make $MODE "$(realpath "$3")" 90; grep -E "^FAIL|^STANDS|^SAVED" "$ROOT/obj/testworldMake.txt"
  grep -q "^SAVED: Success" "$ROOT/obj/testworldMake.txt" && ! grep -q "^FAIL|" "$ROOT/obj/testworldMake.txt" || { echo "NOT MADE: see obj/testworldMake.txt"; exit 1; }
  rm -rf "${HERE:?}/$2"; mkdir -p "$HERE/$2"; cp -r "$DATA/AppData/SaveGames/$NAME" "$DATA/WormholeDrive/stands.json" "$HERE/$2/"; [ ! -f "$DATA/WormholeDrive/shown.txt" ] || cp "$DATA/WormholeDrive/shown.txt" "$HERE/$2/"; rm -rf "$DATA"; du -sb "$HERE/$2"; exit 0
fi
DLL="$(realpath "$1")" || exit 1; BAD=0; RUNS=()
for one in "$HERE"/*/stands.json; do hold "$(basename "$(dirname "$one")")" "$DLL" & RUNS+=($!); [ $((${#RUNS[@]} % 2)) = 0 ] && { for run in "${RUNS[@]}"; do wait "$run" || BAD=1; done; RUNS=(); }; done
for run in "${RUNS[@]}"; do wait "$run" || BAD=1; done
exit $BAD
