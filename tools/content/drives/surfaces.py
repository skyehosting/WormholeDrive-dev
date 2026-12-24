"""Our own surfaces as the game reads them: for each a material (.def) and its three textures (colour and metal, normal and
roughness, extensions), written into the content project's source for Keen's builder to pack.

What has no picture of its own is a plain number in the texture's recipe. The game's surfaces are used by their ids (STOCK)."""
import os
from dataclasses import dataclass
import numpy as np
from PIL import Image
from light_sheet import LightSheet

PBR, STICKER = "28b46a4e-18ee-459f-a3b1-f268e7a20801", "e9645a16-2913-4c3a-a4be-b4caba113cd7"  # the game's ways to draw: solid; see-through where the picture is
COLOUR, NORMAL, EXTRA, CUT_EXTRA = "b8c12ad6-a10b-4fdb-bbc0-8f2d655380f0", "91156de7-286c-4574-8b47-7ef12981f5a6", "aa524acf-9017-43ff-a5d8-48fcbc48cade", "b3ed5977-9015-4325-91a2-a5ef984e5cb9"
STOCK = {
    "MetalDull": "0e9e7d42-9533-47ed-b814-cf4be55b6aa8", "BrushedMetal": "0c3be477-8bff-4e2c-8a0e-d7d842905ae9", "Chrome": "3312f76c-b118-4616-bd95-adfb9b59a996",
    "Copper": "87b4f3bd-8eb2-4a46-bf00-4662bed27260", "Rubber": "ea603341-6e46-42f7-afae-ce60b8848ec5", "ConveyorsAtlas": "3020a2ff-e3b5-4990-8f96-6da1338c3de2", "PaintedMetalYellow": "d74fe97a-dbf1-4b0f-8e1b-90f6fa3b1b27", "ClearGlass": "30072ea8-c740-4a4c-8c5c-1276d102d939",
    "EmissiveGreen": "78f2cbaa-112e-4068-99e7-c146d4da58f2", "EmissiveWhite": "8ffced10-c911-4a5a-921f-075ee31ca2cc", "PaintedMetalColorable": "be89c5c3-25ce-42e9-93f9-72ba32c3d8a7",
    "FracturedMaterial01": "0f2772fd-72d6-4ee9-9211-38d1781ba8b9"}


@dataclass(frozen=True)
class Paint:
    """colour as light is reckoned with (not as a screen shows it); coat: how much clear lacquer lies on it, how smooth that is."""
    colour: tuple
    rough: float
    metal: float = 0.0
    grain: str = "paint_normal"
    depth: float = 0.30              # of the grain
    coat: tuple = (0.0, 0.3)
    uneven: bool = True              # tone and shine vary a little over it, as on sprayed paint

    def shine(self):
        """The game's surfaces have no lacquer: it is reckoned into the roughness."""
        return self.rough - self.coat[0] * 0.5 * (self.rough - self.coat[1])


# The numbers are the designs' own (their showroom pictures); a darker twin for worn edges comes with the drives that have them.
PAINTS = {
    "VesperGrey": Paint((.245, .238, .220), .45, coat=(.25, .22)), "VesperPearl": Paint((.82, .815, .79), .30, coat=(.7, .08)),
    "VesperBlack": Paint((.017, .018, .020), .36, coat=(.8, .10)), "VesperOrange": Paint((.70, .165, .012), .40, coat=(.5, .14)),
    "VesperIron": Paint((.026, .026, .027), .48, grain="cast_grain", depth=.55),
    "VesperGreyRub": Paint((.43, .42, .395), .40, metal=.25, uneven=False),
    "VesperPlastic": Paint((.78, .775, .75), .46, grain="plastic_grain", depth=.35, uneven=False),
    "VesperPlasticDark": Paint((.024, .025, .028), .38, grain="plastic_grain", depth=.35, uneven=False)}
STATES = {"Off": (0, 0, 0), "Ready": (.05, .36, 1), "Active": (1, .26, .02), "Recharging": (1, .03, .015)}
LIGHT, GLOW = "VesperLight", 40    # all that glows in the colour of the drive's state; how strong (the game's own lamps are 80, its text screens 10)


def to_screen(light):
    light = np.clip(light, 0, 1)
    return np.where(light <= .0031308, light * 12.92, 1.055 * light ** (1 / 2.4) - .055)


class SurfaceFolder:
    """The folder of the content project our surfaces go to. ids: name -> id, as definitions and models name them."""

    def __init__(self, files, parts):
        self.files, self.parts, self.ids = files, parts, dict(STOCK)   # files: writes assets into one folder; parts: the pictures textures.py drew
        for name, paint in PAINTS.items():
            self._paint(name, paint)
        self._labels()
        self._lights()

    def _picture(self, name, size=None):
        im = Image.open(os.path.join(self.parts, name + ".png"))
        return np.asarray(im.resize((size, size), Image.LANCZOS) if size and im.size[0] != size else im, float) / 255

    def _save(self, name, values):
        """Gives back what a recipe calls the picture by."""
        path = self.files.path(name + ".png"); Image.fromarray(np.clip(values * 255 + .5, 0, 255).astype(np.uint8)).save(path)
        return self.files.named(name + ".png")

    def _recipe(self, name, preset, sources):
        kind = "VRage:Keen.VRage.ContentPipeline.Textures.Composite.CompositeTexturePresetModel+Source"
        given = [{"$Type": kind + "Texture", "Texture": "{G}" + s} if isinstance(s, str) else {"$Type": kind + "ConstantValue", "ConstantValue": s} for s in sources]
        self.files.write(name + ".comptex", "VRage:Keen.VRage.ContentPipeline.Textures.Composite.CompositeTextureModel",
                         {"PresetReference": "{G}" + preset, "Rotation": "None", "Flip": "None", "PresetModel": {"TextureSourceModels": given}})
        return "{G}" + self.files.id_of(name + ".comptex")

    def _material(self, name, colour, normal, extra, glow=0.0, state=PBR):
        self.ids[name] = self.files.write(name + ".def", "VRage:Keen.VRage.Core.Render.Materials.Templates.PBRMaterialDefinitionObjectBuilder", {
            "Guid": self.files.id_of(name + ".def"), "DefaultState": state, "PinTextures": False, "CustomTexelDensity": None,
            "ColorMetalTexture": colour, "NormalRoughnessTexture": normal, "ExtensionsTexture": extra, "EmissivityMultiplier": glow})

    def _colour(self, name, screen_colour, metal): return self._recipe(name + "_cm", COLOUR, [self._save(name + "_albedo", screen_colour)] * 3 + [metal, 1])
    def _normal(self, name, normal, rough): return self._recipe(name + "_nr", NORMAL, [normal] * 3 + [rough])

    def _plain_extra(self):
        """No glow, no ship's colour: the same for all our solid surfaces."""
        if not hasattr(self, "_extra"):
            self._extra = self._recipe("Plain_add", EXTRA, [self._save("Plain_ao", np.ones((4, 4))), 0, 0, 1])
        return self._extra

    def _paint(self, name, p, size=512):
        even = np.ones((size, size)); tone = self._picture("paint_tone", size) if p.uneven else even
        rough = self._picture("paint_rough", size) - .40 if p.uneven else even * 0
        n = self._picture(p.grain, size)[..., :3] * 2 - 1; n[..., :2] *= p.depth; n /= np.linalg.norm(n, axis=-1, keepdims=True)
        self._material(name, self._colour(name, to_screen(np.array(p.colour) * tone[..., None]), p.metal),
                       self._normal(name, self._save(name + "_normal", n * .5 + .5), self._save(name + "_roughness", rough + p.shine())), self._plain_extra())

    def _labels(self):
        """Labels, screws, stripes and vents, all on one sheet: cut out along their edge."""
        name = "VesperSheet"; normal = self._save(name + "_normal", self._picture("sheet_normal", 1024)[..., :3])
        self._material(name, self._colour(name, self._picture("sheet_colour")[..., :3], self._save(name + "_metal", self._picture("sheet_metal"))),
                       self._normal(name, normal, self._save(name + "_roughness", self._picture("sheet_rough", 1024))),
                       self._recipe(name + "_add", CUT_EXTRA, [1, 0, 0, self._save(name + "_alphamask", self._picture("sheet_cover"))]), state=STICKER)

    def far(self, picture):
        """What a drive wears far away (far_picture.py): one small picture of it, neither shiny nor rough."""
        if picture.material not in self.ids:
            name, seen = picture.material, picture.picture({n: p.colour for n, p in PAINTS.items()}); self._material(name, self._colour(name, to_screen(seen), 0), self._normal(name, self._flat(), .5), self._plain_extra())

    def _flat(self):
        """The surface of what is smooth."""
        flat = np.full((4, 4, 3), .5); flat[..., 2] = 1; return self._save("Plain_normal", flat)

    def _lights(self):
        """One material per state of the drive, for lens, light rings and displays together (light_sheet.py). The models wear the dark one.
        The plugin hangs in the one that fits, and as soon as it is compiled its own shader, which reads the same sheet."""
        sheet = LightSheet(self._picture("sheet_light"), self.parts); whole = sheet.picture; small = np.asarray(Image.fromarray((whole * 255).astype(np.uint8)).resize((256, 256), Image.LANCZOS), float) / 255
        glow = self._recipe(LIGHT + "_add", EXTRA, [1, self._save(LIGHT + "_emissive", whole), 0, 1])
        glass = self._normal(LIGHT, self._flat(), .12)
        for state, colour in STATES.items():
            lit = np.array(colour) * small[..., None] + .006
            self._material(LIGHT + state, self._colour(LIGHT + state, to_screen(lit), 0), glass, glow, glow=GLOW if any(colour) else 0)
        self.ids[LIGHT] = self.ids[LIGHT + "Off"]


if __name__ == "__main__":
    # python surfaces.py <parts> <folder>: writes them somewhere else than into the content project, for pictures of the drives
    import json
    import sys
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
    from asset_folder import AssetFolder
    parts, out = sys.argv[1:]; made = SurfaceFolder(AssetFolder(out, "drives/surfaces"), parts)
    with open(os.path.join(out, "ids.json"), "w", encoding="utf-8") as f:
        json.dump(made.ids, f)
