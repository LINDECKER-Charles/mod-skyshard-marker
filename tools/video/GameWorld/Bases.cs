using System.Drawing;
using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace GameWorld;

/// <summary>Records that references, landscape and grass point at, each from the last plugin that changes it.</summary>
internal sealed class Bases(IReadOnlyList<ISkyrimModDisposableGetter> mods)
{
    private const int MarkerFlag = 0x0080_0000;
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly Dictionary<FormKey, IMajorRecordGetter> _records = Winners(mods);
    private readonly Dictionary<FormKey, int> _objects = [];
    private readonly List<object> _objectList = [];
    private readonly Dictionary<FormKey, int> _landTextures = [];
    private readonly List<object> _landTextureList = [];

    /// <summary>Index of a placeable object in bases.json; -1 for what the game never draws.</summary>
    public int Object(FormKey key)
    {
        if (_objects.TryGetValue(key, out var index))
        {
            return index;
        }
        index = -1;
        if (_records.TryGetValue(key, out var record) && record is IModeledGetter or ILightGetter && !IsMarker(record))
        {
            index = _objectList.Count;
            _objectList.Add(Describe(record));
        }
        return _objects[key] = index;
    }

    public int LandTexture(FormKey key)
    {
        if (_landTextures.TryGetValue(key, out var index))
        {
            return index;
        }
        index = _landTextureList.Count;
        var record = _records.GetValueOrDefault(key) as ILandscapeTextureGetter;
        _landTextureList.Add(new
        {
            id = record?.EditorID,
            textures = Textures(record?.TextureSet.FormKeyNullable),
            grass = record?.Grasses.Select(g => _records.GetValueOrDefault(g.FormKey)).OfType<IGrassGetter>().Select(g => new
            {
                id = g.EditorID, model = g.Model?.File.DataRelativePath.Path, g.Density, g.MinSlope, g.MaxSlope, g.UnitsFromWater,
                waterRule = g.UnitsFromWaterType.ToString(), g.PositionRange, g.HeightRange, g.ColorRange, g.WavePeriod,
                flags = g.Flags.ToString(),
            }),
        });
        return _landTextures[key] = index;
    }

    public void Write(string output) => File.WriteAllText(Path.Combine(output, "bases.json"),
        JsonSerializer.Serialize(new { objects = _objectList, landTextures = _landTextureList },
            CamelCase));

    private object Describe(IMajorRecordGetter record)
    {
        var model = (record as IModeledGetter)?.Model;
        var material = record is IStaticGetter s ? _records.GetValueOrDefault(s.Material.FormKey) as IMaterialObjectGetter : null;
        return new
        {
            form = record.FormKey.ToString(),
            id = record.EditorID,
            type = record.Registration.ClassType.Name,
            model = model?.File.DataRelativePath.Path,
            swaps = model?.AlternateTextures?.Select(a => new { a.Name, a.Index, textures = Textures(a.NewTexture.FormKey) }),
            distant = (record as IStaticGetter)?.Lod?.Level0?.DataRelativePath.Path,
            maxAngle = (record as IStaticGetter)?.MaxAngle,
            material = material is null ? null : new
            {
                id = material.EditorID, model = material.Model?.File.DataRelativePath.Path, material.FalloffScale, material.FalloffBias,
                material.NoiseUvScale, material.MaterialUvScale, material.NormalDampener, colour = Rgb(material.SinglePassColor),
                flags = material.Flags.ToString(), snow = material.HasSnow,
            },
            light = record is ILightGetter l
                ? new { l.Radius, colour = Rgb(l.Color), fade = l.FadeValue, flags = l.Flags.ToString(), l.FOV, l.FalloffExponent }
                : null,
            water = record is IActivatorGetter a2 ? Water(a2.WaterType.FormKeyNullable) : null,
        };
    }

    private object? Water(FormKey? key) => key is { } k && _records.GetValueOrDefault(k) is IWaterGetter w
        ? new { id = w.EditorID, shallow = Rgb(w.ShallowColor), deep = Rgb(w.DeepColor), reflection = Rgb(w.ReflectionColor) }
        : null;

    private string?[]? Textures(FormKey? key) => key is { } k && _records.GetValueOrDefault(k) is ITextureSetGetter t
        ? [t.Diffuse?.DataRelativePath.Path, t.NormalOrGloss?.DataRelativePath.Path]
        : null;

    private static int[] Rgb(Color c) => [c.R, c.G, c.B];

    /// <summary>What only the editor shows: flagged statics, and the models named marker_x, markers\... (not a grave marker).</summary>
    private static bool IsMarker(IMajorRecordGetter record) =>
        ((record.MajorRecordFlagsRaw & MarkerFlag) != 0 && record is IStaticGetter)
        || (record as IModeledGetter)?.Model?.File.DataRelativePath.Path.Split('\\')
            .Any(part => part.StartsWith("marker", StringComparison.OrdinalIgnoreCase)) == true;

    private static Dictionary<FormKey, IMajorRecordGetter> Winners(IReadOnlyList<ISkyrimModDisposableGetter> mods)
    {
        var records = new Dictionary<FormKey, IMajorRecordGetter>();
        foreach (var mod in mods)
        {
            IEnumerable<IEnumerable<IMajorRecordGetter>> groups =
            [
                mod.Statics, mod.MoveableStatics, mod.Trees, mod.Florae, mod.Activators, mod.Furniture, mod.Containers, mod.Doors,
                mod.Lights, mod.MiscItems, mod.Ingredients, mod.Ingestibles, mod.Weapons, mod.Armors, mod.Books, mod.TalkingActivators,
                mod.Ammunitions, mod.SoulGems, mod.LandscapeTextures, mod.TextureSets, mod.Grasses, mod.MaterialObjects, mod.Waters,
            ];
            foreach (var record in groups.SelectMany(g => g))
            {
                records[record.FormKey] = record;
            }
        }
        return records;
    }
}
