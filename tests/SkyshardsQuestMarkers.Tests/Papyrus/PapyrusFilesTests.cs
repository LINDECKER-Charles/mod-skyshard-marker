using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;

namespace SkyshardsQuestMarkers.Tests.Papyrus;

/// <summary>Readers of the compiled scripts and of their sources, and the normalization of the compiler's output.</summary>
public sealed class PapyrusFilesTests
{
    private static readonly PapyrusProperty[] Properties = [new("Shards", "ObjectReference[]"), new("BuiltFor", "String")];

    public static TheoryData<bool> DebugBlock => [true, false];

    [Theory]
    [MemberData(nameof(DebugBlock))]
    public void ReadsTheHeaderTheObjectAndItsAutoProperties(bool debugBlock)
    {
        var header = Compiled(debugBlock);

        var pex = PexFile.Read(Build(header));

        Assert.Equal((PatchScripts.Sync.Name, PatchScripts.Sync.Parent), (pex.Object.Name, pex.Object.Parent));
        Assert.Equal(Properties, pex.Object.AutoProperties);
        Assert.Equal(
            (header.CompilationTime, header.SourceFileName, header.UserName, header.MachineName, header.DebugModificationTime),
            (pex.CompilationTime, pex.SourceFileName, pex.UserName, pex.MachineName, pex.DebugModificationTime));
        Assert.False(pex.IsNormalizedFor(PatchScripts.Sync));
    }

    [Theory]
    [MemberData(nameof(DebugBlock))]
    public void NormalizeBlanksTheBuildMachineAndNothingElse(bool debugBlock)
    {
        var normalized = PexFile.Normalize(Build(Compiled(debugBlock)), PatchScripts.Sync.SourceFileName);

        Assert.Equal(Build(PexHeader.Normalized with { DebugModificationTime = debugBlock ? 0 : null }), normalized);
        Assert.True(PexFile.Read(normalized).IsNormalizedFor(PatchScripts.Sync));
    }

    [Fact]
    public void RejectsAFileWithoutThePexSignature()
    {
        var bytes = Build(PexHeader.Normalized);
        bytes[0] ^= 0xFF;

        Assert.Throws<InvalidDataException>(() => PexFile.Read(bytes));
    }

    [Fact]
    public void RejectsATruncatedFile()
    {
        var bytes = Build(PexHeader.Normalized);

        Assert.Throws<InvalidDataException>(() => PexFile.Read(bytes[..(bytes.Length / 2)]));
    }

    [Fact]
    public void ReadsTheDeclarationsOfTheShippedSources()
    {
        var sources = ScriptSources.Of(Workspace.Locate());
        PscFile Parse(ShippedScript script) => PscFile.Parse(File.ReadAllText(sources.PathOf(script)));

        var sync = Parse(PatchScripts.Sync);
        var alias = Parse(PatchScripts.PlayerAlias);
        var config = Parse(PatchScripts.Config);

        Assert.Equal((PatchScripts.Sync.Name, PatchScripts.Sync.Parent), (sync.Name, sync.Parent));
        Assert.Equal(
            [
                PatchScripts.SyncProperties.HoldQuests, PatchScripts.SyncProperties.HoldNames, PatchScripts.SyncProperties.Shards,
                PatchScripts.SyncProperties.ShardHolds, PatchScripts.SyncProperties.AliasIds, PatchScripts.SyncProperties.ObjectiveIndexes,
                PatchScripts.SyncProperties.SkyshardBase, PatchScripts.SyncProperties.QuestSystem, PatchScripts.SyncProperties.BuiltFor,
                PatchScripts.SyncProperties.MarkersHidden,
            ],
            sync.AutoProperties.Select(p => p.Name));
        Assert.Equal([PatchScripts.SyncProperties.MarkersHidden], sync.AutoProperties.Where(p => p.Hidden).Select(p => p.Name));
        Assert.Equal((PatchScripts.PlayerAlias.Name, PatchScripts.PlayerAlias.Parent), (alias.Name, alias.Parent));
        Assert.Empty(alias.AutoProperties);
        Assert.Equal((PatchScripts.Config.Name, PatchScripts.Config.Parent), (config.Name, config.Parent));
        Assert.Equal([new PapyrusProperty(PatchScripts.ConfigSyncProperty, PatchScripts.Sync.Name)], config.AutoProperties);
    }

    [Fact]
    public void SkipsCommentsButNotStringLiterals()
    {
        const string Text = """
            Scriptname Sample extends Quest ; line comment
            {Doc comment: Int Property InDocComment Auto}
            ;/ Block comment
            Int Property InBlockComment Auto
            /;
            ; Int Property InLineComment Auto
            String Function Brace()
                Return "{"
            EndFunction
            Int Property Kept Auto
            {Doc comment of Kept}
            Float[] Property Values Auto
            """;

        var source = PscFile.Parse(Text);

        Assert.Equal(("Sample", "Quest"), (source.Name, source.Parent));
        Assert.Equal([new PapyrusProperty("Kept", "Int"), new PapyrusProperty("Values", "Float[]")], source.AutoProperties);
    }

    [Fact]
    public void ReadsHiddenAutoProperties()
    {
        var source = PscFile.Parse("Scriptname Sample extends Quest\nBool Property State Auto Hidden\nInt Property Bound Auto\n");

        Assert.Equal([new PapyrusProperty("State", "Bool", Hidden: true), new PapyrusProperty("Bound", "Int")], source.AutoProperties);
    }

    [Fact]
    public void HiddenFlagRoundTripsThroughTheCompiledFile()
    {
        PapyrusProperty[] properties = [new("State", "Bool", Hidden: true), new("Bound", "Int")];

        var compiled = PexFile.Read(PexBuilder.Build("Sample", "Quest", properties));

        Assert.Equal(properties, compiled.Object.AutoProperties);
        Assert.False(properties[0].Matches(properties[0] with { Hidden = false }));
    }

    [Fact]
    public void ReadsTheLiteralReturnedByAStringFunction()
    {
        const string Text = """
            Scriptname Sample extends Quest
            ; String Function Commented()
            String Function Version()
            	Return "2.3.4" ; trailing comment
            EndFunction
            String Function Computed()
            	Return "a" + "b"
            EndFunction
            """;

        Assert.Equal("2.3.4", PscFile.ReturnedLiteral(Text, "Version"));
        Assert.Null(PscFile.ReturnedLiteral(Text, "Computed"));
        Assert.Null(PscFile.ReturnedLiteral(Text, "Commented"));
    }

    [Fact]
    public void ShippedSyncScriptReturnsThePatchVersion()
    {
        var sources = ScriptSources.Of(Workspace.Locate());

        Assert.Equal(PatchSettings.Version, PscFile.ReturnedLiteral(File.ReadAllText(sources.PathOf(PatchScripts.Sync)), PatchScripts.SyncVersionFunction));
    }

    [Fact]
    public void RejectsASourceWithoutScriptname()
    {
        Assert.Throws<InvalidDataException>(() => PscFile.Parse("; Scriptname Commented extends Quest\nInt Property Value Auto\n"));
    }

    private static PexHeader Compiled(bool debugBlock) =>
        PexHeader.Compiled with { DebugModificationTime = debugBlock ? PexHeader.Compiled.DebugModificationTime : null };

    private static byte[] Build(PexHeader header) => PexBuilder.Build(PatchScripts.Sync.Name, PatchScripts.Sync.Parent, Properties, header);
}
