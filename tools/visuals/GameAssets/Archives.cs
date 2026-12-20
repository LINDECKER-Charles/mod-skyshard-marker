using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;

namespace GameAssets;

/// <summary>Vanilla archives ("Skyrim - *.bsa"); paths are matched case-insensitively, lowercase with forward slashes.</summary>
internal static class Archives
{
    public static int List(string data, IReadOnlyList<string> patterns)
    {
        foreach (var f in Matching(data, patterns))
        {
            Console.WriteLine($"{f.Archive}\t{f.Path}");
        }
        return 0;
    }

    public static int Extract(string data, string output, IReadOnlyList<string> patterns)
    {
        if (patterns.Count == 0)
        {
            throw new UsageException("extract needs at least one REGEX");
        }
        var root = Path.GetFullPath(output);
        var files = Matching(data, patterns);
        foreach (var f in files)
        {
            var target = Path.GetFullPath(Path.Combine(root, f.Path));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"archive path escapes the output folder: {f.Path}");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, f.File.GetBytes());
        }
        Console.WriteLine($"extracted {files.Count} files into {output}");
        return files.Count > 0 ? 0 : 1;
    }

    private static List<Entry> Matching(string data, IReadOnlyList<string> patterns)
    {
        var regexes = patterns.Select(p => new Regex(p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToList();
        return Vanilla(data).Where(f => regexes.Count == 0 || regexes.Exists(r => r.IsMatch(f.Path))).ToList();
    }

    // In name order; a path present in several archives is taken from the last one.
    private static SortedDictionary<string, Entry>.ValueCollection Vanilla(string data)
    {
        var archives = Directory.GetFiles(data, "Skyrim - *.bsa").Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (archives.Count == 0)
        {
            throw new UsageException($"no 'Skyrim - *.bsa' archive in {data}");
        }
        var byPath = new SortedDictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var archive in archives)
        {
            foreach (var file in Archive.CreateReader(GameRelease.SkyrimSE, archive).Files)
            {
                var path = file.Path.Replace('\\', '/').ToLowerInvariant();
                byPath[path] = new Entry(Path.GetFileName(archive), path, file);
            }
        }
        return byPath.Values;
    }

    private sealed record Entry(string Archive, string Path, IArchiveFile File);
}
