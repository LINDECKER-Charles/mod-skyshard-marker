"""Mixes the soundtrack of the film from the music, ambiences and effects of the game, and the two sounds of Skyshards.

    python -I tools/video/soundtrack.py        -> work/video/film/assets/soundtrack.wav (48 kHz, -14 LUFS)

The film is cut on the music: a bar of the main theme and of the word-of-power cue lasts exactly 1.8 s (54 frames), and
both are laid so that their downbeats fall on multiples of 1.8 s. The times come from film/timing.json, as those of the
pictures do. No other sound source is used.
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
BAR = 1.8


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

    def loop(self, name, at, until, gain=0.0, fade_in=1.0, fade_out=1.0, cross=0.8):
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
    m.music("explore/mus_explore_morning_01", 0.0, 15.0, hero + 1.0, gain=8.5, fade_in=0.8, fade_out=1.6)
    m.music("special/mus_special_wordofpower_01", hero - 0.1, 0.0, 13.0, gain=0.5, fade_out=4.0)
    finale = walk + 3 * BAR  # its strongest notes fall 14.79, 18.07, 20.02 and 22.22 s later
    m.music("special/mus_maintheme", walk, 14 * BAR, 3 * BAR + 0.45, gain=1.5, fade_in=0.6, fade_out=0.45)
    m.music("special/mus_maintheme", finale - 0.25, 204.17 - 0.25, LENGTH - finale + 0.25, gain=1.0, fade_in=0.35, fade_out=1.2)

    # ---- three places of the game
    m.loop("amb/water/exterior/amb_water_river_lp", 0.0, 4.2, gain=-4, fade_in=0.8, fade_out=0.8)
    m.loop("ambr/wind/forestpine/ambr_wind_forestpine_bed_lp", 0.0, hero, gain=8, fade_in=0.5)
    for name, at, gain, pan in (("1morning/f/ambr_birds_forestfall_1morning_f_01", 0.3, -7, -0.5),
                                ("1morning/b/ambr_birds_forestfall_1morning_b_03", 2.9, -9, 0.6),
                                ("1morning/zd/ambr_birds_forest_116", 4.4, -9, -0.3)):
        m.fx(f"ambr/birds/forestfall/{name}", at, gain, pan=pan)
    m.loop("amb/water/exterior/amb_water_river_lp", starts["falls"][0] - 0.2, hero + 0.4, gain=0, fade_in=0.25, fade_out=0.5)

    # ---- the Skyshard, its marker, the title
    m.fx("skyshard_ambience", hero, -9, folder=SKYSHARDS, length=9.6, fade_out=2.2)
    m.fx("ui/skills/ui_skills_stop_01", hero, -9, hit=0.05)
    m.fx("qst/hrothgarpushback/qst_windhrothgarpushback_01", cue["marker"], -7, hit=0.05)
    m.fx("ui/ui_objective_new_02", cue["marker"], -3, hit=0.25)
    m.fx("ui/skills/perkselect/b/ui_perkselect_b_01", cue["title"], -9, hit=0.22)

    # ---- on the way with the compass, until the Skyshard is absorbed
    m.fx("npc/dragon/flyby/npc_dragon_flyby_01", walk, -14, hit=0.45, fade_out=2.0)
    m.loop("ambr/wind/tundra/ambr_tundra_wind_bed_lp", walk - 0.2, province + 0.4, gain=4)
    m.fx("ui/ui_maprollover_flyout_01", cue["compass"], -1)
    m.fx("skyshard_absorb", cue["absorbed"], -4, hit=5.01, folder=SKYSHARDS)
    m.fx("ui/ui_quest_update", cue["absorbed"] + 0.1, -11, hit=0.5)

    # ---- the map
    m.fx("npc/dragon/flyby/npc_dragon_flyby_02", province, -13, hit=0.55, fade_out=2.0)
    m.loop("amb/wind/hillloops/amb_windloop_hills_01_lp", province - 0.2, starts["river"][1] + 0.4, gain=-9, fade_in=0.5, fade_out=0.7)
    pace = TIMING["map"]
    for i in range(round((pace["others"] + pace["spread"]) / pace["step"]) + 1):  # one tick with each marker of Whiterun, then on
        m.fx("ui/ui_map_rollover", cue["markers"] + pace["step"] * i, -3, speed=0.94 + 0.009 * i, pan=float(np.sin(i * 1.9) * 0.6))

    # ---- five places with their markers
    m.loop("amb/water/exterior/amb_water_river_lp", starts["river"][1] - 0.2, summit, gain=-7, fade_in=0.3, fade_out=0.5)
    for at in (starts[k][-1] for k in ("marsh", "ice", "river", "autumn", "falls")):
        m.fx("ui/ui_objective_new_02", at + 0.12, -8, hit=0.25)

    # ---- the Throat of the World
    m.fx("npc/dragon/flyby/npc_dragon_flyby_01", summit, -9, hit=0.45, fade_out=2.0)
    m.loop("amb/amb_windloop_mountainsheavy_lp", summit - 0.2, LENGTH, gain=-5, fade_in=0.4, fade_out=5.0)
    m.fx("ui/ui_startnewgame", cue["card"], -9, hit=0.38)


def main():
    m = Mix()
    compose(m)
    levels = {b: round(20 * float(np.log10(np.abs(x).max() + 1e-9)), 1) for b, x in m.buses.items()}
    mix = m.buses["music"] * 0.8 + m.buses["bed"] * 0.6 + m.buses["fx"] * 0.75
    fade(mix, 0.05, 0.6)
    raw = OUT.with_name("mix-raw.f32")
    raw.write_bytes((mix / max(1.0, float(np.abs(mix).max()))).astype("<f4").tobytes())
    source = ["-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", raw]
    target = "loudnorm=I=-14:TP=-1.5:LRA=14"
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
