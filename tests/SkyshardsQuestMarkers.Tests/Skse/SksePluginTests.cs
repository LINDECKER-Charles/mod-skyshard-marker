using System.Text;
using SkyshardsQuestMarkers.Skse;

namespace SkyshardsQuestMarkers.Tests.Skse;

/// <summary>A build ships the DLL of the current sources: the published one while it is up to date, else the one just built.</summary>
public sealed class SksePluginTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sqm-skse-{Guid.NewGuid():N}");
    private readonly Workspace _workspace;
    private readonly string _dist;

    public SksePluginTests()
    {
        _workspace = new Workspace(_root);
        _dist = Path.Combine(_root, "dist", "esl");
        Write("src/QuestText/core/Texts.cpp", "core");
        Write("src/QuestText/plugin/Main.cpp", "plugin");
        Write("src/QuestText/CMakeLists.txt", "build");
        Write("src/QuestText/vcpkg.json", "{}");
    }

    private string Digest => SksePluginSources.Of(_workspace).Digest();

    private string Published => ModLayout.PathIn(_dist, ModLayout.SksePluginPath);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("src/QuestText/core/Texts.cpp")]
    [InlineData("src/QuestText/plugin/Main.cpp")]
    [InlineData("src/QuestText/CMakeLists.txt")]
    [InlineData("src/QuestText/vcpkg.json")]
    [InlineData("src/QuestText/core/Added.h")]
    public void TheDigestFollowsEverySourceOfTheDll(string source)
    {
        var before = Digest;

        Write(source, "changed");

        Assert.NotEqual(before, Digest);
    }

    [Fact]
    public void TheDigestIgnoresTheTests()
    {
        var before = Digest;

        Write("src/QuestText/tests/TextsTests.cpp", "tests");

        Assert.Equal(before, Digest);
    }

    [Fact]
    public void ReusesThePublishedDllWhileItsSourcesAreTheCurrentOnes()
    {
        WriteDll(Published);
        WriteDll(_workspace.BuiltSksePlugin);

        Assert.Equal(Published, SksePlugin.Prepare(_workspace, [_dist], recompile: false).Path);
        Assert.Equal(_workspace.BuiltSksePlugin, SksePlugin.Prepare(_workspace, [_dist], recompile: true).Path);
    }

    [Fact]
    public void TakesTheDllJustBuiltWhenTheSourcesChanged()
    {
        WriteDll(Published);
        Write("src/QuestText/plugin/Main.cpp", "changed");
        WriteDll(_workspace.BuiltSksePlugin);

        Assert.Equal(_workspace.BuiltSksePlugin, SksePlugin.Prepare(_workspace, [_dist], recompile: false).Path);
    }

    [Fact]
    public void RefusesToShipADllOfOtherSources()
    {
        WriteDll(Published);
        WriteDll(_workspace.BuiltSksePlugin);
        Write("src/QuestText/plugin/Main.cpp", "changed");

        var error = Assert.Throws<PatcherException>(() => SksePlugin.Prepare(_workspace, [_dist], recompile: false));

        Assert.Contains(SksePlugin.BuildScript, error.Message, StringComparison.Ordinal);
    }

    private void WriteDll(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"MZ sources {Digest}", Encoding.ASCII);
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
