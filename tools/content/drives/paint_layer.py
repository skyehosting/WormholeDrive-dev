"""What of a drive takes the colour a player gives the block: all that its design sprays in ONE paint, the big plates outside. Everything else keeps its own: the machine and
its frame, bare edges, ports, glass, displays, lights and labels."""
import numpy as np
from kit import PARTS, Cast
from paint_labels import PLAIN, SHEET, LabelPlaces
from paints import PAINTS, SHIP

SHIP_SHEET = "VesperShipSheet"      # the labels on such a plate, with their border (paint_labels.py)
UNDER = .08                         # how far below a label its plate is looked for


def materials(solid): return list(getattr(solid, "mats", None) or [solid.material] * len(solid.faces))


class PaintLayer:
    places = LabelPlaces(PARTS)

    def __init__(self, paint):
        """paint: the design's own, whose edges may have a worn twin."""
        self.paint = paint; self._twins = {n: n + SHIP for n in (paint, paint + "Edge") if n in PAINTS}; self.colour = PAINTS[paint].ship_colour()

    def worn(self, solids):
        """The same solids, with paint that takes a colour and with labels to suit."""
        plates = _Faces([(s, i) for s in solids for i, m in enumerate(materials(s)) if m != SHEET]) if any(SHEET in materials(s) for s in solids) else None; return [self._worn(s, plates) for s in solids]

    def _worn(self, s, plates):
        mats = materials(s); labels = [i for i, m in enumerate(mats) if m == SHEET]
        if not labels and not self._twins.keys() & set(mats):
            return s
        uv = list(s.uv) if s.uv else [None] * len(s.faces); new = [self._twins.get(m, m) for m in mats]
        for i in labels:
            name = self.places.named(uv[i])
            if name not in PLAIN and plates.under(s, i) in self._twins:
                uv[i], new[i] = self.places.there(self.paint, name, uv[i]), SHIP_SHEET
        out = Cast(s.verts, s.faces, new, s.kind, uv, s.section, s.piece); out.material = self._twins.get(s.material, new[0] if len(set(new)) == 1 else s.material); return out


class _Faces:
    """Many faces, to be asked what lies under a label."""

    def __init__(self, faces):
        """faces: solid, number of its face."""
        corners, self._mats = [], []
        for s, i in faces:
            f, m = s.faces[i], materials(s)[i]; corners += [s.verts[[f[0], f[k], f[k + 1]]] for k in range(1, len(f) - 1)]; self._mats += [m] * (len(f) - 2)
        corners = np.array(corners); self._at, self._a, self._b = corners[:, 0], corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]

    def under(self, solid, i):
        """The material straight below the middle of a face; None: nothing near."""
        p = solid.verts[list(solid.faces[i])]; n = np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), 0); n = n / np.linalg.norm(n); down = -n
        across = np.cross(down, self._b); size = (self._a * across).sum(1); flat = np.abs(size) < 1e-12; size = np.where(flat, 1, size); off = p.mean(0) + n * .004 - self._at
        u = (off * across).sum(1) / size; q = np.cross(off, self._a); v = q @ down / size; deep = (self._b * q).sum(1) / size
        hit = ~flat & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (deep > 1e-5) & (deep < UNDER); return self._mats[int(np.argmin(np.where(hit, deep, np.inf)))] if hit.any() else None
