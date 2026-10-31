using Mutagen.Bethesda.Plugins;

namespace SkyshardsQuestMarkers.Verification;

internal sealed record VerificationCheck(string Name, string Detail, IReadOnlyList<string> Failures)
{
    public bool Passed => Failures.Count == 0;
}

/// <summary>What the patch changes in one hold quest, as read back from the generated plugin.</summary>
internal sealed record QuestOverrideSummary(
    string Hold,
    string? EditorId,
    FormKey FormKey,
    int MappedObjectives,
    IReadOnlyList<uint> AddedAliasIds,
    uint? NextAliasIdBefore,
    uint? NextAliasIdAfter,
    int AddedTargets);

/// <param name="Files">Files of the verified mod folder, hashed before any check: what is published or deployed must be these bytes.</param>
internal sealed record VerificationReport(IReadOnlyList<ShippedFile> Files, IReadOnlyList<VerificationCheck> Checks, IReadOnlyList<QuestOverrideSummary> Quests)
{
    public bool Passed => Checks.All(c => c.Passed);

    public ShippedFile? Plugin => Files.FirstOrDefault(f => f.RelativePath == Workspace.PatchFileName);

    public IEnumerable<string> Failures => Checks.SelectMany(c => c.Failures.Select(f => $"{c.Name} : {f}"));
}
