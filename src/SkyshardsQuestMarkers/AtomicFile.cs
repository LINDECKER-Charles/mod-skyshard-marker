namespace SkyshardsQuestMarkers;

internal static class AtomicFile
{
    /// <summary>
    /// Writes next to <paramref name="path"/> then renames over it: readers (the game, MO2, an upload) never see a
    /// half-written file, and a failed write leaves the previous file in place and no staging file behind.
    /// </summary>
    public static void Write(string path, ReadOnlySpan<byte> content)
    {
        var staging = path + ".tmp";
        try
        {
            File.WriteAllBytes(staging, content);
            File.Move(staging, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(staging))
            {
                File.Delete(staging);
            }
        }
    }
}
