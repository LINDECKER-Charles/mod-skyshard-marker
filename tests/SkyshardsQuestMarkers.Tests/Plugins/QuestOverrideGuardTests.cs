using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Setup;
using SkyshardsQuestMarkers.Tests.Verification;

namespace SkyshardsQuestMarkers.Tests.Plugins;

/// <summary>Another plugin overriding the hold quests stops the pipeline; the patch itself, once enabled, does not.</summary>
public sealed class QuestOverrideGuardTests : IDisposable
{
    private readonly SyntheticSkyshards _skyshards = new();

    public void Dispose() => _skyshards.Dispose();

    [Fact]
    public void IgnoresTheEnabledPatch()
    {
        _skyshards.WritePatch();

        QuestOverrideGuard.EnsureNoActiveOverride([Dependent(Workspace.PatchFileName, _skyshards.PatchPath, isActive: true)]);
    }

    [Fact]
    public void StopsOnAnotherActivePluginOverridingAHoldQuest()
    {
        var other = WriteQuestOverride("Other.esp");

        var error = Assert.Throws<PatcherException>(() => QuestOverrideGuard.EnsureNoActiveOverride([Dependent("Other.esp", other, isActive: true)]));

        Assert.Contains("Other.esp", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IgnoresAnInactiveOverride()
    {
        var other = WriteQuestOverride("Other.esp");

        QuestOverrideGuard.EnsureNoActiveOverride([Dependent("Other.esp", other, isActive: false)]);
    }

    private static DependentPlugin Dependent(string fileName, string path, bool isActive) =>
        new(fileName, "Test mod", path, isActive, [PluginContext.SkyrimEsm.FileName, PluginContext.SkyshardsEsp.FileName]);

    private string WriteQuestOverride(string fileName)
    {
        using var original = PluginContext.OpenOverlay(PluginContext.SkyshardsEsp, _skyshards.OriginalPath);
        var mod = new SkyrimMod(ModKey.FromFileName(fileName), SkyrimRelease.SkyrimSE);
        mod.Quests.GetOrAddAsOverride(original.Quests.First()).Name = "Overridden";

        // Mutagen requires the file name to match the ModKey: one folder per plugin.
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_skyshards.Root, "other")).FullName, fileName);
        mod.WriteToBinary(path);
        return path;
    }
}
