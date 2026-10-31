using Mutagen.Bethesda.Plugins;
using Noggog;
using SkyshardsQuestMarkers.Game;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Tests;

/// <summary>Business rules the patch depends on: header version, alias IDs, objective indexes, mapping confidence.</summary>
public sealed class RulesTests
{
    [Theory]
    [InlineData("1.5.97.0", 1.70f)]
    [InlineData("1.6.640.0", 1.70f)]
    [InlineData("1.6.1129.0", 1.70f)]
    [InlineData("1.6.1130.0", 1.71f)]
    [InlineData("1.6.1170.0", 1.71f)]
    [InlineData("1.7.104.0", 1.71f)]
    public void HeaderVersionFollowsTheRuntime(string exeVersion, float expected)
    {
        Assert.Equal(expected, GameInstallation.HeaderVersionFor(Version.Parse(exeVersion)));
    }

    [Theory]
    [InlineData(new uint[0], null, 0u)]
    [InlineData(new uint[0], 6u, 6u)]
    [InlineData(new uint[] { 0, 1, 2 }, 3u, 3u)]
    [InlineData(new uint[] { 0, 7 }, 3u, 8u)]
    [InlineData(new uint[] { 0 }, 10u, 10u)]
    public void FirstFreeAliasIdIsAboveExistingIdsAndNotBelowAnam(uint[] existing, uint? nextAliasId, uint expected)
    {
        Assert.Equal(expected, MarkerAliases.FirstFreeId(existing, nextAliasId));
    }

    [Fact]
    public void AliasIsNamedAfterTheReferenceEditorId()
    {
        var reference = new FormKey(ModKey.FromFileName("Skyshards.esp"), 0xA01);

        Assert.Equal("DMN_SkyshardWhiterun01", MarkerAliases.NameFor("DMN_SkyshardWhiterun01", reference));
        Assert.Equal(reference.ToString(), MarkerAliases.NameFor(null, reference));
    }

    [Theory]
    [InlineData(0u, 10)]
    [InlineData(1u, 20)]
    [InlineData(17u, 180)]
    public void HelperAliasDrivesObjectiveTenTimesItsIdPlusOne(uint aliasId, int objectiveIndex)
    {
        Assert.Equal(objectiveIndex, SkyshardsConventions.ObjectiveIndexForHelperAlias(aliasId));
    }

    [Fact]
    public void HoldsMatchTheSkyshardsDistribution()
    {
        Assert.Equal(Holds.ExpectedTotal, Holds.All.Sum(h => h.ExpectedSkyshards));
        Assert.Equal([12, 10, 8, 12, 10, 15, 15, 18, 8], Holds.All.Select(h => h.ExpectedSkyshards));
        Assert.All(Holds.All, h => Assert.Equal(h.Index, (int)h.Hold));
    }

    // Enum names rather than values: the enums are internal and a public test method cannot expose them.
    [Theory]
    [InlineData("Ok", "Ok", "Ok", "Haute")]
    [InlineData("Ok", "Partiel", "Ok", "Moyenne")]
    [InlineData("Ok", "Echec", "Ok", "Moyenne")]
    [InlineData("Ok", "Ok", "NonVerifie", "Moyenne")]
    [InlineData("Echec", "Ok", "Ok", "Moyenne")]
    [InlineData("Echec", "Echec", "Ok", "Faible")]
    public void ConfidenceCombinesTheIndependentControls(string naming, string geography, string riddle, string expected)
    {
        var geo = new GeoLocation(new P2Int(0, 0), null, null, string.Empty, GeoMethod.None, []);
        var checks = new MappingChecks(Enum.Parse<CheckStatus>(naming), Enum.Parse<CheckStatus>(geography), geo, Enum.Parse<CheckStatus>(riddle), [], [], null);

        Assert.Equal(Enum.Parse<Confidence>(expected), checks.Confidence);
    }
}
