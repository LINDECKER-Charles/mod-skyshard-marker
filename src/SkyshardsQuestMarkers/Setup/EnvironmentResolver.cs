using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Masters;
using SkyshardsQuestMarkers.Game;
using SkyshardsQuestMarkers.Mo2;

namespace SkyshardsQuestMarkers.Setup;

/// <summary>
/// Step 0: locates the MO2 instance that manages Skyrim SE with Skyshards installed, then reads (never writes)
/// its profile, the game build and every plugin related to Skyshards.
/// </summary>
internal static class EnvironmentResolver
{
    private const string SkyrimSpecialEdition = "Skyrim Special Edition";
    private static readonly string[] PluginExtensions = [".esp", ".esm", ".esl"];

    public static ResolvedEnvironment Resolve(string? mo2IniOverride, string? profileOverride)
    {
        var instance = SelectInstance(mo2IniOverride);
        var profileName = profileOverride ?? instance.SelectedProfile;
        var profile = Mo2Profile.Load(Path.Combine(instance.ProfilesDirectory, profileName));
        var game = GameInstallation.Load(instance.GamePath);

        var providers = profile.FindProviders(instance, ResolvedEnvironment.SkyshardsPluginName);
        if (providers.Count == 0)
        {
            throw new PatcherException(
                $"{ResolvedEnvironment.SkyshardsPluginName} n'est fourni par aucun mod activé du profil « {profile.Name} ».");
        }

        return new ResolvedEnvironment(
            instance,
            profile,
            game,
            FindRelatedMods(instance, profile),
            providers,
            profile.IsPluginActive(ResolvedEnvironment.SkyshardsPluginName),
            FindDependentPlugins(instance, profile));
    }

    private static Mo2Instance SelectInstance(string? iniOverride)
    {
        if (iniOverride is not null)
        {
            return Mo2Instance.Load(iniOverride);
        }

        var inis = Mo2Instance.FindGlobalInstanceInis(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        var candidates = inis
            .Select(Mo2Instance.Load)
            .Where(i => i.GameName.StartsWith(SkyrimSpecialEdition, StringComparison.OrdinalIgnoreCase))
            .Where(i => Directory.Exists(i.ModsDirectory) && EnumerateSkyshardsModFolders(i).Any())
            .OrderByDescending(i => File.GetLastWriteTimeUtc(i.IniPath))
            .ToList();

        if (candidates.Count == 0)
        {
            throw new PatcherException(
                "Aucune instance MO2 globale gérant Skyrim SE avec Skyshards installé. Instances examinées : "
                + (inis.Count == 0 ? "aucune" : string.Join(", ", inis))
                + ". Passer --mo2-ini <chemin de ModOrganizer.ini> pour une instance portable.");
        }

        if (candidates.Count > 1)
        {
            Log.Warn($"{candidates.Count} instances éligibles ; sélection de la plus récemment utilisée : {candidates[0].IniPath}");
        }

        return candidates[0];
    }

    private static IEnumerable<string> EnumerateSkyshardsModFolders(Mo2Instance instance) =>
        Directory.EnumerateDirectories(instance.ModsDirectory).Where(dir =>
            ReadMeta(dir).NexusModId == ResolvedEnvironment.SkyshardsNexusModId
            || File.Exists(Path.Combine(dir, ResolvedEnvironment.SkyshardsPluginName)));

    private static List<RelatedModFolder> FindRelatedMods(Mo2Instance instance, Mo2Profile profile)
    {
        var enabled = profile.EnabledMods.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Directory.EnumerateDirectories(instance.ModsDirectory)
            .Select(dir => (Dir: dir, Name: Path.GetFileName(dir), Meta: ReadMeta(dir)))
            .Where(m => m.Meta.NexusModId == ResolvedEnvironment.SkyshardsNexusModId
                        || m.Name.Contains("skyshard", StringComparison.OrdinalIgnoreCase)
                        || File.Exists(Path.Combine(m.Dir, ResolvedEnvironment.SkyshardsPluginName)))
            .Select(m => new RelatedModFolder(m.Name, m.Meta.Version, m.Meta.NexusModId, enabled.Contains(m.Name), ListPlugins(m.Dir)))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Scans the conflict-winning copy of every plugin visible to the profile for a Skyshards.esp master.</summary>
    private static List<DependentPlugin> FindDependentPlugins(Mo2Instance instance, Mo2Profile profile)
    {
        var sources = new List<(string Name, string Directory)> { ("Overwrite", instance.OverwriteDirectory) };
        sources.AddRange(profile.EnabledMods.Select(m => (m.Name, Path.Combine(instance.ModsDirectory, m.Name))));
        sources.Add(("Data (jeu)", Path.Combine(instance.GamePath, "Data")));

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dependents = new List<DependentPlugin>();
        foreach (var (name, directory) in sources)
        {
            foreach (var plugin in ListPlugins(directory).Where(seen.Add))
            {
                var path = Path.Combine(directory, plugin);
                var masters = TryReadMasters(path);
                if (masters.Any(m => string.Equals(m, ResolvedEnvironment.SkyshardsPluginName, StringComparison.OrdinalIgnoreCase)))
                {
                    dependents.Add(new DependentPlugin(plugin, name, path, profile.IsPluginActive(plugin), masters));
                }
            }
        }

        return dependents;
    }

    private static List<string> TryReadMasters(string pluginPath)
    {
        try
        {
            return MasterReferenceCollection
                .FromPath(new ModPath(pluginPath), GameRelease.SkyrimSE, fileSystem: null)
                .Masters.Select(m => m.Master.FileName.String)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Log.Warn($"En-tête illisible, ignoré : {pluginPath} ({ex.Message})");
            return [];
        }
    }

    private static List<string> ListPlugins(string directory) =>
        !Directory.Exists(directory)
            ? []
            : Directory.EnumerateFiles(directory)
                .Where(f => PluginExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Select(f => Path.GetFileName(f))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();

    private static (string? NexusModId, string? Version) ReadMeta(string modDirectory)
    {
        var meta = Path.Combine(modDirectory, "meta.ini");
        if (!File.Exists(meta))
        {
            return (null, null);
        }

        var ini = QtIni.Load(meta);
        return (ini.Get("General", "modid"), ini.Get("General", "version"));
    }
}
