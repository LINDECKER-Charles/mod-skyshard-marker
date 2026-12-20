using System.IO.Compression;
using System.Text;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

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

    /// <summary>
    /// Files of the committed <c>dist/&lt;variante&gt;/</c> folder, to archive it without the game (CI): the folder
    /// holds exactly the layout, every file has the bytes listed by the committed verification report, and the plugin
    /// carries the current version. The plugin is not verified against its masters again: that needs the Skyshards
    /// originals, which only the maintainer's machine has. <c>build</c> ran that verification before publishing the
    /// folder and its report, and the report pins the bytes it saw.
    /// </summary>
    public static IReadOnlyList<ShippedFile> CommittedFiles(VariantPaths paths)
    {
        var modDirectory = paths.DistDirectory;
        if (!Directory.Exists(modDirectory))
        {
            throw new PatcherException($"{modDirectory} absent : variante {paths.Variant.Id} jamais publiée (commande build).");
        }

        var files = ShippedFile.In(modDirectory);
        var verified = VerificationReportWriter.ReadFiles(paths.VerificationReport).ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        var present = files.Select(f => f.RelativePath).ToList();
        List<string> problems =
        [
            .. ModLayout.Files.Except(present, StringComparer.Ordinal).Select(f => $"{f} : manquant"),
            .. present.Except(ModLayout.Files, StringComparer.Ordinal).Select(f => $"{f} : ne fait pas partie du mod"),
            .. files
                .Where(f => ModLayout.Files.Contains(f.RelativePath, StringComparer.Ordinal) && verified.GetValueOrDefault(f.RelativePath) != f)
                .Select(f => $"{f.RelativePath} : octets différents de ceux du rapport {Path.GetFileName(paths.VerificationReport)}"),
        ];
        if (File.Exists(paths.PatchPath) && !CarriesVersion(File.ReadAllBytes(paths.PatchPath)))
        {
            problems.Add($"{Workspace.PatchFileName} : description sans « {PatchSettings.VersionStamp} », plugin construit pour une autre version");
        }

        if (problems.Count > 0)
        {
            throw PatcherException.WithDetails($"{modDirectory} ne peut pas être archivé :", problems);
        }

        return files;
    }

    /// <summary>Lists the archives in the format of <c>sha256sum</c>, so that <c>sha256sum -c</c> checks a download.</summary>
    /// <param name="archives">File names of the archives with their SHA-256.</param>
    public static string WriteChecksums(string releaseDirectory, IEnumerable<(string FileName, string Sha256)> archives)
    {
        var path = Path.Combine(releaseDirectory, ChecksumsFileName);
        File.WriteAllText(path, string.Concat(archives.Select(a => $"{a.Sha256.ToLowerInvariant()}  {a.FileName}\n")));
        return path;
    }

    private static bool CarriesVersion(ReadOnlySpan<byte> plugin) =>
        plugin.IndexOf(Encoding.UTF8.GetBytes(PatchSettings.VersionStamp)) >= 0;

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
