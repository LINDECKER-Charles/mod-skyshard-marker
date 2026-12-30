using System.Globalization;
using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skse;

namespace SkyshardsQuestMarkers.Verification;

/// <param name="ModDirectory">Mod folder under test: the plugin, the SKSE plugin, the scripts and their sources (<see cref="ModLayout"/>).</param>
/// <param name="Original">Skyshards plugin the patch was built from (working copy of the MO2 winner).</param>
/// <param name="Sources">Repository sources the shipped scripts must come from.</param>
/// <param name="SkseSources">Repository sources the shipped SKSE plugin must come from.</param>
internal sealed record VerificationInput(string ModDirectory, ModPath Original, PatchSettings Settings, IReadOnlyList<MappingEntry> Mapping, ScriptSources Sources, SksePluginSources SkseSources)
{
    public string PatchPath => ModLayout.PathIn(ModDirectory, Workspace.PatchFileName);
}

/// <summary>
/// Step 5: reads the generated mod folder back — the plugin at byte level (format, header, diff against the
/// original records) and through Mutagen (aliases and targets against the mapping, added quests), then the shipped
/// scripts against their sources and the plugin — and reports every check.
/// </summary>
internal static class PatchVerifier
{
    private const string FormatCheck = "Format TES4";
    private const string QuestGroup = "QUST";

    public static VerificationReport Verify(VerificationInput input)
    {
        var files = ShippedFile.In(input.ModDirectory);
        if (!File.Exists(input.PatchPath))
        {
            return new VerificationReport(files, [new(FormatCheck, "plugin absent", [$"{Workspace.PatchFileName} absent du dossier"])], []);
        }

        RawPlugin patch;
        try
        {
            patch = RawPlugin.Read(input.PatchPath);
        }
        catch (InvalidDataException ex)
        {
            return new VerificationReport(files, [new(FormatCheck, "lecture brute impossible", [ex.Message])], []);
        }

        RawPlugin original;
        try
        {
            original = RawPlugin.Read(input.Original.Path);
        }
        catch (InvalidDataException ex)
        {
            throw new PatcherException($"Lecture brute de l'original {input.Original.Path} impossible : {ex.Message}", ex);
        }

        var quests = input.Mapping
            .GroupBy(e => e.QuestFormKey)
            .Select(g => new ExpectedQuest(
                g.Key,
                g.First().QuestEditorId ?? g.Key.ToString(),
                RawFormId(g.Key, original, input.Original.ModKey),
                RawFormId(g.Key, patch, input.Settings.PatchKey)))
            .ToList();
        var changes = new Dictionary<FormKey, QuestRecordChanges>();
        var diffFailures = new List<string>();
        foreach (var quest in quests)
        {
            var source = original.Records.SingleOrDefault(r => r.Type == QuestGroup && r.FormId == quest.OriginalFormId);
            var patched = patch.Records.FirstOrDefault(r => r.Type == QuestGroup && r.FormId == quest.PatchFormId);
            if (source is null || patched is null)
            {
                diffFailures.Add($"{quest.Name} : record absent de {(source is null ? "l'original" : "du patch")}");
                continue;
            }

            var diff = QuestRecordDiff.Compare(source, patched);
            changes[quest.FormKey] = diff;
            diffFailures.AddRange(diff.Violations.Select(v => $"{quest.Name} : {v}"));
        }

        List<VerificationCheck> checks =
        [
            TesFormat(patch),
            HeaderVersion(patch, input.Settings.HeaderVersion),
            LightPlugin(patch, original),
            Masters(patch, input.Settings.Masters),
            Content(patch, quests),
            new("Diff vs original (brut)", DiffSummary(changes.Values), diffFailures),
        ];

        var markers = MarkerChecks.Run(input, patch, changes);
        checks.AddRange(markers.Checks);
        checks.Add(AddedQuestChecks.Run(input));
        checks.Add(ScriptChecks.Run(input));
        checks.Add(SksePluginCheck.Run(input.ModDirectory, input.SkseSources));
        return new VerificationReport(files, checks, markers.Quests);
    }

    private static VerificationCheck TesFormat(RawPlugin patch)
    {
        var expected = patch.Records.Count + patch.GroupCount;
        return new(
            FormatCheck,
            $"lecture brute complète : en-tête TES4, {patch.GroupCount} GRUP, {patch.Records.Count} records ; HEDR numRecords = {patch.RecordCount}",
            patch.RecordCount == expected ? [] : [$"HEDR numRecords {patch.RecordCount} au lieu de {expected} (records + GRUP)"]);
    }

    private static VerificationCheck HeaderVersion(RawPlugin patch, float expected) =>
        new(
            "Header",
            $"HEDR {Hedr(patch.Version)}, attendu {Hedr(expected)} (option --header)",
            BitConverter.SingleToInt32Bits(patch.Version) == BitConverter.SingleToInt32Bits(expected) ? [] : [$"HEDR {Hedr(patch.Version)} au lieu de {Hedr(expected)}"]);

    private static VerificationCheck LightPlugin(RawPlugin patch, RawPlugin original)
    {
        var failures = new List<string>();
        if ((patch.Flags & RawPlugin.LightFlag) == 0)
        {
            failures.Add("flag ESL (0x200) absent");
        }

        if ((patch.Flags & RawPlugin.MasterFlag) != 0)
        {
            failures.Add("flag ESM (0x1) présent sur un .esp");
        }

        // String subrecords are copied verbatim: they only mean the same thing under the same Localized flag.
        var localized = (patch.Flags & RawPlugin.LocalizedFlag) != 0;
        if (localized != ((original.Flags & RawPlugin.LocalizedFlag) != 0))
        {
            failures.Add($"flag Localized (0x80) {(localized ? "présent" : "absent")}, contrairement à l'original");
        }

        // The patch's own FormIDs are fixed (a save keys script data by FormID): nothing else may be allocated.
        var allowed = AddedQuests(patch).Select(q => q.FormId).ToHashSet();
        var owned = patch.Records.Where(r => r.MasterIndex >= patch.Masters.Count).ToList();
        failures.AddRange(owned.Where(r => !allowed.Contains(r.FormId)).Select(r => $"FormID {r.FormId:X8} ({r.Type}) alloué hors des quêtes du patch"));
        var maxObjectId = owned.Select(r => r.FormId & 0xFF_FFFF).DefaultIfEmpty(0u).Max();
        if (owned.Count > 0 && patch.NextObjectId <= maxObjectId)
        {
            failures.Add($"HEDR nextObjectId 0x{patch.NextObjectId:X} ≤ FormID le plus haut 0x{maxObjectId:X}");
        }

        return new(
            "Flag ESL",
            $"flags 0x{patch.Flags:X} : ESL, pas ESM, Localized {(localized ? "présent" : "absent")} comme l'original ; "
                + $"FormID alloués : {string.Join(", ", owned.Select(r => $"{r.FormId & 0xFF_FFFF:X3}"))}, fixes, dans la plage ESL ; "
                + $"HEDR nextObjectId 0x{patch.NextObjectId:X}",
            failures);
    }

    private static VerificationCheck Masters(RawPlugin patch, IReadOnlyList<ModKey> expected)
    {
        var expectedNames = expected.Select(m => m.ToString()).ToList();
        return new(
            "Masters",
            $"{string.Join(", ", patch.Masters)} (ordre compris)",
            patch.Masters.SequenceEqual(expectedNames, StringComparer.OrdinalIgnoreCase)
                ? []
                : [$"[{string.Join(", ", patch.Masters)}] au lieu de [{string.Join(", ", expectedNames)}]"]);
    }

    private static VerificationCheck Content(RawPlugin patch, IReadOnlyList<ExpectedQuest> overrides)
    {
        var failures = new List<string>();
        if (!patch.Groups.SequenceEqual([QuestGroup]))
        {
            failures.Add($"groupes [{string.Join(", ", patch.Groups)}] au lieu de [{QuestGroup}]");
        }

        failures.AddRange(patch.Records.Where(r => r.Type != QuestGroup).Select(r => $"enregistrement {r.Type} {r.FormId:X8} inattendu"));
        failures.AddRange(patch.Records.GroupBy(r => r.FormId).Where(g => g.Count() > 1).Select(g => $"FormID {g.Key:X8} présent {g.Count()} fois"));
        var expected = overrides.ToDictionary(q => q.PatchFormId, q => q.Name);
        foreach (var (formId, editorId) in AddedQuests(patch))
        {
            expected[formId] = editorId;
            if (patch.Records.FirstOrDefault(r => r.FormId == formId) is { } record && record.EditorId != editorId)
            {
                failures.Add($"FormID {formId:X8} : EDID « {record.EditorId} » au lieu de {editorId}");
            }
        }

        var actual = patch.Records.Select(r => r.FormId).ToHashSet();
        failures.AddRange(expected.Where(q => !actual.Contains(q.Key)).Select(q => $"{q.Value} absente"));
        failures.AddRange(actual.Where(id => !expected.ContainsKey(id)).Select(id => $"enregistrement {id:X8} ni quête de hold ni quête du patch"));
        return new(
            "Contenu",
            $"{patch.Records.Count} QUST : un override par quête de hold ({overrides.Count} attendus) et les quêtes du patch "
                + $"{string.Join(", ", PatchQuests.Added.Select(q => q.EditorId))}, rien d'autre",
            failures);
    }

    private static string DiffSummary(IEnumerable<QuestRecordChanges> changes)
    {
        var list = changes.ToList();
        return $"{list.Count} QUST comparés octet par octet : {list.Sum(c => c.AddedTargets.Count)} QSTA insérés en fin d'objectif, "
            + $"{list.Sum(c => c.AddedAliases.Count)} blocs d'alias ajoutés après les alias existants, "
            + $"{list.Count(c => c.OriginalNextAliasId != c.PatchedNextAliasId)} ANAM modifiés ; en-têtes et autres subrecords identiques";
    }

    /// <summary>Raw FormIDs of the quests the patch adds: fixed object IDs, under the patch's own master index.</summary>
    private static IEnumerable<(uint FormId, string EditorId)> AddedQuests(RawPlugin patch) =>
        PatchQuests.Added.Select(q => (((uint)patch.Masters.Count << 24) | q.Id, q.EditorId));

    /// <summary>FormID of <paramref name="key"/> as encoded in <paramref name="plugin"/>: master index in the high byte.</summary>
    private static uint RawFormId(FormKey key, RawPlugin plugin, ModKey self)
    {
        var index = key.ModKey == self
            ? plugin.Masters.Count
            : plugin.Masters.ToList().FindIndex(m => string.Equals(m, key.ModKey.ToString(), StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 0 : ((uint)index << 24) | key.ID;
    }

    private static string Hedr(float version) => version.ToString("0.00", CultureInfo.InvariantCulture);

    private sealed record ExpectedQuest(FormKey FormKey, string Name, uint OriginalFormId, uint PatchFormId);
}
