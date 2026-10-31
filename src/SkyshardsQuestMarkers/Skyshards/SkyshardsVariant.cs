using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Skyshards;

/// <summary>
/// A <c>Skyshards.esp</c> build the patch can target. FormIDs differ between builds (Tweaks and ESLed compacts them),
/// so each one gets its own patch, published under its own <see cref="Id"/>.
/// </summary>
/// <param name="Id">Folder name of the build under <c>dist/</c> and <c>docs/</c>, suffix of its release archive.</param>
/// <param name="BaseModName">Nexus name of the mod that ships this <c>Skyshards.esp</c>.</param>
/// <param name="ReleaseSha256">
/// SHA-256 of the <c>Skyshards.esp</c> distributed on Nexus: a base with another hash still gets a correct patch,
/// valid for that exact file only (translation, other ESL-ification).
/// </param>
internal sealed record SkyshardsVariant(string Id, string BaseModName, string NexusModId, string ReleaseSha256)
{
    /// <summary>ESL patch of "Skyshards - Tweaks and ESLed" (main file v1.0): compacted FormIDs, ESL flag.</summary>
    public static readonly SkyshardsVariant Esl = new(
        "esl",
        "Skyshards - Tweaks and ESLed",
        "115820",
        "0616B20B9DE2F110D2F9641AF79A4DD2D1F356E3EF07B0AF7CBE29BE39FBB671");

    /// <summary>Skyshards 1.6.0 as released by Deadmano.</summary>
    public static readonly SkyshardsVariant Original = new(
        "original",
        "Skyshards",
        "60748",
        "24F1F5CDFAE1CCBD291006537A3E76B6D4EEDA4692EF9FCE7947FBDDB6B44006");

    public static IReadOnlyList<SkyshardsVariant> All { get; } = [Esl, Original];

    /// <summary>
    /// The ESL flag tells the builds apart: compacting the FormIDs is what allows it, and the original records sit
    /// far above the ESL range.
    /// </summary>
    public static SkyshardsVariant Of(ISkyrimModHeaderGetter header) =>
        header.Flags.HasFlag(SkyrimModHeader.HeaderFlag.Small) ? Esl : Original;

    public bool IsReleaseBase(string sha256) => string.Equals(sha256, ReleaseSha256, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Id} ({BaseModName}, Nexus {NexusModId})";
}
