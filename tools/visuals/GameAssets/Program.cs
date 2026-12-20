using GameAssets;

// Reads the installed Skyrim Special Edition, read-only, for the visuals of tools/visuals/.
//   list    [--game DIR] [REGEX]              archive and path of every matching file of the vanilla archives
//   extract [--game DIR] --out DIR REGEX...   copies the matching archive files under DIR, keeping their archive paths
//   world   [--game DIR] --out DIR            Tamriel heightmap, water levels and map markers from Skyrim.esm
// Without --game, the game folder is read from work/environment.json (game.path), found from the current folder up.

try
{
    if (args.Length == 0)
    {
        throw new UsageException("missing command");
    }
    var options = Options.Parse(args.Skip(1));
    var data = Path.Combine(options.Game ?? Options.GamePathFromWorkspace(), "Data");
    return args[0] switch
    {
        "list" => Archives.List(data, options.Patterns),
        "extract" => Archives.Extract(data, options.Out ?? throw new UsageException("extract needs --out DIR"), options.Patterns),
        "world" => World.Export(data, options.Out ?? throw new UsageException("world needs --out DIR")),
        _ => throw new UsageException($"unknown command: {args[0]}"),
    };
}
catch (UsageException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine("usage: GameAssets list [--game DIR] [REGEX] | extract [--game DIR] --out DIR REGEX... | world [--game DIR] --out DIR");
    return 2;
}
