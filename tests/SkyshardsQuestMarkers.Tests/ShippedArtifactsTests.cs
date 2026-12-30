using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Skse;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests;

/// <summary>
/// The versioned <c>dist/</c> folders still honour the file contract the build verified: a hand edit, a stale
/// script or a source changed without a rebuild fails here. The plugin itself needs the Skyshards original, which
/// only the <c>verify</c> verb has.
/// </summary>
public sealed class ShippedArtifactsTests
{
    public static TheoryData<string> Variants => [.. SkyshardsVariant.All.Select(v => v.Id)];

    [Theory]
    [MemberData(nameof(Variants))]
    public void DistFolderHoldsTheFilesBuiltFromTheRepositorySources(string variant)
    {
        var workspace = Workspace.Locate();
        var paths = workspace.For(SkyshardsVariant.All.Single(v => v.Id == variant));
        Assert.SkipUnless(File.Exists(paths.PatchPath), $"{paths.PatchPath} has not been built.");
        var failures = new List<string>();

        ScriptChecks.CheckFiles(paths.DistDirectory, ScriptSources.Of(workspace), failures);

        Assert.Empty(failures);
        Assert.Empty(SksePluginCheck.Run(paths.DistDirectory, SksePluginSources.Of(workspace)).Failures);
    }
}
