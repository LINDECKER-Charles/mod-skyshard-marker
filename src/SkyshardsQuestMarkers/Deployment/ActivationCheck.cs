using SkyshardsQuestMarkers.Mo2;

namespace SkyshardsQuestMarkers.Deployment;

/// <summary>
/// Read-only diagnosis of the deployed mod in the MO2 profile. Enabling the mod and ordering its plugin stay manual:
/// the patcher never writes <c>modlist.txt</c> nor <c>plugins.txt</c>.
/// </summary>
internal static class ActivationCheck
{
    /// <returns>What remains to do in MO2; empty once the mod is enabled and its plugin active after its master.</returns>
    public static IReadOnlyList<string> PendingActions(Mo2Profile profile, string modName, string pluginName, string masterName)
    {
        var mod = profile.Mods.FirstOrDefault(m => Same(m.Name, modName));
        var ordering = $"dans l'onglet Plugins, cocher {pluginName} et le garder après {masterName}";
        if (mod is null)
        {
            return [$"actualiser MO2 (F5) puis activer le mod « {modName} »", ordering];
        }

        if (mod.Kind != ModListEntryKind.Enabled)
        {
            return [$"activer le mod « {modName} »", ordering];
        }

        var actions = new List<string>();
        if (!profile.IsPluginActive(pluginName))
        {
            actions.Add($"cocher {pluginName} dans l'onglet Plugins");
        }

        var loadOrder = profile.Plugins.Select(p => p.FileName).ToList();
        var plugin = loadOrder.FindIndex(p => Same(p, pluginName));
        if (plugin >= 0 && loadOrder.FindIndex(p => Same(p, masterName)) > plugin)
        {
            actions.Add($"déplacer {pluginName} après {masterName} dans l'onglet Plugins");
        }

        return actions;
    }

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
