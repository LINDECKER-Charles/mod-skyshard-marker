namespace SkyshardsQuestMarkers.Mapping;

/// <summary>Weak corroboration signal: does the riddle mention a word of a nearby place name?</summary>
internal static class RiddleMatcher
{
    private const int MinimumPrefixLength = 5;

    public static IReadOnlyList<string> MatchedTokens(string riddle, IEnumerable<string> placeNames)
    {
        var riddleWords = PlaceNames.SplitWords(riddle).Select(w => w.ToLowerInvariant()).ToList();
        return placeNames
            .SelectMany(PlaceNames.Tokens)
            .Select(t => t.ToLowerInvariant())
            .Distinct()
            .Where(token => riddleWords.Any(word =>
                word.StartsWith(token, StringComparison.Ordinal)
                || (word.Length >= MinimumPrefixLength && token.StartsWith(word, StringComparison.Ordinal))))
            .ToList();
    }
}
