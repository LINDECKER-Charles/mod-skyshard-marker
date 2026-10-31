using System.Globalization;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Mapping;

/// <summary>Writes <c>mapping.csv</c> (columns fixed by the brief) and the detailed controls behind each row.</summary>
internal static class MappingWriter
{
    /// <summary>Bethesda units: 64 units = 1 yard.</summary>
    private const float MetersPerUnit = 0.9144f / 64f;

    public static readonly IReadOnlyList<string> MappingHeader =
        ["hold", "quest_editorid", "quest_formkey", "objective_index", "objective_text", "ref_formkey", "cell_or_worldspace", "x", "y", "z", "source_du_mapping", "confiance"];

    public static readonly IReadOnlyList<string> ChecksHeader =
    [
        "hold", "objective_index", "objective_text", "helper_alias", "ref_editorid", "ref_formkey",
        "controle_nom", "cellule", "location_cellule", "chaine_locations", "hold_geo", "controle_geo",
        "lieux_proches", "mots_communs", "controle_enigme", "lieu_enigme", "commentaire_enigme", "confiance",
    ];

    public static void WriteMapping(string path, MappingResult result) =>
        Csv.Write(path, MappingHeader, result.Entries.Select(e => new[]
        {
            e.Hold.DisplayName,
            e.QuestEditorId,
            e.QuestFormKey.ToString(),
            Number(e.ObjectiveIndex),
            e.ObjectiveText,
            e.RefFormKey.ToString(),
            $"{e.Worldspace} ({e.Checks.Geo.Grid.X},{e.Checks.Geo.Grid.Y})",
            Number(e.Position.X),
            Number(e.Position.Y),
            Number(e.Position.Z),
            Source(e, result.Papyrus),
            Label(e.Confidence),
        }));

    public static void WriteChecks(string path, MappingResult result) =>
        Csv.Write(path, ChecksHeader, result.Entries.Select(e => new[]
        {
            e.Hold.DisplayName,
            Number(e.ObjectiveIndex),
            e.ObjectiveText,
            $"{e.HelperEditorId} #{e.HelperAlias.Id} « {e.HelperAlias.Name} »",
            e.RefEditorId,
            e.RefFormKey.ToString(),
            Label(e.Checks.Naming),
            $"{e.Worldspace} ({e.Checks.Geo.Grid.X},{e.Checks.Geo.Grid.Y})",
            e.Checks.Geo.Location is { } location ? $"{location.Label} ({location.EditorId})" : null,
            e.Checks.Geo.LocationChain,
            GeoVotes(e.Checks.Geo),
            Label(e.Checks.Geography),
            string.Join(" ; ", e.Checks.NearestPlaces.Select(p => $"{p.Place.Name} [{p.Place.Type}] ({Distance(p.Distance)}, {(p.Place.Hold is { } h ? Holds.Get(h).DisplayName : "?")})")),
            string.Join(" ", e.Checks.RiddleWords),
            Label(e.Checks.Riddle),
            e.Checks.Review?.Place,
            e.Checks.Review?.Comment,
            Label(e.Confidence),
        }));

    public static string Label(Confidence confidence) => confidence switch
    {
        Confidence.Haute => "haute",
        Confidence.Moyenne => "moyenne",
        _ => "faible",
    };

    public static string Label(CheckStatus status) => status switch
    {
        CheckStatus.Ok => "ok",
        CheckStatus.Partiel => "partiel",
        CheckStatus.Echec => "échec",
        _ => "non vérifié",
    };

    private static string Source(MappingEntry e, PapyrusContractReport papyrus)
    {
        var rule = papyrus.Verified ? $"règle Papyrus 10*(1+id) vérifiée @ {papyrus.Revision}" : "règle Papyrus 10*(1+id) (sources non revérifiées)";
        var riddle = e.Checks.Review is { } review ? $"énigme {review.Verdict.ToString().ToLowerInvariant()}" : $"énigme {Label(e.Checks.Riddle)}";
        return $"VMAD {SkyshardsConventions.QuestDataScript}[{e.Hold.Index}] + {rule} : alias {e.HelperAlias.Id} de {e.HelperEditorId} -> objectif {e.ObjectiveIndex}"
            + $" ; contrôles : nom {Label(e.Checks.Naming)}, géo {Label(e.Checks.Geography)}, {riddle}";
    }

    private static string GeoVotes(GeoLocation geo) => geo.Method switch
    {
        GeoMethod.CellLocation => $"{Holds.Get(geo.Votes[0]).DisplayName} (location de la cellule)",
        GeoMethod.Neighbourhood => $"{string.Join(" / ", geo.Votes.Select(h => Holds.Get(h).DisplayName))} (voisinage)",
        _ => string.Empty,
    };

    private static string Distance(float units)
    {
        var meters = units * MetersPerUnit;
        return meters < 1000 ? $"{Number(MathF.Round(meters / 10) * 10)} m" : $"{(meters / 1000).ToString("0.0", CultureInfo.InvariantCulture)} km";
    }

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Number(ushort value) => value.ToString(CultureInfo.InvariantCulture);
}
