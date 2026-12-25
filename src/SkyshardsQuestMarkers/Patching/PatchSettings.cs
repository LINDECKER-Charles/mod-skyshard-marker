using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Patching;

/// <summary>Identity and header of the generated plugin.</summary>
/// <param name="HeaderVersion">HEDR version, chosen by <see cref="HeaderVersionOption"/>.</param>
/// <param name="Masters">
/// Masters of the Skyshards plugin followed by the plugin itself. The overridden quests strictly need
/// <c>Skyshards.esp</c> only; keeping its master chain costs nothing (Skyshards requires it anyway) and preserves
/// the FormID encoding of the original records, which the byte-level verification relies on.
/// </param>
internal sealed record PatchSettings(ModKey PatchKey, float HeaderVersion, IReadOnlyList<ModKey> Masters, string Description, SkyshardsVariant Variant)
{
    public const string ModName = "Skyshards Quest Markers";
    public const string Version = "1.1.2";

    /// <summary>
    /// Start of the plugin description: the version is baked into the plugin, so a release can check that the
    /// committed plugin was built for the version it is named after.
    /// </summary>
    public const string VersionStamp = ModName + " " + Version + ":";

    public static PatchSettings For(ISkyrimModGetter skyshards, SkyshardsVariant variant, float headerVersion) =>
        new(
            ModKey.FromFileName(Workspace.PatchFileName),
            headerVersion,
            [.. skyshards.ModHeader.MasterReferences.Select(m => m.Master), skyshards.ModKey],
            $"{VersionStamp} quest markers on the objectives of the Skyshards hold quests. "
                + $"Build for the Skyshards.esp of \"{variant.BaseModName}\" (Nexus {variant.NexusModId}). "
                + "Skyshards by Deadmano (GPL-3.0-or-later).",
            variant);
}
