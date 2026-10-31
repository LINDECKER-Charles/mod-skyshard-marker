using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Setup;

namespace SkyshardsQuestMarkers.Plugins;

/// <summary>
/// The patch overrides the Skyshards quests from the winning <c>Skyshards.esp</c> only: another active plugin
/// overriding them would have its changes reverted by the patch, so that case stops the pipeline. The patch itself,
/// once enabled in MO2, is not such a plugin: it is the very output being regenerated.
/// </summary>
internal static class QuestOverrideGuard
{
    public static void EnsureNoActiveOverride(IEnumerable<DependentPlugin> dependents)
    {
        var offenders = new List<string>();
        foreach (var dependent in dependents.Where(d => d.IsActive && !IsPatch(d)))
        {
            using var mod = PluginContext.OpenOverlay(ModKey.FromFileName(dependent.FileName), dependent.FullPath);
            var overridden = mod.Quests
                .Where(q => q.FormKey.ModKey == PluginContext.SkyshardsEsp)
                .Select(q => q.EditorID ?? q.FormKey.ToString())
                .ToList();
            if (overridden.Count > 0)
            {
                offenders.Add($"{dependent.FileName} (« {dependent.ProviderName} ») : {string.Join(", ", overridden)}");
            }
        }

        if (offenders.Count > 0)
        {
            throw PatcherException.WithDetails("Des plugins actifs overrident des quêtes de Skyshards.esp ; le patch écraserait leurs modifications :", offenders);
        }
    }

    private static bool IsPatch(DependentPlugin dependent) =>
        string.Equals(dependent.FileName, Workspace.PatchFileName, StringComparison.OrdinalIgnoreCase);
}
