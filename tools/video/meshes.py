"""Full models of the game for Blender: extracts the NIF files the outdoor cells use and turns each into one .npz.

    python tools/video/meshes.py models             every model of the outdoor cells, of the grass and of the snow covers
    python tools/video/meshes.py textures FILE      the textures named in FILE, one path a line

A cached model holds, for each visible shape: vertices in the space of the model, normals, UV, vertex colours, triangles,
and its material in `shapes` (JSON). PyNifly does the reading; its folder comes from the Skyrim AI Toolkit.
"""
import json
import os
import re
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gameworld  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / "work" / "video"
FILES, CACHE = WORK / "assets", WORK / "models"
SKYSHARDS = ROOT / "work" / "skyrim-se-skyshards" / "Data"
EXTRACTOR = ROOT / "tools" / "visuals" / "GameAssets" / "bin" / "Release" / "net10.0" / "GameAssets.exe"
TOOLKIT = Path.home() / "AppData" / "Local" / "SkyrimAIToolkit"
HIDDEN = 1


def norm(path, folder):
    """Path of the archives: lowercase, forward slashes, from meshes/ or textures/."""
    p = path.lower().replace("\\", "/").strip("/ \0")
    p = re.sub(r"^(data/)", "", p)
    return p if p.startswith(folder + "/") else f"{folder}/{p}"


def extract(paths):
    """Those not extracted yet, from the game's archives; returns the paths that are in none."""
    missing = sorted(p for p in set(paths) if not (FILES / p).exists())
    for i in range(0, len(missing), 250):  # the command line holds 32,000 characters
        part = [f"^{re.escape(p)}$" for p in missing[i:i + 250]]
        subprocess.run([str(EXTRACTOR), "extract", "--out", str(FILES), *part], cwd=ROOT, capture_output=True, check=False)
    return [p for p in missing if not (FILES / p).exists()]


def compress(paths):
    """Turns the uncompressed textures into BC3, in the working copies: the graphics card has no room for hundreds of them."""
    folders = {}
    for p in paths:
        file = FILES / p
        if file.is_file() and file.suffix == ".dds" and file.read_bytes()[84:88] not in (b"DXT1", b"DXT5"):
            folders.setdefault(file.parent, []).append(file)
    tool = json.loads((TOOLKIT / "toolkit.json").read_text(encoding="utf-8-sig"))["tools"]["texconv"]
    for folder, files in folders.items():
        listing = folder / "texconv.txt"
        listing.write_text("\n".join(map(str, files)), encoding="utf-8")
        subprocess.run([tool, "-nologo", "-f", "BC3_UNORM", "-y", "-o", str(folder), "-flist", str(listing)],
                       capture_output=True, check=True)
        listing.unlink()


def textures(paths):
    """Makes the textures ready for Blender; returns those that are in no archive."""
    paths = {p for p in paths if p != "textures/"}
    absent = extract(paths)
    compress(paths)
    return absent


def cache_path(model):
    return CACHE / (norm(model, "meshes")[len("meshes/"):-len(".nif")].replace("/", "__") + ".npz")


def source(model):
    """Skyshards' own models and those of the game."""
    p = norm(model, "meshes")
    own = SKYSHARDS / p
    return own if own.exists() else FILES / p


def _ancestors(shape):
    chain, node = [], shape.parent
    while node is not None and len(chain) < 40:
        chain.append(node)
        node = node.parent
    return chain


SCROLLS = {6: 0, 8: 1, 20: 0, 22: 1}  # controlled variables of the effect and lighting shaders: offsets along U and V


def _scroll(shader):
    """How far the texture slides in a second, along U and V."""
    speed, c = [0.0, 0.0], shader.controller
    while c is not None:
        p, side = c.properties, SCROLLS.get(getattr(c.properties, "controlledVariable", None))
        data = getattr(getattr(c, "interpolator", None), "data", None)
        keys = getattr(data, "keys", None)
        if side is not None and keys and p.stopTime > p.startTime:
            speed[side] = (keys[-1].value - keys[0].value) / (p.stopTime - p.startTime)
        c = getattr(c, "next_controller", None)
    return speed


def _material(shape):
    sh, a = shape.shader, shape.alpha_property if shape.has_alpha_property else None
    p = sh.properties
    kind = {"BSEffectShaderProperty": "effect", "BSWaterShaderProperty": "water"}.get(shape.shader_block_name, "lighting")
    m = dict(kind=kind, textures={k: norm(v, "textures") for k, v in shape.textures.items() if v},
             scroll=_scroll(sh), uv=[p.UV_Offset_U, p.UV_Offset_V, p.UV_Scale_U, p.UV_Scale_V], clamp=int(p.textureClampMode))
    if a is not None:
        m["alpha"] = dict(flags=int(a.properties.flags), threshold=int(a.properties.threshold))
    if kind != "water":
        m |= dict(two_sided=bool(sh.flag_double_sided), vertex_colours=bool(sh.flag_vertex_colors),
                  vertex_alpha=bool(sh.flag_vertex_alpha), decal=bool(sh.flag_decal))
    if kind == "lighting":
        m |= dict(type=int(p.Shader_Type), glow=bool(sh.flag_glow_map), emits=bool(sh.flag_own_emit),
                  emissive=list(p.Emissive_Color), emissive_mult=p.Emissive_Mult, specular=p.Spec_Str if sh.flag_specular else 0.0,
                  gloss=p.Glossiness, tree=bool(sh.flag_tree_anim), alpha_value=p.Alpha)
    elif kind == "effect":
        m |= dict(colour=list(p.baseColor), scale=p.baseColorScale,
                  grey=[bool(sh.flag_greyscale_color), bool(sh.flag_greyscale_alpha)],
                  falloff=[p.falloffStartAngle, p.falloffStopAngle, p.falloffStartOpacity, p.falloffStopOpacity])
    return m


def convert(model):
    """(model, None) once cached, or (model, reason)."""
    out = cache_path(model)
    if out.exists():
        return model, None
    sys.path.insert(0, str(next(TOOLKIT.glob("tools/pynifly-*/io_scene_nifly"))))
    from pyn.pynifly import NifFile
    try:
        nif = NifFile(str(source(model)))
        kept, switches = [], {}
        for shape in nif.shapes:
            chain = _ancestors(shape)
            if any((n.flags or 0) & HIDDEN for n in [shape, *chain]) or "editormarker" in (shape.name or "").lower() \
                    or any("editormarker" in (n.name or "").lower() for n in chain) or not len(shape.verts) or shape.shader is None:
                continue
            branch = shape
            for n in chain:  # a switch shows one of its children: the most detailed is the one near the camera
                if n.blockname == "NiSwitchNode":
                    side = switches.setdefault(n.id, {})
                    side[branch.id] = side.get(branch.id, 0) + len(shape.verts)
                    kept.append((shape, chain, (n.id, branch.id)))
                    break
                branch = n
            else:
                kept.append((shape, chain, None))
        arrays, shapes = {}, []
        for shape, chain, side in kept:
            if side and side[1] != max(switches[side[0]], key=switches[side[0]].get):
                continue
            rot, move = np.eye(3), np.zeros(3)
            for n in ([shape] if not shape.has_skin_instance else []) + chain:
                x = n.transform
                r = np.array([list(row) for row in x.rotation]) * x.scale
                rot, move = r @ rot, r @ move + np.array(list(x.translation))
            v, i = np.array(shape.verts, np.float32), len(shapes)
            arrays[f"v{i}"] = (v @ rot.T + move).astype(np.float32)
            arrays[f"t{i}"] = np.array(shape.tris, np.int32).reshape(-1, 3)
            if shape.normals:
                n = np.array(shape.normals, np.float32) @ rot.T
                arrays[f"n{i}"] = (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)).astype(np.float32)
            if shape.uvs:
                arrays[f"uv{i}"] = np.array(shape.uvs, np.float32)
            if shape.colors:
                arrays[f"c{i}"] = np.array(shape.colors, np.float32)
            shapes.append(dict(name=shape.name, **_material(shape)))
        out.parent.mkdir(parents=True, exist_ok=True)
        np.savez(out, shapes=json.dumps(shapes), **arrays)
        return model, None
    except Exception as e:  # noqa: BLE001  one unreadable model must not stop the thousands of others; it is reported
        return model, f"{type(e).__name__}: {e}"


def models():
    objects, land = gameworld.bases()
    used = np.unique(gameworld.references()["base"])
    names = {objects[i]["model"] for i in used if objects[i]["model"]}
    names |= {o["material"]["model"] for o in objects if o["material"] and o["material"]["model"]}
    names |= {g["model"] for t in land for g in t["grass"] or [] if g["model"]}
    names = sorted({n for n in names if n.lower().endswith(".nif")}, key=str.lower)
    absent = extract(norm(n, "meshes") for n in names if source(n) == FILES / norm(n, "meshes"))
    print(len(names), "models;", len(absent), "in no archive:", absent[:8])
    todo = [n for n in names if source(n).exists()]
    with ProcessPoolExecutor(min(12, os.cpu_count())) as pool:
        failed = [(m, why) for m, why in pool.map(convert, todo, chunksize=16) if why]
    print(len(todo) - len(failed), "converted,", len(failed), "failed:", failed[:6])


def main():
    if sys.argv[1] == "models":
        models()
    else:
        wanted = [norm(line, "textures") for line in Path(sys.argv[2]).read_text().split("\n") if line.strip()]
        print(len(wanted), "textures;", "absent:", textures(wanted)[:10])


if __name__ == "__main__":
    main()
