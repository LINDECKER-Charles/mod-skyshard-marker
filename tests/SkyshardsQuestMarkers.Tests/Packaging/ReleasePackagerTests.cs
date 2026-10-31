using System.IO.Compression;
using System.Text;
using SkyshardsQuestMarkers.Packaging;
using SkyshardsQuestMarkers.Papyrus;

namespace SkyshardsQuestMarkers.Tests.Packaging;

/// <summary>
/// A release archive holds exactly the verified bytes, laid out at its root as mod managers install them, and only
/// depends on those bytes.
/// </summary>
public sealed class ReleasePackagerTests : IDisposable
{
    private static readonly string Script = ModLayout.CompiledScript(PatchScripts.Sync);
    private static readonly string Source = ModLayout.ShippedSource(PatchScripts.Sync);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-package-{Guid.NewGuid():N}");
    private readonly string _source;
    private readonly string _archive;

    public ReleasePackagerTests()
    {
        _source = Path.Combine(_root, "dist");
        _archive = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "release")).FullName, "release.zip");
        Write(Workspace.PatchFileName, "TES4 verified");
        Write(Script, "PEX verified");
        Write(Source, "Scriptname verified");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ArchivesTheVerifiedFilesAtItsRootInLayoutOrder()
    {
        var verified = ShippedFile.In(_source);

        var sha256 = ReleasePackager.Write(_source, verified, _archive);

        Assert.Equal(FileHash.Sha256(_archive), sha256);
        using var zip = ZipFile.OpenRead(_archive);
        Assert.Equal([Workspace.PatchFileName, Script, Source], zip.Entries.Select(e => e.FullName));
        Assert.All(zip.Entries, entry =>
        {
            Assert.Equal(File.ReadAllBytes(ModLayout.PathIn(_source, entry.FullName)), Content(entry));
            Assert.Equal(ReleasePackager.EntryTimestamp.DateTime, entry.LastWriteTime.DateTime);
        });
    }

    [Fact]
    public void OnlyDependsOnTheContentOfTheFiles()
    {
        var first = Path.Combine(_root, "first.zip");
        ReleasePackager.Write(_source, ShippedFile.In(_source), first);
        foreach (var file in ModLayout.Enumerate(_source))
        {
            File.SetLastWriteTimeUtc(ModLayout.PathIn(_source, file), new DateTime(2021, 6, 1, 12, 0, 0, DateTimeKind.Utc));
        }

        ReleasePackager.Write(_source, ShippedFile.In(_source), _archive);

        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(_archive));
    }

    [Fact]
    public void KeepsThePreviousArchiveWhenAFileChangedSinceItsVerification()
    {
        File.WriteAllText(_archive, "previous release");
        var verified = ShippedFile.In(_source);
        Write(Script, "PEX tampered");

        Assert.Throws<PatcherException>(() => ReleasePackager.Write(_source, verified, _archive));
        Assert.Equal("previous release", File.ReadAllText(_archive));
        Assert.Equal([_archive], Directory.GetFiles(Path.GetDirectoryName(_archive)!));
    }

    [Fact]
    public void ListsTheChecksumsInTheFormatOfSha256sum()
    {
        var release = Path.GetDirectoryName(_archive)!;

        var path = ReleasePackager.WriteChecksums(release, [("a.zip", "0A1B"), ("b.zip", "FFEE")]);

        Assert.Equal(Path.Combine(release, ReleasePackager.ChecksumsFileName), path);
        Assert.Equal("0a1b  a.zip\nffee  b.zip\n", File.ReadAllText(path, Encoding.ASCII));
    }

    private static byte[] Content(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private void Write(string relativePath, string content)
    {
        var path = ModLayout.PathIn(_source, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
