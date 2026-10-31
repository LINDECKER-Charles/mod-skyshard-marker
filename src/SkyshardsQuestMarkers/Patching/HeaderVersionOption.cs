using System.Globalization;
using SkyshardsQuestMarkers.Game;

namespace SkyshardsQuestMarkers.Patching;

/// <summary>
/// HEDR version policy of the generated plugin. 1.70 by default: every runtime reads it (1.5.97 included) and the
/// patch's own records sit in the 0x800-0xFFF range, so the extended ESL range of 1.71 is never needed.
/// </summary>
internal sealed record HeaderVersionOption(string Value)
{
    public const string Auto = "auto";
    public const float Classic = 1.70f;
    public const float Extended = 1.71f;

    public static readonly HeaderVersionOption Default = new("1.70");

    public static IReadOnlyList<string> Accepted { get; } = ["1.70", "1.71", Auto];

    public static HeaderVersionOption Parse(string? value)
    {
        var normalized = (value ?? Default.Value).Trim().ToLowerInvariant();
        return Accepted.Contains(normalized)
            ? new HeaderVersionOption(normalized)
            : throw new PatcherException($"--header {value} : valeurs acceptées {string.Join(" | ", Accepted)}.");
    }

    /// <summary><c>auto</c> follows the detected runtime: 1.71 from 1.6.1130 on, 1.70 below.</summary>
    public float Resolve(GameInstallation game) => Value switch
    {
        Auto => game.PluginHeaderVersion,
        _ => float.Parse(Value, CultureInfo.InvariantCulture),
    };

    /// <summary>Provenance printed in logs and reports: the runtime only matters to <c>auto</c>.</summary>
    public string Describe(GameInstallation game) =>
        Value == Auto ? $"--header auto, SkyrimSE.exe {game.ExeVersion}" : $"--header {Value}";
}
