"""Software render of the Skyshard of Skyshards (Deadmano, GPL-3.0-or-later) from its own mesh and textures.

Source: a clone of https://github.com/Deadmano/skyrim-se-skyshards (default work/skyrim-se-skyshards, gitignored),
files pinned by SHA-256 in SOURCES; nothing of it is versioned here, only the rendered PNGs.

The NIF holds two copies of one crystal cluster: `SkyshardBase` (BSLightingShaderProperty, multilayer parallax:
diffuse, normal map with specular mask in alpha, glow map, inner layer) and `SkyshardGlow`, a slightly larger shell
(BSEffectShaderProperty, additive) streaked by `Skyshard_fx.dds` in the emissive cyan of the shader. The render
approximates those shaders: no engine is emulated.

Pipeline: perspective projection, per-triangle rasterization into a G-buffer (depth, triangle, perspective-correct
barycentrics) at SS times the output size, deferred shading of every covered sample, additive shell, box-filter
downsample, then a bloom of the emissive light (sum of iterated box blurs). All of it is float numpy in a fixed order:
the same inputs give the same bytes.

Used by render.py. Alone, `python -I tools/visuals/skyshard.py` writes a few preview angles to work/skyshard-preview/.
"""
import hashlib
import math
import sys
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import nif  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
CLONE = ROOT / "work" / "skyrim-se-skyshards"
REVISION = "286ebe7"  # Deadmano/skyrim-se-skyshards revision the hashes below were taken from
MESH = "Data/Meshes/Deadmano/Skyshards/Skyshard.nif"
TEXTURES = "Data/Textures/Deadmano/Skyshards/"
SOURCES = {
    MESH: "bc28d27f0ef29dd0c53c2c7f34a17fa6e8928a7352fffb1e1e7b6dd9cbb8edf0",
    TEXTURES + "Skyshard_d.dds": "c1ac1e67f2ec06018da7af1fb1bbe957c5127a57bc5541dd4ded7f42fe66187f",
    TEXTURES + "Skyshard_n.dds": "1a8e729dc51dafdd861828ece2ea7791bef115090439f0607235d95e0233e8bc",
    TEXTURES + "Skyshard_g.dds": "a4428ec6d639ec9ff47b92add25ff5fd2f5dc83a959224e40007d0e73bd15393",
    TEXTURES + "Skyshard_e.dds": "77b040253e378dcdd6d79a13874ebd71bd01b00c77c557c34143830317ae7898",
    TEXTURES + "Skyshard_b.dds": "7dfa9356f4f932fd695dfacda888fafa5f940f0ea74c98a57b72e913b877387c",
    TEXTURES + "Skyshard_fx.dds": "07c07701324abc12db4cbc864114eece7ca8d463b77b5c335e0a7fcb6bd272f7",
}

SS = 4  # supersampling per axis


def _unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _box(a, r, axis):
    """Box blur of radius r along an axis, zero outside, by cumulative sum."""
    if r < 1:
        return a
    pad = [(0, 0)] * a.ndim
    pad[axis] = (r + 1, r)
    c = np.cumsum(np.pad(a, pad), axis=axis, dtype=np.float64)
    n = a.shape[axis]
    hi = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=axis)
    lo = np.take(c, np.arange(0, n), axis=axis)
    return ((hi - lo) / (2 * r + 1)).astype(np.float32)


def box_radius(sigma):
    """Radius of the three box passes that approximate a Gaussian of this sigma (support: 3 radii)."""
    return max(1, round(math.sqrt(4 * sigma * sigma + 1) / 2 - 0.5))


def blur(a, sigma):
    """Gaussian-like blur (three box passes per axis) of an (h, w, c) array, zero outside it."""
    r = box_radius(sigma)
    for _ in range(3):
        a = _box(_box(a, r, 0), r, 1)
    return a


@dataclass
class Texture:
    data: np.ndarray  # (h, w, 4) float32, 0..1

    def sample(self, uv):
        """Bilinear, wrapped; uv (..., 2) with v going down the image as in the NIF."""
        h, w = self.data.shape[:2]
        x = uv[..., 0] * w - 0.5
        y = uv[..., 1] * h - 0.5
        x0, y0 = np.floor(x), np.floor(y)
        fx, fy = (x - x0)[..., None], (y - y0)[..., None]
        x0 = x0.astype(np.int64) % w
        y0 = y0.astype(np.int64) % h
        x1, y1 = (x0 + 1) % w, (y0 + 1) % h
        d = self.data
        top = d[y0, x0] * (1 - fx) + d[y0, x1] * fx
        bottom = d[y1, x0] * (1 - fx) + d[y1, x1] * fx
        return top * (1 - fy) + bottom * fy


class Model:
    """The Skyshard mesh and its textures, read from a clone of Deadmano's repository after checking their hashes."""

    def __init__(self, clone=CLONE):
        self.clone = Path(clone)
        for rel, digest in SOURCES.items():
            path = self.clone / rel
            if not path.is_file():
                raise SystemExit(f"{path} missing: clone https://github.com/Deadmano/skyrim-se-skyshards "
                                 f"(revision {REVISION}) into {self.clone}")
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise SystemExit(f"{path}: SHA-256 differs from the pinned revision {REVISION}")
        shapes = {s.name: s for s in nif.read(self.clone / MESH).shapes}
        self.base, self.shell = shapes["SkyshardBase"], shapes["SkyshardGlow"]
        if not isinstance(self.base.shader, nif.Lighting) or not isinstance(self.shell.shader, nif.Effect):
            raise SystemExit(f"{MESH}: unexpected shaders")
        self.base_tangents = self._face_tangents(self.base)

    def texture(self, nif_path):
        name = nif_path.replace("\\", "/").rsplit("/", 1)[-1]
        im = Image.open(self.clone / TEXTURES / name)
        im.load()
        return Texture(np.asarray(im.convert("RGBA"), dtype=np.float32) / 255)

    @cached_property
    def maps(self):
        t = self.base.shader.textures
        return {"diffuse": self.texture(t[0]), "normal": self.texture(t[1]), "glow": self.texture(t[2]),
                "env": self.texture(t[4]), "inner": self.texture(t[6]), "fx": self.texture(self.shell.shader.source)}

    @staticmethod
    def _face_tangents(shape):
        """Per-face tangent (dP/du) and bitangent (dP/dv) from positions and UVs."""
        p = shape.vertices[shape.triangles]
        t = shape.uv[shape.triangles]
        e1, e2 = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]
        d1, d2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]
        det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
        det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
        tan = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / det
        bit = (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / det
        return _unit(tan), _unit(bit)

    @cached_property
    def centre(self):
        lo, hi = self.base.vertices.min(0), self.shell.vertices.max(0)
        return (lo + hi) / 2


@dataclass(frozen=True)
class Camera:
    yaw: float = 35.0  # degrees around the vertical axis, 0 = looking along +y
    pitch: float = 12.0  # degrees above the horizon
    fov: float = 26.0  # vertical field of view, degrees

    def basis(self):
        a, b = math.radians(self.yaw), math.radians(self.pitch)
        forward = np.array([math.sin(a) * math.cos(b), math.cos(a) * math.cos(b), -math.sin(b)])
        right = _unit(np.cross(forward, [0, 0, 1]))
        up = np.cross(right, forward)
        return forward, right, up


@dataclass
class Shot:
    """A rendered Skyshard: premultiplied RGBA of the crystal and the light it sheds (bloom and shell streaks), on
    a canvas padded so that the light falls to zero inside it. The crystal's frame is centred on the canvas."""
    body: np.ndarray  # (h, w, 4) float, premultiplied
    light: np.ndarray  # (h, w, 3) float >= 0, unbounded

    @property
    def size(self):
        return self.body.shape[1], self.body.shape[0]

    def glow(self, gain=1.0):
        """Light as an opacity-like 0..1 value per channel (soft saturation)."""
        return 1 - np.exp(-self.light * gain)

    def resized(self, scale):
        """Smaller copy, resampled in premultiplied space (Lanczos, clipped): a big render reduced stays clean."""
        w, h = self.size
        size = (max(1, round(w * scale)), max(1, round(h * scale)))

        def rs(a):
            chans = [np.asarray(Image.fromarray(np.ascontiguousarray(a[..., i], np.float32), "F")
                                .resize(size, Image.Resampling.LANCZOS)) for i in range(a.shape[-1])]
            return np.clip(np.stack(chans, -1), 0, None)

        body = rs(self.body)
        body[..., 3] = np.clip(body[..., 3], 0, 1)
        body[..., :3] = np.minimum(body[..., :3], body[..., 3:4])
        return Shot(body.astype(np.float32), rs(self.light).astype(np.float32))

    def straight(self, gain=1.0):
        """RGBA image (straight alpha) for a transparent background: the light becomes a coloured haze."""
        a = self.body[..., 3:4]
        g = self.glow(gain)
        ga = g.max(-1, keepdims=True)
        alpha = a + ga * (1 - a)
        c = self.body[..., :3] + g * (1 - a)
        rgb = np.clip(c / np.maximum(alpha, 1e-6), 0, 1)
        return Image.fromarray(np.round(np.concatenate([rgb, np.clip(alpha, 0, 1)], -1) * 255).astype(np.uint8),
                               "RGBA")

    def paste(self, img, centre, gain=1.0):
        """Screen the light onto `img` (RGBA), then lay the crystal over it, the canvas centred on `centre`.

        Screen blending leaves the background untouched wherever there is no light."""
        w, h = self.size
        x0, y0 = round(centre[0] - w / 2), round(centre[1] - h / 2)
        bx0, by0 = max(0, -x0), max(0, -y0)
        bx1, by1 = min(w, img.width - x0), min(h, img.height - y0)
        if bx0 >= bx1 or by0 >= by1:
            return
        box = (x0 + bx0, y0 + by0, x0 + bx1, y0 + by1)
        dst = np.asarray(img.crop(box), dtype=np.float32) / 255
        body = self.body[by0:by1, bx0:bx1]
        g = self.glow(gain)[by0:by1, bx0:bx1]
        rgb = 1 - (1 - dst[..., :3]) * (1 - g)
        rgb = body[..., :3] + rgb * (1 - body[..., 3:4])
        alpha = body[..., 3:4] + dst[..., 3:4] * (1 - body[..., 3:4])
        out = np.concatenate([np.clip(rgb, 0, 1), alpha], -1)
        img.paste(Image.fromarray(np.round(out * 255).astype(np.uint8), "RGBA"), box[:2])


def _tonemap(rgb):
    """Soft shoulder above 0.8 for the crystal itself, so that its highlights saturate instead of clipping."""
    knee = 0.8
    over = np.maximum(rgb - knee, 0)
    return np.where(rgb > knee, knee + (1 - knee) * (1 - np.exp(-over / (1 - knee))), rgb)


BLOOM = ((1 / 120, 0.9), (1 / 40, 0.8), (1 / 14, 0.7))  # (sigma as a fraction of the frame width, weight)
CHUNK = 1 << 20  # samples shaded at once


class Renderer:
    def __init__(self, model):
        self.m = model
        self._cache = {}

    # ------------------------------------------------------------ geometry
    def _project(self, cam, size, margin):
        """Screen positions (px, at SS scale) and view depth of both meshes, the crystal fitted in the frame."""
        forward, right, up = cam.basis()
        c = self.m.centre
        radius = np.linalg.norm(self.m.shell.vertices - c, axis=1).max()
        dist = radius / math.sin(math.radians(cam.fov / 2))
        eye = c - forward * dist
        f = 1 / math.tan(math.radians(cam.fov / 2))

        def view(v):
            d = v - eye
            return d @ right, d @ up, d @ forward

        xs, ys, zs = view(self.m.shell.vertices)
        px, py = xs * f / zs, ys * f / zs
        w, h = size
        span = max((px.max() - px.min()) / (w * (1 - 2 * margin)), (py.max() - py.min()) / (h * (1 - 2 * margin)))
        cx, cy = (px.max() + px.min()) / 2, (py.max() + py.min()) / 2

        def screen(v):
            x, y, z = view(v)
            sx = ((x * f / z - cx) / span + w / 2) * SS
            sy = (h / 2 - (y * f / z - cy) / span) * SS
            return np.stack([sx, sy], 1), z

        return screen, eye

    @staticmethod
    def _rasterize(xy, z, tris, shape, depth_limit=None):
        """Nearest fragment per sample: (depth, triangle id, b0, b1) with perspective-correct barycentrics.

        With depth_limit, every fragment in front of it is returned instead (additive surfaces): a list of
        (triangle, ys, xs, b0, b1, b2) per triangle. Samples sit at pixel centres; a sample on a shared edge goes to
        the first triangle that covers it (strict depth test), so no gap and no double coverage."""
        h, w = shape
        depth = np.full((h, w), np.inf, np.float32)
        tri_id = np.full((h, w), -1, np.int32)
        bary = np.zeros((h, w, 2), np.float32)
        frags = []
        for t, (i0, i1, i2) in enumerate(tris):
            (x0, y0), (x1, y1), (x2, y2) = xy[i0], xy[i1], xy[i2]
            area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
            if abs(area) < 1e-9:
                continue
            xmin, xmax = max(int(math.floor(min(x0, x1, x2))), 0), min(int(math.ceil(max(x0, x1, x2))), w - 1)
            ymin, ymax = max(int(math.floor(min(y0, y1, y2))), 0), min(int(math.ceil(max(y0, y1, y2))), h - 1)
            if xmin > xmax or ymin > ymax:
                continue
            gx = np.arange(xmin, xmax + 1, dtype=np.float64) + 0.5
            gy = (np.arange(ymin, ymax + 1, dtype=np.float64) + 0.5)[:, None]
            w0 = ((x1 - gx) * (y2 - gy) - (x2 - gx) * (y1 - gy)) / area
            w1 = ((x2 - gx) * (y0 - gy) - (x0 - gx) * (y2 - gy)) / area
            w2 = 1 - w0 - w1
            inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
            if not inside.any():
                continue
            iz0, iz1, iz2 = 1 / z[i0], 1 / z[i1], 1 / z[i2]
            inv = w0 * iz0 + w1 * iz1 + w2 * iz2
            ys, xs = np.nonzero(inside)
            d = 1 / inv[ys, xs]
            b0, b1 = (w0 * iz0 / inv)[ys, xs], (w1 * iz1 / inv)[ys, xs]
            ys, xs = ys + ymin, xs + xmin
            if depth_limit is not None:
                keep = d < depth_limit[ys, xs]
                if keep.any():
                    frags.append((t, ys[keep], xs[keep], b0[keep], b1[keep], 1 - b0[keep] - b1[keep]))
                continue
            closer = d < depth[ys, xs]
            ys, xs = ys[closer], xs[closer]
            depth[ys, xs] = d[closer]
            tri_id[ys, xs] = t
            bary[ys, xs, 0], bary[ys, xs, 1] = b0[closer], b1[closer]
        return frags if depth_limit is not None else (depth, tri_id, bary)

    # ------------------------------------------------------------ shading
    def _shade(self, t, b, eye, light_dir):
        """Colour and emission of the crystal for samples on triangles t at barycentrics b (n, 3)."""
        base, maps, sh = self.m.base, self.m.maps, self.m.base.shader
        idx = base.triangles[t]
        b = b[..., None]

        def interp(attr):
            return (attr[idx] * b).sum(1)

        pos = interp(base.vertices)
        uv = interp(base.uv)
        n = _unit(interp(base.normals))
        vcol = interp(base.colors)
        view = _unit(eye - pos)
        n = np.where(((n * view).sum(1) < 0)[:, None], -n, n)  # inner sides seen through a gap: face the eye
        tan, bit = self.m.base_tangents[0][t], self.m.base_tangents[1][t]
        tan = _unit(tan - n * (tan * n).sum(1, keepdims=True))
        bit = _unit(bit - n * (bit * n).sum(1, keepdims=True))

        nm = maps["normal"].sample(uv)
        tn = nm[:, :3] * 2 - 1
        spec_mask = nm[:, 3:4]
        nrm = _unit(tan * tn[:, 0:1] - bit * tn[:, 1:2] + n * tn[:, 2:3])

        diffuse = maps["diffuse"].sample(uv)[:, :3] * vcol[:, :3]
        # Inner layer: the second texture seen deeper in the crystal, shifted along the view in tangent space.
        vt = np.stack([(view * tan).sum(1), (view * bit).sum(1), np.maximum((view * n).sum(1), 0.25)], 1)
        inner = maps["inner"].sample(uv * np.array(sh.extra[2:4]) - vt[:, :2] / vt[:, 2:3] * 0.06)[:, :3]
        glow = maps["glow"].sample(uv)[:, :3]

        key = _unit(np.array(light_dir, dtype=np.float64))
        fill = _unit(np.array([0.7, 0.2, 0.25]))
        rim = _unit(np.array([0.15, 0.9, 0.35]))
        lam = np.clip(nrm @ key, 0, 1)[:, None]
        lam_fill = np.clip(nrm @ fill, 0, 1)[:, None]
        spec = np.clip((nrm * _unit(view + key)).sum(1), 0, 1)[:, None] ** sh.glossiness
        spec2 = np.clip((nrm * _unit(view + fill)).sum(1), 0, 1)[:, None] ** (sh.glossiness * 0.5)
        nv = np.clip((nrm * view).sum(1), 0, 1)[:, None]
        fresnel = 0.06 + 0.94 * (1 - nv) ** 4
        refl = _unit(2 * (nrm * view).sum(1, keepdims=True) * nrm - view)
        env_uv = np.stack([0.5 + 0.5 * np.arctan2(refl[:, 0], refl[:, 1]) / math.pi, 0.5 - 0.5 * refl[:, 2]], 1)
        env = maps["env"].sample(env_uv)[:, :3]

        spec_col = np.array(sh.specular) * sh.specular_strength
        emis_col = np.array(sh.emissive) * sh.emissive_mult
        colour = (diffuse * (np.array([0.10, 0.13, 0.22]) + 1.25 * lam + 0.45 * lam_fill * np.array([0.65, 0.55, 1.0]))
                  + inner * np.array([0.25, 0.55, 1.0]) * 0.55 * (1 - fresnel)
                  + spec_mask * (spec * 2.2 + spec2 * 0.6) * (spec_col + 0.35)
                  + env * fresnel * sh.extra[4] * 1.6 * np.array([0.7, 0.85, 1.0])
                  + np.clip(nrm @ rim, 0, 1)[:, None] ** 3 * fresnel * np.array([0.35, 0.7, 1.0]) * 1.2)
        emission = glow * emis_col * 0.9 + glow * np.array([0.1, 0.45, 1.0]) * 0.35
        return colour + emission, emission

    def _streaks(self, screen, eye, depth, shape):
        """The glow shell: cyan streaks of Skyshard_fx added in front of the crystal (additive blend of its NIF)."""
        shell, fx, es = self.m.shell, self.m.maps["fx"], self.m.shell.shader
        sxy, sz = screen(shell.vertices)
        add = np.zeros(shape + (3,), np.float32)
        colour = np.array(es.emissive[:3]) * es.emissive_mult * es.emissive[3]
        for t, fy, fx_, b0, b1, b2 in self._rasterize(sxy, sz, shell.triangles, shape, depth_limit=depth - 0.01):
            b = np.stack([b0, b1, b2], 1)[..., None]
            idx = shell.triangles[t]
            uv = (shell.uv[idx][None] * b).sum(1)
            tex = fx.sample(uv * np.array(es.uv_scale) + np.array(es.uv_offset))
            nrm = _unit((shell.normals[idx][None] * b).sum(1))
            pos = (shell.vertices[idx][None] * b).sum(1)
            edge = 1 - np.abs((nrm * _unit(eye - pos)).sum(1))  # streaks read best on grazing sides
            val = tex[:, :3] * tex[:, 3:4] * colour * (0.5 + 0.9 * edge[:, None]) * 1.4
            np.add.at(add, (fy, fx_), val.astype(np.float32))
        return add

    def render(self, size, cam=Camera(), margin=0.08, exposure=1.0, light_dir=(-0.55, -0.35, 0.75)):
        """Shot of the crystal fitted in a `size` frame (px), on a canvas padded for its light."""
        key = (size, cam, margin, exposure, light_dir)
        if key in self._cache:
            return self._cache[key]
        w, h = size
        shape = (h * SS, w * SS)
        screen, eye = self._project(cam, size, margin)
        base = self.m.base

        xy, z = screen(base.vertices)
        depth, tri, bary = self._rasterize(xy, z, base.triangles, shape)
        ys, xs = np.nonzero(tri >= 0)
        hdr = np.zeros(shape + (3,), np.float32)
        bright = np.zeros(shape + (3,), np.float32)
        for s in range(0, len(ys), CHUNK):
            cy, cx = ys[s:s + CHUNK], xs[s:s + CHUNK]
            b0, b1 = bary[cy, cx, 0], bary[cy, cx, 1]
            colour, emission = self._shade(tri[cy, cx], np.stack([b0, b1, 1 - b0 - b1], 1), eye, light_dir)
            hdr[cy, cx] = colour * exposure
            bright[cy, cx] = (emission + np.maximum(colour - 0.9, 0) * 0.5) * exposure
        cover = (tri >= 0).astype(np.float32)
        add = self._streaks(screen, eye, depth, shape) * exposure

        def down(a):
            return a.reshape(h, SS, w, SS, *a.shape[2:]).mean((1, 3))

        pad = 3 * box_radius(w * max(s for s, _ in BLOOM)) + 2
        body = np.concatenate([np.clip(_tonemap(down(hdr)), 0, 1), down(cover)[..., None]], -1)
        streaks = down(add)
        source = np.pad(down(bright) + streaks * 0.6, ((pad, pad), (pad, pad), (0, 0)))
        light = np.pad(streaks, ((pad, pad), (pad, pad), (0, 0)))
        for sigma, weight in BLOOM:
            light = light + weight * blur(source, w * sigma)
        edge = max(np.abs(light[0]).max(), np.abs(light[-1]).max(), np.abs(light[:, 0]).max(),
                   np.abs(light[:, -1]).max())
        if edge > 1 / 255:
            raise SystemExit(f"skyshard: light cut at the canvas edge ({edge:.4f})")
        shot = Shot(np.pad(body, ((pad, pad), (pad, pad), (0, 0))).astype(np.float32), light.astype(np.float32))
        self._cache[key] = shot
        return shot


def main():
    out = ROOT / "work" / "skyshard-preview"
    out.mkdir(parents=True, exist_ok=True)
    r = Renderer(Model())
    for yaw in (0, 20, 35):
        shot = r.render((600, 600), Camera(yaw=yaw))
        bg = Image.new("RGBA", shot.size, (14, 16, 20, 255))
        shot.paste(bg, (shot.size[0] / 2, shot.size[1] / 2))
        bg.save(out / f"yaw{yaw:03d}.png")
        print("wrote", out / f"yaw{yaw:03d}.png")


if __name__ == "__main__":
    main()
