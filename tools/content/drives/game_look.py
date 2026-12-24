"""Shows surfaces in Blender as the game's own files describe them: a material's .def, its texture recipes (.comptex), their pictures.
What a definition doesn't say isn't seen here either, so a picture made with this shows what the game has. Runs inside Blender only."""
import glob
import json
import os
import bpy

STOCK = "C:/Program Files (x86)/Steam/steamapps/common/Space Engineers 2 - Mod SDK/GameData/Vanilla/Assets/BlockMaterials"
STICKER, GLOW_SHOWN = "e9645a16-2913-4c3a-a4be-b4caba113cd7", .08   # how strong the game's glow is shown


class GameLook:
    """material(id) gives back Blender's material for one of the game's or of ours. folders: where to look for files besides the game's."""

    def __init__(self, *folders):
        self._files = {}; self._made = {}
        for folder in (STOCK, *folders):
            for path in glob.glob(os.path.join(folder, "**/*.meta"), recursive=True):
                if len(path) > 259:
                    continue        # (Windows can't open these, and no drive uses them)
                with open(path, encoding="utf-8-sig") as f:
                    self._files[json.load(f)["$Value"]["AssetID"]] = path[:-5]

    def material(self, asset):
        if asset not in self._made:
            path = self._files[asset]; about = self._read(path); m = bpy.data.materials.new(os.path.splitext(os.path.basename(path))[0]); m.use_nodes = True; self._tree = m.node_tree
            self._dress(self._tree.nodes["Principled BSDF"].inputs, about); self._made[asset] = m
        return self._made[asset]

    @staticmethod
    def _read(path):
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)["$Value"]

    def _dress(self, into, about):
        recipe = lambda key: self._read(self._files[about[key][3:]])["PresetModel"]["TextureSourceModels"] if about.get(key) else None
        colour, normal, extra = recipe("ColorMetalTexture"), recipe("NormalRoughnessTexture"), recipe("ExtensionsTexture"); link = self._tree.links.new
        if "FresnelTightness" in about:     # see-through glass
            into["Transmission Weight"].default_value, into["Roughness"].default_value, into["IOR"].default_value = 1, .03, 1.1; return
        seen = self._colour(colour); link(seen, into["Base Color"]); self._number(colour[3], into["Metallic"])
        if normal:
            self._number(normal[3], into["Roughness"])
            if normal[0].get("Texture"):
                bump = self._tree.nodes.new("ShaderNodeNormalMap"); link(self._picture(normal[0], False), bump.inputs["Color"]); link(bump.outputs[0], into["Normal"])
        if about.get("DefaultState") == STICKER and extra:
            self._number(extra[3], into["Alpha"], cut=True)
        if about.get("EmissivityMultiplier") and extra:
            into["Emission Strength"].default_value = about["EmissivityMultiplier"] * GLOW_SHOWN; lit = self._tree.nodes.new("ShaderNodeVectorMath"); lit.operation = "MULTIPLY"
            link(seen, lit.inputs[0]); link(lit.outputs[0], into["Emission Color"])
            if extra[1].get("Texture"):
                link(self._picture(extra[1], False), lit.inputs[1])
            else:
                lit.inputs[1].default_value = (self._value(extra[1]),) * 3

    @staticmethod
    def _value(source): v = source.get("ConstantValue", 1); return v / 255 if v > 1 else v

    def _picture(self, source, colour):
        n = self._tree.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(self._files[source["Texture"][3:]], check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; return n.outputs[0]

    def _colour(self, sources):
        if sources[0].get("Texture"):
            return self._picture(sources[0], True)
        light = lambda v: v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4
        n = self._tree.nodes.new("ShaderNodeRGB"); n.outputs[0].default_value = (*(light(self._value(s)) for s in sources[:3]), 1); return n.outputs[0]

    def _number(self, source, into, cut=False):
        if not source.get("Texture"):
            into.default_value = self._value(source); return
        out = self._picture(source, False)
        if cut:     # the game leaves out what is less than half there
            n = self._tree.nodes.new("ShaderNodeMath"); n.operation = "GREATER_THAN"; n.inputs[1].default_value = .5; self._tree.links.new(out, n.inputs[0]); out = n.outputs[0]
        self._tree.links.new(out, into)
