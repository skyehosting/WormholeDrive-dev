using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

/// <summary>The players' GPS entries are only read, and by one class: what the check says to a plugin that does otherwise.</summary>
public sealed class GpsStoreTests : IDisposable
{
    private const string Game = """
        namespace Game;
        public class GPSMarker { public string Name { get; set; } public bool Hidden { get; set; } public string Identifier; }
        public class GPSMarkersData { public System.Collections.Generic.List<GPSMarker> GPSMarkers { get; } = new(); }
        public class GPSMarkersServerData : GPSMarkersData { }
        public class Kept { public T GetPerPlayerData<T>(int player) where T : new() => new T(); }
        """;
    private const string Good = """
        using System.Collections.Generic;
        using Game;
        class OwnGps
        {
            public List<string> Read(Kept kept)
            {
                var names = new List<string>();
                foreach (GPSMarker entry in kept.GetPerPlayerData<GPSMarkersServerData>(1).GPSMarkers)
                    if (!entry.Hidden)
                        names.Add(entry.Name);
                return names;
            }
        }
        class Other { }
        """;

    private static readonly MetadataReference[] DotNet =
        [.. new[] { "System.Private.CoreLib", "System.Runtime", "System.Collections" }.Select(n => MetadataReference.CreateFromFile(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, n + ".dll")))];
    private readonly string _folder = Directory.CreateTempSubdirectory("wormhole-gps-").FullName;

    private List<string> Wrongs(string plugin)
    {
        string game = Compile("Game", Game, DotNet);
        return GpsStore.Wrongs(Compile("Plugin", plugin, [.. DotNet, MetadataReference.CreateFromFile(game)]));
    }

    private string Compile(string name, string source, MetadataReference[] with)
    {
        string to = Path.Combine(_folder, name + ".dll");
        var made = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)], with, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release)).Emit(to);
        Assert.True(made.Success, string.Join("\n", made.Diagnostics));
        return to;
    }

    [Fact]
    public void Reading_in_the_one_class_is_all_right() => Assert.Empty(Wrongs(Good));

    [Theory]
    [InlineData("changes one", "names.Add(entry.Name);", "entry.Name = \"x\";")]
    [InlineData("switches one off", "names.Add(entry.Name);", "entry.Hidden = true;")]
    [InlineData("writes a field of one", "names.Add(entry.Name);", "entry.Identifier = \"x\";")]
    [InlineData("makes one", "return names;", "kept.GetPerPlayerData<GPSMarkersServerData>(1).GPSMarkers.Add(new GPSMarker()); return names;")]
    [InlineData("removes them all", "return names;", "kept.GetPerPlayerData<GPSMarkersServerData>(1).GPSMarkers.Clear(); return names;")]
    [InlineData("puts them in order", "return names;", "kept.GetPerPlayerData<GPSMarkersServerData>(1).GPSMarkers.Reverse(); return names;")]
    [InlineData("hands the list on", "class Other { }", "class Other { } partial class More { } class OwnGps2 { object All(Kept kept) => kept.GetPerPlayerData<GPSMarkersServerData>(1); }")]
    [InlineData("gives one away", "public List<string> Read", "public GPSMarker One() => null; public List<string> Read")]
    [InlineData("keeps one", "public List<string> Read", "private GPSMarker _last = null; public List<string> Read")]
    [InlineData("does it in a lambda", "return names;", "System.Action all = () => kept.GetPerPlayerData<GPSMarkersServerData>(1).GPSMarkers.Clear(); all(); return names;")]
    [InlineData("another class reads them", "class Other { }", "class Other { int Many(GPSMarkersData all) => all.GPSMarkers.Count; }")]
    [InlineData("another class looks them up by name", "class Other { }", "class Other { object Find() => System.Type.GetType(\"Game.GPSMarkersServerData\"); }")]
    public void Anything_else_is_found(string what, string old, string now)
    {
        Assert.Contains(old, Good);
        Assert.True(Wrongs(Good.Replace(old, now)).Count > 0, what);
    }

    [Fact]
    public void A_mark_on_the_screen_alone_is_none_of_theirs() =>
        Assert.Empty(Wrongs(Good.Replace("class Other { }", "class Other { void Put(List<GPSMarker> screen) => screen.Add(new GPSMarker { Name = \"x\" }); }")));

    public void Dispose() => Directory.Delete(_folder, true);
}
