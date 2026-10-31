using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Skyshards;

/// <param name="Id">AliasID, i.e. the argument of the Papyrus <c>GetAlias(id)</c> calls.</param>
internal sealed record HelperAlias(uint Id, string? Name, FormKey ForcedReference);

/// <param name="HelperAliases">Aliases visited by the Papyrus <c>While GetAlias(i)</c> loops, in visit order.</param>
internal sealed record HoldQuestSet(HoldInfo Hold, IQuestGetter Quest, IQuestGetter Helper, IReadOnlyList<HelperAlias> HelperAliases);

/// <summary>
/// Reads the full-mode quest system from the plugin data: <c>DMN_SkyshardsQuestData</c> pairs each hold quest
/// with its helper quest (same array slot, slot = hold index hard-coded by the helper script), and the helper's
/// forced-reference aliases hold the Skyshards.
/// </summary>
internal static class QuestSystemReader
{
    public static IReadOnlyList<HoldQuestSet> Read(ISkyrimModGetter skyshards)
    {
        var quests = skyshards.Quests.ToDictionary(q => q.FormKey);
        var dataScripts = quests.Values
            .SelectMany(q => q.VirtualMachineAdapter?.Scripts ?? [])
            .Where(s => s.Name.Equals(SkyshardsConventions.QuestDataScript, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (dataScripts.Count != 1)
        {
            throw new PatcherException($"Script {SkyshardsConventions.QuestDataScript} attendu sur exactement une quête, trouvé {dataScripts.Count} fois.");
        }

        var data = dataScripts[0];
        var holdQuests = ObjectList(data, SkyshardsConventions.HoldQuestProperty);
        var helpers = ObjectList(data, SkyshardsConventions.HoldQuestHelperProperty);
        var names = data.Properties.OfType<IScriptStringListPropertyGetter>()
            .SingleOrDefault(p => p.Name.Equals(SkyshardsConventions.HoldNameProperty, StringComparison.OrdinalIgnoreCase))?.Data
            ?? throw MissingProperty(SkyshardsConventions.HoldNameProperty);

        if (holdQuests.Count != Holds.All.Count || helpers.Count != Holds.All.Count || names.Count != Holds.All.Count)
        {
            throw new PatcherException(
                $"{SkyshardsConventions.QuestDataScript} : {Holds.All.Count} holds attendues, trouvé holdQuest={holdQuests.Count}, holdQuestHelper={helpers.Count}, holdName={names.Count}.");
        }

        return Holds.All.Select(hold =>
        {
            var slot = hold.Index;
            if (!string.Equals(names[slot], hold.DisplayName, StringComparison.Ordinal))
            {
                throw new PatcherException($"holdName[{slot}] = « {names[slot]} », attendu « {hold.DisplayName} » (index codé en dur par {hold.HelperScriptName}).");
            }

            var quest = Resolve(quests, holdQuests[slot], $"{SkyshardsConventions.HoldQuestProperty}[{slot}]");
            var helper = Resolve(quests, helpers[slot], $"{SkyshardsConventions.HoldQuestHelperProperty}[{slot}]");
            if (helper.VirtualMachineAdapter?.Scripts.Any(s => s.Name.Equals(hold.HelperScriptName, StringComparison.OrdinalIgnoreCase)) != true)
            {
                throw new PatcherException($"{helper.EditorID} [{helper.FormKey}] ne porte pas le script {hold.HelperScriptName} (holdIndex {slot}).");
            }

            WarnOnUnexpectedEditorId(quest, hold.QuestEditorId);
            WarnOnUnexpectedEditorId(helper, hold.HelperQuestEditorId);
            return new HoldQuestSet(hold, quest, helper, ReadHelperAliases(helper));
        }).ToList();
    }

    private static List<HelperAlias> ReadHelperAliases(IQuestGetter helper)
    {
        var byId = new Dictionary<uint, IQuestAliasGetter>();
        foreach (var alias in helper.Aliases)
        {
            if (!byId.TryAdd(alias.ID, alias))
            {
                throw new PatcherException($"AliasID {alias.ID} dupliqué dans {helper.EditorID} [{helper.FormKey}].");
            }
        }

        var visited = new List<HelperAlias>();
        for (uint id = 0; byId.TryGetValue(id, out var alias); id++)
        {
            if (alias.Type != QuestAlias.TypeEnum.Reference || alias.ForcedReference.IsNull)
            {
                throw new PatcherException($"{helper.EditorID} alias {id} : alias de référence forcée attendu.");
            }

            visited.Add(new HelperAlias(id, alias.Name, alias.ForcedReference.FormKey));
        }

        var skipped = byId.Keys.Where(id => id >= visited.Count).Order().ToList();
        if (skipped.Count > 0)
        {
            Log.Warn($"{helper.EditorID} : alias {string.Join(", ", skipped)} jamais visités par Papyrus (IDs non contigus), ignorés.");
        }

        return visited;
    }

    private static List<FormKey> ObjectList(IScriptEntryGetter script, string name) =>
        script.Properties.OfType<IScriptObjectListPropertyGetter>()
            .SingleOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Objects
            .Select(o => o.Object.FormKey)
            .ToList()
        ?? throw MissingProperty(name);

    private static IQuestGetter Resolve(Dictionary<FormKey, IQuestGetter> quests, FormKey formKey, string source) =>
        quests.GetValueOrDefault(formKey)
        ?? throw new PatcherException($"{source} = {formKey} : quête absente de Skyshards.esp.");

    private static void WarnOnUnexpectedEditorId(IQuestGetter quest, string expected)
    {
        if (!string.Equals(quest.EditorID, expected, StringComparison.Ordinal))
        {
            Log.Warn($"{quest.FormKey} : EditorID « {quest.EditorID} », attendu « {expected} ».");
        }
    }

    private static PatcherException MissingProperty(string name) =>
        new($"Propriété {SkyshardsConventions.QuestDataScript}.{name} absente ou de type inattendu.");
}
