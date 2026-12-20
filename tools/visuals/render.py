#!/usr/bin/env python3
"""Compose the logo and the five visuals of docs/images/ (illustrations: illustrations.py) from the game files
extracted by build.py and the Skyshard model (skyshard.py).

Usage: python -I tools/visuals/build.py (extraction, then this module). This module alone:
    python -I tools/visuals/render.py [ASSETS_DIR]      (default: work/game-assets)

Inputs: docs/original/mapping.csv (positions and riddles of the 108 Skyshards, identical in both variants), the game
files of work/game-assets/ (see game.py) and the Skyshard mesh and textures of work/skyrim-se-skyshards (see
skyshard.py). Output: logo, banner, nexus-cover, skyshards-map, how-it-works and pipeline PNGs. Deterministic: same
inputs, same Pillow/numpy, same PNG bytes.
"""
import hashlib
import math
import sys
from functools import cached_property
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
import skyshard  # noqa: E402
import swf  # noqa: E402
from game import CELL, Game, load_mapping  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
MAPPING = ROOT / "docs" / "original" / "mapping.csv"
OUT = ROOT / "docs" / "images"

UI, LIGHT, BOOK, HAND = "Futura Condensed", "Futura CondensedLight", "SkyrimBooks_Gaelic", "SkyrimBooks_Handwritten_Bold"

# Interface: the HUD's white text on dark; parchment: the inks of the game's notes and books.
WHITE, GREY, DARK = (236, 236, 232), (172, 174, 176), (8, 10, 12)
INK, INK_DIM, RED_INK, BLUE_INK = (40, 30, 22), (92, 76, 58), (128, 32, 20), (28, 62, 92)

# Okabe-Ito derived, readable on the terrain.
HOLDS = [  # (name, colour) in legend order
    ("Eastmarch", (230, 159, 0)), ("Falkreath", (47, 191, 113)), ("Haafingar", (240, 228, 66)),
    ("Hjaalmarch", (204, 121, 167)), ("The Pale", (224, 224, 224)), ("The Reach", (232, 96, 60)),
    ("The Rift", (169, 139, 255)), ("Whiterun", (86, 180, 233)), ("Winterhold", (143, 163, 196)),
]
HOLD_COLOUR = dict(HOLDS)


# ---------------------------------------------------------------- drawing primitives
class Painter:
    """Text and glyphs of the game drawn on an RGBA image; `ss` scales every size (supersampled drawings)."""

    def __init__(self, game, img, ss=1):
        self.game, self.img, self.ss = game, img, ss

    def text(self, xy, s, size, fill, font=UI, anchor="ls", tracking=0.0, halo=None, upper=False):
        """Draw one line; anchor: l/m/r + s (baseline) / m (middle of capitals). Returns its width in px."""
        s = s.upper() if upper else s
        f = self.game.fonts[font]
        mask, base = swf.text_mask(f, s, size * self.ss, tracking)
        bbox = mask.getbbox()
        if bbox is None:
            return 0
        ink_w = bbox[2] - bbox[0]
        x, y = xy[0] * self.ss, xy[1] * self.ss
        x -= bbox[0] + {"l": 0, "m": ink_w / 2, "r": ink_w}[anchor[0]]
        y -= base if anchor[1] == "s" else base - f.ascent * size * self.ss / f.em * 0.36
        pos = (round(x), round(y))
        if halo:
            colour, radius = halo
            r = radius * self.ss
            spread = mask.filter(ImageFilter.MaxFilter(2 * math.ceil(r / 2) + 1)).filter(ImageFilter.GaussianBlur(r / 2))
            self._fill(spread, colour, pos)
        self._fill(mask, fill, pos)
        return ink_w / self.ss

    def _fill(self, mask, colour, pos):
        layer = Image.new("RGBA", mask.size, colour[:3] + (255,))
        alpha = mask if len(colour) == 3 else mask.point(lambda v: v * colour[3] // 255)
        layer.putalpha(alpha)
        self.img.alpha_composite(layer, (max(pos[0], 0), max(pos[1], 0)),
                                 (max(-pos[0], 0), max(-pos[1], 0)))

    def glyph(self, im, origin, xy):
        """Paste a rendered glyph so that its origin lands on xy."""
        self.img.alpha_composite(im, (round(xy[0] * self.ss - origin[0]), round(xy[1] * self.ss - origin[1])))

    def glow_rule(self, cx, y, width, height=26, alpha=1.0):
        """The HUD's notification glow line, stretched; centered on cx."""
        line = self.game.glow_line.resize((round(width * self.ss), round(height * self.ss)), Image.Resampling.BICUBIC)
        if alpha < 1:
            line.putalpha(line.getchannel("A").point(lambda v: round(v * alpha)))
        self.img.alpha_composite(line, (round((cx - width / 2) * self.ss), round((y - height / 2) * self.ss)))


def darken(img, mask, colour=DARK):
    img.alpha_composite(Image.merge("RGBA", (*Image.new("RGB", img.size, colour).split(), mask)))


def ramp(size, stops, horizontal):
    """L mask interpolating (position 0..1, alpha 0..255) stops along one axis."""
    w, h = size
    n = w if horizontal else h
    t = np.linspace(0, 1, n)
    v = np.interp(t, [p for p, _ in stops], [a for _, a in stops]).round().astype(np.uint8)
    a = np.broadcast_to(v[None, :], (h, w)) if horizontal else np.broadcast_to(v[:, None], (h, w))
    return Image.fromarray(np.ascontiguousarray(a), "L")


def vignette(size, strength=200, inner=0.55):
    w, h = size
    ys, xs = np.mgrid[0:h, 0:w]
    d = np.hypot((xs - w / 2) / (w / 2), (ys - h / 2) / (h / 2)) / math.sqrt(2)
    a = np.clip((d - inner * 0.75) / (1 - inner * 0.75), 0, 1) ** 1.6 * strength
    return Image.fromarray(a.round().astype(np.uint8), "L")


def spot(size, centre, radius, strength):
    """L mask: a soft disc of shade (strength at the centre, none past `radius`) to set off what stands on it."""
    w, h = size
    ys, xs = np.mgrid[0:h, 0:w]
    d = np.hypot(xs + 0.5 - centre[0], ys + 0.5 - centre[1]) / radius
    return Image.fromarray(np.round(np.clip(1 - d, 0, 1) ** 1.5 * strength).astype(np.uint8), "L")


def panel(img, box, alpha=170, radius=10):
    """Translucent black panel with a thin light border, as the menus of the game."""
    mask = Image.new("L", img.size)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius, fill=alpha)
    darken(img, mask.filter(ImageFilter.GaussianBlur(1)))
    ImageDraw.Draw(img).rounded_rectangle(box, radius, outline=(200, 200, 196, 90), width=1)


def check_clear(name, points, half, top, bottom, avoid=()):
    """Markers (half-height `half`) must stay between the title and the footer and out of the panels."""
    for x, y in points:
        if y - half < top or y + half > bottom:
            raise SystemExit(f"{name}: a marker at ({x:.0f}, {y:.0f}) overlaps the title or the footer")
        for x0, y0, x1, y1 in avoid:
            if x0 - half < x < x1 + half and y0 - half < y < y1 + half:
                raise SystemExit(f"{name}: a marker at ({x:.0f}, {y:.0f}) is under a panel")


def shard_markers(p, game, rows, proj, height, tint_by_hold, glow=None):
    """Quest marker of the world map on every Skyshard, north first so that southern ones overlap."""
    cache = {}
    for r in sorted(rows, key=lambda r: (-r["y"], r["x"])):
        tint = HOLD_COLOUR[r["hold"]] if tint_by_hold else None
        if tint not in cache:
            im, origin = game.marker(height * p.ss, tint)
            if glow:
                pad = round(glow[1] * 2 * p.ss)
                halo = Image.new("RGBA", (im.width + 2 * pad, im.height + 2 * pad), glow[0][:3] + (0,))
                alpha = Image.new("L", halo.size)
                alpha.paste(im.getchannel("A"), (pad, pad))
                alpha = alpha.filter(ImageFilter.GaussianBlur(glow[1] * p.ss)).point(lambda v: min(255, v * glow[0][3] // 128))
                halo.putalpha(alpha)
                halo.alpha_composite(im, (pad, pad))
                im, origin = halo, (origin[0] + pad, origin[1] + pad)
            cache[tint] = (im, origin)
        im, origin = cache[tint]
        p.glyph(im, origin, proj(r["x"], r["y"]))


# ---------------------------------------------------------------- the Skyshard
class Crystal:
    """The Skyshard of Skyshards, rendered once from its mesh (skyshard.py) and reduced for every image.

    `hero` draws the emblem of the mod: the crystal with the world map's quest marker hovering over its tip, as the
    patch marks it in game."""
    CAMERA = skyshard.Camera(yaw=0, pitch=12)  # front view: the three crystals open like a fan
    FRAME = 900  # px: size of the one render
    MARKER = (240, 240, 236)  # marker body, a little lighter than the map's grey

    def __init__(self, game):
        self.game = game

    @cached_property
    def shot(self):
        return skyshard.Renderer(skyshard.Model()).render((self.FRAME, self.FRAME), self.CAMERA)

    @cached_property
    def bbox(self):
        """Box of the crystal (alpha > 1/2) on the canvas of `shot`."""
        a = self.shot.body[..., 3] > 0.5
        ys, xs = np.nonzero(a)
        return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1

    def at(self, height):
        """The shot reduced so that the crystal is `height` px tall; returns (shot, box of the crystal on it)."""
        k = height / (self.bbox[3] - self.bbox[1])
        return self.shot.resized(k), tuple(v * k for v in self.bbox)

    def _layout(self, cx, bottom, height, marker, gap, glow):
        """Reduced shot and its centre, and the haloed marker and its top-left corner, for `hero`."""
        shot, (x0, y0, x1, y1) = self.at(height)
        w, h = shot.size
        centre = (cx - (x0 + x1) / 2 + w / 2, bottom - y1 + h / 2)
        if not marker:
            return shot, centre, None, None
        mh = height * marker
        im, _ = self.game.marker(mh, self.MARKER)
        box = im.getbbox()
        pad = round(mh * 0.12)
        halo = Image.new("RGBA", (im.width + 2 * pad, im.height + 2 * pad), glow[:3] + (0,))
        alpha = Image.new("L", halo.size)
        alpha.paste(im.getchannel("A"), (pad, pad))
        halo.putalpha(alpha.filter(ImageFilter.GaussianBlur(pad / 2.5)).point(lambda v: min(255, v * glow[3] // 128)))
        halo.alpha_composite(im, (pad, pad))
        tip = bottom - height * (1 + gap)
        corner = (round(cx - (box[0] + box[2]) / 2 - pad), round(tip - box[3] - pad))
        return shot, centre, halo, corner

    def hero(self, img, cx, bottom, height, marker=0.5, gap=0.04, gain=1.0, glow=(255, 236, 200, 200), haze=False):
        """Crystal `height` px tall standing on `bottom`, centred on cx, its quest marker (`marker` x height) above
        (none if `marker` is 0).

        The light is screened onto the image (Shot.paste); with `haze`, for a transparent image, it becomes a
        straight-alpha haze (Shot.straight) composited over it."""
        shot, centre, halo, corner = self._layout(cx, bottom, height, marker, gap, glow)
        if not haze:
            shot.paste(img, centre, gain)
        else:
            w, h = shot.size
            img.alpha_composite(shot.straight(gain), (round(centre[0] - w / 2), round(centre[1] - h / 2)))
        if halo:
            img.alpha_composite(halo, corner)

    def footprint(self, size, cx, bottom, height, marker=0.5, gap=0.04, glow=(255, 236, 200, 200)):
        """L mask of what `hero` covers with the same arguments (crystal and marker, not their light)."""
        shot, centre, halo, corner = self._layout(cx, bottom, height, marker, gap, glow)
        w, h = shot.size
        mask = Image.new("L", size)
        body = Image.fromarray(np.round(shot.body[..., 3] * 255).astype(np.uint8), "L")
        mask.paste(body, (round(centre[0] - w / 2), round(centre[1] - h / 2)), body)
        if halo:
            mask.paste(halo.getchannel("A"), corner, halo.getchannel("A"))
        return mask

    def clearance(self, size, hero, margin=20):
        """Predicate: is a point at least `margin` px away from what `hero(**hero)` covers? (Map markers there would
        crowd the emblem: they are left out of the images that carry it.)"""
        mask = self.footprint(size, **hero).filter(ImageFilter.MaxFilter(2 * margin + 1))

        def clear(xy):
            x, y = round(xy[0]), round(xy[1])
            return not (0 <= x < size[0] and 0 <= y < size[1]) or not mask.getpixel((x, y))
        return clear


def logo(game, crystal):
    """The mod's logo: the Skyshard and its quest marker on a dark round badge, transparent around it.

    The badge keeps the crystal's light readable on light pages (GitHub's light theme) and at 64 px."""
    s, ss = 1024, 4
    ys, xs = np.mgrid[0:s, 0:s]
    d = np.hypot(xs + 0.5 - s / 2, ys + 0.5 - s / 2) / (s / 2)
    centre, edge = np.array([30, 40, 64]), np.array(DARK)
    t = np.clip(d, 0, 1)[..., None] ** 1.3
    face = np.round(centre * (1 - t) + edge * t).astype(np.uint8)
    img = Image.fromarray(np.concatenate([face, np.full((s, s, 1), 255, np.uint8)], -1), "RGBA")
    crystal.hero(img, s / 2, 938, 540, marker=0.58, gap=0.03, gain=1.0)
    big = Image.new("L", (s * ss, s * ss))
    draw = ImageDraw.Draw(big)
    draw.ellipse((2 * ss, 2 * ss, (s - 2) * ss, (s - 2) * ss), fill=255)
    img.putalpha(big.resize((s, s), Image.Resampling.BOX))
    ring = Image.new("L", (s * ss, s * ss))
    ImageDraw.Draw(ring).ellipse((14 * ss, 14 * ss, (s - 14) * ss, (s - 14) * ss), outline=255, width=5 * ss)
    rim = Image.new("RGBA", (s, s), (200, 200, 196, 0))
    rim.putalpha(ring.resize((s, s), Image.Resampling.BOX).point(lambda v: v * 150 // 255))
    img.alpha_composite(rim)
    return img


# ---------------------------------------------------------------- map
def holdmap(game, rows, crystal):
    w, h = 1600, 1200
    x0, x1, north = -57, 62, 47.5
    k = w / (x1 - x0)
    terrain, proj = game.terrain(x0, x1, north - h / k, north, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 40))
    darken(img, vignette(img.size, 190))
    darken(img, ramp(img.size, [(0, 215), (.13, 120), (.22, 0), (.9, 0), (1, 150)], horizontal=False))
    p = Painter(game, img)

    capitals = [(cap, *proj(x, y)) for cap, x, y in game.capitals().values()]
    for cap, px, py in capitals:
        em = game.emblem(cap, 30)
        p.glyph(em, (em.width / 2, em.height / 2), (px, py))
    shard_markers(p, game, rows, proj, 36, True)
    for cap, px, py in capitals:
        p.text((px, py + 31), cap, 15, WHITE, UI, "ms", 0.06, (DARK + (230,), 3), upper=True)
    for hold, col in HOLDS:
        pts = [proj(r["x"], r["y"]) for r in rows if r["hold"] == hold]
        cx = sum(x for x, _ in pts) / len(pts)
        cy = sum(y for _, y in pts) / len(pts)
        p.text((cx, cy - 22), hold, 25, col, UI, "ms", 0.1, (DARK + (245,), 5), upper=True)

    p.text((w / 2, 74), "108 Skyshards across the 9 holds", 56, WHITE, UI, "ms", 0.08, (DARK + (200,), 8), upper=True)
    p.glow_rule(w / 2, 98, 760, 30)
    p.text((w / 2, 140), "Every Skyshard placed by Skyshards, with the quest marker this patch gives it, colored by hold",
           25, GREY, LIGHT, "ms", 0.02, (DARK + (220,), 5))

    lx0, top, lx1 = 1400, 150, 1582
    ly0 = top + 168  # the Skyshard and its marker head the legend
    ly1 = ly0 + 78 + 9 * 46 + 70
    check_clear("skyshards-map", [proj(r["x"], r["y"]) for r in rows], 18, 150, 1150, [(lx0, top, lx1, ly1)])
    panel(img, (lx0, top, lx1, ly1))
    crystal.hero(img, (lx0 + lx1) / 2, top + 128, 76, marker=0.45, gap=0.03, gain=1.4)
    p.text(((lx0 + lx1) / 2, top + 156), "Skyshard & its marker", 19, GREY, LIGHT, "ms", 0.02)
    ImageDraw.Draw(img).line((lx0 + 16, ly0, lx1 - 16, ly0), fill=(200, 200, 196, 110), width=1)
    p.text(((lx0 + lx1) / 2, ly0 + 44), "Holds", 26, WHITE, UI, "ms", 0.12, upper=True)
    p.glow_rule((lx0 + lx1) / 2, ly0 + 60, 150, 18, 0.8)
    counts = {hold: sum(r["hold"] == hold for r in rows) for hold, _ in HOLDS}
    for i, (hold, col) in enumerate(HOLDS):
        y = ly0 + 104 + i * 46
        im, origin = game.marker(30, col)
        p.glyph(im, (im.width / 2, im.height / 2), (lx0 + 24, y - 9))
        p.text((lx0 + 44, y), hold, 22, WHITE, LIGHT, "ls", 0.02)
        p.text((lx1 - 16, y), str(counts[hold]), 22, col, UI, "rs")
    yt = ly0 + 104 + 9 * 46 + 6
    ImageDraw.Draw(img).line((lx0 + 16, yt - 30, lx1 - 16, yt - 30), fill=(200, 200, 196, 110), width=1)
    p.text((lx0 + 44, yt), "Total", 22, WHITE, UI, "ls", 0.06, upper=True)
    p.text((lx1 - 16, yt), str(len(rows)), 22, WHITE, UI, "rs")

    p.text((w / 2, 1176), "Tamriel worldspace, drawn from the game files: landscape heights, terrain LOD textures, "
           "world-map glyphs", 19, GREY, LIGHT, "ms", 0.02, (DARK + (220,), 4))
    return img.convert("RGB")


# ---------------------------------------------------------------- banner and cover
def banner(game, rows, crystal):
    w, h = 1280, 400
    x0, x1, cy = -24.0, 26.0, -3.0
    k = w / (x1 - x0)
    terrain, proj = game.terrain(x0, x1, cy - h / k / 2, cy + h / k / 2, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 70))
    hero = dict(cx=1010, bottom=382, height=244, marker=0.42, gap=0.03)
    clear = crystal.clearance(img.size, hero)
    right = [r for r in rows if proj(r["x"], r["y"])[0] > w * 0.52 and clear(proj(r["x"], r["y"]))]  # none under
    # the title, nor under the crystal
    shard_markers(Painter(game, img), game, right, proj, 44, False, ((255, 236, 190, 150), 7))
    darken(img, spot(img.size, (hero["cx"], 250), 260, 200))
    crystal.hero(img, **hero, gain=1.8)
    darken(img, ramp(img.size, [(0, 245), (.36, 225), (.56, 60), (.7, 0), (1, 40)], horizontal=True))
    darken(img, ramp(img.size, [(0, 120), (.2, 0), (.8, 0), (1, 140)], horizontal=False))
    p = Painter(game, img)
    x = 64
    p.text((x, 104), "Skyshards", 34, GREY, UI, "ls", 0.34, (DARK + (200,), 5), upper=True)
    p.text((x, 182), "Quest Markers", 84, WHITE, UI, "ls", 0.06, (DARK + (220,), 8), upper=True)
    p.glow_rule(x + 230, 208, 500, 26)
    p.text((x, 258), "Quest markers for every Skyshard — map & compass", 30, WHITE, LIGHT, "ls", 0.02,
           (DARK + (220,), 5))
    p.text((x, 300), "A patch for Skyshards by Deadmano  ·  108 Skyshards  ·  9 holds", 21, GREY, LIGHT, "ls", 0.03,
           (DARK + (220,), 4))
    return img.convert("RGB")


def cover(game, rows, crystal):
    w, h = 1920, 1080
    south, north = -43.0, 57.0
    k = h / (north - south)
    x0, x1 = -57, 62
    terrain, proj = game.terrain(x0, x1, south, north, round((x1 - x0) * k))
    img = Image.new("RGBA", (w, h), DARK + (255,))
    ox = (w - terrain.width) // 2
    img.alpha_composite(terrain.convert("RGBA"), (ox, 0))
    darken(img, Image.new("L", img.size, 75))
    p = Painter(game, img)
    at = lambda x, y: (proj(x, y)[0] + ox, proj(x, y)[1])  # noqa: E731
    check_clear("nexus-cover", [at(r["x"], r["y"]) for r in rows], 18, 240, 972)
    hero = dict(cx=w / 2, bottom=905, height=430, marker=0.5, gap=0.03)
    clear = crystal.clearance(img.size, hero)
    shard_markers(p, game, [r for r in rows if clear(at(r["x"], r["y"]))], at, 36, False, ((255, 228, 170, 170), 7))
    side = ramp((w, h), [(0, 255), (ox / w, 255), (ox / w + .1, 0), (1 - ox / w - .1, 0), (1 - ox / w, 255), (1, 255)],
                horizontal=True)
    darken(img, side)
    darken(img, ramp(img.size, [(0, 235), (.16, 170), (.27, 0), (.8, 0), (.9, 190), (1, 240)], horizontal=False))
    darken(img, vignette(img.size, 120, 0.7))
    darken(img, spot(img.size, (w / 2, 650), 420, 225))
    crystal.hero(img, **hero, gain=1.8)
    p.text((w / 2, 84), "Skyshards", 40, GREY, UI, "ms", 0.4, (DARK + (200,), 6), upper=True)
    p.text((w / 2, 188), "Quest Markers", 112, WHITE, UI, "ms", 0.07, (DARK + (220,), 12), upper=True)
    p.glow_rule(w / 2, 218, 900, 34)
    p.text((w / 2, 1008), "Quest markers for every Skyshard — map & compass", 46, WHITE, LIGHT, "ms", 0.02,
           (DARK + (230,), 6))
    p.text((w / 2, 1056), "A patch for Skyshards by Deadmano  ·  108 markers  ·  Original & ESL builds", 27, GREY,
           LIGHT, "ms", 0.03, (DARK + (230,), 4))
    return img.convert("RGB")


# ---------------------------------------------------------------- parchment diagrams
SS = 2  # diagrams are drawn at twice their size, then downsampled
KINDS = {  # stroke, fill (RGBA), title ink
    "base": (INK_DIM, (60, 40, 20, 18), INK),
    "patch": (RED_INK, (140, 40, 20, 24), RED_INK),
    "result": (BLUE_INK, (30, 70, 110, 30), BLUE_INK),
}


def parchment(game, w, h):
    tex = game.parchment.resize((w * SS, h * SS), Image.Resampling.LANCZOS).convert("RGBA")
    darken(tex, vignette(tex.size, 110, 0.6), (60, 40, 20))
    return tex


class Sheet(Painter):
    """Parchment drawing at SS scale: boxes, arrows and text in ink."""

    def __init__(self, game, w, h):
        super().__init__(game, parchment(game, w, h), SS)
        self.draw = ImageDraw.Draw(self.img)
        self.size = (w, h)

    def s(self, *v):
        return [round(x * SS) for x in v]

    def box(self, x, y, w, h, kind, dashed=False):
        stroke, fill, _ = KINDS[kind]
        layer = Image.new("RGBA", self.img.size)
        d = ImageDraw.Draw(layer)
        d.rounded_rectangle(self.s(x, y, x + w, y + h), 12 * SS, fill=fill)
        if dashed:
            for x0, y0, x1, y1 in dashes(x, y, w, h, 12, 8):
                d.line(self.s(x0, y0, x1, y1), fill=stroke + (255,), width=3 * SS)
        else:
            d.rounded_rectangle(self.s(x, y, x + w, y + h), 12 * SS, outline=stroke + (255,), width=3 * SS)
        self.img.alpha_composite(layer)

    def titled_box(self, x, y, w, h, title, body, kind, tsize=26, bsize=22, lh=28, body_font=LIGHT):
        self.box(x, y, w, h, kind)
        tcol = KINDS[kind][2]
        cx = x + w / 2
        if body:
            self.text((cx, y + 46), title, tsize, tcol, UI, "ms", 0.02)
            for i, (ln, font) in enumerate(b for b in body if b[0]):
                size = bsize - 1 if font == HAND else bsize
                self.text((cx, y + 84 + i * lh), ln, size, INK, font or body_font, "ms", 0.01)
        else:
            self.text((cx, y + h / 2 + tsize * 0.36), title, tsize, tcol, UI, "ms", 0.02)

    def arrow(self, x0, y, x1, colour):
        self.draw.line(self.s(x0, y, x1 - 12, y), fill=colour + (255,), width=3 * SS)
        self.draw.polygon([tuple(self.s(x1, y)), tuple(self.s(x1 - 16, y - 9)), tuple(self.s(x1 - 16, y + 9))],
                          fill=colour + (255,))

    def finish(self):
        return self.img.resize(self.size, Image.Resampling.LANCZOS).convert("RGB")


def dashes(x, y, w, h, dash, gap):
    out = []
    for (ax, ay), (bx, by) in (((x, y), (x + w, y)), ((x + w, y), (x + w, y + h)), ((x + w, y + h), (x, y + h)),
                               ((x, y + h), (x, y))):
        length = math.hypot(bx - ax, by - ay)
        t = 0.0
        while t < length:
            e = min(t + dash, length)
            out.append((ax + (bx - ax) * t / length, ay + (by - ay) * t / length,
                        ax + (bx - ax) * e / length, ay + (by - ay) * e / length))
            t += dash + gap
    return out


def wrap(s, width):
    out, cur = [], ""
    for wd in s.split():
        if cur and len(cur) + len(wd) + 1 > width:
            out.append(cur)
            cur = wd
        else:
            cur = f"{cur} {wd}".strip()
    return out + [cur]


def howitworks(game, rows, crystal):
    w, h = 1600, 900
    sh = Sheet(game, w, h)
    ex = next(r for r in rows if r["hold"] == "Whiterun" and r["objective_index"] == "50")["objective_text"]
    riddle = wrap(ex, 20)
    riddle[0] = "\"" + riddle[0]
    riddle[-1] += "\""
    sh.text((w / 2, 78), "How the markers work", 52, INK, BOOK, "ms")
    lx = 55
    for kind, label in (("patch", "Added by this patch"), ("base", "Already done by Skyshards"),
                        ("result", "What you see in game")):
        sh.box(lx, 110, 30, 20, kind)
        lx += 42 + sh.text((lx + 42, 128), label, 22, KINDS[kind][2], UI, "ls", 0.02) + 40
    bw, gap, x0, y0, bh = 220, 34, 55, 200, 178
    sh.text((55, 182), "Setup", 21, INK, UI, "ls", 0.18, upper=True)
    items = [
        ("Hold quest", [("Skyshards in", None), ("Skyrim: Whiterun", None)], "base"),
        ("Riddle objective", [(ln, HAND) for ln in riddle], "base"),
        ("Target", [("added by the patch,", None), ("on the objective", None)], "patch"),
        ("Reference Alias", [("forced – added by", None), ("the patch", None)], "patch"),
        ("Skyshard", [("", None)], "base"),
        ("Quest marker", [("", None)], "result"),
    ]
    for i, (t, body, kind) in enumerate(items):
        x = x0 + i * (bw + gap)
        sh.titled_box(x, y0, bw, bh, t, body, kind)
        if i:
            sh.arrow(x - gap + 4, y0 + bh / 2, x - 3, KINDS[kind if kind != "base" else items[i - 1][2]][0])
    kx = x0 + 4 * (bw + gap) + bw / 2
    crystal.hero(sh.img, kx * SS, (y0 + 112) * SS, 58 * SS, marker=0, gain=0.7)
    sh.text((kx, y0 + 138), "placed reference", 22, INK, LIGHT, "ms", 0.01)
    sh.text((kx, y0 + 164), "in the world", 22, INK, LIGHT, "ms", 0.01)
    qx = x0 + 5 * (bw + gap)
    im, origin = game.marker(44 * SS)
    sh.glyph(im, (im.width / 2, im.height / 2), (qx + bw / 2, y0 + 86))
    sh.text((qx + bw / 2, y0 + 138), "on the map and", 22, INK, LIGHT, "ms", 0.01)
    sh.text((qx + bw / 2, y0 + 164), "on the compass", 22, INK, LIGHT, "ms", 0.01)

    y2 = 482
    sh.text((55, y2 - 16), "When you play", 21, INK, UI, "ls", 0.18, upper=True)
    bw2, gap2 = 400, 70
    for i, (t, kind) in enumerate((("Absorb the Skyshard", "base"), ("Skyshards completes the objective", "base"),
                                   ("Marker disappears", "result"))):
        x = x0 + i * (bw2 + gap2)
        sh.titled_box(x, y2, bw2, 100, t, [], kind)
        if i:
            sh.arrow(x - gap2 + 4, y2 + 50, x - 3, KINDS[kind][0])
    sh.text((x0, y2 + 142), "A hold quest starts when the first Skyshard of that hold is absorbed; "
            "from then on, the remaining Skyshards of the hold are marked.", 23, INK, LIGHT, "ls", 0.01)

    y3 = 716
    sh.text((55, y3 - 14), "Existing save", 21, INK, UI, "ls", 0.18, upper=True)
    sh.box(55, y3, 1490, 124, "patch", dashed=True)
    sh.text((95, y3 + 54), "Existing save? Missing markers are added automatically on load", 32, INK, UI, "ls", 0.01)
    x = 95
    for part, colour, font in (("— or from the MCM: ", INK, LIGHT), ("Refresh quest markers", RED_INK, UI),
                               (". Riddle texts are never changed.", INK, LIGHT)):
        x += sh.text((x, y3 + 96), part, 26, colour, font, "ls", 0.01) + (7 if part.endswith(" ") else 1)
    return sh.finish()


def pipeline(game, rows, crystal):
    w, h = 1600, 500
    sh = Sheet(game, w, h)
    sh.text((w / 2, 74), "The patcher pipeline", 50, INK, BOOK, "ms")
    sh.text((w / 2, 124), "C# / .NET 10 + Mutagen console app — rerun it and the plugin is regenerated", 24, INK,
            LIGHT, "ms", 0.01)
    steps = [("env", ["detect MO2 + game,", "stage Skyshards.esp"]),
             ("dump", ["quests, aliases and", "Skyshard references"]),
             ("map", ["objective ↔ Skyshard,", "cross-checked"]),
             ("build", ["generate the plugin,", "compile Papyrus"]),
             ("verify", ["raw TES4 reader +", "Mutagen read-back"])]
    bw, gap, x0, y0, bh = 225, 30, 50, 170, 170
    mid = y0 + bh / 2
    for i, (name, cap) in enumerate(steps):
        x = x0 + i * (bw + gap)
        kind = "patch" if name == "verify" else "base"
        sh.box(x, y0, bw, bh, kind)
        sh.text((x + 18, y0 + 34), str(i + 1), 20, INK_DIM, UI)
        sh.text((x + bw / 2, y0 + 82), name, 42, KINDS[kind][2], UI, "ms", 0.04)
        for j, ln in enumerate(cap):
            sh.text((x + bw / 2, y0 + 122 + j * 27), ln, 21, INK, LIGHT, "ms", 0.01)
        if i:
            sh.arrow(x - gap + 3, mid, x - 3, RED_INK)
    fx = x0 + 5 * (bw + gap) + 20
    fw = 1550 - fx
    jx = fx - 24
    for j, (name, cap) in enumerate((("deploy", "MO2 mod folder"), ("package", "Nexus archives"))):
        y = y0 + j * 100
        sh.box(fx, y, fw, 80, "result")
        sh.text((fx + fw / 2, y + 36), name, 30, BLUE_INK, UI, "ms", 0.04)
        sh.text((fx + fw / 2, y + 64), cap, 21, INK, LIGHT, "ms", 0.01)
        sh.arrow(jx, y + 40, fx - 2, RED_INK)
    sh.draw.line(sh.s(x0 + 4 * (bw + gap) + bw + 3, mid, jx, mid), fill=RED_INK + (255,), width=3 * SS)
    sh.draw.line(sh.s(jx, y0 + 40, jx, y0 + 140), fill=RED_INK + (255,), width=3 * SS)
    sh.text((w / 2, 442), "Nothing is published to dist/ unless every verify check passes.", 26, INK, UI, "ms", 0.01)
    return sh.finish()


# ---------------------------------------------------------------- checks and entry point
def check_positions(game, rows):
    """The terrain under each Skyshard must match its z: a flipped axis or a shifted cell shows up at once."""
    residuals = sorted(r["z"] - game.height_at(r["x"], r["y"]) for r in rows)
    median = residuals[len(residuals) // 2]
    if not -200 < median < 600:
        raise SystemExit(f"Skyshards do not sit on the heightmap (median z - ground = {median:.0f}): projection error")
    for r in rows:
        cell = r["cell_or_worldspace"]
        expected = f"Tamriel ({math.floor(r['x'] / CELL)},{math.floor(r['y'] / CELL)})"
        if cell != expected:
            raise SystemExit(f"{r['ref_formkey']}: {cell} is not {expected}: not plottable in Tamriel coordinates")
    return median


def main(assets=ROOT / "work" / "game-assets"):
    game = Game(assets)
    rows = load_mapping(MAPPING)
    if len(rows) != 108:
        raise SystemExit(f"{MAPPING}: {len(rows)} Skyshards, expected 108")
    median = check_positions(game, rows)
    print(f"positions: 108 Skyshards in Tamriel, median height above the terrain {median:.0f} units")
    OUT.mkdir(parents=True, exist_ok=True)
    crystal = Crystal(game)
    images = [("logo", lambda: logo(game, crystal))]
    images += [(name, lambda fn=fn: fn(game, rows, crystal)) for name, fn in (
        ("skyshards-map", holdmap), ("banner", banner), ("nexus-cover", cover), ("how-it-works", howitworks),
        ("pipeline", pipeline))]
    for name, make in images:
        path = OUT / f"{name}.png"
        make().save(path, optimize=True)
        print("wrote", path, hashlib.sha256(path.read_bytes()).hexdigest())


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "work" / "game-assets")
