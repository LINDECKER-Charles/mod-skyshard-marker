namespace SkyshardsQuestMarkers.Mo2;

/// <summary>Directories and settings of a Mod Organizer 2 instance, resolved from its <c>ModOrganizer.ini</c>.</summary>
internal sealed record Mo2Instance(
    string IniPath,
    string GameName,
    string GamePath,
    string SelectedProfile,
    string BaseDirectory,
    string ModsDirectory,
    string DownloadsDirectory,
    string ProfilesDirectory,
    string OverwriteDirectory)
{
    public const string IniFileName = "ModOrganizer.ini";
    private const string BaseDirToken = "%BASE_DIR%";

    public string ProfileDirectory => Path.Combine(ProfilesDirectory, SelectedProfile);

    public static Mo2Instance Load(string iniPath)
    {
        var ini = QtIni.Load(iniPath);
        var instanceDirectory = Path.GetDirectoryName(Path.GetFullPath(iniPath))
            ?? throw new PatcherException($"Dossier d'instance MO2 introuvable pour {iniPath}.");

        var baseDirectory = NormalizePath(ini.Get("Settings", "base_directory") ?? instanceDirectory);

        string Directory(string key, string defaultName)
        {
            var configured = ini.Get("Settings", key) ?? Path.Combine(BaseDirToken, defaultName);
            return NormalizePath(configured.Replace(BaseDirToken, baseDirectory, StringComparison.OrdinalIgnoreCase));
        }

        var gamePath = ini.Get("General", "gamePath")
            ?? throw new PatcherException($"Clé [General] gamePath absente de {iniPath}.");

        return new Mo2Instance(
            IniPath: Path.GetFullPath(iniPath),
            GameName: ini.Get("General", "gameName") ?? string.Empty,
            GamePath: NormalizePath(gamePath),
            SelectedProfile: ini.Get("General", "selected_profile") ?? "Default",
            BaseDirectory: baseDirectory,
            ModsDirectory: Directory("mod_directory", "mods"),
            DownloadsDirectory: Directory("download_directory", "downloads"),
            ProfilesDirectory: Directory("profiles_directory", "profiles"),
            OverwriteDirectory: Directory("overwrite_directory", "overwrite"));
    }

    /// <summary>Global instances live in <c>%LOCALAPPDATA%\ModOrganizer\&lt;instance&gt;\ModOrganizer.ini</c>.</summary>
    public static IReadOnlyList<string> FindGlobalInstanceInis(string localAppDataPath)
    {
        var root = Path.Combine(localAppDataPath, "ModOrganizer");
        if (!System.IO.Directory.Exists(root))
        {
            return [];
        }

        return System.IO.Directory.EnumerateDirectories(root)
            .Select(dir => Path.Combine(dir, IniFileName))
            .Where(File.Exists)
            .ToList();
    }

    private static string NormalizePath(string path) =>
        Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar)).TrimEnd(Path.DirectorySeparatorChar);
}
