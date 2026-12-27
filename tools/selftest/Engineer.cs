using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Simulation.GameSystems.Respawn;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.Characters.Stats;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.CoreData;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Threading;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Whoever stands by while a test runs, since wormholes nobody is near take no ships in: the player's own character, taken along from test
/// to test and put back where they were in the end. In a world without a player: one made for it.
/// </summary>
internal sealed class Engineer
{
    private readonly Session _world;
    private readonly Entity _body;
    private readonly WorldTransform _from;
    private readonly Entity[] _made;
    private readonly GameModeSessionComponent _mode;
    private readonly IdentityId _identity, _builder;
    private readonly bool _mine, _wasSafe, _wasFree;
    private readonly System.Collections.Immutable.ImmutableArray<StatDefinition> _locked;

    /// <param name="otherwise">Whose the blocks of the tests are, and who they are where nobody plays.</param>
    /// <param name="before">The one whose place they take.</param>
    public Engineer(Session world, IdentityId otherwise, Engineer? before = null)
    {
        _world = world;
        IdentityId identity = world.Get<IdentitiesSessionComponent>().TryGetDefaultPlayerIdentity() ?? otherwise;
        (_mode, _identity, _builder) = (world.Get<GameModeSessionComponent>(), identity, otherwise);
        if (world.GetEntitiesOfType<CharacterComponent>().FirstOrDefault(c => Lives(c) && c != before?._body && world.Get<OwnershipSessionComponent>().TryGetOwnerOf(c) == identity) is { } there)
            _body = there;
        else if (before == null && Album.Watched)
            throw new StopTest("you have no character yet, choose where to start first");
        else
            (_body, _mine) = (world.Get<RespawnSessionComponent>().CreateCharacterAtPoint(identity, new WorldTransform(TestPlace.For(0), Quaternion.Identity)), true);
        if (_body.Data.Has<EntityParentData>())
            throw new StopTest("the player sits in a seat: get up, stand outside and start again");
        _from = before?._from ?? _body.Data.GetWorldTransform();
        _made = [.. before?._made ?? [], .. _mine ? [_body] : Array.Empty<Entity>()];
        _locked = _body.TryGet<StatCollectionComponent>() is { } vitals
            ? [.. Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<StatDefinition>().Where(stat => vitals.TryGetStat(stat) != null && !vitals.IsLocked(stat))] : [];
        Hold(true);
        (_wasSafe, _wasFree) = before is { } first ? (first._wasSafe, first._wasFree) : (_mode.InvulnerableOwners.Contains(identity), _mode.CreativeOwners.Contains(otherwise));
    }

    public string What => _mine ? "Nobody plays here: an engineer was made to stand by." : "The player's own character goes along, and is put back at the end.";
    public Vector3D Where => _body.Data.GetWorldTransform().Position;
    public Entity Body => _body;
    public IdentityId Identity => _identity;

    /// <summary>Whether they are still there and well: without them no wormhole takes a ship in, and every test after that would fail.</summary>
    public bool Well => Lives(_body);

    private static bool Lives(Entity body) => !body.Gone() && body.TryGet<CharacterLifeComponent>() is not { IsAlive: false };

    /// <summary>The game kills a character after a while whose player isn't there, as in the windowless test world. Nothing of the kind runs for somebody who plays.</summary>
    public void KeepAwake() => KeepAwake(_body);

    public static void KeepAwake(Entity body)
    {
        if (!Lives(body) || body.TryGet<KillOnDisconnectServerComponent>() is not { } rule || Fuse.GetValue(rule) is not IDisposable fuse)
            return;
        fuse.Dispose();
        Fuse.SetValue(rule, null);
    }

    private static readonly System.Reflection.FieldInfo Fuse = typeof(KillOnDisconnectServerComponent).GetField("_killTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        ?? throw new StopTest("the game's rule for players who left has changed");

    /// <summary>Takes them somewhere, looking at something.</summary>
    public void Go(Vector3D to, Vector3D lookAt, Vector3D? up = null)
    {
        if (!Lives(_body))
            throw new StopTest("the engineer who stands by has died, and without them no wormhole takes a ship in");
        _body.Data.Teleport(new WorldTransform(to, Facing(lookAt - to, (Vector3?)up)));
        _body.Data.TryWrite(default(RigidBodyData));
    }

    /// <summary>Stops their health, air, hunger and all that where they are, as a seat does: whatever a test does, they come home as they left.</summary>
    private void Hold(bool on) => _body.TryGet<StatCollectionComponent>()?.SetStatsLocked(_locked, on);

    /// <summary>Turned towards something, head up. Straight up or down there is no "up" to go by: any will do then.</summary>
    public static Quaternion Facing(Vector3D towards, Vector3? up = null)
    {
        Vector3 head = up ?? Vector3.Up;
        if (towards.Length() < 0.01)
            return Quaternion.Identity;
        var ahead = (Vector3)Vector3D.Normalize(towards);
        return Quaternion.CreateFromForwardUp(ahead, Math.Abs(Vector3.Dot(ahead, head)) > 0.99f ? (Math.Abs(ahead.Z) > 0.7f ? Vector3.Up : Vector3.Forward) : head);
    }

    /// <summary>Whether they sit in a ship. They have to get up before it is taken away, or they would go with it.</summary>
    public bool Sits => _seat is { } seat && !_body.Gone() && seat.Pilot == _body;

    private SeatComponent? _seat;

    public void Sit(Placed seat) => (_seat = seat.Get<SeatComponent>()).TrySetPilotAsync(_body).SkipWait();
    public void GetUp() => _seat?.TryClearPilotAsync().SkipWait();

    /// <summary>Whether nothing can hurt them. What they own can't be hurt either meanwhile: a test of damage has it off, and them far away.</summary>
    public void Safe(bool on)
    {
        var safe = new HashSet<IdentityId>(_mode.InvulnerableOwners);
        if (on ? safe.Add(_identity) : safe.Remove(_identity))
            _mode.InvulnerableOwners = safe;
        if (on)
            Hold(true); // (getting up from a seat lets go of it)
    }

    /// <summary>Whether what the tests build costs nothing.</summary>
    public void Creative(bool on)
    {
        var free = new HashSet<IdentityId>(_mode.CreativeOwners);
        if (on ? free.Add(_builder) : free.Remove(_builder))
            _mode.CreativeOwners = free;
    }

    public void GoHome()
    {
        Safe(_wasSafe);
        Creative(_wasFree);
        if (!_body.Gone())
        {
            Hold(false);
            _body.Data.Teleport(_from);
            _body.Data.TryWrite(default(RigidBodyData));
        }
        foreach (Entity one in _made.Where(one => !one.Gone()))
            _world.MarkEntityForClose(one);
    }
}
