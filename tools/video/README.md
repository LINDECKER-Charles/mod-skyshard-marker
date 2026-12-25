# Presentation film

Source of the 50-second film that presents the mod. It shows the real outdoor cells of the game: every object, rock,
tree and building with its full model, at the place, rotation and scale the plugins give it, on the painted landscape,
with the game's grass. Farther away, the game's own distant land takes over. The Skyshards stand where `Skyshards.esp`
puts them. Markers, compass and lettering come from the interface files, every sound and all the music from the game's
archives or from Skyshards. It is rendered in Blender, not captured in the game: the film says so on screen.

Nothing extracted, rendered or rebuilt from the game is versioned, the fonts included: it all stays under `work/video/`,
which git ignores. Only this code is.

## Build

Needs the installed game (read only), the clone of Skyshards in `work/skyrim-se-skyshards`, the .NET SDK, Python with
NumPy, Pillow and fontTools, PyNifly and texconv (Skyrim AI Toolkit), FFmpeg, Blender 5.3 and HyperFrames (`avt` below is
the launcher of the local AI Video Toolkit).

1. Extract the game files with `tools/visuals/GameAssets` into `work/video/assets` (terrain, objects and trees of the
   distant land, sky, landscape and water textures) and `work/video/audio-src` (music and sounds).
2. `dotnet run -c Release --project tools/video/GameWorld -- GAME_DATA SKYSHARDS_ESP work/video/world`: the references
   of the outdoor cells, their base objects and the landscape, read from the plugins. It asks for the SDK of the
   repository's `global.json`; with another one, build a copy of the folder under `work/` next to a `global.json` of its own.
3. `python tools/video/meshes.py models`: the models those cells use, extracted and converted. The textures follow at the
   first render of each shot.
4. `python -I tools/video/prep.py`, then `art.py` and `soundtrack.py`: distant land, interface pieces, mix at -16 LUFS.
5. `python tools/video/make.py`: every frame of the shots of `blender/shots.py` in Blender, then the film in English and in
   French, in `work/video/out`. Stopped, it goes on where it was; it gives way to Skyrim while the game runs. After a
   change to a shot, delete its folder in `work/video/frames` first: the frames already there are kept. `--draft` makes
   a rough film first, in a few minutes. `--sound` mixes the soundtrack again and puts it on the finished films, without
   rendering a picture.

## Checks before the long render

(`render.py` below is `avt blender --background --python-exit-code 1 --python tools/video/blender/render.py`.)

- `python tools/video/support.py` casts rays through the foot of each Skyshard onto the models and the land: distance to
  what it stands on, in the middle and all around.
- `render.py -- SHOT --clearance` prints the distance from the camera to the nearest surface along the path, and what
  hides the Skyshard.
- `render.py -- SHOT --frames 30,90 --scale 0.5 --samples 16 --out look` makes a few test frames, and
  `build_film.py en --layout` a version of the film with those stills, to check titles and markers.

## Files

| File | Role |
|---|---|
| `GameWorld/`, `gameworld.py` | Export of the outdoor cells from the plugins (Mutagen), and its readers |
| `meshes.py`, `skylod.py` | Full models and their textures; distant objects (`.bto`) and trees (`.btt`) |
| `blender/cells.py`, `grass.py` | The cells around the camera: objects, landscape, falling water, grass |
| `blender/world.py`, `nodes.py`, `render.py` | Sky, water, distant land and crystals, shader helpers, renderer |
| `blender/scene.py`, `shots.py`, `flight.py` | Constants, shots (light, camera paths), and where each Skyshard is on each frame |
| `make.py`, `processes.py`, `build_film.py` | The long render from start to end; the programs it gives way to; encoding of the clips and assembly of the page |
| `film/` | Titles in both languages, page, and the overlay of markers and compass that follows the camera |

The music is a single piece, "Secunda", laid so that its melody comes in with the last place, and fading away under the
end card. `film/timing.json` holds the length, the cuts and the cues that the shots, the page, the overlay and the sounds
share.
