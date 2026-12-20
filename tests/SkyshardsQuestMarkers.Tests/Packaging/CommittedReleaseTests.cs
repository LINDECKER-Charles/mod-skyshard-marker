using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Packaging;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Packaging;

/// <summary>
/// CI archives the committed <c>dist/</c> folders without the game: only when each one holds exactly the mod files,
/// with the bytes its committed verification report lists, that report passed on the release base, and the plugin
/// has the release header, masters, version and the markers of the committed mapping.
/// </summary>
public sealed class CommittedReleaseTests : IDisposable
{
    private const int RecordHeaderSize = 24;
    private const string PluginName = $"dist/esl/{Workspace.PatchFileName}";
    private const string ReportName = "docs/esl/verification.md";
    private const string MappingName = "docs/esl/mapping.csv";

    private static readonly string Script = ModLayout.CompiledScript(PatchScripts.Sync);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-committed-{Guid.NewGuid():N}");
    private readonly VariantPaths _paths;

    /// <summary>A copy of the repository's esl release, with a passing report written for the copy.</summary>
    public CommittedReleaseTests()
    {
        var release = Workspace.Locate().For(SkyshardsVariant.Esl);
        _paths = new VariantPaths(SkyshardsVariant.Esl, _root, _root);
        foreach (var file in ModLayout.Files)
        {
            var target = ModLayout.PathIn(_paths.DistDirectory, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(ModLayout.PathIn(release.DistDirectory, file), target);
        }

        Directory.CreateDirectory(_paths.DocsDirectory);
        File.Copy(release.MappingCsv, _paths.MappingCsv);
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
        File.WriteAllText(Path.Combine(_paths.DistDirectory, "readme.txt"), "extra");

        var error = Refused();

        Assert.Contains($"{Script} : manquant", error, StringComparison.Ordinal);
        Assert.Contains("readme.txt : ne fait pas partie du mod", error, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesBytesChangedSinceTheVerification()
    {
        File.WriteAllText(ModLayout.PathIn(_paths.DistDirectory, Script), "PEX edited by hand");

        Assert.Contains($"{Script} : octets différents de ceux du rapport {ReportName}", Refused(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAPluginBuiltForAnotherVersion()
    {
        var otherVersion = PatchSettings.VersionStamp.Replace(PatchSettings.Version, new string('9', PatchSettings.Version.Length), StringComparison.Ordinal);
        WritePlugin(Replace(Plugin(), Encoding.UTF8.GetBytes(PatchSettings.VersionStamp), Encoding.UTF8.GetBytes(otherVersion)));

        Assert.Contains($"{PluginName} : description sans « {PatchSettings.VersionStamp} »", Refused(), StringComparison.Ordinal);
    }

    /// <summary><c>build --header auto</c> on a runtime from 1.6.1130 on: 1.5.97 cannot load the plugin.</summary>
    [Fact]
    public void RefusesAPluginWithTheExtendedHeader()
    {
        var plugin = Plugin();
        BinaryPrimitives.WriteSingleLittleEndian(plugin.AsSpan(HedrData(plugin)), HeaderVersionOption.Extended);
        WritePlugin(plugin);

        Assert.Contains($"{PluginName} : HEDR 1.71 au lieu de 1.70", Refused(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAPluginWithoutTheEslFlag()
    {
        var plugin = Plugin();
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(plugin.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(plugin.AsSpan(8), flags & ~RawPlugin.LightFlag);
        WritePlugin(plugin);

        Assert.Contains($"{PluginName} : flags 0x0, flag ESL (0x200) attendu", Refused(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAnExtraMaster()
    {
        WritePlugin(WithMaster(Plugin(), "Extra.esm"));

        Assert.Contains(
            $"{PluginName} : masters [Skyrim.esm, Skyshards.esp, Extra.esm] au lieu de [Skyrim.esm, Skyshards.esp]",
            Refused(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAReportWithFailures()
    {
        WriteReport(checks: [new VerificationCheck("Header", "HEDR 1.71, attendu 1.70", ["HEDR 1.71 au lieu de 1.70"])]);

        var error = Refused();

        Assert.Contains($"{ReportName} : 0/1 contrôles OK", error, StringComparison.Ordinal);
        Assert.Contains($"{ReportName} : section « Échecs »", error, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAReportWithoutChecks()
    {
        WriteReport(checks: []);

        Assert.Contains($"{ReportName} : 0/0 contrôles OK", Refused(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAReportOnAnotherBase()
    {
        WriteReport(baseSha256: new string('0', 64));

        Assert.Contains($"{ReportName} : base SHA-256 {new string('0', 64)} hors release", Refused(), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAReportOfAnotherVariant()
    {
        WriteReport(variant: SkyshardsVariant.Original);

        Assert.Contains($"{ReportName} : rapport de la variante original au lieu de esl", Refused(), StringComparison.Ordinal);
    }

    /// <summary>Two refs swapped in mapping.csv: the committed plugin still points each objective to the old one.</summary>
    [Fact]
    public void RefusesAMappingChangedWithoutRebuild()
    {
        var rows = Csv.Parse(File.ReadAllText(_paths.MappingCsv)).Select(r => r.ToArray()).ToList();
        var reference = MappingWriter.MappingHeader.ToList().IndexOf("ref_formkey");
        (rows[1][reference], rows[2][reference]) = (rows[2][reference], rows[1][reference]);
        Csv.Write(_paths.MappingCsv, MappingWriter.MappingHeader, rows.Skip(1));

        var error = Refused();

        Assert.Contains($"objectif {rows[1][3]} → {rows[1][reference]} de {MappingName} absent du plugin", error, StringComparison.Ordinal);
        Assert.Contains($"objectif {rows[1][3]} → {rows[2][reference]} absent de {MappingName}", error, StringComparison.Ordinal);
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

    /// <summary>The repository plugins hold one forced marker per mapping row, so the mapping check sees real data.</summary>
    [Theory]
    [MemberData(nameof(Variants))]
    public void TheRepositoryPluginsCarryEveryMappedMarker(string variant)
    {
        var paths = Workspace.Locate().For(SkyshardsVariant.All.Single(v => v.Id == variant));
        var plugin = RawPlugin.Read(paths.PatchPath);

        var targets = plugin.Records.Where(r => r.Type == "QUST" && r.MasterIndex < plugin.Masters.Count).SelectMany(RawQuestTargets.Read).ToList();

        Assert.Equal(Holds.ExpectedTotal, targets.Count);
        Assert.All(targets, t => Assert.NotNull(t.ForcedReference));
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

    /// <summary>Offset of the HEDR data in the TES4 header.</summary>
    private static int HedrData(byte[] plugin) => plugin.AsSpan(RecordHeaderSize).IndexOf("HEDR"u8) + RecordHeaderSize + 6;

    private static byte[] Replace(byte[] bytes, byte[] old, byte[] replacement)
    {
        var index = bytes.AsSpan().IndexOf(old);
        Assert.True(index >= 0 && old.Length == replacement.Length);
        replacement.CopyTo(bytes, index);
        return bytes;
    }

    /// <summary>Appends a MAST/DATA pair to the TES4 header, as a plugin rebuilt on another load order would list it.</summary>
    private static byte[] WithMaster(byte[] plugin, string master)
    {
        byte[] added = [.. Subrecord("MAST", Encoding.ASCII.GetBytes(master + "\0")), .. Subrecord("DATA", new byte[8])];
        var size = BinaryPrimitives.ReadInt32LittleEndian(plugin.AsSpan(4));
        byte[] patched = [.. plugin[..(RecordHeaderSize + size)], .. added, .. plugin[(RecordHeaderSize + size)..]];
        BinaryPrimitives.WriteInt32LittleEndian(patched.AsSpan(4), size + added.Length);
        return patched;
    }

    private static byte[] Subrecord(string type, byte[] data)
    {
        var bytes = new byte[6 + data.Length];
        Encoding.ASCII.GetBytes(type).CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), (ushort)data.Length);
        data.CopyTo(bytes, 6);
        return bytes;
    }

    private string Refused() => Assert.Throws<PatcherException>(() => ReleasePackager.CommittedFiles(_paths)).Message;

    private byte[] Plugin() => File.ReadAllBytes(_paths.PatchPath);

    /// <summary>Writes the plugin and a passing report of the new bytes, so that only the plugin itself is at fault.</summary>
    private void WritePlugin(byte[] bytes)
    {
        File.WriteAllBytes(_paths.PatchPath, bytes);
        WriteReport();
    }

    private void WriteReport(IReadOnlyList<VerificationCheck>? checks = null, string? baseSha256 = null, SkyshardsVariant? variant = null)
    {
        var reportVariant = variant ?? _paths.Variant;
        var sha256 = baseSha256 ?? reportVariant.ReleaseSha256;
        var settings = new PatchSettings(ModKey.FromFileName(Workspace.PatchFileName), HeaderVersionOption.Classic, [], string.Empty, reportVariant);
        VerificationReportWriter.Write(
            _paths.VerificationReport,
            new VerificationReport(ShippedFile.In(_paths.DistDirectory), checks ?? [new VerificationCheck("Header", "HEDR 1.70, attendu 1.70", [])], []),
            new ReportContext("dist/esl", sha256, reportVariant.IsReleaseBase(sha256), "--header 1.70", settings));
    }
}
