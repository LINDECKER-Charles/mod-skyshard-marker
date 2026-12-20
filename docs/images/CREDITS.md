# Image credits

The images of this folder (five visuals and five `illustration-*.png`) are rendered by
[`tools/visuals/`](../../tools/visuals/README.md) from the files of an installed copy of **The Elder Scrolls V: Skyrim
Special Edition**, read on the maintainer's machine, and from this repository: the Skyshard positions and riddles of
[`docs/original/mapping.csv`](../original/mapping.csv), the quest texts of `dist/original/SkyshardsQuestMarkers.esp`
and the strings of the Papyrus scripts (`src/Papyrus/`).

**The `illustration-*.png` are illustrations, not screenshots.** Each one says so in a corner ("Illustration rendered
from the game files — not an in-game screenshot"). They show the game's interface pieces laid out by hand around one
scenario; they prove nothing about the mod's behaviour in game, which is still to be tested and captured
([`docs/nexus/screenshots.md`](../nexus/screenshots.md)).

No file of the game is in this repository, not even in extracted or converted form: the generator copies what it needs
into the gitignored `work/game-assets/` and only the rendered PNGs are versioned. The mod archives contain none of
these images.

| File | Size | Content |
|---|---|---|
| `banner.png` | 1280x400 | terrain around Whiterun hold, quest markers of the Skyshards there, title in the HUD typeface, HUD glow line |
| `nexus-cover.png` | 1920x1080 | terrain of the whole province with the 108 quest markers, title, HUD glow line |
| `skyshards-map.png` | 1600x1200 | terrain of the province, the 108 quest markers tinted by hold, hold-capital emblems, legend |
| `how-it-works.png` | 1600x900 | diagram on note parchment, book and HUD typefaces, the quest marker |
| `pipeline.png` | 1600x500 | diagram on note parchment, book and HUD typefaces |
| `illustration-map-whiterun.png` | 1920x1080 | top view of Whiterun hold, the 17 quest markers of the scenario, the Whiterun emblem, the world map's bottom bar |
| `illustration-notification.png` | 1280x190 | the patch's restore notification in the HUD message field |
| `illustration-compass.png` | 1240x230 | the HUD compass with three quest markers |
| `illustration-journal.png` | 1920x1080 | the journal's Quests page: the Whiterun hold quest, its log entry and riddles |
| `illustration-mcm.png` | 1600x900 | the patch's MCM page, drawn plainly (no SkyUI art) |

## Skyrim Special Edition (ZeniMax Media / Bethesda Softworks)

Rendered from the user's own game files, never redistributed as files:

| Game file (archive path) | Used for |
|---|---|
| `Skyrim.esm`: landscape heights (`LAND`/`VHGT`) and water levels of the Tamriel worldspace | relief shading, coastlines, rivers and lakes |
| `Skyrim.esm`: map markers of Tamriel and the walled-city worldspaces | positions and names of the nine hold capitals |
| `textures/terrain/tamriel/tamriel.16.*.dds`, `tamriel.8.*.dds` (`Skyrim - Textures*.bsa`) | terrain colour (LOD textures) |
| `interface/map.swf` (`Skyrim - Interface.bsa`): `QuestTargetMarker`, `<Capital>CapitolMarker` | the quest marker, drawn from its vector shape; the hold-capital emblems |
| `interface/exported/hudmenu_i2e2.dds` | glow line under the titles (quest notifications of the HUD), also under the title of `illustration-mcm` |
| `textures/clutter/books/largenote01.dds` | parchment of the diagrams |
| `interface/fonts_en.swf`: glyph outlines of Futura Condensed, Futura Condensed Light, SkyrimBooks_Gaelic, SkyrimBooks_Handwritten_Bold | all the text |
| `interface/map.swf`: bottom bar (shape 687) | bottom bar of `illustration-map-whiterun` |
| `interface/hudmenu.swf`: `CompassFrame`, `DirectionRect` letter strip, `Compass Marker` (frame `Quest`); text field of the HUD messages (font, size, colour, spacing) | `illustration-compass`, `illustration-notification` |
| `interface/quest_journal.swf`: journal frame, tabs and their arrows, divider, objectives header, title endpieces, objective bullets, tracked-quest icon, scrollbar; text fields (font, size, colour, spacing) | `illustration-journal` |
| `interface/translate_english.txt` | menu labels (`QUESTS`, `GENERAL STATS`, `SYSTEM`, `OBJECTIVES`, `Local Map`, `Journal`, `Current Location`) |

Skyrim, The Elder Scrolls and Bethesda are trademarks of ZeniMax Media Inc. and its affiliates. This project is not
affiliated with them; no Skyrim, The Elder Scrolls or Bethesda logo appears in any image.

**Typefaces.** Futura Condensed and Futura Condensed Light are third-party typefaces embedded in the game's interface;
the SkyrimBooks faces ship with the game. The text is rasterized from the glyph outlines found in the game's
`fonts_en.swf`; no font file, outline or glyph data is stored in this repository.

**Drawn here, not taken from the game.** The arrow glyphs (the game's Futura has none), the boxes and arrows of the
diagrams, the dark panels, gradients and vignettes, the hold colours, and the layout. In the illustrations: the neutral
backgrounds, the placement of what the menus fill in at run time (quest list, objectives, compass heading and markers,
button labels), and the whole MCM panel.

**No SkyUI file.** The MCM page is provided by SkyUI in game; its art belongs to SkyUI and is not used: no file of
SkyUI is read, extracted or drawn. `illustration-mcm.png` is a plain panel in the game's typefaces showing the options
and labels of the patch's own script (`SkyshardsQM_Config.psc`).

## Skyshards data (Deadmano)

The Skyshard positions plotted on the map and banner, the riddles quoted in `how-it-works.png` and
`illustration-journal.png`, and the quest name and log entry of the journal (Skyshards' quest records, carried by the
patch) come from
[Skyshards](https://www.nexusmods.com/skyrimspecialedition/mods/60748) by Deadmano (GPL-3.0-or-later, sources at
https://github.com/Deadmano/skyrim-se-skyshards). No artwork of Skyshards is used.

## Colours

The hold palette is derived from the **Okabe-Ito** colour-blind-safe palette (Masataka Okabe and Kei Ito), a public
palette not covered by any license.

## License

The generator (`tools/visuals/`) is under the repository's [GPL-3.0-or-later license](../../LICENSE), like the rest of
it. The PNGs are **not** under GPL-3.0-or-later as a whole: they reproduce Skyrim Special Edition content, which
belongs to ZeniMax Media / Bethesda Softworks and is shown here as mod-page material. Only this repository's additions
(layout, texts, drawn elements, hold colours) are under GPL-3.0-or-later.
