"""What the plugin has to know of our drives' models, written for it while the content is made: how each plate of armour opens (proto_armour.py: Scale.way),
by the number of its model (Rules/PlateTable.cs), and the colour in which each drive looks as designed (paint_layer.py; Rules/ShipColours.cs)."""
import os


def write_plates(path, drives):
    """drives: name -> {number of the model: (name, (swing, lift, slide, turn), and with it when it begins to slide if not with the others)}."""
    lines = ["namespace WormholeDrive.Rules;", "", "/// <summary>How each plate of a Prototech drive opens, by its model. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class PlateTable", "{", "    public static readonly IReadOnlyDictionary<Guid, PlateWay> Ways = new Dictionary<Guid, PlateWay>", "    {"]
    for drive, plates in drives.items():
        lines += ["        // " + drive] * bool(plates)
        lines += [f'        [new("{model}")] = new({", ".join(f"{v + 0:g}" for v in way)}), // {name}' for model, (name, way) in plates.items()]
    _write(path, lines)


def write_colours(path, drives):
    """drives: name -> hue, saturation, brightness."""
    lines = ["using Keen.VRage.Library.Mathematics;", "", "namespace WormholeDrive.Rules;", "",
             "/// <summary>The colour each drive comes in, as the game's palette has them: with it, it looks as designed. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>",
             "public static class ShipColours", "{", "    public static readonly IReadOnlyDictionary<DriveSize, ColorHSV> Own = new Dictionary<DriveSize, ColorHSV>", "    {"]
    _write(path, lines + [f"        [DriveSize.{drive}] = new({', '.join(f'{v:g}f' for v in colour)}, 1f)," for drive, colour in drives.items()])


def _write(path, lines):
    """Only if it says something else than before."""
    text = "\n".join(lines + ["    };", "}", ""])
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            if f.read() == text:
                return
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
