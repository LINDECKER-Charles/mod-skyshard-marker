"""Camera of each shot, frame by frame, and where it sees the Skyshards: NumPy only, so that the film can be laid out
without Blender."""
import json
import math

import numpy as np

from scene import CELL, FPS, ROOT, S, SHARDS, SIZE, key
from shots import SHOTS, START

SENSOR = 36.0
CRYSTAL_TOP = (0.0, 0.0, 0.72)  # of the hero shot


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


def monotone(keys, t):
    """Cubic through the keys that never overshoots them (Fritsch-Carlson), for the paths with sudden climbs."""
    k = np.array(keys, float)
    x, y = k[:, 0], k[:, 1:]
    h, d = np.diff(x)[:, None], np.diff(y, axis=0) / np.diff(x)[:, None]
    m = np.zeros_like(y)
    with np.errstate(divide="ignore", invalid="ignore"):
        w0, w1 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]
        inner = (w0 + w1) / (w0 / d[:-1] + w1 / d[1:])
    m[1:-1] = np.where(d[:-1] * d[1:] > 0, inner, 0.0)
    m[0], m[-1] = d[0], d[-1]
    t = np.clip(t, x[0], x[-1])
    i = np.clip(np.searchsorted(x, t, "right") - 1, 0, len(x) - 2)
    u = (t - x[i]) / (x[i + 1] - x[i])
    w = x[i + 1] - x[i]
    return ((1 + 2 * u) * (1 - u) ** 2 * y[i] + u * (1 - u) ** 2 * w * m[i]
            + u * u * (3 - 2 * u) * y[i + 1] - u * u * (1 - u) * w * m[i + 1])


def length(shot):
    return round(shot["seconds"] * FPS)


def fly(shot):
    """Eye and aim of each frame, from the keys of the shot."""
    if not shot.get("soft"):
        return [spline(shot["path"], f / FPS) for f in range(length(shot))]
    reach = round(shot["soft"] * FPS)
    k = np.array([monotone(shot["path"], f / FPS) for f in range(-3 * reach, length(shot) + 3 * reach)])
    kernel = np.exp(-0.5 * (np.arange(-3 * reach, 3 * reach + 1) / reach) ** 2)
    kernel /= kernel.sum()
    return np.stack([np.convolve(c, kernel, "valid") for c in k.T], -1)


def around_crystal(shot):
    """Around the crystal: close, then back and aside, to leave room for the title on its right."""
    k = np.array([spline(shot["orbit"], f / FPS) for f in range(length(shot))])
    a, d, h, z, side = np.radians(k[:, 0]), *k[:, 1:].T
    zero = np.zeros_like(a)
    eye = np.stack([np.sin(a) * d, -np.cos(a) * d, h], -1)
    return eye, np.stack([zero, zero, z], -1) + np.stack([np.cos(a), np.sin(a), zero], -1) * side[:, None]


def camera(shot):
    """Eye and aim of every frame, in scene units: two (frames, 3) arrays."""
    if shot.get("orbit"):
        return around_crystal(shot)
    k = np.asarray(fly(shot)) * ([CELL, CELL, S] * 2)
    return k[:, :3], k[:, 3:]


def tracks(name):
    """For each frame, the compass heading of the camera and, for each Skyshard, its place in the picture (0..1 from the
    top left, null behind the camera), its distance in game units and its bearing."""
    shot = SHOTS[name]
    p = np.array([CRYSTAL_TOP] if shot.get("orbit") else [(s["x"] * S, s["y"] * S, s["z"] * S) for s in SHARDS])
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
    reveal = shot.get("beams", {}).get("reveal", {})
    return {"fps": FPS, "start": START[name], "born": [round(reveal.get(key(s), 0.0), 3) for s in SHARDS], "frames": frames}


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
