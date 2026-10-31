using System.Security.Cryptography;

namespace SkyshardsQuestMarkers;

/// <summary>Upper-case hexadecimal SHA-256, the form used by the reports and the verifications.</summary>
internal static class FileHash
{
    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Sha256(stream);
    }

    public static string Sha256(Stream content) => Convert.ToHexString(SHA256.HashData(content));

    public static string Sha256(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content));
}
