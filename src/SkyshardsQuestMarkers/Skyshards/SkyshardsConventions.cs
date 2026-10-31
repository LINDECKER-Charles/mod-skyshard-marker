using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Skyshards;

/// <summary>Contract between the Skyshards Papyrus scripts and the plugin data, as read in the GPL sources.</summary>
internal static class SkyshardsConventions
{
    public const string QuestDataScript = "DMN_SkyshardsQuestData";
    public const string AbsorbScript = "DMN_SkyshardsAbsorb";

    /// <summary>Global holding the quest system: <see cref="FullQuestSystem"/> for one quest per hold, 0 for the Lite system.</summary>
    public const string QuestSystemGlobal = "DMN_SkyshardsQuestSystem";
    public const int FullQuestSystem = 1;

    public const string HoldQuestProperty = "holdQuest";
    public const string HoldQuestHelperProperty = "holdQuestHelper";
    public const string HoldNameProperty = "holdName";

    /// <summary>
    /// <c>DMN_SkyshardsFunctions.setQuestObjectiveDisplayed/Completed</c>: the Skyshard held by helper alias
    /// <c>GetAlias(id)</c> drives objective <c>10 * (1 + id)</c> of the hold quest.
    /// </summary>
    public static ushort ObjectiveIndexForHelperAlias(uint aliasId) => checked((ushort)(10 * (1 + aliasId)));

    /// <summary>
    /// Hold quest objectives that are not riddles: 0 is the "no Skyshard found yet" line (never driven by Papyrus),
    /// 500 the "not tracking" line set by <c>DMN_SkyshardsQuestData.stopTrackingSideQuests</c>.
    /// </summary>
    public static readonly IReadOnlySet<ushort> NonRiddleObjectiveIndexes = new HashSet<ushort> { 0, 500 };

    /// <summary>Skyshard base objects are the activators carrying the absorb script.</summary>
    public static bool IsSkyshardActivator(IActivatorGetter activator) =>
        activator.VirtualMachineAdapter?.Scripts.Any(s => s.Name.Equals(AbsorbScript, StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>The single Skyshard activator: every Skyshard reference places it.</summary>
    public static IActivatorGetter SkyshardActivator(ISkyrimModGetter skyshards)
    {
        var activators = skyshards.Activators.Where(IsSkyshardActivator).ToList();
        return activators.Count == 1
            ? activators[0]
            : throw new PatcherException($"{activators.Count} activators Skyshard (script {AbsorbScript}) dans {skyshards.ModKey}, un seul attendu.");
    }

    public static IGlobalGetter QuestSystem(ISkyrimModGetter skyshards) =>
        skyshards.Globals.SingleOrDefault(g => string.Equals(g.EditorID, QuestSystemGlobal, StringComparison.OrdinalIgnoreCase))
        ?? throw new PatcherException($"Global {QuestSystemGlobal} absente de {skyshards.ModKey}.");
}
