using System.Text;
using System.Xml;
using System.Xml.Linq;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Packaging;

/// <summary>
/// FOMOD installer of the release archives (MO2, Vortex): the banner of the mod and a single step with a single
/// "Thanks" option, ticked and impossible to untick (<c>SelectAll</c> group, <c>Required</c> plugin). The files of the
/// mod are installed by <c>requiredInstallFiles</c>, exactly as without the installer; the <c>fomod/</c> folder itself
/// is never installed. Both XML documents are generated from the layout, the variant and the version, so they cannot
/// drift from the archive, and are serialized byte for byte the same on every run.
/// </summary>
internal static class FomodInstaller
{
    public const string Directory = "fomod";
    public const string InfoPath = Directory + "/info.xml";
    public const string ModuleConfigPath = Directory + "/ModuleConfig.xml";
    public const string BannerPath = Directory + "/images/banner.png";

    public const string ModuleName = "Skyshards Quest Markers";
    public const string Author = "HexAnti";
    public const string Website = "https://www.nexusmods.com/skyrimspecialedition/mods/204115";
    public const string ThanksOption = "Thanks";

    private const string SchemaLocation = "http://qconsulting.ca/fo3/ModConfig5.0.xsd";
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>Entries added to the archive after the mod files, in archive order.</summary>
    public static IReadOnlyList<(string RelativePath, byte[] Content)> Entries(SkyshardsVariant variant, byte[] banner) =>
    [
        (InfoPath, Serialize(Info())),
        (ModuleConfigPath, Serialize(ModuleConfig(variant, ModLayout.Files))),
        (BannerPath, banner),
        ("fomod/QuestText/plugins/skyshards_text/__init__.py", Companion("Init")),
        ("fomod/QuestText/plugins/skyshards_text/quest_text.py", Companion("Core")),
        ("fomod/QuestText/Skyshards-Quest-Text.md", Companion("Guide")),
        ("fomod/QuestText/Skyshards-Quest-Text-LICENSE.txt", Companion("License")),
    ];

    // The MO2 extension stays outside requiredInstallFiles. It never belongs in the game's Data directory.
    private static byte[] Companion(string part)
    {
        using var stream = typeof(FomodInstaller).Assembly.GetManifestResourceStream("QuestText." + part)
            ?? throw new PatcherException($"Missing Quest Text resource {part}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Encoding.UTF8.GetBytes(reader.ReadToEnd().ReplaceLineEndings("\n"));
    }

    public static XDocument Info() =>
        new(
            new XElement(
                "fomod",
                new XElement("Name", ModuleName),
                new XElement("Author", Author),
                new XElement("Version", PatchSettings.Version),
                new XElement("Website", Website),
                new XElement("Description", "Quest markers on the map and the compass for the objectives of the Skyshards hold quests."),
                new XElement("Groups", new XElement("element", "Patches"))));

    /// <param name="installedFiles">Paths of the mod folder, <c>/</c>-separated: a root file or a top-level folder each.</param>
    public static XDocument ModuleConfig(SkyshardsVariant variant, IEnumerable<string> installedFiles) =>
        new(
            new XElement(
                "config",
                new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName),
                new XAttribute(Xsi + "noNamespaceSchemaLocation", SchemaLocation),
                new XElement("moduleName", ModuleName),
                new XElement("moduleImage", new XAttribute("path", BannerPath)),
                new XElement("requiredInstallFiles", RequiredInstall(installedFiles)),
                new XElement(
                    "installSteps",
                    new XAttribute("order", "Explicit"),
                    new XElement(
                        "installStep",
                        new XAttribute("name", ThanksOption),
                        new XElement(
                            "optionalFileGroups",
                            new XAttribute("order", "Explicit"),
                            new XElement(
                                "group",
                                new XAttribute("name", ThanksOption),
                                new XAttribute("type", "SelectAll"),
                                new XElement(
                                    "plugins",
                                    new XAttribute("order", "Explicit"),
                                    new XElement(
                                        "plugin",
                                        new XAttribute("name", ThanksOption),
                                        new XElement("description", Thanks(variant)),
                                        new XElement("image", new XAttribute("path", BannerPath)),
                                        new XElement("typeDescriptor", new XElement("type", new XAttribute("name", "Required")))))))))));

    public static string Thanks(SkyshardsVariant variant) =>
        $"Thank you for installing Skyshards Quest Markers {PatchSettings.Version}. "
        + "Skyshards is the work of Deadmano; this patch only adds quest markers to its hold quests. "
        + $"This build is the one for {variant.BaseModName}. "
        + "Using a translated Skyshards.esp? After installation, close MO2 and copy the plugins folder "
        + "from fomod/QuestText in this ZIP next to ModOrganizer.exe. Optional beta. See the guide in that folder.";

    /// <summary>One <c>file</c> per root file, one <c>folder</c> per top-level folder, in layout order.</summary>
    private static IEnumerable<XElement> RequiredInstall(IEnumerable<string> installedFiles) =>
        installedFiles
            .Select(path => path.Split('/'))
            .Select(segments => (Name: segments[0], IsFolder: segments.Length > 1))
            .Distinct()
            .Select(item => new XElement(
                item.IsFolder ? "folder" : "file",
                new XAttribute("source", item.Name),
                new XAttribute("destination", item.Name)));

    private static byte[] Serialize(XDocument document)
    {
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\r\n",
            NewLineHandling = NewLineHandling.Replace,
        };
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            document.Save(writer);
        }

        return buffer.ToArray();
    }
}
