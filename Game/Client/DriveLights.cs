using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The lights of the drives with models of our own, on this player's screen, and their hum. The server says what each shows (<see cref="DriveLightNews"/>);
/// each drive it speaks of wears a material of its own that does (<see cref="LightShader"/>). Until the shader for it is compiled, and where
/// it can't be, a drive wears one of the content's own, a picture in the colour of its state; and with no word from the server the dark one.
/// </summary>
internal sealed class DriveLights(Session session, SoundBoard sounds) : IDisposable
{
    /// <summary>What a drive's lights wear without the shader (tools/content/drives/surfaces.py).</summary>
    private static readonly Dictionary<Lamp, Guid> Pictures = new()
    {
        [Lamp.Off] = new("cba0f018-5488-5dfd-acae-7b40592c7d1d"), [Lamp.Ready] = new("237fb93c-6669-5eed-ab85-bed51a4b0197"),
        [Lamp.Active] = new("26dfe454-3b06-539e-be5c-d58fac55710d"), [Lamp.Recharging] = new("f681c6b9-f297-572b-ad68-71680690d902"),
    };
    private const double MovesWithin = 250; // m: from further off the few centimetres that plates breathe aren't seen
    private const double Wide = 40; // m: behind the camera by more than this, nothing of a drive is in the picture
    private const double SamePlace = 0.3; // m in the grid: the smallest of these drives is five times as wide

    private sealed class Known
    {
        public required DriveLightNews News;
        public double Until;
        public LitDrive? Drive;
        public SoundBoard.Voice? Hum;
        /// <summary>Its lights have failed: it keeps the dark ones of its model for as long as it is heard of.</summary>
        public bool Failed;
    }

    private readonly Dictionary<string, Known> _all = new();
    private readonly EachInTurn<string, Known> _inTurn = new(GiveUp);
    private double _now;
    private LightShader? _shader;
    private bool _broken;

    /// <summary>As a world is shown: the game compiles the shader, which can take a while the first time.</summary>
    /// <param name="shaders">Whether this game takes shaders of ours at all.</param>
    public void Prepare(bool shaders)
    {
        if (_broken || _shader != null)
            return;
        try
        {
            if (!shaders)
                throw new NotSupportedException("no shader of this plugin is used here");
            _shader = new LightShader(Picture(Lamp.Ready) ?? throw new NotSupportedException("the plugin's content isn't loaded"));
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    public void Hear(DriveLightNews news, double now)
    {
        if (!_all.TryGetValue(news.Drive, out Known? one))
            _all[news.Drive] = one = new Known { News = news };
        (one.News, one.Until) = (news, now + DriveLightNews.Lasts);
        if (!one.Failed && one.Drive is not { Gone: false })
            _inTurn.Do([new(news.Drive, one)], now, (_, _) => TakeHold(one));
    }

    private void TakeHold(Known one)
    {
        if (Find(one.News) is not { } drive || drive.Look is not { } look)
            return;
        one.Drive?.Dispose();
        one.Drive = new LitDrive(drive.Entity, look);
    }

    /// <param name="eye">Where the player's camera is, and which way it looks.</param>
    public void Tick(double now, float volume, WorldTransform eye)
    {
        _now = now;
        try
        {
            _shader?.Ask(now);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        Vector3D ahead = eye.Orientation.GetForward();
        _inTurn.Do(_all.ToList(), now, (id, one) =>
        {
            if (now > one.Until || one.Drive is { Gone: true })
            {
                _all.Remove(id); // (one that is only out of sight for a moment is heard of again)
                Forget(one);
                return;
            }
            if (one.Drive is not { } drive)
                return;
            var light = new DriveLight(one.News.Lamp, one.News.Full, one.News.Km);
            Vector3D there = drive.Place - eye.Position;
            drive.Show(light, _shader is { Ready: true } ? _shader : null, Picture, now, seen: there.LengthSquared() < MovesWithin * MovesWithin && Vector3D.Dot(there, ahead) > -Wide);
            Sound(one, drive, light.Lamp, volume);
        });
    }

    /// <summary>A drive whose lights fail, after an update of the game perhaps, goes without: everything else is shown as before.</summary>
    private static void GiveUp(string id, Known one, Exception why, bool says)
    {
        if (says)
            Log.Write($"The lights of drive {id} can't be shown here, so it stays dark: {why}");
        one.Failed = true;
        try
        {
            Forget(one);
        }
        catch (Exception)
        {
            // (what fails to be shown may fail to be taken off as well)
        }
        (one.Drive, one.Hum) = (null, null);
    }

    /// <summary>The drive the server speaks of, as this game has it. Its place in its grid is the same in both, wherever the ship is by now.</summary>
    private WormholeDriveComponent? Find(DriveLightNews news)
    {
        var taken = _all.Values.Select(k => k.Drive?.Block).ToHashSet();
        return session.GetEntitiesOfType<WormholeDriveComponent>().Where(e => !e.Gone() && !taken.Contains(e)).Select(e => e.TryGet<WormholeDriveComponent>()).OfType<WormholeDriveComponent>()
            .Where(d => d.Look != null && (d.InGrid - (Vector3D)news.InGrid).LengthSquared() < SamePlace * SamePlace)
            .OrderBy(d => d.GateId == news.Drive ? 0 : 1).ThenBy(d => (d.Entity.Data.GetWorldTransform().Position - (Vector3D)news.At).LengthSquared()).FirstOrDefault();
    }

    private static PBRMaterialDefinition? Picture(Lamp lamp) =>
        Singleton<DefinitionManager>.Instance.TryGetDefinition<PBRMaterialDefinition>(Pictures[lamp], out PBRMaterialDefinition? picture) ? picture : null;

    private void Sound(Known one, LitDrive drive, Lamp lamp, float volume)
    {
        float loud = (float)drive.Look.Loud(lamp) * volume;
        if (one.Hum == null && loud > 0)
            one.Hum = sounds.Play("hum", drive.Place, loud, loop: true, near: 1.5f, reach: (float)drive.Look.Heard, fadeIn: 1f);
        if (one.Hum == null)
            return;
        one.Hum.Place = drive.Place;
        one.Hum.SetVolume(loud);
    }

    /// <summary>The drives stay lit, by the content's own pictures.</summary>
    private void Fail(Exception why)
    {
        if (!_broken)
            Log.Write($"The mirrors of the drives show as still pictures here: {why.Message}.");
        _broken = true;
        _inTurn.Do(_all, _now, (_, one) => one.Drive?.TakeOff());
        LightShader? shader = _shader;
        _shader = null;
        shader?.Dispose();
    }

    private static void Forget(Known one)
    {
        one.Hum?.FadeOut(0.5f);
        one.Drive?.Dispose();
    }

    public void Dispose()
    {
        _inTurn.Do(_all, _now, (_, one) => Forget(one));
        _all.Clear();
        _shader?.Dispose(); // (last: no drive may wear it any more)
        (_shader, _broken) = (null, true);
    }
}
