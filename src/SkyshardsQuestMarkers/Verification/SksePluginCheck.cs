using SkyshardsQuestMarkers.Skse;

namespace SkyshardsQuestMarkers.Verification;

/// <summary>The shipped DLL was built from the repository's sources, and comes with the notices of its libraries.</summary>
internal static class SksePluginCheck
{
    public const string Name = "Plugin SKSE";

    public static VerificationCheck Run(string modDirectory, SksePluginSources sources)
    {
        var failures = new List<string>();
        var digest = sources.Digest();
        var plugin = ModLayout.PathIn(modDirectory, ModLayout.SksePluginPath);
        if (File.Exists(plugin) && !SksePlugin.IsBuiltFrom(plugin, digest))
        {
            failures.Add($"{ModLayout.SksePluginPath} compilé depuis d'autres sources que src/QuestText (empreinte {digest} absente)");
        }

        var notices = ModLayout.PathIn(modDirectory, ModLayout.SkseNotices);
        if (File.Exists(notices) && !File.ReadAllBytes(notices).AsSpan().SequenceEqual(ModLayout.CrlfText(sources.NoticesPath)))
        {
            failures.Add($"{ModLayout.SkseNotices} différent de src/QuestText/{SksePlugin.NoticesFileName}");
        }

        return new(Name, $"{SksePlugin.FileName} compilé depuis src/QuestText (empreinte SHA-256 des sources), mentions des bibliothèques identiques", failures);
    }
}
