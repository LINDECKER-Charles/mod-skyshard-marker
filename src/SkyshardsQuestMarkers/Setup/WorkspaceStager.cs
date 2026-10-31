using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SkyshardsQuestMarkers.Setup;

/// <summary>Copies the Skyshards plugin(s) into <c>work/</c> and snapshots the detected environment.</summary>
internal static class WorkspaceStager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Stages every provider of Skyshards.esp under <c>work/plugins/&lt;mod&gt;/</c>, winner first.</summary>
    public static IReadOnlyList<StagedPlugin> Stage(Workspace workspace, ResolvedEnvironment environment)
    {
        Directory.CreateDirectory(workspace.StagedPluginsDirectory);
        return environment.SkyshardsPluginProviders
            .Select((provider, rank) =>
            {
                var target = Path.Combine(workspace.StagedPluginsDirectory, SanitizeFolderName(provider.Name), ResolvedEnvironment.SkyshardsPluginName);
                CopyIfChanged(provider.FullPath, target);
                return new StagedPlugin(provider.Name, provider.FullPath, target, FileHash.Sha256(target), IsWinner: rank == 0);
            })
            .ToList();
    }

    /// <summary>Stages the file given with <c>--base</c> in place of the MO2 providers.</summary>
    public static StagedPlugin StageCustomBase(Workspace workspace, string path)
    {
        var source = Path.GetFullPath(path);
        if (!File.Exists(source))
        {
            throw new PatcherException($"--base : {source} introuvable.");
        }

        CopyIfChanged(source, workspace.CustomBaseCopy);
        return new StagedPlugin("--base", source, workspace.CustomBaseCopy, FileHash.Sha256(workspace.CustomBaseCopy), IsWinner: false);
    }

    public static void WriteSnapshot(Workspace workspace, ResolvedEnvironment environment, IReadOnlyList<StagedPlugin> staged, PapyrusSources? sources)
    {
        var snapshot = new
        {
            mo2 = new
            {
                ini = environment.Instance.IniPath,
                gameName = environment.Instance.GameName,
                baseDirectory = environment.Instance.BaseDirectory,
                modsDirectory = environment.Instance.ModsDirectory,
                downloadsDirectory = environment.Instance.DownloadsDirectory,
                profilesDirectory = environment.Instance.ProfilesDirectory,
                overwriteDirectory = environment.Instance.OverwriteDirectory,
                profile = environment.Profile.Name,
            },
            game = new
            {
                path = environment.Game.GamePath,
                exeVersion = environment.Game.ExeVersion.ToString(),
                autoHeaderVersion = environment.Game.PluginHeaderVersion.ToString("0.00", CultureInfo.InvariantCulture),
            },
            skyshardsPlugin = new
            {
                active = environment.SkyshardsPluginActive,
                providers = staged.Select(s => new
                {
                    mod = s.ProviderName,
                    path = s.SourcePath,
                    winner = s.IsWinner,
                    sha256 = s.Sha256,
                    stagedCopy = Path.GetRelativePath(workspace.RepoRoot, s.StagedPath),
                }),
            },
            relatedMods = environment.RelatedMods,
            dependentPlugins = environment.DependentPlugins,
            papyrusSources = sources is null ? null : new
            {
                repository = sources.Repository,
                clone = Path.GetRelativePath(workspace.RepoRoot, sources.CloneDirectory),
                scripts = Path.GetRelativePath(workspace.RepoRoot, sources.ScriptsDirectory),
                revision = sources.Revision,
            },
        };

        Directory.CreateDirectory(workspace.WorkDirectory);
        File.WriteAllText(workspace.EnvironmentFile, JsonSerializer.Serialize(snapshot, JsonOptions));
    }

    private static void CopyIfChanged(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (File.Exists(target) && FileHash.Sha256(target) == FileHash.Sha256(source))
        {
            return;
        }

        File.Copy(source, target, overwrite: true);
    }

    private static string SanitizeFolderName(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}

/// <param name="ProviderName">MO2 mod folder that ships the file, or <c>--base</c>.</param>
internal sealed record StagedPlugin(string ProviderName, string SourcePath, string StagedPath, string Sha256, bool IsWinner);
