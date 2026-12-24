"""Mixes the soundtrack of the film from the music, ambiences and effects of the game, and the two sounds of Skyshards.

    python -I tools/video/soundtrack.py        -> work/video/film/assets/soundtrack.wav (48 kHz, -14 LUFS)

The film is cut on the music: a bar of the main theme and of the word-of-power cue lasts exactly 1.8 s (54 frames), and
both are laid so that their downbeats fall on multiples of 1.8 s. No other sound source is used.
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
SR, LENGTH = 48000, 80.0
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
    # ---- music
    m.music("explore/mus_explore_morning_01", 0.0, 15.0, 15.4, gain=8.5, fade_in=1.2, fade_out=1.6)
    m.music("special/mus_special_wordofpower_01", 8 * BAR - 0.1, 0.0, 13.5, gain=0.5, fade_out=4.5)
    m.music("special/mus_maintheme", 13 * BAR, 14 * BAR, 14 * BAR + 0.45, gain=1.5, fade_in=0.6, fade_out=0.45)
    m.music("special/mus_maintheme", 27 * BAR - 0.25, 204.17 - 0.25, 31.8, gain=1.0, fade_in=0.35, fade_out=1.2)

    # ---- the river at dawn, and the rise over the province
    m.loop("amb/water/exterior/amb_water_river_lp", 0.0, 8.4, gain=-4, fade_in=0.8, fade_out=1.6)
    m.loop("ambr/wind/forestpine/ambr_wind_forestpine_bed_lp", 0.0, 8.0, gain=8, fade_in=0.5)
    for name, at, gain, pan in (("1morning/f/ambr_birds_forestfall_1morning_f_01", 0.3, -7, -0.5),
                                ("1morning/b/ambr_birds_forestfall_1morning_b_03", 2.9, -9, 0.6),
                                ("1morning/zd/ambr_birds_forest_116", 4.8, -9, -0.3)):
        m.fx(f"ambr/birds/forestfall/{name}", at, gain, pan=pan)
    m.fx("itm/note/itm_note_open_01", 1.2, 0, hit=0.54)
    m.fx("npc/dragon/flyby/npc_dragon_flyby_02", 7.2, -13, hit=0.55, fade_out=2.0)
    m.loop("amb/wind/hillloops/amb_windloop_hills_01_lp", 6.8, 15.0, gain=-9, fade_in=1.0, fade_out=0.7)
    pages = ["itm/note/itm_note_pageturn_01", "itm/book/pageturn/itm_book_pageturn_01", "itm/note/itm_note_pageturn_03",
             "itm/book/pageturn/itm_book_pageturn_03", "itm/note/itm_note_pageturn_02", "itm/book/pageturn/itm_book_pageturn_02"]
    rng = np.random.default_rng(108)
    for i in range(22):  # the riddles pile up, faster and faster
        k = i / 21
        m.fx(pages[i % 6], 7.7 + 5.9 * k ** 0.72, -5 + 3 * k, hit=0.3, pan=float(rng.uniform(-0.8, 0.8)),
             speed=float(rng.uniform(0.9, 1.15)))

    # ---- the Skyshard, its marker, the title
    m.fx("skyshard_ambience", 14.4, -9, folder=SKYSHARDS, length=11.0, fade_out=2.2)
    m.fx("ui/skills/ui_skills_stop_01", 14.4, -9, hit=0.05)
    m.fx("ui/skills/transition/up/ui_skills_transitionup_01", 16.2, -7, hit=0.39)
    m.fx("qst/hrothgarpushback/qst_windhrothgarpushback_01", 18.0, -7, hit=0.05)
    m.fx("ui/ui_objective_new_02", 18.0, -3, hit=0.25)
    m.fx("ui/skills/perkselect/b/ui_perkselect_b_01", 19.8, -9, hit=0.22)

    # ---- Whiterun: one absorbed, seventeen lit
    m.fx("npc/dragon/flyby/npc_dragon_flyby_01", 23.4, -14, hit=0.45, fade_out=2.0)
    m.loop("ambr/wind/tundra/ambr_tundra_wind_bed_lp", 23.2, 38.2, gain=4)
    m.fx("skyshard_absorb", 28.6, -7, hit=5.01, folder=SKYSHARDS)
    m.fx("ui/ui_quest_new", 28.8, -9, hit=0.5)
    m.fx("npc/dragon/flyby/npc_dragon_flyby_02", 29.6, -12, hit=0.55, fade_out=2.0)
    for i in range(17):
        m.fx("ui/ui_map_rollover", 30.6 + 0.2 * i, -1, speed=0.94 + 0.012 * i, pan=float(np.sin(i * 1.9) * 0.6))

    # ---- the same river, with the compass
    m.fx("npc/dragon/flyby/npc_dragon_flyby_03", 37.8, -14, hit=0.5, fade_out=2.0)
    m.loop("amb/water/exterior/amb_water_river_lp", 37.4, 49.0, gain=-7, fade_in=0.5)
    m.fx("ui/ui_maprollover_flyout_01", 38.4, -1)
    m.fx("skyshard_ambience", 42.0, -16, folder=SKYSHARDS, length=5.0, fade_out=0.4)
    m.fx("skyshard_absorb", 46.8, -4, hit=5.01, folder=SKYSHARDS)
    m.fx("ui/ui_quest_update", 46.9, -11, hit=0.5)

    # ---- a save already started, the switch
    m.fx("ui/ui_quest_active", 50.4, -1)
    for i in range(22):
        m.fx("ui/ui_map_rollover", 50.4 + 0.06 * i, -7, speed=0.95 + 0.01 * i, pan=float(np.sin(i * 2.3) * 0.6), length=0.9)
    m.fx("ui/ui_menu_ok", 54.0, -9, hit=0.08)
    m.fx("ui/ui_select_off", 54.0, 5)
    m.fx("ui/ui_menu_ok", 55.8, -9, hit=0.08)
    m.fx("ui/ui_select_on", 55.8, 5)

    # ---- the Throat of the World
    m.fx("npc/dragon/flyby/npc_dragon_flyby_01", 57.15, -9, hit=0.45, fade_out=2.0)
    m.loop("amb/amb_windloop_mountainsheavy_lp", 56.9, 73.5, gain=-5, fade_in=0.5, fade_out=5.0)
    m.fx("ambr/wind/generic/a/ambr_wind_generic_a_01", 61.5, -6)
    m.fx("ui/ui_startnewgame", 70.82, -9, hit=0.38)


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
