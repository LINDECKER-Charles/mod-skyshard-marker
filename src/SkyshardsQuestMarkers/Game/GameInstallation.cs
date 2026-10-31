using System.Diagnostics;

namespace SkyshardsQuestMarkers.Game;

/// <summary>Skyrim Special Edition installation and the plugin header version it expects.</summary>
internal sealed record GameInstallation(string GamePath, Version ExeVersion)
{
    public const string ExeName = "SkyrimSE.exe";

    /// <summary>First runtime understanding header 1.71 (extended ESL FormID range).</summary>
    public static readonly Version ExtendedEslMinimum = new(1, 6, 1130, 0);

    public string DataPath => Path.Combine(GamePath, "Data");

    public float PluginHeaderVersion => HeaderVersionFor(ExeVersion);

    public static float HeaderVersionFor(Version exeVersion) => exeVersion >= ExtendedEslMinimum ? 1.71f : 1.70f;

    public static GameInstallation Load(string gamePath)
    {
        var exe = Path.Combine(gamePath, ExeName);
        if (!File.Exists(exe))
        {
            throw new PatcherException($"{ExeName} introuvable dans {gamePath}.");
        }

        var info = FileVersionInfo.GetVersionInfo(exe);
        return new GameInstallation(
            gamePath,
            new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart));
    }
}
