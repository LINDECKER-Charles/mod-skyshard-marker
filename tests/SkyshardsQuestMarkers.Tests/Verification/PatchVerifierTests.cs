using System.Buffers.Binary;
using System.Text;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Tests.Papyrus;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Verification;

/// <summary>
/// The verifier accepts the builder's output and pins each defect on the right check: every mutation below must
/// fail exactly the expected checks, which proves none of them is vacuous.
/// </summary>
public sealed class PatchVerifierTests : IDisposable
{
    private const string Format = "Format TES4";
    private const string Header = "Header";
    private const string LightFlag = "Flag ESL";
    private const string Content = "Contenu";
    private const string RawDiff = "Diff vs original (brut)";
    private const string ReadBack = "Relecture Mutagen";
    private const string MutagenDiff = "Diff vs original (Mutagen)";
    private const string Aliases = "Alias";
    private const string AliasIds = "AliasID";
    private const string NextAliasId = "ANAM";
    private const string Targets = "Targets";
    private const string AddedQuests = "Quêtes ajoutées";
    private const string Scripts = "Scripts";

    private readonly SyntheticSkyshards _skyshards = new();

    public void Dispose() => _skyshards.Dispose();

    [Fact]
    public void GeneratedPatchPassesEveryCheck()
    {
        _skyshards.WritePatch();

        var report = _skyshards.Verify();

        Assert.Empty(report.Failures);
        Assert.Equal(15, report.Checks.Count);
        Assert.Equal(Holds.ExpectedTotal, report.Quests.Sum(q => q.AddedTargets));
        Assert.All(report.Quests, q => Assert.Equal(q.MappedObjectives, q.AddedAliasIds.Count));
    }

    [Fact]
    public void ReportHashesEveryFileOfTheModFolder()
    {
        _skyshards.WritePatch();

        var report = _skyshards.Verify();

        Assert.Equal(ModLayout.Files, report.Files.Select(f => f.RelativePath));
        Assert.All(report.Files, f => Assert.Equal(FileHash.Sha256(ModLayout.PathIn(_skyshards.ModDirectory, f.RelativePath)), f.Sha256));
        Assert.Equal(new FileInfo(_skyshards.PatchPath).Length, report.Plugin?.Size);
    }

    [Fact]
    public void AliasIdsStartAboveTheOriginalNextAliasId()
    {
        _skyshards.WritePatch();

        var quests = _skyshards.Verify().Quests.ToDictionary(q => q.Hold);

        Assert.Equal(Enumerable.Range(6, 18).Select(i => (uint)i), quests["Whiterun"].AddedAliasIds);
        Assert.Equal(24u, quests["Whiterun"].NextAliasIdAfter);
        Assert.Equal(0u, quests["Eastmarch"].AddedAliasIds[0]);
        Assert.Equal(12u, quests["Eastmarch"].NextAliasIdAfter);
    }

    [Fact]
    public void ReportListsEveryCheckQuestAndFile()
    {
        _skyshards.WritePatch();
        var path = Path.Combine(_skyshards.Root, "verification.md");
        var verification = _skyshards.Verify();

        VerificationReportWriter.Write(path, verification, new ReportContext("dist/esl", "ABC", IsReleaseBase: false, "--header 1.70", _skyshards.Settings));

        var report = File.ReadAllText(path);
        var plugin = verification.Plugin!;
        Assert.StartsWith("# Vérification de SkyshardsQuestMarkers.esp, variante esl\n", report, StringComparison.Ordinal);
        Assert.Contains($"| Dossier | `dist/esl`, {ModLayout.Files.Count} fichiers (liste en fin de rapport) |", report, StringComparison.Ordinal);
        Assert.Contains($"| Plugin | `SkyshardsQuestMarkers.esp`, {plugin.Size} octets, SHA-256 `{plugin.Sha256}` |", report, StringComparison.Ordinal);
        Assert.Contains("| Header | 1.70 (`--header 1.70`) |", report, StringComparison.Ordinal);
        Assert.Contains("SHA-256 `ABC`, **différent de la release**", report, StringComparison.Ordinal);
        Assert.Contains("**Résultat : 15/15 contrôles OK.**", report, StringComparison.Ordinal);
        Assert.Contains("| Whiterun | DMN_SkyshardsSkyrimWhiterun |", report, StringComparison.Ordinal);
        Assert.Contains("| 6–23 | 6 → 24 | 18 |", report, StringComparison.Ordinal);
        Assert.Contains("| **Total** | | | **108** | **108** | | | **108** |", report, StringComparison.Ordinal);
        Assert.All(verification.Files, f => Assert.Contains($"| `{f.RelativePath}` | {f.Size} | `{f.Sha256}` |", report, StringComparison.Ordinal));
        Assert.DoesNotContain("\r", report, StringComparison.Ordinal);
    }

    [Fact]
    public void AliasWithoutOptionalFlagFailsAliasCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Quest(patch, Hold.Eastmarch).Aliases[0].Flags = QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved);

        AssertFailing(_skyshards.Verify(), Aliases);
    }

    [Fact]
    public void AliasForcedOnAnotherReferenceFailsAliasTargetAndAddedQuestChecks()
    {
        _skyshards.WritePatch(patch =>
        {
            var aliases = SyntheticSkyshards.Quest(patch, Hold.TheRift).Aliases;
            aliases[0].ForcedReference.SetTo(aliases[1].ForcedReference.FormKey);
        });

        AssertFailing(_skyshards.Verify(), Aliases, Targets, AddedQuests);
    }

    [Fact]
    public void SwappedTargetsFailTargetCheck()
    {
        _skyshards.WritePatch(patch =>
        {
            var objectives = SyntheticSkyshards.Quest(patch, Hold.Eastmarch).Objectives;
            var (first, second) = (objectives[1].Targets[0], objectives[2].Targets[0]);
            (first.AliasID, second.AliasID) = (second.AliasID, first.AliasID);
        });

        AssertFailing(_skyshards.Verify(), Targets);
    }

    [Fact]
    public void TargetOnUnmappedObjectiveFailsTargetCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Quest(patch, Hold.Falkreath).Objectives[0].Targets.Add(new QuestObjectiveTarget { AliasID = 0 }));

        AssertFailing(_skyshards.Verify(), Targets);
    }

    [Fact]
    public void DuplicateAliasIdFailsAliasIdTargetAndAddedQuestChecks()
    {
        _skyshards.WritePatch(patch =>
        {
            var aliases = SyntheticSkyshards.Quest(patch, Hold.Eastmarch).Aliases;
            aliases[1].ID = aliases[0].ID;
        });

        AssertFailing(_skyshards.Verify(), AliasIds, Targets, AddedQuests);
    }

    [Fact]
    public void NextAliasIdNotIncrementedFailsAnamCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Quest(patch, Hold.Eastmarch).NextAliasID = 0);

        AssertFailing(_skyshards.Verify(), NextAliasId);
    }

    [Fact]
    public void AliasIdBelowOriginalNextAliasIdFailsAliasIdAndAddedQuestChecks()
    {
        _skyshards.WritePatch(patch =>
        {
            var quest = SyntheticSkyshards.Quest(patch, Hold.Whiterun);
            quest.Aliases[0].ID = 2;
            quest.Objectives[1].Targets[0].AliasID = 2;
        });

        AssertFailing(_skyshards.Verify(), AliasIds, AddedQuests);
    }

    [Fact]
    public void ObjectiveTextChangedThroughMutagenFailsBothDiffs()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Quest(patch, Hold.Haafingar).Objectives[3].DisplayText = "Altered riddle");

        AssertFailing(_skyshards.Verify(), RawDiff, MutagenDiff);
    }

    [Fact]
    public void ObjectiveTextChangedInTheFileFailsBothDiffs()
    {
        _skyshards.WritePatch();
        var riddle = Encoding.ASCII.GetBytes(SyntheticSkyshards.RiddleText(Hold.TheReach, 7));

        _skyshards.AlterPatchBytes(bytes =>
        {
            var offset = bytes.AsSpan().IndexOf(riddle);
            Assert.True(offset > 0);
            bytes[offset + riddle.Length - 1] = (byte)'X';
            return bytes;
        });

        AssertFailing(_skyshards.Verify(), RawDiff, MutagenDiff);
    }

    [Fact]
    public void QuestFieldChangedFailsBothDiffs()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Quest(patch, Hold.Winterhold).Priority = 70);

        AssertFailing(_skyshards.Verify(), RawDiff, MutagenDiff);
    }

    [Fact]
    public void NewRecordFailsLightFlagAndContentChecks()
    {
        _skyshards.WritePatch(patch => patch.Keywords.AddNew("SqmUnexpectedKeyword"));

        AssertFailing(_skyshards.Verify(), LightFlag, Content);
    }

    [Fact]
    public void MissingQuestOverrideIsReported()
    {
        _skyshards.WritePatch(patch => patch.Quests.Remove(SyntheticSkyshards.Quest(patch, Hold.Winterhold).FormKey));

        AssertFailing(_skyshards.Verify(), Content, RawDiff, ReadBack, Targets, AddedQuests);
    }

    [Fact]
    public void ClearedLightFlagFailsLightFlagCheck()
    {
        _skyshards.WritePatch();

        _skyshards.AlterPatchBytes(bytes =>
        {
            var flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), flags & ~RawPlugin.LightFlag);
            return bytes;
        });

        AssertFailing(_skyshards.Verify(), LightFlag);
    }

    [Fact]
    public void WrongHeaderVersionFailsHeaderCheck()
    {
        _skyshards.WritePatch();

        _skyshards.AlterPatchBytes(bytes =>
        {
            var hedr = bytes.AsSpan(0, 64).IndexOf("HEDR"u8);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(hedr + 6), HeaderVersionOption.Extended);
            return bytes;
        });

        AssertFailing(_skyshards.Verify(), Header);
    }

    [Fact]
    public void TruncatedPluginFailsFormatCheckOnly()
    {
        _skyshards.WritePatch();

        _skyshards.AlterPatchBytes(bytes => bytes[..^10]);

        AssertOnlyFormatFails(_skyshards.Verify());
    }

    [Fact]
    public void MissingPluginFailsFormatCheckOnly()
    {
        _skyshards.WritePatch();

        _skyshards.DeleteFile(Workspace.PatchFileName);

        var report = _skyshards.Verify();
        AssertOnlyFormatFails(report);
        Assert.Null(report.Plugin);
        Assert.Equal(ModLayout.Files.Skip(1), report.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void SyncQuestRunOnceFailsAddedQuestCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.AddedQuest(patch, PatchQuests.SyncQuestEditorId).Flags |= Quest.Flag.RunOnce);

        AssertFailing(_skyshards.Verify(), AddedQuests);
    }

    [Fact]
    public void SyncAliasIdOffByOneSkyshardFailsAddedQuestCheck()
    {
        _skyshards.WritePatch(patch => SyncProperty<ScriptIntListProperty>(patch, PatchScripts.SyncProperties.AliasIds).Data[0] = 99);

        AssertFailing(_skyshards.Verify(), AddedQuests);
    }

    [Fact]
    public void RenamedSyncPropertyFailsAddedQuestAndScriptChecks()
    {
        _skyshards.WritePatch(patch => SyncProperty<ScriptObjectListProperty>(patch, PatchScripts.SyncProperties.Shards).Name = "Shardz");

        AssertFailing(_skyshards.Verify(), AddedQuests, Scripts);
    }

    [Fact]
    public void PropertyUnknownToTheScriptFailsScriptCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Script(patch, PatchQuests.SyncQuestEditorId).Properties.Add(
            new ScriptIntProperty { Name = "Unbound", Data = 1, Flags = PatchQuests.PropertyFlags }));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void FormOfTheWrongTypeFailsAddedQuestAndScriptChecks()
    {
        _skyshards.WritePatch(patch => SyncProperty<ScriptObjectProperty>(patch, PatchScripts.SyncProperties.SkyshardBase).Object.SetTo(_skyshards.QuestSystem.FormKey));

        AssertFailing(_skyshards.Verify(), AddedQuests, Scripts);
    }

    [Fact]
    public void ConfigBoundToAQuestWithoutTheSyncScriptFailsAddedQuestAndScriptChecks()
    {
        _skyshards.WritePatch(patch =>
        {
            var config = SyntheticSkyshards.Script(patch, PatchQuests.ConfigQuestEditorId);
            SyntheticSkyshards.Property<ScriptObjectProperty>(config, PatchScripts.ConfigSyncProperty).Object.SetTo(SyntheticSkyshards.Quest(patch, Hold.Eastmarch).FormKey);
        });

        AssertFailing(_skyshards.Verify(), AddedQuests, Scripts);
    }

    [Fact]
    public void CompiledScriptNotNormalizedFailsScriptCheck()
    {
        _skyshards.WritePatch();

        _skyshards.WriteFile(ModLayout.CompiledScript(PatchScripts.Sync), PexBuilder.Build(SyntheticSkyshards.Source(_skyshards.Sources, PatchScripts.Sync), PexHeader.Compiled));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void HiddenPropertySetByTheVmadFailsScriptCheck()
    {
        _skyshards.WritePatch(patch => SyntheticSkyshards.Script(patch, PatchQuests.SyncQuestEditorId).Properties.Add(
            new ScriptBoolProperty { Name = PatchScripts.SyncProperties.MarkersHidden, Data = true, Flags = PatchQuests.PropertyFlags }));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void CompiledScriptWithoutTheHiddenFlagFailsScriptCheck()
    {
        _skyshards.WritePatch();
        var source = SyntheticSkyshards.Source(_skyshards.Sources, PatchScripts.Sync);

        _skyshards.WriteFile(
            ModLayout.CompiledScript(PatchScripts.Sync),
            PexBuilder.Build(source.Name, PatchScripts.Sync.Parent, [.. source.AutoProperties.Select(p => p with { Hidden = false })]));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void CompiledScriptMissingAPropertyFailsScriptCheck()
    {
        _skyshards.WritePatch();
        var source = SyntheticSkyshards.Source(_skyshards.Sources, PatchScripts.Sync);

        _skyshards.WriteFile(
            ModLayout.CompiledScript(PatchScripts.Sync),
            PexBuilder.Build(source.Name, PatchScripts.Sync.Parent, [.. source.AutoProperties.Where(p => p.Name != PatchScripts.SyncProperties.BuiltFor)]));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void ShippedSourceWithLfLineEndingsFailsScriptCheck()
    {
        _skyshards.WritePatch();

        _skyshards.AlterFile(ModLayout.ShippedSource(PatchScripts.Sync), bytes => Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(bytes).ReplaceLineEndings("\n")));

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void MissingLicenseFailsScriptCheck()
    {
        _skyshards.WritePatch();

        _skyshards.DeleteFile(ModLayout.License);

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void UnexpectedFileFailsScriptCheck()
    {
        _skyshards.WritePatch();

        _skyshards.WriteFile($"{ModLayout.ScriptsDirectory}/SqmUnexpected.pex", [0x01]);

        AssertFailing(_skyshards.Verify(), Scripts);
    }

    [Fact]
    public void SksePluginOfOtherSourcesFailsItsCheck()
    {
        _skyshards.WritePatch();

        _skyshards.WriteFile(ModLayout.SksePluginPath, Encoding.ASCII.GetBytes($"MZ sources {new string('0', 64)}"));

        AssertFailing(_skyshards.Verify(), SksePluginCheck.Name);
    }

    [Fact]
    public void OutdatedNoticesFailTheSksePluginCheck()
    {
        _skyshards.WritePatch();

        _skyshards.AlterFile(ModLayout.SkseNotices, bytes => bytes[..^1]);

        AssertFailing(_skyshards.Verify(), SksePluginCheck.Name);
    }

    [Fact]
    public void MarkerFlagsMatchTheAuthorsHelperAliases()
    {
        Assert.Equal((QuestAlias.Flag)0x282, MarkerAliases.Flags);
    }

    private static T SyncProperty<T>(ISkyrimMod patch, string name)
        where T : ScriptProperty =>
        SyntheticSkyshards.Property<T>(SyntheticSkyshards.Script(patch, PatchQuests.SyncQuestEditorId), name);

    private static void AssertOnlyFormatFails(VerificationReport report)
    {
        var check = Assert.Single(report.Checks);
        Assert.Equal(Format, check.Name);
        Assert.False(check.Passed);
    }

    private static void AssertFailing(VerificationReport report, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), report.Checks.Where(c => !c.Passed).Select(c => c.Name).Order(StringComparer.Ordinal));
}
