using System.Diagnostics;
using System.Globalization;
using Mutagen.Bethesda.Plugins;
using SkyshardsQuestMarkers.Deployment;
using SkyshardsQuestMarkers.Exploration;
using SkyshardsQuestMarkers.Mapping;
using SkyshardsQuestMarkers.Packaging;
using SkyshardsQuestMarkers.Papyrus;
using SkyshardsQuestMarkers.Patching;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Setup;
using SkyshardsQuestMarkers.Skse;
using SkyshardsQuestMarkers.Skyshards;
using SkyshardsQuestMarkers.Verification;

namespace SkyshardsQuestMarkers.Cli;

/// <summary>Raw values of the options shared by every verb.</summary>
/// <param name="BasePath"><c>Skyshards.esp</c> to patch instead of the MO2 providers (<c>--base</c>).</param>
/// <param name="Header">HEDR version policy (<c>--header</c>), parsed by <see cref="HeaderVersionOption"/>.</param>
internal sealed record CliArguments(string? Mo2Ini, string? Profile, string? BasePath, string? Header);

/// <summary>
/// Implementation of the CLI verbs. Each verb re-resolves the environment so runs are reproducible, then works on
/// every base to patch: the Nexus release of each variant found among the MO2 providers plus the MO2 winner, or the
/// <c>--base</c> file alone.
/// </summary>
internal sealed class Commands(Workspace workspace, CliArguments arguments)
{
    private readonly HeaderVersionOption _header = HeaderVersionOption.Parse(arguments.Header);

    public static int Run(CliArguments arguments, Func<Commands, int> verb)
    {
        try
        {
            return verb(new Commands(Workspace.Locate(), arguments));
        }
        catch (PatcherException ex)
        {
            Log.Error(ex.Message);
            return 1;
        }
    }

    /// <summary>Step 0: detect MO2 / profile / game, stage every Skyshards.esp into work/, fetch the Papyrus sources.</summary>
    public int Env()
    {
        Prepare(verbose: true);
        return 0;
    }

    /// <summary>Step 2: dump quests and Skyshard references of every base.</summary>
    public int Dump()
    {
        var prepared = Prepare(verbose: false);
        foreach (var target in prepared.Bases)
        {
            Log.Step($"Exploration du plugin ({target.Label}, lecture seule)");
            using var context = Open(target, prepared);
            PluginDumper.Dump(context, target.Paths.DumpDirectory);
        }

        return 0;
    }

    /// <summary>Step 3: maps every hold quest objective to its Skyshard ref; writes mapping.csv and its controls per base.</summary>
    public int Map()
    {
        var prepared = Prepare(verbose: false);
        var inputs = LoadMappingInputs(prepared);
        foreach (var target in prepared.Bases)
        {
            using var context = Open(target, prepared);
            BuildMapping(target, context, inputs, persist: true);
        }

        return 0;
    }

    /// <summary>
    /// Steps 4 and 5, per base: generates the mod folder (plugin, SKSE plugin and scripts) from the mapping into work/, verifies it,
    /// then publishes it to dist/ and the report to docs/. A failed verification leaves both untouched.
    /// </summary>
    /// <param name="recompile">Compile the scripts, and take the DLL of the build script, even when dist/ holds files built from the current sources.</param>
    public int Build(bool recompile)
    {
        var prepared = Prepare(verbose: false);
        var inputs = LoadMappingInputs(prepared);
        var sksePlugin = PrepareSksePlugin(recompile);
        var scripts = CompileScripts(prepared, recompile);
        foreach (var target in prepared.Bases)
        {
            BuildPatch(prepared, inputs, sksePlugin, scripts, target);
        }

        return 0;
    }

    /// <summary>Step 5 alone: re-verifies every published patch whose base is available; writes nothing.</summary>
    public int Verify()
    {
        var prepared = Prepare(verbose: false);
        var published = prepared.Bases.Where(b => File.Exists(b.Paths.PatchPath)).ToList();
        foreach (var target in prepared.Bases.Except(published))
        {
            Log.Warn($"{Relative(target.Paths.PatchPath)} absent : patch jamais construit pour cette base (commande build).");
        }

        var unverifiable = SkyshardsVariant.All
            .Where(v => !prepared.Bases.Any(b => b.Variant == v && b.IsReleaseBase))
            .Select(workspace.For)
            .Where(p => File.Exists(p.PatchPath));
        foreach (var paths in unverifiable)
        {
            Log.Warn($"{Relative(paths.PatchPath)} non revérifié : release « {paths.Variant.BaseModName} » absente de MO2 (la fournir avec --base).");
        }

        if (published.Count == 0)
        {
            throw new PatcherException("Aucun patch publié à revérifier : lancer d'abord la commande build.");
        }

        var inputs = LoadMappingInputs(prepared);
        foreach (var target in published)
        {
            VerifyPublished(prepared, inputs, target);
        }

        return 0;
    }

    /// <summary>
    /// Step 6: re-verifies the mod folder built for the Skyshards.esp MO2 loads, then copies exactly the verified files
    /// into its MO2 mod folder. The mod is not enabled: the remaining manual actions are listed.
    /// </summary>
    public int Deploy()
    {
        if (arguments.BasePath is not null)
        {
            throw new PatcherException("--base ne s'applique pas à deploy : le dépôt suit le Skyshards.esp chargé par MO2.");
        }

        var prepared = Prepare(verbose: false);
        var target = prepared.Bases.Single(b => b.Plugin.IsWinner);
        if (!File.Exists(target.Paths.PatchPath))
        {
            throw new PatcherException($"{Relative(target.Paths.PatchPath)} absent : lancer d'abord la commande build.");
        }

        var report = VerifyPublished(prepared, LoadMappingInputs(prepared), target);

        Log.Step($"Dépôt dans MO2 ({target.Label})");
        var result = Mo2Deployer.Deploy(target.Paths.DistDirectory, report.Files, prepared.Environment.Instance.ModsDirectory);
        Log.Ok(result.Outcome switch
        {
            DeploymentOutcome.Created => $"Dossier de mod créé : {result.ModDirectory} ({string.Join(", ", result.WrittenFiles)})",
            DeploymentOutcome.Updated => $"{result.ModDirectory} : {string.Join(", ", result.WrittenFiles)} remplacé(s), rien d'autre n'est modifié",
            DeploymentOutcome.Unchanged => $"{result.ModDirectory} déjà à jour : rien n'est écrit",
            _ => throw new UnreachableException(),
        });

        var profile = prepared.Environment.Profile;
        var pending = ActivationCheck.PendingActions(profile, PatchSettings.ModName, Workspace.PatchFileName, ResolvedEnvironment.SkyshardsPluginName);
        if (pending.Count == 0)
        {
            Log.Ok($"« {PatchSettings.ModName} » activé dans le profil « {profile.Name} », {Workspace.PatchFileName} chargé après {ResolvedEnvironment.SkyshardsPluginName}");
            return 0;
        }

        Log.Info($"À faire dans MO2, profil « {profile.Name} » (le patcher n'écrit ni modlist.txt ni plugins.txt) :");
        foreach (var action in pending)
        {
            Log.Info($"   - {action}");
        }

        return 0;
    }

    /// <summary>
    /// Release archives: re-verifies the mod folder of every Nexus release found among the MO2 providers, then zips
    /// exactly the verified files into work/release/ with their SHA-256 in SHA256SUMS.txt. With
    /// <paramref name="fromDist"/>, archives every committed dist/ folder into artifacts/ instead, without MO2 nor the
    /// game (see <see cref="ReleasePackager.CommittedFiles"/>). Nothing is written unless every folder passes.
    /// </summary>
    public int Package(bool fromDist)
    {
        if (arguments.BasePath is not null)
        {
            throw new PatcherException("--base ne s'applique pas à package : les archives ne contiennent que les patchs des releases Nexus.");
        }

        if (fromDist)
        {
            Log.Step("Dossiers dist/ commités (sans revérification contre les masters)");
            var committed = SkyshardsVariant.All.Select(v => (v, CommittedFiles(workspace.For(v)))).ToList();
            WriteArchives(workspace.ArtifactsDirectory, committed);
            return 0;
        }

        var prepared = Prepare(verbose: false);
        var releases = prepared.Bases.Where(b => b.IsReleaseBase).ToList();
        foreach (var variant in SkyshardsVariant.All.Where(v => releases.All(b => b.Variant != v)))
        {
            Log.Warn($"Pas d'archive {ReleasePackager.ArchiveFileName(variant)} : release « {variant.BaseModName} » absente de MO2.");
        }

        var unbuilt = releases.Where(b => !File.Exists(b.Paths.PatchPath)).Select(b => Relative(b.Paths.PatchPath)).ToList();
        if (unbuilt.Count > 0)
        {
            throw new PatcherException($"{string.Join(", ", unbuilt)} absent : lancer d'abord la commande build.");
        }

        if (releases.Count == 0)
        {
            throw new PatcherException("Aucune release Nexus de Skyshards.esp parmi les mods MO2 : rien à archiver.");
        }

        var inputs = LoadMappingInputs(prepared);
        var verified = releases.Select(target => (target.Variant, VerifyPublished(prepared, inputs, target).Files)).ToList();
        WriteArchives(workspace.ReleaseDirectory, verified);
        return 0;
    }

    private IReadOnlyList<ShippedFile> CommittedFiles(VariantPaths paths)
    {
        var files = ReleasePackager.CommittedFiles(paths);
        Log.Ok($"{Relative(paths.DistDirectory)} : {files.Count} fichiers, octets et résultat de {Relative(paths.VerificationReport)}, "
            + $"version {PatchSettings.Version}, HEDR {HeaderVersionOption.Classic.ToString("0.00", CultureInfo.InvariantCulture)}, ESL, masters, marqueurs de {Relative(paths.MappingCsv)}");
        return files;
    }

    /// <summary>Recreates <paramref name="releaseDirectory"/> with one archive per variant and SHA256SUMS.txt.</summary>
    private void WriteArchives(string releaseDirectory, IReadOnlyList<(SkyshardsVariant Variant, IReadOnlyList<ShippedFile> Files)> folders)
    {
        Log.Step("Archives de release");
        Directories.Recreate(releaseDirectory);
        var archives = new List<(string FileName, string Sha256)>();
        foreach (var (variant, files) in folders)
        {
            var fileName = ReleasePackager.ArchiveFileName(variant);
            var sha256 = ReleasePackager.Write(workspace.For(variant).DistDirectory, files, variant, workspace.BannerPath, Path.Combine(releaseDirectory, fileName));
            archives.Add((fileName, sha256));
            Log.Ok($"{fileName} ({files.Count} fichiers + installeur FOMOD, SHA-256 {sha256})");
        }

        var checksums = ReleasePackager.WriteChecksums(releaseDirectory, archives);
        Log.Ok($"-> {Relative(releaseDirectory)} ({string.Join(", ", archives.Select(a => a.FileName))}, {Path.GetFileName(checksums)})");
    }

    /// <summary>Provides the shipped SKSE plugin once per run: every base ships the same DLL.</summary>
    private SksePlugin PrepareSksePlugin(bool recompile)
    {
        Log.Step("Plugin SKSE");
        var plugin = SksePlugin.Prepare(workspace, SkyshardsVariant.All.Select(v => workspace.For(v).DistDirectory), recompile);
        Log.Ok($"{SksePlugin.FileName} : {plugin.Origin}");
        return plugin;
    }

    /// <summary>Provides the shipped scripts once per run: every base ships the same files.</summary>
    private CompiledScripts CompileScripts(PreparedEnvironment prepared, bool recompile)
    {
        Log.Step("Scripts Papyrus");
        var compiled = ScriptCompiler.Prepare(workspace, prepared.Environment.Game, SkyshardsVariant.All.Select(v => workspace.For(v).DistDirectory), recompile);
        Log.Ok($"{string.Join(", ", PatchScripts.All)} : {compiled.Origin}");
        return compiled;
    }

    private void BuildPatch(PreparedEnvironment prepared, MappingInputs inputs, SksePlugin sksePlugin, CompiledScripts scripts, SkyshardsBase target)
    {
        using var context = Open(target, prepared);
        var mapping = BuildMapping(target, context, inputs, persist: true);
        var paths = target.Paths;

        Log.Step($"Génération du patch ({target.Label})");
        var settings = SettingsFor(prepared, target, context);
        var patch = PatchBuilder.Build(context.Skyshards, mapping.Entries, settings);
        Directories.Recreate(paths.StagingDirectory);
        PatchWriter.Write(patch, paths.StagedPatchPath);
        ModLayout.AddSksePlugin(paths.StagingDirectory, sksePlugin, SksePluginSources.Of(workspace));
        ModLayout.AddScripts(paths.StagingDirectory, scripts, ScriptSources.Of(workspace));
        Log.Info($"Masters        : {string.Join(", ", settings.Masters)}");
        Log.Info($"Header         : {settings.HeaderVersion.ToString("0.00", CultureInfo.InvariantCulture)}, flag ESL");
        Log.Ok($"{patch.Quests.Count - PatchQuests.Added.Count} quêtes overridées, {mapping.Entries.Count} alias et targets ajoutés, "
            + $"quêtes {string.Join(", ", PatchQuests.Added.Select(q => q.EditorId))} -> {Relative(paths.StagingDirectory)}");

        var report = VerifyModFolder(paths.StagingDirectory, target, settings, mapping.Entries);
        if (!report.Passed)
        {
            WriteReport(paths.StagedReportPath, paths.StagingDirectory, report, prepared, target, settings);
            throw PatcherException.WithDetails(
                $"Vérification en échec : {Relative(paths.DistDirectory)} n'est pas mis à jour (rapport : {Relative(paths.StagedReportPath)}).",
                report.Failures);
        }

        ModLayout.Publish(paths.StagingDirectory, paths.DistDirectory);
        WriteReport(paths.VerificationReport, paths.DistDirectory, report, prepared, target, settings);
        Log.Ok($"Publié -> {Relative(paths.DistDirectory)} ({report.Files.Count} fichiers, plugin SHA-256 {report.Plugin!.Sha256})");
        Log.Ok($"Rapport -> {Relative(paths.VerificationReport)}");
    }

    private PatchSettings SettingsFor(PreparedEnvironment prepared, SkyshardsBase target, PluginContext context) =>
        PatchSettings.For(context.Skyshards, target.Variant, _header.Resolve(prepared.Environment.Game));

    /// <summary>Verifies a published mod folder against its base, from scratch; throws on failure, writes nothing.</summary>
    private VerificationReport VerifyPublished(PreparedEnvironment prepared, MappingInputs inputs, SkyshardsBase target)
    {
        using var context = Open(target, prepared);
        var mapping = BuildMapping(target, context, inputs, persist: false);
        var modDirectory = target.Paths.DistDirectory;
        var report = VerifyModFolder(modDirectory, target, SettingsFor(prepared, target, context), mapping.Entries);
        if (!report.Passed)
        {
            throw PatcherException.WithDetails($"Vérification de {Relative(modDirectory)} en échec :", report.Failures);
        }

        Log.Ok($"{Relative(modDirectory)} conforme ({report.Files.Count} fichiers, plugin SHA-256 {report.Plugin!.Sha256})");
        return report;
    }

    private VerificationReport VerifyModFolder(string modDirectory, SkyshardsBase target, PatchSettings settings, IReadOnlyList<MappingEntry> mapping)
    {
        Log.Step($"Vérification de {Relative(modDirectory)}");
        var report = PatchVerifier.Verify(new VerificationInput(
            modDirectory,
            new ModPath(PluginContext.SkyshardsEsp, target.Plugin.StagedPath),
            settings,
            mapping,
            ScriptSources.Of(workspace),
            SksePluginSources.Of(workspace)));
        var width = report.Checks.Max(c => c.Name.Length);
        foreach (var check in report.Checks)
        {
            if (check.Passed)
            {
                Log.Ok($"{check.Name.PadRight(width)} : {check.Detail}");
            }
            else
            {
                Log.Warn($"{check.Name.PadRight(width)} : ÉCHEC, {check.Failures.Count} anomalie(s)");
            }
        }

        return report;
    }

    private void WriteReport(string reportPath, string modDirectory, VerificationReport report, PreparedEnvironment prepared, SkyshardsBase target, PatchSettings settings) =>
        VerificationReportWriter.Write(
            reportPath,
            report,
            new ReportContext(
                Relative(modDirectory).Replace('\\', '/'),
                target.Plugin.Sha256,
                target.IsReleaseBase,
                _header.Describe(prepared.Environment.Game),
                settings));

    /// <summary>Checks shared by every base (no active override of the hold quests, Papyrus contract) and the riddle review.</summary>
    private MappingInputs LoadMappingInputs(PreparedEnvironment prepared)
    {
        Log.Step("Contrôles préalables au mapping");
        QuestOverrideGuard.EnsureNoActiveOverride(prepared.Environment.DependentPlugins);

        var papyrus = PapyrusContract.Verify(prepared.Sources);
        if (papyrus.Violations.Count > 0)
        {
            throw PatcherException.WithDetails("Les sources Papyrus ne respectent plus le contrat attendu :", papyrus.Violations);
        }

        if (papyrus.Verified)
        {
            Log.Ok($"Contrat Papyrus vérifié sur les sources @ {papyrus.Revision}");
        }
        else
        {
            Log.Warn("Sources Papyrus indisponibles : contrat non revérifié.");
        }

        return new MappingInputs(papyrus, RiddleReviews.Load(workspace.RiddleReviewCsv));
    }

    /// <param name="persist">Writes mapping.csv and its controls; off for read-only verbs.</param>
    private MappingResult BuildMapping(SkyshardsBase target, PluginContext context, MappingInputs inputs, bool persist)
    {
        Log.Step($"Mapping objectifs <-> Skyshards ({target.Label})");
        var geography = GeographyIndex.Build(context);
        Log.Info($"Géographie : {geography.CellCount} cellules de Tamriel, {geography.PlaceCount} marqueurs de carte");

        var paths = target.Paths;
        var result = SkyshardsMapper.Build(context, geography, inputs.Reviews, inputs.Papyrus);
        if (persist)
        {
            MappingWriter.WriteChecks(paths.MappingChecksCsv, result);
        }

        if (result.Errors.Count > 0)
        {
            throw PatcherException.WithDetails(persist ? $"Mapping invalide, {Relative(paths.MappingCsv)} non écrit :" : "Mapping invalide :", result.Errors);
        }

        if (persist)
        {
            MappingWriter.WriteMapping(paths.MappingCsv, result);
        }

        Log.Ok($"Bijection : {result.Entries.Count} objectifs <-> {result.Entries.Select(e => e.RefFormKey).Distinct().Count()} refs Skyshard");
        foreach (var hold in result.Entries.GroupBy(e => e.Hold))
        {
            Log.Ok($"{hold.Key.DisplayName,-11}: {hold.Count(),2} / {hold.Key.ExpectedSkyshards}");
        }

        Log.Info("Confiance : " + string.Join(", ", Enum.GetValues<Confidence>().Select(c => $"{MappingWriter.Label(c)} {result.Entries.Count(e => e.Confidence == c)}")));
        foreach (var entry in result.Entries.Where(e => e.Confidence != Confidence.Haute))
        {
            Log.Warn($"{entry.Hold.DisplayName} [{entry.ObjectiveIndex}] {entry.RefEditorId} : confiance {MappingWriter.Label(entry.Confidence)}"
                + $" (nom {MappingWriter.Label(entry.Checks.Naming)}, géo {MappingWriter.Label(entry.Checks.Geography)}, énigme {MappingWriter.Label(entry.Checks.Riddle)})");
        }

        if (persist)
        {
            Log.Info($"-> {Relative(paths.MappingCsv)}, {Relative(paths.MappingChecksCsv)}");
        }

        return result;
    }

    private PreparedEnvironment Prepare(bool verbose)
    {
        Log.Step("Environnement");
        var environment = EnvironmentResolver.Resolve(arguments.Mo2Ini, arguments.Profile);
        var staged = WorkspaceStager.Stage(workspace, environment);
        var sources = PapyrusSourcesFetcher.Ensure(workspace);
        WorkspaceStager.WriteSnapshot(workspace, environment, staged, sources);
        IReadOnlyList<SkyshardsBase> bases = arguments.BasePath is { } custom
            ? [SkyshardsBase.Of(workspace, WorkspaceStager.StageCustomBase(workspace, custom))]
            : SkyshardsBase.FromProviders(workspace, staged);

        var game = environment.Game;
        Log.Info($"Instance MO2   : {environment.Instance.IniPath}");
        Log.Info($"Profil         : {environment.Profile.Name}");
        Log.Info($"Jeu            : {game.GamePath} (SkyrimSE.exe {game.ExeVersion})");
        Log.Info($"Header         : {_header.Resolve(game).ToString("0.00", CultureInfo.InvariantCulture)} ({_header.Describe(game)})");
        foreach (var target in bases)
        {
            Log.Info($"Base {target.Variant.Id,-9} : « {target.Plugin.ProviderName} »{(target.Plugin.IsWinner ? " (gagnant)" : string.Empty)} -> {Relative(target.Plugin.StagedPath)}");
            if (!target.IsReleaseBase)
            {
                Log.Warn($"Base {target.Variant.Id} différente de la release « {target.Variant.BaseModName} » : patch valable pour ce fichier seulement, publié sous {Relative(target.Paths.OutputRoot)}.");
            }
        }

        if (verbose)
        {
            foreach (var plugin in staged.Where(p => bases.All(b => b.Plugin != p)))
            {
                Log.Info($"   ignoré      : « {plugin.ProviderName} » ({plugin.SourcePath}), ni gagnant ni release");
            }

            foreach (var mod in environment.RelatedMods)
            {
                Log.Info($"Mod lié        : {(mod.IsEnabled ? '+' : '-')}{mod.Name} v{mod.Version ?? "?"} (Nexus {mod.NexusModId ?? "?"}) [{string.Join(", ", mod.Plugins)}]");
            }

            Log.Info($"Dépendants     : {(environment.DependentPlugins.Count == 0 ? "aucun plugin n'a Skyshards.esp en master" : string.Join(", ", environment.DependentPlugins.Select(d => d.FileName)))}");
            Log.Info($"Snapshot       : {Relative(workspace.EnvironmentFile)}");
        }

        Log.Info(sources is null
            ? "Papyrus        : sources indisponibles"
            : $"Papyrus        : {Relative(sources.CloneDirectory)} ({sources.Repository} @ {sources.Revision})");

        if (!environment.SkyshardsPluginActive)
        {
            Log.Warn("Skyshards.esp n'est pas actif dans plugins.txt du profil.");
        }

        return new PreparedEnvironment(environment, bases, sources);
    }

    private static PluginContext Open(SkyshardsBase target, PreparedEnvironment prepared) =>
        PluginContext.Open(target.Plugin.StagedPath, prepared.Environment.Game.DataPath);

    private string Relative(string path) => Path.GetRelativePath(workspace.RepoRoot, path);

    /// <param name="Bases">Bases to patch, MO2 winner first when it is among them.</param>
    private sealed record PreparedEnvironment(ResolvedEnvironment Environment, IReadOnlyList<SkyshardsBase> Bases, PapyrusSources? Sources);

    private sealed record MappingInputs(PapyrusContractReport Papyrus, IReadOnlyDictionary<string, RiddleReview> Reviews);
}
