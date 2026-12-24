"""What each Skyshard stands on in the real world: rays cast down through its foot onto the landscape and the full models.

    python tools/video/support.py        writes work/video/world/support.json and prints the table

`gap`: units between the foot of the crystal and the highest surface under it, negative when it is sunk in. `worst`: the
largest one on the rim of the foot; on a slope, a side of the crystal hangs in the air by that much.
"""
import csv
import functools
import json

import numpy as np

import gameworld
import meshes
from gameworld import CELL

HEIGHTS = np.load(meshes.WORK / "scene" / "heights.npy", mmap_mode="r")
_PLACE = json.loads((meshes.WORK / "scene" / "world.json").read_text(encoding="utf-8"))
X0, Y1 = _PLACE["x0"], _PLACE["y1"]


def land_height(x, y):
    """Height of the landscape, on the two triangles the game draws in each 128-unit square (their diagonal alternates)."""
    c, r = (np.asarray(x) / CELL - X0) * 32, np.asarray(y) / CELL * 32
    c0, r0 = np.floor(c).astype(int), np.floor(r).astype(int)
    u, v = c - c0, r - r0
    at = lambda i, j: HEIGHTS[Y1 * 32 - 1 - (r0 + j), c0 + i]  # noqa: E731
    sw, se, nw, ne = at(0, 0), at(1, 0), at(0, 1), at(1, 1)
    even = (c0 + r0) % 2 == 0
    a = np.where(u > v, sw + u * (se - sw) + v * (ne - se), sw + v * (nw - sw) + u * (ne - nw))
    b = np.where(u + v < 1, sw + u * (se - sw) + v * (nw - sw), ne + (1 - u) * (nw - ne) + (1 - v) * (se - ne))
    return np.where(even, a, b)


@functools.lru_cache(maxsize=None)
def solid(model):
    """(triangles (n, 3, 3), radius) of a model, without its effects, water and leaves."""
    path = meshes.cache_path(model)
    if not path.exists():
        return np.zeros((0, 3, 3), np.float32), 0.0
    d = np.load(path)
    parts = [d[f"v{i}"][d[f"t{i}"]] for i, s in enumerate(json.loads(str(d["shapes"])))
             if s["kind"] == "lighting" and not s.get("tree")]
    tri = np.concatenate(parts) if parts else np.zeros((0, 3, 3), np.float32)
    return tri, float(np.linalg.norm(tri.reshape(-1, 3), axis=1).max()) if len(tri) else 0.0


def hits(tri, x, y):
    """Heights at which the vertical line through (x, y) crosses the triangles."""
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
    ok = np.abs(d) > 1e-6
    a, b, c, d = a[ok], b[ok], c[ok], d[ok]
    u = ((b[:, 1] - c[:, 1]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (y - c[:, 1])) / d
    v = ((c[:, 1] - a[:, 1]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (y - c[:, 1])) / d
    inside = (u >= 0) & (v >= 0) & (u + v <= 1)
    return (u * a[:, 2] + v * b[:, 2] + (1 - u - v) * c[:, 2])[inside]


def surfaces(objects, refs, x, y, reach=60.0):
    """[(height, what)] of the surfaces crossed at (x, y), near ones only."""
    found = [(float(land_height(x, y)), "landscape")]
    for q in refs:
        model = objects[q["base"]]["model"]
        if not model or not model.lower().endswith(".nif"):
            continue
        tri, radius = solid(model)
        if len(tri) and np.hypot(q["p"][0] - x, q["p"][1] - y) <= radius * q["scale"] + reach:
            world = tri @ (gameworld.rotation(q["r"])[0].T * q["scale"]) + q["p"]
            found += [(float(z), objects[q["base"]]["id"]) for z in hits(world, x, y)]
    return found


def main():
    objects, _ = gameworld.bases()
    refs = gameworld.references()
    refs = refs[refs["world"] == 0]
    mine = np.array(["skyshard" in (o["model"] or "").lower() for o in objects])
    crystal = next(i for i, o in enumerate(objects) if o["id"] == "DMN_Skyshard")
    foot, _ = solid(objects[crystal]["model"])
    low = foot.reshape(-1, 3)
    low = low[low[:, 2] < low[:, 2].min() + 0.15 * np.ptp(low[:, 2])]
    print("crystal: height %.0f to %.0f, foot radius %.0f" % (foot[..., 2].min(), foot[..., 2].max(), np.hypot(*low[:, :2].T).max()))
    names = {int(r["ref_formkey"][:6], 16): r for r in csv.DictReader(
        open(meshes.ROOT / "docs" / "original" / "mapping.csv", encoding="utf-8-sig"))}
    rows, around = [], refs[~mine[refs["base"]]]
    for q in refs[refs["base"] == crystal]:
        near = around[np.linalg.norm(around["p"][:, :2] - q["p"][:2], axis=1) < 9000]
        base = q["p"][2] + low[:, 2].min()
        best = []
        for dx, dy in ((0, 0), (14, 0), (-14, 0), (0, 14), (0, -14)):
            under = [s for s in surfaces(objects, near, q["p"][0] + dx, q["p"][1] + dy) if s[0] <= q["p"][2] + 45]
            if under:
                best.append((base - max(under)[0], max(under)[1]))
        gap, what = sorted(best)[len(best) // 2]
        rim = []
        for a in np.radians(np.arange(0, 360, 45)):
            x, y = q["p"][0] + 17 * np.sin(a), q["p"][1] + 17 * np.cos(a)
            rim.append(base - max(z for z, _ in surfaces(objects, near, x, y) if z <= q["p"][2] + 45))
        m = names[int(q["form"]) & 0xFFFFFF]
        rows.append(dict(hold=m["hold"], objective=m["objective_index"], gap=round(float(gap), 1), on=what,
                         worst=round(float(max(rim)), 1), angle=float(np.degrees(q["r"][2])), p=[float(v) for v in q["p"]], riddle=m["objective_text"]))
    (gameworld.WORLD / "support.json").write_text(json.dumps(rows, indent=1), encoding="utf-8")
    rows.sort(key=lambda r: r["gap"])
    for r in rows:
        if abs(r["gap"]) > 25:
            print(f"{r['hold']:11}{r['objective']:>4} gap {r['gap']:7.1f} on {r['on'][:38]:40}{r['riddle'][:60]}")
    g = np.array([r["gap"] for r in rows])
    print(len(rows), "Skyshards; standing within 25 units:", int((np.abs(g) <= 25).sum()), "| on the bare landscape:",
          sum(r["on"] == "landscape" for r in rows), "| on an object:", sum(r["on"] != "landscape" for r in rows),
          "| rim sunk in all around:", sum(r["worst"] <= 0 for r in rows))


if __name__ == "__main__":
    main()
