"""Assembles the HyperFrames project of the film in work/video/film-<language>/ from tools/video/film/ and the game assets.

    python -I tools/video/build_film.py [en|fr] [--clips [FOLDER] | --layout]

Before it: prep.py, art.py, soundtrack.py, and for --clips the frames of blender/render.py, which it encodes (from
work/video/frames, or from FOLDER there). --layout shows the test frames of each shot (render.py --out look) instead, each
at its time: enough to check the texts and the markers without the long render.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
WORK = ROOT / "work" / "video"
ASSETS = WORK / "film" / "assets"
sys.path.insert(0, str(HERE / "blender"))
import flight  # noqa: E402
from scene import FPS, SHARDS, SIZE, TIMING, key  # noqa: E402
from shots import CUES, FIRST, LADY, SHOTS, STABLES, SUMMIT  # noqa: E402

FFMPEG = next(Path.home().glob("AppData/Local/AIVideoToolkit/tools/ffmpeg-*/**/ffmpeg.exe"))
LOOK = "vignette=angle=PI/6.5,noise=alls=3:allf=t"  # lens fall-off, and grain against the banding of the skies
DAYLIGHT = "curves=all='0/0 0.12/0.06 0.32/0.31 0.60/0.70 1/1',eq=saturation=1.22"  # through the haze of the wide views
DAWN = "curves=all='0/0 0.10/0.055 0.30/0.29 0.60/0.67 1/1',eq=saturation=1.12"
GRADE = {name: DAWN if shot["mood"].get("glow_power") == 7.0 else DAYLIGHT for name, shot in SHOTS.items() if name != "summit"}


def encode(name, folder="frames"):
    """One clip per shot, near lossless; the shot's frames must be complete."""
    frames, clip = WORK / folder / name, ASSETS / "clips" / f"{name}.mp4"
    missing = [f for f in range(flight.length(SHOTS[name])) if not (frames / f"f{f:04}.png").exists()]
    if missing:
        raise SystemExit(f"{name}: {len(missing)} frames missing, from f{missing[0]:04}; run blender/render.py again")
    source = ["-framerate", str(FPS), "-i", frames / "f%04d.png", "-vf", ",".join(filter(None, ("scale=%d:%d" % SIZE, GRADE.get(name), LOOK)))]
    subprocess.run([FFMPEG, "-v", "error", "-y", *source, "-c:v", "libx264", "-preset", "medium", "-crf", "12", "-g", "15",
                    "-pix_fmt", "yuv420p", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709",
                    "-movflags", "+faststart", "-threads", "4", clip], check=True)
    return f"{name}: encoded"


def stills():
    """The <img> tags that stand for the clips in a layout build: a test frame stays until the next one."""
    tags, shown = [], []
    for i, c in enumerate(TIMING["clips"]):
        first, last = round(c["from"] * FPS), round((c["from"] + c["until"] - c["at"]) * FPS)
        frames = {int(p.stem[1:]): p for p in sorted((WORK / "look" / c["shot"]).glob("f*.png"))}
        if not frames:
            raise SystemExit(f"{c['shot']}: no test frame; run blender/render.py {c['shot']} --out look --frames ...")
        used = [f for f in frames if first <= f < last] or [min(frames, key=lambda f: abs(f - first))]
        at = [c["at"], *(round(c["at"] + (f - first) / FPS, 4) for f in used[1:]), c["until"]]
        for f, start, end in zip(used, at, at[1:]):
            name = f"{c['shot']}-{f:04}.png"
            shutil.copyfile(frames[f], ASSETS / "clips" / name)
            tags.append(f'      <img id="v{i}-{f}" class="clip" src="assets/clips/{name}" data-start="{start}"'
                        f' data-duration="{round(end - start, 4)}" data-track-index="0" />')
            shown.append(round(c["at"] + (f - first) / FPS + 0.01, 3))
    print("test frames are exact at:", ",".join(str(t) for t in shown if t > 0))
    return "\n".join(tags)


def clips():
    """The <video> tags of the page, in the order of timing.json."""
    return "\n".join(
        f'      <video id="v{i}" class="clip" src="assets/clips/{c["shot"]}.mp4" data-media-start="{c["from"]}" data-start="{c["at"]}"'
        f' data-duration="{round(c["until"] - c["at"], 4)}" data-track-index="0" muted playsinline></video>'
        for i, c in enumerate(TIMING["clips"]))


def film_data():
    index = {key(s): i for i, s in enumerate(SHARDS)}
    assert FIRST <= index.keys()
    target = key(STABLES)
    left = [k for k in index if k not in FIRST | {target}]
    away = {k: (SHARDS[i]["x"] - STABLES["x"]) ** 2 + (SHARDS[i]["y"] - STABLES["y"]) ** 2 for k, i in index.items()}
    left.sort(key=away.get)
    whiterun = [index[k] for k in left if k[0] == "Whiterun"]
    others = [index[k] for k in left if k[0] != "Whiterun"]
    places = {name: index[key(shot["about"])] for name, shot in SHOTS.items() if shot.get("about")}
    wanted = {"walk": [index[target], *whiterun], "map": whiterun + others, "summit": whiterun + others}
    tracks = {}
    for name, shot in SHOTS.items():
        t = flight.tracks(name)
        shown = wanted.get(name, [places.get(name)])
        for f in t["frames"]:
            for column in ("x", "y", "d", "bearing"):
                f[column] = [f[column][i] for i in shown]
        tracks[name] = {"lens": shot["lens"], "frames": t["frames"], "index": {i: j for j, i in enumerate(shown)}}
    starts = {}
    for c in TIMING["clips"]:
        starts.setdefault(c["shot"], []).append(c["at"])
    art = json.loads((ASSETS / "art.json").read_text(encoding="utf-8"))
    return {
        "FPS": FPS, "LENGTH": TIMING["length"], "CUES": CUES, "CLIPS": TIMING["clips"], "MAP": TIMING["map"],
        "TRACKS": tracks, "ART": art, "COMPASS": art["compass"],
        "CUTS": {k: starts[k][0] for k in ("hero", "walk", "map", "summit")}
        | {"again": [c["at"] for c in TIMING["clips"] if c["at"] > CUES["markers"] and c["shot"] != "summit"]},
        "SCENARIO": {"hero": index[key(LADY)], "target": index[target], "left": whiterun, "others": others, "places": places,
                     "summit": index[key(SUMMIT)], "horizon": [i for i in whiterun + others if i != index[key(SUMMIT)]]},
    }


def share(source, target):
    """One copy of the assets for both languages: hard links, since the renderer does not follow a linked folder."""
    if target.is_junction():
        target.rmdir()  # the link alone
    for file in filter(Path.is_file, source.rglob("*")):
        link = target / file.relative_to(source)
        link.parent.mkdir(parents=True, exist_ok=True)
        if not (link.exists() and link.samefile(file)):
            link.unlink(missing_ok=True)
            os.link(file, link)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("language", nargs="?", default="en", choices=("en", "fr"))
    ap.add_argument("--clips", nargs="?", const="frames", metavar="FOLDER")
    ap.add_argument("--layout", action="store_true")
    args = ap.parse_args()
    (ASSETS / "clips").mkdir(exist_ok=True)
    if args.clips:
        with ThreadPoolExecutor(3) as pool:
            print(*pool.map(lambda name: encode(name, args.clips), SHOTS), sep="\n")
    text = json.loads((HERE / "film" / "text.json").read_text(encoding="utf-8"))[args.language]
    data = film_data()
    out = WORK / f"film-{args.language}"
    out.mkdir(exist_ok=True)
    words = text | {"lang": args.language, "length": str(TIMING["length"]), "clips": stills() if args.layout else clips()}
    page = re.sub(r"\{\{(\w+)\}\}", lambda m: words[m[1]], (HERE / "film" / "index.html").read_text(encoding="utf-8"))
    if args.layout:
        page = page.replace("video {", "#root > img {")
    (out / "index.html").write_text(page, encoding="utf-8")
    shutil.copyfile(HERE / "film" / "overlay.js", out / "overlay.js")
    (out / "data.js").write_text(f"window.FILM = {json.dumps(data, separators=(',', ':'), ensure_ascii=False)};\n",
                                 encoding="utf-8")
    share(ASSETS, out / "assets")
    print(out, f"{(out / 'data.js').stat().st_size / 1e6:.1f} MB of tracks,", len(data["SCENARIO"]["left"] + data["SCENARIO"]["others"]), "markers on the map")


if __name__ == "__main__":
    main()
