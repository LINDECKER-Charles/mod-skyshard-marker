# Contributing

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
dotnet test SkyshardsQuestMarkers.slnx
```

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
commit.

- Types: `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `style`, `build`, `ci`, `chore`, `revert`.
- Scopes: `env`, `dump`, `mapping`, `patch`, `scripts`, `verify`, `build`, `dist`, `deploy`, `package`, `readme`,
  `report`, `nexus`, `images`.
- Branches: `type/short-kebab-description`, created from `main`.

## Reporting a bug

Use the issue template and include:

- the output of `sqv <hold quest EditorID>` in the console;
- the Papyrus log lines containing `SkyshardsQM`.
