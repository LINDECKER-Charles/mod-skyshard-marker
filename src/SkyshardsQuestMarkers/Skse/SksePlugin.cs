using System.Text;

namespace SkyshardsQuestMarkers.Skse;

/// <summary>
/// Compiled SKSE plugin of a build. Like the scripts, the DLL of a published mod folder is reused as long as it was
/// built from the current sources: two versions of the C++ compiler give different bytes.
/// </summary>
/// <param name="Origin">Where it comes from, for the log.</param>
internal sealed record SksePlugin(string Path, string Origin)
{
    public const string FileName = "SkyshardsQuestMarkers.dll";
    public const string NoticesFileName = "SkyshardsQuestMarkers_NOTICES.txt";
    public const string BuildScript = "src/QuestText/build.ps1";

    /// <param name="publishedModDirectories">Mod folders of earlier builds, candidates for reuse.</param>
    /// <param name="recompile">Take the DLL of the build script even when a published one is up to date.</param>
    public static SksePlugin Prepare(Workspace workspace, IEnumerable<string> publishedModDirectories, bool recompile)
    {
        var digest = SksePluginSources.Of(workspace).Digest();
        var published = recompile ? [] : publishedModDirectories.Select(d => ModLayout.PathIn(d, ModLayout.SksePluginPath));
        var path = published.Append(workspace.BuiltSksePlugin).FirstOrDefault(p => File.Exists(p) && IsBuiltFrom(p, digest))
            ?? throw new PatcherException($"{FileName} à compiler : aucune DLL ne vient des sources actuelles de src/QuestText. Lancer {BuildScript}.");
        return new SksePlugin(path, $"{System.IO.Path.GetRelativePath(workspace.RepoRoot, path)}, compilé depuis les sources actuelles");
    }

    /// <summary>Whether the DLL holds the digest of the sources (<see cref="SksePluginSources.Digest"/>).</summary>
    public static bool IsBuiltFrom(string path, string digest) =>
        File.ReadAllBytes(path).AsSpan().IndexOf(Encoding.ASCII.GetBytes(digest)) >= 0;
}
