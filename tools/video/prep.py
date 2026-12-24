"""Turns the extracted game files into the arrays and textures the Blender scenes load (work/video/scene/).

    python -I tools/video/prep.py [terrain|places|objects|trees|textures|shard ...]    (default: every step, in parallel)

Inputs: work/game-assets/world (heights, water, map markers: tools/visuals/build.py), work/video/assets (LOD meshes and
textures, landscape textures, sky: see README.md), docs/original/mapping.csv and the Skyshard meshes of
work/skyrim-se-skyshards. Everything stays under work/ (gitignored).
"""
import json
import re
import sys
from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(Path(__file__).resolve().parent), str(ROOT / "tools" / "visuals")]
import game  # noqa: E402
import nif  # noqa: E402
import skylod  # noqa: E402

ASSETS = ROOT / "work" / "video" / "assets"
SCENE = ROOT / "work" / "video" / "scene"
SKYSHARDS = ROOT / "work" / "skyrim-se-skyshards" / "Data"
LOD = ASSETS / "meshes" / "terrain" / "tamriel"
LANDSCAPE = ("snow01", "snow02", "rocks01", "tundra01", "tundra02", "pineforest01", "fieldgrass01", "dirt02",
             "tundrarocks01", "snowrocks01")


def terrain():
    g = game.Game(ROOT / "work" / "game-assets")
    w = g.world
    x0, y1, n = w["cellMin"]["x"], w["cellMax"]["y"] + 1, 256 // 4
    cols, rows = w["width"] // 32, w["height"] // 32
    atlas = Image.new("RGB", (cols * n, rows * n), (70, 74, 70))
    tiles = [(int(m[1]), int(m[2]), p) for p in sorted((ASSETS / "textures/terrain/tamriel").glob("tamriel.4.*.dds"))
             if (m := re.fullmatch(r"tamriel\.4\.(-?\d+)\.(-?\d+)\.dds", p.name))]
    with ThreadPoolExecutor(16) as pool:  # opening the files is the slow part
        for (tx, ty, _), im in zip(tiles, pool.map(lambda t: Image.open(t[2]).convert("RGB"), tiles)):
            atlas.paste(im, ((tx - x0) * n, (y1 - ty - 4) * n))
    atlas.save(SCENE / "terrain_colour.png", compress_level=1)
    np.save(SCENE / "heights.npy", g.heights)
    level = np.full((rows, cols), w["defaultWaterHeight"], np.float32)
    for key, v in w["cellWaterHeights"].items():
        cx, cy = map(int, key.split(","))
        level[w["cellMax"]["y"] - cy, cx - x0] = v
    np.save(SCENE / "water.npy", level)
    return f"{len(tiles)} colour tiles"


def places():
    w = json.loads((ROOT / "work/game-assets/world/world.json").read_text(encoding="utf-8"))
    rows = game.load_mapping(ROOT / "docs" / "original" / "mapping.csv")
    (SCENE / "world.json").write_text(json.dumps({
        "x0": w["cellMin"]["x"], "y1": w["cellMax"]["y"] + 1, "mapMarkers": w["mapMarkers"],
        "shards": [{"hold": r["hold"], "objective": r["objective_index"], "riddle": r["objective_text"], "x": r["x"],
                    "y": r["y"], "z": r["z"]} for r in rows],
    }, indent=1), encoding="utf-8")
    return f"{len(rows)} Skyshards"


def objects():
    """Buildings use the atlas of the LOD, rocks a mountain texture that repeats: they are kept as two meshes."""
    parts = {}
    for p in sorted((LOD / "objects").glob("*.bto")):
        for v, uv, t, texture in skylod.read_bto(p):
            verts, uvs, tris = parts.setdefault({"tamriel.objects.dds": "atlas", "mountainslab02.dds": "rock"}[texture],
                                                ([], [], []))
            tris.append(t + sum(map(len, verts)))
            verts.append(v.astype(np.float32))
            uvs.append(uv)
    for name, (verts, uvs, tris) in parts.items():
        np.savez(SCENE / f"objects_{name}.npz", v=np.concatenate(verts), uv=np.concatenate(uvs), t=np.concatenate(tris))
    return ", ".join(f"{n}: {sum(map(len, x[0]))} vertices" for n, x in parts.items())


def trees():
    out, skipped = [], 0
    for p in sorted((LOD / "trees").glob("*.btt")):
        if p.read_bytes()[:4] == b"\x04\x22\x4d\x18":  # left LZ4-compressed by the extraction: a handful of edge trees
            skipped += 1
            continue
        out.append(skylod.read_btt(p))
    kinds = skylod.read_tree_types(LOD / "trees" / "tamriel.lst")
    a = np.concatenate(out)
    np.savez(SCENE / "trees.npz", trees=a, kinds=np.array([[k, *v[:2], *v[2]] for k, v in kinds.items()], np.float32))
    return f"{len(a)} trees, {skipped} edge tiles skipped"


def textures():
    def png(src, dst, size=None, mode="RGBA"):
        im = Image.open(src).convert(mode)
        if size:
            im = im.resize(size, Image.Resampling.LANCZOS)
        im.save(SCENE / f"{dst}.png", compress_level=1)

    for t in LANDSCAPE:
        png(ASSETS / f"textures/landscape/{t}.dds", f"land_{t}", mode="RGB")
        png(ASSETS / f"textures/landscape/{t}_n.dds", f"land_{t}_n", mode="RGB")
    png(ASSETS / "textures/terrain/tamriel/objects/tamriel.objects.dds", "objects", mode="RGB")
    for kind in ("", "_n"):
        png(ASSETS / f"textures/landscape/mountains/mountainslab02{kind}.dds", f"rock{kind}", mode="RGB")
    png(ASSETS / "textures/terrain/tamriel/trees/tamrieltreelod.dds", "trees")
    png(ASSETS / "textures/water/defaultwater.dds", "water_n", mode="RGB")
    for s in ("skyrimaurorastreak01", "skyrimaurorastreak02", "skyrimauroraswirl01", "skyrimgalaxy", "skystars", "masser_full",
              "secunda_full", "skyrimcloudsupper01", "skyrimcloudsupper02", "skyrimcloudshorizon01", "skyrimcloudslower02",
              "skyrimclouds01"):
        png(ASSETS / f"textures/sky/{s}.dds", f"sky_{s}")
    for s in ("d", "n", "g", "b", "e", "fx"):
        png(SKYSHARDS / f"Textures/Deadmano/Skyshards/Skyshard_{s}.dds", f"shard_{s}")


def shard():
    shapes = nif.read(SKYSHARDS / "Meshes/Deadmano/Skyshards/Skyshard.nif").shapes
    out = {}
    for s in shapes:
        out |= {f"{s.name}_v": s.vertices, f"{s.name}_n": s.normals, f"{s.name}_uv": s.uv, f"{s.name}_c": s.colors,
                f"{s.name}_t": s.triangles}
    np.savez(SCENE / "shard.npz", **{k: v for k, v in out.items() if v is not None})


STEPS = {f.__name__: f for f in (terrain, places, objects, trees, textures, shard)}


def run(step):
    return STEPS[step]() or "done"


def main():
    steps = sys.argv[1:] or list(STEPS)
    SCENE.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(len(steps)) as pool:
        for step, result in zip(steps, pool.map(run, steps)):
            print(f"{step}: {result}", flush=True)


if __name__ == "__main__":
    main()
