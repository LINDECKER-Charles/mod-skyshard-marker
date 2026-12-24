"""Assembles the HyperFrames project of the film in work/video/film-<language>/ from tools/video/film/ and the game assets.

    python -I tools/video/build_film.py [en|fr] [--clips | --layout]

Before it: prep.py, art.py, soundtrack.py, and the frames of blender/render.py for --clips, which encodes them. --layout
puts a still in place of each clip, the last test frame of the shot (render.py --out look) if any: enough to work on the
texts while the graphics card is busy.
"""
import argparse
import csv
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
sys.path[:0] = [str(ROOT / "tools" / "visuals"), str(HERE / "blender")]  # both have a render.py: the first is meant
import flight  # noqa: E402
from render import HOLD_COLOUR  # noqa: E402
from scene import FPS, SHARDS, key  # noqa: E402
from shots import REST, SHACK, SHOTS, START, SUMMIT  # noqa: E402

FFMPEG = next(Path.home().glob("AppData/Local/AIVideoToolkit/tools/ffmpeg-*/**/ffmpeg.exe"))
LOOK = "vignette=angle=PI/6.5,noise=alls=3:allf=t"  # lens fall-off, and grain against the banding of the skies
DAYLIGHT = "curves=all='0/0 0.12/0.06 0.32/0.31 0.60/0.70 1/1',eq=saturation=1.22"  # through the haze of the wide views
DAWN = "curves=all='0/0 0.10/0.055 0.30/0.29 0.60/0.67 1/1',eq=saturation=1.12"
GRADE = {"river": DAWN, "rise": DAWN, "whiterun": DAYLIGHT, "map": DAYLIGHT}
RESTORED = "Skyshards Quest Markers: {} quest markers restored."  # Debug.Notification of SkyshardsQM_Sync.Refresh


def slug(hold):
    return hold.lower().replace(" ", "-")


def encode(name):
    """One clip per shot, near lossless; the shot's frames must be complete."""
    frames, clip = WORK / "frames" / name, ASSETS / "clips" / f"{name}.mp4"
    missing = [f for f in range(flight.length(SHOTS[name])) if not (frames / f"f{f:04}.png").exists()]
    if missing:
        raise SystemExit(f"{name}: {len(missing)} frames missing, from f{missing[0]:04}; run blender/render.py again")
    source = ["-framerate", str(FPS), "-i", frames / "f%04d.png", "-vf", ",".join(filter(None, (GRADE.get(name), LOOK)))]
    subprocess.run([FFMPEG, "-v", "error", "-y", *source, "-c:v", "libx264", "-preset", "medium", "-crf", "12", "-g", "15",
                    "-pix_fmt", "yuv420p", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709",
                    "-movflags", "+faststart", "-threads", "4", clip], check=True)
    return f"{name}: encoded"


def still(match):
    """The <img> that stands for a <video> of the page in a layout build."""
    tag, name = match[0], match[1]
    look = sorted((WORK / "look" / name).glob("f*.png"))
    if look:
        shutil.copyfile(look[-1], ASSETS / "clips" / f"{name}.png")
        tag = tag.replace(".mp4", ".png")
    return re.sub(r"\s*(muted|playsinline|data-media-start=\"[^\"]*\")", "", tag).replace("<video", "<img").replace("></video>", " />")


def riddles():
    with open(ROOT / "docs" / "original" / "mapping.csv", encoding="utf-8-sig", newline="") as f:
        return {(r["hold"], int(r["objective_index"])): r["objective_text"] for r in csv.DictReader(f)}


def pile(texts):
    """Riddles that fill the screen: short ones, every hold in turn."""
    short = {}
    for k, s in texts.items():
        if len(s) <= 52:
            short.setdefault(k[0], []).append(s)
    holds, out = sorted(short), []
    while len(out) < 22:
        out += [short[h].pop(0) for h in holds if short[h]]
    return out[:22]


def film_data(text):
    index = {key(s): i for i, s in enumerate(SHARDS)}
    riddle = riddles()
    tracks = {}

    def add(name, wanted):
        t = flight.tracks(name)
        for f in t["frames"]:
            for column in ("x", "y", "d", "bearing"):
                f[column] = [f[column][i] for i in wanted]
        tracks[name] = t | {"index": {i: j for j, i in enumerate(wanted)}, "born": [t["born"][i] for i in wanted]}

    eastmarch = sorted((k for k in index if k[0] == "Eastmarch"), key=lambda k: abs(SHARDS[index[k]]["y"] - SHACK["y"]))[:-1]
    save = [k for k in index if k[0] == "Haafingar"][1:] + [k for k in REST if k[1] not in (40, 140)]
    save.sort(key=lambda k: SHARDS[index[k]]["x"])
    add("shard", [0])
    add("river", [index[k] for k in eastmarch])
    add("whiterun", [index[k] for k in REST])
    add("map", [index[k] for k in save])
    add("throat", list(range(len(SHARDS))))
    tracks["throat"]["index"] = list(range(len(SHARDS)))
    tracks["throat"]["holds"] = [slug(s["hold"]) for s in SHARDS]
    art = json.loads((ASSETS / "art.json").read_text(encoding="utf-8"))
    return {
        "START": START, "FPS": FPS, "TRACKS": tracks, "ART": art, "COMPASS": art["compass"],
        "HOLD_COLOURS": {slug(h): ",".join(map(str, c)) for h, c in HOLD_COLOUR.items()},
        "RIDDLES": {"pile": pile(riddle), "summit": riddle[key(SUMMIT)]},
        "TEXT": text | {"restored": RESTORED.format(len(save))},
        "SCENARIO": {"whiterun": [index[k] for k in REST], "summit": index[key(SUMMIT)], "shack": index[key(SHACK)],
                     "eastmarch": [index[k] for k in eastmarch], "save": [index[k] for k in save]},
    }, riddle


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
    ap.add_argument("--clips", action="store_true")
    ap.add_argument("--layout", action="store_true")
    args = ap.parse_args()
    (ASSETS / "clips").mkdir(exist_ok=True)
    if args.clips:
        with ThreadPoolExecutor(3) as pool:
            print(*pool.map(encode, SHOTS), sep="\n")
    text = json.loads((HERE / "film" / "text.json").read_text(encoding="utf-8"))[args.language]
    data, riddle = film_data(text)
    out = WORK / f"film-{args.language}"
    out.mkdir(exist_ok=True)
    words = text | {"lang": args.language, "riddle10": riddle[key(SHACK)], "riddle100": riddle[key(SUMMIT)]}
    page = re.sub(r"\{\{(\w+)\}\}", lambda m: words[m[1]], (HERE / "film" / "index.html").read_text(encoding="utf-8"))
    if args.layout:
        page = re.sub(r'<video [^>]*src="assets/clips/([\w-]+)\.mp4"[^>]*></video>', still, page).replace("video {", "video, #root > img {")
    (out / "index.html").write_text(page, encoding="utf-8")
    shutil.copyfile(HERE / "film" / "overlay.js", out / "overlay.js")
    (out / "data.js").write_text(f"window.FILM = {json.dumps(data, separators=(',', ':'), ensure_ascii=False)};\n",
                                 encoding="utf-8")
    share(ASSETS, out / "assets")
    print(out, f"{(out / 'data.js').stat().st_size / 1e6:.1f} MB of tracks,", len(data["SCENARIO"]["save"]), "markers restored")


if __name__ == "__main__":
    main()
