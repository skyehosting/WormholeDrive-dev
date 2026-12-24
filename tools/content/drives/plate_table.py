"""Tells the plugin how each plate of armour opens (proto_armour.py: Scale.way), by the number of its model: Rules/PlateTable.cs."""


def write_plates(path, drives):
    """drives: name -> {number of the model: (name, (swing, lift, slide, turn))}."""
    lines = ["namespace WormholeDrive.Rules;", "", "/// <summary>How each plate of a Prototech drive opens, by its model. Written by tools/content/drives/plate_table.py while the content is made: not by hand.</summary>",
             "public static class PlateTable", "{", "    public static readonly IReadOnlyDictionary<Guid, PlateWay> Ways = new Dictionary<Guid, PlateWay>", "    {"]
    for drive, plates in drives.items():
        lines += ["        // " + drive] * bool(plates)
        lines += [f'        [new("{model}")] = new({", ".join(f"{v + 0:g}" for v in way)}), // {name}' for model, (name, way) in plates.items()]
    text = "\n".join(lines + ["    };", "}", ""])
    with open(path, encoding="utf-8") as f:
        if f.read() == text:
            return
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
