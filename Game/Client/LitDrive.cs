using System.Collections.Immutable;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Model;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Materials;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>One drive whose lights we have hold of: what they wear in place of the dark ones its model has.</summary>
internal sealed class LitDrive(Entity block, DriveLook look) : IDisposable
{
    /// <summary>What our models call the part that glows, and what it is called in each piece of a broken one. (Names a model doesn't have are passed over.)</summary>
    private const string Part = "VesperLight";
    private const int MostPieces = 24;
    private static readonly ImmutableArray<StringId> Parts =
        [StringId.Get(Part), .. Enumerable.Range(1, MostPieces).Select(i => StringId.Get($"Fracture_{i:00}_Hide-{Part}"))];

    private RuntimeMaterialHandle<LCDMaterialDefinition>? _own;
    private MaterialDefinition? _worn;

    public Entity Block => block;
    public DriveLook Look => look;
    public bool Gone => block.Gone();
    public Vector3D Place => block.Data.GetWorldTransform().Position;

    /// <param name="shader">Null while it can't be used: then it wears the <paramref name="picture"/>.</param>
    public void Show(DriveLight light, LightShader? shader, MaterialDefinition? picture)
    {
        if (shader == null)
        {
            Wear(picture);
            return;
        }
        RuntimeMaterialHandle<LCDMaterialDefinition> own = _own ??= shader.Make(look);
        LightShader.Show(own.Material, light, look);
        Wear(own.Material);
    }

    /// <summary>Back to what its model has; what it wore is given back to the renderer.</summary>
    public void TakeOff()
    {
        Wear(null);
        _own?.Dispose();
        _own = null;
    }

    private void Wear(MaterialDefinition? material)
    {
        if (ReferenceEquals(_worn, material) || Gone || block.TryGet<BlockRenderComponent>() is not { } drawn || block.TryGet<BlockModelComponent>() is not { } model)
            return;
        _worn = material;
        if (material == null)
        {
            drawn.SetMaterialReplacements(this, null);
            return;
        }
        ImmutableArray<MeshPartMaterialPair> all = [.. Parts.Select(p => new MeshPartMaterialPair(p, material))];
        var whole = model.Definition.Model;
        var broken = model.Definition.GetFracturedVersion(whole);
        drawn.SetMaterialReplacements(this, new Dictionary<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>
        {
            [whole] = all, [broken] = all, [model.Definition.GetDamagedVersion(whole)] = all, [model.Definition.GetDamagedVersion(broken)] = all,
        });
    }

    public void Dispose() => TakeOff();
}
