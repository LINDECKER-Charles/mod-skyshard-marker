using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Patching;

/// <summary>Marker alias added to a hold quest for one mapping entry.</summary>
internal sealed record PlacedMarker(MappingEntry Entry, uint AliasId);

/// <summary>
/// The two quests the patch adds, start-game enabled and script-only, modelled on Skyshards' own updater quest:
/// the sync quest (<see cref="PatchScripts.Sync"/>, player alias forwarding save loads) and the MCM quest
/// (<see cref="PatchScripts.Config"/>, SkyUI's player alias). A save keys script data by FormID: theirs are fixed
/// and must never change between releases.
/// </summary>
internal static class PatchQuests
{
    public const string SyncQuestEditorId = "SkyshardsQM_SyncQuest";
    public const string ConfigQuestEditorId = "SkyshardsQM_ConfigQuest";
    public const uint SyncQuestId = 0x800;
    public const uint ConfigQuestId = 0x801;

    /// <summary>Every record the patch owns, in allocation order.</summary>
    public static readonly IReadOnlyList<(uint Id, string EditorId)> Added = [(SyncQuestId, SyncQuestEditorId), (ConfigQuestId, ConfigQuestEditorId)];

    /// <summary>Start Game Enabled plus the 0x10 bit the Creation Kit writes with it (DMN_SkyshardsUpdater: 0x111), without Run Once.</summary>
    public const Quest.Flag Flags = (Quest.Flag)0x11;

    /// <summary>Record header version of Skyrim SE, as on every Skyshards record.</summary>
    public const ushort FormVersion = 44;

    /// <summary>DNAM form version written by the Creation Kit on every Skyshards quest.</summary>
    public const byte QuestFormVersion = 255;

    public const uint PlayerAliasId = 0;
    public const string PlayerAliasName = "Player";

    /// <summary>VMAD layout of the Creation Kit for quests: version 5, objects stored as (alias, FormID).</summary>
    public const short VmadVersion = 5;
    public const ushort VmadObjectFormat = 2;
    public const byte VmadExtraBindDataVersion = 2;

    /// <summary>Script properties set by the patcher are flagged as edited, as the Creation Kit does.</summary>
    public const ScriptProperty.Flag PropertyFlags = ScriptProperty.Flag.Edited;

    /// <summary>Order of the per-Skyshard arrays of the sync script: hold index, then objective position.</summary>
    public static IOrderedEnumerable<T> InSyncOrder<T>(IEnumerable<T> items, Func<T, MappingEntry> entry) =>
        items.OrderBy(i => entry(i).Hold.Index).ThenBy(i => entry(i).ObjectivePosition);

    public static void Add(SkyrimMod patch, ISkyrimModGetter skyshards, IReadOnlyList<PlacedMarker> markers, PatchSettings settings)
    {
        patch.ModHeader.Stats.NextFormID = SyncQuestId;
        var sync = NewQuest(patch, SyncQuestEditorId, SyncQuestId);
        var config = NewQuest(patch, ConfigQuestEditorId, ConfigQuestId);
        sync.VirtualMachineAdapter = Adapter(sync.FormKey, SyncScript(skyshards, markers, settings), PatchScripts.PlayerAlias.Name);
        config.VirtualMachineAdapter = Adapter(
            config.FormKey,
            Script(PatchScripts.Config, ObjectProperty(PatchScripts.ConfigSyncProperty, sync.FormKey)),
            PatchScripts.SkyUiPlayerLoadGameAlias);
    }

    private static Quest NewQuest(SkyrimMod patch, string editorId, uint expectedId)
    {
        var quest = patch.Quests.AddNew(editorId);
        if (quest.FormKey.ID != expectedId)
        {
            throw new PatcherException($"{editorId} créée en {quest.FormKey.ID:X3} au lieu de {expectedId:X3}.");
        }

        quest.FormVersion = FormVersion;
        quest.Flags = Flags;
        quest.Priority = 0;
        quest.QuestFormVersion = QuestFormVersion;
        quest.Type = Quest.TypeEnum.None;
        quest.Aliases.Add(MarkerAliases.ForcedReference(PlayerAliasId, PlayerAliasName, 0, PluginContext.PlayerRef));
        quest.NextAliasID = PlayerAliasId + 1;
        return quest;
    }

    private static ScriptEntry SyncScript(ISkyrimModGetter skyshards, IReadOnlyList<PlacedMarker> markers, PatchSettings settings)
    {
        var ordered = InSyncOrder(markers, m => m.Entry).ToList();
        var holdQuests = Holds.All
            .Select(hold => ordered.FirstOrDefault(m => m.Entry.Hold == hold)?.Entry.QuestFormKey
                ?? throw new PatcherException($"Aucun Skyshard mappé dans {hold.DisplayName}."))
            .ToList();

        return Script(
            PatchScripts.Sync,
            ObjectListProperty(PatchScripts.SyncProperties.HoldQuests, holdQuests),
            StringListProperty(PatchScripts.SyncProperties.HoldNames, Holds.All.Select(h => h.DisplayName)),
            ObjectListProperty(PatchScripts.SyncProperties.Shards, ordered.Select(m => m.Entry.RefFormKey)),
            IntListProperty(PatchScripts.SyncProperties.ShardHolds, ordered.Select(m => m.Entry.Hold.Index)),
            IntListProperty(PatchScripts.SyncProperties.AliasIds, ordered.Select(m => checked((int)m.AliasId))),
            IntListProperty(PatchScripts.SyncProperties.ObjectiveIndexes, ordered.Select(m => (int)m.Entry.ObjectiveIndex)),
            ObjectProperty(PatchScripts.SyncProperties.SkyshardBase, SkyshardsConventions.SkyshardActivator(skyshards).FormKey),
            ObjectProperty(PatchScripts.SyncProperties.QuestSystem, SkyshardsConventions.QuestSystem(skyshards).FormKey),
            StringProperty(PatchScripts.SyncProperties.BuiltFor, settings.Variant.BaseModName),
            StringProperty(PatchScripts.SyncProperties.ModVersion, PatchSettings.Version));
    }

    /// <summary>Quest VMAD: the main script, and the alias script of the player alias.</summary>
    private static QuestAdapter Adapter(FormKey quest, ScriptEntry script, string playerAliasScript)
    {
        var adapter = new QuestAdapter
        {
            Version = VmadVersion,
            ObjectFormat = VmadObjectFormat,
            ExtraBindDataVersion = VmadExtraBindDataVersion,
            FileName = string.Empty,
        };
        adapter.Scripts.Add(script);

        var alias = new QuestFragmentAlias
        {
            Property = new ScriptObjectProperty { Object = new FormLink<ISkyrimMajorRecordGetter>(quest), Alias = (short)PlayerAliasId },
            Version = VmadVersion,
            ObjectFormat = VmadObjectFormat,
        };
        alias.Scripts.Add(Script(playerAliasScript));
        adapter.Aliases.Add(alias);
        return adapter;
    }

    private static ScriptEntry Script(ShippedScript script, params ScriptProperty[] properties) => Script(script.Name, properties);

    private static ScriptEntry Script(string name, params ScriptProperty[] properties)
    {
        var entry = new ScriptEntry { Name = name, Flags = ScriptEntry.Flag.Local };
        entry.Properties.AddRange(properties);
        return entry;
    }

    private static ScriptObjectProperty ObjectProperty(string name, FormKey value) => new()
    {
        Name = name,
        Flags = PropertyFlags,
        Object = new FormLink<ISkyrimMajorRecordGetter>(value),
        Alias = -1,
    };

    private static ScriptObjectListProperty ObjectListProperty(string name, IEnumerable<FormKey> values)
    {
        var property = new ScriptObjectListProperty { Name = name, Flags = PropertyFlags };
        property.Objects.AddRange(values.Select(v => new ScriptObjectProperty { Object = new FormLink<ISkyrimMajorRecordGetter>(v), Alias = -1 }));
        return property;
    }

    private static ScriptIntListProperty IntListProperty(string name, IEnumerable<int> values)
    {
        var property = new ScriptIntListProperty { Name = name, Flags = PropertyFlags };
        property.Data.AddRange(values);
        return property;
    }

    private static ScriptStringProperty StringProperty(string name, string value) => new() { Name = name, Flags = PropertyFlags, Data = value };

    private static ScriptStringListProperty StringListProperty(string name, IEnumerable<string> values)
    {
        var property = new ScriptStringListProperty { Name = name, Flags = PropertyFlags };
        property.Data.AddRange(values);
        return property;
    }
}
