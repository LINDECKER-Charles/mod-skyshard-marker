"""Grass of the game: the plants that its landscape textures carry, scattered with the density, the slopes and the sizes
of their records. The game draws them near the player only; here, near the path of the camera."""
import json
import math

import bpy
import numpy as np

import meshes
from cells import build_mesh
from scene import CELL, S

STEP = 128  # units between two points of the landscape
PER_SQUARE = 12.0  # tries in each square, for a density of 100
FULL, FADED = 1700.0, 6200.0  # units from the camera: every plant, then fewer and fewer


def slopes(land, x, y):
    """Heights and normals of the landscape at (x, y), game units."""
    from support import land_height
    z = land_height(x, y)
    n = np.stack([land_height(x - 24, y) - land_height(x + 24, y), land_height(x, y - 24) - land_height(x, y + 24),
                  np.full(len(x), 48.0)], -1)
    return z, n / np.linalg.norm(n, axis=1, keepdims=True)


def scatter(land, area, eyes, rng):
    """{grass id: (record, positions, normals)} around the camera."""
    eyes, found = np.asarray(eyes)[:, :2] / S, {}
    for x in range(area[0], area[1]):
        for y in range(area[2], area[3]):
            corner = np.array([x, y]) * 4096.0
            if (x, y) not in land.cells or np.linalg.norm(eyes - corner - 2048, axis=1).min() > FADED + 2900:
                continue
            water = land.cells[x, y]["water"]
            for q, (textures, w) in enumerate(land.weights(x, y)):
                for layer, texture in enumerate(textures):
                    for g in (land.textures[texture]["grass"] or []) if texture >= 0 else []:
                        n = rng.poisson(PER_SQUARE * g["density"] / 100 * 256)
                        p = rng.uniform(0, 16, (n, 2))
                        i, f = p.astype(int), p % 1
                        at = lambda a, b: w[i[:, 1] + b, i[:, 0] + a, layer]  # noqa: B023, E731
                        amount = (at(0, 0) * (1 - f[:, 0]) + at(1, 0) * f[:, 0]) * (1 - f[:, 1]) + (
                            at(0, 1) * (1 - f[:, 0]) + at(1, 1) * f[:, 0]) * f[:, 1]
                        p = corner + (p + [16 * (q & 1), 16 * (q >> 1)]) * STEP
                        far = np.sqrt(((p[:, None] - eyes[None]) ** 2).sum(-1)).min(1)
                        chance = np.clip((FADED - far) / (FADED - FULL), 0, 1) ** 1.5
                        p = p[rng.uniform(size=n) < np.clip(amount * 1.4 - 0.25, 0, 1) * chance]
                        z, normal = slopes(land, p[:, 0], p[:, 1])
                        steep = np.degrees(np.arccos(np.clip(normal[:, 2], -1, 1)))
                        keep = (steep >= g["minSlope"]) & (steep <= g["maxSlope"])
                        rule, gap = g["waterRule"], g["unitsFromWater"]
                        if rule.startswith("Above"):
                            keep &= z > water + gap
                        elif rule.startswith("Below"):
                            keep &= z < water - gap
                        found.setdefault(g["id"], (g, [], []))
                        found[g["id"]][1].append(np.column_stack([p, z])[keep])
                        found[g["id"]][2].append(normal[keep])
    return {k: (g, np.concatenate(p), np.concatenate(n)) for k, (g, p, n) in found.items() if sum(map(len, p))}


def grow(land, area, eyes, materials, link):
    """One mesh for each kind of plant: it stands on the slope and takes the light of the ground under it."""
    rng = np.random.default_rng(60748)
    total = 0
    for name, (g, p, normal) in scatter(land, area, eyes, rng).items():
        d = np.load(meshes.cache_path(g["model"]))
        shapes = json.loads(str(d["shapes"]))
        meshes.textures(f for s in shapes for f in s["textures"].values())
        turn = rng.uniform(0, 2 * math.pi, len(p))
        size = 1 + rng.uniform(-1, 1, len(p)) * g["heightRange"]
        shade = 1 + rng.uniform(-1, 0.35, len(p)) * g["colorRange"]
        side = np.stack([np.cos(turn), np.sin(turn), np.zeros(len(p))], -1)
        side -= normal * (side * normal).sum(1, keepdims=True)
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        axes = np.stack([side, np.cross(normal, side), normal], 1) * size[:, None, None]
        for i, s in enumerate(shapes):
            v, t, uv = d[f"v{i}"], d[f"t{i}"], d[f"uv{i}"].copy()
            uv[:, 1] = 1 - uv[:, 1]
            n, k = len(p), len(v)
            verts = (np.einsum("vj,pjk->pvk", v, axes) + p[:, None]) * S
            tris = (t[None] + (np.arange(n) * k)[:, None, None]).reshape(-1, 3)
            colour = np.ones((n, k, 4), np.float32)
            colour[..., :3] = shade[:, None, None]
            me = build_mesh(name, verts.reshape(-1, 3), tris, np.tile(uv, (n, 1)), np.clip(colour, 0, 1).reshape(-1, 4),
                            np.repeat(normal, k, 0))
            me.materials.append(materials.of({**s, "tree": False, "two_sided": True, "specular": 0.0, "plant": True}))
            o = bpy.data.objects.new(f"Grass {name}", me)
            o.visible_shadow = False
            link(o)
        total += len(p)
    print(f"{total} plants", flush=True)
