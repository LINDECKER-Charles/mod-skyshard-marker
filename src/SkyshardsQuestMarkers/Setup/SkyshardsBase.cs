using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Setup;

/// <summary>A staged <c>Skyshards.esp</c> to patch, the variant its header identifies and where its outputs go.</summary>
internal sealed record SkyshardsBase(SkyshardsVariant Variant, StagedPlugin Plugin, VariantPaths Paths)
{
    /// <summary>Same bytes as the variant's Nexus release: only such a base publishes to <c>dist/</c>.</summary>
    public bool IsReleaseBase => Variant.IsReleaseBase(Plugin.Sha256);

    /// <summary>Variant name for logs, flagged when the base is not the Nexus release.</summary>
    public string Label => IsReleaseBase ? Variant.Id : $"{Variant.Id}, base hors release";

    public static SkyshardsBase Of(Workspace workspace, StagedPlugin plugin)
    {
        var variant = VariantOf(plugin.StagedPath);
        return new SkyshardsBase(
            variant,
            plugin,
            variant.IsReleaseBase(plugin.Sha256) ? workspace.For(variant) : workspace.ForCustomBase(variant));
    }

    public static IReadOnlyList<SkyshardsBase> FromProviders(Workspace workspace, IEnumerable<StagedPlugin> staged) =>
        Buildable(staged.Select(plugin => Of(workspace, plugin)));

    /// <summary>
    /// Bases worth building among the MO2 providers, winner first: the Nexus release of each variant, and the winner
    /// when it is not a release, since it is what the game loads. Other providers are neither loaded nor published.
    /// </summary>
    public static IReadOnlyList<SkyshardsBase> Buildable(IEnumerable<SkyshardsBase> providers)
    {
        var all = providers.ToList();
        return all
            .Where(b => b.IsReleaseBase)
            .DistinctBy(b => b.Variant)
            .Concat(all.Where(b => b.Plugin.IsWinner && !b.IsReleaseBase))
            .OrderByDescending(b => b.Plugin.IsWinner)
            .ToList();
    }

    private static SkyshardsVariant VariantOf(string path)
    {
        using var mod = PluginContext.OpenOverlay(PluginContext.SkyshardsEsp, path);
        return SkyshardsVariant.Of(mod.ModHeader);
    }
}
