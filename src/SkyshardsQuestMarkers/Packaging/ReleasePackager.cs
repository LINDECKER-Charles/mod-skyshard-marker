using System.IO.Compression;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Packaging;

/// <summary>
/// Release archives of the verified mod folders, ready for Nexus and mod managers: the files at the archive root, in
/// layout order, exactly the verified bytes, then the <c>fomod/</c> installer. Entries carry a fixed timestamp instead of the build time, so the same
/// files give the same archive with a given .NET runtime (its zlib produces the compressed bytes).
/// </summary>
internal static class ReleasePackager
{
    public const string ChecksumsFileName = "SHA256SUMS.txt";

    /// <summary>Timestamp of every entry. The game and the mod managers ignore it.</summary>
    public static readonly DateTimeOffset EntryTimestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static string ArchiveFileName(SkyshardsVariant variant) => $"SkyshardsQuestMarkers-{PatchSettings.Version}-{variant.Id}.zip";

    /// <summary>
    /// Archives <paramref name="verifiedFiles"/> of <paramref name="modDirectory"/> followed by the FOMOD installer of
    /// <paramref name="variant"/> (see <see cref="FomodInstaller"/>), reads the archive back, then replaces
    /// <paramref name="archivePath"/> with it.
    /// </summary>
    /// <param name="bannerPath">PNG shown by the installer.</param>
    /// <returns>Upper-case SHA-256 of the archive.</returns>
    public static string Write(string modDirectory, IReadOnlyList<ShippedFile> verifiedFiles, SkyshardsVariant variant, string bannerPath, string archivePath)
    {
        if (!File.Exists(bannerPath))
        {
            throw new PatcherException($"{bannerPath} absent : bannière de l'installeur FOMOD.");
        }

        var entries = new List<(string RelativePath, byte[] Content)>(verifiedFiles.Select(f => (f.RelativePath, f.ReadVerified(modDirectory))));
        entries.AddRange(FomodInstaller.Entries(variant, File.ReadAllBytes(bannerPath)));
        var archive = Zip(entries);
        var problems = Check(archive, entries);
        if (problems.Count > 0)
        {
            throw PatcherException.WithDetails($"{Path.GetFileName(archivePath)} ne restitue pas les fichiers vérifiés :", problems);
        }

        AtomicFile.Write(archivePath, archive);
        return FileHash.Sha256(archive);
    }

    /// <summary>
    /// Files of the committed <c>dist/&lt;variante&gt;/</c> folder, to archive it without the game (CI): the folder
    /// holds exactly the layout, every file has the bytes listed by the committed verification report, that report is
    /// the passing verification of the variant's release base, and the plugin has the release header, masters, version
    /// and the markers of the committed mapping (see <see cref="CommittedPlugin"/>). The plugin is not verified against
    /// its masters again: that needs the Skyshards originals, which only the maintainer's machine has. <c>build</c> ran
    /// that verification before publishing the folder and its report, and the report pins the bytes it saw.
    /// </summary>
    public static IReadOnlyList<ShippedFile> CommittedFiles(VariantPaths paths)
    {
        var modDirectory = paths.DistDirectory;
        if (!Directory.Exists(modDirectory))
        {
            throw new PatcherException($"{modDirectory} absent : variante {paths.Variant.Id} jamais publiée (commande build).");
        }

        var files = ShippedFile.In(modDirectory);
        var reportName = RepositoryPath(paths, paths.VerificationReport);
        var verified = VerificationReportWriter.ReadFiles(paths.VerificationReport).ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        var present = files.Select(f => f.RelativePath).ToList();
        List<string> problems =
        [
            .. ModLayout.Files.Except(present, StringComparer.Ordinal).Select(f => $"{f} : manquant"),
            .. present.Except(ModLayout.Files, StringComparer.Ordinal).Select(f => $"{f} : ne fait pas partie du mod"),
            .. files
                .Where(f => ModLayout.Files.Contains(f.RelativePath, StringComparer.Ordinal) && verified.GetValueOrDefault(f.RelativePath) != f)
                .Select(f => $"{f.RelativePath} : octets différents de ceux du rapport {reportName}"),
            .. ReportProblems(VerificationReportWriter.ReadSummary(paths.VerificationReport), paths.Variant, reportName),
        ];
        if (File.Exists(paths.PatchPath))
        {
            problems.AddRange(CommittedPlugin.Problems(
                File.ReadAllBytes(paths.PatchPath),
                RepositoryPath(paths, paths.PatchPath),
                paths.MappingCsv,
                RepositoryPath(paths, paths.MappingCsv)));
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

    /// <summary>A report vouches for the committed bytes only as the passing verification of the release base.</summary>
    private static IEnumerable<string> ReportProblems(VerificationReportSummary report, SkyshardsVariant variant, string reportName)
    {
        if (report.VariantId != variant.Id)
        {
            yield return $"{reportName} : rapport de la variante {report.VariantId ?? "(titre illisible)"} au lieu de {variant.Id}";
        }

        if (report.PassedChecks is not { } passed || report.TotalChecks is not { } total)
        {
            yield return $"{reportName} : ligne « **Résultat : N/N contrôles OK.** » absente ou répétée";
        }
        else if (total == 0 || passed != total)
        {
            yield return $"{reportName} : {passed}/{total} contrôles OK, tous attendus (au moins un)";
        }

        if (report.ListsFailures)
        {
            yield return $"{reportName} : section « Échecs » ou contrôle en échec, aucun attendu";
        }

        if (!report.IsReleaseBase || report.BaseSha256 is null || !variant.IsReleaseBase(report.BaseSha256))
        {
            yield return $"{reportName} : base SHA-256 {report.BaseSha256 ?? "illisible"}{(report.IsReleaseBase ? string.Empty : " hors release")}, "
                + $"attendu le Skyshards.esp de la release « {variant.BaseModName} » ({variant.ReleaseSha256})";
        }
    }

    /// <summary>Path relative to the output root, <c>/</c>-separated: <c>docs/esl/verification.md</c>.</summary>
    private static string RepositoryPath(VariantPaths paths, string path) =>
        Path.GetRelativePath(paths.OutputRoot, path).Replace(Path.DirectorySeparatorChar, '/');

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

    /// <summary>Extracts the archive in memory and compares every entry with the files it was built from.</summary>
    private static List<string> Check(byte[] archive, IReadOnlyList<(string RelativePath, byte[] Content)> expected)
    {
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var problems = new List<string>();
        var entries = zip.Entries.Select(e => e.FullName).ToList();
        if (!entries.SequenceEqual(expected.Select(f => f.RelativePath), StringComparer.Ordinal))
        {
            problems.Add($"entrées {string.Join(", ", entries)} au lieu de {string.Join(", ", expected.Select(f => f.RelativePath))}");
        }

        foreach (var (entry, file) in zip.Entries.Zip(expected))
        {
            using var content = entry.Open();
            if (FileHash.Sha256(content) != FileHash.Sha256(file.Content))
            {
                problems.Add($"{entry.FullName} : contenu différent du fichier d'origine");
            }
        }

        return problems;
    }
}
