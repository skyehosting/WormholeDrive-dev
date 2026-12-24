"""Writes solids as the .fbx files Keen's builder reads, and keeps the list of what is in each. Runs inside Blender only."""
import json
import os
import blender_mesh as mesh
from model_groups import WITH_PIECE


class ModelFiles:
    def __init__(self, folder):
        self._folder, self._made = folder, {}
        os.makedirs(folder, exist_ok=True)

    def save(self, name, level, solids, grouped=False):
        """grouped: mesh parts are named after their breaking piece, Fracture_01_Hide-Chrome; otherwise after the material alone."""
        mesh.clear(); groups = {}
        for s in solids:
            group = s.piece + ("_" + s.kind if s.kind else "") if grouped and s.piece else ""
            groups.setdefault((group, s.section or ""), []).append(s)
        names = {g for g, _ in groups}
        for (group, section), members in sorted(groups.items()):
            about = {"Group": group} if group else {}
            if section:
                about["SECTION"] = section
            if group.startswith("Fracture_") and "_" not in group[9:]:  # the piece itself says which groups fall with it
                about["ColliderMeshGroups"] = "|".join(g for g in (group, *(f"{group}_{k}" for k in WITH_PIECE)) if g in names)
            mesh.make_object((group or "Whole") + ("_" + section if section else ""), members, about)
        file = f"{name}_LOD{level}.fbx"; mesh.save_fbx(os.path.join(self._folder, file))
        used = lambda s: set(getattr(s, "mats", None) or [s.material]); parts = {(g + "-" if g else "") + m for (g, _), members in groups.items() for s in members for m in used(s)}
        self._made.setdefault(name, []).append({"file": file, "triangles": mesh.triangles(), "materials": sorted({m for s in solids for m in used(s)}), "parts": sorted(parts)})
        print("MADE", file, mesh.triangles(), "triangles", len(parts), "parts")

    def finish(self, about):
        with open(os.path.join(self._folder, "meshes.json"), "w", newline="\n") as f:
            json.dump({"drives": about, "meshes": self._made}, f, indent=1)
        print("DONE")
