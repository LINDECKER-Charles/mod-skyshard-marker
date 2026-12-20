# Visuals

One command renders the images of `docs/images/` from the installed Skyrim Special Edition: five visuals and five
illustrations of the game's interface (`illustration-*.png`):

    python -I tools/visuals/build.py                  # game folder from work/environment.json (game.path)
    python -I tools/visuals/build.py --game "F:\SteamLibrary\steamapps\common\Skyrim Special Edition"
    python -I tools/visuals/build.py --skip-extract   # reuse work/game-assets/

`-I` because the scripts parse files read from the game.

Needs: the game (read-only), the .NET SDK of `global.json`, Python 3.13 with Pillow and numpy. No network.

| Image | Size | Used by |
|---|---|---|
| `banner` | 1280x400 | README header |
| `nexus-cover` | 1920x1080 | Nexus main image |
| `skyshards-map` | 1600x1200 | README, Nexus gallery |
| `how-it-works` | 1600x900 | README, Nexus gallery |
| `pipeline` | 1600x500 | README |
| `illustration-map-whiterun` | 1920x1080 | Nexus gallery |
| `illustration-notification` | 1280x190 | Nexus gallery |
| `illustration-compass` | 1240x230 | Nexus gallery |
| `illustration-journal` | 1920x1080 | Nexus gallery |
| `illustration-mcm` | 1600x900 | Nexus gallery |

## Steps

1. **`GameAssets/`** (C# + Mutagen, built with the solution, never needs the game to compile) reads the game,
   read-only, into the gitignored `work/game-assets/`:
   - `extract`: copies the vanilla archive files (`Skyrim - *.bsa`) matching the pinned patterns of
     `game.ARCHIVE_PATTERNS`, keeping their archive paths;
   - `world`: from `Skyrim.esm`, the Tamriel landscape heights (`heights.f32`, float32, 32 samples per cell, north
     row first) and `world.json` (grid bounds, water level of each cell, named map markers of Tamriel and the
     walled-city worldspaces). It checks that neighbouring cells share their edge heights.
   - `list [REGEX]`: archive and path of the matching files, to explore.
2. **`render.py`** composes the five visuals; `game.py` turns the extracted files into images (terrain map, glyphs,
   parchment, fonts); `swf.py` reads the Scaleform interface movies (shapes, sprites, fonts) and rasterizes their
   vector shapes. Run alone: `python -I tools/visuals/render.py [ASSETS_DIR]`.
3. **`illustrations.py`** renders the five illustrations (below); `plugin.py` reads the quest texts of
   `dist/original/SkyshardsQuestMarkers.esp`. Run alone: `python -I tools/visuals/illustrations.py [ASSETS_DIR]`.

## What comes from the game

- **Map**: colour from the terrain LOD textures (`tamriel.16.*` for the province, `tamriel.8.*` for the banner's zoom),
  relief shaded from the `Skyrim.esm` heightmap, water wherever the ground lies below its cell's water level.
- **Quest marker**: the `QuestTargetMarker` vector shape of `interface/map.swf`, as the world map draws it; tinted by
  hold on the map (the black outline is kept). Hold capitals: the `<Capital>CapitolMarker` emblems of the same movie,
  at the positions of the game's map markers.
- **Text**: the interface and book typefaces of `interface/fonts_en.swf` (Futura Condensed, Futura Condensed Light,
  SkyrimBooks_Gaelic, SkyrimBooks_Handwritten_Bold), rasterized from their glyph outlines. A character missing from a
  font is an error; the arrows `→` and `↔` are drawn shapes added to the Futura faces.
- **Interface of the illustrations**: `interface/hudmenu.swf` (compass, HUD messages), `interface/quest_journal.swf`
  (journal), `interface/map.swf` (bottom bar), `interface/translate_english.txt` (menu labels); see *Illustrations*.
- **Trim**: the HUD's quest-notification glow line (`interface/exported/hudmenu_i2e2.dds`) and the note parchment
  (`textures/clutter/books/largenote01.dds`).

## Illustrations

**They are illustrations, not screenshots**, and say so: `illustrations.save`, their only writer, names them
`illustration-*.png` and stamps "Illustration rendered from the game files — not an in-game screenshot" in a corner.
They stand in for the in-game captures until those are taken (`docs/nexus/screenshots.md`). No 3D scene is simulated:
no landscape behind the HUD, no before/after pair of an absorption.

Interface pieces are the vector shapes of the game's Scaleform movies, placed where the movie places them on its
1280x720 stage, then scaled; text fields keep the font (`$EverywhereMediumFont` = Futura Condensed, per
`fontconfig.txt`), size, colour and letter spacing of the movie. What a menu fills in at run time (lists, labels,
positions of the compass markers) is laid out here.

- **Scenario**, shared by all five (`illustrations.SCENARIO`, consistency checked at each run): the patch is installed
  on a save where the Whiterun quest is tracked with one Skyshard absorbed (objective 160, "Wishes to one day become a
  horse whisperer."), the Falkreath quest runs untracked with 4 of 10 absorbed, Haafingar is completed and the other
  holds have not started. Hence 17 markers on the map, "17 to find" and "6 to find" in the MCM, and 17 + 6 = 23
  markers restored on load.
- **`map-whiterun`**: top view of Whiterun hold (terrain as in the visuals; the game's map is a tilted 3D view with
  clouds), the 17 `QuestTargetMarker` of `map.swf`, the Whiterun emblem, the bottom bar of `map.swf` (shape 687) with
  the labels of three of its buttons (`$Local Map`, `$Journal`, `$Current Location`, from `translate_english.txt`).
  Key icons and the date are left out.
- **`notification`**: the HUD message of `SkyshardsQM_Sync.Refresh`, in the text field of the HUD messages
  (`hudmenu.swf`, `MessageText`: 24 px, white, spacing 0.8). The HUD draws no line under these messages: none is added.
- **`compass`**: `hudmenu.swf` compass: `CompassFrame` (shape 494), the letter strip of `DirectionRect` (shape 511)
  cut to `CompassMask_mc`, and the `Quest` frame of `Compass Marker`. Heading and marker positions are computed from
  the absorbed Skyshard towards the remaining ones (turned towards the nearest, as little as needed for up to 4
  markers apart from each other and from the letters: 3 in view). All markers have the same
  size; the game may scale or fade them.
- **`journal`**: Quests page of `quest_journal.swf`: frame (shape 698), tabs (`$QUESTS`, `$GENERAL STATS`, `$SYSTEM`,
  selection arrows), divider, `OBJECTIVES` header, title endpieces (frame of the side-quest type), objective bullet
  (`Active`; the absorbed riddle, `Completed`, is below the rows in view) and scrollbar. Quest name and log entry
  come from the plugin, riddles from `mapping.csv`. The order of the objectives and of the quest list is decided by
  the engine; here, objective index order, the tracked quest selected. Long names are shrunk to their field, long
  riddles wrap.
- **`mcm`**: the page of `SkyshardsQM_Config` with the strings of the script, drawn plainly with the game's fonts and
  the HUD glow line under the title. The look of a SkyUI menu belongs to SkyUI: **no SkyUI file is read or drawn**.

No logo (Skyrim, The Elder Scrolls, Bethesda) is extracted or drawn: `startmenu.swf` and `titles.swf` are not read.
Credits and licensing: [`docs/images/CREDITS.md`](../../docs/images/CREDITS.md).

## Checks

`render.py` stops before drawing if the projection is wrong: every Skyshard's `cell_or_worldspace` must be the Tamriel
cell of its coordinates, and the Skyshards must stand on the heightmap (median of `z` minus the ground height between
-200 and 600 units; it is about 160).

`illustrations.py` stops if the scenario contradicts itself (markers on the map against the tracked quest's "to find"),
if a string it shows is not found verbatim in its Papyrus source, if `Holds.cs` and `mapping.csv` disagree on the
holds, or if a map marker falls off the view.

## Reproducibility

Byte-deterministic: two runs on the same game files with the same Pillow and numpy produce identical PNGs,
illustrations included (last run: Python 3.13, Pillow 13.0.0, numpy 2.5.5, Skyrim SE 1.7.104). `render.py` and
`illustrations.py` print the SHA-256 of each PNG.
