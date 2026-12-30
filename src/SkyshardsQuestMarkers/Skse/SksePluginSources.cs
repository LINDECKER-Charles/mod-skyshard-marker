using System.Text;
using SkyshardsQuestMarkers.Patching;

namespace SkyshardsQuestMarkers.Skse;

/// <summary>Sources of the SKSE plugin, and the notices of the libraries it is linked with.</summary>
internal sealed record SksePluginSources(string SourceDirectory)
{
    /// <summary>What the DLL is built from, tests and build script aside; the same list as in CMakeLists.txt.</summary>
    private static readonly string[] Directories = ["core", "plugin"];

    private static readonly string[] BuildFiles = ["CMakeLists.txt", "vcpkg.json"];

    public string NoticesPath => Path.Combine(SourceDirectory, SksePlugin.NoticesFileName);

    public static SksePluginSources Of(Workspace workspace) => new(workspace.SksePluginSourceDirectory);

    /// <summary>Identity CMakeLists.txt computes and embeds in the DLL: version, then hash and name of each file.</summary>
    public string Digest()
    {
        var files = Directories
            .SelectMany(d => Directory.EnumerateFiles(Path.Combine(SourceDirectory, d)).Select(f => $"{d}/{Path.GetFileName(f)}"))
            .Concat(BuildFiles)
            .Order(StringComparer.Ordinal);
        var manifest = new StringBuilder(PatchSettings.Version).Append('\n');
        foreach (var file in files)
        {
            manifest.Append(FileHash.Sha256(Path.Combine(SourceDirectory, file)).ToLowerInvariant()).Append("  ").Append(file).Append('\n');
        }

        return FileHash.Sha256(Encoding.UTF8.GetBytes(manifest.ToString())).ToLowerInvariant();
    }
}
