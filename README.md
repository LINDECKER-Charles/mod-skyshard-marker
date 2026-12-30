<p align="center"><img src="docs/images/banner.png" alt="Skyshards Quest Markers: quest markers for every Skyshard, on the map and the compass" width="100%"></p>

# <img src="docs/images/logo.png" alt="" width="48" align="top"> Skyshards Quest Markers

**English** | [Français](README.fr.md)

[![CI](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/ci.yml/badge.svg)](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/ci.yml)
[![CodeQL](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/codeql.yml/badge.svg)](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/codeql.yml)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)

A patch for [Skyshards](https://www.nexusmods.com/skyrimspecialedition/mods/60748) by Deadmano, for Skyrim
Special Edition. It adds a quest marker, on the map and on the compass, to each of the 108 riddle objectives of the
Skyshards hold quests: track a hold's quest and the Skyshards left in that hold show up. The riddles are unchanged,
and Skyshards still drives the quests.

Download the build that matches your Skyshards from
[Nexus Mods](https://www.nexusmods.com/skyrimspecialedition/mods/204115) or the
[releases](https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases): the two main builds use the same archive layout.

## Features

- 108 quest markers, one per Skyshard, across the 9 holds.
- A marker disappears as soon as its Skyshard is absorbed.
- Riddle texts and Skyshards' own logic untouched.
- Works on a save in progress: the hold quests already running get their markers a few seconds after loading.
- Optional SkyUI menu page: a switch to show or hide the markers, a manual refresh and the status of each hold.
- Quest titles, riddles and journal entries in the language of your Skyshards, with SKSE: nothing to set up.
- The markers work without SKSE (the quest texts are then in English).
- ESL-flagged plugin with a 1.70 header: Skyrim SE 1.5.97 and 1.6.x / AE.

## Which file do I need?

Both builds ship a plugin with the same name, `SkyshardsQuestMarkers.esp`. Install exactly one.

| Your Skyshards setup | File |
|---|---|
| Skyshards 1.6.0 with [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (its ESL patch) | `SkyshardsQuestMarkers-<version>-esl.zip` |
| Skyshards 1.6.0 alone | `SkyshardsQuestMarkers-<version>-original.zip` |

The two `Skyshards.esp` files have different FormIDs, so each build only works with its own. A build installed over
the other `Skyshards.esp` stays inactive and says so on load: *"Skyshards Quest Markers: this file is for
&lt;build&gt;. Install the file that matches your Skyshards."* Replace it with the right one before you keep
playing.

## Requirements

- Skyrim Special Edition or Anniversary Edition, 1.5.97 or 1.6.x.
- Skyshards 1.6.0, plus Skyshards - Tweaks and ESLed for the `esl` build.
- Skyshards' **Full** quest system, its default. The Lite system, a single global quest, is not supported.
- Optional, for the quest texts of a translated Skyshards: [SKSE64](https://skse.silverlock.org/) and
  [Address Library for SKSE Plugins](https://www.nexusmods.com/skyrimspecialedition/mods/32444), both for your version
  of the game. With an English Skyshards, they change nothing.
- Optional: [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604), for the menu page.

## Installation

1. Install the archive with your mod manager (MO2, Vortex) or extract it into `Data`. MO2 and Vortex open a small
   installer with the mod banner and a single *Thanks* option, ticked and locked: there is nothing to choose, just
   confirm. Nothing from its `fomod/` folder ends up in the mod folder.
2. Enable `SkyshardsQuestMarkers.esp` and load it **after** `Skyshards.esp`, its master. LOOT sorts it that way.

## When do markers appear?

Skyshards starts the quest of a hold, *Skyshards in Skyrim: &lt;Hold&gt;*, when you absorb the **first** Skyshard of
that hold. Every riddle of the hold is then shown, and every Skyshard left in it gets a marker. Before that, the hold
has no quest and no marker: the Skyshard beacons remain the way to find the first one.

Like any quest marker, they show for the quests you track: open the Journal and track the hold's quest.

## Existing saves

The engine fills quest aliases only when a quest starts, so a hold quest that was already running when you installed
the patch has no markers at first. The patch fixes that on its own: about 5 seconds after a save loads, it fills
the missing markers of the running hold quests and shows *"Skyshards Quest Markers: N quest markers restored."*
There is nothing to do, and no need to switch the quest system to Lite and back in the Skyshards Configurator book.

With SkyUI, the menu page **Skyshards Quest Markers** shows the same thing and more:

| Entry | Content |
|---|---|
| Show quest markers | On by default. Applied when you close the menu. Off: the markers leave the started hold quests, and a hold quest that starts later loses its markers within about 2 seconds. On: the markers of the Skyshards still to find come back, no reload needed, with the *"N quest markers restored."* notification. Saved with your game. Without SkyUI the markers are always on. |
| Refresh quest markers | Restores the missing markers now. Its value reads *Up to date*, *N missing* or *Wrong file*, or *Checking...* during the first seconds after a load or after turning the markers back on; greyed out (*Off*) while the markers are turned off, and loading a save then restores no marker. |
| Quest system | *Full* or *Lite*, read from Skyshards. |
| Built for, Version | The Skyshards file this build targets, and the version of the patch. |
| Hold quests | Each hold: *Not started*, *N to find*, *Completed*, or *Not tracked* (stopped by the Lite system); *Checking...* during the first seconds after a load. |

## Compatibility

- **Mods that move Skyshards** (Skyshards - Tweaks - Patches, Orc Stronghold and Winterhold Restored patches...):
  compatible. A marker follows the Skyshard reference, not a position.
- **Skyshards Randomized**: expected to be compatible. A removed Skyshard is a completed objective, so it gets no
  marker. Not tested in game.
- **Translations of Skyshards**. With SKSE and Address Library, the hold quests keep the titles, riddles and journal
  entries of your Skyshards, whatever its language, or of a translation plugin loaded between Skyshards and this patch.
  Nothing to set up: the mod reads them each time the game starts. Use the build that matches your Skyshards. Without
  SKSE, these texts are in English. The menu page and the notifications are always in English.
- **Other plugins editing the 9 hold quests** (`DMN_SkyshardsSkyrim<Hold>`): conflict, the last one loaded wins.

## Limitations

- Full quest system only.
- No marker in a hold whose quest has not started yet.
- Quest texts of a translation whose strings are in separate `.STRINGS` files (a *localized* plugin) are not read: they
  stay in English.
- The compass shows at most 16 quest markers at once, an engine limit; the map shows all of them. Whiterun alone
  (17 Skyshards left when its quest starts), or several holds tracked together, can go over it: track one hold at a
  time.
- As with any mod that has scripts, uninstalling mid-playthrough is not recommended: no damage is known, but script
  data stays in the save.

## Troubleshooting

If a hold shows no marker, check in order:

1. The hold's quest is tracked in the Journal.
2. *Show quest markers* is on in the menu page. Removed SkyUI after turning the markers off? Open the console and
   type `setpqv SkyshardsQM_SyncQuest MarkersHidden 0`: the markers come back within a few seconds, or at the next
   save load.
3. A Skyshard of that hold has been absorbed (otherwise its quest has not started).
4. Skyshards uses its Full quest system (Configurator book, or the menu page).
5. The installed build matches your `Skyshards.esp`: a wrong build shows a notification on load.
6. `SkyshardsQuestMarkers.esp` is enabled and loaded after `Skyshards.esp`.
7. In the console, `sqv DMN_SkyshardsSkyrim<Hold>`, with `<Hold>` among `Eastmarch`, `Falkreath`, `Haafingar`,
   `Hjaalmarch`, `ThePale`, `TheReach`, `TheRift`, `Whiterun` and `Winterhold`: the aliases named after the
   Skyshards (`DMN_SkyshardWhiterun01`...) are filled for every Skyshard left.

Report issues with the [issue template](https://github.com/LINDECKER-Charles/mod-skyshard-marker/issues/new/choose),
including that `sqv` output and the lines of your Papyrus log that contain `SkyshardsQM`.

## How it works

<p align="center"><img src="docs/images/how-it-works.png" alt="Each riddle objective gets a target pointing at a forced reference alias on its Skyshard; absorbing the Skyshard completes the objective and removes the marker." width="100%"></p>

The plugin overrides the 9 hold quests. For each Skyshard it adds a reference alias forced on the Skyshard
(*Specific Reference*, flagged *Optional* so that an alias that cannot be filled never blocks the quest) and a
target, on the objective whose riddle describes it, pointing at that alias. Nothing else in these quests changes:
the existing aliases, stages and objective texts are kept as is.

Two small quests come with it: `SkyshardsQM_SyncQuest`, in vanilla Papyrus, fills the aliases of the hold quests
already running after an install or a load; `SkyshardsQM_ConfigQuest` holds the SkyUI menu page and stays inert
without SkyUI. Their sources ship in the archive (`Source/Scripts`) and live in [`src/Papyrus`](src/Papyrus).

Which objective goes with which Skyshard comes from Skyshards itself: each hold has a helper quest whose aliases
hold its Skyshards, and Skyshards' Papyrus code completes objective 10 × (N + 1) of the hold quest when the Skyshard
of alias N is absorbed. Each pair is then cross-checked against the geography (the Skyshard must lie in the quest's
hold, and the riddle must match the nearest named place), with a strict 108-to-108 match and the expected count per
hold: see [`docs/original/mapping.csv`](docs/original/mapping.csv).

<p align="center"><img src="docs/images/skyshards-map.png" alt="Map of the 108 Skyshard positions, colored by hold" width="80%"></p>

## Building from source

<p align="center"><img src="docs/images/pipeline.png" alt="Patcher pipeline: env, dump, map, build, verify, then deploy or package" width="100%"></p>

The plugin is generated, never edited by hand: a C# console app built on [Mutagen](https://github.com/Mutagen-Modding/Mutagen)
reads `Skyshards.esp`, maps the objectives, writes the patch, verifies it, and only then publishes it.

Requirements: Windows, the .NET SDK pinned by [`global.json`](global.json), Skyrim SE and a Mod Organizer 2 instance
with Skyshards installed (detected automatically). Compiling the Papyrus scripts also needs the Creation Kit, but
only after a change to `src/Papyrus`: see [CONTRIBUTING.md](.github/CONTRIBUTING.md#scripts).

```sh
dotnet run --project src/SkyshardsQuestMarkers -- build     # generate, verify and publish dist/<variant>/
dotnet run --project src/SkyshardsQuestMarkers -- verify    # re-verify the published builds, write nothing
dotnet run --project src/SkyshardsQuestMarkers -- deploy    # copy the verified build into its own MO2 mod folder
dotnet run --project src/SkyshardsQuestMarkers -- package   # reproducible release zips in work/release/ (re-verified)
dotnet test --solution SkyshardsQuestMarkers.slnx                      # unit tests, no game data needed
```

Building needs the game and MO2, so it is a maintainer task done locally: `dist/` is committed, and CI builds and tests
the code, then packages the committed `dist/` into the release archives (`package --from-dist`, checked against the
committed `docs/<variant>/verification.md`). A release happens when a new version reaches
`main` with a dated changelog section: see [Releases](.github/CONTRIBUTING.md#releases) and
[`docs/TECHNICAL.md`](docs/TECHNICAL.md#build-and-release-chain). To check a download, see
[SECURITY.md](SECURITY.md#verify-a-release).

- `build --base <Skyshards.esp>` builds for another `Skyshards.esp`, a translation for instance. Unless that file
  is one of the Nexus releases, the outputs go to `work/custom/` and `dist/` is left alone.
- Every build is checked before it reaches `dist/`: a raw read of the plugin and a Mutagen read-back, a diff against
  the original quest records, alias IDs, ANAM, targets, the added quests and the shipped scripts. The results are in
  `docs/<variant>/verification.md`.
- The patcher only reads outside the repository. `deploy` is the only exception: it writes into its own MO2 mod
  folder, and never enables the mod.

Every verb and option is described in [CONTRIBUTING.md](.github/CONTRIBUTING.md).

| Path | Content |
|---|---|
| `src/SkyshardsQuestMarkers/` | the patcher (C#, Mutagen) |
| `src/Papyrus/` | sources of the shipped scripts |
| `tests/SkyshardsQuestMarkers.Tests/` | unit tests (xUnit) |
| `data/riddle-review.csv` | manual review of the riddles, an input of the mapping |
| `docs/<variant>/` | mapping, mapping checks and verification report of each build |
| `dist/<variant>/` | the verified mod folder of each build |
| `docs/images/`, `tools/visuals/` | visuals and their generator, `build.py`, which renders them from the installed game and the Skyshard model of Skyshards ([credits](docs/images/CREDITS.md)) |
| `docs/nexus/` | Nexus page, files, permissions and publication checklist |
| `docs/TECHNICAL.md` | how the patch works, for contributors ([français](docs/TECHNICAL.fr.md)) |
| `docs/REPORT.md` | production report: environment, decisions, verification results (in French) |
| `release/` | Nexus publisher (Python, standard library only) |
| `.github/` | CI, issue and pull request templates, [contributing guide](.github/CONTRIBUTING.md), [changelog](.github/CHANGELOG.md) |

## Credits and license

- **Deadmano**: [Skyshards](https://www.nexusmods.com/skyrimspecialedition/mods/60748), the mod this patch is built
  for ([sources](https://github.com/Deadmano/skyrim-se-skyshards), GPL-3.0-or-later).
- **WhereDeadAngelsLie**: [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820),
  the ESL-flagged `Skyshards.esp` the `esl` build targets.
- **SkyUI team**: the MCM API.

Report a security issue privately: see [SECURITY.md](SECURITY.md).

Skyshards Quest Markers is free software under the [GNU General Public License v3.0 or later](LICENSE). The plugin
carries Skyshards' hold-quest records, riddles included, which remain Deadmano's work.
