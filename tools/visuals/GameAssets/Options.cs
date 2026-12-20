using System.Text.Json;

namespace GameAssets;

internal sealed record Options(string? Game, string? Out, IReadOnlyList<string> Patterns)
{
    public static Options Parse(IEnumerable<string> args)
    {
        string? game = null, output = null;
        var patterns = new List<string>();
        using var it = args.GetEnumerator();
        while (it.MoveNext())
        {
            switch (it.Current)
            {
                case "--game":
                    game = Next(it, "--game");
                    break;
                case "--out":
                    output = Next(it, "--out");
                    break;
                default:
                    patterns.Add(it.Current);
                    break;
            }
        }
        return new Options(game, output, patterns);
    }

    public static string GamePathFromWorkspace()
    {
        for (var dir = new DirectoryInfo(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        {
            var env = Path.Combine(dir.FullName, "work", "environment.json");
            if (File.Exists(env))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(env));
                return doc.RootElement.GetProperty("game").GetProperty("path").GetString()
                    ?? throw new UsageException($"{env}: game.path is null");
            }
        }
        throw new UsageException("no work/environment.json found from the current folder: pass --game DIR");
    }

    private static string Next(IEnumerator<string> it, string name) =>
        it.MoveNext() ? it.Current : throw new UsageException($"{name} needs a value");
}

internal sealed class UsageException(string message) : Exception(message);
