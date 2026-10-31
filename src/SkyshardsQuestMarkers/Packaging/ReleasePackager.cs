using System.IO.Compression;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Packaging;

/// <summary>
/// Release archives of the verified mod folders, ready for Nexus and mod managers: the files at the archive root, in
/// layout order, exactly the verified bytes. Entries carry a fixed timestamp instead of the build time, so the same
/// files give the same archive with a given .NET runtime (its zlib produces the compressed bytes).
/// </summary>
internal static class ReleasePackager
{
    public const string ChecksumsFileName = "SHA256SUMS.txt";

    /// <summary>Timestamp of every entry. The game and the mod managers ignore it.</summary>
    public static readonly DateTimeOffset EntryTimestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static string ArchiveFileName(SkyshardsVariant variant) => $"SkyshardsQuestMarkers-{PatchSettings.Version}-{variant.Id}.zip";

    /// <summary>
    /// Archives <paramref name="verifiedFiles"/> of <paramref name="modDirectory"/>, reads the archive back, then
    /// replaces <paramref name="archivePath"/> with it.
    /// </summary>
    /// <returns>Upper-case SHA-256 of the archive.</returns>
    public static string Write(string modDirectory, IReadOnlyList<ShippedFile> verifiedFiles, string archivePath)
    {
        var archive = Zip([.. verifiedFiles.Select(f => (f.RelativePath, f.ReadVerified(modDirectory)))]);
        var problems = Check(archive, verifiedFiles);
        if (problems.Count > 0)
        {
            throw PatcherException.WithDetails($"{Path.GetFileName(archivePath)} ne restitue pas les fichiers vérifiés :", problems);
        }

        AtomicFile.Write(archivePath, archive);
        return FileHash.Sha256(archive);
    }

    /// <summary>Lists the archives in the format of <c>sha256sum</c>, so that <c>sha256sum -c</c> checks a download.</summary>
    /// <param name="archives">File names of the archives with their SHA-256.</param>
    public static string WriteChecksums(string releaseDirectory, IEnumerable<(string FileName, string Sha256)> archives)
    {
        var path = Path.Combine(releaseDirectory, ChecksumsFileName);
        File.WriteAllText(path, string.Concat(archives.Select(a => $"{a.Sha256.ToLowerInvariant()}  {a.FileName}\n")));
        return path;
    }

    private static byte[] Zip(IReadOnlyList<(string RelativePath, byte[] Content)> files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (relativePath, content) in files)
            {
                var entry = zip.CreateEntry(relativePath, CompressionLevel.SmallestSize);
                entry.LastWriteTime = EntryTimestamp;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }

    /// <summary>Extracts the archive in memory and compares every entry with the verified files.</summary>
    private static List<string> Check(byte[] archive, IReadOnlyList<ShippedFile> verifiedFiles)
    {
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var problems = new List<string>();
        var entries = zip.Entries.Select(e => e.FullName).ToList();
        if (!entries.SequenceEqual(verifiedFiles.Select(f => f.RelativePath), StringComparer.Ordinal))
        {
            problems.Add($"entrées {string.Join(", ", entries)} au lieu de {string.Join(", ", verifiedFiles.Select(f => f.RelativePath))}");
        }

        foreach (var (entry, file) in zip.Entries.Zip(verifiedFiles))
        {
            using var content = entry.Open();
            if (FileHash.Sha256(content) != file.Sha256)
            {
                problems.Add($"{entry.FullName} : contenu différent du fichier vérifié");
            }
        }

        return problems;
    }
}
