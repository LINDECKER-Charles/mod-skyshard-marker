"""The shots of the film over Skyrim: light, camera path, Skyshard beams.

Camera keys: (second, x, y, z, target x, target y, target z), x and y in cells of the game's grid, z in game units.
"""
from math import hypot

from scene import SHARDS, key, sun_vector

DAWN = dict(
    sun=sun_vector(72, 11), sun_energy=8.0, sun_colour=(1.0, 0.62, 0.36), sun_angle=1.0,
    fog=0.0013, fog_base=-135.0, fog_height=13.0, haze=0.00020,
    fog_colour=(0.36, 0.44, 0.58), glow_colour=(1.75, 0.98, 0.50), glow_power=7.0, glow_mix=0.85,
    sky_mid=(0.26, 0.36, 0.55), sky_top=(0.07, 0.13, 0.27), clouds=0.85, cloud_colour=(0.52, 0.50, 0.56),
    ambient=1.25, water=(0.010, 0.022, 0.030),
)
GOLD = dict(
    sun=sun_vector(262, 15), sun_energy=6.0, sun_colour=(1.0, 0.74, 0.46), sun_angle=1.0,
    fog=0.0005, fog_base=-60.0, fog_height=26.0, haze=0.00019,
    fog_colour=(0.36, 0.42, 0.52), glow_colour=(1.25, 0.80, 0.45), glow_power=5.0, glow_mix=0.8,
    sky_mid=(0.30, 0.42, 0.62), sky_top=(0.09, 0.17, 0.34), clouds=0.8, cloud_colour=(0.62, 0.60, 0.64),
    ambient=0.8, water=(0.012, 0.028, 0.040),
)
NIGHT = dict(
    sun=sun_vector(215, 34), sun_energy=2.2, sun_colour=(0.55, 0.72, 1.0), sun_angle=0.8,
    fog=0.0006, fog_base=-60.0, fog_height=30.0, haze=0.00021,
    fog_colour=(0.012, 0.026, 0.050), glow_colour=(0.030, 0.055, 0.09), glow_power=4.0, glow_mix=0.6,
    sky_mid=(0.006, 0.014, 0.034), sky_top=(0.002, 0.004, 0.012), stars=0.9, clouds=0.0, cloud_colour=(0, 0, 0),
    ambient=1.0, water=(0.004, 0.010, 0.020), ground_value=1.35, ground_saturation=0.95,
)

AURORA = [
    (15, 160, 5200, 130, 2500, (0.02, 0.95, 0.30), 0.42),
    (-12, 130, 6800, 330, 3000, (0.02, 0.75, 0.50), 0.32),
    (38, 110, 4300, 260, 1800, (0.05, 0.90, 0.22), 0.26),
]

MORNING = GOLD | dict(sun=sun_vector(118, 27), sun_energy=6.5, sun_colour=(1.0, 0.86, 0.68), haze=0.00012,
                      fog=0.0003, ambient=0.9)


def of(hold):
    return {key(s) for s in SHARDS if s["hold"] == hold}


def place(hold, objective):
    return next(s for s in SHARDS if key(s) == (hold, objective))


SHACK = place("Eastmarch", 10)
FIRST = ("Whiterun", 160)  # the first Skyshard absorbed in the film
REST = sorted(of("Whiterun") - {FIRST}, key=lambda k: (place(*k)["x"] - place(*FIRST)["x"]) ** 2
              + (place(*k)["y"] - place(*FIRST)["y"]) ** 2)

SUMMIT = place("Whiterun", 100)
WAVE = {key(s): 6.22 + 5.25 * (hypot(s["x"] - SUMMIT["x"], s["y"] - SUMMIT["y"]) / 62 / 4096) ** 0.8
        for s in SHARDS} | {("Whiterun", 100): 0.45}

# Seconds of the film at which each shot starts, on the 1.8 s bars of the music (tools/video/soundtrack.py).
START = {"river": 0.0, "rise": 7.2, "shard": 14.4, "whiterun": 23.4, "river-back": 37.8, "map": 48.6, "throat": 57.15}

SHOTS = {
    # The White River, from the falls above Mixwater Mill down to Riverside Shack: the riddle of Eastmarch's objective 10.
    # Shown twice: seconds 0 to 7.2 without the mod, then 3.6 to 14.4 with its marker.
    "river": dict(
        mood=DAWN, near=(22, 36, -6, 10), lens=28, seconds=14.6, shard=(SHACK, 12.6), exposure=0.6,
        path=[(0, 25.30, -2.95, -11150, 25.95, -2.30, -12700), (1.8, 25.72, -2.50, -12350, 26.65, -2.10, -13100),
              (3.6, 26.45, -2.14, -12900, 27.45, -1.80, -13150), (5.4, 27.38, -1.80, -12900, 28.15, -1.10, -13130),
              (7.2, 28.12, -1.10, -12780, 28.65, -0.25, -13150), (9.0, 28.74, -0.20, -12900, 29.00, 0.80, -13380),
              (10.8, 29.00, 0.92, -13180, 29.60, 1.72, -13400), (12.6, 29.585, 1.745, -13335, 29.757, 1.970, -13385),
              (14.6, 29.665, 1.850, -13350, 29.757, 1.970, -13385)],
    ),
    # The same flight climbs until the whole province is in the picture: goes on from second 7.2 of the river.
    "rise": dict(
        mood=DAWN, near=(16, 36, -14, 10), lens=28, seconds=7.4, exposure=0.6,
        path=[(-1.8, 27.38, -1.80, -12900, 28.15, -1.10, -13130), (0, 28.12, -1.10, -12780, 28.65, -0.25, -13150),
              (1.2, 28.60, -1.00, -10800, 28.30, 0.40, -11200), (3.0, 29.60, -3.60, 9000, 25.00, 2.00, -8000),
              (5.0, 29.00, -14.0, 46000, 16.00, 2.00, -6000), (7.4, 26.00, -29.0, 86000, 6.00, 4.00, -4000)],
    ),
    "shard": dict(lens=42, seconds=9.2,  # second, angle, distance, height, height of the aim, crystal to the left
                  orbit=[(0, -34, 1.45, 0.24, 0.42, 0.0), (3.6, 4, 3.00, 0.52, 0.49, 0.0), (5.6, 18, 3.35, 0.60, 0.50, 0.76),
                         (9.2, 30, 3.55, 0.66, 0.50, 0.86)]),
    "whiterun": dict(
        mood=GOLD, near=(-28, 16, -16, 8), lens=28, soft=0.4, seconds=14.6, exposure=0.3,
        path=[(0, 3.10, -5.30, -1900, 4.85, -1.95, -2700), (3.0, 2.60, -4.95, -2100, 4.75, -2.10, -2900),
              (5.1, 2.20, -5.40, 0, 4.50, -2.30, -3300), (6.3, 1.20, -15.0, 34000, 2.00, -2.80, -5000),
              (7.6, -1.20, -31.0, 82000, -3.00, -3.40, -5500), (9.6, -1.90, -38.0, 96000, -3.80, -3.60, -5500),
              (14.6, -2.20, -42.0, 104000, -3.90, -3.50, -5500)],
        beams=dict(only=of("Whiterun"), width=2.0, height=2.4,
                   reveal={FIRST: 0.0, **{k: 7.2 + 0.2 * i for i, k in enumerate(REST)}}, gone={FIRST: 5.2}),
    ),
    # The province from above, for the markers of a save already started and the switch.
    "map": dict(mood=MORNING, near=(-12, 12, -12, 12), lens=30, seconds=8.8, exposure=0.2,
                path=[(0, -5.0, -42.0, 156000, -5.0, 3.5, -4000), (8.8, -5.0, -39.5, 149000, -5.0, 3.8, -4000)]),
    # Round the summit of the Throat of the World, then back to the south until the 108 Skyshards are in the picture;
    # they light up in a wave that leaves the summit on a hit of the theme (63.39 s of the film) and ends on its loudest (68.62 s).
    "throat": dict(
        mood=NIGHT, near=(4, 24, -24, -4), lens=22, seconds=23.0, aurora=True, soft=0.45,
        path=[(0, 14.25, -13.95, 38200, 13.25, -12.75, 39700), (5.9, 12.30, -14.60, 40800, 13.25, -12.70, 39300),
              (8.0, 9.50, -29.0, 60000, 9.50, -4.00, 20000), (11.3, 4.60, -73.0, 104000, 4.20, 33.0, -4000),
              (23, 3.00, -82.0, 112000, 2.80, 46.0, -4000)],
        beams=dict(width=4.0, height=4.5, reveal=WAVE),
    ),
}
