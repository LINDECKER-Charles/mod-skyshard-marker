# Permissions and credits (proposal)

**Review before use.** This is a draft for the author to check; it is not legal advice. Do not upload anything to Nexus before both upstream authors have answered (see `outreach.md`). The GitHub repository is public since 2026-12-20 by the maintainer's decision, ESL build included: if an author declines, remove the files concerned from the repository before any Nexus upload.

## Context

- Skyshards (Deadmano): Nexus upload elsewhere not allowed; modification and asset use need his permission; Donation Points need permission. His GitHub repository, including the plugin and scripts, is GPL-3.0-or-later.
- Skyshards - Tweaks and ESLed (WhereDeadAngelsLie): modification and asset use need permission; mods using its assets may not earn Donation Points; credits Deadmano.
- This patch contains overrides of their hold-quest records (including riddle text) and, for the ESL file, is built against the ESLed plugin. Hence the permission requests, and no Donation Points.
- The page art no longer uses Deadmano's cover art. The images of `docs/images/` (Nexus main image, banner, map, diagrams) are rendered by `tools/visuals/` from the user's own installation of Skyrim Special Edition: terrain heightmap and LOD textures, world-map and HUD glyphs, a note parchment texture and the interface typefaces, plus the Skyshard positions of `mapping.csv` (Deadmano's GPL data). They show Skyrim game content, as mod screenshots do; no Skyrim, The Elder Scrolls or Bethesda logo appears. Neither the repository nor the mod archives contain any game file: only the rendered PNGs are versioned (see `docs/images/CREDITS.md`).

## Proposed Nexus settings

- Upload permission (others uploading my files): not allowed without permission.
- Modification (others modifying my files): allowed. Conditions: the GPL-3.0-or-later license of this mod's own work applies, and the credits below must be kept.
- Conversion to other games: not allowed without permission.
- Asset use in other mods: allowed for this mod's own scripts and tooling under GPL-3.0-or-later; the Skyshards and Tweaks and ESLed records are not mine to license.
- Asset use in mods that earn Donation Points: not allowed.
- Donation Points: disabled (opted out).
- Tools/resources and "mod uses assets from other authors": yes, declare Skyshards (records) and Skyshards - Tweaks and ESLed.

## Author notes (paste into the permissions notes field)

```
Skyshards Quest Markers - (c) LINDECKER Charles, GPL-3.0-or-later for its own scripts and tooling. Source: https://github.com/LINDECKER-Charles/mod-skyshard-marker

This patch overrides the hold quests of Skyshards by Deadmano (GPL-3.0-or-later source on GitHub) and, for the ESL file, is built against Skyshards - Tweaks and ESLed by WhereDeadAngelsLie. Their content remains theirs and is used with their permission ({{PERMISSION_STATUS_DEADMANO}}, {{PERMISSION_STATUS_WDAL}}). No assets, meshes or scripts of theirs are included in the files. The images of this page are rendered from Skyrim Special Edition's own files (terrain, map glyphs, fonts) and the Skyshard positions.

Donation Points are disabled for this mod.

If you build on this work: keep the credits to Deadmano and WhereDeadAngelsLie, keep the license of the files you reuse, and do not upload this mod elsewhere without my permission.
```

## Credits section

- Deadmano: Skyshards
- WhereDeadAngelsLie: Skyshards - Tweaks and ESLed
- SkyUI team: MCM API
