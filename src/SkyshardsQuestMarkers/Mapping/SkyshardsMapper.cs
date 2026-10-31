using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Mapping;

/// <summary>
/// Step 3: maps every hold quest riddle objective to the Skyshard reference that completes it.
/// <para>
/// Primary source — game logic: <c>DMN_SkyshardsQuestData</c> VMAD pairs hold quest and helper quest, and the
/// Papyrus rule completes objective <c>10 * (1 + id)</c> when the Skyshard of helper alias <c>id</c> is absorbed.
/// Controls — naming (alias / ref EditorID), geography (ref in the quest's hold), riddle vs surroundings.
/// </para>
/// Structural violations (bijection, counts, duplicate objective indexes) are errors; control failures only
/// lower the confidence of the row.
/// </summary>
internal static class SkyshardsMapper
{
    public const int NearestPlacesCount = 5;

    public static MappingResult Build(PluginContext context, GeographyIndex geography, IReadOnlyDictionary<string, RiddleReview> reviews, PapyrusContractReport papyrus)
    {
        var skyshardBases = context.Skyshards.Activators.Where(SkyshardsConventions.IsSkyshardActivator).Select(a => a.FormKey).ToHashSet();
        var skyshardRefs = PlacedObjectWalker.Enumerate(context.Skyshards)
            .Where(p => skyshardBases.Contains(p.Placed.Base.FormKey))
            .ToDictionary(p => p.Placed.FormKey);

        var errors = new List<string>();
        var entries = new List<MappingEntry>();
        foreach (var set in QuestSystemReader.Read(context.Skyshards))
        {
            if (set.HelperAliases.Count != set.Hold.ExpectedSkyshards)
            {
                errors.Add($"{set.Hold.DisplayName} : {set.HelperAliases.Count} Skyshards dans {set.Helper.EditorID}, {set.Hold.ExpectedSkyshards} attendus.");
            }

            var mapped = set.HelperAliases
                .Select(alias => MapAlias(set, alias, skyshardRefs, geography, reviews, context, errors))
                .OfType<MappingEntry>()
                .ToList();
            entries.AddRange(mapped);

            var unmappedRiddles = set.Quest.Objectives
                .Where(o => !SkyshardsConventions.NonRiddleObjectiveIndexes.Contains(o.Index) && mapped.All(e => e.ObjectiveIndex != o.Index))
                .Select(o => o.Index)
                .ToList();
            if (unmappedRiddles.Count > 0)
            {
                errors.Add($"{set.Quest.EditorID} : objectifs sans Skyshard {string.Join(", ", unmappedRiddles)}.");
            }
        }

        foreach (var shared in entries.GroupBy(e => e.RefFormKey).Where(g => g.Count() > 1))
        {
            errors.Add($"Ref {shared.Key} ciblée par plusieurs objectifs : {string.Join(", ", shared.Select(e => $"{e.QuestEditorId}[{e.ObjectiveIndex}]"))}.");
        }

        var orphans = skyshardRefs.Keys.Except(entries.Select(e => e.RefFormKey)).ToList();
        if (orphans.Count > 0)
        {
            errors.Add($"{orphans.Count} refs Skyshard sans objectif : {string.Join(", ", orphans.Select(k => $"{context.EditorIdOf(k)} [{k}]"))}.");
        }

        if (entries.Count != Holds.ExpectedTotal || skyshardRefs.Count != Holds.ExpectedTotal)
        {
            errors.Add($"{entries.Count} objectifs mappés et {skyshardRefs.Count} refs Skyshard dans le plugin, {Holds.ExpectedTotal} attendus.");
        }

        var ordered = entries.OrderBy(e => e.Hold.Index).ThenBy(e => e.ObjectiveIndex).ToList();
        return new MappingResult(ordered, errors, papyrus);
    }

    private static MappingEntry? MapAlias(
        HoldQuestSet set,
        HelperAlias alias,
        Dictionary<FormKey, PlacedObjectInCell> skyshardRefs,
        GeographyIndex geography,
        IReadOnlyDictionary<string, RiddleReview> reviews,
        PluginContext context,
        List<string> errors)
    {
        var objectiveIndex = SkyshardsConventions.ObjectiveIndexForHelperAlias(alias.Id);
        var objectives = set.Quest.Objectives
            .Select((objective, position) => (Objective: objective, Position: position))
            .Where(o => o.Objective.Index == objectiveIndex)
            .ToList();
        if (objectives.Count != 1)
        {
            errors.Add($"{set.Quest.EditorID} : {objectives.Count} objectif(s) d'index {objectiveIndex} pour l'alias {alias.Id} de {set.Helper.EditorID}, 1 attendu.");
            return null;
        }

        if (!skyshardRefs.TryGetValue(alias.ForcedReference, out var shard))
        {
            errors.Add($"{set.Helper.EditorID} alias {alias.Id} : {alias.ForcedReference} n'est pas une ref de Skyshard de Skyshards.esp.");
            return null;
        }

        if (shard.Placed.Placement is not { } placement)
        {
            errors.Add($"{alias.ForcedReference} : ref sans position.");
            return null;
        }

        var (objective, position) = objectives[0];
        var text = objective.DisplayText?.String ?? string.Empty;
        var checks = Check(set.Hold, alias, shard.Placed, placement.Position, text, geography, reviews);
        var worldspace = shard.Worldspace?.EditorID ?? (shard.IsInterior ? $"intérieur {shard.Cell.EditorID}" : "?");

        return new MappingEntry(
            set.Hold,
            set.Quest.FormKey,
            set.Quest.EditorID,
            position,
            objectiveIndex,
            text,
            set.Helper.EditorID,
            alias,
            shard.Placed.FormKey,
            shard.Placed.EditorID ?? context.EditorIdOf(shard.Placed.FormKey),
            worldspace,
            placement.Position,
            checks);
    }

    private static MappingChecks Check(
        HoldInfo hold,
        HelperAlias alias,
        IPlacedObjectGetter shard,
        Noggog.P3Float position,
        string riddle,
        GeographyIndex geography,
        IReadOnlyDictionary<string, RiddleReview> reviews)
    {
        var expectedEditorId = hold.SkyshardEditorId(checked((int)alias.Id + 1));
        var naming = string.Equals(alias.Name, shard.EditorID, StringComparison.Ordinal) && string.Equals(shard.EditorID, expectedEditorId, StringComparison.Ordinal)
            ? CheckStatus.Ok
            : CheckStatus.Echec;

        var geo = geography.Locate(position);
        var geographyStatus = geo.Votes.Count == 0 ? CheckStatus.NonVerifie
            : geo.Votes.All(v => v == hold.Hold) ? CheckStatus.Ok
            : geo.Votes.Any(v => v == hold.Hold) ? CheckStatus.Partiel
            : CheckStatus.Echec;

        var nearest = geography.NearestPlaces(position, NearestPlacesCount);
        var words = RiddleMatcher.MatchedTokens(riddle, nearest.Select(p => p.Place.Name).Append(geo.Location?.Label).OfType<string>());
        var review = shard.EditorID is { } editorId ? reviews.GetValueOrDefault(editorId) : null;
        var riddleStatus = review?.Verdict switch
        {
            RiddleVerdict.Coherente or RiddleVerdict.Plausible => CheckStatus.Ok,
            RiddleVerdict.Incoherente => CheckStatus.Echec,
            _ => words.Count > 0 ? CheckStatus.Ok : CheckStatus.NonVerifie,
        };

        return new MappingChecks(naming, geographyStatus, geo, riddleStatus, nearest, words, review);
    }
}
