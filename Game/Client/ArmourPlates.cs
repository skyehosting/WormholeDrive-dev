using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Components.Models;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Moves the plates of a Prototech drive's armour (<see cref="ArmourBreath"/>, <see cref="PlateWay"/>). The game hangs them on the drive like every
/// part that moves, but it can only move parts by whether a block has power, not by what it does.
/// </summary>
internal sealed class ArmourPlates(Entity block, double length)
{
    private const double LooksEvery = 0.5; // seconds: the game takes the parts away and brings them back as the block stops and starts

    private readonly ArmourBreath _breath = new();
    private readonly Dictionary<Entity, (RelativeTransform Shut, PlateWay Way)> _plates = [];
    private double _look = double.NegativeInfinity;
    private bool _lie = true;

    /// <param name="seen">Whether the player could see it: else the plates go on breathing where they would be, but are not moved.</param>
    public void Move(Lamp lamp, double now, bool seen)
    {
        _breath.Move(lamp, now);
        if (!seen || _breath.Still && _lie || block.Gone())
            return;
        if (now - _look >= LooksEvery || now < _look)
            Look(now);
        _lie = _breath.Still;
        foreach ((Entity plate, (RelativeTransform shut, PlateWay way)) in _plates)
            if (!plate.Gone())
            {
                (var at, var turned) = way.Open(shut.Position, shut.Orientation, _breath.Open(Math.Clamp(0.5 + shut.Position.Z / length, 0, 1)));
                plate.Data.Set(new RelativeTransform(at, turned));
            }
    }

    /// <summary>All of them shut again, where the game hung them.</summary>
    public void LetGo()
    {
        foreach ((Entity plate, (RelativeTransform shut, _)) in _plates)
            if (!plate.Gone())
                plate.Data.Set(shut);
        _plates.Clear();
    }

    private void Look(double now)
    {
        _look = now;
        foreach (Entity gone in _plates.Keys.Where(p => p.Gone()).ToList())
            _plates.Remove(gone);
        foreach (Entity part in block.TryGetDirectChilds())
            if (!_plates.ContainsKey(part) && part.TryGet<ModelComponent>() is { } model && PlateTable.Ways.TryGetValue(model.Definition.Guid, out PlateWay way))
                _plates[part] = (part.Data.GetRelativeTransform(), way);
    }
}
