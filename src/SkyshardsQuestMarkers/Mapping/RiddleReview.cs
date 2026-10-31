namespace SkyshardsQuestMarkers.Mapping;

internal enum RiddleVerdict
{
    /// <summary>The riddle designates the place next to the Skyshard.</summary>
    Coherente,

    /// <summary>Compatible with the surroundings but too vague to designate a single place.</summary>
    Plausible,

    /// <summary>The riddle designates another place: in-game check required.</summary>
    Incoherente,
}

/// <param name="Place">Place the reviewer identified from the riddle and the Skyshard surroundings.</param>
internal sealed record RiddleReview(string RefEditorId, RiddleVerdict Verdict, string Place, string Comment);

/// <summary>
/// Manual review of every riddle against the Skyshard surroundings (<c>data/riddle-review.csv</c>), versioned so
/// the confidence column of the mapping stays reproducible.
/// </summary>
internal static class RiddleReviews
{
    public static readonly IReadOnlyList<string> Header = ["ref_editorid", "verdict", "lieu", "commentaire"];

    public static IReadOnlyDictionary<string, RiddleReview> Load(string path)
    {
        if (!File.Exists(path))
        {
            Log.Warn($"Relecture des énigmes absente ({path}) : contrôle des énigmes limité aux mots communs.");
            return new Dictionary<string, RiddleReview>();
        }

        var rows = Csv.Parse(File.ReadAllText(path));
        if (rows.Count == 0 || !rows[0].SequenceEqual(Header))
        {
            throw new PatcherException($"{path} : en-tête attendu « {string.Join(",", Header)} ».");
        }

        var reviews = new Dictionary<string, RiddleReview>(StringComparer.OrdinalIgnoreCase);
        foreach (var (row, line) in rows.Skip(1).Select((row, i) => (row, i + 2)).Where(r => r.row.Any(f => f.Length > 0)))
        {
            if (row.Count != Header.Count || !Enum.TryParse<RiddleVerdict>(row[1], ignoreCase: true, out var verdict) || !Enum.IsDefined(verdict))
            {
                throw new PatcherException($"{path}:{line} : ligne invalide (verdict attendu : {string.Join(" | ", Enum.GetNames<RiddleVerdict>()).ToLowerInvariant()}).");
            }

            if (!reviews.TryAdd(row[0], new RiddleReview(row[0], verdict, row[2], row[3])))
            {
                throw new PatcherException($"{path}:{line} : {row[0]} relu deux fois.");
            }
        }

        return reviews;
    }
}
