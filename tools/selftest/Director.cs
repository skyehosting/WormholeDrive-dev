using Keen.VRage.Library.Mathematics;
using Keen.VRage.DCS.Accessors;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.Characters;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>Runs the tests one after the other in one world, on the game that simulates it: a step at a time, each only once the one before it is done.</summary>
internal sealed class Director
{
    private const double Tick60 = 1 / 60.0, SettleSeconds = 5, NoticeSeconds = 30;

    private readonly TestReport _report;
    private readonly Toasts _toasts;
    private IReadOnlyList<TestCase> _tests = [];
    private readonly string _asked = Path.Combine(PluginPaths.Data, "selftest.run");
    /// <summary>In the windowless test world nobody has to be asked.</summary>
    private static bool AtOnce => Environment.GetEnvironmentVariable("WORMHOLE_SELFTEST_AT_ONCE") == "1";

    /// <summary>
    /// Seconds a cleared place is left alone before anyone goes on. Until its ship is really gone, the mod keeps whoever has just come
    /// out with it aboard, and would fetch the engineer back from the next test: an opening nobody is near takes nothing in.
    /// </summary>
    private const double ClearFor = 1;
    private double _now, _lookedAt, _startedAt, _stepSince, _overAt, _clearedAt = double.NegativeInfinity, _endedAt, _toldAt = double.NegativeInfinity;
    private string _whose = "";
    private int _next, _there;
    private bool _running, _over;
    private IdentityId _owner;
    private Quiet? _quiet;
    private InSurvival? _survival;
    private Engineer? _engineer;
    private Bench? _bench;
    private IEnumerator<Step>? _steps;
    private Step? _step;

    public Director(Session world)
    {
        World = world;
        _toasts = new Toasts(world);
        _report = new TestReport(_toasts.Show, _toasts.Tell);
        Album.Wanted = null; // (left over, should the world before this one have been left in the middle of a picture)
    }

    public Session World { get; }

    public void Tick()
    {
        _now += Tick60;
        _toasts.Tick(_now);
        if (_over && _now - _overAt > 20 && _now < _endedAt + 1800)
        {
            _overAt = _now;
            _report.TellEnd(); // (again and again: whoever started it may be away from the screen)
        }
        if (_over || !_running && !Begins())
            return;
        _engineer?.KeepAwake();
        if (_bench == null)
        {
            if (_now - _clearedAt >= ClearFor)
                StartNext();
        }
        else
        {
            _bench.Yard.KeepStill();
            if (_steps == null)
                TidyUp();
            else
                GoOn();
        }
    }

    public void Taken(DEntity entity)
    {
        if (_engineer is { } one && !one.Body.Gone() && one.Body.DEntity == entity)
            _report.Note($"The engineer who stands by is taken out of the world by: {Callers()}");
        if (_bench?.Yard is { Clearing: false } yard && yard.Grids.FirstOrDefault(g => !g.Gone() && g.DEntity == entity) is { } grid)
            _report.Note($"{grid.DebugName} is taken out of the world by: {Callers()}");
    }

    /// <summary>Nobody is to die in a test. Should they, the report says of what.</summary>
    private void Mind(Engineer engineer) => CharacterLifeComponent.OnDeathSignal.Subscribe(engineer.Body, _ =>
    {
        if (!_over)
            _report.Note($"The engineer died {(engineer.Where - _bench?.Place ?? Vector3D.Zero)} from the middle of the test, by: {Callers()}");
    });

    private static string Callers() =>
        string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Skip(3).Take(9).Select(f => $"{f.GetMethod()?.DeclaringType?.Name}.{f.GetMethod()?.Name}"));

    /// <summary>
    /// Only when it is asked for: the file selftest.run beside config.json. It names the tests, or is empty for all. Whoever loaded the
    /// wrong world has half a minute to leave it again: nothing has been touched until then.
    /// </summary>
    private bool Begins()
    {
        if (_now < SettleSeconds || _now - _lookedAt < 1)
            return false;
        _lookedAt = _now;
        if (!File.Exists(_asked))
            return false;
        _tests = AllTests.Picked(File.ReadAllText(_asked));
        double left = AtOnce ? 0 : SettleSeconds + NoticeSeconds - _now;
        if (left > 0)
        {
            Tell($"Starts in {left:0} seconds: {_tests.Count} tests. Stand outside, not in a seat. Wrong world? Leave it now, and nothing happens.");
            return false;
        }
        try
        {
            if (_whose.Length == 0)
                _owner = TestOwner.In(World, out _whose);
            _engineer = new Engineer(World, _owner);
        }
        catch (StopTest notYet)
        {
            Tell($"Can't start yet: {notYet.Message}."); // (nothing has been touched: it starts by itself once that is so)
            return false;
        }
        File.Delete(_asked);
        File.Delete(Path.Combine(PluginPaths.Data, "selftest.done"));
        _report.Begin($"WormholeDrive {PluginVersion.Text} self-test, {DateTime.Now:yyyy-MM-dd HH:mm}, {_tests.Count} tests");
        _quiet = new Quiet(World);
        _survival = new InSurvival(World);
        _there = Yard.AllOf(World, _owner).Count;
        foreach (string about in new[] { _survival.What, _whose, _quiet.What, _engineer.What })
            _report.Note(about);
        Mind(_engineer);
        return _running = true;
    }

    private void Tell(string what)
    {
        if (_now - _toldAt < 8)
            return;
        _toldAt = _now;
        _toasts.Show("Wormhole self-test", what);
    }

    private void StartNext()
    {
        if (_next == _tests.Count)
        {
            int left = Yard.AllOf(World, _owner).Count - _there;
            _report.Note(left <= 0 ? "Nothing of the tests is left in the world." : $"{left} grids of the tests are LEFT in the world.");
            _engineer?.GoHome();
            _quiet?.Dispose();
            _survival?.Dispose();
            _report.Finish();
            _over = true;
            _overAt = _endedAt = _now;
            return;
        }
        if (!_engineer!.Well)
        {
            _report.Note($"The engineer who stands by is {(_engineer.Body.Gone() ? "gone" : "dead")}: another one takes over.");
            _engineer = new Engineer(World, _owner, _engineer);
            Mind(_engineer);
        }
        TestCase test = _tests[_next];
        // (Each in a place of its own, always the same: what one leaves behind can't spoil the next, and what went wrong there can be tried again.)
        Vector3D place = TestPlace.For(AllTests.NumberOf(test));
        _bench = new Bench(World, _report, place, _owner, _engineer, () => _now);
        _engineer.Safe(true);
        _engineer.Creative(false);
        _engineer.Go(place + new Vector3D(25, 15, 25), place);
        _next++;
        _startedAt = _now;
        _report.Start(test, _next, _tests.Count);
        _steps = test.Steps(_bench).GetEnumerator();
    }

    private void GoOn()
    {
        string? stopped = null;
        try
        {
            if (_step != null)
            {
                bool ready = _step.Ready();
                if (!ready && _now - _stepSince < _step.Seconds)
                    return;
                if (_step.What.Length > 0)
                    _report.Check(ready, $"{_step.What}, {(ready ? $"after {_now - _stepSince:0.0} s" : $"not within {_step.Seconds:0} s")}{(_step.Seen is { } seen ? $" ({seen()})" : "")}");
                if (!ready && _step.Must)
                    throw new StopTest(_step.What.Length > 0 ? $"stopped at: {_step.What}" : $"never came to be: {_step.Seen?.Invoke()}");
                _step = null;
            }
            if (_steps!.MoveNext())
            {
                (_step, _stepSince) = (_steps.Current, _now);
                return;
            }
        }
        catch (StopTest stop)
        {
            stopped = stop.Message;
        }
        catch (Exception ex)
        {
            stopped = ex.ToString();
        }
        try
        {
            _steps?.Dispose(); // (one that stopped halfway puts back what it has changed all the same)
        }
        catch (Exception ex)
        {
            _report.Note($"What the test had changed couldn't all be put back: {ex}");
        }
        _report.End(_now - _startedAt, stopped);
        Album.Wanted = null;
        (_steps, _step, _overAt) = (null, null, _now);
    }

    /// <summary>Clears the place, once whoever stands by has got up from a seat there.</summary>
    private void TidyUp()
    {
        if (_engineer!.Sits && _now - _overAt < 10)
        {
            _engineer.GetUp();
            return;
        }
        if (!Stranger.Leave() && _now - _overAt < 10)
            return;
        if (_engineer.Sits)
            _report.Note("The engineer can't get up: the ship they sit in is left standing.");
        else
            _bench!.Yard.Clear();
        _bench = null;
        _clearedAt = _now;
    }
}
