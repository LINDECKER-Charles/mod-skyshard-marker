"""Interface pieces and fonts of the game for the film, written to work/video/film/assets/ (gitignored).

    python -I tools/video/art.py

Uses the readers of tools/visuals (swf.py, game.py). The fonts are rebuilt as local TTF files from the glyph outlines of
the installed game's fonts_en.swf, only so that the browser that renders the film can set text with them: like every
extracted file, they must stay out of the repository.
"""
import json
import shutil
import sys
from pathlib import Path

from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "visuals"))
import game  # noqa: E402
import render  # noqa: E402
import swf  # noqa: E402

OUT = ROOT / "work" / "video" / "film" / "assets"
FONTS = {"Futura Condensed": "ui", "Futura CondensedLight": "ui-light", "SkyrimBooks_Handwritten_Bold": "hand",
         "SkyrimBooks_Gaelic": "book"}
UPM = 2048


def _area(poly):
    return sum(x0 * y1 - x1 * y0 for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1])) / 2


def _inside(pt, poly):
    x, y, hit = *pt, False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > y) != (y1 > y) and x < (x1 - x0) * (y - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


def font(source, name):
    k = UPM / source.em
    glyphs, metrics, cmap = {}, {}, {}
    pen = TTGlyphPen(None)
    glyphs[".notdef"], metrics[".notdef"] = pen.glyph(), (UPM // 2, 0)
    for ch, (draw, advance) in source.glyphs.items():
        gid = f"u{ord(ch):04X}"
        polys = [[(x * k, -y * k) for x, y in poly] for _, ps, _ in draw for poly in ps]
        polys = [p[:-1] if p[0] == p[-1] else p for p in polys]
        polys = [p for p in polys if len(p) > 2]
        pen = TTGlyphPen(None)
        for i, p in enumerate(polys):
            hole = sum(_inside(p[0], q) for j, q in enumerate(polys) if j != i) % 2
            if (_area(p) > 0) != bool(hole):  # outlines clockwise, holes the other way
                p = p[::-1]
            pen.moveTo((round(p[0][0]), round(p[0][1])))
            for x, y in p[1:]:
                pen.lineTo((round(x), round(y)))
            pen.closePath()
        g = pen.glyph()
        glyphs[gid], cmap[ord(ch)] = g, gid
        metrics[gid] = (round(advance * k), 0)
    order = list(glyphs)
    fb = FontBuilder(UPM, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    glyf = fb.font["glyf"]
    fb.setupHorizontalMetrics({n: (a, getattr(glyf[n], "xMin", 0) or 0) for n, (a, _) in metrics.items()})
    asc, desc = round(source.ascent * k), round(source.descent * k)
    fb.setupHorizontalHeader(ascent=asc, descent=-abs(desc))
    fb.setupNameTable({"familyName": f"skyrim-{name}", "styleName": "Regular"})
    fb.setupOS2(sTypoAscender=asc, sTypoDescender=-abs(desc), usWinAscent=asc, usWinDescent=abs(desc))
    fb.setupPost()
    pairs = [(a, b, v) for (a, b), v in source.kerning.items() if ord(a) in cmap and ord(b) in cmap and round(v * k)]
    if pairs:
        rules = "\n".join(f"pos {cmap[ord(a)]} {cmap[ord(b)]} {round(v * k)};" for a, b, v in pairs)
        addOpenTypeFeaturesFromString(fb.font, f"feature kern {{\n{rules}\n}} kern;")
    path = OUT / "fonts" / f"skyrim-{name}.ttf"
    fb.save(path)
    return len(cmap), len(pairs)


def main():
    (OUT / "fonts").mkdir(parents=True, exist_ok=True)
    g = game.Game(ROOT / "work" / "game-assets")
    for source, name in FONTS.items():
        print(name, *font(g.fonts[source], name))

    meta = {}

    def save(name, im, origin, scale=1.0):
        """`origin`: pixel of the piece's (0, 0); `scale`: pixels per unit of the interface's 1280x720 stage."""
        im.save(OUT / f"{name}.png")
        meta[name] = {"w": im.width, "h": im.height, "ox": round(origin[0], 2), "oy": round(origin[1], 2), "k": scale}

    save("marker", *g.marker(320, (240, 240, 238)))
    for hold, colour in render.HOLD_COLOUR.items():
        save("marker-" + hold.lower().replace(" ", "-"), *g.marker(160, colour))
    hud, k = g.hud_swf, 3.0
    for name, cid, frame in (("compass-frame", 494, 0), ("compass-strip", 511, 0),
                             ("compass-quest", hud.exports["Compass Marker"], "Quest")):
        save(name, *swf.render_at(hud, cid, k, frame), k)
    strip = hud.get(511)
    letters = sorted((min(x for x, _ in p) + max(x for x, _ in p)) / 2 / swf.TWIPS
                     for fill, polys, _ in strip.paths if fill.color[3] for p in polys)
    meta["compass"] = {"north": letters[0], "ppd": (letters[-1] - letters[0]) / 360, "x0": -145.0, "w": 290.9}
    for name, cid in (("bullet-active", 516), ("bullet-done", 510)):
        save(name, *swf.render_at(g.journal_swf, cid, 4.0), 4.0)
    g.glow_line.save(OUT / "glow-line.png")
    save("emblem-whiterun", g.emblem("Whiterun", 300), (0, 0))
    save("emblem-windhelm", g.emblem("Windhelm", 300), (0, 0))
    shutil.copyfile(ROOT / "docs" / "images" / "logo.png", OUT / "logo.png")
    (OUT / "art.json").write_text(json.dumps(meta, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
