using System.ComponentModel;
using System.Diagnostics;
using SkyshardsQuestMarkers.Game;

namespace SkyshardsQuestMarkers.Papyrus;

/// <param name="Directory">Folder holding one normalized <c>.pex</c> per shipped script.</param>
/// <param name="Origin">How they were obtained, for the log.</param>
internal sealed record CompiledScripts(string Directory, string Origin)
{
    public string PathOf(ShippedScript script) => Path.Combine(Directory, script.CompiledFileName);
}

/// <summary>
/// Provides the compiled scripts of a build. The Creation Kit compiler is not deterministic: its string table comes
/// out in a different order on each run, so two compilations of the same sources differ byte-wise. The scripts of a
/// published mod folder whose sources are byte-identical to <c>src/Papyrus</c> are therefore reused, and a rebuild
/// changes nothing. Otherwise, or on request, <c>src/Papyrus</c> is compiled with the compiler found in the game
/// folder and each file is normalized (<see cref="PexFile.Normalize"/>).
/// </summary>
internal static class ScriptCompiler
{
    private static readonly TimeSpan CompileTimeout = TimeSpan.FromMinutes(2);

    /// <param name="publishedModDirectories">Mod folders of earlier builds, candidates for reuse.</param>
    /// <param name="recompile">Compile even when a published folder holds scripts built from the current sources.</param>
    public static CompiledScripts Prepare(Workspace workspace, GameInstallation game, IEnumerable<string> publishedModDirectories, bool recompile)
    {
        var output = Path.Combine(workspace.PapyrusWorkDirectory, "pex");
        if (!recompile && publishedModDirectories.FirstOrDefault(d => HasScriptsBuiltFrom(workspace, d)) is { } reusable)
        {
            Directories.Recreate(output);
            foreach (var script in PatchScripts.All)
            {
                File.Copy(ModLayout.PathIn(reusable, ModLayout.CompiledScript(script)), Path.Combine(output, script.CompiledFileName));
            }

            return new CompiledScripts(output, $"repris de {Path.GetRelativePath(workspace.RepoRoot, reusable)}, compilés depuis les sources actuelles (--recompile pour recompiler)");
        }

        var problems = new List<string>();
        var compiler = Path.Combine(game.GamePath, "Papyrus Compiler", "PapyrusCompiler.exe");
        if (!File.Exists(compiler))
        {
            problems.Add($"{compiler} absent (Creation Kit non installé)");
        }

        var vanilla = PapyrusImports.EnsureVanilla(workspace, game, problems);
        var skyUi = PapyrusImports.EnsureSkyUi(workspace, problems);
        if (problems.Count > 0)
        {
            throw PatcherException.WithDetails(
                recompile
                    ? "Recompilation des scripts Papyrus impossible :"
                    : "Scripts Papyrus à compiler (aucun dossier publié ne contient de scripts compilés depuis les sources actuelles), compilation impossible :",
                problems);
        }

        Compile(workspace, compiler, [workspace.PapyrusSourceDirectory, vanilla!, skyUi!], output);
        return new CompiledScripts(output, $"compilés depuis {Path.GetRelativePath(workspace.RepoRoot, workspace.PapyrusSourceDirectory)}");
    }

    /// <summary>True when the folder ships every compiled script next to sources identical to <c>src/Papyrus</c>.</summary>
    private static bool HasScriptsBuiltFrom(Workspace workspace, string modDirectory)
    {
        var sources = ScriptSources.Of(workspace);
        return PatchScripts.All.All(script =>
            File.Exists(ModLayout.PathIn(modDirectory, ModLayout.CompiledScript(script)))
            && File.Exists(ModLayout.PathIn(modDirectory, ModLayout.ShippedSource(script)))
            && File.ReadAllBytes(ModLayout.PathIn(modDirectory, ModLayout.ShippedSource(script)))
                .AsSpan()
                .SequenceEqual(ModLayout.CrlfText(sources.PathOf(script))));
    }

    private static void Compile(Workspace workspace, string compiler, IReadOnlyList<string> imports, string output)
    {
        var raw = Path.Combine(workspace.PapyrusWorkDirectory, "out");
        Directories.Recreate(raw);
        Directories.Recreate(output);

        var startInfo = new ProcessStartInfo(compiler)
        {
            WorkingDirectory = workspace.PapyrusWorkDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[]
        {
            workspace.PapyrusSourceDirectory,
            "-all",
            "-q",
            "-op",
            $"-f={PapyrusImports.FlagsFileName}",
            $"-i={string.Join(';', imports)}",
            $"-o={raw}",
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        var (exitCode, log) = Run(startInfo);
        var missing = PatchScripts.All.Where(s => !File.Exists(Path.Combine(raw, s.CompiledFileName))).ToList();
        if (exitCode != 0 || missing.Count > 0)
        {
            throw PatcherException.WithDetails(
                $"Compilation Papyrus en échec (code {exitCode}{(missing.Count > 0 ? $", manquants : {string.Join(", ", missing)}" : string.Empty)}) :",
                log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        foreach (var script in PatchScripts.All)
        {
            var bytes = File.ReadAllBytes(Path.Combine(raw, script.CompiledFileName));
            File.WriteAllBytes(Path.Combine(output, script.CompiledFileName), PexFile.Normalize(bytes, script.SourceFileName));
        }
    }

    private static (int ExitCode, string Log) Run(ProcessStartInfo startInfo)
    {
        try
        {
            using var process = Process.Start(startInfo) ?? throw new PatcherException($"{startInfo.FileName} n'a pas démarré.");
            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(CompileTimeout))
            {
                process.Kill(entireProcessTree: true);
                throw new PatcherException($"Compilation Papyrus interrompue après {CompileTimeout.TotalSeconds:0} s.");
            }

            return (process.ExitCode, standardOutput.GetAwaiter().GetResult() + standardError.GetAwaiter().GetResult());
        }
        catch (Win32Exception ex)
        {
            throw new PatcherException($"{startInfo.FileName} impossible à lancer : {ex.Message}", ex);
        }
    }
}
