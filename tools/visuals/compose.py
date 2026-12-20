#!/usr/bin/env python3
"""Compose the banner and the Nexus cover from the cover art of Skyshards.

Usage (from anywhere; -I because the script parses downloaded images):
    python -I tools/visuals/compose.py [--src-dir DIR]

The source image is not part of the repository. It is downloaded once from its
declared URL into work/visuals-src/ (gitignored), checked against the SHA-256
pinned below, then composed with Pillow into docs/images/banner.png and
docs/images/nexus-cover.png. Output is byte-deterministic for a given source,
Pillow version and set of font files (Windows system fonts, nothing embedded).
"""
import argparse
import hashlib
import sys
import urllib.request
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render import GOLD, TEXT  # noqa: E402  (single palette source, also under python -I)

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs" / "images"
SRC_DIR = ROOT / "work" / "visuals-src"
FONTS = Path("C:/Windows/Fonts")
USER_AGENT = "Mozilla/5.0 (compatible; visuals-build/1.0)"

NAVY = (7, 11, 26)
GLOW_BLUE = (90, 130, 255)
GOLD_DARK = "#a8823c"
DIM = (184, 196, 226)


@dataclass(frozen=True)
class Source:
    folder: str
    url: str
    sha256: str

    @property
    def name(self):
        return self.url.rsplit("/", 1)[1]


# Main image of the Skyshards page on Nexus Mods (Deadmano). Served as WEBP despite the .jpg name.
COVER = Source("nexus-cover",
               "https://staticdelivery.nexusmods.com/mods/1704/images/60748/82660-0-1489160674.jpg",
               "25807840345c1573241f001cc2b2bdb11775f49b91317d87d68eaba4bd518740")


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def fetch(src, base):
    """Return the local path of a source, downloading it if missing; fail on any hash mismatch."""
    path = base / src.folder / src.name
    if path.is_file():
        actual = sha256(path.read_bytes())
        if actual != src.sha256:
            sys.exit(f"{path}: SHA-256 {actual} does not match the pinned {src.sha256}. "
                     f"Delete the file to download it again.")
        return path
    req = urllib.request.Request(src.url, headers={"User-Agent": USER_AGENT, "Accept": "*/*"})
    with urllib.request.urlopen(req, timeout=60) as resp:
        data = resp.read()
    actual = sha256(data)
    if actual != src.sha256:
        sys.exit(f"{src.url}: downloaded SHA-256 {actual} does not match the pinned {src.sha256}. "
                 f"The CDN may have re-encoded the image: check it, then update the pin in compose.py.")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    print("downloaded", path)
    return path


# ---------------------------------------------------------------- drawing helpers
def font(name, size):
    return ImageFont.truetype(str(FONTS / name), size)


def fill_crop(img, w, h, scale, cx, cy):
    """Scale img uniformly, then crop a w x h window centered on the scaled point (cx, cy) of the original."""
    sw, sh = round(img.width * scale), round(img.height * scale)
    big = img.resize((sw, sh), Image.Resampling.LANCZOS)
    x0, y0 = round(cx * scale - w / 2), round(cy * scale - h / 2)
    if x0 < 0 or y0 < 0 or x0 + w > sw or y0 + h > sh:
        raise ValueError(f"crop {x0},{y0},{w}x{h} outside the scaled image {sw}x{sh}")
    return big.crop((x0, y0, x0 + w, y0 + h)), (lambda x, y: (x * scale - x0, y * scale - y0))


def ramp(w, h, stops, horizontal):
    """L mask interpolating linearly between (position 0..1, alpha 0..255) stops."""
    n = w if horizontal else h
    vals = []
    for i in range(n):
        t = i / (n - 1)
        for (p0, a0), (p1, a1) in zip(stops, stops[1:]):
            if p0 <= t <= p1:
                vals.append(round(a0 + (a1 - a0) * ((t - p0) / (p1 - p0) if p1 > p0 else 0)))
                break
    line = Image.new("L", (n, 1))
    line.putdata(vals)
    return line.resize((w, h)) if horizontal else line.transpose(Image.Transpose.ROTATE_270).resize((w, h))


def veil(img, mask, color=NAVY):
    img.paste(Image.new("RGB", img.size, color), (0, 0), mask)


def smallcaps(text, big, small, tracking):
    """Glyph runs mimicking the Skyshards lettering: word initials large, other letters as smaller capitals."""
    runs, x = [], 0.0
    for word_start, ch in ((i == 0 or text[i - 1] == " ", c) for i, c in enumerate(text)):
        f = big if word_start and ch != " " else small
        runs.append((x, ch.upper(), f))
        x += f.getlength(ch.upper()) + tracking
    return runs, x - tracking


def draw_text(img, xy, runs, fill, glow=GLOW_BLUE, glow_radius=10, glow_alpha=200, stroke=3):
    """Text with a dark outline and a soft colored glow, anchored at its left baseline."""
    x0, y0 = xy
    mask = Image.new("L", img.size)
    md = ImageDraw.Draw(mask)
    for dx, ch, f in runs:
        md.text((x0 + dx, y0), ch, font=f, fill=255, anchor="ls", stroke_width=stroke, stroke_fill=255)
    halo = mask.filter(ImageFilter.GaussianBlur(glow_radius)).point(lambda v: min(255, v * glow_alpha // 128))
    img.paste(Image.new("RGB", img.size, glow), (0, 0), halo)
    d = ImageDraw.Draw(img)
    for dx, ch, f in runs:
        d.text((x0 + dx, y0), ch, font=f, fill=fill, anchor="ls", stroke_width=stroke, stroke_fill=NAVY)


def plain_text(img, xy, s, f, fill, anchor="ls", shadow=6):
    x, y = xy
    mask = Image.new("L", img.size)
    ImageDraw.Draw(mask).text((x, y), s, font=f, fill=255, anchor=anchor)
    img.paste(Image.new("RGB", img.size, NAVY), (0, 0), mask.filter(ImageFilter.GaussianBlur(shadow)))
    ImageDraw.Draw(img).text((x, y), s, font=f, fill=fill, anchor=anchor)


def marker(img, cx, tip_y, h, glow_radius=None):
    """Original quest-marker glyph: a notched, down-pointing arrowhead whose tip is at (cx, tip_y)."""
    k = 4  # supersampling for clean anti-aliased edges
    w = h * 0.78
    pad = int(h)
    size = (int(w + 2 * pad) * k, int(h + 2 * pad) * k)
    ox, oy = cx - w / 2 - pad, tip_y - h - pad
    top, notch = pad, pad + h * 0.34
    left, mid, right, tip = pad, pad + w / 2, pad + w, pad + h
    layer = Image.new("RGBA", size)
    d = ImageDraw.Draw(layer)
    s = lambda pts: [(px * k, py * k) for px, py in pts]  # noqa: E731
    d.polygon(s([(left, top), (mid, notch), (mid, tip)]), fill=GOLD)
    d.polygon(s([(right, top), (mid, notch), (mid, tip)]), fill=GOLD_DARK)
    d.line(s([(left, top), (mid, notch), (right, top), (mid, tip), (left, top)]), fill="#f6e2b0", width=k, joint="curve")
    layer = layer.resize((size[0] // k, size[1] // k), Image.Resampling.LANCZOS)
    alpha = layer.getchannel("A")
    halo = alpha.filter(ImageFilter.GaussianBlur(glow_radius or h * 0.28)).point(lambda v: min(255, v * 2))
    pos = (round(ox), round(oy))
    glow = Image.new("RGB", layer.size, (255, 214, 130))
    img.paste(glow, pos, halo)
    img.paste(layer.convert("RGB"), pos, alpha)


# ---------------------------------------------------------------- images
# Landmarks in the 1920x987 source: "SKYSHARDS" lettering x 524-1396 / y 178-345, tagline
# "Knowledge Through Absorption" x 564-1356 / y 380-422, Skyshard crystal x 770-1148 / y 550-855.
CRYSTAL_X, CRYSTAL_TOP = 959, 550


def cover(src):
    w, h = 1920, 1080
    img, at = fill_crop(src, w, h, h / src.height, src.width / 2, src.height / 2)
    # Hide the original tagline under a feathered dark band; the patch title takes its place.
    band = Image.new("L", (w, h))
    tl, br = at(470, 352), at(1450, 450)
    ImageDraw.Draw(band).rounded_rectangle((*tl, *br), radius=40, fill=255)
    veil(img, band.filter(ImageFilter.GaussianBlur(18)))
    veil(img, ramp(w, h, [(0, 0), (.78, 0), (.9, 190), (1, 235)], horizontal=False))
    big, small = font("palab.ttf", 92), font("palab.ttf", 70)
    runs, tw = smallcaps("Quest Markers", big, small, 6)
    draw_text(img, ((w - tw) / 2, at(0, 428)[1]), runs, TEXT)
    cx, ty = at(CRYSTAL_X, CRYSTAL_TOP)
    marker(img, cx, ty - 20, 84)
    plain_text(img, (w / 2, 990), "Quest markers for every Skyshard — map & compass",
               font("seguisb.ttf", 46), TEXT, anchor="ms")
    plain_text(img, (w / 2, 1046), "A patch for Skyshards by Deadmano  ·  108 markers  ·  Original & ESL builds",
               font("segoeui.ttf", 26), DIM, anchor="ms", shadow=4)
    return img


def banner(src):
    w, h = 1280, 400
    scale = .9
    # Crystal band only (no lettering: the title is set on the left), crystal placed right of center.
    img, at = fill_crop(src, w, h, scale, CRYSTAL_X + (640 - 860) / scale, 676)
    veil(img, ramp(w, h, [(0, 235), (.38, 205), (.6, 40), (.72, 0), (1, 0)], horizontal=True))
    veil(img, ramp(w, h, [(0, 235), (.16, 150), (.24, 0), (.85, 0), (1, 110)], horizontal=False))
    x, base = 64, 150
    big, small = font("palab.ttf", 74), font("palab.ttf", 56)
    runs, _ = smallcaps("Skyshards", big, small, 4)
    draw_text(img, (x, base), runs, TEXT, glow_radius=9)
    runs, _ = smallcaps("Quest Markers", big, small, 4)
    draw_text(img, (x, base + 84), runs, TEXT, glow_radius=9)
    ImageDraw.Draw(img).rectangle((x + 2, base + 112, x + 66, base + 115), fill=GOLD)
    plain_text(img, (x, base + 162), "Quest markers for every Skyshard — map & compass",
               font("seguisb.ttf", 28), TEXT)
    plain_text(img, (x, base + 202), "A patch for Skyshards by Deadmano  ·  108 Skyshards  ·  9 holds",
               font("segoeui.ttf", 19), DIM, shadow=4)
    cx, ty = at(CRYSTAL_X, CRYSTAL_TOP)
    marker(img, cx, ty - 8, 50)
    return img


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--src-dir", type=Path, default=SRC_DIR, help="download/cache folder for the source image")
    args = ap.parse_args()
    with Image.open(fetch(COVER, args.src_dir)) as im:
        src = im.convert("RGB")
    OUT.mkdir(parents=True, exist_ok=True)
    for name, fn in (("banner", banner), ("nexus-cover", cover)):
        path = OUT / f"{name}.png"
        fn(src).save(path, optimize=True)
        print("wrote", path, sha256(path.read_bytes()))


if __name__ == "__main__":
    main()
