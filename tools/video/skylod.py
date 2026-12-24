"""Readers of the Skyrim SE distant-object files: object LOD (.bto), tree LOD (.btt) and its type list (.lst).

They complete tools/visuals/nif.py, which reads the LE meshes of Skyshards: the SE object LOD packs its vertices in
BSSubIndexTriShape blocks (NIF 20.2.0.7, user 12, BS 100). Only what a render needs is read; every block is delimited
by the sizes of the header, and a vertex layout other than the one of the vanilla LOD stops the build.
"""
import struct
from pathlib import Path

import numpy as np

_HEADER = (0x14020007, 1, 12, 100)
_AV_SIZE = 72  # NiAVObject without extra data: name, extra count, controller, flags, transform, collision
_VERTEX = [("p", "<f4", 3), ("bx", "<f4"), ("uv", "<f2", 2), ("n", "u1", 4), ("t", "u1", 4)]
_LAYOUTS = {  # vertex descriptor -> layout
    0x0001_B000_0065_0407: np.dtype(_VERTEX),  # position, UV, normal, tangent
    0x0003_B000_0765_0408: np.dtype([*_VERTEX, ("c", "u1", 4)]),  # the same with vertex colours
}


def read_bto(path):
    """[(vertices in world units, UV, triangles, texture file name)] of one object LOD tile."""
    d = Path(path).read_bytes()
    p = d.index(b"\n") + 1
    version, endian, user, nblocks, bs = struct.unpack_from("<IBIII", d, p)
    if (version, endian, user, bs) != _HEADER:
        raise ValueError(f"{path}: not a Skyrim SE NIF")
    p += 17
    for _ in range(3):
        p += 1 + d[p]
    ntypes, = struct.unpack_from("<H", d, p)
    p += 2
    types = []
    for _ in range(ntypes):
        n, = struct.unpack_from("<I", d, p)
        types.append(d[p + 4:p + 4 + n].decode())
        p += 4 + n
    kinds = struct.unpack_from(f"<{nblocks}H", d, p)
    p += 2 * nblocks
    sizes = struct.unpack_from(f"<{nblocks}I", d, p)
    p += 4 * nblocks
    nstrings, _ = struct.unpack_from("<II", d, p)
    p += 8
    for _ in range(nstrings):
        n, = struct.unpack_from("<I", d, p)
        p += 4 + n
    p += 4 + 4 * struct.unpack_from("<I", d, p)[0]

    starts = np.cumsum([p, *sizes])
    shapes = []
    for kind, start in zip(kinds, starts):
        if types[kind & 0x7FFF] in ("BSSubIndexTriShape", "BSTriShape"):
            shape = _shape(path, d, int(start))
            if shape is not None:
                shapes.append((*shape, _texture(d, starts, int(start))))
    return shapes


def _texture(d, starts, p):
    """File name of the diffuse texture of the shape at p: shape -> lighting shader -> texture set."""
    extra, = struct.unpack_from("<I", d, p + 4)
    shader, = struct.unpack_from("<i", d, p + 4 * extra + _AV_SIZE + 16 + 4)
    p = int(starts[shader])
    extra, = struct.unpack_from("<I", d, p + 8)  # shader type, name, extra data
    texture_set, = struct.unpack_from("<i", d, p + 12 + 4 * extra + 4 + 8 + 16)  # controller, flags, UV offset and scale
    p = int(starts[texture_set]) + 4
    n, = struct.unpack_from("<I", d, p)
    return d[p + 4:p + 4 + n].decode().lower().replace("/", "\\").rsplit("\\", 1)[-1]


def _shape(path, d, p):
    extra, = struct.unpack_from("<I", d, p + 4)
    p += 4 * extra
    t = np.array(struct.unpack_from("<3f", d, p + 16))
    r = np.array(struct.unpack_from("<9f", d, p + 28)).reshape(3, 3)
    scale, = struct.unpack_from("<f", d, p + 64)
    p += _AV_SIZE + 16 + 12  # bounding sphere; skin, shader, alpha
    desc, ntri, nvert, size = struct.unpack_from("<QHHI", d, p)
    p += 16
    if size == 0:
        return None
    layout = _LAYOUTS.get(desc)
    if layout is None or size != nvert * layout.itemsize + ntri * 6:
        raise ValueError(f"{path}: vertex layout {desc:#x} is not read")
    v = np.frombuffer(d, layout, nvert, p)
    tri = np.frombuffer(d, "<u2", 3 * ntri, p + size - 6 * ntri).reshape(-1, 3)
    return v["p"] @ (r * scale).T + t, v["uv"].astype(np.float32), tri.astype(np.int32)


def read_tree_types(path):
    """{type index: (width, height, (u0, v0, u1, v1))} of the tree billboards."""
    d = Path(path).read_bytes()
    n, = struct.unpack_from("<I", d, 0)
    rows = struct.iter_unpack("<i6fI", d[4:4 + 32 * n])
    return {i: (w, h, (u0, v0, u1, v1)) for i, w, h, u0, v0, u1, v1, _ in rows}


def read_btt(path):
    """Trees of one tile: array of (type index, x, y, z, rotation, scale) in world units."""
    d = Path(path).read_bytes()
    ntypes, = struct.unpack_from("<I", d, 0)
    p, out = 4, []
    for _ in range(ntypes):
        kind, count = struct.unpack_from("<iI", d, p)
        p += 8
        a = np.frombuffer(d, "<f4", 8 * count, p).reshape(-1, 8)[:, :5]
        out.append(np.column_stack([np.full(count, kind, np.float32), a]))
        p += 32 * count
    return np.concatenate(out) if out else np.zeros((0, 6), np.float32)
