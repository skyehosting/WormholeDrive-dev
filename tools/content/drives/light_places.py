"""Where what lies on the sheet of lights (light_sheet.py), in pixels. The shader has the same numbers (Shaders/Wormhole/DriveLight.hlsl):
it draws the lens into the depth, the range that is set and the charge."""
SIZE = 1024                                                                       # pixels, both ways
PANEL, SMALL, LENS, RING = (0, 0, 768), (768, 0, 256), (768, 256, 256), (768, 512, 256)   # left, top, side
FIGURES, FIGURE, KM = (0, 768), (64, 112), (0, 880, 144)                          # the first one's corner, the size of each; under them KM: corner, width
WAVE = (768, 768, 256)                                                            # lit too: lamps that light up one after another, by their place from left to right
BAR = (256, 888, 128)                                                             # how bright a bar of light is across its width, from left to right
LEDS, GAP, EDGE = 40, .26, .93                                                    # of the lens: lights in a ring, way from one ring to the next and place of the ring, in its radii


def place(box, x, y):
    """A spot on the sheet as a model's corners name it; x, y from -1 to 1 over the box, y upwards."""
    left, top, side = box
    return ((left + side * (.5 + .5 * x)) / SIZE, 1 - (top + side * (.5 - .5 * y)) / SIZE)
