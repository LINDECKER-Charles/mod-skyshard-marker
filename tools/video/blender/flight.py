"""Camera of each shot, frame by frame, and where it sees the Skyshards: NumPy only, so that the film can be laid out
without Blender."""
import json
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from scene import CELL, FPS, ROOT, S, SHARDS, SIZE  # noqa: E402
from shots import SHOTS  # noqa: E402
from support import land_height  # noqa: E402

SENSOR = 36.0


def spline(keys, t):
    """Natural cubic spline through the camera keys."""
    k = np.array(keys, float)
    x, y = k[:, 0], k[:, 1:]
    h = np.diff(x)
    n = len(x)
    a = np.eye(n)
    b = np.zeros_like(y)
    for i in range(1, n - 1):
        a[i, i - 1:i + 2] = h[i - 1], 2 * (h[i - 1] + h[i]), h[i]
        b[i] = 6 * ((y[i + 1] - y[i]) / h[i] - (y[i] - y[i - 1]) / h[i - 1])
    m = np.linalg.solve(a, b)
    i = np.clip(np.searchsorted(x, t, "right") - 1, 0, n - 2)
    d0, d1, w = t - x[i], x[i + 1] - t, h[i]
    return ((m[i] * d1 ** 3 + m[i + 1] * d0 ** 3) / (6 * w) + (y[i] / w - m[i] * w / 6) * d1
            + (y[i + 1] / w - m[i + 1] * w / 6) * d0)


def length(shot):
    return round(shot["seconds"] * FPS)


def walk_heights(shot, k):
    """Heights above the landscape turned into heights, on a ground without its bumps, as a walker's head."""
    x, y = (k[:, i] / S for i in (0, 1))
    ground = land_height(x, y)
    reach = round(0.45 * FPS)
    kernel = np.exp(-0.5 * (np.arange(-3 * reach, 3 * reach + 1) / reach) ** 2)
    ground = np.convolve(np.pad(ground, 3 * reach, "edge"), kernel / kernel.sum(), "valid")
    return (ground + k[:, 2] / S) * S


def camera(shot):
    """Eye and aim of every frame, in scene units: two (frames, 3) arrays."""
    k = np.array([spline(shot["path"], f / FPS) for f in range(length(shot))])
    at = shot.get("about")
    if not at:
        k = k * ([CELL, CELL, S] * 2)
        return k[:, :3], k[:, 3:]
    k = k * S
    origin = np.array([at["x"], at["y"], at["z"]]) * S
    k[:, :2] += origin[:2]
    k[:, 3:] += origin
    k[:, 2] = walk_heights(shot, k) if shot.get("walk") else k[:, 2] + origin[2]
    return k[:, :3], k[:, 3:]


def tracks(name):
    """For each frame, the compass heading of the camera and, for each Skyshard, its place in the picture (0..1 from the
    top left, null behind the camera), its distance in game units and its bearing."""
    shot = SHOTS[name]
    p = np.array([(s["x"] * S, s["y"] * S, s["z"] * S) for s in SHARDS])
    fx, aspect = shot["lens"] / SENSOR, SIZE[0] / SIZE[1]
    frames = []
    for eye, aim in zip(*camera(shot)):
        ahead = (aim - eye) / np.linalg.norm(aim - eye)
        right = np.cross(ahead, (0, 0, 1))
        right /= np.linalg.norm(right)
        v = p - eye
        depth, x, y = v @ ahead, v @ right, v @ np.cross(right, ahead)
        safe = np.where(depth > 0, depth, 1)
        frames.append({
            "heading": round(math.degrees(math.atan2(ahead[0], ahead[1])) % 360, 3),
            "x": [round(float(q), 5) if d > 0 else None for q, d in zip(0.5 + fx * x / safe, depth)],
            "y": [round(float(q), 5) if d > 0 else None for q, d in zip(0.5 - fx * aspect * y / safe, depth)],
            "d": [round(float(q)) for q in np.linalg.norm(v, axis=1) / S],
            "bearing": [round(math.degrees(math.atan2(q[0], q[1])) % 360, 2) for q in v],
        })
    return {"fps": FPS, "frames": frames}


def main():
    out = ROOT / "work" / "video" / "tracks"
    out.mkdir(parents=True, exist_ok=True)
    for name in SHOTS:
        t = tracks(name)
        (out / f"{name}.json").write_text(json.dumps(t, separators=(",", ":")), encoding="utf-8")
        seen = [sum(x is not None and 0.03 < x < 0.97 and 0.03 < y < 0.97 for x, y in zip(f["x"], f["y"])) for f in t["frames"]]
        print(f"{name}: {len(seen)} frames, Skyshards in the picture each second: {seen[::FPS]}")


if __name__ == "__main__":
    main()
