using System.Text;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;

namespace SkyshardsQuestMarkers.Verification;

/// <summary>
/// Contract between the shipped files and the plugin. The mod folder holds exactly <see cref="ModLayout.Files"/>;
/// each compiled script is normalized and declares the object, parent and auto properties of its source, which is
/// the repository's; every shipped script the patch attaches gets exactly the auto properties it declares, with
/// values of a compatible kind and form type. The game binds nothing else, and an unbound property stays None.
/// </summary>
internal static class ScriptChecks
{
    public const string Name = "Scripts";

    /// <summary>VMAD property kinds of the Papyrus value types: single value, array.</summary>
    private static readonly Dictionary<string, (Type Single, Type Array)> ValueKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Int"] = (typeof(IScriptIntPropertyGetter), typeof(IScriptIntListPropertyGetter)),
        ["Float"] = (typeof(IScriptFloatPropertyGetter), typeof(IScriptFloatListPropertyGetter)),
        ["Bool"] = (typeof(IScriptBoolPropertyGetter), typeof(IScriptBoolListPropertyGetter)),
        ["String"] = (typeof(IScriptStringPropertyGetter), typeof(IScriptStringListPropertyGetter)),
    };

    /// <summary>Records the Papyrus form types the shipped scripts declare can hold. Any other type fails the check until it is mapped here.</summary>
    private static readonly Dictionary<string, Type> FormTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Quest"] = typeof(IQuestGetter),
        ["ObjectReference"] = typeof(IPlacedGetter),
        ["Activator"] = typeof(IActivatorGetter),
        ["GlobalVariable"] = typeof(IGlobalGetter),
    };

    public static VerificationCheck Run(VerificationInput input)
    {
        var failures = new List<string>();
        var declared = CheckFiles(input.ModDirectory, input.Sources, failures);
        if (declared.Count == PatchScripts.All.Count)
        {
            try
            {
                CheckBindings(input, declared, failures);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failures.Add($"relecture du VMAD impossible : {ex.GetType().Name} : {ex.Message}");
            }
        }

        return new(
            Name,
            $"{ModLayout.Files.Count} fichiers exactement ; {PatchScripts.All.Count} PEX normalisés (date, utilisateur, machine), objet et parent "
                + "de leur source ; sources identiques à src/Papyrus (CRLF, ASCII), propriétés Auto identiques à celles des PEX, "
                + $"{PatchScripts.Sync.Name}.{PatchScripts.SyncVersionFunction}() = PatchSettings.Version ; "
                + "VMAD : propriétés = propriétés Auto hors Hidden, valeurs de type compatible ; licence identique à LICENSE",
            failures);
    }

    /// <summary>
    /// File contract of a mod folder, plugin aside. Returns the auto properties of each compiled script that could be
    /// read, for <see cref="CheckBindings"/>.
    /// </summary>
    public static IReadOnlyDictionary<ShippedScript, IReadOnlyList<PapyrusProperty>> CheckFiles(string modDirectory, ScriptSources sources, ICollection<string> failures)
    {
        var present = ModLayout.Enumerate(modDirectory);
        foreach (var missing in ModLayout.Files.Except(present, StringComparer.Ordinal))
        {
            failures.Add($"{missing} absent");
        }

        foreach (var unexpected in present.Except(ModLayout.Files, StringComparer.Ordinal))
        {
            failures.Add($"{unexpected} inattendu");
        }

        var declared = new Dictionary<ShippedScript, IReadOnlyList<PapyrusProperty>>();
        foreach (var script in PatchScripts.All)
        {
            if (ReadCompiled(modDirectory, script, failures) is { } compiled)
            {
                CheckSource(modDirectory, script, compiled, sources, failures);
                declared[script] = compiled.AutoProperties;
            }
        }

        var license = ModLayout.PathIn(modDirectory, ModLayout.License);
        if (File.Exists(license) && !File.ReadAllBytes(license).AsSpan().SequenceEqual(ModLayout.CrlfText(sources.LicensePath)))
        {
            failures.Add($"{ModLayout.License} différent de LICENSE");
        }

        return declared;
    }

    private static PexObject? ReadCompiled(string modDirectory, ShippedScript script, ICollection<string> failures)
    {
        var relativePath = ModLayout.CompiledScript(script);
        var path = ModLayout.PathIn(modDirectory, relativePath);
        if (!File.Exists(path))
        {
            return null;
        }

        PexFile pex;
        try
        {
            pex = PexFile.Read(path);
        }
        catch (InvalidDataException ex)
        {
            failures.Add($"{relativePath} illisible : {ex.Message}");
            return null;
        }

        // The values are not printed: they name the build machine and its user.
        if (!pex.IsNormalizedFor(script))
        {
            failures.Add($"{relativePath} non normalisé : date de compilation, utilisateur, machine, date ou nom de la source renseignés");
        }

        if (!Same(pex.Object.Name, script.Name) || !Same(pex.Object.Parent, script.Parent))
        {
            failures.Add($"{relativePath} : objet {pex.Object.Name} extends {pex.Object.Parent} au lieu de {script.Name} extends {script.Parent}");
        }

        return pex.Object;
    }

    private static void CheckSource(string modDirectory, ShippedScript script, PexObject compiled, ScriptSources sources, ICollection<string> failures)
    {
        var relativePath = ModLayout.ShippedSource(script);
        var path = ModLayout.PathIn(modDirectory, relativePath);
        if (!File.Exists(path))
        {
            return;
        }

        var bytes = File.ReadAllBytes(path);
        if (!bytes.AsSpan().SequenceEqual(ModLayout.CrlfText(sources.PathOf(script))))
        {
            failures.Add($"{relativePath} différent de src/Papyrus/{script.SourceFileName} en CRLF");
        }

        if (bytes.Any(b => b > 0x7F))
        {
            failures.Add($"{relativePath} : caractères non ASCII, que le compilateur lirait dans la page de code locale");
        }

        PscFile source;
        try
        {
            source = PscFile.Parse(Encoding.Latin1.GetString(bytes));
        }
        catch (InvalidDataException ex)
        {
            failures.Add($"{relativePath} illisible : {ex.Message}");
            return;
        }

        if (!Same(source.Name, compiled.Name) || !Same(source.Parent, compiled.Parent))
        {
            failures.Add($"{relativePath} : Scriptname {source.Name} extends {source.Parent}, compilé en {compiled.Name} extends {compiled.Parent}");
        }

        foreach (var property in source.AutoProperties.Where(p => !compiled.AutoProperties.Any(p.Matches)))
        {
            failures.Add($"{relativePath} : {property} absente de {ModLayout.CompiledScript(script)}");
        }

        foreach (var property in compiled.AutoProperties.Where(p => !source.AutoProperties.Any(p.Matches)))
        {
            failures.Add($"{ModLayout.CompiledScript(script)} : {property} absente de {relativePath}");
        }

        if (script == PatchScripts.Sync
            && PscFile.ReturnedLiteral(Encoding.Latin1.GetString(bytes), PatchScripts.SyncVersionFunction) is var version
            && version != PatchSettings.Version)
        {
            failures.Add($"{relativePath} : {PatchScripts.SyncVersionFunction}() renvoie {version ?? "autre chose qu'une chaîne littérale"} au lieu de {PatchSettings.Version} (PatchSettings.Version)");
        }
    }

    /// <summary>VMAD of every quest the patch owns against the auto properties of the shipped scripts it attaches.</summary>
    private static void CheckBindings(VerificationInput input, IReadOnlyDictionary<ShippedScript, IReadOnlyList<PapyrusProperty>> declared, ICollection<string> failures)
    {
        using var original = PluginContext.OpenOverlay(input.Original.ModKey, input.Original.Path);
        using var patch = PluginContext.OpenOverlay(input.Settings.PatchKey, input.PatchPath);
        var records = new Dictionary<FormKey, IMajorRecordGetter>();
        foreach (var record in original.EnumerateMajorRecords().Concat(patch.EnumerateMajorRecords()))
        {
            records[record.FormKey] = record;
        }

        foreach (var quest in patch.Quests.Where(q => q.FormKey.ModKey == input.Settings.PatchKey))
        {
            var adapter = quest.VirtualMachineAdapter;
            var entries = (adapter?.Scripts ?? [])
                .Select(s => (Owner: $"{quest.EditorID}", Entry: s))
                .Concat((adapter?.Aliases ?? []).SelectMany(a => a.Scripts.Select(s => (Owner: $"{quest.EditorID} alias {a.Property.Alias}", Entry: s))));
            foreach (var (owner, entry) in entries)
            {
                // Scripts of other mods (SkyUI's player alias) are not shipped: their contract is theirs.
                if (PatchScripts.All.FirstOrDefault(s => Same(s.Name, entry.Name)) is { } script)
                {
                    Bind($"{owner} / {entry.Name}", entry, declared[script], records, failures);
                }
            }
        }
    }

    private static void Bind(string label, IScriptEntryGetter entry, IReadOnlyList<PapyrusProperty> declared, Dictionary<FormKey, IMajorRecordGetter> records, ICollection<string> failures)
    {
        foreach (var property in declared.Where(d => !d.Hidden && !entry.Properties.Any(p => Same(p.Name, d.Name))))
        {
            failures.Add($"{label} : {property} sans valeur dans le VMAD");
        }

        foreach (var property in entry.Properties)
        {
            if (declared.FirstOrDefault(d => Same(d.Name, property.Name)) is not { } match)
            {
                failures.Add($"{label} : propriété {property.Name} absente du script compilé, ignorée par le jeu");
                continue;
            }

            if (match.Hidden)
            {
                failures.Add($"{label} : propriété d'état {match} renseignée par le VMAD");
                continue;
            }

            foreach (var failure in ValueFailures(property, match, records))
            {
                failures.Add($"{label}.{property.Name} ({match.Type}) : {failure}");
            }
        }
    }

    private static IEnumerable<string> ValueFailures(IScriptPropertyGetter property, PapyrusProperty declared, Dictionary<FormKey, IMajorRecordGetter> records)
    {
        if (ValueKinds.TryGetValue(declared.ElementType, out var kinds))
        {
            if (!(declared.IsArray ? kinds.Array : kinds.Single).IsInstanceOfType(property))
            {
                yield return "valeur d'un autre type";
            }

            yield break;
        }

        IReadOnlyList<IScriptObjectPropertyGetter>? objects = property switch
        {
            IScriptObjectListPropertyGetter list when declared.IsArray => list.Objects,
            IScriptObjectPropertyGetter single when !declared.IsArray => [single],
            _ => null,
        };
        if (objects is null)
        {
            yield return "valeur d'un autre type";
            yield break;
        }

        for (var i = 0; i < objects.Count; i++)
        {
            var element = declared.IsArray ? $"[{i}] " : string.Empty;
            var formKey = objects[i].Object.FormKey;
            if (objects[i].Alias != -1)
            {
                yield return $"{element}alias {objects[i].Alias} au lieu d'une forme";
            }

            if (!records.TryGetValue(formKey, out var record))
            {
                yield return $"{element}{formKey} introuvable dans l'original et le patch";
                continue;
            }

            switch (HoldsFormOf(declared.ElementType, record))
            {
                case null:
                    yield return $"type {declared.ElementType} non pris en charge par la vérification";
                    yield break;
                case false:
                    yield return $"{element}{record.EditorID ?? formKey.ToString()} ({record.GetType().Name}) n'est pas un {declared.ElementType}";
                    break;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="record"/> can fill a property of Papyrus type <paramref name="type"/>; a shipped script
    /// type needs a record of its parent's form type carrying that script. Null for an unmapped type.
    /// </summary>
    private static bool? HoldsFormOf(string type, IMajorRecordGetter record)
    {
        if (FormTypes.TryGetValue(type, out var formType))
        {
            return formType.IsInstanceOfType(record);
        }

        if (PatchScripts.All.FirstOrDefault(s => Same(s.Name, type)) is not { } script || !FormTypes.TryGetValue(script.Parent, out var parentType))
        {
            return null;
        }

        return parentType.IsInstanceOfType(record)
            && record is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: { } adapter }
            && adapter.Scripts.Any(s => Same(s.Name, script.Name));
    }

    private static bool Same(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
