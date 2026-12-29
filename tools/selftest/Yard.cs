using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.Game2.Simulation.WorldObjects.Tools;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Model;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Builds stations and ships block by block, as a player would: each block is only placed where the game's own check for building allows it
/// (free cells, a side to hold on to, nothing in the way), and joined to another port to port.
/// </summary>
/// <param name="owner">Whose all that is built is.</param>
internal sealed class Yard(Session world, IdentityId owner)
{
    /// <summary>All that is built here goes by it, so that it is found again, whatever happens.</summary>
    public const string Called = "WormholeDrive self-test";

    private readonly List<Entity> _grids = new(), _stations = new();

    /// <summary>Whose whatever is built next will be.</summary>
    public IdentityId Owner { get; set; } = owner;

    public IReadOnlyList<Entity> Grids => _grids;

    /// <summary>Starts a grid of its own with its first block.</summary>
    public Placed Found(string name, string firstBlock, Vector3D at, Quaternion? turn = null, bool still = true)
    {
        BlockKind kind = BlockBook.Get(firstBlock);
        var grid = new GridBuilder(world);
        grid.SetTransform(new WorldTransform(at, turn ?? Quaternion.Identity));
        grid.SetMotionType(still ? BodyArgs.Motion.Static : BodyArgs.Motion.Dynamic);
        grid.SetDampeners(false); // (nobody aboard holds a course: what is set in motion shall go on)
        grid.SetName($"{Called}: {name}");
        grid.SetOwner(Owner);
        grid.SetBuildProgress(grid.AddBlock(Vector3I.Zero, IntegerOrientation.Identity, kind.Prefab), 1);
        Entity made = grid.BuildOne();
        _grids.Add(made);
        if (still)
            _stations.Add(made);
        return new Placed(kind, made, Vector3I.Zero, IntegerOrientation.Identity);
    }

    /// <summary>Puts a block into a cell of a grid, if the game lets a player do so.</summary>
    public Placed Put(Entity grid, string block, Vector3I cell, IntegerOrientation? turned = null)
    {
        BlockKind kind = BlockBook.Get(block);
        IntegerOrientation turn = turned ?? IntegerOrientation.Identity;
        BuildResultEnum may = May(grid, kind, cell, turn);
        return may == BuildResultEnum.Success ? Set(grid, kind, cell, turn) : throw new StopTest($"the game won't have a {kind.Name} at {cell}: {may}");
    }

    /// <summary>Sets a new block against one that stands, on the first side and in the first turn the game allows: where no pipe is needed, as for a battery.</summary>
    public Placed Attach(Placed on, string block)
    {
        BlockKind kind = BlockBook.Get(block);
        (Vector3I from, Vector3I to) = on.Box;
        foreach (IntegerOrientation turn in Turns())
        {
            (Vector3I min, Vector3I max) = Placed.Turned(kind.Box, turn);
            foreach (Vector3I cell in new[] { new Vector3I(from.X, to.Y + 1, from.Z) - min, new Vector3I(to.X + 1, from.Y, from.Z) - min, new Vector3I(from.X - 1 - max.X, from.Y - min.Y, from.Z - min.Z), new Vector3I(from.X - min.X, from.Y - 1 - max.Y, from.Z - min.Z) })
                if (May(on.Grid, kind, cell, turn) == BuildResultEnum.Success)
                    return Set(on.Grid, kind, cell, turn);
        }
        throw new StopTest($"the game finds no place for a {kind.Name} against {on.Kind.Name}");
    }

    /// <summary>Sets a new block against one side of another, middle to middle, turned whichever way the game allows first: not every block holds on by every side.</summary>
    public Placed Against(Placed on, string block, Vector3I side)
    {
        BlockKind kind = BlockBook.Get(block);
        foreach (IntegerOrientation turn in Turns())
            if (Cell(on, kind, side, turn) is var cell && May(on.Grid, kind, cell, turn) == BuildResultEnum.Success)
                return Set(on.Grid, kind, cell, turn);
        throw new StopTest($"the game won't have a {kind.Name} at the side {side} of a {on.Kind.Name}, however it is turned");
    }

    /// <summary>Sets a new block against another, turned any way but the plain one, and with data of its own from the start.</summary>
    public Placed Turned(Placed on, string block, Action<EntityObjectBuilder> with)
    {
        BlockKind kind = BlockBook.Get(block);
        foreach (IntegerOrientation turn in Turns().Where(t => t.Forward.GetVector() != Vector3.Forward && t.Up.GetVector() != Vector3.Up).Reverse())
            foreach (Vector3I side in new[] { new Vector3I(1, 0, 0), new Vector3I(0, 1, 0), new Vector3I(0, 0, 1), new Vector3I(-1, 0, 0), new Vector3I(0, -1, 0), new Vector3I(0, 0, -1) })
                if (Cell(on, kind, side, turn) is var cell && May(on.Grid, kind, cell, turn) == BuildResultEnum.Success)
                {
                    EntityObjectBuilder made = Block(kind, cell, turn);
                    with(made);
                    GridBuilder.AddBlockToGrid(on.Grid, cell, turn, made);
                    return new Placed(kind, on.Grid, cell, turn);
                }
        throw new StopTest($"the game won't have a turned {kind.Name} on {on.Kind.Name}");
    }

    /// <summary>Puts a block against one side of another, middle to middle.</summary>
    /// <param name="look">Which way it is to look, in the grid's own directions, with its up kept up; ahead if it isn't said.</param>
    public Placed Beside(Placed on, string block, Vector3I side, Vector3? look = null)
    {
        IntegerOrientation turn = look is { } way ? Turns().First(t => t.Forward.GetVector() == way && t.Up.GetVector() == Vector3.Up) : IntegerOrientation.Identity;
        return Put(on.Grid, block, Cell(on, BlockBook.Get(block), side, turn), turn);
    }

    /// <summary>Which cell a block goes into to stand against one side of another, middle to middle.</summary>
    private static Vector3I Cell(Placed on, BlockKind kind, Vector3I side, IntegerOrientation turn)
    {
        (Vector3I from, Vector3I to) = on.Box;
        (Vector3I min, Vector3I max) = Placed.Turned(kind.Box, turn);
        static int Along(int side, int from, int to, int min, int max) => side > 0 ? to + 1 - min : side < 0 ? from - 1 - max : (int)Math.Floor((from + to - min - max) / 2.0);
        return new Vector3I(Along(side.X, from.X, to.X, min.X, max.X), Along(side.Y, from.Y, to.Y, min.Y, max.Y), Along(side.Z, from.Z, to.Z, min.Z, max.Z));
    }

    /// <summary>Joins a new block to one that stands, port to port, turned whichever way the game allows first.</summary>
    /// <param name="port">Which of the ports of the one that stands: a part of its name. Empty: the first that is free and fits.</param>
    /// <param name="theirs">Likewise, which port of the new one.</param>
    public Placed Join(Placed on, string port, string block, string theirs = "")
    {
        BlockKind kind = BlockBook.Get(block);
        var refused = new HashSet<BuildResultEnum>();
        foreach (ModelDummy from in on.Kind.PortsLike(port))
            foreach (ModelDummy to in kind.PortsLike(theirs).Where(t => Math.Abs(t.Scale.X - from.Scale.X) < 0.0001f))
                foreach ((Vector3I cell, IntegerOrientation turn) in Fits(on.PortAt(from), to.Transform.Transform))
                {
                    BuildResultEnum may = May(on.Grid, kind, cell, turn);
                    if (may == BuildResultEnum.Success)
                        return Set(on.Grid, kind, cell, turn);
                    refused.Add(may);
                }
        throw new StopTest(refused.Count == 0 ? $"no port of {kind.Name} fits {on.Kind.Name}'s {port}" : $"the game won't have a {kind.Name} on {on.Kind.Name}'s {port}: {string.Join(", ", refused)}");
    }

    /// <summary>Every cell and turn that brings one port face to face with another.</summary>
    private static IEnumerable<(Vector3I Cell, IntegerOrientation Turn)> Fits(RelativeTransform here, RelativeTransform there)
    {
        foreach (IntegerOrientation turn in Turns())
        {
            Quaternion turned = turn.GetQuaternion();
            if (Vector3.Dot((turned * there.Orientation).GetForward(), here.Orientation.GetForward()) > -0.999f)
                continue;
            Vector3 off = (here.Position - Vector3.Transform(there.Position, turned)) / BlockKind.Cell;
            var cell = new Vector3I((int)MathF.Round(off.X), (int)MathF.Round(off.Y), (int)MathF.Round(off.Z));
            if (Vector3.Distance(BlockKind.Cell * (Vector3)cell + Vector3.Transform(there.Position, turned), here.Position) <= ConveyorElementTranslator.BLOCK_QUARTER_SIZE)
                yield return (cell, turn);
        }
    }

    /// <summary>How far apart the nearest ports of two blocks are that face each other, in metres: a gap one would see.</summary>
    public static double Gap(Placed a, Placed b) => (from one in a.Kind.PortsLike("") from other in b.Kind.PortsLike("")
        let here = a.PortAt(one) let there = b.PortAt(other)
        where Vector3.Dot(here.Orientation.GetForward(), there.Orientation.GetForward()) < -0.99f
        select (double)Vector3.Distance(here.Position, there.Position)).DefaultIfEmpty(double.PositiveInfinity).Min();

    /// <summary>Whether two blocks are joined in the game's own graph of conveyors, straight from one to the other.</summary>
    public static bool Joined(Placed a, Placed b)
    {
        if (a.Grid.TryGet<ConveyorSystemComponent>()?.ConveyorGraph is not { } graph || !graph.TryGetNodeIndices(a.Block.DEntity, out List<int> ours) || !graph.TryGetNodeIndices(b.Block.DEntity, out List<int> theirs))
            return false;
        return ours.Any(o => theirs.Any(t => graph.AreNodesConnected(o, t)));
    }

    /// <summary>
    /// The game turns a small station that stands on no rock into a ship, some time after a block was added. These stand in empty space, where
    /// nothing else is in the way, so they are made stations again at once.
    /// </summary>
    public void KeepStill()
    {
        foreach (Entity station in _stations.Where(s => !s.Gone() && !Travellers.IsStatic(s)))
            station.Get<GridPhysicsComponent>().SetGridMotion(isStatic: true);
    }

    /// <summary>How far a place is from the nearest thing of it, in metres.</summary>
    public double Room(Vector3D place) => _grids.Where(g => !g.Gone()).Select(g => Vector3D.Distance(place, Vector3D.Clamp(place, BoundingBoxData.GetWorldAABB(g).Min, BoundingBoxData.GetWorldAABB(g).Max))).DefaultIfEmpty(double.PositiveInfinity).Min();

    /// <summary>What of it stands still, as a player has to see it.</summary>
    public IReadOnlyList<Built> Standing() => [.. _grids.Where(g => g.InWorld(world) && (!g.Data.TryGet(out RigidBodyData body) || body.LinearVelocity.Length() < 0.1f))
        .Select(g => new Built(g.DebugName, g.Data.GetWorldTransform().Position, Blocks(g)))];

    /// <summary>Whether it is this yard itself that takes its grids away now.</summary>
    public bool Clearing { get; private set; }

    /// <summary>How many blocks it still has.</summary>
    /// <summary>The first part of this kind on a grid.</summary>
    public static T? Of<T>(Entity grid) where T : class
    {
        foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            if (block?.Entity.Components.OfType<T>().FirstOrDefault() is { } found)
                return found;
        return null;
    }

    public static int Blocks(Entity grid)
    {
        int count = 0;
        if (!grid.Gone())
            foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
                if (block != null)
                    count++;
        return count;
    }

    /// <summary>Takes a grid the game itself made, such as a rotor's top, for one of its own.</summary>
    public void Adopt(Entity grid) => _grids.Add(grid);

    /// <summary>Copies a whole ship and builds the copy elsewhere, by the very steps the game takes for a player's blueprint, survival's clearing included.</summary>
    /// <param name="full">With all that is in it, and its owner: as it stands there.</param>
    public Keen.VRage.Library.Threading.Task<Entity[]> Copy(Entity grid, Vector3D to, bool full = false)
    {
        EntityBundle bundle = (GridSerializationExtensions.SerializeGridToBundle(grid.Get<CubeGridComponent>(), null, world) ?? throw new StopTest("the game can't copy this ship")).Item1;
        if (!full)
            world.Get<IGameMode>().PrepareForSpawn(owner, ref bundle!);
        return Spawn(bundle, to);
    }

    /// <summary>Builds what a copy or a blueprint has in it.</summary>
    public Keen.VRage.Library.Threading.Task<Entity[]> Spawn(EntityBundle bundle, Vector3D to)
    {
        Vector3D? first = null; // (what is docked to it, or hangs on a joint, comes along, and keeps its place)
        foreach (EntityObjectBuilder root in bundle.RootBuilders)
        {
            WorldTransform at = root.OB<WorldTransformComponent, WorldTransformComponentObjectBuilder>().Transform;
            root.OB<WorldTransformComponent, WorldTransformComponentObjectBuilder>().Transform = new WorldTransform(at.Position - (first ??= at.Position) + to, at.Orientation);
        }
        return world.Get<IEntitySpawner>().SpawnBundleAsync(bundle);
    }

    /// <summary>Takes away all that was built.</summary>
    public void Clear()
    {
        Clearing = true;
        _stations.Clear();
        foreach (Entity grid in _grids.Where(g => !g.Gone()))
            world.MarkEntityForClose(grid);
        _grids.Clear();
        foreach (Entity piece in Loose())
            world.MarkEntityForClose(piece);
        Clearing = false;
    }

    /// <summary>
    /// What broke off: every grid of the builder's out here that wasn't there before this yard was. (The tests are held far above the
    /// plane the planets lie in, where nobody else builds.)
    /// </summary>
    public List<Entity> Loose() => [.. AllOf(world, owner).Union(AllOf(world, Owner)).Where(g => !_before.Contains(g) && !_grids.Contains(g))];

    /// <summary>Every grid of somebody's out where the tests are held.</summary>
    public static List<Entity> AllOf(Session world, IdentityId owner) => [.. world.GetEntitiesOfType<CubeGridComponent>().Where(g => g.InWorld(world)
        && g.Data.GetWorldTransform().Position.Y > TestPlace.Lowest && OwnerOf(world, g) == owner)];

    private static IdentityId? OwnerOf(Session world, Entity grid)
    {
        foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            if (block != null)
                return world.Get<OwnershipSessionComponent>().TryGetOwnerOf(block.Entity);
        return null;
    }

    private readonly HashSet<Entity> _before = [.. world.GetEntitiesOfType<CubeGridComponent>()];

    private BuildResultEnum May(Entity grid, BlockKind kind, Vector3I cell, IntegerOrientation turn)
    {
        var tester = new BlockPlacementTester(world, Singleton<DefinitionManager>.Instance.GetConfiguration<BlockPlacerConfiguration>(), grid.TryGet<OwnershipComponent>()?.Owner ?? owner); // (whoever it belongs to builds on it)
        return tester.IsPlacementPossible(new GridPlacementTarget(grid.Get<CubeGridComponent>()), [Block(kind, cell, turn)]);
    }

    private static Placed Set(Entity grid, BlockKind kind, Vector3I cell, IntegerOrientation turn)
    {
        GridBuilder.AddBlockToGrid(grid, cell, turn, Block(kind, cell, turn));
        return new Placed(kind, grid, cell, turn);
    }

    private static EntityObjectBuilder Block(BlockKind kind, Vector3I cell, IntegerOrientation turn)
    {
        EntityObjectBuilder block = kind.Prefab.Get();
        ref RelativeTransform at = ref block.OB<ChildTransformComponent, ChildTransformComponentObjectBuilder>().Transform;
        (at.Position, at.Orientation) = (BlockKind.Cell * (Vector3)cell, turn.GetQuaternion());
        block.OB<CubeBlockComponent, CubeBlockObjectBuilder>().BuildProgress = 1;
        return block;
    }

    private static IEnumerable<IntegerOrientation> Turns()
    {
        foreach (Base6Directions.Direction forward in Enum.GetValues<Base6Directions.Direction>())
            foreach (Base6Directions.Direction up in Enum.GetValues<Base6Directions.Direction>())
                if (up != forward && up != forward.GetOppositeDirection())
                    yield return new IntegerOrientation(forward, up);
    }
}
