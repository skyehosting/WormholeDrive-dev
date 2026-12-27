using System.Diagnostics;
using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Render.EngineComponents;
using Keen.VRage.Library.Filesystem;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using Task = Keen.VRage.Library.Threading.Task;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Takes the pictures the tests ask for, on the player's side of the game. It only lends the picture another place to look from while the
/// frame is set up, as the plugin itself does in a tunnel, and puts the game's own view back at once: nobody loses control of anything.
/// </summary>
internal sealed class Photographer(Session session)
{
    private const double LooksEvery = 0.25, Off = 1.5, GivesUp = 40;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Shot? _shot;
    private WorldTransform? _gamesOwn;
    private WorldTransform _lent;
    private double _wantedAt, _lookedAt, _allThereAt, _lastFrame, _slowest;
    private int _frames;
    private Task? _taking;
    private FileHandleWritable _file;

    /// <summary>Before the camera hands its place to the renderer.</summary>
    public void Before(CameraComponent camera)
    {
        _gamesOwn = null;
        double now = _clock.Elapsed.TotalSeconds;
        if (Album.Wanted != _shot)
        {
            (_shot, _taking, _lookedAt, _allThereAt, _frames, _slowest) = (Album.Wanted, null, 0, double.NaN, 0, 0);
            _wantedAt = now;
            camera.SetNextTransitionNonSmooth();
        }
        (double frame, _lastFrame) = (now - _lastFrame, now);
        if (_shot is not { Over: false } shot)
            return;
        if (now - _wantedAt > GivesUp + shot.Settles)
        {
            shot.Failed = "it took too long"; // (nobody may be left looking out of a camera whose test is gone)
            return;
        }
        if (Place(shot) is { } place)
        {
            _gamesOwn = camera.Entity.Data.GetWorldTransform();
            camera.Entity.Data.SetWorldTransform(in place);
            _lent = camera.Entity.Data.GetWorldTransform();
        }
        try
        {
            Work(shot, now, frame);
        }
        catch (Exception ex)
        {
            shot.Failed = ex.Message;
            Log.Write($"Self-test: the picture {shot.Name} can't be taken: {ex}");
        }
    }

    /// <summary>After that: the game goes on from its own view. Where the plugin has just put that back itself (its view lock, in a tunnel), it is left alone.</summary>
    public void After(CameraComponent camera)
    {
        if (_gamesOwn is { } own && camera.Entity.Data.GetWorldTransform().Position == _lent.Position)
            camera.Entity.Data.SetWorldTransform(in own);
        _gamesOwn = null;
    }

    private void Work(Shot shot, double now, double frame)
    {
        if (_taking is { } taking)
        {
            if (taking.IsCompleted)
                Keep(shot, taking);
            return;
        }
        if (double.IsNaN(_allThereAt))
        {
            if (now - _lookedAt < LooksEvery)
                return;
            _lookedAt = now;
            shot.Lacks = string.Join("; ", shot.Built.Select(Missing).Where(m => m.Length > 0));
            if (shot.Lacks.Length == 0)
                _allThereAt = now;
            return;
        }
        (_frames, _slowest) = (_frames + 1, Math.Max(_slowest, frame));
        if (now - _allThereAt < shot.Settles)
            return;
        shot.Pace = $"{_frames / (now - _allThereAt):0} frames a second, the slowest took {1000 * _slowest:0} ms";
        _file = FileSystem.Temp.GetFileHandleWritable($"wormhole-selftest-{Guid.NewGuid()}.jpg");
        Vector2I screen = RenderEngineComponent.Instance.RenderContracts.GetRenderSystem().DisplaySettings.Resolution;
        Vector2I? size = screen.Y > 900 ? new Vector2I((int)Math.Round(900.0 * screen.X / screen.Y), 900) : null;
        _taking = RenderEngineComponent.Instance.RenderContracts.GetMainTarget().TakeScreenshotAsync(_file, size, null, withoutUi: !shot.WithScreen);
    }

    private void Keep(Shot shot, Task taking)
    {
        taking.GetAwaiter().GetResult(); // (says so if it went wrong)
        Directory.CreateDirectory(Album.Folder);
        string made = _file.GetAbsolutePath(), kept = Path.Combine(Album.Folder, shot.Name + ".jpg");
        File.Copy(made, kept, overwrite: true);
        File.Delete(made);
        shot.File = kept;
    }

    /// <summary>Where the picture is taken from. Null: from the player's own eyes.</summary>
    private WorldTransform? Place(Shot shot)
    {
        if (shot.From is not { } from)
            return null;
        Vector3D at = shot.At;
        Vector3 up = Vector3.Up;
        if (shot.Aboard)
        {
            if (session.Get<ClientPlayersSessionComponent>()?.LocalPlayerController?.CameraSystem?.ObservedEntity?.GetTopLevelParent() is not { } ship || ship.Gone())
                return null;
            WorldTransform here = ship.Data.GetWorldTransform();
            (from, at) = (here.Position + Vector3D.Transform(from, here.Orientation), here.Position + Vector3D.Transform(at, here.Orientation));
            up = here.Orientation.GetUp();
        }
        return new WorldTransform(from, Engineer.Facing(at - from, up));
    }

    /// <summary>What is wrong with a grid on this screen, held against the server's: not there, somewhere else, or not all of it.</summary>
    private string Missing(Built built)
    {
        Entity? here = session.GetEntitiesOfType<CubeGridComponent>().Where(e => e.InWorld(session)).MinBy(e => (e.Data.GetWorldTransform().Position - built.At).LengthSquared());
        double off = here == null ? double.PositiveInfinity : (here.Data.GetWorldTransform().Position - built.At).Length();
        if (off > Off)
            return $"{built.Name} isn't on the screen where the server has it{(off < 1e6 ? $" (the nearest is {off:0.0} m off)" : "")}";
        int blocks = Yard.Blocks(here!);
        return blocks == built.Blocks ? "" : $"{built.Name} has {blocks} blocks on the screen, not {built.Blocks}";
    }
}
