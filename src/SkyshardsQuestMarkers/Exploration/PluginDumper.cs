using System.Globalization;
using System.Text;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Exploration;

/// <summary>
/// Step 2: read-only dump of the Skyshards working copy — every QUST (objectives, aliases, ANAM, VMAD)
/// and every placed Skyshard activator (base, cell/worldspace, position, location, persistence).
/// </summary>
internal static class PluginDumper
{
    public static void Dump(PluginContext context, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var questsPath = Path.Combine(outputDirectory, "quests.txt");
        File.WriteAllText(questsPath, DumpQuests(context));
        Log.Info($"QUST : {context.Skyshards.Quests.Count} -> {questsPath}");

        var activatorsPath = Path.Combine(outputDirectory, "activators.txt");
        File.WriteAllText(activatorsPath, DumpScriptedActivators(context));
        Log.Info($"ACTI scriptés -> {activatorsPath}");

        var refsPath = Path.Combine(outputDirectory, "skyshard-refs.csv");
        var refCount = DumpSkyshardRefs(context, refsPath);
        Log.Info($"Refs Skyshard : {refCount} -> {refsPath}");

        var basesPath = Path.Combine(outputDirectory, "placed-objects-by-base.txt");
        File.WriteAllText(basesPath, DumpPlacedObjectsByBase(context));
        Log.Info($"Refs par objet de base -> {basesPath}");
    }

    private static string DumpQuests(PluginContext context)
    {
        var sb = new StringBuilder();
        foreach (var quest in context.Skyshards.Quests.OrderBy(q => q.EditorID, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"=== QUST {quest.EditorID} [{quest.FormKey}]");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Name: \"{quest.Name?.String}\" | Flags: {quest.Flags} | Priority: {quest.Priority} | Type: {quest.Type} | FormVersion: {quest.QuestFormVersion}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"NextAliasID (ANAM): {Format(quest.NextAliasID)}");

            sb.AppendLine(CultureInfo.InvariantCulture, $"Aliases ({quest.Aliases.Count}):");
            foreach (var alias in quest.Aliases)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  [ID {alias.ID}] \"{alias.Name}\" type={alias.Type} flags={alias.Flags?.ToString() ?? "-"} fill={DescribeFill(alias, context)} conditions={alias.Conditions.Count}");
            }

            sb.AppendLine(CultureInfo.InvariantCulture, $"Objectives ({quest.Objectives.Count}):");
            foreach (var objective in quest.Objectives)
            {
                var targets = objective.Targets.Count == 0
                    ? "none"
                    : string.Join("; ", objective.Targets.Select(t => $"alias {t.AliasID} flags={t.Flags} conditions={t.Conditions.Count}"));
                sb.AppendLine(CultureInfo.InvariantCulture, $"  [{objective.Index}] flags={objective.Flags?.ToString() ?? "-"} targets={targets}");
                sb.AppendLine(CultureInfo.InvariantCulture, $"      \"{objective.DisplayText?.String}\"");
            }

            sb.AppendLine(CultureInfo.InvariantCulture, $"Stages ({quest.Stages.Count}): {string.Join(", ", quest.Stages.Select(s => $"{s.Index}{(s.Flags == 0 ? string.Empty : $"({s.Flags})")}"))}");
            AppendVmad(sb, quest, context);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendVmad(StringBuilder sb, IQuestGetter quest, PluginContext context)
    {
        if (quest.VirtualMachineAdapter is not { } vmad)
        {
            sb.AppendLine("VMAD: none");
            return;
        }

        sb.AppendLine(CultureInfo.InvariantCulture, $"VMAD v{vmad.Version} objFormat={vmad.ObjectFormat} fragmentsFile=\"{vmad.FileName}\":");
        foreach (var script in vmad.Scripts)
        {
            AppendScript(sb, "  ", script, context);
        }

        foreach (var fragment in vmad.Fragments)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"  fragment stage={fragment.Stage} log={fragment.StageIndex} -> {fragment.ScriptName}.{fragment.FragmentName}");
        }

        foreach (var aliasScripts in vmad.Aliases)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"  alias scripts for alias#{aliasScripts.Property.Alias}:");
            foreach (var script in aliasScripts.Scripts)
            {
                AppendScript(sb, "    ", script, context);
            }
        }
    }

    private static void AppendScript(StringBuilder sb, string indent, IScriptEntryGetter script, PluginContext context)
    {
        sb.AppendLine(CultureInfo.InvariantCulture, $"{indent}script {script.Name} ({script.Flags})");
        foreach (var property in script.Properties)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"{indent}  {property.Name} = {ScriptFormatting.FormatValue(property, context)}");
        }
    }

    private static string DescribeFill(IQuestAliasGetter alias, PluginContext context)
    {
        var parts = new List<string>();
        if (!alias.ForcedReference.IsNull)
        {
            parts.Add($"ForcedRef {DescribeRef(alias.ForcedReference.FormKey, context)}");
        }

        if (!alias.UniqueActor.IsNull)
        {
            parts.Add($"UniqueActor {alias.UniqueActor.FormKey}");
        }

        if (!alias.SpecificLocation.IsNull)
        {
            parts.Add($"SpecificLocation {alias.SpecificLocation.FormKey}");
        }

        if (alias.Location is not null)
        {
            parts.Add("LocationAliasRef");
        }

        if (alias.External is not null)
        {
            parts.Add($"External {alias.External.Quest.FormKey} alias#{alias.External.AliasID}");
        }

        if (alias.CreateReferenceToObject is not null)
        {
            parts.Add($"CreateRef {alias.CreateReferenceToObject.Object.FormKey}");
        }

        if (alias.FindMatchingRefNearAlias is not null)
        {
            parts.Add($"NearAlias #{alias.FindMatchingRefNearAlias.AliasID}");
        }

        if (alias.FindMatchingRefFromEvent is not null)
        {
            parts.Add("FromEvent");
        }

        return parts.Count == 0 ? "none/FindMatching" : string.Join(" + ", parts);
    }

    private static string DescribeRef(FormKey formKey, PluginContext context)
    {
        if (formKey == PluginContext.PlayerRef)
        {
            return $"PlayerRef {formKey} (forme moteur)";
        }

        if (!context.LinkCache.TryResolve<IPlacedGetter>(formKey, out var placed))
        {
            return $"{formKey} (non résolue)";
        }

        FormKey? baseForm = placed switch
        {
            IPlacedObjectGetter placedObject => placedObject.Base.FormKey,
            IPlacedNpcGetter placedNpc => placedNpc.Base.FormKey,
            _ => null,
        };
        var name = placed.EditorID is { } editorId ? $"{editorId} " : string.Empty;
        return baseForm is { } key
            ? $"{name}{formKey} (base {context.EditorIdOf(key) ?? key.ToString()})"
            : $"{name}{formKey}";
    }

    private static string DumpScriptedActivators(PluginContext context)
    {
        var sb = new StringBuilder();
        foreach (var activator in context.Skyshards.Activators.Where(a => a.VirtualMachineAdapter is not null))
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"=== ACTI {activator.EditorID} [{activator.FormKey}] skyshard={SkyshardsConventions.IsSkyshardActivator(activator)}");
            foreach (var script in activator.VirtualMachineAdapter!.Scripts)
            {
                AppendScript(sb, "  ", script, context);
            }
        }

        return sb.ToString();
    }

    private static int DumpSkyshardRefs(PluginContext context, string path)
    {
        var skyshardBases = context.Skyshards.Activators.Where(SkyshardsConventions.IsSkyshardActivator).Select(a => a.FormKey).ToHashSet();
        var lines = new List<string>
        {
            Csv.Line(["ref_formkey", "ref_editorid", "base_editorid", "base_formkey", "worldspace", "cell_editorid", "cell_formkey", "grid", "in_world_persistent_cell",
                "x", "y", "z", "persistent", "initially_disabled", "enable_parent", "persistent_location", "cell_location", "linked_refs", "ref_scripts"]),
        };

        var count = 0;
        foreach (var item in PlacedObjectWalker.Enumerate(context.Skyshards).Where(p => skyshardBases.Contains(p.Placed.Base.FormKey)))
        {
            var placed = item.Placed;
            var position = placed.Placement?.Position;
            var flags = (PlacedObject.DefaultMajorFlag)placed.MajorRecordFlagsRaw;
            lines.Add(Csv.Line([
                placed.FormKey.ToString(),
                placed.EditorID,
                context.EditorIdOf(placed.Base.FormKey),
                placed.Base.FormKey.ToString(),
                item.Worldspace?.EditorID,
                item.Cell.EditorID,
                item.Cell.FormKey.ToString(),
                item.Cell.Grid is { } grid ? $"{grid.Point.X},{grid.Point.Y}" : null,
                item.InWorldPersistentCell ? "1" : "0",
                Format(position?.X),
                Format(position?.Y),
                Format(position?.Z),
                flags.HasFlag(PlacedObject.DefaultMajorFlag.Persistent) ? "1" : "0",
                flags.HasFlag(PlacedObject.DefaultMajorFlag.InitiallyDisabled) ? "1" : "0",
                placed.EnableParent is { } parent ? $"{parent.Reference.FormKey} ({parent.Flags})" : null,
                placed.PersistentLocation.IsNull ? null : $"{context.EditorIdOf(placed.PersistentLocation.FormKey)} [{placed.PersistentLocation.FormKey}]",
                item.Cell.Location.IsNull ? null : $"{context.EditorIdOf(item.Cell.Location.FormKey)} [{item.Cell.Location.FormKey}]",
                string.Join(" ", placed.LinkedReferences.Select(l => $"{context.EditorIdOf(l.KeywordOrReference.FormKey) ?? "-"}:{l.Reference.FormKey}")),
                placed.VirtualMachineAdapter is null ? null : string.Join(" ", placed.VirtualMachineAdapter.Scripts.Select(s => s.Name)),
            ]));
            count++;
        }

        File.WriteAllLines(path, lines);
        return count;
    }

    private static string DumpPlacedObjectsByBase(PluginContext context)
    {
        var groups = PlacedObjectWalker.Enumerate(context.Skyshards)
            .GroupBy(p => p.Placed.Base.FormKey)
            .Select(g => (Base: g.Key, Count: g.Count(), EditorId: context.EditorIdOf(g.Key)))
            .OrderByDescending(g => g.Count);
        var sb = new StringBuilder();
        foreach (var (baseKey, count, editorId) in groups)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"{count,5}  {editorId ?? "?"} [{baseKey}]");
        }

        return sb.ToString();
    }

    private static string Format(float? value) => value?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Format(uint? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "-";
}
