using Mutagen.Bethesda.Plugins;
using Noggog;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Mapping;

internal enum Confidence
{
    Haute,
    Moyenne,
    Faible,
}

internal enum CheckStatus
{
    Ok,

    /// <summary>Passed with an approximation (e.g. hold inferred from neighbouring cells).</summary>
    Partiel,
    Echec,
    NonVerifie,
}

/// <summary>Independent controls of one mapping row; the row itself comes from the VMAD + Papyrus contract.</summary>
/// <param name="Naming">Helper alias name, ref EditorID and the expected <c>DMN_Skyshard&lt;Hold&gt;NN</c> all agree.</param>
/// <param name="Geography">The ref lies in the quest's hold.</param>
/// <param name="Riddle">Manual review verdict, or automatic word match when no review exists.</param>
internal sealed record MappingChecks(
    CheckStatus Naming,
    CheckStatus Geography,
    GeoLocation Geo,
    CheckStatus Riddle,
    IReadOnlyList<NearbyPlace> NearestPlaces,
    IReadOnlyList<string> RiddleWords,
    RiddleReview? Review)
{
    public Confidence Confidence =>
        Naming == CheckStatus.Echec && Geography == CheckStatus.Echec ? Confidence.Faible
        : Naming == CheckStatus.Ok && Geography == CheckStatus.Ok && Riddle == CheckStatus.Ok ? Confidence.Haute
        : Confidence.Moyenne;
}

/// <summary>One hold quest objective and the Skyshard reference whose absorption completes it.</summary>
/// <param name="ObjectivePosition">Position of the objective in the QUST record: objective indexes are not guaranteed unique, positions are.</param>
internal sealed record MappingEntry(
    HoldInfo Hold,
    FormKey QuestFormKey,
    string? QuestEditorId,
    int ObjectivePosition,
    ushort ObjectiveIndex,
    string ObjectiveText,
    string? HelperEditorId,
    HelperAlias HelperAlias,
    FormKey RefFormKey,
    string? RefEditorId,
    string Worldspace,
    P3Float Position,
    MappingChecks Checks)
{
    public Confidence Confidence => Checks.Confidence;
}

internal sealed record MappingResult(IReadOnlyList<MappingEntry> Entries, IReadOnlyList<string> Errors, PapyrusContractReport Papyrus);
