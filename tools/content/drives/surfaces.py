"""Our own surfaces as the game reads them: for each a material (.def) and its three textures (colour and metal, normal and
roughness, extensions), written into the content project's source for Keen's builder to pack.

What has no picture of its own is a plain number in the texture's recipe."""
import os
import numpy as np
from PIL import Image
from light_sheet import LightSheet
from paints import INKS, LOOKS, PAINTS, STOCK

PBR, STICKER = "28b46a4e-18ee-459f-a3b1-f268e7a20801", "e9645a16-2913-4c3a-a4be-b4caba113cd7"  # the game's ways to draw: solid; see-through where the picture is
COLOUR, NORMAL, EXTRA, CUT_EXTRA = "b8c12ad6-a10b-4fdb-bbc0-8f2d655380f0", "91156de7-286c-4574-8b47-7ef12981f5a6", "aa524acf-9017-43ff-a5d8-48fcbc48cade", "b3ed5977-9015-4325-91a2-a5ef984e5cb9"
STATES = {"Off": (0, 0, 0), "Ready": (.05, .36, 1), "Active": (1, .30, .03), "Recharging": (1, .03, .015)}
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
        self._blades()
        self._labels()
        self._signs()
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

    def _paint(self, name, p):
        size = p.size; look = p.uneven
        even = np.ones((size, size)); colour = np.array(p.colour) * (self._picture(look + "_tone", size) if look else even)[..., None]
        rough = (self._picture(look + "_rough", size) - LOOKS[look] if look else even * 0) + p.shine()
        if p.worn:
            colour, metal, rubbed = self._rubbed(p, colour, self._picture("edge_wear", size))
            self._material(name, self._colour(name, to_screen(colour), self._save(name + "_metal", metal)), self._normal(name, self._flat(size), self._save(name + "_roughness", rough - rubbed)), self._plain_extra()); return
        n = self._picture(p.grain, size)[..., :3] * 2 - 1; n[..., :2] *= p.depth; n /= np.linalg.norm(n, axis=-1, keepdims=True)
        self._material(name, self._colour(name, to_screen(colour), p.metal),
                       self._normal(name, self._save(name + "_normal", n * .5 + .5), self._save(name + "_roughness", rough)), self._plain_extra())

    @staticmethod
    def _rubbed(paint, colour, wear):
        """An edge: lighter paint, a rim of dark primer, bare metal where it is rubbed most. Colour, metal, and how much smoother it is."""
        bare, much = paint.worn; keep = (wear * much)[..., None]; lighter = np.minimum(1, colour * 1.12 + .004)
        primed = lighter + (np.array((.030, .029, .028)) - lighter) * np.minimum(keep * 5, 1); shown = np.clip((keep - .28) * 3, 0, 1)
        return primed + (bare * np.array((1, .985, .96)) - primed) * shown, np.maximum(paint.metal, keep[..., 0] * .8), keep[..., 0] * .06

    def _labels(self):
        """Labels, screws, stripes and vents, all on one sheet: cut out along their edge."""
        name = "VesperSheet"; normal = self._save(name + "_normal", self._picture("sheet_normal", 1024)[..., :3])
        self._material(name, self._colour(name, self._picture("sheet_colour")[..., :3], self._save(name + "_metal", self._picture("sheet_metal"))),
                       self._normal(name, normal, self._save(name + "_roughness", self._picture("sheet_rough", 1024))),
                       self._recipe(name + "_add", CUT_EXTRA, [1, 0, 0, self._save(name + "_alphamask", self._picture("sheet_cover"))]), state=STICKER)

    def _signs(self):
        """A Prototech's signs in ink, cut out along their edge (proto_pictures.py)."""
        cover = self._recipe("VesperProtoMarks_add", CUT_EXTRA, [1, 0, 0, self._save("VesperProtoMarks_alphamask", self._picture("proto_marks"))])
        for name, ink in INKS.items():
            self._material(name, self._colour(name, to_screen(np.full((4, 4, 3), ink)), 0), self._normal(name, self._flat(), .45), cover, state=STICKER)

    def far(self, picture):
        """What a drive wears far away (far_picture.py): one small picture of it, neither shiny nor rough."""
        if picture.material not in self.ids:
            name, seen = picture.material, picture.picture({n: p.afar() for n, p in PAINTS.items()}); self._material(name, self._colour(name, to_screen(seen), 0), self._normal(name, self._flat(), .5), self._plain_extra())

    def _flat(self, size=4):
        """The surface of what is smooth, as large as the picture it is put together with: Keen's builder wants them alike."""
        flat = np.full((size, size, 3), .5); flat[..., 2] = 1; return self._save(f"Plain_normal{size}", flat)

    def _blades(self):
        """The Military's blast blades: brushed steel in four tones, tinted by the heat (blade_picture.py)."""
        name, size = "VesperBlade", 1024
        self._material(name, self._colour(name, self._picture("blade_colour", size), .85), self._normal(name, self._flat(size), self._save(name + "_roughness", self._picture("blade_rough", size))), self._plain_extra())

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
