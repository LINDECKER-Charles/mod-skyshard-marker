"""Constants and places shared by the shots, the renderer and the film; needs neither Blender nor NumPy."""
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SCENE = ROOT / "work" / "video" / "scene"
S = 0.01  # Blender units per game unit
CELL = 4096 * S
FPS = 30
SIZE = (1920, 804)  # 2.39:1, between the black bars of the 1920x1080 film

DATA = json.loads((SCENE / "world.json").read_text(encoding="utf-8"))
TIMING = json.loads((Path(__file__).resolve().parents[1] / "film" / "timing.json").read_text(encoding="utf-8"))
SHARDS = DATA["shards"]
X0, Y1 = DATA["x0"], DATA["y1"]


def sun_vector(azimuth, elevation):
    """Towards the sun; azimuth clockwise from north, degrees."""
    a, e = math.radians(azimuth), math.radians(elevation)
    return math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)


def key(shard):
    return shard["hold"], int(shard["objective"])
