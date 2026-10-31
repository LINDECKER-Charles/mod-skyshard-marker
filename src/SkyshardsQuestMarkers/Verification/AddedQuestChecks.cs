using System.Globalization;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Verification;

/// <summary>
/// Mutagen read-back of the quests the patch adds (<see cref="PatchQuests"/>): record fields and script attachments,
/// and the sync script's arrays recomputed from the mapping and from the marker aliases read back in the hold quests,
/// so that each element still designates the alias forced on its Skyshard.
/// </summary>
internal static class AddedQuestChecks
{
    public const string Name = "Quêtes ajoutées";

    public static VerificationCheck Run(VerificationInput input)
    {
        try
        {
            using var original = PluginContext.OpenOverlay(input.Original.ModKey, input.Original.Path);
            using var patch = PluginContext.OpenOverlay(input.Settings.PatchKey, input.PatchPath);
            var failures = new List<string>();
            if (Find(patch, input.Settings.PatchKey, PatchQuests.SyncQuestId, PatchQuests.SyncQuestEditorId, failures) is { } sync)
            {
                failures.AddRange(QuestFailures(sync, PatchScripts.Sync.Name, PatchScripts.PlayerAlias.Name));
                failures.AddRange(SyncFailures(sync, original, patch, input));
            }

            if (Find(patch, input.Settings.PatchKey, PatchQuests.ConfigQuestId, PatchQuests.ConfigQuestEditorId, failures) is { } config)
            {
                failures.AddRange(QuestFailures(config, PatchScripts.Config.Name, PatchScripts.SkyUiPlayerLoadGameAlias));
                failures.AddRange(ConfigFailures(config, new FormKey(input.Settings.PatchKey, PatchQuests.SyncQuestId)));
            }

            return new(
                Name,
                $"{PatchQuests.SyncQuestEditorId} et {PatchQuests.ConfigQuestEditorId} : Start Game Enabled sans Run Once, ni nom, ni objectif, "
                    + $"ni stage, alias {PatchQuests.PlayerAliasName} forcé sur le joueur, scripts {PatchScripts.Sync}/{PatchScripts.PlayerAlias} et "
                    + $"{PatchScripts.Config}/{PatchScripts.SkyUiPlayerLoadGameAlias} ; tableaux du script de synchro conformes au mapping "
                    + $"({input.Mapping.Count} Skyshards), AliasIds = alias forcés relus dans les quêtes de hold",
                failures);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new(Name, "relecture des quêtes ajoutées impossible", [$"{ex.GetType().Name} : {ex.Message}"]);
        }
    }

    private static IQuestGetter? Find(ISkyrimModGetter patch, ModKey self, uint id, string editorId, List<string> failures)
    {
        var formKey = new FormKey(self, id);
        if (patch.Quests.FirstOrDefault(q => q.FormKey == formKey) is not { } quest)
        {
            failures.Add($"{editorId} absente (FormID {id:X3})");
            return null;
        }

        if (quest.EditorID != editorId)
        {
            failures.Add($"FormID {id:X3} : EditorID « {quest.EditorID} » au lieu de {editorId}");
        }

        return quest;
    }

    private static IEnumerable<string> QuestFailures(IQuestGetter quest, string script, string aliasScript)
    {
        var name = quest.EditorID;
        if (quest.FormVersion != PatchQuests.FormVersion)
        {
            yield return $"{name} : form version {quest.FormVersion} au lieu de {PatchQuests.FormVersion}";
        }

        if (quest.Flags != PatchQuests.Flags)
        {
            yield return $"{name} : flags {quest.Flags} au lieu de {PatchQuests.Flags} (Start Game Enabled, sans Run Once)";
        }

        if (quest.Priority != 0 || quest.Type != Quest.TypeEnum.None || quest.QuestFormVersion != PatchQuests.QuestFormVersion)
        {
            yield return $"{name} : priorité {quest.Priority}, type {quest.Type}, version DNAM {quest.QuestFormVersion} au lieu de 0, None, {PatchQuests.QuestFormVersion}";
        }

        if (quest.Name is not null || quest.Objectives.Count > 0 || quest.Stages.Count > 0)
        {
            yield return $"{name} : nom, {quest.Objectives.Count} objectif(s), {quest.Stages.Count} stage(s) ; une quête technique ne doit pas apparaître dans le journal";
        }

        if (quest.DialogConditions.Count > 0 || quest.EventConditions.Count > 0)
        {
            yield return $"{name} : conditions de quête présentes";
        }

        if (quest.Aliases is not [var alias]
            || alias.ID != PatchQuests.PlayerAliasId
            || alias.Name != PatchQuests.PlayerAliasName
            || alias.Type != QuestAlias.TypeEnum.Reference
            || alias.Flags != 0
            || alias.ForcedReference.FormKey != PluginContext.PlayerRef
            || alias.Conditions.Count > 0)
        {
            yield return $"{name} : {quest.Aliases.Count} alias ; attendu : le seul alias {PatchQuests.PlayerAliasId} « {PatchQuests.PlayerAliasName} », "
                + "forcé sur le joueur, sans flag ni condition";
        }

        if (quest.NextAliasID != PatchQuests.PlayerAliasId + 1)
        {
            yield return $"{name} : ANAM {quest.NextAliasID} au lieu de {PatchQuests.PlayerAliasId + 1}";
        }

        foreach (var failure in AdapterFailures(quest, script, aliasScript))
        {
            yield return $"{name} : {failure}";
        }
    }

    private static IEnumerable<string> AdapterFailures(IQuestGetter quest, string script, string aliasScript)
    {
        if (quest.VirtualMachineAdapter is not { } adapter)
        {
            yield return "VMAD absent";
            yield break;
        }

        if (adapter.Version != PatchQuests.VmadVersion || adapter.ObjectFormat != PatchQuests.VmadObjectFormat || adapter.ExtraBindDataVersion != PatchQuests.VmadExtraBindDataVersion)
        {
            yield return $"VMAD v{adapter.Version}, format d'objet {adapter.ObjectFormat}, extra bind data v{adapter.ExtraBindDataVersion} "
                + $"au lieu de v{PatchQuests.VmadVersion}, {PatchQuests.VmadObjectFormat}, v{PatchQuests.VmadExtraBindDataVersion}";
        }

        if (adapter.Scripts is not [var entry] || !IsLocal(entry, script))
        {
            yield return $"scripts [{string.Join(", ", adapter.Scripts.Select(s => s.Name))}] au lieu du seul script local {script}";
        }

        if (adapter.Fragments.Count > 0 || !string.IsNullOrEmpty(adapter.FileName))
        {
            yield return $"{adapter.Fragments.Count} fragment(s) de stage, fichier de fragments « {adapter.FileName} »";
        }

        if (adapter.Aliases is not [var alias]
            || alias.Property.Object.FormKey != quest.FormKey
            || alias.Property.Alias != PatchQuests.PlayerAliasId
            || alias.Scripts is not [var aliasEntry]
            || !IsLocal(aliasEntry, aliasScript)
            || aliasEntry.Properties.Count > 0)
        {
            yield return $"scripts d'alias : attendu le seul script local {aliasScript}, sans propriété, sur l'alias {PatchQuests.PlayerAliasId}";
        }
    }

    private static List<string> SyncFailures(IQuestGetter sync, ISkyrimModGetter original, ISkyrimModGetter patch, VerificationInput input)
    {
        if (ScriptOf(sync, PatchScripts.Sync.Name) is not { } script)
        {
            return [];
        }

        var failures = new List<string>();
        var properties = new PropertyReader(script, failures);
        var ordered = PatchQuests.InSyncOrder(input.Mapping, e => e).ToList();
        var markerAliases = MarkerAliasIds(original, patch);

        properties.CompareList<IScriptObjectListPropertyGetter>(
            PatchScripts.SyncProperties.HoldQuests,
            p => [.. p.Objects.Select(o => Format(o.Object.FormKey))],
            [.. Holds.All.Select(h => input.Mapping.FirstOrDefault(e => e.Hold == h)?.QuestFormKey is { } quest ? Format(quest) : "aucune quête mappée")],
            i => Holds.All[i].DisplayName);
        properties.CompareList<IScriptStringListPropertyGetter>(
            PatchScripts.SyncProperties.HoldNames,
            p => [.. p.Data],
            [.. Holds.All.Select(h => h.DisplayName)],
            i => Holds.All[i].DisplayName);
        properties.CompareList<IScriptObjectListPropertyGetter>(
            PatchScripts.SyncProperties.Shards,
            p => [.. p.Objects.Select(o => Format(o.Object.FormKey))],
            [.. ordered.Select(e => Format(e.RefFormKey))],
            i => Label(ordered[i]));
        properties.CompareList<IScriptIntListPropertyGetter>(
            PatchScripts.SyncProperties.ShardHolds,
            p => [.. p.Data.Select(Format)],
            [.. ordered.Select(e => Format(e.Hold.Index))],
            i => Label(ordered[i]));
        properties.CompareList<IScriptIntListPropertyGetter>(
            PatchScripts.SyncProperties.AliasIds,
            p => [.. p.Data.Select(Format)],
            [.. ordered.Select(e => markerAliases.TryGetValue((e.QuestFormKey, e.RefFormKey), out var id) ? Format(checked((int)id)) : "aucun alias forcé unique")],
            i => Label(ordered[i]));
        properties.CompareList<IScriptIntListPropertyGetter>(
            PatchScripts.SyncProperties.ObjectiveIndexes,
            p => [.. p.Data.Select(Format)],
            [.. ordered.Select(e => Format(e.ObjectiveIndex))],
            i => Label(ordered[i]));
        properties.Compare<IScriptObjectPropertyGetter>(
            PatchScripts.SyncProperties.SkyshardBase, p => Format(p.Object.FormKey), Format(SkyshardsConventions.SkyshardActivator(original).FormKey));
        properties.Compare<IScriptObjectPropertyGetter>(
            PatchScripts.SyncProperties.QuestSystem, p => Format(p.Object.FormKey), Format(SkyshardsConventions.QuestSystem(original).FormKey));
        properties.Compare<IScriptStringPropertyGetter>(PatchScripts.SyncProperties.BuiltFor, p => p.Data, input.Settings.Variant.BaseModName);
        properties.Compare<IScriptStringPropertyGetter>(PatchScripts.SyncProperties.ModVersion, p => p.Data, PatchSettings.Version);
        return failures;
    }

    private static List<string> ConfigFailures(IQuestGetter config, FormKey sync)
    {
        if (ScriptOf(config, PatchScripts.Config.Name) is not { } script)
        {
            return [];
        }

        var failures = new List<string>();
        new PropertyReader(script, failures).Compare<IScriptObjectPropertyGetter>(PatchScripts.ConfigSyncProperty, p => Format(p.Object.FormKey), Format(sync));
        return failures;
    }

    /// <summary>
    /// ID of the marker alias of each (hold quest, Skyshard ref): the only alias the patch adds to the quest that is
    /// forced on the ref. Pairs without exactly one such alias are absent.
    /// </summary>
    private static Dictionary<(FormKey Quest, FormKey Reference), uint> MarkerAliasIds(ISkyrimModGetter original, ISkyrimModGetter patch)
    {
        var originals = original.Quests.ToDictionary(q => q.FormKey);
        return patch.Quests
            .Where(q => originals.ContainsKey(q.FormKey))
            .SelectMany(q => q.Aliases.Skip(originals[q.FormKey].Aliases.Count).Select(a => (Key: (q.FormKey, a.ForcedReference.FormKey), a.ID)))
            .GroupBy(a => a.Key)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single().ID);
    }

    private static IScriptEntryGetter? ScriptOf(IQuestGetter quest, string script) =>
        quest.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name.Equals(script, StringComparison.OrdinalIgnoreCase));

    private static bool IsLocal(IScriptEntryGetter entry, string script) =>
        entry.Name.Equals(script, StringComparison.OrdinalIgnoreCase) && entry.Flags == ScriptEntry.Flag.Local;

    private static string Label(MappingEntry entry) => entry.RefEditorId ?? Format(entry.RefFormKey);

    private static string Format(FormKey formKey) => formKey.ToString();

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Reads the properties of one script entry, reporting missing ones, unexpected kinds and flags.</summary>
    private sealed class PropertyReader(IScriptEntryGetter script, List<string> failures)
    {
        public void Compare<T>(string name, Func<T, string> value, string expected)
            where T : class, IScriptPropertyGetter
        {
            if (Get<T>(name) is { } property && value(property) != expected)
            {
                failures.Add($"{script.Name}.{name} : {value(property)} au lieu de {expected}");
            }
        }

        public void CompareList<T>(string name, Func<T, IReadOnlyList<string>> values, IReadOnlyList<string> expected, Func<int, string> label)
            where T : class, IScriptPropertyGetter
        {
            if (Get<T>(name) is not { } property)
            {
                return;
            }

            var actual = values(property);
            if (actual.Count != expected.Count)
            {
                failures.Add($"{script.Name}.{name} : {actual.Count} éléments au lieu de {expected.Count}");
                return;
            }

            for (var i = 0; i < expected.Count; i++)
            {
                if (actual[i] != expected[i])
                {
                    failures.Add($"{script.Name}.{name}[{i}] ({label(i)}) : {actual[i]} au lieu de {expected[i]}");
                }
            }
        }

        private T? Get<T>(string name)
            where T : class, IScriptPropertyGetter
        {
            var matches = script.Properties.Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches is not [var property])
            {
                failures.Add($"{script.Name}.{name} : {matches.Count} propriété(s) de ce nom au lieu d'une");
                return null;
            }

            if (property.Flags != PatchQuests.PropertyFlags)
            {
                failures.Add($"{script.Name}.{name} : flags {property.Flags} au lieu de {PatchQuests.PropertyFlags}");
            }

            if (property is not T typed)
            {
                failures.Add($"{script.Name}.{name} : valeur d'un autre type que {typeof(T).Name}");
                return null;
            }

            return typed;
        }
    }
}
