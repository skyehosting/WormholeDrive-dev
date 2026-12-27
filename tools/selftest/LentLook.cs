using System.Reflection;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;

namespace WormholeDrive.SelfTest;

/// <summary>Other settings of effects.json for as long as this is there. The file itself isn't touched.</summary>
internal sealed class LentLook : IDisposable
{
    private static readonly PropertyInfo Now = typeof(EffectsFile).GetProperty(nameof(EffectsFile.Current), BindingFlags.Instance | BindingFlags.Public)!;

    private readonly EffectSettings? _own, _lent;

    public LentLook(Action<EffectSettings> change)
    {
        if (VisualChoices.File is not { } file)
            return; // (nobody plays here)
        _own = file.Current;
        _lent = _own.Copy();
        change(_lent);
        Now.SetValue(file, _lent);
    }

    /// <summary>Whether they still are what counts: the file is read again when somebody changes it.</summary>
    public bool Holds => _lent == null || VisualChoices.File?.Current == _lent;

    public void Dispose()
    {
        if (_own != null && Holds)
            Now.SetValue(VisualChoices.File, _own);
    }
}
