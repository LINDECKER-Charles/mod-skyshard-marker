using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;

namespace SkyshardsQuestMarkers.Plugins;

/// <summary>
/// Read-only overlays of the official masters and of the Skyshards working copy, with a link cache resolving
/// in that load order.
/// </summary>
internal sealed class PluginContext : IDisposable
{
    public static readonly ModKey SkyrimEsm = ModKey.FromFileName("Skyrim.esm");
    public static readonly ModKey UpdateEsm = ModKey.FromFileName("Update.esm");
    public static readonly ModKey DawnguardEsm = ModKey.FromFileName("Dawnguard.esm");
    public static readonly ModKey HearthFiresEsm = ModKey.FromFileName("HearthFires.esm");
    public static readonly ModKey DragonbornEsm = ModKey.FromFileName("Dragonborn.esm");
    public static readonly ModKey SkyshardsEsp = ModKey.FromFileName("Skyshards.esp");

    /// <summary>Hard-coded engine form: referenced by plugins but never stored as a record.</summary>
    public static readonly FormKey PlayerRef = new(SkyrimEsm, 0x14);

    /// <summary>Masters every Skyrim SE install loads first, in load order; only Skyrim.esm is mandatory.</summary>
    private static readonly ModKey[] OfficialMasters = [SkyrimEsm, UpdateEsm, DawnguardEsm, HearthFiresEsm, DragonbornEsm];

    /// <summary>Skyshards riddles are English: localized names (places, map markers) are read in English.</summary>
    private static readonly BinaryReadParameters ReadParameters = new() { StringsParam = new StringsReadParameters { TargetLanguage = Language.English } };

    private readonly List<ISkyrimModDisposableGetter> _mods;

    private PluginContext(List<ISkyrimModDisposableGetter> mods, ISkyrimModDisposableGetter skyshards)
    {
        _mods = mods;
        Skyshards = skyshards;
        Vanilla = mods.Where(m => m != skyshards).ToList();
        LinkCache = mods.ToImmutableLinkCache();
    }

    public ISkyrimModGetter Skyshards { get; }

    /// <summary>Official masters present, in load order (Skyrim.esm first, then Update.esm and the DLC masters).</summary>
    public IReadOnlyList<ISkyrimModGetter> Vanilla { get; }

    public ILinkCache<ISkyrimMod, ISkyrimModGetter> LinkCache { get; }

    public static PluginContext Open(string skyshardsPath, string gameDataPath)
    {
        var mods = new List<ISkyrimModDisposableGetter>();
        try
        {
            mods.Add(OpenOverlay(SkyrimEsm, Path.Combine(gameDataPath, SkyrimEsm.FileName)));
            foreach (var master in OfficialMasters.Skip(1))
            {
                var path = Path.Combine(gameDataPath, master.FileName);
                if (File.Exists(path))
                {
                    mods.Add(OpenOverlay(master, path));
                }
            }

            var skyshards = OpenOverlay(SkyshardsEsp, skyshardsPath);
            mods.Add(skyshards);
            return new PluginContext(mods, skyshards);
        }
        catch
        {
            mods.ForEach(m => m.Dispose());
            throw;
        }
    }

    public static ISkyrimModDisposableGetter OpenOverlay(ModKey modKey, string path)
    {
        if (!File.Exists(path))
        {
            throw new PatcherException($"Plugin introuvable : {path}");
        }

        return SkyrimMod.CreateFromBinaryOverlay(new ModPath(modKey, path), SkyrimRelease.SkyrimSE, ReadParameters);
    }

    public string? EditorIdOf(FormKey formKey) =>
        LinkCache.TryResolve<ISkyrimMajorRecordGetter>(formKey, out var record) ? record.EditorID : null;

    public void Dispose() => _mods.ForEach(m => m.Dispose());
}
