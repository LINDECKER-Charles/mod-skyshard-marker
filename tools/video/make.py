"""Renders the whole film: the frames of every shot in Blender, the clips, then the film in both languages.

    python tools/video/make.py            goes on where it was if it has been stopped
    python tools/video/make.py --draft    a rough one in a few minutes: one frame out of five, small, in English
    python tools/video/make.py --sound    mixes the soundtrack again and puts it on the finished films, in a few seconds
    python tools/video/make.py --status   what is left, without rendering

One Blender at a time, and none while Skyrim or two other Blender run: it goes on ten minutes after the game closes.
After a change to a shot, delete its folder in work/video/frames (or draft) first: the frames already there are kept.
"""
import argparse
import os
import re
import subprocess
import sys
import time
from dataclasses import dataclass
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "blender"))
import flight  # noqa: E402
import processes  # noqa: E402
from scene import ROOT  # noqa: E402
from shots import SHOTS  # noqa: E402

WORK = ROOT / "work" / "video"
AVT = next(Path.home().glob("AppData/Local/AIVideoToolkit/python/Scripts/avt.exe"))
RENDERER = HERE / "blender" / "render.py"
PAUSED = 3  # exit code of render.py when the game runs
CALM = 600  # seconds without the game before Blender starts again


@dataclass(frozen=True)
class Pass:
    folder: str
    step: int
    options: tuple
    languages: tuple
    film: str

    def target(self, language):
        return WORK / "out" / f"{self.film}-{language}.mp4"

    def frame(self, name, f):
        return WORK / self.folder / name / f"f{f:04}.png"

    def missing(self, name):
        return sum(not self.frame(name, f).exists() for f in range(0, flight.length(SHOTS[name]), self.step))

    def left(self):
        return {name: n for name in SHOTS if (n := self.missing(name))}


FINAL = Pass("frames", 1, (), ("en", "fr"), "skyshards-quest-markers-50s")
DRAFT = Pass("draft", 5, ("--part", "1/5", "--scale", "0.25", "--samples", "8", "--out", "draft"), ("en",), "draft")


def running():
    """(Skyrim, Blender): how many of each."""
    found = processes.names()
    return found.count(processes.GAME), found.count(processes.BLENDER)


def wait_for_the_card(calm=CALM):
    """`calm`: seconds already spent without the game, all of them when a run starts."""
    told = False
    while True:
        game, blenders = running()
        calm = 0 if game else calm + 15
        if calm >= CALM and blenders < 2:
            return
        if not told:
            print("  waiting:", "Skyrim runs" if game else "two other Blender run" if blenders > 1 else "the game has just closed", flush=True)
            told = True
        time.sleep(15)


def clock(seconds):
    return f"{seconds // 3600:.0f} h {seconds % 3600 // 60:02.0f}"


def render(todo, name, log):
    """Runs Blender on the frames that a shot lacks and prints the time left, from the pace of this shot."""
    command = [AVT, "blender", "--background", "--python-exit-code", "1", "--python", RENDERER, "--", name, *todo.options]
    others, times = sum(n for k, n in todo.left().items() if k != name), []
    with subprocess.Popen(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                          encoding="utf-8", errors="replace") as run:
        for line in run.stdout:
            log.write(line)
            if m := re.match(r"frame (\d+): ([\d.]+) s", line):
                times.append(float(m[2]))
                if len(times) % 30 == 0:
                    pace, here = sum(times[1:]) / len(times[1:]), todo.missing(name)
                    print(f"  {name}: {here} frames left, {pace:.1f} s each; whole film: about {clock(pace * (here + others))}", flush=True)
    return run.returncode


def shots(todo):
    log_file = WORK / "make.log"
    with log_file.open("a", encoding="utf-8") as log:
        for name in todo.left():
            print(f"{name}: {todo.missing(name)} frames", flush=True)
            wait_for_the_card()
            while code := render(todo, name, log):
                if code != PAUSED:
                    raise SystemExit(f"{name}: Blender stopped with the code {code}, see {log_file}")
                wait_for_the_card(0)


def hold(todo):
    """Each frame of a draft stays until the next one."""
    for name, shot in SHOTS.items():
        for f in range(flight.length(shot)):
            if not todo.frame(name, f).exists():
                os.link(todo.frame(name, f - f % todo.step), todo.frame(name, f))


def check(target):
    subprocess.run([AVT, "check", target])  # its warnings are for the reader: nothing depends on them


def film(todo):
    (WORK / "out").mkdir(exist_ok=True)
    for language in todo.languages:
        clips = ["--clips", todo.folder] if language == todo.languages[0] else []
        subprocess.run([sys.executable, HERE / "build_film.py", language, *clips], check=True)
        target = todo.target(language)
        subprocess.run([AVT, "hyperframes", "render", "-q", "delivery", "--no-best-effort", "--video-frame-format", "png",
                        "-w", "8", "-o", target, "."], cwd=WORK / f"film-{language}", check=True)
        check(target)


def sound(todo):
    """A new soundtrack on the finished films: the pictures are copied as they are."""
    subprocess.run([sys.executable, "-I", HERE / "soundtrack.py"], check=True)
    for language in todo.languages:
        target = todo.target(language)
        fresh = target.with_suffix(".new.mp4")
        subprocess.run([AVT, "ffmpeg", "-v", "error", "-y", "-i", target, "-i", WORK / "film" / "assets" / "soundtrack.wav",
                        "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k",
                        "-movflags", "+faststart", fresh], check=True)
        try:
            fresh.replace(target)
        except PermissionError:  # Windows keeps a film that a player has open
            print(f"{target.name} is open in another program: the new film is next to it, {fresh.name}", flush=True)
            target = fresh
        check(target)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--draft", action="store_true")
    ap.add_argument("--sound", action="store_true")
    ap.add_argument("--status", action="store_true")
    args = ap.parse_args()
    todo = DRAFT if args.draft else FINAL
    if args.status:
        print(*(f"{name}: {n} frames left" for name, n in todo.left().items()), f"total: {sum(todo.left().values())}", sep="\n")
        return
    if args.sound:
        sound(todo)
        return
    shots(todo)
    if todo.step > 1:
        hold(todo)
    film(todo)


if __name__ == "__main__":
    main()
