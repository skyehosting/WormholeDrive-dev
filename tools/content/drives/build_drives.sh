# Makes what our own drives are built from, into obj/ (not kept in the repo: the conveyor ports are cut from the makers' own mesh in the
# Mod SDK): the pictures on them, the ports, every mesh and the icons. Only what changed since the last time. About a minute with Blender.
#   bash tools/content/drives/build_drives.sh
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"; W="$(cygpath -m "$HERE")"; OUT="$HERE/../../../obj"; mkdir -p "$OUT"; O="$(cygpath -m "$(cd "$OUT" && pwd)")"
BLENDER="${BLENDER:-C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe}"
fresh() { cat "$HERE"/*.py "$HERE"/../needle/{solids,blender_mesh}.py | sha256sum | cut -c1-32; }
NOW="$(fresh)"; [ "$(cat "$OUT/DriveModels/made_from" 2>/dev/null)" = "$NOW" ] && { echo "drives unchanged"; exit 0; }
blender() { timeout 900 nice -n 10 "$BLENDER" -b --factory-startup --python-exit-code 1 -t 6 -P "$W/$1" -- "${@:2}" > "$OUT/blender.log" 2>&1 || true; grep -aE "^MADE|^DONE|Error|error|line [0-9]+" "$OUT/blender.log" || true; grep -aq "^DONE\|^PORT" "$OUT/blender.log" && ! grep -aq "script failed" "$OUT/blender.log"; }
rm -rf "$OUT/DriveModels"; mkdir -p "$OUT/DriveParts"
python -B "$HERE/textures.py" "$O/DriveParts"
python -B "$HERE/blade_picture.py" "$O/DriveParts"
python -B "$HERE/proto_pictures.py" "$O/DriveParts"
python -B "$HERE/paint_labels.py" "$O/DriveParts"
blender cut_ports.py "$O/DriveParts/ports.json"
blender make_models.py "$O/DriveModels"
rm -rf "$OUT/DriveSurfaces"; python -B "$HERE/surfaces.py" "$O/DriveParts" "$O/DriveModels" "$O/DriveSurfaces"
blender make_icons.py "$O/DriveSurfaces" "$O/DriveModels"
ls "$OUT"/DriveModels/*_Icon.png
echo "$NOW" > "$OUT/DriveModels/made_from"
