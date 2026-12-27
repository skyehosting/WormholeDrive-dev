using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Respawn;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Threading;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>
/// A second player, made up: a body and an identity of their own, whom the plugin (and nobody but the plugin) takes for somebody connected.
/// What the server tells them is kept here instead of sent, so a test can read what they would see and hear.
/// </summary>
internal sealed class Stranger : IDisposable
{
    private readonly Session _world;
    private readonly Backstage _behind;
    private readonly List<News> _told = [];

    public Stranger(Bench on, Vector3D at, Vector3D lookAt)
    {
        _world = on.World;
        Identity = _world.Get<IdentitiesSessionComponent>().AllocateIdentity();
        Body = _world.Get<RespawnSessionComponent>().CreateCharacterAtPoint(Identity, new WorldTransform(at, Engineer.Facing(lookAt - at)));
        _behind = new Backstage(_world);
        Who = _behind.WhoIs(MadeUp.Add(this));
    }

    public Entity Body { get; }
    public IdentityId Identity { get; }
    public Asker Who { get; }
    /// <summary>Whether they and the player are in one faction.</summary>
    public bool Friend { get; set; }

    /// <summary>All the server has told them since the last <see cref="Forget"/>.</summary>
    public IReadOnlyList<News> Told
    {
        get
        {
            lock (_told)
                return [.. _told];
        }
    }

    public void Hears(string json)
    {
        if (News.Parse(json) is { } news)
            lock (_told)
                _told.Add(news);
    }

    public void Forget()
    {
        lock (_told)
            _told.Clear();
    }

    public void Go(Vector3D to, Vector3D lookAt)
    {
        Body.Data.Teleport(new WorldTransform(to, Engineer.Facing(lookAt - to)));
        Body.Data.TryWrite(default(RigidBodyData));
    }

    public void Sit(Placed seat) => (_seat = seat.Get<SeatComponent>()).TrySetPilotAsync(Body).SkipWait();
    public bool Sits => _seat is { } seat && !Body.Gone() && seat.Entity != null && !seat.Entity.Gone() && seat.Pilot == Body;
    private SeatComponent? _seat;

    /// <summary>Everything they have been told in a text on their screen.</summary>
    public string Read => string.Join(" | ", Told.Where(n => n.Notice != null).Select(n => n.Notice!.Text));

    /// <summary>Presses a button of a drive's panel: all the server asks of a player who is connected is asked of them.</summary>
    public void Press(WormholeDriveComponent drive, string what, string? id = null, string? name = null) => _behind.AskAs(Who, drive, new Request(what) { Id = id, Name = name });

    /// <summary>The game kills a character whose player isn't there after a while.</summary>
    public void KeepAwake() => Engineer.KeepAwake(Body);

    public void Dispose()
    {
        MadeUp.Remove(this);
        _leaving.Add(this);
        Leave();
    }

    private static readonly List<Stranger> _leaving = [];

    /// <summary>
    /// Takes those a test is done with out of the world, once they have got up: the game fails over a body that is gone from its seat.
    /// To be called until all have left, before the ships they sit in are taken away.
    /// </summary>
    public static bool Leave()
    {
        foreach (Stranger one in _leaving.ToList())
        {
            if (one.Sits)
            {
                one._up = 0;
                one._seat!.TryClearPilotAsync().SkipWait();
            }
            else if (one.Body.Gone())
                _leaving.Remove(one);
            else if (one._up++ > 30) // (getting up takes a few steps; the seat's own work on them has to be over)
                one._world.MarkEntityForClose(one.Body);
        }
        return _leaving.Count == 0;
    }

    private int _up;
}
