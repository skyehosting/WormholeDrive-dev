using System.Collections;
using System.Reflection;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.GameSystems.ManagedWorldAreas;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>One of the world's places, which the game puts away with all that is in them while nobody is near.</summary>
internal sealed class WorldPlace : IDisposable
{
    private readonly ManagedWorldAreaSessionComponent _areas;
    private readonly int _number;

    private WorldPlace(ManagedWorldAreaSessionComponent areas, int number) => (_areas, _number) = (areas, number);

    /// <summary>Made for a test, and taken off the map again at its end.</summary>
    public static WorldPlace Make(Session world, BoundingBoxD box)
    {
        ManagedWorldAreaSessionComponent areas = All(world);
        areas.AddArea(box);
        return Find(world, box) ?? throw new StopTest("the game didn't make a place there");
    }

    /// <summary>One that was there when the world was loaded.</summary>
    public static WorldPlace? Find(Session world, BoundingBoxD box)
    {
        ManagedWorldAreaSessionComponent areas = All(world);
        FieldInfo all = typeof(ManagedWorldAreaSessionComponent).GetField("_areas", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new StopTest("the game keeps the world's places elsewhere now");
        int[] here = [.. ((IEnumerable)all.GetValue(areas)!).Cast<object>().Where(a => Of<BoundingBoxD>(a, "Bounds") is var its && its.Min == box.Min && its.Max == box.Max).Select(a => Of<int>(a, "PruningIndex"))];
        return here.Length == 0 ? null : new WorldPlace(areas, here[0]);
    }

    private static ManagedWorldAreaSessionComponent All(Session world) => world.TryGet<ManagedWorldAreaSessionComponent>() ?? throw new StopTest("this world has no places of its own");

    private static T Of<T>(object area, string what) => (T)(area.GetType().GetProperty(what)?.GetValue(area) ?? throw new StopTest($"a place of the world has no {what} any more"));

    public bool TakesIn() => _areas.CollectManagedEntities(_number);

    /// <summary>What leaves the box is the game's to let go of: so the box is made wide enough for the landing gear to fetch it.</summary>
    public void Widen(BoundingBoxD box) => _areas.UpdateAreaBounds(_number, box);

    public void Load() => _areas.Load(_number);

    public void PutAway() => _areas.Unload(_number);

    public void Dispose() => _areas.RemoveArea(_number);
}
