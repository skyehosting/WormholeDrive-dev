using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>What lives in and round the ball of a station machine, on this player's screen: how hard it works, the rings, the light it throws, the lightning that feeds it and how that sounds.</summary>
internal sealed class LiveCore(Entity block, DriveCore core, CoreVoice voice) : IDisposable
{
    private const double LightsWithin = 120;    // m: from further off neither its light nor its lightning is made out
    private const float Strong = 45;            // how strongly it lights what is near while it works
    private const float Flash = 70;             // and a bolt of its lightning
    private const int Bolts = 6;

    private readonly CorePower _power = new();
    private readonly GimbalRings _rings = new(block);
    private readonly CoreArcs _arcs = new(core, new Random());
    private CoreLight? _light;
    private Bolts? _bolts;
    private Lamp? _drawnFor;
    private Vector3? _struck;                   // where on the block a bolt has jumped in this frame

    public double Power => _power.Now;

    /// <param name="seen">Near enough to see its parts move, and not behind the camera.</param>
    /// <param name="away">How far the camera is from it, in metres.</param>
    /// <param name="lightning">What bolts are drawn with; null: they can't be, here.</param>
    public void Move(Lamp lamp, double now, bool seen, double away, EffectSettings? lightning)
    {
        _power.Move(lamp, now);
        _rings.Move(lamp, now, seen);
        _struck = null;
        if (away > LightsWithin || block.Gone())
        {
            PutOut();
            return;
        }
        WorldTransform here = block.Data.GetWorldTransform();
        ColorLinear colour = Colour(lamp);
        (_light ??= new CoreLight()).Show(new WorldTransform(here.Position + Vector3D.Transform((Vector3D)core.Heart, here.Orientation), here.Orientation), colour * (Strong * (float)(_power.Now * _power.Now + 0.04 * _power.Now)));
        (Vector3 From, Vector3 To)? bolt = _arcs.Next(lamp, now);
        _struck = bolt?.From;
        if (lightning == null)
            return;
        if (lamp != _drawnFor)
        {
            _bolts?.Dispose();                  // (their colour is the state's)
            (_bolts, _drawnFor) = (new Bolts(lightning, Bolts, colour * Flash), lamp);
        }
        if (bolt is var (from, to) && seen)
            _bolts!.Strike(now, from, to);
        _bolts!.Tick(now, here);
    }

    /// <param name="heardAt">Where a sound is put so that it is heard from a place in the world.</param>
    public void Speak(Lamp lamp, double now, Func<Vector3D, Vector3D> heardAt, double away, float volume)
    {
        WorldTransform here = block.Data.GetWorldTransform();
        Vector3D On(Vector3 spot) => heardAt(here.Position + Vector3D.Transform((Vector3D)spot, here.Orientation));
        voice.Speak(lamp, now, Power, On(core.Heart), _struck is { } spot ? On(spot) : null, away, volume);
    }

    /// <summary>The rings hang again as the game hung them, nothing is lit and nothing is heard.</summary>
    public void LetGo()
    {
        voice.Hush();
        _rings.LetGo();
        PutOut();
    }

    /// <summary>As the lamps have it (DriveLight.hlsl, ColourOf).</summary>
    private static ColorLinear Colour(Lamp lamp) => lamp switch
    {
        Lamp.Ready => new ColorLinear(0.10f, 0.42f, 1f, 1f),
        Lamp.Active => new ColorLinear(1f, 0.36f, 0.07f, 1f),
        Lamp.Recharging => new ColorLinear(1f, 0.06f, 0.03f, 1f),
        _ => default,
    };

    private void PutOut()
    {
        _light?.Dispose();
        _bolts?.Dispose();
        (_light, _bolts, _drawnFor) = (null, null, null);
    }

    public void Dispose() => LetGo();
}
