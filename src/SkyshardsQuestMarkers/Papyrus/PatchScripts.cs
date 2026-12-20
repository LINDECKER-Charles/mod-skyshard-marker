namespace SkyshardsQuestMarkers.Papyrus;

/// <summary>A Papyrus script shipped with the patch: compiled from <c>src/Papyrus</c>, attached by the patch quests.</summary>
/// <param name="Parent">Script it extends, as written after <c>extends</c> and stored in the compiled object.</param>
internal sealed record ShippedScript(string Name, string Parent)
{
    public string SourceFileName => Name + ".psc";

    public string CompiledFileName => Name + ".pex";

    public override string ToString() => Name;
}

/// <summary>The scripts of the patch and the names their properties are bound by, shared by the builder and the verifier.</summary>
internal static class PatchScripts
{
    /// <summary>Restores the marker aliases of hold quests started before the install (sync quest).</summary>
    public static readonly ShippedScript Sync = new("SkyshardsQM_Sync", "Quest");

    /// <summary>Forwards save loads to <see cref="Sync"/> (player alias of the sync quest).</summary>
    public static readonly ShippedScript PlayerAlias = new("SkyshardsQM_PlayerAlias", "ReferenceAlias");

    /// <summary>SkyUI configuration menu (MCM quest). Binds only when SkyUI is installed.</summary>
    public static readonly ShippedScript Config = new("SkyshardsQM_Config", "SKI_ConfigBase");

    public static readonly IReadOnlyList<ShippedScript> All = [Sync, PlayerAlias, Config];

    /// <summary>SkyUI's player alias script: re-registers the MCM on each save load (SkyUI MCM quickstart).</summary>
    public const string SkyUiPlayerLoadGameAlias = "SKI_PlayerLoadGameAlias";

    /// <summary>Properties of <see cref="Sync"/>. The four per-Skyshard arrays are parallel, in mapping order.</summary>
    public static class SyncProperties
    {
        public const string HoldQuests = "HoldQuests";
        public const string HoldNames = "HoldNames";
        public const string Shards = "Shards";
        public const string ShardHolds = "ShardHolds";
        public const string AliasIds = "AliasIds";
        public const string ObjectiveIndexes = "ObjectiveIndexes";
        public const string SkyshardBase = "SkyshardBase";
        public const string QuestSystem = "QuestSystem";
        public const string BuiltFor = "BuiltFor";

        /// <summary>State of the MCM toggle: a <c>Hidden</c> auto property the patcher never sets, kept in the save.</summary>
        public const string MarkersHidden = "MarkersHidden";
    }

    /// <summary>
    /// Function of <see cref="Sync"/> returning the patch version as a literal. Not a VMAD property: a save keeps the
    /// property values of its first install, so a property would show the old version after an update.
    /// </summary>
    public const string SyncVersionFunction = "Version";

    /// <summary>Property of <see cref="Config"/> pointing at the sync quest.</summary>
    public const string ConfigSyncProperty = "Sync";
}
