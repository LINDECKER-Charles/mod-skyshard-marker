"""Minimal reader of Skyrim (LE, NIF 20.2.0.7 / user 12 / BS 83) meshes: what a still render of a static needs.

Reads the scene graph (NiNode / BSFadeNode transforms and children) and, for each NiTriShape, its NiTriShapeData
(vertices, normals, tangents, bitangents, UVs, vertex colours, triangles), its shader (BSLightingShaderProperty with
its BSShaderTextureSet, or BSEffectShaderProperty) and its NiAlphaProperty. Every other block is skipped by the size
the header gives it; every parsed block must end exactly on that size, so a layout misread fails loudly instead of
returning garbage. Controllers (animations) are ignored: the render is a still.
"""
import struct
from dataclasses import dataclass, field

import numpy as np

VERSION, USER_VERSION, BS_VERSION = 0x14020007, 12, 83

# BSLightingShaderProperty "Skyrim Shader Type" → size of its trailing type-specific fields.
_LIGHTING_TAIL = {0: 0, 1: 4, 2: 0, 3: 0, 4: 0, 5: 12, 6: 12, 7: 8, 11: 20, 14: 16, 16: 4}


@dataclass
class Lighting:
    shader_type: int
    flags1: int
    flags2: int
    uv_offset: tuple
    uv_scale: tuple
    textures: list
    emissive: tuple
    emissive_mult: float
    alpha: float
    glossiness: float
    specular: tuple
    specular_strength: float
    extra: tuple  # type-specific fields (multilayer parallax: inner thickness, refraction, inner scale u/v, env)


@dataclass
class Effect:
    flags1: int
    flags2: int
    uv_offset: tuple
    uv_scale: tuple
    source: str
    falloff: tuple  # start angle, stop angle, start opacity, stop opacity (cosines and opacities)
    emissive: tuple  # RGBA
    emissive_mult: float
    greyscale: str


@dataclass
class Alpha:
    flags: int
    threshold: int

    @property
    def blend(self):
        return bool(self.flags & 1)

    @property
    def src_dst(self):
        return (self.flags >> 1) & 15, (self.flags >> 5) & 15


@dataclass
class Shape:
    name: str
    vertices: np.ndarray  # (n, 3) in the mesh's root space (node transforms applied)
    normals: np.ndarray | None
    tangents: np.ndarray | None
    bitangents: np.ndarray | None
    uv: np.ndarray | None  # (n, 2)
    colors: np.ndarray | None  # (n, 4)
    triangles: np.ndarray  # (m, 3) int
    shader: Lighting | Effect | None
    alpha: Alpha | None


@dataclass
class Nif:
    shapes: list = field(default_factory=list)


class _Reader:
    def __init__(self, data, pos=0):
        self.d, self.p = data, pos

    def take(self, fmt):
        v = struct.unpack_from("<" + fmt, self.d, self.p)
        self.p += struct.calcsize("<" + fmt)
        return v if len(v) > 1 else v[0]

    def array(self, dtype, count):
        a = np.frombuffer(self.d, dtype=dtype, count=count, offset=self.p)
        self.p += a.nbytes
        return a.copy()

    def sized_string(self):
        n = self.take("I")
        s = self.d[self.p:self.p + n].decode("latin-1")
        self.p += n
        return s

    def short_string(self):
        n = self.take("B")
        s = self.d[self.p:self.p + n]
        self.p += n
        return s


def read(path):
    data = open(path, "rb").read()
    head = data.index(b"\n")
    if not data[:head].startswith(b"Gamebryo File Format, Version 20.2.0.7"):
        raise ValueError(f"{path}: not a NIF 20.2.0.7 file")
    r = _Reader(data, head + 1)
    version, endian, user, nblocks, bsver = r.take("IBIII")
    if (version, endian, user, bsver) != (VERSION, 1, USER_VERSION, BS_VERSION):
        raise ValueError(f"{path}: NIF {version:#x} user {user} BS {bsver}: only Skyrim LE (BS 83) is read")
    for _ in range(3):  # export info: author, process script, export script
        r.short_string()
    types = [r.sized_string() for _ in range(r.take("H"))]
    kinds = [types[i & 0x7FFF] for i in r.array("<u2", nblocks)]
    sizes = r.array("<u4", nblocks)
    nstrings, _ = r.take("II")
    strings = [r.sized_string() for _ in range(nstrings)]
    if r.take("I"):
        raise ValueError(f"{path}: NIF groups are not supported")
    offsets = [r.p + int(o) for o in np.concatenate(([0], np.cumsum(sizes, dtype=np.int64)))]
    if offsets[-1] + 8 > len(data):  # footer: roots
        raise ValueError(f"{path}: truncated")
    return _Parser(path, data, kinds, offsets, strings).parse()


class _Parser:
    def __init__(self, path, data, kinds, offsets, strings):
        self.path, self.data, self.kinds, self.offsets, self.strings = path, data, kinds, offsets, strings
        self.cache = {}

    def string(self, r):
        i = r.take("i")
        return self.strings[i] if i >= 0 else ""

    def block(self, i):
        if i not in self.cache:
            r = _Reader(self.data, self.offsets[i])
            parse = getattr(self, "_" + self.kinds[i], None)
            if parse is None:
                raise ValueError(f"{self.path}: block {i} ({self.kinds[i]}) is not read")
            self.cache[i] = parse(r)
            if r.p != self.offsets[i + 1]:
                raise ValueError(f"{self.path}: block {i} {self.kinds[i]} read {r.p - self.offsets[i]} bytes, "
                                 f"header says {self.offsets[i + 1] - self.offsets[i]}")
        return self.cache[i]

    def parse(self):
        r = _Reader(self.data, self.offsets[-1])
        roots = [r.take("i") for _ in range(r.take("I"))]
        nif = Nif()
        for root in roots:
            self._walk(root, np.eye(4), nif)
        return nif

    def _walk(self, i, parent, nif):
        if i < 0:
            return
        kind = self.kinds[i]
        if kind in ("NiNode", "BSFadeNode"):
            node = self.block(i)
            world = parent @ node["transform"]
            for child in node["children"]:
                self._walk(child, world, nif)
        elif kind == "NiTriShape":
            nif.shapes.append(self._shape(i, parent))

    # ------------------------------------------------------------------ blocks
    def _net(self, r):
        name = self.string(r)
        r.array("<i4", r.take("I"))  # extra data
        r.take("i")  # controller
        return name

    def _av(self, r):
        name = self._net(r)
        r.take("I")  # flags
        t = np.array(r.take("3f"))
        rot = np.array(r.take("9f")).reshape(3, 3)
        scale = r.take("f")
        r.take("i")  # collision object
        m = np.eye(4)
        m[:3, :3] = rot * scale
        m[:3, 3] = t
        return name, m

    def _NiNode(self, r):
        name, m = self._av(r)
        children = r.array("<i4", r.take("I")).tolist()
        r.array("<i4", r.take("I"))  # effects
        return {"name": name, "transform": m, "children": children}

    _BSFadeNode = _NiNode

    def _NiTriShape(self, r):
        name, m = self._av(r)
        data, skin = r.take("ii")
        nmat = r.take("I")
        r.array("<i4", 2 * nmat)  # material names, extra data
        r.take("i")  # active material
        r.take("B")  # material needs update
        shader, alpha = r.take("ii")
        if skin >= 0:
            raise ValueError(f"{self.path}: skinned shapes are not supported")
        return {"name": name, "transform": m, "data": data, "shader": shader, "alpha": alpha}

    def _NiTriShapeData(self, r):
        r.take("i")  # group id
        n = r.take("H")
        r.take("BB")  # keep / compress flags
        verts = r.array("<f4", 3 * n).reshape(n, 3) if r.take("B") else None
        flags = r.take("H")  # BS data flags: bit 0 = one UV set, bit 12 = tangents
        r.take("I")  # material CRC
        normals = tangents = bitangents = None
        if r.take("B"):
            normals = r.array("<f4", 3 * n).reshape(n, 3)
            if flags & 0x1000:
                tangents = r.array("<f4", 3 * n).reshape(n, 3)
                bitangents = r.array("<f4", 3 * n).reshape(n, 3)
        r.take("4f")  # bounding sphere
        colors = r.array("<f4", 4 * n).reshape(n, 4) if r.take("B") else None
        uv = r.array("<f4", 2 * n).reshape(n, 2) if flags & 1 else None
        r.take("H")  # consistency
        r.take("i")  # additional data
        ntri = r.take("H")
        r.take("I")  # number of triangle points
        tris = r.array("<u2", 3 * ntri).reshape(ntri, 3).astype(np.int64) if r.take("B") else np.zeros((0, 3), int)
        for _ in range(r.take("H")):  # match groups
            r.array("<u2", r.take("H"))
        return {"vertices": verts, "normals": normals, "tangents": tangents, "bitangents": bitangents,
                "uv": uv, "colors": colors, "triangles": tris}

    def _BSLightingShaderProperty(self, r):
        shader_type = r.take("I")
        self._net(r)
        f1, f2 = r.take("II")
        uv_offset, uv_scale = r.take("2f"), r.take("2f")
        texset = r.take("i")
        emissive, emissive_mult = r.take("3f"), r.take("f")
        r.take("I")  # texture clamp mode
        alpha, _refraction, gloss = r.take("3f")
        specular, spec_strength = r.take("3f"), r.take("f")
        r.take("2f")  # lighting effects 1, 2
        tail = _LIGHTING_TAIL.get(shader_type)
        if tail is None:
            raise ValueError(f"{self.path}: shader type {shader_type} is not read")
        extra = r.take(f"{tail // 4}f") if tail else ()
        textures = self.block(texset) if texset >= 0 else []
        return Lighting(shader_type, f1, f2, uv_offset, uv_scale, textures, emissive, emissive_mult, alpha, gloss,
                        specular, spec_strength, extra if isinstance(extra, tuple) else (extra,))

    def _BSShaderTextureSet(self, r):
        return [r.sized_string() for _ in range(r.take("i"))]

    def _BSEffectShaderProperty(self, r):
        self._net(r)
        f1, f2 = r.take("II")
        uv_offset, uv_scale = r.take("2f"), r.take("2f")
        source = r.sized_string()
        r.take("4B")  # clamp mode, lighting influence, env map min LOD, unused
        falloff = r.take("4f")
        emissive, mult = r.take("4f"), r.take("f")
        r.take("f")  # soft falloff depth
        return Effect(f1, f2, uv_offset, uv_scale, source, falloff, emissive, mult, r.sized_string())

    def _NiAlphaProperty(self, r):
        self._net(r)
        return Alpha(r.take("H"), r.take("B"))

    def _shape(self, i, parent):
        s = self.block(i)
        world = parent @ s["transform"]
        d = self.block(s["data"])
        rot = world[:3, :3]
        lin = rot / np.cbrt(np.linalg.det(rot))  # rotation only, for directions

        def direction(v):
            if v is None:
                return None
            v = v @ lin.T
            return v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-12)

        verts = d["vertices"] @ rot.T + world[:3, 3]
        return Shape(s["name"], verts, direction(d["normals"]), direction(d["tangents"]), direction(d["bitangents"]),
                     d["uv"], d["colors"], d["triangles"],
                     self.block(s["shader"]) if s["shader"] >= 0 else None,
                     self.block(s["alpha"]) if s["alpha"] >= 0 else None)
