using GameWorld;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

// GameWorld DATA_FOLDER SKYSHARDS_ESP OUTPUT: what stands in the outdoor cells of Skyrim, as the game loads them.
if (args.Length != 3)
{
    Console.Error.WriteLine("usage: GameWorld DATA_FOLDER SKYSHARDS_ESP OUTPUT");
    return 2;
}

string[] masters = ["Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm"];
var mods = masters.Select(m => Path.Combine(args[0], m)).Append(args[1])
    .Select(p => SkyrimMod.CreateFromBinaryOverlay(new ModPath(ModKey.FromFileName(Path.GetFileName(p)), p), SkyrimRelease.SkyrimSE))
    .ToList();
try
{
    Directory.CreateDirectory(args[2]);
    var bases = new Bases(mods);
    new References(mods, bases).Write(args[2]);
    new Land(mods, bases).Write(args[2]);
    bases.Write(args[2]);
    return 0;
}
finally
{
    mods.ForEach(m => m.Dispose());
}
