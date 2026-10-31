#!/usr/bin/env python3
"""Generate the repository SVG visuals from mapping.csv.

Usage (from anywhere):
    python tools/visuals/render.py

Reads docs/original/mapping.csv (the Skyshard positions and riddles are the
same in both variants) and writes banner, nexus-cover, skyshards-map,
how-it-works and pipeline SVGs into docs/images/. Standard library only;
output is deterministic (no timestamps, fixed ordering).
"""
import csv
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[2]
MAPPING = ROOT / "docs" / "original" / "mapping.csv"
OUT = ROOT / "docs" / "images"

BG, BG2 = "#14171c", "#1b2027"
TEXT, DIM = "#ece4d2", "#a79f8e"
GOLD, CYAN = "#d8b26a", "#6fd3ff"
FILL_BASE, FILL_PATCH, FILL_RESULT = "#1d2229", "#262116", "#12232c"
SANS = "'Segoe UI', system-ui, -apple-system, Roboto, 'Helvetica Neue', Arial, sans-serif"
SERIF = "Georgia, 'Times New Roman', serif"
MONO = "Consolas, 'Cascadia Mono', 'Courier New', monospace"

# Okabe-Ito derived, readable on dark backgrounds.
HOLDS = [  # (name, color) in legend order
    ("Eastmarch", "#E69F00"), ("Falkreath", "#2FBF71"), ("Haafingar", "#F0E442"),
    ("Hjaalmarch", "#CC79A7"), ("The Pale", "#E0E0E0"), ("The Reach", "#E8603C"),
    ("The Rift", "#A98BFF"), ("Whiterun", "#56B4E9"), ("Winterhold", "#8FA3C4"),
]


def f(v):
    return f"{v:.1f}"


def load():
    with open(MAPPING, encoding="utf-8", newline="") as fh:
        rows = list(csv.DictReader(fh))
    for r in rows:
        r["x"], r["y"] = float(r["x"]), float(r["y"])
    return rows


class Projection:
    """Aspect-preserving fit of game coordinates into a box, centered."""

    def __init__(self, rows, bx, by, bw, bh):
        xs, ys = [r["x"] for r in rows], [r["y"] for r in rows]
        self.x0, self.y1 = min(xs), max(ys)
        w, h = max(xs) - self.x0, self.y1 - min(ys)
        self.s = min(bw / w, bh / h)
        self.ox = bx + (bw - w * self.s) / 2
        self.oy = by + (bh - h * self.s) / 2

    def __call__(self, x, y):
        return self.ox + (x - self.x0) * self.s, self.oy + (self.y1 - y) * self.s


def svg(w, h, body, title, desc):
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" '
        f'role="img" aria-labelledby="t d">\n<title id="t">{escape(title)}</title>\n'
        f'<desc id="d">{escape(desc)}</desc>\n'
        f'<defs><radialGradient id="bg" cx="50%" cy="45%" r="75%">'
        f'<stop offset="0" stop-color="{BG2}"/><stop offset="1" stop-color="{BG}"/></radialGradient></defs>\n'
        f'<rect width="{w}" height="{h}" fill="url(#bg)"/>\n{body}</svg>\n'
    )


def text(x, y, s, size, fill=TEXT, family=SANS, weight=400, anchor="start", extra=""):
    return (f'<text x="{f(x)}" y="{f(y)}" font-family="{family}" font-size="{size}" '
            f'font-weight="{weight}" fill="{fill}" text-anchor="{anchor}" {extra}>{escape(s)}</text>\n')


def lines(x, y, ls, size, lh, **kw):
    return "".join(text(x, y + i * lh, s, size, **kw) for i, s in enumerate(ls))


def arrow(x0, y0, x1, y1, color, w=3):
    """Straight arrow with an explicit head (no markers: renders identically everywhere)."""
    s = f'<line x1="{f(x0)}" y1="{f(y0)}" x2="{f(x1 - 8)}" y2="{f(y1)}" stroke="{color}" stroke-width="{w}"/>\n'
    s += f'<path d="M{f(x1)},{f(y1)} L{f(x1 - 14)},{f(y1 - 8)} L{f(x1 - 14)},{f(y1 + 8)} z" fill="{color}"/>\n'
    return s


def glow_points(proj, rows, color=CYAN, r=5.0):
    out = []
    for r_ in rows:
        px, py = proj(r_["x"], r_["y"])
        out.append(f'<circle cx="{f(px)}" cy="{f(py)}" r="{f(r*3.4)}" fill="{color}" opacity=".10"/>'
                   f'<circle cx="{f(px)}" cy="{f(py)}" r="{f(r*2)}" fill="{color}" opacity=".22"/>'
                   f'<circle cx="{f(px)}" cy="{f(py)}" r="{f(r)}" fill="{color}"/>'
                   f'<circle cx="{f(px)}" cy="{f(py)}" r="{f(r*.4)}" fill="#ffffff"/>')
    return "\n".join(out) + "\n"


def hull(pts):
    pts = sorted(set(pts))
    if len(pts) < 3:
        return pts

    def cross(o, a, b):
        return (a[0]-o[0])*(b[1]-o[1]) - (a[1]-o[1])*(b[0]-o[0])
    lo, up = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0:
            up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]


def centroid(poly):
    a = cx = cy = 0.0
    for i, (x0, y0) in enumerate(poly):
        x1, y1 = poly[(i+1) % len(poly)]
        c = x0*y1 - x1*y0
        a += c
        cx += (x0+x1)*c
        cy += (y0+y1)*c
    if abs(a) < 1e-9:
        return sum(p[0] for p in poly)/len(poly), sum(p[1] for p in poly)/len(poly)
    return cx/(3*a), cy/(3*a)


def by_hold(rows):
    return {n: [r for r in rows if r["hold"] == n] for n, _ in HOLDS}


def wrap(s, width):
    out, cur = [], ""
    for wd in s.split():
        if cur and len(cur) + len(wd) + 1 > width:
            out.append(cur)
            cur = wd
        else:
            cur = f"{cur} {wd}".strip()
    return out + [cur]


# ---------------------------------------------------------------- banner
def banner(rows):
    w, h = 1280, 400
    p = Projection(rows, 850, 40, 390, 320)
    b = glow_points(p, rows, r=3.6)
    b += f'<rect x="1" y="1" width="{w-2}" height="{h-2}" fill="none" stroke="{GOLD}" stroke-opacity=".25" stroke-width="2"/>\n'
    b += f'<rect x="70" y="106" width="64" height="4" fill="{GOLD}"/>\n'
    b += text(70, 184, "Skyshards Quest Markers", 54, GOLD, SERIF, 700)
    b += text(70, 238, "Quest markers for every Skyshard", 30, TEXT)
    b += text(70, 278, "— map and compass", 30, TEXT)
    b += text(70, 338, "Patch for Skyshards by Deadmano · 108 Skyshards · 9 holds", 20, DIM)
    return svg(w, h, b, "Skyshards Quest Markers",
               "Banner with the 108 Skyshard positions as glowing points.")


# ---------------------------------------------------------------- cover
def pill(x, y, label, size=38):
    wd = len(label) * size * 0.55 + 110
    s = (f'<rect x="{f(x)}" y="{y}" width="{f(wd)}" height="84" rx="42" fill="#0e1115" '
         f'stroke="{GOLD}" stroke-width="3"/>\n')
    cx, cy = x + 46, y + 42
    s += f'<path d="M{f(cx)},{cy-15} L{f(cx+11)},{cy} L{f(cx)},{cy+15} L{f(cx-11)},{cy} z" fill="{CYAN}"/>\n'
    s += text(x + 72, y + 54, label, size, TEXT, SANS, 600)
    return s, wd


def cover(rows):
    w, h = 1920, 1080
    p = Projection(rows, 1160, 150, 680, 560)
    b = glow_points(p, rows, r=5.2)
    b += f'<rect x="100" y="250" width="110" height="7" fill="{GOLD}"/>\n'
    b += text(100, 390, "Skyshards", 126, GOLD, SERIF, 700)
    b += text(100, 515, "Quest Markers", 126, GOLD, SERIF, 700)
    b += text(104, 610, "Quest markers for every Skyshard", 48, TEXT)
    b += text(104, 672, "— map and compass", 48, TEXT)
    x = 100
    for label in ("108 markers", "Works mid-playthrough", "Original & ESL builds"):
        s, wd = pill(x, 840, label)
        b += s
        x += wd + 32
    b += text(100, 990, "A patch for Skyshards by Deadmano · Skyrim Special Edition", 28, DIM)
    return svg(w, h, b, "Skyshards Quest Markers",
               "Nexus cover: title, tagline, Skyshard point map and three feature badges.")


# ---------------------------------------------------------------- map
def holdmap(rows):
    w, h = 1600, 1200
    p = Projection(rows, 50, 170, 1190, 930)
    groups = by_hold(rows)
    b = text(w/2, 82, "108 Skyshards across the 9 holds", 52, GOLD, SERIF, 700, "middle")
    b += text(w/2, 126, "Positions of every Skyshard placed by Skyshards, colored by hold", 24, DIM, anchor="middle")
    hulls, dots, labels = "", "", ""
    halo = f'stroke="{BG}" stroke-width="7" stroke-linejoin="round" paint-order="stroke"'
    for name, col in HOLDS:
        pts = [p(r["x"], r["y"]) for r in groups[name]]
        poly = hull(pts)
        d = "M" + " L".join(f"{f(x)},{f(y)}" for x, y in poly) + " z"
        hulls += (f'<path d="{d}" fill="{col}" fill-opacity=".10" stroke="{col}" stroke-opacity=".08" '
                  f'stroke-width="34" stroke-linejoin="round"/>\n'
                  f'<path d="{d}" fill="none" stroke="{col}" stroke-opacity=".55" stroke-width="2" '
                  f'stroke-linejoin="round" stroke-dasharray="7 6"/>\n')
        for x, y in pts:
            dots += (f'<circle cx="{f(x)}" cy="{f(y)}" r="15" fill="{col}" opacity=".18"/>'
                     f'<circle cx="{f(x)}" cy="{f(y)}" r="7" fill="{col}" stroke="{BG}" stroke-width="2"/>\n')
        cx, cy = centroid(poly)
        labels += text(cx, cy - 2, name, 22, col, SANS, 700, "middle", halo)
        labels += text(cx, cy + 22, f"{len(pts)} Skyshards", 18, TEXT, SANS, 500, "middle", halo)
    b += hulls + dots + labels
    lx, ly = 1290, 200
    b += text(lx, ly, "Holds", 26, GOLD, SERIF, 700)
    for i, (name, col) in enumerate(HOLDS):
        y = ly + 50 + i * 52
        b += f'<circle cx="{lx+10}" cy="{y-8}" r="9" fill="{col}" stroke="{BG}" stroke-width="2"/>\n'
        b += text(lx + 34, y, name, 24, TEXT)
        b += text(lx + 270, y, str(len(groups[name])), 24, col, SANS, 700, "end")
    yl = ly + 50 + 9 * 52
    b += f'<line x1="{lx}" y1="{yl-22}" x2="{lx+270}" y2="{yl-22}" stroke="{DIM}" stroke-opacity=".5"/>\n'
    b += text(lx + 34, yl + 10, "Total", 24, GOLD, SANS, 700)
    b += text(lx + 270, yl + 10, str(len(rows)), 24, GOLD, SANS, 700, "end")
    nx, ny = 1430, 940
    b += (f'<path d="M{nx},{ny-60} L{nx+16},{ny+10} L{nx},{ny} L{nx-16},{ny+10} z" fill="{GOLD}"/>\n'
          f'<path d="M{nx},{ny-60} L{nx+16},{ny+10} L{nx},{ny} z" fill="#a98749"/>\n')
    b += text(nx, ny - 76, "N", 28, GOLD, SERIF, 700, "middle")
    b += text(w/2, 1170, "Game coordinates (Tamriel worldspace), aspect ratio preserved", 20, DIM, anchor="middle")
    return svg(w, h, b, "108 Skyshards across the 9 holds",
               "Scatter map of the 108 Skyshard positions colored by hold, with convex hull areas.")


# ---------------------------------------------------------------- how it works
KINDS = {"base": (DIM, FILL_BASE, TEXT), "patch": (GOLD, FILL_PATCH, GOLD), "result": (CYAN, FILL_RESULT, CYAN)}


def box(x, y, w, h, title, body, kind, tsize=24, bsize=20, lh=27):
    stroke, fill, tcol = KINDS[kind]
    s = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="14" fill="{fill}" stroke="{stroke}" stroke-width="2.5"/>\n'
    cx = x + w / 2
    if body:
        s += text(cx, y + 46, title, tsize, tcol, SANS, 700, "middle")
        for i, ln in enumerate(body):
            it = 'font-style="italic"' if ln.startswith("“") or ln.endswith("”") else ""
            s += text(cx, y + 86 + i * lh, ln, bsize, TEXT, SANS, 400, "middle", it)
    else:
        s += text(cx, y + h / 2 + 8, title, tsize, tcol, SANS, 700, "middle")
    return s


def howitworks(rows):
    w, h = 1600, 900
    ex = next(r for r in rows if r["hold"] == "Whiterun" and r["objective_index"] == "50")["objective_text"]
    riddle = wrap(ex, 19)
    riddle[0] = "“" + riddle[0]
    riddle[-1] += "”"
    b = text(w/2, 76, "How the markers work", 46, GOLD, SERIF, 700, "middle")
    for x, fill, st, label, col in ((55, FILL_PATCH, GOLD, "Added by this patch", GOLD),
                                    (330, FILL_BASE, DIM, "Already done by Skyshards", TEXT),
                                    (660, FILL_RESULT, CYAN, "What you see in game", CYAN)):
        b += f'<rect x="{x}" y="112" width="26" height="18" rx="4" fill="{fill}" stroke="{st}" stroke-width="2.5"/>\n'
        b += text(x + 37, 128, label, 20, col, SANS, 600)
    spaced = 'letter-spacing="3"'
    bw, gap, x0, y0, bh = 220, 34, 55, 200, 160
    b += text(55, 180, "SETUP", 18, DIM, SANS, 700, extra=spaced)
    items = [
        ("Hold quest", ["Skyshards in", "Skyrim: Whiterun"], "base", DIM),
        ("Riddle objective", riddle, "base", DIM),
        ("Target", ["added by the patch,", "on the objective"], "patch", GOLD),
        ("Reference Alias", ["forced – added by", "the patch"], "patch", GOLD),
        ("Skyshard", ["placed reference", "in the world"], "base", GOLD),
        ("Quest marker", ["on the map and", "on the compass"], "result", CYAN),
    ]
    for i, (t, bd, k, link) in enumerate(items):
        x = x0 + i * (bw + gap)
        b += box(x, y0, bw, bh, t, bd, k)
        if i:
            b += arrow(x - gap + 4, y0 + bh / 2, x - 3, y0 + bh / 2, link if i != 1 else DIM)
    y2 = 460
    b += text(55, y2 - 20, "WHEN YOU PLAY", 18, DIM, SANS, 700, extra=spaced)
    r2 = [("Absorb the Skyshard", "base"), ("Skyshards completes the objective", "base"), ("Marker disappears", "result")]
    bw2, gap2 = 400, 70
    for i, (t, k) in enumerate(r2):
        x = x0 + i * (bw2 + gap2)
        b += box(x, y2, bw2, 100, t, [], k, tsize=23)
        if i:
            b += arrow(x - gap2 + 4, y2 + 50, x - 3, y2 + 50, DIM if k == "base" else CYAN)
    b += text(x0, y2 + 140, "A hold quest starts when the first Skyshard of that hold is absorbed; "
              "from then on, the remaining Skyshards of the hold are marked.", 20, DIM)
    y3 = 710
    b += text(55, y3 - 20, "EXISTING SAVE", 18, DIM, SANS, 700, extra=spaced)
    b += (f'<rect x="55" y="{y3}" width="1490" height="120" rx="14" fill="{FILL_PATCH}" stroke="{GOLD}" '
          f'stroke-width="2.5" stroke-dasharray="10 7"/>\n')
    b += text(95, y3 + 52, "Existing save? Missing markers are added automatically on load", 30, TEXT, SANS, 600)
    b += (f'<text x="95" y="{y3 + 92}" font-family="{SANS}" font-size="24" fill="{DIM}">'
          f'— or from the MCM: <tspan fill="{GOLD}" font-weight="700">Refresh quest markers</tspan>. '
          f'Riddle texts are never changed.</text>\n')
    return svg(w, h, b, "How the markers work",
               "Diagram: hold quest, riddle objective, target and forced alias added by the patch, Skyshard, marker; "
               "then absorb, complete, marker disappears.")


# ---------------------------------------------------------------- pipeline
def pipeline(rows):
    w, h = 1600, 500
    b = text(w/2, 76, "The patcher pipeline", 46, GOLD, SERIF, 700, "middle")
    b += text(w/2, 118, "C# / .NET 10 + Mutagen console app — rerun it and the plugin is regenerated",
              22, DIM, anchor="middle")
    steps = [("env", ["detect MO2 + game,", "stage Skyshards.esp"]),
             ("dump", ["quests, aliases and", "Skyshard references"]),
             ("map", ["objective ↔ Skyshard,", "cross-checked"]),
             ("build", ["generate the plugin,", "compile Papyrus"]),
             ("verify", ["raw TES4 reader +", "Mutagen read-back"])]
    bw, gap, x0, y0, bh = 225, 30, 50, 170, 170
    mid = y0 + bh / 2
    for i, (name, cap) in enumerate(steps):
        x = x0 + i * (bw + gap)
        gate = name == "verify"
        b += (f'<rect x="{x}" y="{y0}" width="{bw}" height="{bh}" rx="14" fill="{FILL_PATCH if gate else FILL_BASE}" '
              f'stroke="{GOLD if gate else DIM}" stroke-width="2.5"/>\n')
        b += text(x + 18, y0 + 34, str(i + 1), 18, DIM, SANS, 700)
        b += text(x + bw/2, y0 + 80, name, 38, GOLD if gate else TEXT, MONO, 700, "middle")
        b += lines(x + bw/2, y0 + 120, cap, 19, 26, anchor="middle")
        if i:
            b += arrow(x - gap + 3, mid, x - 3, mid, GOLD)
    fx = x0 + 5 * (bw + gap) + 20
    fw = 1550 - fx
    jx = fx - 24
    for j, (name, cap) in enumerate((("deploy", "MO2 mod folder"), ("package", "Nexus archives"))):
        y = y0 + j * 100
        b += (f'<rect x="{fx}" y="{y}" width="{fw}" height="80" rx="14" fill="{FILL_RESULT}" '
              f'stroke="{CYAN}" stroke-width="2.5"/>\n')
        b += text(fx + fw/2, y + 33, name, 28, CYAN, MONO, 700, "middle")
        b += text(fx + fw/2, y + 62, cap, 19, TEXT, anchor="middle")
        b += (f'<path d="M{jx},{y + 40} L{fx - 14},{y + 40}" stroke="{GOLD}" stroke-width="3"/>\n'
              f'<path d="M{fx - 2},{y + 40} L{fx - 16},{y + 32} L{fx - 16},{y + 48} z" fill="{GOLD}"/>\n')
    b += f'<path d="M{x0 + 4 * (bw + gap) + bw + 3},{mid} L{jx},{mid} M{jx},{y0 + 40} L{jx},{y0 + 140}" stroke="{GOLD}" stroke-width="3" fill="none"/>\n'
    b += text(w/2, 440, "Nothing is published to dist/ unless every verify check passes.", 24, TEXT, SANS, 600, "middle")
    return svg(w, h, b, "The patcher pipeline", "Pipeline: env, dump, map, build, verify, then deploy or package.")


def main():
    rows = load()
    assert len(rows) == 108, len(rows)
    OUT.mkdir(parents=True, exist_ok=True)
    for name, fn in (("banner", banner), ("nexus-cover", cover), ("skyshards-map", holdmap),
                     ("how-it-works", howitworks), ("pipeline", pipeline)):
        (OUT / f"{name}.svg").write_text(fn(rows), encoding="utf-8", newline="\n")
        print("wrote", OUT / f"{name}.svg")


if __name__ == "__main__":
    main()
