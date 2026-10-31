namespace SkyshardsQuestMarkers.Mo2;

internal enum ModListEntryKind
{
    Enabled,
    Disabled,
    Separator,
    Unmanaged,
}

internal sealed record ModListEntry(string Name, ModListEntryKind Kind);

internal sealed record PluginListEntry(string FileName, bool IsActive);

internal enum FileProviderKind
{
    Overwrite,
    Mod,
    GameData,
}

/// <summary>A location that provides a given file in MO2's virtual Data folder.</summary>
internal sealed record FileProvider(string Name, FileProviderKind Kind, string FullPath);

/// <summary>An MO2 profile: mod priorities (<c>modlist.txt</c>) and plugin load order (<c>plugins.txt</c>).</summary>
internal sealed class Mo2Profile
{
    private const string SeparatorSuffix = "_separator";

    private Mo2Profile(string name, string directory, IReadOnlyList<ModListEntry> mods, IReadOnlyList<PluginListEntry> plugins)
    {
        Name = name;
        Directory = directory;
        Mods = mods;
        Plugins = plugins;
    }

    public string Name { get; }

    public string Directory { get; }

    /// <summary>Mods in <c>modlist.txt</c> order, i.e. highest priority (conflict winner) first.</summary>
    public IReadOnlyList<ModListEntry> Mods { get; }

    /// <summary>Plugins in load order.</summary>
    public IReadOnlyList<PluginListEntry> Plugins { get; }

    public IEnumerable<ModListEntry> EnabledMods => Mods.Where(m => m.Kind == ModListEntryKind.Enabled);

    public static Mo2Profile Load(string profileDirectory)
    {
        var modList = Path.Combine(profileDirectory, "modlist.txt");
        var pluginList = Path.Combine(profileDirectory, "plugins.txt");
        if (!File.Exists(modList) || !File.Exists(pluginList))
        {
            throw new PatcherException($"Profil MO2 incomplet (modlist.txt / plugins.txt) : {profileDirectory}");
        }

        return new Mo2Profile(
            Path.GetFileName(profileDirectory),
            profileDirectory,
            ParseModList(File.ReadLines(modList)),
            ParsePluginList(File.ReadLines(pluginList)));
    }

    public static IReadOnlyList<ModListEntry> ParseModList(IEnumerable<string> lines) =>
        lines.Select(l => l.Trim())
            .Where(l => l.Length > 1 && l[0] != '#')
            .Select(l => (Prefix: l[0], Name: l[1..]))
            .Select(e => new ModListEntry(e.Name, e switch
            {
                (_, var n) when n.EndsWith(SeparatorSuffix, StringComparison.OrdinalIgnoreCase) => ModListEntryKind.Separator,
                ('+', _) => ModListEntryKind.Enabled,
                ('*', _) => ModListEntryKind.Unmanaged,
                _ => ModListEntryKind.Disabled,
            }))
            .ToList();

    public static IReadOnlyList<PluginListEntry> ParsePluginList(IEnumerable<string> lines) =>
        lines.Select(l => l.Trim())
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l[0] == '*' ? new PluginListEntry(l[1..], true) : new PluginListEntry(l, false))
            .ToList();

    public bool IsPluginActive(string fileName) =>
        Plugins.Any(p => p.IsActive && string.Equals(p.FileName, fileName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Every location providing <paramref name="relativePath"/>, conflict winner first:
    /// overwrite, then enabled mods by descending priority, then the game's Data folder.
    /// </summary>
    public IReadOnlyList<FileProvider> FindProviders(Mo2Instance instance, string relativePath)
    {
        var providers = new List<FileProvider>();

        var overwrite = Path.Combine(instance.OverwriteDirectory, relativePath);
        if (File.Exists(overwrite))
        {
            providers.Add(new FileProvider("Overwrite", FileProviderKind.Overwrite, overwrite));
        }

        providers.AddRange(EnabledMods
            .Select(m => new FileProvider(m.Name, FileProviderKind.Mod, Path.Combine(instance.ModsDirectory, m.Name, relativePath)))
            .Where(p => File.Exists(p.FullPath)));

        var gameData = Path.Combine(instance.GamePath, "Data", relativePath);
        if (File.Exists(gameData))
        {
            providers.Add(new FileProvider("Data (jeu)", FileProviderKind.GameData, gameData));
        }

        return providers;
    }
}
