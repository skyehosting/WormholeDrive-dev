"""The labels that lie on what players can paint, on a sheet of their own: each with a border in the colour its drive has by itself. On a new drive nobody sees that border;
on one that is painted as dark or as light as the letters, they stay readable. A place is as large as on the sheet of labels it is taken from; the border is in its margin.
(A Prototech's signs need none: they have dark plaques.)

    python paint_labels.py <folder>     after textures.py: shipsheet_colour, _cover, _rough and _metal (.png)"""
import json
import os
import sys
import numpy as np
from paints import PAINTS

SIZE, GAP, SHEET = 1024, 4, "VesperSheet"
LABELS = {
    "VesperGrey": ("vesper_ink", "driveworks_ink", "perf", "s500", "lifthere", "small1", "st1", "st2", "st3"),
    "VesperOrange": ("karrow", "heavyworks", "industrial", "m1250", "maxload", "small2", "st2", "st3", "unit1", "unit2", "arrow"),
    "VesperOlive": ("halberd", "military", "h2000", "nostep", "small3", "st1", "stA", "stB", "warn_stencil")}
PLAIN = {"double_stripe", "dash", "dash_orange", "dash_pale", "hazard", "grime_edge", "soot", "scratches", "weld", "seam", "screw", "slots", "mesh", "hatch", "tread",
         "serial", "serial_karrow", "serial_halberd", "inspect", "hot", "moving", "danger", "warn_red", "warn_amber"}      # have a ground of their own, or are no writing


class LabelPlaces:
    """Where each label is: on the sheet of all labels, and on this one."""

    def __init__(self, parts):
        with open(os.path.join(parts, "sheet.json"), encoding="utf-8") as f:
            about = json.load(f)
        self._size, self._old, self._new = about["size"], about["places"], {}; x = y = high = 0
        for paint, name in sorted(((p, n) for p, names in LABELS.items() for n in names), key=lambda e: (-self._old[e[1]][3], *e)):
            _, _, w, h = self._old[name]
            if x + w > SIZE:
                x, y, high = 0, y + high + GAP, 0
            assert y + h <= SIZE, "no room for the label " + name
            self._new[paint, name] = (x, y); x, high = x + w + GAP, max(high, h)

    def all(self):
        """Paint, place on the old sheet, corner on the new one."""
        return [(paint, self._old[name], at) for (paint, name), at in self._new.items()]

    def named(self, corners):
        """What is seen between these corners (u, v) of the old sheet."""
        u, v = np.mean(corners, 0); x, y = u * self._size, (1 - v) * self._size
        return next(n for n, (a, b, w, h) in self._old.items() if a - 1 <= x <= a + w + 1 and b - 1 <= y <= b + h + 1)

    def there(self, paint, name, corners):
        """The same corners on the new sheet."""
        a, b, _, _ = self._old[name]; x, y = self._new[paint, name]; return tuple(((x + u * self._size - a) / SIZE, 1 - (y + (1 - v) * self._size - b) / SIZE) for u, v in corners)


def draw(parts):
    """Colour, how much covers, roughness, metal."""
    from PIL import Image
    from scipy.ndimage import distance_transform_edt
    from ship_colour import to_screen
    picture = lambda name: np.asarray(Image.open(os.path.join(parts, name + ".png")), float) / 255
    ink, written = picture("sheet_colour")[..., :3], picture("sheet_cover"); colour, cover, metal, rough = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE)), np.full((SIZE, SIZE), .5)
    for paint, (a, b, w, h), (x, y) in LabelPlaces(parts).all():
        old, new, ground = np.s_[b:b + h, a:a + w], np.s_[y:y + h, x:x + w], PAINTS[paint]; under = to_screen(ground.usual())
        solid = np.clip((written[old] / written[old].max() - .5) * 2 + .5, 0, 1); wide = max(1, min(6, h * .07)); near = np.clip(wide + .5 - distance_transform_edt(solid < .5), 0, 1)
        colour[new] = under + (ink[old] - under) * solid[..., None]; cover[new] = np.maximum(near, solid); rough[new] = ground.shine() + (.55 - ground.shine()) * solid; metal[new] = ground.metal * (1 - solid)
    for name, what in (("colour", colour), ("cover", cover), ("rough", rough), ("metal", metal)):
        Image.fromarray((np.clip(what, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(parts, f"shipsheet_{name}.png"), optimize=True)


if __name__ == "__main__":
    draw(sys.argv[1])
