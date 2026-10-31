using Mutagen.Bethesda.Skyrim;
using SkyshardsQuestMarkers.Game;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Setup;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Tests;

/// <summary>Build matrix: which Skyshards.esp gets a patch, where it is published and with which header.</summary>
public sealed class VariantTests
{
    private static readonly Workspace Repo = new(Path.Combine(Path.GetTempPath(), "sqm-repo"));

    [Theory]
    [InlineData(null, "1.70")]
    [InlineData("1.70", "1.70")]
    [InlineData("1.71", "1.71")]
    [InlineData(" AUTO ", "auto")]
    public void HeaderOptionAcceptsTheDocumentedValues(string? value, string expected)
    {
        Assert.Equal(expected, HeaderVersionOption.Parse(value).Value);
    }

    [Theory]
    [InlineData("1.7")]
    [InlineData("1.72")]
    [InlineData("")]
    public void HeaderOptionRejectsAnyOtherValue(string value)
    {
        Assert.Throws<PatcherException>(() => HeaderVersionOption.Parse(value));
    }

    [Theory]
    [InlineData("1.70", "1.7.104.0", 1.70f)]
    [InlineData("1.71", "1.5.97.0", 1.71f)]
    [InlineData("auto", "1.5.97.0", 1.70f)]
    [InlineData("auto", "1.6.1170.0", 1.71f)]
    public void ExplicitHeaderIgnoresTheRuntimeWhileAutoFollowsIt(string option, string exeVersion, float expected)
    {
        var game = new GameInstallation("Skyrim", Version.Parse(exeVersion));

        Assert.Equal(expected, HeaderVersionOption.Parse(option).Resolve(game));
    }

    [Fact]
    public void HeaderProvenanceNamesTheRuntimeOnlyForAuto()
    {
        var game = new GameInstallation("Skyrim", new Version(1, 6, 1170, 0));

        Assert.Equal("--header 1.70", HeaderVersionOption.Default.Describe(game));
        Assert.Equal("--header auto, SkyrimSE.exe 1.6.1170.0", HeaderVersionOption.Parse("auto").Describe(game));
    }

    [Fact]
    public void EslFlagIdentifiesTheVariant()
    {
        Assert.Same(SkyshardsVariant.Esl, SkyshardsVariant.Of(new SkyrimModHeader { Flags = SkyrimModHeader.HeaderFlag.Small }));
        Assert.Same(SkyshardsVariant.Original, SkyshardsVariant.Of(new SkyrimModHeader()));
    }

    [Fact]
    public void ReleaseBaseIsRecognisedByItsHashWhateverTheCase()
    {
        Assert.True(SkyshardsVariant.Esl.IsReleaseBase(SkyshardsVariant.Esl.ReleaseSha256.ToLowerInvariant()));
        Assert.False(SkyshardsVariant.Esl.IsReleaseBase(SkyshardsVariant.Original.ReleaseSha256));
    }

    [Fact]
    public void ReleaseOfEachVariantIsBuiltWinnerFirst()
    {
        var tweaks = Base(SkyshardsVariant.Esl, "Skyshards - Tweaks and ESLed", release: true, winner: true);
        var original = Base(SkyshardsVariant.Original, "Skyshards", release: true);

        Assert.Equal([tweaks, original], SkyshardsBase.Buildable([original, tweaks]));
    }

    [Fact]
    public void WinnerThatIsNotAReleaseIsBuiltBeforeTheReleases()
    {
        var translation = Base(SkyshardsVariant.Original, "Skyshards FR", release: false, winner: true);
        var original = Base(SkyshardsVariant.Original, "Skyshards", release: true);
        var tweaks = Base(SkyshardsVariant.Esl, "Skyshards - Tweaks and ESLed", release: true);

        var buildable = SkyshardsBase.Buildable([translation, original, tweaks]);

        Assert.Equal([translation, original, tweaks], buildable);
        Assert.StartsWith(Repo.CustomOutputDirectory, buildable[0].Paths.PatchPath, StringComparison.Ordinal);
    }

    [Fact]
    public void ProvidersNeitherWinnerNorFirstReleaseOfTheirVariantAreIgnored()
    {
        var tweaks = Base(SkyshardsVariant.Esl, "Skyshards - Tweaks and ESLed", release: true, winner: true);
        var translation = Base(SkyshardsVariant.Original, "Skyshards FR", release: false);
        var original = Base(SkyshardsVariant.Original, "Skyshards", release: true);
        var copy = Base(SkyshardsVariant.Esl, "Skyshards ESL copy", release: true);

        Assert.Equal([tweaks, original], SkyshardsBase.Buildable([tweaks, translation, original, copy]));
    }

    [Fact]
    public void OnlyReleaseBasesPublishToTheRepository()
    {
        var release = Repo.For(SkyshardsVariant.Esl);
        var custom = Repo.ForCustomBase(SkyshardsVariant.Original);

        Assert.Equal(Path.Combine(Repo.RepoRoot, "dist", "esl", Workspace.PatchFileName), release.PatchPath);
        Assert.Equal(Path.Combine(Repo.RepoRoot, "docs", "esl", "mapping.csv"), release.MappingCsv);
        Assert.Equal(Path.Combine(Repo.RepoRoot, "work", "build", "esl"), release.StagingDirectory);
        Assert.Equal(Path.Combine(Repo.RepoRoot, "work", "custom", "dist", "original", Workspace.PatchFileName), custom.PatchPath);
        Assert.Equal(Path.Combine(Repo.RepoRoot, "work", "custom", "build", "original"), custom.StagingDirectory);
    }

    private static SkyshardsBase Base(SkyshardsVariant variant, string provider, bool release, bool winner = false)
    {
        var plugin = new StagedPlugin(
            provider,
            Path.Combine("mods", provider, "Skyshards.esp"),
            Path.Combine(Repo.StagedPluginsDirectory, provider, "Skyshards.esp"),
            release ? variant.ReleaseSha256 : new string('0', 64),
            winner);
        return new SkyshardsBase(variant, plugin, release ? Repo.For(variant) : Repo.ForCustomBase(variant));
    }
}
