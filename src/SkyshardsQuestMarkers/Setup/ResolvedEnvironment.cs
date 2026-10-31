using SkyshardsQuestMarkers.Game;
using SkyshardsQuestMarkers.Mo2;

namespace SkyshardsQuestMarkers.Setup;

/// <summary>An MO2 mod folder related to Skyshards (Nexus ID match, name match or ships <c>Skyshards.esp</c>).</summary>
internal sealed record RelatedModFolder(string Name, string? Version, string? NexusModId, bool IsEnabled, IReadOnlyList<string> Plugins);

/// <summary>An active-profile plugin that declares <c>Skyshards.esp</c> as a master.</summary>
internal sealed record DependentPlugin(string FileName, string ProviderName, string FullPath, bool IsActive, IReadOnlyList<string> Masters);

/// <summary>Everything step 0 detects: MO2 instance, active profile, game build and the Skyshards plugins to patch.</summary>
/// <param name="SkyshardsPluginProviders">Mods shipping <c>Skyshards.esp</c>, the one the game loads (MO2 conflict winner) first.</param>
internal sealed record ResolvedEnvironment(
    Mo2Instance Instance,
    Mo2Profile Profile,
    GameInstallation Game,
    IReadOnlyList<RelatedModFolder> RelatedMods,
    IReadOnlyList<FileProvider> SkyshardsPluginProviders,
    bool SkyshardsPluginActive,
    IReadOnlyList<DependentPlugin> DependentPlugins)
{
    public const string SkyshardsPluginName = "Skyshards.esp";
    public const string SkyshardsNexusModId = "60748";
}
