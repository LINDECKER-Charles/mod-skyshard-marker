"""Mixes the soundtrack of the film from the music, ambiences and effects of the game, and the two sounds of Skyshards.

    python -I tools/video/soundtrack.py        -> work/video/film/assets/soundtrack.wav (48 kHz, -16 LUFS)

One piece of music from start to end, "Secunda", in a single take: it is laid so that its melody comes in with the Throat
of the World, and it fades away under the end card. The ambiences melt into each other below it, and an effect is heard
only when something appears on screen. The times come from film/timing.json, as those of the pictures do. No other sound
source is used.
"""
import json
import re
import subprocess
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT / "work" / "video" / "audio-src"
SKYSHARDS = ROOT / "work" / "skyrim-se-skyshards" / "Data" / "Sound" / "FX" / "Deadmano" / "Skyshards"
OUT = ROOT / "work" / "video" / "film" / "assets" / "soundtrack.wav"
FFMPEG = next(Path.home().glob("AppData/Local/AIVideoToolkit/tools/ffmpeg-*/**/ffmpeg.exe"))
TIMING = json.loads((Path(__file__).resolve().parent / "film" / "timing.json").read_text(encoding="utf-8"))
SR, LENGTH = 48000, TIMING["length"]
SECUNDA, MELODY = "explore/mus_explore_night_02", 61.9  # second of the file where the melody comes in over the arpeggios
SEMITONE = 2 ** (1 / 12)  # the two sounds of Skyshards are moved onto notes of Secunda: A down to G, C sharp up to D
LOUDNESS = -16  # LUFS: the music stays in the background


def load(path, start=0.0, length=None, speed=1.0):
    """Stereo samples of a game sound. xWMA files carry wrong timestamps: they are decoded whole, then cut by samples."""
    pitch = ["-af", f"aresample={SR},asetrate={round(SR * speed)}"] if speed != 1.0 else []
    r = subprocess.run([FFMPEG, "-v", "error", "-threads", "1", "-i", path, *pitch, "-ac", "2", "-ar", str(SR),
                        "-f", "f32le", "-"], capture_output=True, check=True)
    x = np.frombuffer(r.stdout, np.float32).reshape(-1, 2)
    i = round(start * SR)
    return x[i:i + round(length * SR) if length else None].copy()


def fade(x, fade_in=0.0, fade_out=0.0):
    n = len(x)
    for seconds, at_end in ((fade_in, False), (fade_out, True)):
        k = min(n, round(seconds * SR))
        if k:
            curve = np.sin(np.linspace(0, np.pi / 2, k, dtype=np.float32))[:, None]
            if at_end:
                x[n - k:] *= curve[::-1]
            else:
                x[:k] *= curve
    return x


class Mix:
    def __init__(self):
        self.buses = {b: np.zeros((round(LENGTH * SR), 2), np.float32) for b in ("music", "bed", "fx")}

    def put(self, bus, x, at, gain=0.0, pan=0.0):
        """Adds x at `at` seconds; gain in dB, pan -1 (left) to 1 (right)."""
        out = self.buses[bus]
        i = round(at * SR)
        if i < 0:
            x, i = x[-i:], 0
        x = x[:max(0, len(out) - i)]
        side = np.array([min(1, 1 - pan), min(1, 1 + pan)], np.float32)
        out[i:i + len(x)] += x * side * np.float32(10 ** (gain / 20))

    def music(self, name, at, start, length, gain=0.0, fade_in=0.02, fade_out=0.3):
        self.put("music", fade(load(GAME / f"music/{name}.xwm", start, length), fade_in, fade_out), at, gain)

    def loop(self, name, at, until, gain=0.0, fade_in=2.0, fade_out=2.0, cross=0.8):
        x = load(GAME / f"sound/fx/{name}.wav")
        k = min(round(cross * SR), len(x) // 3)
        ramp = np.sqrt(np.linspace(0, 1, k, dtype=np.float32))[:, None]
        body = x[:-k].copy()
        body[:k] = body[:k] * ramp + x[-k:] * ramp[::-1]
        n = round((until - at) * SR)
        self.put("bed", fade(np.tile(body, (n // len(body) + 1, 1))[:n], fade_in, fade_out), at, gain)

    def fx(self, name, at, gain=0.0, hit=0.0, pan=0.0, speed=1.0, folder=None, fade_out=0.05, length=None):
        """`hit`: second of the file that must land on `at` (its attack or its peak)."""
        x = load((folder or GAME / "sound/fx") / f"{name}.wav", 0.0, length, speed)
        self.put("fx", fade(x, 0.0, fade_out), at - hit / speed, gain, pan)


def compose(m):
    cue = TIMING["cues"]
    starts = {}
    for clip in TIMING["clips"]:
        starts.setdefault(clip["shot"], []).append(clip["at"])
    hero, walk, province, summit = (starts[k][0] for k in ("hero", "walk", "map", "summit"))

    # ---- music
    m.music(SECUNDA, 0.0, MELODY - summit, LENGTH, gain=6, fade_in=1.0, fade_out=LENGTH - cue["card"])

    # ---- ambiences: each one begins before the picture it belongs to, and outlasts it
    m.loop("ambr/wind/forestpine/ambr_wind_forestpine_bed_lp", 0.0, walk + 1, gain=10, fade_in=1.0)
    m.loop("amb/water/exterior/amb_water_river_lp", 0.0, hero + 1.5, gain=-11, fade_in=1.0)
    m.loop("ambr/wind/tundra/ambr_tundra_wind_bed_lp", walk - 1, province + 1, gain=8)
    m.loop("amb/wind/hillloops/amb_windloop_hills_01_lp", province - 1, summit + 1, gain=-10)
    m.loop("amb/water/exterior/amb_water_river_lp", starts["river"][1] - 1, summit + 1, gain=-12)
    m.loop("amb/amb_windloop_mountainsheavy_lp", summit - 1, LENGTH, gain=-8, fade_out=5.0)
    for name, at, gain, pan in (("1morning/f/ambr_birds_forestfall_1morning_f_01", 0.3, -14, -0.5),
                                ("1morning/b/ambr_birds_forestfall_1morning_b_03", 2.9, -16, 0.6)):
        m.fx(f"ambr/birds/forestfall/{name}", at, gain, pan=pan)

    # ---- the Skyshard and its marker
    m.fx("skyshard_ambience", hero, -16, folder=SKYSHARDS, speed=SEMITONE ** -2, length=9.6, fade_out=3.0)
    m.fx("ui/ui_objective_new_02", cue["marker"], 0, hit=0.25)

    # ---- on the way with the compass, until the Skyshard is absorbed
    m.fx("ui/ui_maprollover_flyout_01", cue["compass"], -2)
    m.fx("skyshard_absorb", cue["absorbed"], -10, hit=5.01, folder=SKYSHARDS, speed=SEMITONE)
    m.fx("ui/ui_quest_update", cue["absorbed"] + 0.1, -15, hit=0.5)

    # ---- the map: one tick with each marker of Whiterun, then on; and five places with their markers
    pace = TIMING["map"]
    for i in range(round((pace["others"] + pace["spread"]) / pace["step"]) + 1):
        m.fx("ui/ui_map_rollover", cue["markers"] + pace["step"] * i, -8, pan=float(np.sin(i * 1.9) * 0.6))
    for at in (starts[k][-1] for k in ("marsh", "ice", "river", "autumn", "falls")):
        m.fx("ui/ui_objective_new_02", at + 0.12, -8, hit=0.25)


def main():
    m = Mix()
    compose(m)
    levels = {b: round(20 * float(np.log10(np.abs(x).max() + 1e-9)), 1) for b, x in m.buses.items()}
    mix = m.buses["music"] * 0.8 + m.buses["bed"] * 0.6 + m.buses["fx"] * 0.75
    fade(mix, 0.05, 0.6)
    raw = OUT.with_name("mix-raw.f32")
    raw.write_bytes((mix / max(1.0, float(np.abs(mix).max()))).astype("<f4").tobytes())
    source = ["-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", raw]
    target = f"loudnorm=I={LOUDNESS}:TP=-1.5:LRA=20"
    r = subprocess.run([FFMPEG, "-hide_banner", *source, "-af", f"{target}:print_format=json", "-f", "null", "-"],
                       capture_output=True, text=True, check=True)
    found = json.loads(re.search(r"\{[^{}]*\}", r.stderr)[0])
    measured = ":".join(f"measured_{k}={found[f'input_{v}']}" for k, v in
                        (("I", "i"), ("TP", "tp"), ("LRA", "lra"), ("thresh", "thresh")))
    subprocess.run([FFMPEG, "-v", "error", "-y", *source, "-af", f"{target}:{measured}:offset={found['target_offset']}",
                    "-ar", str(SR), "-c:a", "pcm_s16le", OUT], check=True)
    raw.unlink()
    print("bus peaks", levels, "| before normalising: %s LUFS, %s dBTP, LRA %s" % tuple(
        found[f"input_{k}"] for k in ("i", "tp", "lra")))


if __name__ == "__main__":
    sys.exit(main())
