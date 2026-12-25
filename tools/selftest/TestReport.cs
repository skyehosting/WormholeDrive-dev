using System.Text;
using System.Text.Json;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>What came of the tests: in selftest.txt to read, in selftest.json for the test page, both written as it goes on.</summary>
internal sealed class TestReport(Action<string, string> toast, Action<string, string> tell)
{
    private sealed record Line(string Kind, string What);
    private sealed record Result(int[] Numbers, string Name, string Outcome, double Seconds, IReadOnlyList<Line> Lines);

    private static readonly string Text = Path.Combine(PluginPaths.Data, "selftest.txt"), Data = Path.Combine(PluginPaths.Data, "selftest.json");

    private readonly List<Result> _results = new();
    private readonly List<Line> _lines = new();
    private TestCase? _test;
    private string _of = "";

    public int Failed => _results.Count(r => r.Outcome == "FAIL");
    public int Passed => _results.Count(r => r.Outcome == "PASS");

    public void Begin(string about) => File.WriteAllText(Text, about + Environment.NewLine);

    public void Start(TestCase test, int number, int of)
    {
        (_test, _of) = (test, $"Test {number} of {of}");
        _lines.Clear();
        Write($"{Environment.NewLine}== {_of}: {test.Name} [{string.Join(", ", test.Numbers)}]");
        toast(_of, test.Name);
    }

    public void Stage(string what)
    {
        Add("stage", what);
        toast($"{_of}: {_test?.Name}", what);
    }

    public void Note(string what) => Add("note", what);

    public void Check(bool good, string what) => Add(good ? "PASS" : "FAIL", what);

    /// <param name="stopped">Why it could not go on to its end; null if it did.</param>
    public void End(double seconds, string? stopped)
    {
        if (stopped != null)
            Add("FAIL", stopped);
        string outcome = _lines.Any(l => l.Kind == "FAIL") ? "FAIL" : _lines.Any(l => l.Kind == "PASS") ? "PASS" : "NOTHING CHECKED";
        _results.Add(new Result(_test!.Numbers, _test.Name, outcome, Math.Round(seconds, 1), _lines.ToArray()));
        Write($"-- {outcome} after {seconds:0.0} s of game time");
        tell($"{_of}: {outcome}", _lines.LastOrDefault(l => l.Kind == "FAIL")?.What ?? _test.Name);
        File.WriteAllText(Data, JsonSerializer.Serialize(_results, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void Finish()
    {
        string all = $"{Passed} passed, {Failed} failed" + (Failed == 0 ? "" : ": " + string.Join("; ", _results.Where(r => r.Outcome == "FAIL").Select(r => r.Name)));
        Write($"{Environment.NewLine}TEST DONE: {all}");
        _end = all;
        TellEnd();
        File.WriteAllText(Path.Combine(PluginPaths.Data, "selftest.done"), all);
    }

    private void Add(string kind, string what)
    {
        _lines.Add(new Line(kind, what));
        Write($"   {kind,-5} {what}");
    }

    private static void Write(string line)
    {
        File.AppendAllText(Text, line + Environment.NewLine, Encoding.UTF8);
        Log.Write("Self-test: " + line.Trim());
    }

    private string _end = "";

    /// <summary>On screen: that it is over, and what came of it.</summary>
    public void TellEnd() => tell("TEST DONE", _end);
}
