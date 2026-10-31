using SkyshardsQuestMarkers.Deployment;
using SkyshardsQuestMarkers.Mo2;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;

namespace SkyshardsQuestMarkers.Tests.Deployment;

/// <summary>
/// Step 6 writes a new mod folder once, then only the shipped files that differ, plugin last, and only the bytes
/// that were verified. It never deletes anything.
/// </summary>
public sealed class Mo2DeployerTests : IDisposable
{
    private const string Plugin = Workspace.PatchFileName;
    private const string MetaIni = Mo2Deployer.MetaIniFileName;

    private static readonly DateTime OldStamp = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly string Script = ModLayout.CompiledScript(PatchScripts.Sync);
    private static readonly string Source = ModLayout.ShippedSource(PatchScripts.Sync);
    private static readonly string[] Shipped = [Plugin, Script, Source];

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-deploy-{Guid.NewGuid():N}");
    private readonly string _mods;
    private readonly string _source;

    public Mo2DeployerTests()
    {
        _mods = Directory.CreateDirectory(Path.Combine(_root, "mods")).FullName;
        _source = Path.Combine(_root, "dist");
        Write(_source, Plugin, "TES4 verified");
        Write(_source, Script, "PEX verified");
        Write(_source, Source, "Scriptname verified");
    }

    private string ModDirectory => Path.Combine(_mods, PatchSettings.ModName);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void CreatesTheModFolderWithTheVerifiedFilesAndAMinimalMetaIni()
    {
        var result = Deploy();

        Assert.Equal(DeploymentOutcome.Created, result.Outcome);
        Assert.Equal(ModDirectory, result.ModDirectory);
        Assert.Equal([Script, Source, Plugin, MetaIni], result.WrittenFiles);
        Assert.Equal(Sorted([.. Shipped, MetaIni]), ModLayout.Enumerate(ModDirectory));
        Assert.All(Shipped, AssertDeployed);

        var metaIni = ModLayout.PathIn(ModDirectory, MetaIni);
        var meta = QtIni.Load(metaIni);
        Assert.Equal("SkyrimSE", meta.Get("General", "gameName"));
        Assert.Equal("0", meta.Get("General", "modid"));
        Assert.Equal(PatchSettings.Version, meta.Get("General", "version"));
        Assert.All(File.ReadAllBytes(metaIni), b => Assert.InRange(b, (byte)0x0A, (byte)0x7E));
    }

    [Fact]
    public void ReplacesOnlyTheFilesThatDifferAndKeepsEverythingElse()
    {
        const string EditedInMo2 = "[General]\r\nmodid=0\r\nnotes=edited in MO2\r\n";
        var removedScript = $"{ModLayout.ScriptsDirectory}/SkyshardsQM_Removed.pex";
        Write(ModDirectory, MetaIni, EditedInMo2);
        Write(ModDirectory, Plugin, "TES4 previous build");
        Write(ModDirectory, Script, "PEX verified");
        Write(ModDirectory, removedScript, "PEX of a previous version");
        string[] untouched = [MetaIni, Script, removedScript];
        Stamp(untouched);

        var result = Deploy();

        Assert.Equal(DeploymentOutcome.Updated, result.Outcome);
        Assert.Equal([Source, Plugin], result.WrittenFiles);
        Assert.All(Shipped, AssertDeployed);
        Assert.Equal(EditedInMo2, Read(ModDirectory, MetaIni));
        Assert.All(untouched, f => Assert.Equal(OldStamp, StampOf(f)));
        Assert.Equal(Sorted([.. Shipped, MetaIni, removedScript]), ModLayout.Enumerate(ModDirectory));
    }

    [Fact]
    public void AddsNoMetaIniToAnExistingFolder()
    {
        Directory.CreateDirectory(ModDirectory);

        var result = Deploy();

        Assert.Equal(DeploymentOutcome.Updated, result.Outcome);
        Assert.Equal([Script, Source, Plugin], result.WrittenFiles);
        Assert.Equal(Sorted(Shipped), ModLayout.Enumerate(ModDirectory));
    }

    [Fact]
    public void LeavesAnUpToDateFolderUntouched()
    {
        Deploy();
        Stamp(Shipped);

        var result = Deploy();

        Assert.Equal(DeploymentOutcome.Unchanged, result.Outcome);
        Assert.Empty(result.WrittenFiles);
        Assert.All(Shipped, f => Assert.Equal(OldStamp, StampOf(f)));
    }

    [Fact]
    public void RefusesAFileThatChangedSinceItsVerification()
    {
        var verified = ShippedFile.In(_source);
        Write(_source, Script, "PEX tampered");

        Assert.Throws<PatcherException>(() => Mo2Deployer.Deploy(_source, verified, _mods));
        Assert.False(Directory.Exists(ModDirectory));
    }

    [Fact]
    public void RefusesAVerifiedFileThatDisappeared()
    {
        var verified = ShippedFile.In(_source);
        File.Delete(ModLayout.PathIn(_source, Source));

        Assert.Throws<PatcherException>(() => Mo2Deployer.Deploy(_source, verified, _mods));
        Assert.False(Directory.Exists(ModDirectory));
    }

    [Fact]
    public void RequiresAnExistingModsDirectory()
    {
        var missing = Path.Combine(_root, "missing");

        Assert.Throws<PatcherException>(() => Mo2Deployer.Deploy(_source, ShippedFile.In(_source), missing));
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public void ReportsALockedPluginAfterItsScriptsWithoutLeavingAStagingFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Mandatory file locks are a Windows behaviour.");
        Deploy();
        Write(_source, Plugin, "TES4 rebuilt");
        Write(_source, Script, "PEX rebuilt");

        // Held the way the game holds its plugins: readable by others, but neither replaceable nor deletable.
        PatcherException error;
        using (new FileStream(ModLayout.PathIn(ModDirectory, Plugin), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            error = Assert.Throws<PatcherException>(Deploy);
        }

        Assert.Contains($"déjà écrits : {Script}", error.Message, StringComparison.Ordinal);
        Assert.Equal("TES4 verified", Read(ModDirectory, Plugin));
        Assert.Equal("PEX rebuilt", Read(ModDirectory, Script));
        Assert.Equal(Sorted([.. Shipped, MetaIni]), ModLayout.Enumerate(ModDirectory));
    }

    private static void Write(string directory, string relativePath, string content)
    {
        var path = ModLayout.PathIn(directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Read(string directory, string relativePath) => File.ReadAllText(ModLayout.PathIn(directory, relativePath));

    private static string[] Sorted(string[] relativePaths) => [.. relativePaths.Order(StringComparer.Ordinal)];

    private DeploymentResult Deploy() => Mo2Deployer.Deploy(_source, ShippedFile.In(_source), _mods);

    private void AssertDeployed(string relativePath) =>
        Assert.Equal(File.ReadAllBytes(ModLayout.PathIn(_source, relativePath)), File.ReadAllBytes(ModLayout.PathIn(ModDirectory, relativePath)));

    private void Stamp(string[] relativePaths)
    {
        foreach (var relativePath in relativePaths)
        {
            File.SetLastWriteTimeUtc(ModLayout.PathIn(ModDirectory, relativePath), OldStamp);
        }
    }

    private DateTime StampOf(string relativePath) => File.GetLastWriteTimeUtc(ModLayout.PathIn(ModDirectory, relativePath));
}
