using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>Plays what a station machine sounds like (<see cref="CoreSounds"/>), where it stands.</summary>
internal sealed class CoreVoice(SoundBoard sounds, DriveLook look)
{
    private const float Near = 3; // m: up to here it is at its loudest

    private readonly CoreSounds _sounds = new(new Random());
    private readonly HeldSound _running = new(sounds, CoreSounds.Running, Near, (float)look.Heard), _strain = new(sounds, CoreSounds.Strain, Near, (float)look.Heard);

    /// <param name="power">How hard its core works, 0 to 1.</param>
    /// <param name="pressure">How hard the wormhole in it presses (<see cref="CorePressure"/>).</param>
    /// <param name="heart">Where the ball is, and <paramref name="struck"/> where a bolt has jumped just now, if one has.</param>
    /// <param name="corrected">Where the motor of a plate has started just now, if one has.</param>
    /// <param name="away">How far the camera is from it, in metres.</param>
    public void Speak(Lamp lamp, double now, double power, double pressure, Vector3D heart, Vector3D? struck, Vector3D? corrected, double away, float volume)
    {
        bool heard = volume > 0 && away < look.Heard;
        _running.Play(heart, heard ? (float)CoreSounds.Loud(power) * volume : 0, MathF.Max(0.02f, volume), now, (float)CoreSounds.Sags(pressure));
        (double loudness, double height) = CoreSounds.Strained(pressure);
        _strain.Play(heart, heard ? (float)loudness * volume : 0, MathF.Max(0.02f, 2 * volume), now, (float)height);
        bool surged = _sounds.Surged(pressure);
        string? turn = _sounds.Turn(lamp);
        if (!heard)
            return;
        if (turn != null)
        {
            sounds.Play(turn, heart, volume, near: Near, reach: (float)look.Heard);
            if (look.Armour > 0)
                sounds.Play(CoreSounds.Clamps, heart, volume, near: Near, reach: (float)look.Heard);
        }
        if (surged)
            sounds.Play(CoreSounds.Surge, heart, volume, near: Near, reach: (float)look.Heard);
        if (corrected is { } plate && _sounds.Brace(now) is var (brace, soft, high))
            sounds.Play(brace, plate, (float)soft * volume, near: Near, reach: (float)look.Heard, pitch: (float)high);
        if (struck is { } at && _sounds.Crack(now) is var (name, loud, pitch))
            sounds.Play(name, at, (float)loud * volume, near: Near, reach: (float)look.Heard, pitch: (float)pitch);
    }

    public void Hush()
    {
        _running.FadeOut(0.5f);
        _strain.FadeOut(0.5f);
    }
}
