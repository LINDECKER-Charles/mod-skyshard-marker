using System.Globalization;
using System.Text.RegularExpressions;
using SkyshardsQuestMarkers.Setup;

namespace SkyshardsQuestMarkers.Skyshards;

/// <param name="Revision">Revision of the sources checked; <c>null</c> when the sources were unavailable.</param>
internal sealed record PapyrusContractReport(string? Revision, IReadOnlyList<string> Violations)
{
    public bool Verified => Revision is not null && Violations.Count == 0;
}

/// <summary>
/// Checks, in the cloned Papyrus sources, the rules <see cref="SkyshardsConventions"/> and the shipped scripts rely
/// on, so a change of the mod's scripts cannot silently invalidate the mapping or the MCM hold statuses. Matching is done on comment-free, whitespace-free,
/// lower-cased code (Papyrus is case-insensitive, <c>\</c> continues a line).
/// </summary>
internal static partial class PapyrusContract
{
    private const string FunctionsScript = "DMN_SkyshardsFunctions.psc";
    private const string ManagerScript = "DMN_SkyshardsQuestManager.psc";

    /// <summary>setQuestObjectiveDisplayed and setQuestObjectiveCompleted both map helper alias enum1 to objective 10 * (1 + enum1).</summary>
    private const string ObjectiveRule = "enum2=10*(1+enum1)";

    /// <summary>
    /// setQuestStage sets stage 10 * enum: with the manager passing the number of Skyshards found (k), each Skyshard
    /// absorbed changes the stage of its hold quest, which SkyshardsQM_Sync.HoldStatuses uses to recompute a status.
    /// </summary>
    private static readonly string[] StageRules = ["enum=10*enum", "qst.setstage(enum)"];

    /// <summary>
    /// The manager walks the helper aliases (index l) and drives the hold quest of the same hold index, setting its
    /// stage from the number of Skyshards found.
    /// </summary>
    private static readonly string[] ManagerCalls =
    [
        "getquestalias(holdquesthelper[holdindex],l)",
        "setquestobjectivedisplayed(ref,holdquest[holdindex],l,",
        "setquestobjectivecompleted(ref,holdquest[holdindex],l,",
        "setqueststage(holdquest[holdindex],k,",
    ];

    public static PapyrusContractReport Verify(PapyrusSources? sources)
    {
        if (sources is null)
        {
            return new PapyrusContractReport(null, []);
        }

        var violations = new List<string>();
        var functions = Load(sources, FunctionsScript, violations);
        if (functions is not null && CountOccurrences(functions, ObjectiveRule) < 2)
        {
            violations.Add($"{FunctionsScript} : règle « {ObjectiveRule} » absente de setQuestObjectiveDisplayed/Completed.");
        }

        if (functions is not null)
        {
            violations.AddRange(StageRules.Where(rule => !functions.Contains(rule, StringComparison.Ordinal)).Select(rule => $"{FunctionsScript} : règle « {rule} » absente de setQuestStage."));
        }

        var manager = Load(sources, ManagerScript, violations);
        if (manager is not null)
        {
            violations.AddRange(ManagerCalls.Where(call => !manager.Contains(call, StringComparison.Ordinal)).Select(call => $"{ManagerScript} : appel « {call} » introuvable."));
        }

        foreach (var hold in Holds.All)
        {
            var helper = Load(sources, hold.HelperScriptName + ".psc", violations);
            if (helper is null)
            {
                continue;
            }

            var match = HoldIndexGetter().Match(helper);
            if (!match.Success || int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) != hold.Index)
            {
                violations.Add($"{hold.HelperScriptName}.psc : holdIndex {(match.Success ? match.Groups[1].Value : "introuvable")}, attendu {hold.Index}.");
            }
        }

        return new PapyrusContractReport(sources.Revision, violations);
    }

    private static string? Load(PapyrusSources sources, string fileName, List<string> violations)
    {
        var path = Path.Combine(sources.ScriptsDirectory, fileName);
        if (!File.Exists(path))
        {
            violations.Add($"{fileName} absent des sources.");
            return null;
        }

        return Normalize(File.ReadAllText(path));
    }

    internal static string Normalize(string code)
    {
        var lines = BlockComment().Replace(code, string.Empty)
            .Split('\n')
            .Select(line => line.IndexOf(';', StringComparison.Ordinal) is var i and >= 0 ? line[..i] : line);
        var withoutComments = DocComment().Replace(string.Join('\n', lines), string.Empty);
        return string.Concat(withoutComments.Where(c => !char.IsWhiteSpace(c) && c != '\\')).ToLowerInvariant();
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    [GeneratedRegex(@"intpropertyholdindexhiddenintfunctionget\(\)return(\d+)endfunction")]
    private static partial Regex HoldIndexGetter();

    [GeneratedRegex(@";/.*?/;", RegexOptions.Singleline)]
    private static partial Regex BlockComment();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex DocComment();
}
