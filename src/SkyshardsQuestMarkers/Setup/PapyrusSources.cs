using System.ComponentModel;
using System.Diagnostics;

namespace SkyshardsQuestMarkers.Setup;

/// <param name="CloneDirectory">Local clone, under <c>work/</c>.</param>
/// <param name="ScriptsDirectory">Folder holding the <c>.psc</c> files.</param>
internal sealed record PapyrusSources(string Repository, string CloneDirectory, string ScriptsDirectory, string Revision);

/// <summary>Clones the Skyshards Papyrus sources (GPL-3.0) into <c>work/</c>: SE repository first, legacy one as fallback.</summary>
internal static class PapyrusSourcesFetcher
{
    public static readonly IReadOnlyList<string> Repositories =
    [
        "https://github.com/Deadmano/skyrim-se-skyshards",
        "https://github.com/Deadmano/skyrim-dmn-skyshards",
    ];

    private const string MarkerScript = "DMN_SkyshardsFunctions.psc";
    private static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(5);

    /// <returns><c>null</c> when no repository is available (offline, git missing).</returns>
    public static PapyrusSources? Ensure(Workspace workspace)
    {
        Directory.CreateDirectory(workspace.WorkDirectory);
        foreach (var repository in Repositories)
        {
            var clone = Path.Combine(workspace.WorkDirectory, repository[(repository.LastIndexOf('/') + 1)..]);
            if (!Directory.Exists(Path.Combine(clone, ".git")) && !TryGit(workspace.WorkDirectory, out _, "clone", "--quiet", "--depth", "1", repository, clone))
            {
                Log.Warn($"Clonage impossible : {repository}");
                continue;
            }

            var marker = Directory.EnumerateFiles(clone, MarkerScript, SearchOption.AllDirectories).FirstOrDefault();
            if (marker is null)
            {
                Log.Warn($"{MarkerScript} absent de {clone}");
                continue;
            }

            var revision = TryGit(clone, out var head, "rev-parse", "--short", "HEAD") ? head.Trim() : "inconnue";
            return new PapyrusSources(repository, clone, Path.GetDirectoryName(marker)!, revision);
        }

        return null;
    }

    private static bool TryGit(string workingDirectory, out string standardOutput, params string[] arguments)
    {
        standardOutput = string.Empty;
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(GitTimeout))
            {
                process.Kill(entireProcessTree: true);
                return false;
            }

            standardOutput = output.GetAwaiter().GetResult();
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
