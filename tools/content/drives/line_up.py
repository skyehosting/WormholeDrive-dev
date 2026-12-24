"""Our drives, each with what the game has to know about it. The looks are in performance.py and the like."""
import functools
import industrial
import military
import military_moving as warship
import performance
import prototech
from drive_model import DriveModel, Lens, Port
from kit import COPPER, RING, moved, on
from moving_part import MovingPart, Place, sliding, turning
from performance import inwards, bare, turned
from proto_ends import EYE, Core, Eye
from piece_layout import PieceLayout, Round
from proto_shapes import MARKS, PLATE, RIM


def performance_drive():
    """Vesper S-500. The coil drum turns; the lamps in the three sockets are lit by the shader, one after another."""
    def still(level):
        lamps = [s for z in performance.SOCKETS for s in on("+y", [bare(turned([(.0735, .588), (.0825, .588), (.0825, .5955), (.0735, .5955)], RING, 0, steps=24, kind="Hide"), lambda m, n: n[2] < .5 and not inwards(m, n))], (0, 0, z))]
        return performance.WHOLE(level) + (lamps if level < 2 else [])

    def drum(level):
        return performance.coil_drum(level) if level < 2 else [turned([(0, -.205), (.456, -.205), (.456, .055), (0, .055)], COPPER, steps=8)]

    z, r = performance.SIZE[2] / 2, .46 * .7
    return DriveModel("Performance", performance.SIZE, still, (MovingPart("Drum", drum, turning((0, 0, 1), 45)),),
                      lens=Lens(performance.K, performance.LENS_Z), ports=[Port("ConveyorBack01", "small", "+z", (0, 0))], mounts=("Right", "Left", "Up", "Down", "Backward"),
                      pieces=PieceLayout(performance.SIZE, planes=((0.0,), (), (-.35, .45)), rounds=(Round(.56, -z, .98), Round(.62, .98, z)),
                                         moving={"Drum": ((-r, r), (-r, r), (-.205, .055))}, critical=("Fracture_07",)))


def industrial_drive():
    """Karrow M-1250. Two coil drums turn against each other, three pumps go up and down, a fan blows out of each exhaust."""
    ax, r, z = industrial.AX, .57, industrial.SIZE[2] / 2; fans = [Place(s * (ax + industrial.FAN_U)) for s in (-1, 1)]; drum = lambda x: ((x - r, x + r), (-r, r), industrial.DRUM); pumps = industrial.PUMPS
    return DriveModel("Industrial", industrial.SIZE, industrial.WHOLE, (
                          MovingPart("DrumLeft", industrial.coil_drum, turning((0, 0, 1), 45), (Place(-ax),)), MovingPart("DrumRight", "DrumLeft", turning((0, 0, 1), -45), (Place(ax),)),
                          MovingPart("Pump", industrial.crosshead, sliding((0, industrial.STROKE, 0), .07), tuple(Place(z=p) for p in pumps)),
                          MovingPart("FanLeft", industrial.fan, turning((0, 0, 1), 180), (fans[0],), piece="Fans"), MovingPart("FanRight", "FanLeft", turning((0, 0, 1), 180), (fans[1],), piece="Fans")),
                      lens=Lens(.75, -industrial.LENS_Z, -ax), ports=[Port("ConveyorBack01", "large", "+z", (0, 0))], mounts=("Right", "Left", "Up", "Down", "Backward"),
                      pieces=PieceLayout(industrial.SIZE, planes=((0.0,), (), (-.95, .95)), rounds=(*(Round(1.08, a, b, (s * ax, 0)) for s in (-1, 1) for a, b in ((-z, -.62), (-.62, z))), Round(1.3, 2.2, z)),
                                         moving={"DrumLeft": drum(-ax), "DrumRight": drum(ax), "Pump": ((-.14, .14), (.72, 1.09), (pumps[0] - .14, pumps[-1] + .14)), "Fans": ((fans[0].x - .3, fans[1].x + .3), (-.3, .3), (2.1, 2.35))}, critical=("Fracture_07",)))


def military_drive():
    """Halberd H-2000. Five coil rings slide and turn round the needle, neighbours opposite ways; twelve blast blades shut and open as its state changes; twin fans."""
    def rings(name, look, way, places, piece):
        """A carriage with its rotor. look: names of the parts that have the same models, where they are not its own."""
        carriage, rotor = look or (lambda level: warship.CoilRing("Small", level).carriage(), None); size = name.rstrip("12")
        return MovingPart(name, carriage, sliding((0, 0, way * warship.SLIDE), .08), tuple(Place(z=z) for z in places), (0, 0, -way * warship.SLIDE / 2),
                          MovingPart(name + "Rotor", rotor or (lambda level: warship.CoilRing(size[4:], level).rotor()), turning((0, 0, 1), way * 15)), piece)

    a, b, c, d, e = military.STATIONS; carriage = "RingSmall1"; g = 1.62; fan = warship.FAN_R; (left, high), (right, _) = military.FANS
    moving = (rings("RingSmall1", None, 1, (a,), "Front"), rings("RingMedium1", (carriage, None), -1, (b,), "Front"), rings("RingLarge", (carriage, None), 1, (c,), "Middle"),
              rings("RingMedium2", (carriage, "RingMedium1Rotor"), -1, (d,), "Rear"), rings("RingSmall2", (carriage, "RingSmall1Rotor"), 1, (e,), "Rear"),
              *(MovingPart("Blade" + "ABCD"[tone], functools.partial(warship.blade, tone), places=tuple(Place(*at) for at in warship.blade_places(tone)), piece="Blades") for tone in range(4)),
              MovingPart("FanLeft", functools.partial(warship.fan_rotor, fan), turning((0, 0, 1), 120), (Place(left, high, 3.44),), piece="Fans"),
              MovingPart("FanRight", "FanLeft", turning((0, 0, 1), -120), (Place(right, high, 3.44),), piece="Fans"))
    return DriveModel("Military", military.SIZE, military.WHOLE, moving, lens=Lens(military.LENS_R, -military.LENS_N),
                      ports=[Port("ConveyorBack01", "large", "+z", (0, 0)), Port("ConveyorRight01", "large", "+x", (0, 0))], mounts=("Right", "Left", "Up", "Down", "Backward"),
                      pieces=PieceLayout(military.SIZE, planes=((0.0,), (), (-1.25, 1.25)), rounds=(Round(2.35, -3.75, -2.75), Round(1.9, 2.79, 3.75), Round(.80, -2.75, 2.79)),
                                         moving={"Front": ((-g, g), (-g, g), (a - .46, b + .46)), "Middle": ((-g, g), (-g, g), (c - .46, c + .46)), "Rear": ((-g, g), (-g, g), (d - .46, e + .46)),
                                                 "Blades": ((-2, 2), (-2, 2), (-3.32, -3.16)), "Fans": ((left - fan, right + fan), (high - fan, high + fan), (3.22, 3.44))}, critical=("Fracture_09",)))


def prototech_military_drive(black=False):
    """Prototech P-3000, white or black. The plugin opens and shuts its plates of armour; two drums turn against each other in its core, and a ring round its eye."""
    def armour(name, stand):
        """Plates of one model, each at its places: its own, and for some the same on the other side."""
        own = [Place(*map(float, p.pin), p.turned) for p, _ in stand]
        return MovingPart(name, stand[0][0].own, None, tuple(at for at, (_, twice) in zip(own, stand) for at in ((at, at.other_side()) if twice else (at,))), way=stand[0][0].way)

    (front, rear), drum, half, eye = Core.ROTORS, lambda level: Core(level).rotor(), Core.HALF, 1.43
    moving = (MovingPart("DrumFront", drum, turning((0, 0, 1), 22.5), (Place(z=front),), piece="Drums"), MovingPart("DrumRear", "DrumFront", turning((0, 0, 1), -22.5), (Place(z=rear),), piece="Drums"),
              MovingPart("EyeRing", lambda level: Eye(level).rotor(), turning((0, 0, 1), 22.5)), *(armour(name, stand) for name, stand in prototech.plates().items()))
    return DriveModel("PrototechMilitary" + ("Black" if black else ""), prototech.SIZE, prototech.WHOLE, moving, lens=Lens(EYE, Eye.FACE), ports=[Port("ConveyorBack01", "large", "+z", (0, 0))],
                      mounts=("Right", "Left", "Up", "Down", "Backward"), cost="PrototechMilitary", wears={m: m + "Black" for m in (PLATE, RIM, MARKS)} if black else None,
                      pieces=PieceLayout(prototech.SIZE, planes=((0.0,), (), (-3.2, 0.0, 3.2)), rounds=(Round(1.75, -5, -4.35), Round(1.65, 4.3, 5), Round(1.72, -3.1, 3.1)),
                                         moving={"Drums": ((-1.55, 1.55), (-1.55, 1.55), (front - half, rear + half)), "EyeRing": ((-eye, eye), (-eye, eye), (-4.77, -4.55))}, critical=("Fracture_11",)))


DRIVES = (performance_drive, industrial_drive, military_drive, prototech_military_drive, functools.partial(prototech_military_drive, black=True))
