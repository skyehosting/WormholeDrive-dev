using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

/// <summary>
/// The players' GPS entries are theirs: the plugin neither makes, changes nor reads any. So nothing in the finished file may name the
/// place where the game keeps them.
/// </summary>
static class GpsStore
{
    private static readonly string[] Theirs = { "GPSMarkersData", "GPSMarkersServerData" };

    /// <returns>How many of its types a file names.</returns>
    public static int Named(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        MetadataReader inside = pe.GetMetadataReader();
        return inside.TypeReferences.Select(t => inside.GetString(inside.GetTypeReference(t).Name)).Count(Theirs.Contains);
    }

    /// <param name="game">The game's folder: its own player half does name them, which shows that this check still finds what it looks for.</param>
    public static int Check(string game, string plugin)
    {
        int ours = Named(plugin), games = Named(Path.Combine(game, "Game2.Client.dll"));
        Console.WriteLine($"GPS|the plugin names {ours} of the types that hold the players' GPS entries (the game's own half {games})");
        if (ours == 0 && games > 0)
            return 0;
        Console.WriteLine(ours > 0 ? "FAIL|the plugin touches the players' own GPS entries" : "FAIL|the game keeps GPS entries under another name now: look it up in GpsStore.cs");
        return 1;
    }
}
