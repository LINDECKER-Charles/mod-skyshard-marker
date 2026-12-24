"""The shots of the film: place, light, camera path.

Camera keys: (second, x, y, z, target x, target y, target z). With `about`, they are game units from that Skyshard; with
`walk`, z is the height above the landscape instead. Otherwise x and y are cells of the game's grid and z game units.
`area` = (x0, x1, y0, y1): the cells shown with everything the game puts in them; the distant landscape takes over beyond.
"""
from scene import FPS, SHARDS, TIMING, key, sun_vector

DAWN = dict(
    sun=sun_vector(72, 13), sun_energy=8.0, sun_colour=(1.0, 0.62, 0.36), sun_angle=1.0,
    fog=0.0013, fog_base=-135.0, fog_height=13.0, haze=0.00020,
    fog_colour=(0.36, 0.44, 0.58), glow_colour=(1.75, 0.98, 0.50), glow_power=7.0, glow_mix=0.85,
    sky_mid=(0.26, 0.36, 0.55), sky_top=(0.07, 0.13, 0.27), clouds=0.85, cloud_colour=(0.52, 0.50, 0.56),
    ambient=1.9, water=(0.010, 0.022, 0.030),
)
GOLD = dict(
    sun=sun_vector(262, 15), sun_energy=6.5, sun_colour=(1.0, 0.74, 0.46), sun_angle=1.0,
    fog=0.0005, fog_base=-60.0, fog_height=26.0, haze=0.00019,
    fog_colour=(0.36, 0.42, 0.52), glow_colour=(1.25, 0.80, 0.45), glow_power=5.0, glow_mix=0.8,
    sky_mid=(0.30, 0.42, 0.62), sky_top=(0.09, 0.17, 0.34), clouds=0.8, cloud_colour=(0.62, 0.60, 0.64),
    ambient=1.7, water=(0.012, 0.028, 0.040),
)
NIGHT = dict(
    sun=sun_vector(165, 34), sun_energy=3.4, sun_colour=(0.55, 0.72, 1.0), sun_angle=0.8,
    fog=0.0006, fog_base=-60.0, fog_height=30.0, haze=0.00021,
    fog_colour=(0.012, 0.026, 0.050), glow_colour=(0.030, 0.055, 0.09), glow_power=4.0, glow_mix=0.6,
    sky_mid=(0.006, 0.014, 0.034), sky_top=(0.002, 0.004, 0.012), stars=0.9, clouds=0.0, cloud_colour=(0, 0, 0),
    ambient=1.6, water=(0.004, 0.010, 0.020), ground_value=1.35, ground_saturation=0.95, crystal=0.9, lamps=1.5,
)
DAY = GOLD | dict(sun_energy=6.0, sun_colour=(1.0, 0.88, 0.70), haze=0.00012, fog=0.0003, ambient=1.7)

AURORA = [  # azimuth, span, distance, base, height, colour, strength
    (-8, 190, 5200, -300, 2500, (0.02, 0.95, 0.30), 0.13),
    (-30, 150, 6800, -200, 3000, (0.02, 0.75, 0.50), 0.10),
    (14, 120, 4300, -250, 1800, (0.05, 0.90, 0.22), 0.08),
]


def place(hold, objective):
    return next(s for s in SHARDS if key(s) == (hold, objective))


SHACK, CLEARING, FALLS = place("Eastmarch", 10), place("The Rift", 60), place("Whiterun", 50)
ARCH, ICEBERG = place("Hjaalmarch", 20), place("Winterhold", 50)
LADY, STABLES, SUMMIT = place("Falkreath", 90), place("Whiterun", 160), place("Whiterun", 100)

CUES = TIMING["cues"]
WALK = next(c["at"] for c in TIMING["clips"] if c["shot"] == "walk")


def seconds(name):
    """Length of a shot: up to the last picture that the film takes from it."""
    return max(c["from"] + c["until"] - c["at"] for c in TIMING["clips"] if c["shot"] == name) + 2 / FPS


# The mod shows the markers of a hold once its first Skyshard is absorbed: one is missing in each, the first of the film.
FIRST = {("Eastmarch", 60), ("Falkreath", 10), ("Haafingar", 10), ("Hjaalmarch", 10), ("The Pale", 10), ("The Reach", 10),
         ("The Rift", 10), ("Whiterun", 10), ("Winterhold", 10)}

SHOTS = {
    # Three places, first without the mod, then with it: the same camera goes on.
    "river": dict(
        mood=DAWN | dict(sun=sun_vector(292, 33), glow_mix=0.6, ambient=2.2), area=(27, 32, -1, 5), about=SHACK, lens=30, exposure=0.55,
        path=[(0, -1500, -1650, 420, 500, 700, 120), (3.6, -840, -930, 300, 120, 200, 60), (5.9, -560, -640, 215, 20, 40, 45)]),
    "autumn": dict(
        mood=GOLD | dict(sun=sun_vector(205, 24)), area=(36, 41, -23, -18), about=CLEARING, lens=30, exposure=0.7,
        path=[(0, -980, -420, 260, 60, 60, 90), (3.6, -640, -760, 230, 20, 30, 60)]),
    "falls": dict(
        mood=GOLD | dict(sun=sun_vector(118, 34), ambient=3.2), area=(6, 11, -8, -3), about=FALLS, lens=28, exposure=0.4,
        path=[(0, 1500, 260, 760, -420, 60, -60), (3.6, 1050, -60, 560, -220, 40, -30)]),
    # A ruined stone frame in the marsh of Morthal, and an iceberg of the Sea of Ghosts.
    "marsh": dict(
        mood=DAWN | dict(sun=sun_vector(112, 36), fog=0.0009, ambient=2.4), area=(-13, -8, 15, 20), about=ARCH, lens=30, exposure=0.9,
        path=[(0, 143, -500, 285, 18, 0, 58), (1.9, 137, -397, 250, 15, 0, 48)]),
    "ice": dict(
        mood=DAWN | dict(sun=sun_vector(150, 18), fog=0.0009), area=(35, 40, 24, 29), about=ICEBERG, lens=28, exposure=0.5,
        path=[(0, -770, 855, 330, 0, 0, 120), (1.9, -777, 564, 300, 0, 0, 100)]),
    # The Lady Stone: the Skyshard above the lake, close, then back and aside to leave room for the title.
    "hero": dict(
        mood=GOLD | dict(sun=sun_vector(303, 13)), area=(-10, -5, -17, -12), about=LADY, lens=40, exposure=0.6,
        path=[(0, 150, -95, 62, 0, 0, 30), (3.6, 260, -190, 88, 0, 0, 46), (5.4, 330, -250, 104, 34, 52, 58),
              (9.1, 395, -330, 122, 62, 92, 66)]),
    # Up to the stables of Whiterun, with the compass.
    "walk": dict(
        mood=DAY | dict(sun=sun_vector(214, 33)), area=(2, 8, -6, 0), about=STABLES, walk=True, lens=26, exposure=0.6,
        absorbed=CUES["absorbed"] - WALK,
        path=[(0, -2300, -3000, 170, -300, -200, 420), (3.0, -900, -2500, 205, 60, 0, 330), (5.6, 180, -1500, 170, 60, 0, 160),
              (7.8, 170, -520, 225, 0, 0, 60), (9.0, 120, -300, 262, 0, 0, 35), (10.9, 105, -262, 266, 0, 0, 32)]),
    # The map of the game is drawn with its distant landscape: so is this one.
    "map": dict(mood=DAY | dict(sun=sun_vector(118, 27), ambient=0.9), lens=30, exposure=0.2,
                path=[(0, 3.0, -21.0, 70000, 2.8, -2.0, -4000), (3.7, -3.6, -37.5, 138000, -3.8, 3.0, -4000)]),
    # The Throat of the World by night.
    "summit": dict(
        mood=NIGHT, area=(11, 16, -15, -10), about=SUMMIT, lens=24, aurora=True, exposure=0.5,
        path=[(0, -139, -299, 90, 0, 0, 40), (4.2, -100, -713, 230, 0, 40, 80), (10.8, 358, -1250, 470, 20, 60, 150)]),
}
for name, shot in SHOTS.items():
    shot["seconds"] = seconds(name)
