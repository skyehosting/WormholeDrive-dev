using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WormholeDrive.Rules;

/// <summary>
/// Settings of config.json that have another place or another name now. Until 0.9.9 the numbers of the large and the small ship drive stood
/// among the rules, and one travel time held for every trip; since then each drive has a section of its own. What somebody had set is
/// carried over. What was left as the mod came with it isn't: there the drives' new numbers count.
/// </summary>
public static class MovedSettings
{
    /// <param name="AsItCame">What it was by default in any version there has been: a file that says so was never touched.</param>
    /// <param name="Now">Where it stands now: "Setting" or "Section.Setting".</param>
    /// <param name="Turned">What becomes of the number on its way there; null: nothing.</param>
    private sealed record Move(string Was, double[] AsItCame, string Now, Func<double, double>? Turned = null);

    /// <summary>A server that had set its own travel time keeps it for its gates and for an Industrial drive, and the others lie round that as they were made to.</summary>
    private static readonly double Usual = new IndustrialRules().SecondsPer1000Km;

    private static readonly Move[] All =
    [
        new("ShipMaxKm", [2000], "MilitaryDrive.MaxKm"),
        new("ChargeMW", [20], "MilitaryDrive.ChargeMW"),
        new("CapacitorMWh", [4], "MilitaryDrive.CapacitorMWh"),
        new("SmallMaxKm", [500], "PerformanceDrive.MaxKm"),
        new("SmallMaxShipMetres", [40], "PerformanceDrive.MaxShipMetres"),
        new("SmallChargeMW", [5], "PerformanceDrive.ChargeMW"),
        new("SmallCapacitorMWh", [0.75], "PerformanceDrive.CapacitorMWh"),
        new("SmallPowerFactor", [0.6], "PerformanceDrive.PowerFactor"),
        new("SmallHeatFactor", [1.1, 1.5], "PerformanceDrive.HeatFactor"),
        // (It held for every drive there was.)
        new("CoolingPerSecond", [10], "MilitaryDrive.CoolingPerSecond"),
        new("CoolingPerSecond", [10], "PerformanceDrive.CoolingPerSecond"),
        new("CoolingPerSecond", [10], "StationCoolingPerSecond"),
        new("SecondsPer1000Km", [10], "TravelTime", seconds => Math.Round(Math.Clamp(seconds, 0.1, 3600) / Usual, 6)),
        new("SecondsPer1000Km", [10], "GateSecondsPer1000Km", _ => Usual),
    ];

    /// <summary>The names that are gone.</summary>
    public static IEnumerable<string> Gone => All.Select(m => m.Was).Distinct();

    /// <summary>
    /// The text of a settings file with everything where it stands now. A number somebody has set in the new place already stays, whatever the old one says.
    /// </summary>
    /// <param name="told">What went where, for the log; empty if there was nothing to move. The text is as it was then, and also if it can't be read.</param>
    public static string Carry(string json, out string told)
    {
        told = "";
        if (Read(json) is not { } file || !Gone.Any(file.ContainsKey))
            return json;
        JsonObject made = JsonSerializer.SerializeToNode(new WormholeConfig(), WormholeConfig.FileFormat)!.AsObject();
        var said = new List<string>();
        foreach (IGrouping<string, Move> old in All.GroupBy(m => m.Was))
        {
            if (Number(file[old.Key]) is { } value && !Same(value, old.First().AsItCame))
                foreach (Move move in old)
                    if (Put(file, made, move.Now, move.Turned?.Invoke(value) ?? value) is { } written)
                        said.Add($"{old.Key} {Text(value)} is {move.Now} {written} now");
            if (file[old.Key] is { } odd && Number(odd) == null)
                said.Add($"{old.Key} was no number and is left out");
            file.Remove(old.Key);
        }
        told = said.Count > 0 ? $"Each drive has its own settings now. Carried over: {string.Join(", ", said)}." : "Each drive has its own settings now. None of the old ones had been changed, so the new drives' numbers count.";
        return file.ToJsonString(WormholeConfig.FileFormat);
    }

    /// <summary>The file by its names, however they are written; one written twice counts as it stands last, as everywhere. Null if it can't be read.</summary>
    private static JsonObject? Read(string json)
    {
        try
        {
            using JsonDocument text = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return text.RootElement.ValueKind == JsonValueKind.Object ? Lenient(text.RootElement) : null;
        }
        catch (JsonException)
        {
            return null; // (whoever reads the settings out of it says what is wrong with it)
        }
    }

    private static JsonObject Lenient(JsonElement from)
    {
        var all = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach (JsonProperty p in from.EnumerateObject())
            all[p.Name] = p.Value.ValueKind == JsonValueKind.Object ? Lenient(p.Value) : JsonNode.Parse(p.Value.GetRawText());
        return all;
    }

    /// <summary>Puts a number in its place, if nobody has set another there. What was written, or null.</summary>
    private static string? Put(JsonObject file, JsonObject made, string place, double value)
    {
        string[] steps = place.Split('.');
        foreach (string section in steps[..^1])
        {
            if (file[section] is not JsonObject)
                file[section] = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
            (file, made) = (file[section]!.AsObject(), made[section]!.AsObject());
        }
        if (file.ContainsKey(steps[^1]) && !(Number(file[steps[^1]]) is { } there && Same(there, [Number(made[steps[^1]])!.Value])))
            return null;
        file[steps[^1]] = value;
        return Text(value);
    }

    private static double? Number(JsonNode? value) => value is JsonValue one && one.GetValueKind() == JsonValueKind.Number ? one.Deserialize<double>() : null;

    private static bool Same(double value, double[] any) => any.Any(a => Math.Abs(a - value) < 1e-9);

    private static string Text(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
