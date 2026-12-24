"""One of our drives as the game wants it: its design (performance.py and the like) sorted into what stands still, what moves,
where it glows, where a player reaches its terminal, how it breaks and where conveyors join it. No Blender in here."""
import math
from dataclasses import dataclass
import numpy as np
from far_picture import FarPicture
from kit import HOLO, RING, STATUS, VORTEX, Cast
from light_places import LENS, SMALL, PANEL, WAVE, RING as RING_PLACE, place
from kit import _S as SHEET

LIGHT = "VesperLight"        # everything that glows in the colour of the state is one material (surfaces.py)


@dataclass(frozen=True)
class Port:
    """A conveyor port of the game: name of its dummy, small or large, the side it looks to, the middle of it on that side."""
    name: str
    size: str
    side: str
    at: tuple


class DriveModel:
    def __init__(self, name, size, still, turning, speeds, lens, pieces, ports, mounts):
        """still, and per moving part turning[name]: level -> solids. speeds[name]: (axis, degrees a second). lens: (radius of the glass, z of the glass).
        mounts: the sides other blocks can hang on to."""
        self.name, self.size, self.speeds, self.lens, self.pieces, self.ports, self.mounts = name, size, speeds, lens, pieces, ports, mounts
        self._still, self._turning = still, turning

    LEVELS = 5

    def solids(self, level):
        """What stands still, at levels 0 to 3; the last is a box with a picture of the drive on every side."""
        if level == self.LEVELS - 1:
            return self.far().box()
        return self._sections([self._lit(s) for s in self._still(level) if s.material != HOLO])

    def moving(self): return list(self._turning)
    def part(self, name, level): return [self._lit(s) for s in self._turning[name](level)]

    def resting(self, level):
        """The moving parts where they stand while the drive is off or broken."""
        return [s.of_piece(piece) for name, piece in zip(self._turning, self.pieces.moved) for s in self.part(name, min(level, 1))] if level < 3 else []

    def port_place(self, port):
        """The middle of a port on its side, seen from the drive's middle."""
        way = "xyz".index(port.side[1]); at = list(port.at); at.insert(way, (1 if port.side[0] == "+" else -1) * self.size[way] / 2); return at

    def far(self): return FarPicture(self.name, self.size, lambda: self._still(2) + self.resting(1))

    def terminals(self):
        """Where a player can use each display: a box from a little behind it to just outside the block."""
        out = {}
        for s in self.solids(0):
            if s.section:
                low, high = (np.array(v) for v in out.get(s.section, (s.verts.min(0), s.verts.max(0)))); out[s.section] = (np.minimum(low, s.verts.min(0)), np.maximum(high, s.verts.max(0)))
        places = {}
        for name, (low, high) in out.items():
            size, at = high - low, (low + high) / 2; flat = int(np.argmin(size)); size[flat] = .2; at[flat] = math.copysign(self.size[flat] / 2 + .055 - .1, at[flat])
            places[name] = {"at": [round(float(v), 4) for v in at], "size": [round(float(v), 3) for v in size]}
        return places

    # ------------------------------------------------ what glows
    def _lit(self, s):
        """Lens, light rings and displays get their place on the light sheet."""
        mats = getattr(s, "mats", None) or [s.material] * len(s.faces)
        if not {VORTEX, RING, STATUS} & set(mats):
            return s
        uv = [None] * len(s.faces) if not s.uv else list(s.uv); new = list(mats)
        reach = self._reach(s, mats) if VORTEX in mats else 1
        for i, (f, m) in enumerate(zip(s.faces, mats)):
            if m == VORTEX:
                uv[i] = tuple(place(LENS, *self._from_front(s.verts[c], reach)) for c in f)
            elif m == RING:
                uv[i] = self._ring(s, f)
            elif m == STATUS:
                uv[i] = tuple(self._display(*at) for at in uv[i])
            new[i] = LIGHT if m in (VORTEX, RING, STATUS) else m
        out = Cast(s.verts, s.faces, new, s.kind, uv, s.section, s.piece); out.display = s.material == STATUS; return out

    @staticmethod
    def _from_front(corner, radius):
        """Upright for whoever stands before the drive and looks at it: their right is its -x."""
        return -corner[0] / radius, corner[1] / radius

    @staticmethod
    def _reach(s, mats):
        """How wide the mirror is by its own picture, whichever way that was laid on it: from the middle to where it ends."""
        return max(math.hypot(*s.verts[c][:2]) / max(math.hypot(*at), 1e-9) for f, m, uv in zip(s.faces, mats, s.uv or []) if m == VORTEX for c, at in zip(f, uv) if math.hypot(*at) > .5)

    def _ring(self, s, face):
        """The ring round the lens is a gauge, each corner at its own angle; any other is a lamp that takes its turn along the drive."""
        radius, z = self.lens
        if abs(s.middle()[2] - z) < radius * .5 and np.hypot(*s.middle()[:2]) < .01:
            return tuple(place(RING_PLACE, *self._from_front(s.verts[i], radius / .9)) for i in face)
        along = s.middle()[2] / self.size[2]          # -.5 at the lens, .5 at the back
        return tuple(place(WAVE, 1.6 * along, 0) for _ in face)

    @staticmethod
    def _display(u, v):
        x, y, w, h = SHEET["places"]["status"]; Z = SHEET["size"]; at = ((u * Z - x) / w, ((1 - v) * Z - y) / h)
        if all(-.01 <= c <= 1.01 for c in at):
            return place(SMALL, at[0] * 2 - 1, 1 - at[1] * 2)
        x, y, w, h = SHEET["places"]["panel"]; at = ((u * Z - x) / w, ((1 - v) * Z - y) / h)
        return place(PANEL, at[0] * 2 - 1, 1 - at[1] * 2)

    def _sections(self, solids):
        """Each display is a terminal: numbered from the front, the left one first."""
        displays = []          # each a list of its parts, which lie next to one another
        for s in sorted((s for s in solids if getattr(s, "display", False)), key=lambda s: (round(s.middle()[2], 2), s.middle()[0])):
            near = next((d for d in displays if np.linalg.norm(d[-1].middle() - s.middle()) < .2), None)
            near.append(s) if near else displays.append([s])
        for i, parts in enumerate(displays):
            for s in parts:
                s.section = "Terminal_%02d" % (i + 1)
        return solids
