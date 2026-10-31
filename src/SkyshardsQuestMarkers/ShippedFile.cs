namespace SkyshardsQuestMarkers;

/// <summary>File of a mod folder, as hashed when the folder was verified.</summary>
/// <param name="RelativePath">Path relative to the mod folder, <c>/</c>-separated, as in <see cref="ModLayout.Files"/>.</param>
internal sealed record ShippedFile(string RelativePath, long Size, string Sha256)
{
    /// <summary>Files of <paramref name="modDirectory"/>: those of the layout in layout order, then any other one.</summary>
    public static IReadOnlyList<ShippedFile> In(string modDirectory)
    {
        var present = ModLayout.Enumerate(modDirectory);
        return
        [
            .. ModLayout.Files.Intersect(present, StringComparer.Ordinal)
                .Concat(present.Except(ModLayout.Files, StringComparer.Ordinal))
                .Select(relativePath => Of(modDirectory, relativePath)),
        ];
    }

    /// <summary>
    /// Content of this file in <paramref name="modDirectory"/>, read once and checked against its verification:
    /// whatever is written from it afterwards is exactly the bytes that were verified.
    /// </summary>
    public byte[] ReadVerified(string modDirectory)
    {
        var path = ModLayout.PathIn(modDirectory, RelativePath);
        var content = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (content is null || FileHash.Sha256(content) != Sha256)
        {
            throw new PatcherException($"{path} a changé depuis sa vérification.");
        }

        return content;
    }

    private static ShippedFile Of(string modDirectory, string relativePath)
    {
        var path = ModLayout.PathIn(modDirectory, relativePath);
        return new ShippedFile(relativePath, new FileInfo(path).Length, FileHash.Sha256(path));
    }
}
