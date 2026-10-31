using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Patching;

/// <summary>Reference aliases added by the patch: one per Skyshard, forced onto its placed reference.</summary>
internal static class MarkerAliases
{
    /// <summary>
    /// Same flags as the author's helper aliases on the same references (0x282). Optional: an unfilled alias never
    /// blocks the quest start. AllowDisabled: absorbed Skyshards may be disabled. AllowReserved: a reference
    /// reserved by another quest's alias stays eligible.
    /// </summary>
    public const QuestAlias.Flag Flags = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved;

    /// <summary>First AliasID available for new aliases: above every existing ID and not below the quest's ANAM.</summary>
    public static uint FirstFreeId(IEnumerable<uint> existingIds, uint? nextAliasId) =>
        existingIds.Select(id => checked(id + 1)).Append(nextAliasId ?? 0).Max();

    /// <summary>Alias name shown by <c>sqv</c>: the Skyshard's EditorID, or its FormKey when it has none.</summary>
    public static string NameFor(string? referenceEditorId, FormKey reference) => referenceEditorId ?? reference.ToString();

    public static QuestAlias Create(uint id, string name, FormKey reference) => ForcedReference(id, name, Flags, reference);

    /// <summary>Reference alias forced onto <paramref name="reference"/>, with the subrecords the Creation Kit writes.</summary>
    public static QuestAlias ForcedReference(uint id, string name, QuestAlias.Flag flags, FormKey reference) => new()
    {
        ID = id,
        Type = QuestAlias.TypeEnum.Reference,
        Name = name,
        Flags = flags,
        ForcedReference = new FormLinkNullable<IPlacedGetter>(reference),

        // The Creation Kit always writes VTCK, null when no voice type is set (layout of the helper aliases).
        VoiceTypes = new FormLinkNullable<IAliasVoiceTypeGetter>(FormKey.Null),
    };
}
