using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using SkyshardsQuestMarkers.Mapping;

namespace SkyshardsQuestMarkers.Patching;

/// <summary>
/// Step 4: overrides every hold quest with one forced reference alias per Skyshard and one objective target
/// pointing at it; stages, objective texts and existing aliases stay as in the original. Then adds the sync and
/// MCM quests (<see cref="PatchQuests"/>), which fill those aliases in hold quests started before the install.
/// </summary>
internal static class PatchBuilder
{
    public static SkyrimMod Build(ISkyrimModGetter skyshards, IReadOnlyList<MappingEntry> entries, PatchSettings settings)
    {
        var patch = new SkyrimMod(settings.PatchKey, SkyrimRelease.SkyrimSE, settings.HeaderVersion);
        patch.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
        patch.ModHeader.Description = settings.Description;
        patch.ModHeader.MasterReferences.SetTo(settings.Masters.Select(m => new MasterReference { Master = m }));

        var quests = skyshards.Quests.ToDictionary(q => q.FormKey);
        var markers = new List<PlacedMarker>();
        foreach (var questEntries in entries.GroupBy(e => e.QuestFormKey))
        {
            var original = quests.GetValueOrDefault(questEntries.Key)
                ?? throw new PatcherException($"Quête {questEntries.Key} absente de {skyshards.ModKey}.");
            markers.AddRange(AddMarkers(patch.Quests.GetOrAddAsOverride(original), questEntries.OrderBy(e => e.ObjectivePosition)));
        }

        PatchQuests.Add(patch, skyshards, markers, settings);
        return patch;
    }

    private static List<PlacedMarker> AddMarkers(Quest quest, IEnumerable<MappingEntry> entries)
    {
        var markers = new List<PlacedMarker>();
        var aliasId = MarkerAliases.FirstFreeId(quest.Aliases.Select(a => a.ID), quest.NextAliasID);
        foreach (var entry in entries)
        {
            if (entry.ObjectivePosition >= quest.Objectives.Count
                || quest.Objectives[entry.ObjectivePosition] is not { } objective
                || objective.Index != entry.ObjectiveIndex)
            {
                throw new PatcherException($"{quest.EditorID} : objectif d'index {entry.ObjectiveIndex} attendu en position {entry.ObjectivePosition}.");
            }

            quest.Aliases.Add(MarkerAliases.Create(aliasId, MarkerAliases.NameFor(entry.RefEditorId, entry.RefFormKey), entry.RefFormKey));
            objective.Targets.Add(new QuestObjectiveTarget { AliasID = checked((int)aliasId) });
            markers.Add(new PlacedMarker(entry, aliasId));
            aliasId++;
        }

        quest.NextAliasID = aliasId;
        return markers;
    }
}
