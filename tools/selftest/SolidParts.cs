using System.Reflection;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Where the physics engine itself has the parts a ship is solid in (a body for every 16 m cube of it), held against the ship's own body.
/// It asks for each body's place in the world: the mod's repair (SectionPlaces) works with their places in the ship, so one can't hide the other's mistake.
/// </summary>
internal static class SolidParts
{
    private unsafe delegate TPose* Place<TWorld, TId, TPose>(ref TWorld world, TId id) where TPose : unmanaged;
    private delegate bool Check<TWorld, TId>(ref TWorld world, TId id);
    private delegate void Collect<TId>(BufferReference<(RelativeTransform, TId)> parts);

    private static readonly Lazy<Func<Entity, (int, double)?>> Read = new(Bind);

    /// <summary>How many parts it has, and how many metres the one that is worst off lies beside its place at its far end. Null: it isn't solid now.</summary>
    public static (int Parts, double Metres)? Of(Entity ship) => Read.Value(ship);

    private static Func<Entity, (int, double)?> Bind()
    {
        static Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        return (Func<Entity, (int, double)?>)typeof(SolidParts).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(Havok("BodyProxy"), Havok("Core.HknpWorld"), Havok("Core.HknpBodyId"), Havok("Core.HkPreciseTransform")).Invoke(null, null)!;
    }

    private static unsafe Func<Entity, (int, double)?> Create<TProxy, TWorld, TId, TPose>() where TProxy : unmanaged where TWorld : unmanaged where TId : unmanaged where TPose : unmanaged
    {
        FieldInfo world = typeof(TProxy).GetField("World")!, parted = typeof(TProxy).GetField("MultiPartState")!;
        MethodInfo state = parted.FieldType.GetMethod("GetValueOrDefault", Type.EmptyTypes)!, provider = state.ReturnType.GetMethod("GetPartProvider")!, collect = provider.ReturnType.GetMethod("CollectBodiesForStaticMove")!;
        object sections = Enum.Parse(provider.GetParameters()[0].ParameterType, "LargeCollider");
        var idOf = typeof(TId).GetMethod("op_Implicit", [typeof(DEntity)])!.CreateDelegate<Func<DEntity, TId>>();
        var valid = typeof(TWorld).GetMethod("isBodyValid", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        var added = typeof(TWorld).GetMethod("isBodyAdded", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        // (A place is four rows of four numbers: where the body's three axes point, and where it is.)
        var place = typeof(TWorld).GetMethod("getBodyTransform", [typeof(TId)])!.CreateDelegate<Place<TWorld, TId, TPose>>();
        static Vector3 Row(float* of, int row) => new(of[4 * row], of[4 * row + 1], of[4 * row + 2]);
        return ship =>
        {
            if (!ship.Data.TryGet<TProxy>(out TProxy proxy) || (TWorld*)Pointer.Unbox(world.GetValue(proxy)!) is var its && its == null)
                return null;
            TId main = idOf(ship.DEntity);
            if (!valid(ref *its, main) || !added(ref *its, main) || state.Invoke(parted.GetValue(proxy), null) is not { } whole || provider.Invoke(whole, [sections]) is not { } made)
                return null;
            using Buffer<(RelativeTransform, TId)> parts = default;
            collect.CreateDelegate<Collect<TId>>(made)(parts);
            var at = (float*)place(ref *its, main);
            (Vector3 x, Vector3 y, Vector3 z, Vector3 from) = (Row(at, 0), Row(at, 1), Row(at, 2), Row(at, 3));
            double most = 0;
            foreach ((RelativeTransform inShip, TId id) in parts.Data)
            {
                var part = (float*)place(ref *its, id);
                Vector3 belongs = from + inShip.Position.X * x + inShip.Position.Y * y + inShip.Position.Z * z;
                float turned = Math.Max((Row(part, 0) - x).Length(), Math.Max((Row(part, 1) - y).Length(), (Row(part, 2) - z).Length()));
                most = Math.Max(most, (Row(part, 3) - belongs).Length() + 16 * turned);
            }
            return (parts.Count, most);
        };
    }
}
