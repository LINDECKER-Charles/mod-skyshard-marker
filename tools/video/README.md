# Presentation film

Source of the 80-second film that presents the mod. Everything in it comes from the installed game and from Skyshards:
the land, buildings and trees are the game's distant terrain (LOD) rendered in Blender, the crystal is the mesh of
Skyshards, the markers, compass and lettering come from the interface files, and every sound and all the music from the
game's archives or from Skyshards. No picture is a capture of the game: the film says so on screen.

Nothing extracted, rendered or rebuilt from the game is versioned, the fonts included: it all stays under `work/video/`,
which git ignores. Only this code is.

## Build

Needs the installed game (read only), the clone of Skyshards in `work/skyrim-se-skyshards`, Python with NumPy, Pillow and
fontTools, FFmpeg, Blender 5.3 and HyperFrames (`avt` below is the launcher of the local AI Video Toolkit).

1. Extract the game files with `tools/visuals/GameAssets` into `work/video/assets` (terrain, objects and trees of the
   distant land, sky, landscape and water textures) and `work/video/audio-src` (music and sounds).
2. `python -I tools/video/prep.py`: heights, colours, buildings, rocks, trees and textures, ready for Blender.
3. `python -I tools/video/art.py`: interface pieces, and the game's fonts as local TTF files.
4. `python -I tools/video/soundtrack.py`: the mix, at -14 LUFS.
5. `avt blender --background --python-exit-code 1 --python tools/video/blender/render.py -- SHOT` for each shot of
   `blender/shots.py`. A run stops when Skyrim starts and goes on where it was when launched again.
6. `python -I tools/video/build_film.py en --clips`, then `avt hyperframes render` in `work/video/film-en`
   (`fr` for the French version, whose riddles, menu label and notification stay in English like in the mod).

## Files

| File | Role |
|---|---|
| `skylod.py` | Readers of the distant objects (`.bto`) and trees (`.btt`) of Skyrim SE |
| `blender/scene.py`, `shots.py`, `flight.py` | Constants, shots (light, camera paths), and where each Skyshard is on each frame |
| `blender/world.py`, `nodes.py`, `render.py` | The world of the game in Blender, shader helpers, renderer |
| `film/` | Texts in both languages, page, timeline, and the overlay that follows the camera |

The film is cut on the music: a bar of the main theme lasts 1.8 s. `START` in `blender/shots.py` holds the second at which
each shot begins, for the overlay; the clips have the same times in `film/index.html`, with the texts, and the sounds have
theirs in `soundtrack.py`. Move the three together.
