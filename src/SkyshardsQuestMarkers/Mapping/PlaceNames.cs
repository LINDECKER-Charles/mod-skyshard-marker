using System.Text;

namespace SkyshardsQuestMarkers.Mapping;

/// <summary>Splits place names and EditorIDs (<c>CamelCase</c>, digits, punctuation) into words for riddle matching.</summary>
internal static class PlaceNames
{
    private const int MinimumTokenLength = 4;

    private static readonly HashSet<string> NoiseWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Location", "Hold", "Exterior", "Interior", "World", "Region", "Skyrim", "Tamriel", "The", "And",
    };

    /// <summary><c>BleakFallsBarrowLocation</c> → <c>Bleak Falls Barrow</c>.</summary>
    public static string Humanize(string editorId) => string.Join(' ', SplitWords(editorId).Where(w => !w.Equals("Location", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Distinctive words usable to corroborate a riddle (noise words and short tokens dropped).</summary>
    public static IReadOnlyList<string> Tokens(string name) =>
        SplitWords(name)
            .Where(w => w.Length >= MinimumTokenLength && !NoiseWords.Contains(w) && !w.All(char.IsDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    internal static IEnumerable<string> SplitWords(string identifier)
    {
        var current = new StringBuilder();
        for (var i = 0; i < identifier.Length; i++)
        {
            var c = identifier[i];
            if (!char.IsLetterOrDigit(c))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }

                continue;
            }

            var startsWord = current.Length > 0 && (
                (char.IsUpper(c) && (char.IsLower(identifier[i - 1]) || (i + 1 < identifier.Length && char.IsLower(identifier[i + 1]) && char.IsUpper(identifier[i - 1]))))
                || char.IsDigit(c) != char.IsDigit(identifier[i - 1]));
            if (startsWord)
            {
                yield return current.ToString();
                current.Clear();
            }

            current.Append(c);
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }
}
