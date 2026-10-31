using System.IO.Compression;
using System.Security.Cryptography;
using SkyshardsQuestMarkers.Game;

namespace SkyshardsQuestMarkers.Papyrus;

/// <summary>
/// Scripts the shipped sources import, provisioned under <c>work/papyrus/</c> and never written to the game
/// folder: the vanilla sources from the game's <c>Data/Scripts.zip</c>, and the SkyUI SDK headers pinned by commit
/// and hash. The SkyUI headers have no license: they are downloaded at build time, never committed.
/// </summary>
internal static class PapyrusImports
{
    public const string FlagsFileName = "TESV_Papyrus_Flags.flg";

    private const string ZipSourcePrefix = "Source/Scripts/";
    private const string ZipStampFileName = ".scripts-zip.sha256";
    private const string SkyUiRawBase = "https://raw.githubusercontent.com/schlangster/skyui/835428728e2305865e220fdfc99d791434955eb1/dist/Data/Scripts/Headers/";
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>SkyUI 5.2 SDK headers the MCM script compiles against, with their SHA-256.</summary>
    private static readonly IReadOnlyDictionary<string, string> SkyUiHeaders = new Dictionary<string, string>
    {
        ["SKI_ConfigBase.psc"] = "1C2F29784F4B88FF3125D6BAE25D689D6334043C02CB531ECBB2F541BE9FA718",
        ["SKI_QuestBase.psc"] = "9E30E7A87E7AC449542DA201A5ED8E71353298996554A85E52B12868BDF7A177",
    };

    /// <summary>Folder holding the vanilla sources and the flags file, or <c>null</c> with the reason in <paramref name="problems"/>.</summary>
    public static string? EnsureVanilla(Workspace workspace, GameInstallation game, ICollection<string> problems)
    {
        var zip = Path.Combine(game.DataPath, "Scripts.zip");
        if (File.Exists(zip))
        {
            return ExtractVanilla(zip, Path.Combine(workspace.PapyrusWorkDirectory, "vanilla"));
        }

        // Scripts.zip already extracted by the user: usable as is, possibly with SKSE's additions to the vanilla scripts.
        var extracted = Path.Combine(game.DataPath, "Source", "Scripts");
        if (File.Exists(Path.Combine(extracted, "Quest.psc")) && File.Exists(Path.Combine(extracted, FlagsFileName)))
        {
            return extracted;
        }

        problems.Add($"sources vanilla absentes : ni {zip} ni {extracted} (Creation Kit non installé)");
        return null;
    }

    /// <summary>Folder holding the pinned SkyUI headers, or <c>null</c> with the reason in <paramref name="problems"/>.</summary>
    public static string? EnsureSkyUi(Workspace workspace, ICollection<string> problems)
    {
        var directory = Path.Combine(workspace.PapyrusWorkDirectory, "skyui");
        Directory.CreateDirectory(directory);
        using var http = new HttpClient { Timeout = DownloadTimeout };
        foreach (var (file, sha256) in SkyUiHeaders)
        {
            var path = Path.Combine(directory, file);
            if (File.Exists(path) && FileHash.Sha256(path) == sha256)
            {
                continue;
            }

            byte[] content;
            try
            {
                content = http.GetByteArrayAsync(new Uri(SkyUiRawBase + file)).GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                problems.Add($"en-tête SkyUI {file} non téléchargé : {ex.Message}");
                return null;
            }

            var actual = Convert.ToHexString(SHA256.HashData(content));
            if (actual != sha256)
            {
                throw new PatcherException($"En-tête SkyUI {file} : SHA-256 {actual} au lieu de {sha256}, fichier refusé.");
            }

            File.WriteAllBytes(path, content);
        }

        return directory;
    }

    /// <summary>Extracts the flat <c>Source/Scripts/</c> folder of the archive once per archive content.</summary>
    private static string ExtractVanilla(string zip, string directory)
    {
        var stamp = Path.Combine(directory, ZipStampFileName);
        var sha256 = FileHash.Sha256(zip);
        if (File.Exists(stamp) && File.ReadAllText(stamp) == sha256)
        {
            return directory;
        }

        Directories.Recreate(directory);
        using (var archive = ZipFile.OpenRead(zip))
        {
            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.StartsWith(ZipSourcePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Flat folder only: a name with a separator (subfolder, traversal) is not a script of this folder.
                var name = entry.FullName[ZipSourcePrefix.Length..];
                if (name.Length > 0 && name.IndexOfAny(['/', '\\']) < 0 && name == Path.GetFileName(name))
                {
                    entry.ExtractToFile(Path.Combine(directory, name), overwrite: true);
                }
            }
        }

        if (!File.Exists(Path.Combine(directory, FlagsFileName)))
        {
            throw new PatcherException($"{FlagsFileName} absent de {zip}.");
        }

        File.WriteAllText(stamp, sha256);
        return directory;
    }
}
