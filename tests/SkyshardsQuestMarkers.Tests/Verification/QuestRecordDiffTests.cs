using System.Buffers.Binary;
using System.Text;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Verification;

public sealed class QuestRecordDiffTests
{
    private static readonly RawSubrecord[] Objectives =
    [
        U16("QOBJ", 10), U32("FNAM", 0), Text("NNAM", "First riddle"),
        U16("QOBJ", 20), U32("FNAM", 0), Text("NNAM", "Second riddle"),
    ];

    private static readonly RawRecord Original = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), .. Objectives, U32("ANAM", 0)]);

    [Fact]
    public void IdenticalRecordsHaveNoChange()
    {
        var changes = QuestRecordDiff.Compare(Original, Original);

        Assert.Empty(changes.Violations);
        Assert.Empty(changes.AddedTargets);
        Assert.Empty(changes.AddedAliases);
        Assert.Equal(changes.OriginalNextAliasId, changes.PatchedNextAliasId);
    }

    [Fact]
    public void AppendedTargetsAndAliasesAreReported()
    {
        var patched = Quest(
        [
            Text("EDID", "DMN_Quest"), Text("FULL", "Quest"),
            U16("QOBJ", 10), U32("FNAM", 0), Text("NNAM", "First riddle"), Target(0),
            U16("QOBJ", 20), U32("FNAM", 0), Text("NNAM", "Second riddle"), Target(1),
            U32("ANAM", 2),
            .. Alias(0), .. Alias(1),
        ]);

        var changes = QuestRecordDiff.Compare(Original, patched);

        Assert.Empty(changes.Violations);
        Assert.Equal([new AddedTarget(0, 10, 0), new AddedTarget(1, 20, 1)], changes.AddedTargets);
        Assert.Equal([0u, 1u], changes.AddedAliases.Select(a => a.Id));
        Assert.Equal(["ALST", "ALID", "FNAM", "ALFR", "VTCK", "ALED"], changes.AddedAliases[0].Layout);
        Assert.Equal(0u, changes.OriginalNextAliasId);
        Assert.Equal(2u, changes.PatchedNextAliasId);
    }

    [Fact]
    public void AliasesAppendedAfterExistingOnesAreAllowed()
    {
        var original = Quest([.. Objectives, U32("ANAM", 1), .. Alias(0)]);
        var patched = Quest([.. Objectives, U32("ANAM", 2), .. Alias(0), .. Alias(1)]);

        var changes = QuestRecordDiff.Compare(original, patched);

        Assert.Empty(changes.Violations);
        Assert.Equal([1u], changes.AddedAliases.Select(a => a.Id));
    }

    [Fact]
    public void AliasInsertedBeforeExistingOneIsAViolation()
    {
        var original = Quest([.. Objectives, U32("ANAM", 1), .. Alias(0)]);
        var patched = Quest([.. Objectives, U32("ANAM", 2), .. Alias(1), .. Alias(0)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(original, patched).Violations);
    }

    [Fact]
    public void ModifiedObjectiveTextIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), U16("QOBJ", 10), U32("FNAM", 0), Text("NNAM", "Altered"), .. Objectives[3..], U32("ANAM", 0)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void TargetBeforeTheFirstObjectiveIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), Target(0), .. Objectives, U32("ANAM", 1)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void TargetInsideAnObjectiveIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), U16("QOBJ", 10), Target(0), .. Objectives[1..], U32("ANAM", 1)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void AliasBeforeTheNextAliasIdIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), .. Objectives, .. Alias(0), U32("ANAM", 1)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void AliasWithoutEndMarkerIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), .. Objectives, U32("ANAM", 1), U32("ALST", 0), Text("ALID", "Unterminated")]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void RemovedSubrecordIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), .. Objectives, U32("ANAM", 0)]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void TruncatedRecordIsAViolation()
    {
        var patched = Quest([Text("EDID", "DMN_Quest"), Text("FULL", "Quest"), .. Objectives[..3]]);

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    [Fact]
    public void ChangedRecordHeaderIsAViolation()
    {
        var patched = new RawRecord("QUST", 0x20, Original.FormId, new byte[8], Original.Subrecords, "QUST");

        Assert.NotEmpty(QuestRecordDiff.Compare(Original, patched).Violations);
    }

    private static RawRecord Quest(RawSubrecord[] subrecords) => new("QUST", 0, 0x0100_0800, new byte[8], subrecords, "QUST");

    private static RawSubrecord[] Alias(uint id) =>
        [U32("ALST", id), Text("ALID", $"DMN_Skyshard{id:00}"), U32("FNAM", 0x282), U32("ALFR", 0x0100_0A00 + id), U32("VTCK", 0), new("ALED", [])];

    private static RawSubrecord Target(int aliasId)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(data, aliasId);
        return new RawSubrecord("QSTA", data);
    }

    private static RawSubrecord U16(string type, ushort value)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(data, value);
        return new RawSubrecord(type, data);
    }

    private static RawSubrecord U32(string type, uint value)
    {
        var data = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(data, value);
        return new RawSubrecord(type, data);
    }

    private static RawSubrecord Text(string type, string value) => new(type, [.. Encoding.ASCII.GetBytes(value), 0]);
}
