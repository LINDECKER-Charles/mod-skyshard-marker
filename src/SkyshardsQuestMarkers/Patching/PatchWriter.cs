using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Patching;

internal static class PatchWriter
{
    /// <summary>
    /// Writes the plugin with the header exactly as set by <see cref="PatchBuilder"/>. Masters: Mutagen neither adds
    /// nor reorders them, and throws if a record references a plugin missing from the list. Next object ID: as left
    /// by the allocation of the patch's own records from 0x800 (<see cref="PatchQuests"/>).
    /// </summary>
    public static void Write(ISkyrimModGetter patch, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        patch.WriteToBinary(path, new BinaryWriteParameters
        {
            MastersListContent = MastersListContentOption.NoCheck,
            MastersListOrdering = MastersListOrderingOption.NoCheck,
            NextFormID = NextFormIDOption.NoCheck,
        });
    }
}
