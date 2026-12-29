using System.Globalization;
using Keen.Game2.Client.GameSystems.Interaction;
using Keen.Game2.Simulation.GameSystems.EntityDetection;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Model;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;
using Keen.VRage.Physics.Utils;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Which conveyor ports of a ship can be used, as one half of the game has it: a ray is cast at each as from the eye of somebody who
/// looks at it, and the game's own code says what it is offered (RaycastEntityDetectorComponent), by the game's own numbers.
/// </summary>
internal sealed class PortLook(Session half)
{
    /// <summary>Metres from the port.</summary>
    private const float From = 2;
    /// <summary>Where five people hold their heads who look at the same port, in metres. (Two triangles meet in the middle of one: a single ray may slip between them.)</summary>
    private static readonly Vector3[] Heads = [new(0.13f, 0.07f, 0.03f), new(-0.11f, 0.09f, -0.05f), new(0.08f, -0.14f, 0.06f), new(-0.06f, -0.12f, 0.11f), new(0.17f, -0.05f, -0.09f)];
    private static readonly Vector3 Middle = new(0.013f, 0.017f, 0);
    private static readonly Lazy<InteractorEntityComponentDefinition> Hand = new(() => Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<InteractorEntityComponentDefinition>().First(d => d.UseActionBindings != null));

    private readonly IPhysics _physics = half.Get<IPhysics>();
    private RaycastEntityDetectorComponent? _eye;

    /// <summary>Whether somebody is there to look.</summary>
    public bool Ready => (_eye == null || _eye.Entity.Gone() ? _eye = half.GetEntitiesOfType<CharacterComponent>().SelectMany(c => c.Components).OfType<RaycastEntityDetectorComponent>().FirstOrDefault() : _eye) != null;

    /// <summary>The ports of a ship that most of the five can use, each named by its block's place in the ship.</summary>
    public HashSet<string> Usable(Entity ship)
    {
        var usable = new HashSet<string>();
        foreach (CubeBlockComponent? block in ship.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            foreach (ModelDummy port in block?.Entity.TryGet<ModelComponent>()?.Definition?.Dummies ?? [])
                if (Use(port) is { } use && !Vector3.IsZero(port.Scale) && Heads.Count(head => Offered(block!.Entity, port, use, head)) > Heads.Length / 2)
                    usable.Add(Name(block!.Entity, port));
        return usable;
    }

    /// <summary>What the game does with this place of a block, if it is a conveyor port.</summary>
    private static UseActionDefinition? Use(ModelDummy port) =>
        Hand.Value.UseActionBindings.DummyTypesMap.TryGetValue(port.Type, out UseActionDefinition? use) && use.UseActionType == typeof(UseConveyorAction) ? use : null;

    private static string Name(Entity block, ModelDummy port)
    {
        Vector3 at = block.Data.Get<RelativeTransform>().Position;
        return string.Create(CultureInfo.InvariantCulture, $"{port.Name} of {block.DebugName.ToString().Replace("_ServerComposition", "").Replace("_ClientComposition", "")} at {at.X:0.0} {at.Y:0.0} {at.Z:0.0}");
    }

    private bool Offered(Entity block, ModelDummy port, UseActionDefinition use, Vector3 head)
    {
        WorldTransform at = port.Transform.Transform * block.Data.GetWorldTransform();
        Vector3D aim = at.Position + Vector3.Transform(Middle, at.Orientation), eye = aim + Vector3.Transform(Vector3.Forward * From + head, at.Orientation);
        var ray = new RayD { Position = eye, Direction = Vector3D.Normalize(aim - eye) * Hand.Value.InteractionDistanceMax };
        DetectionArgs how = Hand.Value.DetectionArgs;
        using var hits = new Buffer<SweepQueryHit>(8, Allocator.Heap, "Wormhole.SelfTest");
        _physics.CastRay(hits, new RayCastArgs { Position = eye, Direction = (Vector3)ray.Direction, EntityFilter = how.LayerFilter?.Filter ?? default }, new CollisionPreset(CollisionPresetType.AllHits));
        CollisionQueryHitsUtils.SortHits(hits, eye);
        DetectionResult seen = default;
        try
        {
            _eye!.ProcessHits(hits.Data, in ray, ref seen, in how);
            for (int i = 0; i < seen.Dummies.Count; i++)
                if (ReferenceEquals(seen.Dummies[i].Entity, block) && seen.Dummies[i].Dummy.Name == port.Name)
                    return Within(block, port, use, at, seen);
            return false;
        }
        finally
        {
            seen.Dispose();
        }
    }

    /// <summary>The game's last question (InteractorEntityComponent): whether the point the look has met lies inside the port's own box. For a port that is 5 cm deep.</summary>
    private static bool Within(Entity block, ModelDummy port, UseActionDefinition use, WorldTransform at, in DetectionResult seen)
    {
        for (int i = 0; i < seen.Entities.Count; i++)
            if (ReferenceEquals(seen.Entities[i], block))
                return new OrientedBoundingBoxD(in at.Position, (Vector3D)(port.Scale / 2 + use.Inflation), at.Orientation).Contains(seen.Positions[i]);
        return false;
    }
}
