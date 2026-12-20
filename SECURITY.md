# Security policy

## Reporting a vulnerability

Report it privately through GitHub:
**[Report a vulnerability](https://github.com/LINDECKER-Charles/mod-skyshard-marker/security/advisories/new)**
(Security tab of the repository). Do not open a public issue, pull request or Nexus Mods post.

Include the version of the mod, the build (`esl` or `original`), what happened and how to reproduce it. **Never attach
`Skyshards.esp` or other mod or game files**: they belong to their authors. Describe them instead (file name, size,
SHA-256).

You will get an answer within 7 days. Please keep the issue private until a fixed version is published, or for 90
days after that answer, whichever comes first. You will be credited in the advisory unless you prefer otherwise.

## Scope

The mod runs no binary: it is a plugin (`.esp`) and three Papyrus scripts, executed by the game's own script engine.
Its sources ship in the archive.

In scope:

- The shipped scripts (`src/Papyrus/`) and plugin: for instance a script that does something other than filling the
  marker aliases of the Skyshards hold quests and showing its menu page, or a plugin that changes anything outside the
  9 hold quests and its 2 own quests.
- The patcher (`src/SkyshardsQuestMarkers/`): for instance a file written or deleted outside the repository (only
  `deploy`, in its own MO2 mod folder, may write there), or a crash, hang or runaway allocation on a crafted plugin.
- The archives and the pipeline that builds them (`.github/workflows/`, `release/`): anything that could ship a
  tampered file.

Out of scope: Skyrim, Skyshards, Skyshards - Tweaks and ESLed, SkyUI and other mods (report to their authors), and bugs
that are not security issues (use the [issue template](https://github.com/LINDECKER-Charles/mod-skyshard-marker/issues/new/choose)).

## Supported versions

Only the [latest release](https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/latest) gets fixes. There
are no backports.

## Verify a release

Each release comes with `SHA256SUMS.txt` and a signed
[build provenance attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations)
(SLSA) for each archive, proving it was built by this repository's workflow from the tagged commit. Download the
archives and `SHA256SUMS.txt` into one folder, then:

```sh
sha256sum -c SHA256SUMS.txt
gh attestation verify SkyshardsQuestMarkers-<version>-esl.zip -R LINDECKER-Charles/mod-skyshard-marker
gh attestation verify SkyshardsQuestMarkers-<version>-original.zip -R LINDECKER-Charles/mod-skyshard-marker
```

`gh` is the [GitHub CLI](https://cli.github.com/). The attestation applies to any byte-identical copy of the archive,
including the one on Nexus Mods, which is uploaded from the GitHub release. Archives of CI runs that are not releases
carry no attestation.

## How the repository protects itself

- **Dependencies**: Dependabot weekly updates for NuGet packages and GitHub Actions (`.github/dependabot.yml`).
- **Code**: CodeQL analyses the C# code, the Nexus publisher (Python) and the workflows, weekly and on changes.
- **Pipeline**: release tags (`v*`) are immutable (repository ruleset) and `main` takes no force-push and cannot be deleted
  (ruleset). The Nexus Mods API key is a secret of the `nexus-mods` environment (restricted to `main`), used only by the
  Nexus workflow, which stays off unless the `NEXUS_PUBLISH` repository variable is `true`; the tool needs no secret and the repository holds none.
- **Reproducible archives**: the archives are built from the committed `dist/` with fixed timestamps, so the same
  files give the same archive.
