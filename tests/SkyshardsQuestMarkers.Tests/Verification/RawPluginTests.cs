using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Tests.Verification;

/// <summary>The raw reader agrees with what Mutagen writes, compressed records included.</summary>
public sealed class RawPluginTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-raw-{Guid.NewGuid():N}");

    public RawPluginTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ReadsHeaderGroupsAndRecords()
    {
        var path = Write(compressQuests: false);

        var plugin = RawPlugin.Read(path);

        Assert.Equal(1.71f, plugin.Version);
        Assert.Equal(RawPlugin.LightFlag, plugin.Flags & RawPlugin.LightFlag);
        Assert.Equal(["Skyrim.esm"], plugin.Masters);
        Assert.Equal(["KYWD", "QUST"], plugin.Groups);
        Assert.Equal(2, plugin.GroupCount);
        Assert.Equal(3, plugin.Records.Count);
        Assert.Equal((uint)(plugin.Records.Count + plugin.GroupCount), plugin.RecordCount);
        Assert.Equal(["SqmKeyword", "SqmQuestA", "SqmQuestB"], plugin.Records.Select(r => r.EditorId));
        Assert.All(plugin.Records, r => Assert.Equal(1, r.MasterIndex));
    }

    [Fact]
    public void DecodesCompressedRecords()
    {
        var plain = RawPlugin.Read(Write(compressQuests: false)).Records.Where(r => r.Type == "QUST").ToList();
        var compressed = RawPlugin.Read(Write(compressQuests: true)).Records.Where(r => r.Type == "QUST").ToList();

        Assert.All(compressed, r => Assert.NotEqual(0u, r.Flags & RawRecord.CompressedFlag));
        Assert.Equal(plain.Count, compressed.Count);
        for (var i = 0; i < plain.Count; i++)
        {
            Assert.Equal(plain[i].Subrecords.Count, compressed[i].Subrecords.Count);
            Assert.All(plain[i].Subrecords.Zip(compressed[i].Subrecords), pair => Assert.True(pair.First.SameAs(pair.Second)));
        }
    }

    [Fact]
    public void RejectsTruncatedPlugin()
    {
        var bytes = File.ReadAllBytes(Write(compressQuests: true));

        Assert.Throws<InvalidDataException>(() => RawPlugin.Parse(bytes[..^5]));
    }

    [Fact]
    public void RejectsNonPluginContent()
    {
        Assert.Throws<InvalidDataException>(() => RawPlugin.Parse("This is not a TES4 plugin at all."u8.ToArray()));
    }

    private string Write(bool compressQuests)
    {
        var mod = new SkyrimMod(ModKey.FromFileName("RawProbe.esp"), SkyrimRelease.SkyrimSE, 1.71f);
        mod.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
        mod.ModHeader.MasterReferences.Add(new MasterReference { Master = PluginContext.SkyrimEsm });
        mod.Keywords.AddNew("SqmKeyword");
        foreach (var editorId in new[] { "SqmQuestA", "SqmQuestB" })
        {
            var quest = mod.Quests.AddNew(editorId);
            quest.Name = $"{editorId} name";
            quest.Objectives.Add(new QuestObjective { Index = 10, DisplayText = $"{editorId} objective" });
            quest.IsCompressed = compressQuests;
        }

        // Mutagen requires the file name to match the ModKey: one folder per variant.
        var path = Path.Combine(_root, compressQuests ? "compressed" : "plain", mod.ModKey.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        mod.WriteToBinary(path, new BinaryWriteParameters { MastersListContent = MastersListContentOption.NoCheck });
        return path;
    }
}
