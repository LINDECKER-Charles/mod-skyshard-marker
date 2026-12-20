# Visuals

One command renders the five images of `docs/images/` from the installed Skyrim Special Edition:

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

## Steps

1. **`GameAssets/`** (C# + Mutagen, built with the solution, never needs the game to compile) reads the game,
   read-only, into the gitignored `work/game-assets/`:
   - `extract`: copies the vanilla archive files (`Skyrim - *.bsa`) matching the pinned patterns of
     `game.ARCHIVE_PATTERNS`, keeping their archive paths;
   - `world`: from `Skyrim.esm`, the Tamriel landscape heights (`heights.f32`, float32, 32 samples per cell, north
     row first) and `world.json` (grid bounds, water level of each cell, named map markers of Tamriel and the
     walled-city worldspaces). It checks that neighbouring cells share their edge heights.
   - `list [REGEX]`: archive and path of the matching files, to explore.
2. **`render.py`** composes the images; `game.py` turns the extracted files into images (terrain map, glyphs,
   parchment, fonts); `swf.py` reads the Scaleform interface movies (shapes, sprites, fonts) and rasterizes their
   vector shapes. Run alone: `python -I tools/visuals/render.py [ASSETS_DIR]`.

## What comes from the game

- **Map**: colour from the terrain LOD textures (`tamriel.16.*` for the province, `tamriel.8.*` for the banner's zoom),
  relief shaded from the `Skyrim.esm` heightmap, water wherever the ground lies below its cell's water level.
- **Quest marker**: the `QuestTargetMarker` vector shape of `interface/map.swf`, as the world map draws it; tinted by
  hold on the map (the black outline is kept). Hold capitals: the `<Capital>CapitolMarker` emblems of the same movie,
  at the positions of the game's map markers.
- **Text**: the interface and book typefaces of `interface/fonts_en.swf` (Futura Condensed, Futura Condensed Light,
  SkyrimBooks_Gaelic, SkyrimBooks_Handwritten_Bold), rasterized from their glyph outlines. A character missing from a
  font is an error; the arrows `→` and `↔` are drawn shapes added to the Futura faces.
- **Trim**: the HUD's quest-notification glow line (`interface/exported/hudmenu_i2e2.dds`) and the note parchment
  (`textures/clutter/books/largenote01.dds`).

No logo (Skyrim, The Elder Scrolls, Bethesda) is extracted or drawn: `startmenu.swf` and `titles.swf` are not read.
Credits and licensing: [`docs/images/CREDITS.md`](../../docs/images/CREDITS.md).

## Checks

`render.py` stops before drawing if the projection is wrong: every Skyshard's `cell_or_worldspace` must be the Tamriel
cell of its coordinates, and the Skyshards must stand on the heightmap (median of `z` minus the ground height between
-200 and 600 units; it is about 160).

## Reproducibility

Byte-deterministic: two runs on the same game files with the same Pillow and numpy produce identical PNGs (last run:
Python 3.13, Pillow 13.0.0, numpy 2.5.5, Skyrim SE 1.7.104). `render.py` prints the SHA-256 of each PNG.
