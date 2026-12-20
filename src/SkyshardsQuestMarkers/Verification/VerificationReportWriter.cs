using System.Globalization;
using System.Text.RegularExpressions;
using SkyshardsQuestMarkers.Patching;

namespace SkyshardsQuestMarkers.Verification;

/// <summary>Provenance of the verified mod folder, printed at the top of the report.</summary>
/// <param name="ModDirectory">Repository-relative path of the verified mod folder, <c>/</c>-separated.</param>
/// <param name="IsReleaseBase">The base is the file of the variant's Nexus release.</param>
/// <param name="HeaderProvenance">Option that chose the HEDR version, see <see cref="HeaderVersionOption.Describe"/>.</param>
internal sealed record ReportContext(string ModDirectory, string BaseSha256, bool IsReleaseBase, string HeaderProvenance, PatchSettings Settings);

/// <summary>Markdown report of a verification run; deterministic (no timestamp) so that it can be versioned.</summary>
internal static partial class VerificationReportWriter
{
    private const string FilesHeading = "## Fichiers";

    public static void Write(string path, VerificationReport report, ReportContext context)
    {
        var variant = context.Settings.Variant;
        var plugin = report.Plugin;
        List<string> lines =
        [
            $"# Vérification de {Workspace.PatchFileName}, variante {variant.Id}",
            string.Empty,
            "Généré par `dotnet run --project src/SkyshardsQuestMarkers -- build` (étape 5). Le plugin est relu deux fois :",
            "par un lecteur TES4 indépendant de Mutagen (format, en-tête, diff octet par octet avec les quêtes d'origine),",
            "puis par Mutagen (alias et targets confrontés à `mapping.csv`, quêtes ajoutées et tableaux de leur script).",
            "Les scripts livrés sont confrontés à leurs sources et à ce que le plugin leur attache. Le dossier de mod n'est",
            "publié dans `dist/` que si tous les contrôles passent.",
            string.Empty,
            "| | |",
            "|---|---|",
            $"| Dossier | `{context.ModDirectory}`, {report.Files.Count} fichiers (liste en fin de rapport) |",
            plugin is null ? "| Plugin | absent |" : $"| Plugin | `{plugin.RelativePath}`, {plugin.Size} octets, SHA-256 `{plugin.Sha256}` |",
            $"| Base | `Skyshards.esp` de « {Cell(variant.BaseModName)} » (Nexus {variant.NexusModId}), SHA-256 `{context.BaseSha256}`, "
                + (context.IsReleaseBase ? "fichier de la release |" : "**différent de la release** : patch valable pour ce fichier seulement |"),
            $"| Header | {context.Settings.HeaderVersion.ToString("0.00", CultureInfo.InvariantCulture)} (`{context.HeaderProvenance}`) |",
            $"| Masters | {string.Join(", ", context.Settings.Masters)} |",
            string.Empty,
            $"**Résultat : {report.Checks.Count(c => c.Passed)}/{report.Checks.Count} contrôles OK.**",
            string.Empty,
            "## Contrôles",
            string.Empty,
            "| Contrôle | Résultat | Détail |",
            "|---|---|---|",
            .. report.Checks.Select(c => $"| {Cell(c.Name)} | {(c.Passed ? "OK" : "**ÉCHEC**")} | {Cell(c.Detail)} |"),
        ];

        if (!report.Passed)
        {
            lines.AddRange([string.Empty, "## Échecs", string.Empty, .. report.Failures.Select(f => $"- {f}")]);
        }

        if (report.Quests.Count > 0)
        {
            lines.AddRange(
            [
                string.Empty,
                "## Quêtes overridées",
                string.Empty,
                "| Hold | Quête | FormKey | Objectifs mappés | Alias ajoutés | AliasID | ANAM avant → après | Targets ajoutées |",
                "|---|---|---|---:|---:|---|---|---:|",
                .. report.Quests.Select(q =>
                    $"| {Cell(q.Hold)} | {Cell(q.EditorId ?? "—")} | `{q.FormKey}` | {q.MappedObjectives} | {q.AddedAliasIds.Count} | {Ranges(q.AddedAliasIds)} "
                    + $"| {Value(q.NextAliasIdBefore)} → {Value(q.NextAliasIdAfter)} | {q.AddedTargets} |"),
                $"| **Total** | | | **{report.Quests.Sum(q => q.MappedObjectives)}** | **{report.Quests.Sum(q => q.AddedAliasIds.Count)}** | | "
                    + $"| **{report.Quests.Sum(q => q.AddedTargets)}** |",
            ]);
        }

        lines.AddRange(
        [
            string.Empty,
            FilesHeading,
            string.Empty,
            "| Fichier | Octets | SHA-256 |",
            "|---|---:|---|",
            .. report.Files.Select(f => $"| `{Cell(f.RelativePath)}` | {f.Size} | `{f.Sha256}` |"),
        ]);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Join('\n', lines) + "\n");
    }

    /// <summary>
    /// Files table of a report written by <see cref="Write"/>: the bytes the verification saw, which a committed
    /// <c>dist/</c> folder must still hold.
    /// </summary>
    public static IReadOnlyList<ShippedFile> ReadFiles(string path)
    {
        if (!File.Exists(path))
        {
            throw new PatcherException($"{path} absent : rapport de vérification introuvable.");
        }

        List<ShippedFile> files =
        [
            .. File.ReadLines(path)
                .SkipWhile(line => line != FilesHeading)
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
                .Select(line => FileRow().Match(line))
                .Where(match => match.Success)
                .Select(match => new ShippedFile(
                    match.Groups["path"].Value,
                    long.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture),
                    match.Groups["sha256"].Value)),
        ];
        if (files.Count == 0 || files.DistinctBy(f => f.RelativePath, StringComparer.Ordinal).Count() != files.Count)
        {
            throw new PatcherException($"{path} : table « {FilesHeading[3..]} » absente ou illisible.");
        }

        return files;
    }

    /// <summary>Contiguous IDs collapsed into ranges: <c>0–11</c>, <c>0–3, 7</c>.</summary>
    private static string Ranges(IReadOnlyList<uint> ids)
    {
        var parts = new List<string>();
        for (var i = 0; i < ids.Count; i++)
        {
            var start = i;
            while (i + 1 < ids.Count && ids[i + 1] == ids[i] + 1)
            {
                i++;
            }

            parts.Add(start == i ? $"{ids[i]}" : $"{ids[start]}–{ids[i]}");
        }

        return parts.Count == 0 ? "—" : string.Join(", ", parts);
    }

    private static string Value(uint? value) => value is { } v ? $"{v}" : "—";

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");

    /// <summary>A row of the files table: paths never hold <c>`</c> nor <c>|</c>.</summary>
    [GeneratedRegex(@"^\| `(?<path>[^`|]+)` \| (?<size>[0-9]+) \| `(?<sha256>[0-9A-F]{64})` \|$")]
    private static partial Regex FileRow();
}
