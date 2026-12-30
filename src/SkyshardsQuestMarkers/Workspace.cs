using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers;

/// <summary>Well-known paths of the repository: inputs/outputs of every pipeline step.</summary>
internal sealed record Workspace(string RepoRoot)
{
    public const string SolutionFileName = "SkyshardsQuestMarkers.slnx";
    public const string PatchFileName = "SkyshardsQuestMarkers.esp";

    /// <summary>Git-ignored scratch area: plugin copies, Papyrus sources, environment snapshot, builds, dumps.</summary>
    public string WorkDirectory => Path.Combine(RepoRoot, "work");

    /// <summary>One copy of <c>Skyshards.esp</c> per MO2 provider (winner and overridden ones).</summary>
    public string StagedPluginsDirectory => Path.Combine(WorkDirectory, "plugins");

    /// <summary>Copy of the file passed with <c>--base</c>; the original is never opened for writing.</summary>
    public string CustomBaseCopy => Path.Combine(StagedPluginsDirectory, "_base", "Skyshards.esp");

    /// <summary>
    /// Everything built from a base that is not a Nexus release (translation, other ESL-ification), so that
    /// <c>dist/</c> and <c>docs/</c> only ever hold the patches of the releases.
    /// </summary>
    public string CustomOutputDirectory => Path.Combine(WorkDirectory, "custom");

    public string EnvironmentFile => Path.Combine(WorkDirectory, "environment.json");

    /// <summary>Versioned manual review of the riddles (input of the mapping step, shared by every variant).</summary>
    public string RiddleReviewCsv => Path.Combine(RepoRoot, "data", "riddle-review.csv");

    /// <summary>Sources of the scripts shipped with the patch.</summary>
    public string PapyrusSourceDirectory => Path.Combine(RepoRoot, "src", "Papyrus");

    /// <summary>Sources of the SKSE plugin shipped with the patch.</summary>
    public string SksePluginSourceDirectory => Path.Combine(RepoRoot, "src", "QuestText");

    /// <summary>DLL left by <c>src/QuestText/build.ps1</c>.</summary>
    public string BuiltSksePlugin => Path.Combine(WorkDirectory, "skse", "build", Skse.SksePlugin.FileName);

    /// <summary>Banner shown by the FOMOD installer of the release archives.</summary>
    public string BannerPath => Path.Combine(RepoRoot, "docs", "images", "banner.png");

    /// <summary>GPL text shipped next to the script sources.</summary>
    public string LicensePath => Path.Combine(RepoRoot, "LICENSE");

    /// <summary>Compiler imports (vanilla sources, SkyUI headers) and outputs.</summary>
    public string PapyrusWorkDirectory => Path.Combine(WorkDirectory, "papyrus");

    /// <summary>Release archives, one per published variant.</summary>
    public string ReleaseDirectory => Path.Combine(WorkDirectory, "release");

    /// <summary>Git-ignored release archives built from the committed <c>dist/</c> folders (CI), with the release notes.</summary>
    public string ArtifactsDirectory => Path.Combine(RepoRoot, "artifacts");

    /// <summary>Paths of the patch built on the Nexus release of <paramref name="variant"/>.</summary>
    public VariantPaths For(SkyshardsVariant variant) => new(variant, RepoRoot, WorkDirectory);

    /// <summary>Paths of a patch built on another <c>Skyshards.esp</c> of <paramref name="variant"/>.</summary>
    public VariantPaths ForCustomBase(SkyshardsVariant variant) => new(variant, CustomOutputDirectory, CustomOutputDirectory);

    public static Workspace Locate()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, SolutionFileName)))
                {
                    return new Workspace(dir.FullName);
                }
            }
        }

        throw new PatcherException($"Racine du dépôt introuvable ({SolutionFileName}) depuis le dossier courant.");
    }
}

/// <summary>
/// Inputs and outputs of one variant. <see cref="StagingDirectory"/> and <see cref="DistDirectory"/> hold the exact
/// content of the MO2 mod folder and of the release archive.
/// </summary>
/// <param name="OutputRoot">Root of the published outputs: the repository, or <c>work/custom/</c>.</param>
/// <param name="WorkRoot">Root of the transient outputs: <c>work/</c>, or <c>work/custom/</c>.</param>
internal sealed record VariantPaths(SkyshardsVariant Variant, string OutputRoot, string WorkRoot)
{
    public string StagingDirectory => Path.Combine(WorkRoot, "build", Variant.Id);

    public string StagedPatchPath => Path.Combine(StagingDirectory, Workspace.PatchFileName);

    /// <summary>Report of a failed verification, outside the staged mod folder; published files stay untouched.</summary>
    public string StagedReportPath => Path.Combine(WorkRoot, "build", $"verification-{Variant.Id}.md");

    public string DistDirectory => Path.Combine(OutputRoot, "dist", Variant.Id);

    public string PatchPath => Path.Combine(DistDirectory, Workspace.PatchFileName);

    public string DocsDirectory => Path.Combine(OutputRoot, "docs", Variant.Id);

    /// <summary>Objective ↔ Skyshard mapping of this variant.</summary>
    public string MappingCsv => Path.Combine(DocsDirectory, "mapping.csv");

    /// <summary>Detailed controls behind every row of <see cref="MappingCsv"/>.</summary>
    public string MappingChecksCsv => Path.Combine(DocsDirectory, "mapping-controles.csv");

    /// <summary>Verification report of the published plugin.</summary>
    public string VerificationReport => Path.Combine(DocsDirectory, "verification.md");

    public string DumpDirectory => Path.Combine(WorkRoot, "dump", Variant.Id);
}
