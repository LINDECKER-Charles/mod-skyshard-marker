using System.Globalization;
using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Packaging;

/// <summary>
/// Checks of a committed plugin that need neither the game nor the Skyshards originals: the raw reader sees its
/// header, masters and quest markers. They catch a plugin rebuilt with other options than the release promises
/// (<c>--header auto</c> on a recent runtime gives 1.71, unreadable by 1.5.97) and a mapping edited without rebuild.
/// </summary>
internal static class CommittedPlugin
{
    /// <summary>
    /// Masters of both releases: the two Nexus builds of <c>Skyshards.esp</c> have Skyrim.esm as only master, and
    /// <see cref="PatchSettings.For"/> keeps that chain before Skyshards.esp.
    /// </summary>
    public static readonly IReadOnlyList<string> ReleaseMasters = [PluginContext.SkyrimEsm.ToString(), PluginContext.SkyshardsEsp.ToString()];

    private const int ListedDifferences = 5;

    /// <param name="pluginName">Plugin as named in the messages.</param>
    /// <param name="mappingName">Mapping as named in the messages.</param>
    public static IEnumerable<string> Problems(byte[] bytes, string pluginName, string mappingCsv, string mappingName)
    {
        RawPlugin plugin;
        try
        {
            plugin = RawPlugin.Parse(bytes);
        }
        catch (InvalidDataException ex)
        {
            return [$"{pluginName} : illisible ({ex.Message})"];
        }

        return [.. HeaderProblems(plugin, pluginName), .. MarkerProblems(plugin, pluginName, mappingCsv, mappingName)];
    }

    private static IEnumerable<string> HeaderProblems(RawPlugin plugin, string pluginName)
    {
        if (BitConverter.SingleToInt32Bits(plugin.Version) != BitConverter.SingleToInt32Bits(HeaderVersionOption.Classic))
        {
            yield return $"{pluginName} : HEDR {Hedr(plugin.Version)} au lieu de {Hedr(HeaderVersionOption.Classic)} "
                + "(la release promet la compatibilité 1.5.97 : build --header 1.70)";
        }

        if ((plugin.Flags & RawPlugin.LightFlag) == 0)
        {
            yield return $"{pluginName} : flags 0x{plugin.Flags:X}, flag ESL (0x200) attendu";
        }

        if (!plugin.Masters.SequenceEqual(ReleaseMasters, StringComparer.OrdinalIgnoreCase))
        {
            yield return $"{pluginName} : masters [{string.Join(", ", plugin.Masters)}] au lieu de [{string.Join(", ", ReleaseMasters)}]";
        }

        var description = plugin.Header.First("SNAM")?.ZString;
        if (description?.StartsWith(PatchSettings.VersionStamp, StringComparison.Ordinal) != true)
        {
            yield return $"{pluginName} : description sans « {PatchSettings.VersionStamp} » en tête, plugin construit pour une autre version";
        }
    }

    /// <summary>
    /// Targets of the overridden quests, each with the reference its alias is forced to, against the mapping rows: a
    /// multiset, since objective indexes are not guaranteed unique in a quest.
    /// </summary>
    private static List<string> MarkerProblems(RawPlugin plugin, string pluginName, string mappingCsv, string mappingName)
    {
        var (expected, mappingProblems) = ReadMapping(mappingCsv, mappingName);
        if (mappingProblems.Count > 0)
        {
            return mappingProblems;
        }

        List<Marker> actual;
        try
        {
            actual =
            [
                .. plugin.Records
                    .Where(r => r.Type == "QUST" && r.MasterIndex < plugin.Masters.Count)
                    .SelectMany(quest => RawQuestTargets.Read(quest).Select(t => new Marker(
                        Key(plugin, quest.FormId),
                        t.ObjectiveIndex,
                        t.ForcedReference is { } reference ? Key(plugin, reference) : null))),
            ];
        }
        catch (InvalidDataException ex)
        {
            return [$"{pluginName} : quête illisible ({ex.Message})"];
        }

        return
        [
            .. Listed(Without(expected, actual), m => $"{pluginName} : marqueur {m} de {mappingName} absent du plugin"),
            .. Listed(Without(actual, expected), m => $"{pluginName} : marqueur {m} absent de {mappingName}"),
        ];
    }

    private static (List<Marker> Markers, List<string> Problems) ReadMapping(string path, string mappingName)
    {
        if (!File.Exists(path))
        {
            return ([], [$"{mappingName} absent"]);
        }

        var rows = Csv.Parse(File.ReadAllText(path));
        var columns = rows.Count == 0 ? null : rows[0];
        int Column(string name) => columns?.ToList().IndexOf(name) ?? -1;
        int quest = Column("quest_formkey"), objective = Column("objective_index"), reference = Column("ref_formkey");
        if (quest < 0 || objective < 0 || reference < 0)
        {
            return ([], [$"{mappingName} : en-tête sans quest_formkey, objective_index et ref_formkey"]);
        }

        var markers = new List<Marker>();
        var problems = new List<string>();
        foreach (var (row, line) in rows.Skip(1).Select((row, i) => (row, i + 2)))
        {
            if (row.Count == MappingWriter.MappingHeader.Count
                && FormKey.TryFactory(row[quest], out var questKey)
                && ushort.TryParse(row[objective], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                && FormKey.TryFactory(row[reference], out var referenceKey))
            {
                markers.Add(new Marker(questKey, index, referenceKey));
            }
            else
            {
                problems.Add($"{mappingName} : ligne {line} illisible");
            }
        }

        if (problems.Count == 0 && markers.Count != Holds.ExpectedTotal)
        {
            problems.Add($"{mappingName} : {markers.Count} lignes au lieu de {Holds.ExpectedTotal}");
        }

        return (markers, problems);
    }

    /// <summary>FormKey of a raw FormID: master index in the high byte, the plugin's own records above its masters.</summary>
    private static FormKey Key(RawPlugin plugin, uint formId)
    {
        var index = (int)(formId >> 24);
        var owner = index < plugin.Masters.Count ? plugin.Masters[index] : Workspace.PatchFileName;
        return new FormKey(ModKey.FromFileName(owner), formId & 0xFF_FFFF);
    }

    /// <summary>Items of <paramref name="items"/> left once each item of <paramref name="removed"/> took one equal item away.</summary>
    private static List<Marker> Without(IEnumerable<Marker> items, IEnumerable<Marker> removed)
    {
        var left = removed.CountBy(m => m).ToDictionary();
        var remaining = new List<Marker>();
        foreach (var item in items)
        {
            if (left.TryGetValue(item, out var count) && count > 0)
            {
                left[item] = count - 1;
            }
            else
            {
                remaining.Add(item);
            }
        }

        return remaining;
    }

    private static IEnumerable<string> Listed(IReadOnlyList<Marker> markers, Func<Marker, string> describe) =>
        markers.Count <= ListedDifferences
            ? markers.Select(describe)
            : [.. markers.Take(ListedDifferences).Select(describe), $"… et {markers.Count - ListedDifferences} autre(s)"];

    private static string Hedr(float version) => version.ToString("0.00", CultureInfo.InvariantCulture);

    /// <param name="Reference">Reference the target's alias is forced to; null when it has none.</param>
    private sealed record Marker(FormKey Quest, ushort Objective, FormKey? Reference)
    {
        public override string ToString() =>
            $"{Quest} objectif {Objective} → {Reference?.ToString() ?? "alias sans référence forcée"}";
    }
}
