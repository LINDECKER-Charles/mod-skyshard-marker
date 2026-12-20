using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Packaging;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Packaging;

/// <summary>
/// CI archives the committed <c>dist/</c> folders without the game: only when each one holds exactly the mod files,
/// with the bytes its committed verification report lists, and a plugin built for the current version.
/// </summary>
public sealed class CommittedReleaseTests : IDisposable
{
    private static readonly string Script = ModLayout.CompiledScript(PatchScripts.Sync);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-committed-{Guid.NewGuid():N}");
    private readonly VariantPaths _paths;

    public CommittedReleaseTests()
    {
        _paths = new VariantPaths(SkyshardsVariant.Esl, _root, _root);
        foreach (var file in ModLayout.Files)
        {
            Write(file, $"{file} verified");
        }

        Write(Workspace.PatchFileName, $"TES4 {PatchSettings.VersionStamp} quest markers");
        WriteReport();
    }

    public static TheoryData<string> Variants => [.. SkyshardsVariant.All.Select(v => v.Id)];

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ReturnsTheFilesItsReportVerifiedInLayoutOrder()
    {
        var files = ReleasePackager.CommittedFiles(_paths);

        Assert.Equal(ModLayout.Files, files.Select(f => f.RelativePath));
        Assert.Equal(VerificationReportWriter.ReadFiles(_paths.VerificationReport), files);
    }

    [Fact]
    public void RefusesAMissingFileAndAFileOutsideTheMod()
    {
        File.Delete(ModLayout.PathIn(_paths.DistDirectory, Script));
        Write("readme.txt", "extra");

        var error = Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths));

        Assert.Contains($"{Script} : manquant", error.Message, StringComparison.Ordinal);
        Assert.Contains("readme.txt : ne fait pas partie du mod", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesBytesChangedSinceTheVerification()
    {
        Write(Script, "PEX edited by hand");

        var error = Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths));

        Assert.Contains($"{Script} : octets différents", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAPluginBuiltForAnotherVersion()
    {
        Write(Workspace.PatchFileName, $"TES4 {PatchSettings.ModName} 0.9.0: quest markers");
        WriteReport();

        var error = Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths));

        Assert.Contains(PatchSettings.VersionStamp, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAFolderWithoutItsReport()
    {
        File.Delete(_paths.VerificationReport);

        Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths));
    }

    [Fact]
    public void RefusesAVariantNeverPublished()
    {
        Directory.Delete(_paths.DistDirectory, recursive: true);

        Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths));
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void TheRepositoryDistFolderCanBeReleased(string variant)
    {
        var paths = Workspace.Locate().For(SkyshardsVariant.All.Single(v => v.Id == variant));

        Assert.Equal(ModLayout.Files, ReleasePackager.CommittedFiles(paths).Select(f => f.RelativePath));
    }

    /// <summary>Nexus files of <c>release/nexus.json</c>: one per variant, named after the archive CI builds.</summary>
    [Fact]
    public void TheNexusDeclarationNamesTheArchiveOfEveryVariant()
    {
        using var declaration = JsonDocument.Parse(File.ReadAllText(Path.Combine(Workspace.Locate().RepoRoot, "release", "nexus.json")));
        var files = declaration.RootElement.GetProperty("files").EnumerateObject()
            .ToDictionary(f => f.Name, f => f.Value.GetProperty("archiveName").GetString());

        Assert.Equal(SkyshardsVariant.All.Select(v => v.Id).Order(StringComparer.Ordinal), files.Keys.Order(StringComparer.Ordinal));
        Assert.All(SkyshardsVariant.All, v =>
            Assert.Equal(ReleasePackager.ArchiveFileName(v), files[v.Id]!.Replace("{version}", PatchSettings.Version, StringComparison.Ordinal)));
    }

    private void WriteReport()
    {
        var settings = new PatchSettings(ModKey.FromFileName(Workspace.PatchFileName), 1.70f, [], string.Empty, _paths.Variant);
        VerificationReportWriter.Write(
            _paths.VerificationReport,
            new VerificationReport(ShippedFile.In(_paths.DistDirectory), [], []),
            new ReportContext("dist/esl", "ABC", IsReleaseBase: true, "--header 1.70", settings));
    }

    private void Write(string relativePath, string content)
    {
        var path = ModLayout.PathIn(_paths.DistDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
