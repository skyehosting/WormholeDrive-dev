"""Puts meshes and solid shapes into the content project's source: copies them, and writes the .model that ties them together."""
import json
import os
import shutil
import uuid

NS = uuid.UUID("6c0f3d52-7d0e-4d0f-9a51-5e2f1c9b7a10")
OLD = {"System.Runtime": "1.0.0.0", "VRage": "2.3.0.2210"}  # the version the makers' own .model files say
NOW = {"System.Runtime": "1.0.0.0", "VRage": "4.1.1.97"}
IN_THE_BLOCK = 0.125  # a block's middle lies on a corner of the 25 cm cells, its zero in the middle of one


def asset_id(name):
    return str(uuid.uuid5(NS, name))


def _write(path, value):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(value, f, indent=2)


def write_meta(path, name):
    _write(path + ".meta", {"$Bundles": NOW, "$Type": "VRage:Keen.VRage.ContentPipeline.Metafiles.MetaData", "$Value": {"AssetID": asset_id(name), "InternalItems": []}})


class ModelFolder:
    """The folder of the content project the drive's models go to."""

    def __init__(self, folder, made, materials):
        self.folder, self.made, self.materials = folder, made, materials  # made: where build_needle.sh left its files; materials: name -> id
        os.makedirs(folder, exist_ok=True); write_meta(folder, "folder:needle")

    def _copy(self, file):
        target = os.path.join(self.folder, file); shutil.copyfile(os.path.join(self.made, file), target); write_meta(target, "needle:" + file)
        return "{G}" + asset_id("needle:" + file)

    def model(self, name, levels, collision=None, moved=True):
        """levels: per level the .fbx file and the materials it uses. Gives back the model's id as definitions name it."""
        v = lambda x: {"X": x, "Y": x, "Z": x}
        geometry = [{"AssetReference": self._copy(file), "UsedMaterials": used,
                     "Transformations": {"Translation": v(IN_THE_BLOCK if moved and i == 0 else 0), "Rotation": v(0), "Scale": 1}} for i, (file, used) in enumerate(levels)]
        if collision:
            self._copy(collision.replace(".gltf", ".bin"))
        used = sorted({m for _, materials in levels for m in materials})
        path = os.path.join(self.folder, name + ".model")
        _write(path, {"$Bundles": OLD, "$Type": "VRage:Keen.VRage.ContentPipeline.Models.ModelAssetData", "$Value": {
            "MaterialAssignments": [{"MaterialName": m, "MaterialReference": self.materials[m]} for m in used], "MaterialStateOverrides": [], "GeometryAssets": geometry,
            "SnapToGrid": False, "SuggestedModelSize": None,
            "CollisionShapesAsset": {"AssetReference": self._copy(collision) if collision else None, "GroupsByFracture": [], "GeneratePreciseCollider": True}}})
        write_meta(path, "needle:" + name + ".model")
        return "{G}" + asset_id("needle:" + name + ".model")


class NeedleDrive(ModelFolder):
    """The Needle's models in the content project. Everything a definition has to know about them comes from here."""

    def __init__(self, folder):
        made = os.path.join(os.path.dirname(os.path.abspath(__file__)), "made")
        with open(os.path.join(made, "meshes.json"), encoding="utf-8") as f:
            about = json.load(f)
        super().__init__(folder, made, about["materials"])
        self.places, self.rings, self._levels = about["places"], about["rings"], about["meshes"]
        self.whole = self._drive("Needle_Whole", "Needle_Whole_Collision.gltf")
        self.broken = self._drive("Needle_Broken", "Needle_Broken_Collision.gltf")
        self.dented = self._drive("Needle_Dented", "Needle_Whole_Collision.gltf")
        self.broken_parts = list(dict.fromkeys(part for level in self._levels["Needle_Broken"] for part in level["parts"]))
        self.dented_rings = sorted({part for level in self._levels["Needle_Dented"] for part in level["parts"] if part.startswith("Rings-")})

    def _drive(self, name, collision=None, moved=True):
        return self.model(name, [(level["file"], level["materials"]) for level in self._levels[name]], collision, moved)

    def moving(self, name):
        """A moving part's model: its middle is its own zero, and it has no solid shape."""
        return self._drive(name, None, False)
