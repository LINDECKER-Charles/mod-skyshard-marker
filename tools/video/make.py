"""Renders the whole film: the frames of every shot in Blender, the clips, then the film in both languages.

    python tools/video/make.py            goes on where it was if it has been stopped
    python tools/video/make.py --status   what is left, without rendering

One Blender at a time. It gives way to Skyrim and goes on once the game is closed. After a change to a shot, delete its
folder in work/video/frames first: the frames already there are kept.
"""
import argparse
import re
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "blender"))
import flight  # noqa: E402
from scene import ROOT  # noqa: E402
from shots import SHOTS  # noqa: E402

WORK = ROOT / "work" / "video"
AVT = next(Path.home().glob("AppData/Local/AIVideoToolkit/python/Scripts/avt.exe"))
RENDERER = HERE / "blender" / "render.py"
PAUSED = 3  # exit code of render.py when the game runs
LANGUAGES = ("en", "fr")


def missing(name):
    return sum(not (WORK / "frames" / name / f"f{f:04}.png").exists() for f in range(flight.length(SHOTS[name])))


def left():
    return {name: n for name in SHOTS if (n := missing(name))}


def clock(seconds):
    return f"{seconds // 3600:.0f} h {seconds % 3600 // 60:02.0f}"


def render(name, log):
    """Runs Blender on the frames that a shot lacks and prints the time left, from the pace of this shot."""
    command = [AVT, "blender", "--background", "--python-exit-code", "1", "--python", RENDERER, "--", name]
    others, times = sum(n for k, n in left().items() if k != name), []
    with subprocess.Popen(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                          encoding="utf-8", errors="replace") as run:
        for line in run.stdout:
            log.write(line)
            if m := re.match(r"frame (\d+): ([\d.]+) s", line):
                times.append(float(m[2]))
                if len(times) % 30 == 0:
                    pace, here = sum(times[1:]) / len(times[1:]), missing(name)
                    print(f"  {name}: {here} frames left, {pace:.1f} s each; whole film: about {clock(pace * (here + others))}", flush=True)
    return run.returncode


def shots():
    log_file = WORK / "make.log"
    with log_file.open("a", encoding="utf-8") as log:
        for name in left():
            print(f"{name}: {missing(name)} frames", flush=True)
            while code := render(name, log):
                if code != PAUSED:
                    raise SystemExit(f"{name}: Blender stopped with the code {code}, see {log_file}")
                print("  Skyrim runs: next try in 5 minutes", flush=True)
                time.sleep(300)


def film():
    out = WORK / "out"
    out.mkdir(exist_ok=True)
    for language in LANGUAGES:
        clips = ["--clips"] if language == LANGUAGES[0] else []
        subprocess.run([sys.executable, HERE / "build_film.py", language, *clips], check=True)
        target = out / f"skyshards-quest-markers-50s-{language}.mp4"
        subprocess.run([AVT, "hyperframes", "render", "-q", "delivery", "--no-best-effort", "--video-frame-format", "png",
                        "-w", "8", "-o", target, "."], cwd=WORK / f"film-{language}", check=True)
        subprocess.run([AVT, "check", target])  # its warnings are for the reader: nothing depends on them


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--status", action="store_true")
    if ap.parse_args().status:
        print(*(f"{name}: {n} frames left" for name, n in left().items()), f"total: {sum(left().values())}", sep="\n")
        return
    shots()
    film()


if __name__ == "__main__":
    main()
