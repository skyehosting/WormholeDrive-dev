using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

/// <summary>
/// The players' GPS entries are theirs: the plugin neither makes, changes nor removes any. One class may look at them, to offer a player
/// their own as goals (<see cref="Reader"/>). Nothing else in the finished file may so much as name the place where the game keeps them,
/// and of everything that one does there each instruction has to be on a short list of things that only read.
/// </summary>
static class GpsStore
{
    /// <summary>The only class that may.</summary>
    public const string Reader = "OwnGps";

    // (The two lists of the game, whole words: by name also in a text, where something could be looked up by it.)
    private static readonly Regex Store = new(@"\bGPSMarkers(Server)?Data\b");
    // Whatever has to do with an entry, or a list of them.
    private static readonly Regex Entry = new(@"\bGPSMarker(s(Server)?Data)?\b");
    // What reads: an entry's name, place and kind, the list itself, and going through it from one to the next.
    private static readonly Regex Reads = new(@"::GPSMarkers(Server)?Data\.get_GPSMarkers\(|::GPSMarker\.get_(Name|Position|Hidden|Identifier|GPSMarkerType)\(|\.GetPerPlayerData<[\w.:]*GPSMarkersServerData>\(|\.GetEnumerator\(\)|\.get_Current\(\)|\.MoveNext\(\)");

    /// <returns>How many of its types a file names.</returns>
    public static int Named(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        MetadataReader inside = pe.GetMetadataReader();
        return inside.TypeReferences.Select(t => inside.GetString(inside.GetTypeReference(t).Name)).Count(Store.IsMatch);
    }

    /// <summary>All that a file does with the players' GPS entries and may not, in words.</summary>
    public static List<string> Wrongs(string plugin)
    {
        var wrongs = new List<string>();
        using var file = new ProgramFile(plugin);
        using var none = new ProgramFiles(Path.GetTempPath()); // (what the game does inside isn't asked here)
        MetadataReader data = file.Data;
        foreach (TypeDefinitionHandle handle in data.TypeDefinitions)
        {
            TypeDefinition type = data.GetTypeDefinition(handle);
            string name = Names.Full(Names.Of(data, handle));
            bool reader = IsReader(data, handle);
            foreach (FieldDefinitionHandle field in type.GetFields())
                if ((reader ? Entry : Store).IsMatch(Names.Of(data, field)))
                    wrongs.Add($"{name} keeps {Names.Full(Names.Of(data, field))}");
            foreach (MethodDefinitionHandle method in type.GetMethods())
            {
                string called = Names.Full(Names.Of(data, method));
                if ((reader ? Entry : Store).IsMatch(called))
                    wrongs.Add($"{called} hands them on");
                var steps = new List<Step>();
                new MethodCode(none, file, method, (_, _) => { }).AddTo(steps);
                wrongs.AddRange(steps.Where(s => reader ? !Allowed(s) : Store.IsMatch(s.With)).Select(s => $"{called}: {Names.Full(s.Text)}"));
            }
        }
        return wrongs;
    }

    /// <summary>In the one class: whether an instruction leaves everything as it is.</summary>
    private static bool Allowed(Step step) => !Entry.IsMatch(step.With) || step.Does switch
    {
        "call" or "callvirt" => Reads.IsMatch(step.With),
        "ldloc" or "stloc" or "ldloca" or "castclass" or "isinst" or "constrained." => true, // (it has it in its hand)
        _ => false,
    };

    /// <summary>The class itself, and what the compiler makes out of it.</summary>
    private static bool IsReader(MetadataReader data, TypeDefinitionHandle handle)
    {
        TypeDefinition type = data.GetTypeDefinition(handle);
        TypeDefinitionHandle outer = type.GetDeclaringType();
        return outer.IsNil ? data.GetString(type.Name) == Reader : IsReader(data, outer);
    }

    /// <param name="game">The game's folder: its own player half does name them, which shows that this check still finds what it looks for.</param>
    public static int Check(string game, string plugin)
    {
        int games = Named(Path.Combine(game, "Game2.Client.dll"));
        List<string> wrongs = Wrongs(plugin);
        Console.WriteLine($"GPS|the players' GPS entries: {wrongs.Count} things done with them beside {Reader} reading them (named {Named(plugin)} times; the game's own half {games})");
        foreach (string wrong in wrongs)
            Console.WriteLine($"FAIL|the players' own GPS entries: {wrong}");
        if (games == 0)
            Console.WriteLine("FAIL|the game keeps GPS entries under another name now: look it up in GpsStore.cs");
        return wrongs.Count + (games == 0 ? 1 : 0);
    }
}
