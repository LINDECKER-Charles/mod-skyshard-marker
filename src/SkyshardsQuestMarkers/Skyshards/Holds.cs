namespace SkyshardsQuestMarkers.Skyshards;

/// <summary>Hold indexes as hard-coded by the <c>DMN_SkyshardsQuests&lt;Hold&gt;.holdIndex</c> Papyrus getters.</summary>
internal enum Hold
{
    Eastmarch = 0,
    Falkreath = 1,
    Haafingar = 2,
    Hjaalmarch = 3,
    ThePale = 4,
    TheReach = 5,
    TheRift = 6,
    Whiterun = 7,
    Winterhold = 8,
}

/// <param name="Token">Suffix used in Skyshards EditorIDs (<c>DMN_SkyshardsSkyrim&lt;Token&gt;</c>, <c>DMN_Skyshard&lt;Token&gt;NN</c>).</param>
/// <param name="DisplayName">Value expected in <c>DMN_SkyshardsQuestData.holdName[index]</c>.</param>
/// <param name="LocationEditorId">Vanilla hold location (Skyrim.esm LCTN) used by the geographic check.</param>
internal sealed record HoldInfo(Hold Hold, string Token, string DisplayName, int ExpectedSkyshards, string LocationEditorId)
{
    public int Index => (int)Hold;

    public string QuestEditorId => $"DMN_SkyshardsSkyrim{Token}";

    public string HelperQuestEditorId => $"{QuestEditorId}Helper";

    public string HelperScriptName => $"DMN_SkyshardsQuests{Token}";

    public string SkyshardEditorId(int number) => $"DMN_Skyshard{Token}{number:00}";
}

internal static class Holds
{
    public const int ExpectedTotal = 108;

    public static readonly IReadOnlyList<HoldInfo> All =
    [
        new(Hold.Eastmarch, "Eastmarch", "Eastmarch", 12, "EastmarchHoldLocation"),
        new(Hold.Falkreath, "Falkreath", "Falkreath", 10, "FalkreathHoldLocation"),
        new(Hold.Haafingar, "Haafingar", "Haafingar", 8, "HaafingarHoldLocation"),
        new(Hold.Hjaalmarch, "Hjaalmarch", "Hjaalmarch", 12, "HjaalmarchHoldLocation"),
        new(Hold.ThePale, "ThePale", "The Pale", 10, "PaleHoldLocation"),
        new(Hold.TheReach, "TheReach", "The Reach", 15, "ReachHoldLocation"),
        new(Hold.TheRift, "TheRift", "The Rift", 15, "RiftHoldLocation"),
        new(Hold.Whiterun, "Whiterun", "Whiterun", 18, "WhiterunHoldLocation"),
        new(Hold.Winterhold, "Winterhold", "Winterhold", 8, "WinterholdHoldLocation"),
    ];

    public static HoldInfo Get(Hold hold) => All[(int)hold];
}
