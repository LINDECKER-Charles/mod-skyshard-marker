namespace SkyshardsQuestMarkers.Papyrus;

/// <summary>Sources of the shipped scripts, and the license the GPL requires next to them.</summary>
internal sealed record ScriptSources(string SourceDirectory, string LicensePath)
{
    public static ScriptSources Of(Workspace workspace) => new(workspace.PapyrusSourceDirectory, workspace.LicensePath);

    public string PathOf(ShippedScript script) => Path.Combine(SourceDirectory, script.SourceFileName);
}
