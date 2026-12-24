"""Which breaking piece every part of a drive belongs to, and the plain bodies the pieces are for the game's physics."""
import itertools
import numpy as np


class PieceLayout:
    """The outside is cut along planes into pieces of its own; round parts near the axis (the barrel, a port) break off as a whole.

    planes: per axis (x, y, z) where the outside is cut. rounds: (radius, z from, z to), each a piece. moving: a box (per axis from,
    to) for each part that moves. Numbers run on from 01: the outside first, then the rounds, then the moving parts.
    critical: the pieces without which the drive is lost."""

    def __init__(self, size, planes, rounds, moving=(), critical=()):
        self.half, self.planes, self.rounds, self.moving, self.critical = np.array(size, float) / 2, planes, rounds, moving, critical
        self._cells = list(itertools.product(*[range(len(p) + 1) for p in planes])); outside, inside = len(self._cells), len(self._cells) + len(rounds)
        self.names = ["Fracture_%02d" % (i + 1) for i in range(inside + len(moving))]
        self.outside, self.round, self.moved = self.names[:outside], self.names[outside:inside], self.names[inside:]

    def round_of(self, solid):
        far, z = np.hypot(solid.verts[:, 0], solid.verts[:, 1]).max(), solid.middle()[2]
        return next((n for n, (radius, z0, z1) in zip(self.round, self.rounds) if far <= radius and z0 <= z <= z1), None)

    def outside_of(self, point):
        return self.outside[self._cells.index(tuple(sum(p > at for at in planes) for p, planes in zip(point, self.planes)))]

    def piece_at(self, point):
        far = np.hypot(point[0], point[1])
        return next((n for n, (radius, z0, z1) in zip(self.round, self.rounds) if far <= radius and z0 <= point[2] <= z1), None) or self.outside_of(point)

    def whole(self): return self._box([(-h, h) for h in self.half])

    def crossed(self, solid, least=0.02):
        """The cuts that go through a solid: (axis, place)."""
        low, high = solid.verts.min(0), solid.verts.max(0)
        return [(axis, at) for axis, planes in enumerate(self.planes) for at in planes if low[axis] < at - least and high[axis] > at + least]

    def bodies(self):
        """(name, corners) of every piece, in the order the game is to look for one in: what is found first owns a mount face."""
        ends = [(-h, *p, h) for h, p in zip(self.half, self.planes)]
        out = [(n, self._box([(e[i], e[i + 1]) for e, i in zip(ends, cell)])) for n, cell in zip(self.outside, self._cells)]
        inner = [(n, self._box([(-r * .8, r * .8)] * 2 + [(z0, min(z1, self.half[2]))])) for n, (r, z0, z1) in zip(self.round, self.rounds)]
        return inner[::-1] + out + [(n, self._box(box)) for n, box in zip(self.moved, self.moving)]

    @staticmethod
    def _box(ends): return [tuple(c) for c in itertools.product(*ends)]

    def mount_helpers(self, sides, margin=0.01):
        """Thin boxes just under the sides other blocks can hang on to."""
        way = {"Right": (0, 1), "Left": (0, -1), "Up": (1, 1), "Down": (1, -1), "Backward": (2, 1), "Forward": (2, -1)}; out = []
        for i, side in enumerate(sides):
            axis, sign = way[side]; ends = [(-h + margin, h - margin) for h in self.half]
            ends[axis] = tuple(sorted((sign * self.half[axis], sign * (self.half[axis] - .06)))); out.append((f"mountpoints_{side}_{i}", self._box(ends)))
        return out
