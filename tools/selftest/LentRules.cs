using System.Reflection;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>Other settings for as long as a test lasts, in this world only: config.json isn't touched, and the operator's own are back at the end.</summary>
internal sealed class LentRules : IDisposable
{
    private static readonly PropertyInfo Now = typeof(ConfigFile).GetProperty(nameof(ConfigFile.Current))!, Live = typeof(ConfigFile).GetProperty(nameof(ConfigFile.Live))!;
    private readonly ConfigFile _file;
    private readonly WormholeConfig _own;

    public LentRules(Session world, Func<WormholeConfig, WormholeConfig> changed)
    {
        _file = new Backstage(world).Config;
        _own = _file.Current;
        Set(changed(_own));
    }

    public void Dispose() => Set(_own);

    private void Set(WormholeConfig rules)
    {
        Now.SetValue(_file, rules);
        Live.SetValue(null, rules);
    }
}
