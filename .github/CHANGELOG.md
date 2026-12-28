# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.2.0] - 2026-12-28

### Added

- Optional Quest Text beta for MO2. Keep the titles, objectives and journal entries embedded in your active Skyshards.esp across all nine hold quests. The marker patch still works on its own in English.
- To enable it, close MO2 and copy the plugins folder from fomod/QuestText in the ZIP next to ModOrganizer.exe. Launch Skyrim or SKSE through MO2. The companion follows translation changes on the next launch.
- Both builds include a guide in Spanish, English and French and a manual Python command for other managers. Separate translation plugins, external string tables, MCM text and notifications are outside this beta.

## [1.1.2] - 2026-12-25

### Fixed

- The installer names HexAnti as the author of the mod. In the game, only the version shown on the MCM page changes.

## [1.1.1] - 2026-12-20

### Fixed

- The MCM page "Skyshards Quest Markers" could stay blank for tens of seconds before showing its options. It now opens at once: it reads values computed outside the menu, and shows "Checking..." for those not computed yet, during the first seconds after a load.

### Changed

- "Show quest markers" now applies when you close the menu. Turning the markers back on shows the "N quest markers restored." notification.

## [1.1.0] - 2026-12-20

### Added

- MCM option "Show quest markers", on by default, to turn the markers of this mod off and on. The choice is saved with the game. Off: the markers leave the running hold quests at once, and the hold quests that start later within about 2 seconds. On: the markers of the Skyshards still to find come back at once, without reloading. Without SkyUI, the markers stay on as in 1.0.0.
- FOMOD installer in both archives (MO2, Vortex): the mod banner and a single "Thanks" option, ticked and locked. The installed files are unchanged.

### Changed

- Visuals: the Skyshard, rendered from Skyshards' own model, now headlines the cover, the banner, the map legend and the diagram; new mod logo (`docs/images/logo.png`).
- While the markers are off, "Refresh quest markers" is disabled and reads "Off", and loading a save restores no marker.

## [1.0.0] - 2026-12-20

### Added

- Quest markers (map and compass) on the 108 objectives of the 9 Skyshards hold quests: one forced, optional reference alias and one objective target per Skyshard.
- Automatic marker sync when a save is loaded, so the patch works on existing saves.
- Optional SkyUI MCM page "Skyshards Quest Markers": refresh markers on demand, quest system, per-hold status.
- Two builds: one for "Skyshards - Tweaks and ESLed", one for the original Skyshards 1.6.0.
- Warning on load, markers left off, when the installed build does not match the `Skyshards.esp` of the load order.
- ESL-flagged plugin with header 1.70 (works on 1.5.97 and 1.6+).

[1.2.0]: https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/tag/v1.2.0
[1.1.2]: https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/tag/v1.1.2
[1.1.1]: https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/tag/v1.1.1
[1.1.0]: https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/tag/v1.1.0
[1.0.0]: https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases/tag/v1.0.0
