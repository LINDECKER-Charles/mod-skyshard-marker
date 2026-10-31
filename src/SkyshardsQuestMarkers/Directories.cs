namespace SkyshardsQuestMarkers;

internal static class Directories
{
    /// <summary>Deletes <paramref name="path"/> with its content if present, then creates it empty.</summary>
    public static void Recreate(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }

        Directory.CreateDirectory(path);
    }
}
