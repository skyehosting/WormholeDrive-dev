"""A part of a drive that moves by itself while the drive works, most of them by the game's own hand."""
from dataclasses import dataclass


def turning(axis, speed):
    """Round and round, degrees a second; less than nought: the other way (which the game wants to be told by the axis)."""
    return "InfiniteRotationAnimation", {"RotationAxis": {k: v if speed > 0 or not v else -v for k, v in zip("XYZ", axis)}, "AngularSpeed": abs(speed), "AngularSpeedup": 15, "AngularSlowdown": 10, "VariableAngularInterpolatedSpeed": 360}


def sliding(way, speed):
    """There and back along way (x, y, z in metres), metres a second. Each starts somewhere else on its way."""
    far = sum(w * w for w in way) ** .5
    return "InfiniteTranslationAnimation", {"Velocity": {k: w / far * speed for k, w in zip("XYZ", way)}, "Distance": far, "Speedup": speed, "Slowdown": speed}


@dataclass(frozen=True)
class Place:
    """Where a part's zero is, from the drive's middle in metres; turned: degrees round the line from front to back."""
    x: float = 0
    y: float = 0
    z: float = 0
    turned: float = 0

    @property
    def at(self): return self.x, self.y, self.z


@dataclass(frozen=True)
class MovingPart:
    """One thing that moves, at each of its places.

    solids: level -> its solids round its own zero, or the name of another part it looks like. movement: turning(...) or
    sliding(...); None: the plugin moves it, with the drive's state (Game/Client/BlastBlades.cs). begins: how far from its place
    the game sets it off. rider: a MovingPart that is carried along. piece: which of the PieceLayout's it breaks off with."""
    name: str
    solids: object
    movement: tuple = None
    places: tuple = (Place(),)
    begins: tuple = (0, 0, 0)
    rider: object = None
    piece: str = None

    @property
    def model(self): return self.solids if isinstance(self.solids, str) else self.name

    @property
    def breaks_with(self): return self.piece or self.name

    def with_riders(self): return [self] + (self.rider.with_riders() if self.rider else [])
