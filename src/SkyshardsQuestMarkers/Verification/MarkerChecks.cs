using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Verification;

internal sealed record MarkerCheckResult(IReadOnlyList<VerificationCheck> Checks, IReadOnlyList<QuestOverrideSummary> Quests);

/// <summary>
/// Mutagen round-trip of the generated plugin, confronted with the mapping and with the raw reader: one forced
/// reference alias per Skyshard, one target per mapped objective pointing at it, consistent alias IDs and ANAM,
/// every other quest field equal to the original.
/// </summary>
internal static class MarkerChecks
{
    private const string ReadBackCheck = "Relecture Mutagen";

    /// <summary>Subrecords of an alias holding a forced reference only, as the Creation Kit writes it.</summary>
    private static readonly string[] AliasLayout = ["ALST", "ALID", "FNAM", "ALFR", "VTCK", "ALED"];

    /// <summary>Everything but the fields the patch is allowed to extend: aliases, objective targets, ANAM.</summary>
    private static readonly Quest.TranslationMask UnchangedFields = new(defaultOn: true)
    {
        Aliases = new QuestAlias.TranslationMask(defaultOn: false, onOverall: false),
        NextAliasID = false,
        Objectives = new QuestObjective.TranslationMask(defaultOn: true)
        {
            Targets = new QuestObjectiveTarget.TranslationMask(defaultOn: false, onOverall: false),
        },
    };

    public static MarkerCheckResult Run(VerificationInput input, RawPlugin rawPatch, IReadOnlyDictionary<FormKey, QuestRecordChanges> rawChanges)
    {
        try
        {
            using var original = PluginContext.OpenOverlay(input.Original.ModKey, input.Original.Path);
            using var patch = PluginContext.OpenOverlay(input.Settings.PatchKey, input.PatchPath);
            var originals = original.Quests.ToDictionary(q => q.FormKey);
            var patched = patch.Quests.ToDictionary(q => q.FormKey);
            var missing = new List<string>();
            var quests = new List<QuestUnderTest>();
            foreach (var entries in input.Mapping.GroupBy(e => e.QuestFormKey))
            {
                var first = entries.First();
                var name = first.QuestEditorId ?? entries.Key.ToString();
                if (!originals.TryGetValue(entries.Key, out var source) || !patched.TryGetValue(entries.Key, out var target))
                {
                    missing.Add($"{name} : quête absente {(originals.ContainsKey(entries.Key) ? "du patch" : "de l'original")}");
                    continue;
                }

                quests.Add(new QuestUnderTest(first.Hold, name, [.. entries.OrderBy(e => e.ObjectivePosition)], source, target, rawChanges.GetValueOrDefault(entries.Key)));
            }

            var addedAliases = quests.Sum(q => q.AddedAliases.Count);
            return new MarkerCheckResult(
                [
                    ReadBack(patch, rawPatch, quests, missing),
                    Check(
                        "Diff vs original (Mutagen)",
                        $"{quests.Count} QUST relus : données, stages, objectifs (index, flags, textes), alias et targets d'origine égaux à l'original",
                        quests,
                        UnchangedFailures),
                    Check(
                        "Alias",
                        $"{addedAliases} ReferenceAlias, un par Skyshard mappé : Specific Reference sur la ref, flags {MarkerAliases.Flags}, "
                            + $"nom = EditorID de la ref, sans condition ; subrecords {string.Join(' ', AliasLayout)}",
                        quests,
                        AliasFailures),
                    Check("AliasID", "uniques dans chaque quête, au-dessus des AliasID existants et de l'ANAM d'origine", quests, AliasIdFailures),
                    Check("ANAM", $"ANAM > max AliasID dans les {quests.Count} quêtes, jamais inférieur à l'original", quests, NextAliasIdFailures),
                    Targets(input.Mapping, quests),
                ],
                [.. quests.Select(q => q.Summary())]);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Any Mutagen failure on the generated plugin is a verification failure, not a crash of the patcher.
            return new MarkerCheckResult([new(ReadBackCheck, "relecture du plugin impossible", [$"{ex.GetType().Name} : {ex.Message}"])], []);
        }
    }

    private static VerificationCheck Check(string name, string detail, IReadOnlyList<QuestUnderTest> quests, Func<QuestUnderTest, IEnumerable<string>> failures) =>
        new(name, detail, [.. quests.SelectMany(failures)]);

    private static VerificationCheck ReadBack(ISkyrimModGetter patch, RawPlugin raw, IReadOnlyList<QuestUnderTest> quests, IReadOnlyList<string> missing)
    {
        var failures = new List<string>(missing);
        var header = patch.ModHeader;
        if ((uint)header.Flags != raw.Flags)
        {
            failures.Add($"flags {header.Flags} via Mutagen, 0x{raw.Flags:X} en brut");
        }

        if (BitConverter.SingleToInt32Bits(header.Stats.Version) != BitConverter.SingleToInt32Bits(raw.Version))
        {
            failures.Add($"HEDR {header.Stats.Version} via Mutagen, {raw.Version} en brut");
        }

        var masters = header.MasterReferences.Select(m => m.Master.ToString()).ToList();
        if (!masters.SequenceEqual(raw.Masters, StringComparer.OrdinalIgnoreCase))
        {
            failures.Add($"masters [{string.Join(", ", masters)}] via Mutagen, [{string.Join(", ", raw.Masters)}] en brut");
        }

        var records = patch.EnumerateMajorRecords().Count();
        if (records != raw.Records.Count)
        {
            failures.Add($"{records} records via Mutagen, {raw.Records.Count} en brut");
        }

        // The raw diff stops at its first violation: only complete diffs are comparable (violations are reported there).
        foreach (var quest in quests.Where(q => q.Raw is { Violations.Count: 0 }))
        {
            var rawAliases = quest.Raw!.AddedAliases.Select(a => a.Id).ToList();
            var aliases = quest.AddedAliases.Select(a => a.ID).ToList();
            if (!rawAliases.SequenceEqual(aliases))
            {
                failures.Add($"{quest.Name} : alias ajoutés [{string.Join(", ", rawAliases)}] en brut, [{string.Join(", ", aliases)}] via Mutagen");
            }

            var rawTargets = quest.Raw.AddedTargets.Select(t => (t.ObjectivePosition, t.AliasId)).ToList();
            var targets = quest.AddedTargets.Select(t => (t.Position, t.Target.AliasID)).ToList();
            if (!rawTargets.SequenceEqual(targets))
            {
                failures.Add($"{quest.Name} : targets ajoutées [{string.Join(", ", rawTargets)}] en brut, [{string.Join(", ", targets)}] via Mutagen");
            }

            if (quest.Raw.OriginalNextAliasId != quest.Original.NextAliasID || quest.Raw.PatchedNextAliasId != quest.Patched.NextAliasID)
            {
                failures.Add($"{quest.Name} : ANAM {quest.Raw.OriginalNextAliasId} -> {quest.Raw.PatchedNextAliasId} en brut, "
                    + $"{quest.Original.NextAliasID} -> {quest.Patched.NextAliasID} via Mutagen");
            }
        }

        return new(
            ReadBackCheck,
            $"flags, version, masters et {records} records identiques à la lecture brute, ainsi que les alias, targets et ANAM ajoutés à chaque quête",
            failures);
    }

    private static IEnumerable<string> UnchangedFailures(QuestUnderTest quest)
    {
        if (!quest.Original.Equals(quest.Patched, UnchangedFields))
        {
            yield return $"{quest.Name} : champs modifiés hors alias, targets et ANAM (voir le diff brut)";
        }

        var originalAliases = quest.Original.Aliases;
        if (quest.Patched.Aliases.Count < originalAliases.Count
            || originalAliases.Where((alias, i) => !QuestAliasMixIn.Equals(alias, quest.Patched.Aliases[i], equalsMask: null)).Any())
        {
            yield return $"{quest.Name} : alias d'origine modifiés, déplacés ou retirés";
        }

        var objectives = Math.Min(quest.Original.Objectives.Count, quest.Patched.Objectives.Count);
        for (var position = 0; position < objectives; position++)
        {
            var before = quest.Original.Objectives[position].Targets;
            var after = quest.Patched.Objectives[position].Targets;
            if (after.Count < before.Count || before.Where((target, i) => !QuestObjectiveTargetMixIn.Equals(target, after[i], equalsMask: null)).Any())
            {
                yield return $"{quest.Name} : targets d'origine de l'objectif en position {position} modifiées ou retirées";
            }
        }
    }

    private static IEnumerable<string> AliasFailures(QuestUnderTest quest)
    {
        if (quest.AddedAliases.Count != quest.Entries.Count)
        {
            yield return $"{quest.Name} : {quest.AddedAliases.Count} alias ajoutés pour {quest.Entries.Count} objectifs mappés";
        }

        foreach (var entry in quest.Entries)
        {
            var expectedName = MarkerAliases.NameFor(entry.RefEditorId, entry.RefFormKey);
            var label = $"{quest.Name} / {expectedName}";
            var aliases = quest.AddedAliases.Where(a => a.ForcedReference.FormKey == entry.RefFormKey).ToList();
            if (aliases.Count != 1)
            {
                yield return $"{label} : {aliases.Count} alias forcés sur la ref au lieu d'un";
                continue;
            }

            var alias = aliases[0];
            if (alias.Type != QuestAlias.TypeEnum.Reference)
            {
                yield return $"{label} : alias de type {alias.Type}";
            }

            if (alias.Flags?.HasFlag(QuestAlias.Flag.Optional) != true)
            {
                yield return $"{label} : flag Optional absent, un alias non rempli bloquerait le démarrage de la quête";
            }

            if (alias.Flags != MarkerAliases.Flags)
            {
                yield return $"{label} : flags {alias.Flags} au lieu de {MarkerAliases.Flags}";
            }

            if (!string.Equals(alias.Name, expectedName, StringComparison.Ordinal))
            {
                yield return $"{label} : alias nommé « {alias.Name} »";
            }

            if (alias.Conditions.Count > 0)
            {
                yield return $"{label} : {alias.Conditions.Count} condition(s) sur l'alias";
            }

            if (!alias.VoiceTypes.IsNull)
            {
                yield return $"{label} : voice type {alias.VoiceTypes.FormKey} renseigné";
            }
        }

        foreach (var block in quest.Raw?.AddedAliases ?? [])
        {
            if (!block.Layout.SequenceEqual(AliasLayout))
            {
                yield return $"{quest.Name} / alias {block.Id} : subrecords {string.Join(' ', block.Layout)} au lieu de {string.Join(' ', AliasLayout)}";
            }
        }
    }

    private static IEnumerable<string> AliasIdFailures(QuestUnderTest quest)
    {
        foreach (var duplicate in quest.Patched.Aliases.GroupBy(a => a.ID).Where(g => g.Count() > 1))
        {
            yield return $"{quest.Name} : AliasID {duplicate.Key} utilisé {duplicate.Count()} fois";
        }

        uint? maxExisting = quest.Original.Aliases.Count == 0 ? null : quest.Original.Aliases.Max(a => a.ID);
        var originalNext = quest.Original.NextAliasID ?? 0;
        foreach (var alias in quest.AddedAliases)
        {
            if (alias.ID <= maxExisting)
            {
                yield return $"{quest.Name} : AliasID ajouté {alias.ID} ≤ AliasID existant {maxExisting}";
            }

            if (alias.ID < originalNext)
            {
                yield return $"{quest.Name} : AliasID ajouté {alias.ID} < ANAM d'origine {originalNext}";
            }
        }
    }

    private static IEnumerable<string> NextAliasIdFailures(QuestUnderTest quest)
    {
        if (quest.Patched.NextAliasID is not { } next)
        {
            yield return $"{quest.Name} : ANAM absent";
            yield break;
        }

        uint? max = quest.Patched.Aliases.Count == 0 ? null : quest.Patched.Aliases.Max(a => a.ID);
        if (next <= max)
        {
            yield return $"{quest.Name} : ANAM {next} ≤ AliasID max {max}";
        }

        if (next < (quest.Original.NextAliasID ?? 0))
        {
            yield return $"{quest.Name} : ANAM {next} < ANAM d'origine {quest.Original.NextAliasID}";
        }
    }

    private static VerificationCheck Targets(IReadOnlyList<MappingEntry> mapping, IReadOnlyList<QuestUnderTest> quests)
    {
        var failures = new List<string>();
        var total = quests.Sum(q => q.AddedTargets.Count);
        if (total != mapping.Count || mapping.Count != Holds.ExpectedTotal)
        {
            failures.Add($"{total} targets ajoutées pour {mapping.Count} objectifs mappés ({Holds.ExpectedTotal} Skyshards attendus)");
        }

        failures.AddRange(quests.SelectMany(TargetFailures));
        return new(
            "Targets",
            $"{total} targets ({string.Join(", ", quests.Select(q => $"{q.Hold.DisplayName} {q.AddedTargets.Count}"))}) : "
                + "une par objectif mappé, vers l'alias forcé sur sa ref, sans flag ni condition ; aucune sur les autres objectifs",
            failures);
    }

    private static IEnumerable<string> TargetFailures(QuestUnderTest quest)
    {
        if (quest.AddedTargets.Count != quest.Hold.ExpectedSkyshards)
        {
            yield return $"{quest.Name} : {quest.AddedTargets.Count} targets ajoutées, {quest.Hold.ExpectedSkyshards} Skyshards attendus dans la hold";
        }

        var mapped = quest.Entries.Select(e => e.ObjectivePosition).ToHashSet();
        foreach (var unmapped in quest.AddedTargets.GroupBy(t => t.Position).Where(g => !mapped.Contains(g.Key)))
        {
            yield return $"{quest.Name} : {unmapped.Count()} target(s) ajoutée(s) sur l'objectif non mappé en position {unmapped.Key}";
        }

        var aliasByRef = quest.AddedAliases.GroupBy(a => a.ForcedReference.FormKey).ToDictionary(g => g.Key, g => g.First().ID);
        foreach (var entry in quest.Entries)
        {
            var label = $"{quest.Name} objectif {entry.ObjectiveIndex} (position {entry.ObjectivePosition})";
            if (entry.ObjectivePosition >= quest.Patched.Objectives.Count || quest.Patched.Objectives[entry.ObjectivePosition].Index != entry.ObjectiveIndex)
            {
                yield return $"{label} : introuvable à cette position";
                continue;
            }

            var targets = quest.AddedTargets.Where(t => t.Position == entry.ObjectivePosition).Select(t => t.Target).ToList();
            if (targets.Count != 1)
            {
                yield return $"{label} : {targets.Count} targets ajoutées au lieu d'une";
                continue;
            }

            var target = targets[0];
            uint? expected = aliasByRef.TryGetValue(entry.RefFormKey, out var aliasId) ? aliasId : null;
            if (target.AliasID != expected)
            {
                yield return $"{label} : target vers l'alias {target.AliasID}, alias forcé sur {entry.RefEditorId} : {(expected is { } id ? $"{id}" : "aucun")}";
            }

            if (target.Flags != 0)
            {
                yield return $"{label} : target avec les flags {target.Flags}";
            }

            if (target.Conditions.Count > 0)
            {
                yield return $"{label} : {target.Conditions.Count} condition(s) sur la target";
            }
        }
    }

    /// <param name="Raw">Byte-level diff of the same record; null when the raw reader could not pair it.</param>
    private sealed record QuestUnderTest(HoldInfo Hold, string Name, IReadOnlyList<MappingEntry> Entries, IQuestGetter Original, IQuestGetter Patched, QuestRecordChanges? Raw)
    {
        /// <summary>Aliases after the original ones; their preservation is checked by <see cref="UnchangedFailures"/>.</summary>
        public IReadOnlyList<IQuestAliasGetter> AddedAliases { get; } = [.. Patched.Aliases.Skip(Original.Aliases.Count)];

        /// <summary>Targets after the original ones of each objective, with the objective position.</summary>
        public IReadOnlyList<(int Position, IQuestObjectiveTargetGetter Target)> AddedTargets { get; } =
        [
            .. Patched.Objectives.SelectMany((objective, position) => objective.Targets
                .Skip(position < Original.Objectives.Count ? Original.Objectives[position].Targets.Count : 0)
                .Select(target => (position, target))),
        ];

        public QuestOverrideSummary Summary() =>
            new(Hold.DisplayName, Patched.EditorID, Patched.FormKey, Entries.Count, [.. AddedAliases.Select(a => a.ID)], Original.NextAliasID, Patched.NextAliasID, AddedTargets.Count);
    }
}
