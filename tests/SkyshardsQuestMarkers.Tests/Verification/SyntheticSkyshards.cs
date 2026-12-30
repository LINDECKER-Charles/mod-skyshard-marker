using System.Text;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skse;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Tests.Papyrus;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Verification;

/// <summary>
/// Skyshards look-alike written to a temporary folder: ESL plugin mastered on Skyrim.esm with the nine hold quests
/// in the real objective layout (0, one riddle per Skyshard at 10·n, 500, Whiterun's ANAM at 6), the Skyshard
/// activator, the quest system global and one placed Skyshard per riddle, plus one mapping entry per riddle. The
/// patch is built into a mod folder with the repository's script sources and compiled stand-ins declaring the same
/// auto properties (<see cref="PexBuilder"/>), and a stand-in of the SKSE plugin holding the digest of its sources: no
/// compiler is needed.
/// </summary>
internal sealed class SyntheticSkyshards : IDisposable
{
    private const uint FirstReferenceId = 0xA00;

    public SyntheticSkyshards()
    {
        Root = Path.Combine(Path.GetTempPath(), $"sqm-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Root);
        OriginalPath = Path.Combine(Root, PluginContext.SkyshardsEsp.FileName);
        ModDirectory = Path.Combine(Root, "mod");
        Sources = ScriptSources.Of(Workspace.Locate());
        Compiled = WriteCompiledScripts(Path.Combine(Root, "pex"), Sources);
        SkseSources = SksePluginSources.Of(Workspace.Locate());
        SksePlugin = new SksePlugin(Path.Combine(Root, SksePlugin.FileName), "stand-in");
        File.WriteAllText(SksePlugin.Path, $"MZ sources {SkseSources.Digest()}", Encoding.ASCII);

        var mod = new SkyrimMod(PluginContext.SkyshardsEsp, SkyrimRelease.SkyrimSE, 1.70f);
        mod.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
        mod.ModHeader.MasterReferences.Add(new MasterReference { Master = PluginContext.SkyrimEsm });
        var activator = mod.Activators.AddNew("DMN_Skyshard");
        activator.VirtualMachineAdapter = new VirtualMachineAdapter();
        activator.VirtualMachineAdapter.Scripts.Add(new ScriptEntry { Name = SkyshardsConventions.AbsorbScript });
        var questSystem = new GlobalShort(mod) { EditorID = SkyshardsConventions.QuestSystemGlobal, Data = SkyshardsConventions.FullQuestSystem };
        mod.Globals.Add(questSystem);
        QuestSystem = questSystem;
        var cell = new Cell(mod) { EditorID = "SqmSkyshardsCell", Flags = Cell.Flag.IsInteriorCell };
        mod.Cells.AddInteriorCell(cell);

        var mapping = new List<MappingEntry>();
        var referenceId = FirstReferenceId;
        foreach (var hold in Holds.All)
        {
            var quest = mod.Quests.AddNew(hold.QuestEditorId);
            quest.Name = $"Skyshards of {hold.DisplayName}";
            quest.NextAliasID = hold.Hold == Hold.Whiterun ? 6u : 0u;
            quest.Objectives.Add(Objective(0, "No Skyshard found yet."));
            for (var number = 1; number <= hold.ExpectedSkyshards; number++)
            {
                var text = RiddleText(hold.Hold, number);
                var shard = new PlacedObject(new FormKey(PluginContext.SkyshardsEsp, referenceId++), SkyrimRelease.SkyrimSE) { EditorID = hold.SkyshardEditorId(number) };
                shard.Base.SetTo(activator);
                cell.Temporary.Add(shard);
                quest.Objectives.Add(Objective(checked((ushort)(10 * number)), text));
                mapping.Add(Entry(hold, quest, number, text, shard.FormKey));
            }

            quest.Objectives.Add(Objective(500, "Not tracking."));
        }

        mod.WriteToBinary(OriginalPath, new BinaryWriteParameters
        {
            MastersListContent = MastersListContentOption.NoCheck,
            MastersListOrdering = MastersListOrderingOption.NoCheck,
        });
        Mapping = mapping;
        Settings = new PatchSettings(
            ModKey.FromFileName(Workspace.PatchFileName),
            HeaderVersionOption.Classic,
            [PluginContext.SkyrimEsm, PluginContext.SkyshardsEsp],
            "Synthetic patch",
            SkyshardsVariant.Esl);
    }

    public string Root { get; }

    public string OriginalPath { get; }

    public string ModDirectory { get; }

    public string PatchPath => ModLayout.PathIn(ModDirectory, Workspace.PatchFileName);

    public ScriptSources Sources { get; }

    /// <summary>Compiled stand-ins of the shipped scripts, copied into the mod folder by <see cref="WritePatch"/>.</summary>
    public CompiledScripts Compiled { get; }

    public SksePluginSources SkseSources { get; }

    /// <summary>Stand-in of the shipped DLL, copied into the mod folder by <see cref="WritePatch"/>.</summary>
    public SksePlugin SksePlugin { get; }

    public IGlobalGetter QuestSystem { get; }

    public IReadOnlyList<MappingEntry> Mapping { get; }

    public PatchSettings Settings { get; }

    public static string RiddleText(Hold hold, int number) => $"{Holds.Get(hold).DisplayName} riddle {number:00}";

    public static Quest Quest(ISkyrimMod patch, Hold hold) => patch.Quests.Single(q => q.EditorID == Holds.Get(hold).QuestEditorId);

    public static Quest AddedQuest(ISkyrimMod patch, string editorId) => patch.Quests.Single(q => q.EditorID == editorId);

    /// <summary>The main script of a quest the patch adds.</summary>
    public static ScriptEntry Script(ISkyrimMod patch, string questEditorId) => AddedQuest(patch, questEditorId).VirtualMachineAdapter!.Scripts.Single();

    public static T Property<T>(ScriptEntry script, string name)
        where T : ScriptProperty => script.Properties.OfType<T>().Single(p => p.Name == name);

    public static PscFile Source(ScriptSources sources, ShippedScript script) => PscFile.Parse(File.ReadAllText(sources.PathOf(script)));

    /// <summary>Builds the mod folder as the build verb does — plugin, SKSE plugin, scripts, sources, license — after an optional alteration of the plugin.</summary>
    public void WritePatch(Action<SkyrimMod>? alter = null)
    {
        using var original = PluginContext.OpenOverlay(PluginContext.SkyshardsEsp, OriginalPath);
        var patch = PatchBuilder.Build(original, Mapping, Settings);
        alter?.Invoke(patch);
        Directories.Recreate(ModDirectory);
        PatchWriter.Write(patch, PatchPath);
        ModLayout.AddSksePlugin(ModDirectory, SksePlugin, SkseSources);
        ModLayout.AddScripts(ModDirectory, Compiled, Sources);
    }

    public void AlterPatchBytes(Func<byte[], byte[]> alter) => AlterFile(Workspace.PatchFileName, alter);

    public void AlterFile(string relativePath, Func<byte[], byte[]> alter) => WriteFile(relativePath, alter(File.ReadAllBytes(ModLayout.PathIn(ModDirectory, relativePath))));

    public void WriteFile(string relativePath, byte[] content)
    {
        var path = ModLayout.PathIn(ModDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    public void DeleteFile(string relativePath) => File.Delete(ModLayout.PathIn(ModDirectory, relativePath));

    public VerificationReport Verify() =>
        PatchVerifier.Verify(new VerificationInput(ModDirectory, new ModPath(PluginContext.SkyshardsEsp, OriginalPath), Settings, Mapping, Sources, SkseSources));

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private static CompiledScripts WriteCompiledScripts(string directory, ScriptSources sources)
    {
        Directory.CreateDirectory(directory);
        foreach (var script in PatchScripts.All)
        {
            File.WriteAllBytes(Path.Combine(directory, script.CompiledFileName), PexBuilder.Build(Source(sources, script)));
        }

        return new CompiledScripts(directory, "synthétiques");
    }

    private static QuestObjective Objective(ushort index, string text) => new() { Index = index, DisplayText = text };

    private static MappingEntry Entry(HoldInfo hold, Quest quest, int number, string text, FormKey reference) =>
        new(
            hold,
            quest.FormKey,
            quest.EditorID,
            ObjectivePosition: number,
            ObjectiveIndex: checked((ushort)(10 * number)),
            text,
            hold.HelperQuestEditorId,
            new HelperAlias(checked((uint)(number - 1)), hold.SkyshardEditorId(number), reference),
            reference,
            hold.SkyshardEditorId(number),
            "Tamriel",
            new P3Float(0, 0, 0),
            new MappingChecks(
                CheckStatus.Ok,
                CheckStatus.Ok,
                new GeoLocation(new P2Int(0, 0), null, null, string.Empty, GeoMethod.CellLocation, [hold.Hold]),
                CheckStatus.Ok,
                [],
                [],
                null));
}
