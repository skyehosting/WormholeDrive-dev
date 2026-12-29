#!/bin/bash
# Worlds from one version to another: every generator in them has to stand as it stood, a gate that was open has to open again, and blueprints and what a player is sent have to be read (world/OldWorld.cs).
#   bash run.sh <plugin dll>                         every world in here, loaded with a new build, two at a time (about 20 s). Says NOT AS IT WAS and fails if one isn't.
#   bash run.sh back <plugin dll> <published dll>    the other way: a world saved by a new build, loaded with a version that is out (0.8.32, the one that worlds have to go back to). About 30 s.
#   bash run.sh make <version> <plugin dll>          puts one of that version in here, with one of each of its generators: once for every version that is made public.
#                                                    <version>-projection (before 0.14.0 only): the same with two projections of generators that a player with a newer version left there.
# A world is saved by the game itself in the test world (../world), from an empty one, so nothing of anybody is in it; what it makes is searched for that all the same.
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(cd "$HERE/../../.." && pwd)"; NAME="Old world"
export UseSharedCompilation=false # (the compiler that stays in memory has been seen to load the game's code generator wrongly, and to build without what it writes)
# (A user folder of its own: 0.8.32 opens its log in the user's as soon as it is loaded.)
OWN="$ROOT/obj/oldworlds-user"; mkdir -p "$OWN/AppData/Roaming" "$OWN/AppData/Local"; OWN="$(cygpath -w "$OWN")"
# lane, what to do, plugin, seconds on the clock, [world]
world() { LANE=$1 LIMIT=$4 WORMHOLE_TESTWORLD_OLD=$2 USERPROFILE="$OWN" APPDATA="$OWN\\AppData\\Roaming" LOCALAPPDATA="$OWN\\AppData\\Local" bash "$HERE/../world/run.sh" "$3" 60 ${5:+"$5"} < /dev/null; }
# What a run that didn't come to its end said last.
why() { (sed -nE 's/^ *---> //p' "$1"; grep -E "^FATAL|rror:" "$1"; echo "it said nothing (obj/$(basename "$1"))") | head -1 | sed -E 's/^([A-Za-z0-9]+\.)+//' | cut -c1-300; }

# lane, whose world it is, the folder with the world and its note, plugin
hold() {
  local lane="Old$1" called="$2" from="$3" dll="$4" try; local data="$ROOT/obj/testworld$lane" said="$ROOT/obj/testworld$lane.txt"
  for try in 1 2 3; do
    rm -rf "$data"; mkdir -p "$data/AppData/SaveGames" "$data/WormholeDrive"; cp -r "$from/$NAME" "$data/AppData/SaveGames/"; cp "$from/stands.json" "$data/WormholeDrive/"
    for more in copies shown.txt; do [ ! -e "$from/$more" ] || cp -r "$from/$more" "$data/WormholeDrive/"; done
    world "$lane" hold "$dll" 60 "$NAME" > /dev/null
    if grep -q "^OLD WORLD OK" "$said"; then sed -n "s/^OLD WORLD OK/OLD WORLD OK $called/p" "$said"; rm -rf "$data"; return 0; fi
    # (What is wrong stays wrong; only a run that says nothing, hung or dropped, gets another try.)
    if grep -q "^FAIL|" "$said"; then sed -n "s/^FAIL|/NOT AS IT WAS in a world of $called: /p" "$said" | head -12; return 1; fi
    echo "OLD WORLD $called STUCK OR DROPPED (try $try of 3)"
  done
  echo "NOT AS IT WAS: a world of $called did not load in three tries: $(why "$said")"; return 1
}

# lane, the folder it is to be in, plugin, [shown: with projections]
save() {
  local data="$ROOT/obj/testworld$1" said="$ROOT/obj/testworld$1.txt" try
  for try in 1 2 3; do
    rm -rf "$data"; world "$1" "${4:-save}" "$3" 90 > /dev/null; grep -E "^FAIL|^STANDS|^SAVED" "$said"
    if grep -q "^SAVED: Success" "$said" && ! grep -q "^FAIL|" "$said"; then
      rm -rf "${2:?}"; mkdir -p "$2"; cp -r "$data/AppData/SaveGames/$NAME" "$data/WormholeDrive/stands.json" "$data/WormholeDrive/copies" "$2/"; [ ! -f "$data/WormholeDrive/shown.txt" ] || cp "$data/WormholeDrive/shown.txt" "$2/"; rm -rf "$data"; return 0
    fi
    grep -q "^FAIL|" "$said" && return 1
    echo "SAVING STUCK OR DROPPED (try $try of 3): $(why "$said")"
  done
  return 1
}

dotnet build "$HERE/../world" -c Release --nologo -v q > "$ROOT/obj/build-testworld.txt" || { cat "$ROOT/obj/build-testworld.txt"; echo "NOT AS IT WAS: the test world doesn't build"; exit 1; }
if [ "$1" = make ]; then
  case "$2" in *-projection) MODE=shown;; *) MODE=save;; esac
  save Make "$HERE/$2" "$(realpath "$3")" $MODE || { echo "NOT MADE: see obj/testworldMake.txt"; exit 1; }; du -sb "$HERE/$2"; exit 0
fi
if [ "$1" = back ]; then
  NEW="$(realpath "$2")" && PUBLISHED="$(realpath "$3")" || { echo "NOT AS IT WAS: there is no such plugin"; exit 1; }
  save Back "$ROOT/obj/oldworlds-back" "$NEW" || { echo "NOT AS IT WAS: the new build saves no world to go back with"; exit 1; }
  # (All of ours stand in it, those with ice in them too. The older version is asked only for the generators it has: it can't know the others, and has to leave them out and load the rest.)
  export WORMHOLE_TESTWORLD_BLOCKS=WormholeDrive,WormholeDriveSmall,WormholeDriveStation
  hold Back "the new build, opened in the published version" "$ROOT/obj/oldworlds-back" "$PUBLISHED"; exit $?
fi
DLL="$(realpath "$1")" || exit 1; BAD=0; RUNS=()
for one in "$HERE"/*/stands.json; do from="$(dirname "$one")"; hold "$(basename "$from")" "$(basename "$from")" "$from" "$DLL" & RUNS+=($!); [ $((${#RUNS[@]} % 2)) = 0 ] && { for run in "${RUNS[@]}"; do wait "$run" || BAD=1; done; RUNS=(); }; done
for run in "${RUNS[@]}"; do wait "$run" || BAD=1; done
exit $BAD
