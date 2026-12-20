using System.Text.RegularExpressions;

namespace SkyshardsQuestMarkers.Papyrus;

/// <summary>
/// Declarations of a Papyrus source the verifier compares with the compiled file: script name, parent and auto
/// properties. Not a parser: it reads the one-line forms the shipped scripts use, comments removed.
/// </summary>
internal sealed partial record PscFile(string Name, string? Parent, IReadOnlyList<PapyrusProperty> AutoProperties)
{
    public static PscFile Parse(string text)
    {
        var code = CommentsOrStrings().Replace(text, m => m.Groups["string"].Success ? m.Value : string.Empty);
        var header = Header().Match(code);
        if (!header.Success)
        {
            throw new InvalidDataException("ligne Scriptname absente");
        }

        return new PscFile(
            header.Groups["name"].Value,
            header.Groups["parent"].Success ? header.Groups["parent"].Value : null,
            [.. AutoProperty().Matches(code).Select(m => new PapyrusProperty(m.Groups["name"].Value, m.Groups["type"].Value, m.Groups["hidden"].Success))]);
    }

    /// <summary>
    /// String literal returned by <c>String Function <paramref name="function"/>()</c> when its body is that single
    /// <c>Return "..."</c>; null otherwise.
    /// </summary>
    public static string? ReturnedLiteral(string text, string function)
    {
        var code = CommentsOrStrings().Replace(text, m => m.Groups["string"].Success ? m.Value : string.Empty);
        var match = Regex.Match(
            code,
            $@"^[ \t]*String[ \t]+Function[ \t]+{Regex.Escape(function)}[ \t]*\([ \t]*\)[ \t]*\r?\n[ \t]*Return[ \t]+""(?<value>[^""\\\r\n]*)""[ \t]*\r?\n[ \t]*EndFunction\b",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);
        return match.Success ? match.Groups["value"].Value : null;
    }

    /// <summary>String literals (kept: they may hold <c>;</c> or braces), block, doc and line comments (dropped).</summary>
    [GeneratedRegex("""(?<string>"(?:[^"\\\r\n]|\\.)*")|;/[\s\S]*?/;|\{[^}]*\}|;[^\r\n]*""")]
    private static partial Regex CommentsOrStrings();

    [GeneratedRegex(@"^[ \t]*Scriptname[ \t]+(?<name>\w+)(?:[ \t]+extends[ \t]+(?<parent>\w+))?", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex Header();

    [GeneratedRegex(@"^[ \t]*(?<type>\w+(?:\[\])?)[ \t]+Property[ \t]+(?<name>\w+)[ \t]+Auto(?:[ \t]+(?<hidden>Hidden))?[ \t]*\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex AutoProperty();
}
