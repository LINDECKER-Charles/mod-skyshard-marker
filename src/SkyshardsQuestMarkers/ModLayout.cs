using System.Text;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Skse;

namespace SkyshardsQuestMarkers;

/// <summary>
/// Files of the mod folder, identical in <c>work/build/&lt;variante&gt;/</c>, <c>dist/&lt;variante&gt;/</c>, the MO2
/// mod folder and the release archive: the plugin, the SKSE plugin and the notices of its libraries, the compiled
/// scripts, their sources and the license the GPL requires next to them. Text files are shipped with CRLF line endings whatever the checkout.
/// </summary>
internal static class ModLayout
{
    public const string ScriptsDirectory = "Scripts";
    public const string SksePluginsDirectory = "SKSE/Plugins";
    public const string SourcesDirectory = "Source/Scripts";
    public const string LicenseFileName = "SkyshardsQM_LICENSE.txt";

    /// <summary>Paths relative to the mod folder, <c>/</c>-separated, in archive order.</summary>
    public static IReadOnlyList<string> Files { get; } =
    [
        Workspace.PatchFileName,
        SksePluginPath,
        SkseNotices,
        .. PatchScripts.All.Select(CompiledScript),
        .. PatchScripts.All.Select(ShippedSource),
        License,
    ];

    public static string SksePluginPath => $"{SksePluginsDirectory}/{SksePlugin.FileName}";

    public static string SkseNotices => $"{SksePluginsDirectory}/{SksePlugin.NoticesFileName}";

    public static string License => $"{SourcesDirectory}/{LicenseFileName}";

    public static string CompiledScript(ShippedScript script) => $"{ScriptsDirectory}/{script.CompiledFileName}";

    public static string ShippedSource(ShippedScript script) => $"{SourcesDirectory}/{script.SourceFileName}";

    public static string PathIn(string modDirectory, string relativePath) =>
        Path.Combine(modDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Files of <paramref name="modDirectory"/> as relative <c>/</c>-separated paths, ordinal order.</summary>
    public static IReadOnlyList<string> Enumerate(string modDirectory) =>
        Directory.Exists(modDirectory)
            ? [.. Directory.EnumerateFiles(modDirectory, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(modDirectory, f).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Content of a text file with CRLF line endings, so the shipped bytes do not depend on git's EOL settings.</summary>
    public static byte[] CrlfText(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8);
        return Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n"));
    }

    /// <summary>
    /// Fills <paramref name="modDirectory"/>, holding the plugin already, with the compiled scripts, the sources and
    /// the license.
    /// </summary>
    public static void AddScripts(string modDirectory, CompiledScripts compiled, ScriptSources sources)
    {
        foreach (var script in PatchScripts.All)
        {
            Write(modDirectory, CompiledScript(script), File.ReadAllBytes(compiled.PathOf(script)));
            Write(modDirectory, ShippedSource(script), CrlfText(sources.PathOf(script)));
        }

        Write(modDirectory, License, CrlfText(sources.LicensePath));
    }

    /// <summary>Adds the SKSE plugin and the notices of the libraries it is linked with to <paramref name="modDirectory"/>.</summary>
    public static void AddSksePlugin(string modDirectory, SksePlugin plugin, SksePluginSources sources)
    {
        Write(modDirectory, SksePluginPath, File.ReadAllBytes(plugin.Path));
        Write(modDirectory, SkseNotices, CrlfText(sources.NoticesPath));
    }

    /// <summary>Copies the layout files from a verified staging folder; files of <paramref name="target"/> outside the layout are removed.</summary>
    public static void Publish(string staging, string target)
    {
        foreach (var stale in Enumerate(target).Except(Files, StringComparer.Ordinal))
        {
            File.Delete(PathIn(target, stale));
        }

        foreach (var file in Files)
        {
            Write(target, file, File.ReadAllBytes(PathIn(staging, file)));
        }
    }

    private static void Write(string modDirectory, string relativePath, byte[] content)
    {
        var path = PathIn(modDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }
}
