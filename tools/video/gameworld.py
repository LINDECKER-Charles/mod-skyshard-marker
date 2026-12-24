"""Readers of what tools/video/GameWorld exports: references of the outdoor cells, their base objects, the landscape."""
import json
import struct
from pathlib import Path

import numpy as np

WORLD = Path(__file__).resolve().parents[2] / "work" / "video" / "world"
CELL = 4096
REFERENCE = np.dtype([("base", "<i4"), ("world", "<i4"), ("form", "<u4"), ("p", "<f4", 3), ("r", "<f4", 3), ("scale", "<f4")])


def bases():
    d = json.loads((WORLD / "bases.json").read_text(encoding="utf-8"))
    return d["objects"], d["landTextures"]


def references():
    return np.fromfile(WORLD / "references.bin", REFERENCE)


def rotation(r):
    """Matrices of game angles (radians, clockwise about each axis; Z is applied first to the axes, then Y, then X)."""
    r = np.atleast_2d(r).astype(np.float64)
    (sx, sy, sz), (cx, cy, cz) = np.sin(-r).T, np.cos(-r).T
    zero, one = np.zeros_like(sx), np.ones_like(sx)
    x = np.stack([one, zero, zero, zero, cx, -sx, zero, sx, cx], -1).reshape(-1, 3, 3)
    y = np.stack([cy, zero, sy, zero, one, zero, -sy, zero, cy], -1).reshape(-1, 3, 3)
    z = np.stack([cz, -sz, zero, sz, cz, zero, zero, zero, one], -1).reshape(-1, 3, 3)
    return x @ y @ z


def land():
    """{(x, y): dict(water, ground (4), colours (33, 33, 3), layers [(quadrant, texture, opacity (17, 17))])}"""
    data = (WORLD / "land.bin").read_bytes()
    count, at, cells = struct.unpack_from("<i", data)[0], 4, {}
    for _ in range(count):
        x, y, water, *ground = struct.unpack_from("<iif4i", data, at)
        at += 28
        colours = np.frombuffer(data, np.uint8, 33 * 33 * 3, at).reshape(33, 33, 3)
        at += 33 * 33 * 3
        layers = []
        for _ in range(struct.unpack_from("<i", data, at)[0]):
            quadrant, texture = struct.unpack_from("<ii", data, at + 4)
            layers.append((quadrant, texture, np.frombuffer(data, np.uint8, 289, at + 12).reshape(17, 17)))
            at += 297
        at += 4
        cells[x, y] = dict(water=water, ground=ground, colours=colours, layers=layers)
    assert at == len(data)
    return cells
