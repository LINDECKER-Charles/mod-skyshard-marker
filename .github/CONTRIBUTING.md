# Contributing

Issues and pull requests are welcome: bug reports, compatibility reports and ideas. Report a bug with the
[issue template](https://github.com/LINDECKER-Charles/mod-skyshard-marker/issues/new/choose). How the patch works is
described in [`docs/TECHNICAL.md`](../docs/TECHNICAL.md).

## Ground rules

- **No game file and no `Skyshards.esp`, ever.** Do not commit, attach or paste `Skyshards.esp`, Skyshards' compiled
  scripts, any other plugin or game file. They belong to their authors. The repository holds the patcher, the sources
  of the scripts, the generated patch (`dist/`) and its documentation; the patcher works on copies in the git-ignored
  `work/`.
- Tests need no game data, so CI never needs any: unit tests use synthetic plugins.
- The patch only adds aliases, targets and `ANAM` to the 9 hold quests, plus its own 2 quests (see
  [Safety rules](#safety-rules)).
- **Security issues are reported privately**, never in a public issue: see [SECURITY.md](../SECURITY.md).

## Prerequisites

- Windows.
- The .NET SDK pinned by `global.json` (10.0.403, `rollForward: latestFeature`).
- Unit tests need nothing else. The pipeline verbs additionally need:
  - a Skyrim Special Edition install;
  - a Mod Organizer 2 instance with Skyshards installed. The patcher detects the MO2 global instance, the active
    profile, the game and the `Skyshards.esp` providers; `--mo2-ini` and `--profile` override the detection;
  - Git, to clone the Skyshards Papyrus sources that the mapping step re-checks.
- Only to compile the Papyrus scripts (see [Scripts](#scripts)): the Creation Kit's compiler
  (`<game>\Papyrus Compiler\PapyrusCompiler.exe`) and the vanilla sources (`Data\Scripts.zip`, or its content
  already extracted to `Data\Source\Scripts`). The SkyUI SDK headers are downloaded at a pinned commit and checked
  by SHA-256.

## Tests

Unit tests use synthetic plugins and need no game data:

```
dotnet build SkyshardsQuestMarkers.slnx   # warnings are errors
dotnet test SkyshardsQuestMarkers.slnx
```

The Nexus publisher (`release/nexus`) needs Python 3.13 or newer and nothing else, no package to install:

```
python -m unittest discover --start-directory release/tests --top-level-directory .
python -m release.nexus check          # offline: validates release/nexus.json and the docs/nexus files
```

CI runs all of these on every push and pull request.

## Pipeline

```
dotnet run --project src/SkyshardsQuestMarkers -- <verb> [options]
```

| Verb | Effect |
|---|---|
| `env` | Detect the environment and stage copies of every `Skyshards.esp` in the git-ignored `work/`. |
| `dump` | Dump quests and Skyshard references to `work/dump/`. |
| `map` | Map every hold quest objective to its Skyshard: `docs/<variant>/mapping.csv`. |
| `build` | Generate, verify and publish every variant to `dist/<variant>/`, with `docs/<variant>/verification.md`. |
| `verify` | Re-verify the published variants. Writes nothing. |
| `deploy` | Copy the verified variant matching the MO2 winner into the MO2 mod folder "Skyshards Quest Markers". Never enables it. |
| `package` | Re-verify the variants, then write reproducible release zips and `SHA256SUMS.txt` to `work/release/`. |

Options:

- `--base <Skyshards.esp>`: build from a specific file (translation, other ESL-ification); the variant is detected
  from its ESL flag. A file that is not a Nexus release gets its outputs in `work/custom/`.
- `--header 1.70|1.71|auto`: plugin header version (default `1.70`, read by every runtime).
- `--recompile` (`build`): compile the Papyrus scripts even when `dist/` already holds scripts compiled from the
  current sources.

## Variants

| Variant | Target |
|---|---|
| `esl` | "Skyshards - Tweaks and ESLed" (Nexus 115820): compacted FormIDs, ESL flag. |
| `original` | Skyshards 1.6.0 (Nexus 60748). |

Both share the same mapping logic and the same scripts.

## Scripts

`src/Papyrus/` holds the sources of the shipped scripts. The Papyrus compiler does not produce the same bytes twice,
so `build` reuses the compiled scripts of `dist/` as long as the sources shipped there are identical to
`src/Papyrus/`: a rebuild changes nothing, and the Creation Kit is only needed after a change to the scripts, or with
`--recompile`. Compiled scripts are normalized (no date, user or machine name) before being shipped.

## Safety rules

- The patcher is read-only outside the repository. `deploy` is the only exception and only writes inside its own MO2
  mod folder; it never edits `modlist.txt` or `plugins.txt`.
- `Skyshards.esp` is never modified: the patcher works on copies in `work/`.
- The patch only adds aliases, targets and ANAM to the 9 hold quests, plus its own 2 quests. Objective texts and
  existing aliases are never changed.
- Nothing reaches `dist/` without passing every verification check.

## Code style

- Warnings are errors: `TreatWarningsAsErrors`, `AnalysisLevel latest-recommended`, `EnforceCodeStyleInBuild`.
- Central package management in `Directory.Packages.props`.

## Commits and branches

[Conventional Commits](https://www.conventionalcommits.org/): `type(scope): description`, one coherent change per
commit. The history is written in French, with the description in the infinitive, lower case, no final period, and a
subject of 72 characters at most; English is accepted from outside contributors.

- Types: `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `style`, `build`, `ci`, `chore`, `revert`.
- Scopes, by path:

| Path | Scope |
|---|---|
| `src/SkyshardsQuestMarkers/Mo2/`, `Game/`, `Setup/`, `Cli/` | `env` |
| `src/SkyshardsQuestMarkers/Exploration/`, `Csv.cs`, `Plugins/` (except `QuestOverrideGuard.cs`) | `dump` |
| `src/SkyshardsQuestMarkers/Mapping/`, `Skyshards/`, `Plugins/QuestOverrideGuard.cs`, `data/` | `mapping` |
| `src/SkyshardsQuestMarkers/Patching/` (except `PatchQuests.cs`) | `patch` |
| `src/Papyrus/`, `src/SkyshardsQuestMarkers/Papyrus/`, `Patching/PatchQuests.cs`, `ModLayout.cs`, `ShippedFile.cs` | `scripts` |
| `src/SkyshardsQuestMarkers/Verification/` | `verify` |
| `src/SkyshardsQuestMarkers/Deployment/` | `deploy` |
| `src/SkyshardsQuestMarkers/Packaging/` | `package` |
| `release/**` | `release` |
| `dist/`, `docs/esl/`, `docs/original/` | `build(dist)` |
| `README.md`, `README.fr.md` | `docs(readme)` |
| `docs/REPORT.md` | `docs(report)` |
| `docs/nexus/` | `docs(nexus)` |
| `docs/images/`, `tools/visuals/` | `docs(images)` |
| other docs (`docs/TECHNICAL*.md`, `SECURITY.md`, `.github/` files, issue and PR templates, `CHANGELOG.md`) | `docs` |
| `.github/workflows/`, `.github/dependabot.yml` | `ci`, no scope |
| build files at the root, `*.csproj`, `Program.cs`, `Workspace.cs`, shared helpers | `build`, or the scope of the verb concerned |

Tests take the scope of the code they test. A `CHANGELOG.md` entry goes in the commit that it documents.

- Branches: `type/short-kebab-description` (`feat/`, `fix/`, `docs/`, `refactor/`, `chore/`...), 2 to 5 words, created
  from `main`, one subject per branch, merged by pull request.

## Releases

The version has a single source: `PatchSettings.Version` in `src/SkyshardsQuestMarkers/Patching/PatchSettings.cs`.

1. **Locally** (needs the game and MO2): change the version if needed, then run `build` and `verify` to regenerate and
   verify `dist/esl/` and `dist/original/`, and commit them (`build(dist)`). CI has no `Skyshards.esp`, so this
   verification is done here only. Compiled scripts are reused unless `src/Papyrus` changed (see [Scripts](#scripts)).
2. In `.github/CHANGELOG.md`, give the version its section `## [X.Y.Z] - YYYY-MM-DD`. A section still marked
   `Unreleased` publishes nothing.
3. Merge to `main`. CI builds and tests, checks the Nexus publisher offline (`python -m release.nexus check`) and builds
   the archives from the committed `dist/`. When the version has no `v<version>` tag yet and a dated changelog section,
   it publishes the GitHub release: `SkyshardsQuestMarkers-<version>-esl.zip`,
   `SkyshardsQuestMarkers-<version>-original.zip`, `SHA256SUMS.txt` and a provenance attestation
   ([SECURITY.md](../SECURITY.md#verify-a-release)). Tags `v*` are immutable.
4. **Nexus**: `.github/workflows/nexus.yml` (environment `nexus-mods`, secret `NEXUS_API_KEY`) sends the two archives of
   the release to the two files declared in `release/nexus.json`, only when the repository variable `NEXUS_PUBLISH` is
   `true`. The first upload is manual: see [`docs/nexus/`](../docs/nexus/publication-checklist.md).

CodeQL (C#, Python, Actions) and Dependabot (NuGet, Actions) run weekly; Dependabot pull requests follow the `ci` or
`build` commit conventions above.

## Reporting a bug

Use the issue template and include:

- the output of `sqv <hold quest EditorID>` in the console;
- the Papyrus log lines containing `SkyshardsQM`.
