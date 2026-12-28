using System.Xml.Linq;
using SkyshardsQuestMarkers.Packaging;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Tests.Packaging;

/// <summary>The installer shows the banner and one "Thanks" option that cannot be unticked, and installs the mod files as is.</summary>
public sealed class FomodInstallerTests
{
    public static TheoryData<string> Variants => [.. SkyshardsVariant.All.Select(v => v.Id)];

    private static SkyshardsVariant Variant(string id) => SkyshardsVariant.All.Single(v => v.Id == id);

    private static XDocument Config(string id) => FomodInstaller.ModuleConfig(Variant(id), ModLayout.Files);

    [Fact]
    public void InfoNamesTheModAndItsVersion()
    {
        var info = FomodInstaller.Info().Root!;

        Assert.Equal("fomod", info.Name.LocalName);
        Assert.Equal("Skyshards Quest Markers", info.Element("Name")!.Value);
        Assert.Equal("HexAnti", info.Element("Author")!.Value);
        Assert.Equal(PatchSettings.Version, info.Element("Version")!.Value);
        Assert.Equal("https://www.nexusmods.com/skyrimspecialedition/mods/204115", info.Element("Website")!.Value);
        Assert.Equal(["Patches"], info.Element("Groups")!.Elements("element").Select(e => e.Value));
        Assert.Equal(
            ["Name", "Author", "Version", "Website", "Description", "Groups"],
            info.Elements().Select(e => e.Name.LocalName));
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void HasOneStepWithOneRequiredSelectAllThanksOption(string id)
    {
        var config = Config(id).Root!;

        Assert.Equal("config", config.Name.LocalName);
        Assert.Equal(
            ["moduleName", "moduleImage", "requiredInstallFiles", "installSteps"],
            config.Elements().Select(e => e.Name.LocalName));
        Assert.Equal(FomodInstaller.BannerPath, config.Element("moduleImage")!.Attribute("path")!.Value);
        var step = Assert.Single(config.Element("installSteps")!.Elements("installStep"));
        var group = Assert.Single(step.Element("optionalFileGroups")!.Elements("group"));
        Assert.Equal("SelectAll", group.Attribute("type")!.Value);
        var plugin = Assert.Single(group.Element("plugins")!.Elements("plugin"));
        Assert.Equal("Thanks", plugin.Attribute("name")!.Value);
        Assert.Equal("Required", plugin.Element("typeDescriptor")!.Element("type")!.Attribute("name")!.Value);
        Assert.Equal(["description", "image", "typeDescriptor"], plugin.Elements().Select(e => e.Name.LocalName));
        Assert.Equal(FomodInstaller.BannerPath, plugin.Element("image")!.Attribute("path")!.Value);
        Assert.Null(plugin.Element("files"));
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void ThanksCreditsDeadmanoAndNamesTheVariant(string id)
    {
        var description = Config(id).Descendants("plugin").Single().Element("description")!.Value;

        Assert.Contains("Deadmano", description);
        Assert.Contains(Variant(id).BaseModName, description);
        Assert.Contains(PatchSettings.Version, description);
    }

    [Fact]
    public void InstallsExactlyTheModFilesAndNotTheInstaller()
    {
        var required = Config("esl").Root!.Element("requiredInstallFiles")!.Elements().ToList();

        Assert.Equal(
            [("file", Workspace.PatchFileName), ("folder", ModLayout.ScriptsDirectory), ("folder", "Source")],
            required.Select(e => (e.Name.LocalName, e.Attribute("source")!.Value)));
        Assert.All(required, e => Assert.Equal(e.Attribute("source")!.Value, e.Attribute("destination")!.Value));
        Assert.DoesNotContain(required, e => e.Attribute("source")!.Value.StartsWith("fomod", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GeneratesTheSameBytesEveryTime()
    {
        var banner = new byte[] { 1, 2, 3 };

        var first = FomodInstaller.Entries(SkyshardsVariant.Esl, banner);
        var second = FomodInstaller.Entries(SkyshardsVariant.Esl, banner);

        Assert.Equal(
            [FomodInstaller.InfoPath, FomodInstaller.ModuleConfigPath, FomodInstaller.BannerPath,
             "fomod/QuestText/plugins/skyshards_text/__init__.py", "fomod/QuestText/plugins/skyshards_text/quest_text.py",
             "fomod/QuestText/Skyshards-Quest-Text.md", "fomod/QuestText/Skyshards-Quest-Text-LICENSE.txt"],
            first.Select(e => e.RelativePath));
        Assert.All(first.Zip(second), pair => Assert.Equal(pair.First.Content, pair.Second.Content));
        Assert.All(first.Take(2), e => Assert.NotEqual(0xEF, e.Content[0]));
        Assert.All(first.Take(2), e => XDocument.Parse(System.Text.Encoding.UTF8.GetString(e.Content)));
    }
}
