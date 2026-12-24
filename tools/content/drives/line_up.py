"""Our drives, each with what the game has to know about it. The looks are in performance.py and the like."""
import performance
from drive_model import DriveModel, Port
from kit import COPPER, RING, moved, on
from performance import inwards, bare, turned
from piece_layout import PieceLayout


def performance_drive():
    """Vesper S-500. The coil drum turns; the lamps in the three sockets are lit by the shader, one after another."""
    def still(level):
        lamps = [s for z in performance.SOCKETS for s in on("+y", [bare(turned([(.0735, .588), (.0825, .588), (.0825, .5955), (.0735, .5955)], RING, 0, steps=24, kind="Hide"), lambda m, n: n[2] < .5 and not inwards(m, n))], (0, 0, z))]
        return performance.WHOLE(level) + (lamps if level < 2 else [])

    def drum(level):
        return performance.coil_drum(level) if level < 2 else [turned([(0, -.205), (.456, -.205), (.456, .055), (0, .055)], COPPER, steps=8)]

    z, r = performance.SIZE[2] / 2, .46 * .7
    return DriveModel("Performance", performance.SIZE, still, {"Drum": drum}, speeds={"Drum": ((0, 0, 1), 45)},
                      lens=(performance.K, performance.LENS_Z), ports=[Port("ConveyorBack01", "small", "+z", (0, 0))], mounts=("Right", "Left", "Up", "Down", "Backward"),
                      pieces=PieceLayout(performance.SIZE, planes=((0.0,), (), (-.35, .45)), rounds=((.56, -z, .98), (.62, .98, z)),
                                         moving=(((-r, r), (-r, r), (-.205, .055)),), critical=("Fracture_07",)))


DRIVES = (performance_drive,)
