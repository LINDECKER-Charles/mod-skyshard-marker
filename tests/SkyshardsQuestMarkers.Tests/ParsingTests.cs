using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Mo2;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Tests;

/// <summary>Text formats read or written by the patcher: CSV, MO2 ini, Papyrus sources, place names.</summary>
public sealed class ParsingTests
{
    [Fact]
    public void CsvRoundTripsQuotesSeparatorsAndLineBreaks()
    {
        string?[] fields = ["plain", "a,b", "say \"hi\"", null, "two\nlines", "  spaced  "];

        var line = Csv.Line(fields);
        var parsed = Assert.Single(Csv.Parse(line + "\r\n"));

        Assert.Equal("plain,\"a,b\",\"say \"\"hi\"\"\",,\"two\nlines\",  spaced  ", line);
        Assert.Equal(fields.Select(f => f ?? string.Empty), parsed);
    }

    [Fact]
    public void QtIniDecodesMo2Values()
    {
        var ini = QtIni.Parse(
        [
            "[General]",
            "gameName=SkyrimSE",
            @"gamePath=@ByteArray(C:\\Games\\Skyrim Special Edition)",
            "selected_profile=@ByteArray(Default)",
            "; comment=ignored",
            "[Settings]",
            @"base_directory=""F:\\Modding\\Pack""",
            @"note=a\tb",
        ]);

        Assert.Equal("SkyrimSE", ini.Get("general", "GAMENAME"));
        Assert.Equal(@"C:\Games\Skyrim Special Edition", ini.Get("General", "gamePath"));
        Assert.Equal("Default", ini.Get("General", "selected_profile"));
        Assert.Equal(@"F:\Modding\Pack", ini.Get("Settings", "base_directory"));
        Assert.Equal("a\tb", ini.Get("Settings", "note"));
        Assert.Null(ini.Get("General", "comment"));
        Assert.Null(ini.Get("Missing", "gameName"));
    }

    [Fact]
    public void PapyrusNormalizationDropsCommentsWhitespaceAndCase()
    {
        const string Code = """
            ; line comment
            Int Property holdIndex Hidden ; trailing comment
                Int Function Get()
                    Return 3
                EndFunction
            EndProperty
            ;/ block
               comment /;
            {documentation}
            Function Call(Int a, \
                          Int b)
            """;

        Assert.Equal("intpropertyholdindexhiddenintfunctionget()return3endfunctionendpropertyfunctioncall(inta,intb)", PapyrusContract.Normalize(Code));
    }

    [Theory]
    [InlineData("BleakFallsBarrowLocation", new[] { "Bleak", "Falls", "Barrow", "Location" })]
    [InlineData("DMN_SkyshardWhiterun07", new[] { "DMN", "Skyshard", "Whiterun", "07" })]
    [InlineData("Fort Greymoor", new[] { "Fort", "Greymoor" })]
    public void IdentifiersSplitIntoWords(string identifier, string[] expected)
    {
        Assert.Equal(expected, PlaceNames.SplitWords(identifier));
    }

    [Fact]
    public void PlaceTokensDropNoiseAndShortWords()
    {
        Assert.Equal("Bleak Falls Barrow", PlaceNames.Humanize("BleakFallsBarrowLocation"));
        Assert.Equal(["Bleak", "Falls", "Barrow"], PlaceNames.Tokens("The Bleak Falls Barrow"));
        Assert.Equal(["Whiterun"], PlaceNames.Tokens("WhiterunHoldLocation"));
    }

    [Fact]
    public void RiddleMatchesPlaceWordsAndTheirInflections()
    {
        var matched = RiddleMatcher.MatchedTokens("Beneath the falls where the barrows sleep", ["Bleak Falls Barrow", "Riverwood"]);

        Assert.Equal(["falls", "barrow"], matched);
    }
}
