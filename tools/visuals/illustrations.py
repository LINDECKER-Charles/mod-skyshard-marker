#!/usr/bin/env python3
"""Illustrations of docs/images/ (illustration-*.png): the patch as the game's interface would show it.

Usage: python -I tools/visuals/build.py (extraction, render.py, then this module). This module alone:
    python -I tools/visuals/illustrations.py [ASSETS_DIR]      (default: work/game-assets)

These are illustrations, never screenshots: every image is stamped by `save` with a visible notice, and no 3D scene
is simulated (no landscape behind the HUD, no before/after pair). Interface pieces are the vector shapes of the game's
Scaleform movies, placed where the movie places them (stage 1280x720, scaled); text fields are drawn with the font,
size, colour and letter spacing the movie gives them. What a menu fills in at run time (lists, labels) is laid out
here by hand from the sources below; the MCM panel is drawn without any SkyUI file.

Strings come from the sources only: riddles and positions from docs/original/mapping.csv; quest name and journal log
from dist/original/SkyshardsQuestMarkers.esp (it carries the quest records of Skyshards.esp); MCM labels, statuses and
the restore notification from src/Papyrus/*.psc (each literal is checked against the script), the version from
Version() of SkyshardsQM_Sync.psc; hold names and "Built for" from the patcher sources; menu labels from the game's
translate_english.txt.
"""
import hashlib
import math
import re
import sys
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plugin  # noqa: E402
import swf  # noqa: E402
from game import CELL, Game, load_mapping  # noqa: E402
from render import DARK, GREY, LIGHT, UI, WHITE, Painter, darken, vignette  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
MAPPING = ROOT / "docs" / "original" / "mapping.csv"
PATCH = ROOT / "dist" / "original" / "SkyshardsQuestMarkers.esp"
PAPYRUS = ROOT / "src" / "Papyrus"
SOURCES = ROOT / "src" / "SkyshardsQuestMarkers"
OUT = ROOT / "docs" / "images"

NOTICE = "Illustration rendered from the game files — not an in-game screenshot"
STAGE = (1280, 720)  # Scaleform stage of the interface movies
MEDIUM = UI  # fontconfig.txt: $EverywhereMediumFont = "Futura Condensed"


# ---------------------------------------------------------------- scenario
@dataclass(frozen=True)
class Scenario:
    """One save, shown by every illustration. A hold quest starts when its first Skyshard is absorbed."""
    tracked: str
    absorbed: dict  # hold -> objective indexes of the Skyshards absorbed, for the running hold quests
    completed: tuple  # holds whose quest Skyshards completed (every Skyshard absorbed)


# Whiterun tracked, one Skyshard absorbed (objective 160, next to the stables); Falkreath running, untracked;
# Haafingar completed; the other holds not started. The patch was installed on this save: on load, the markers of
# the running quests are restored.
SCENARIO = Scenario(tracked="Whiterun", absorbed={"Whiterun": (160,), "Falkreath": (10, 20, 30, 40)},
                    completed=("Haafingar",))
JOURNAL_ROWS = 12  # objective rows the journal movie lays out (Entry0..Entry11)
JOURNAL_LIST_HEIGHT = 300  # objective rows kept inside the quests page (QuestsPageRect: 490 px tall, list at y 182)


class Sources:
    """Strings of the repository, each read from (or checked against) its source file."""

    def __init__(self):
        self.rows = load_mapping(MAPPING)
        self.quests = plugin.quests(PATCH)

    @cached_property
    def config_psc(self):
        return (PAPYRUS / "SkyshardsQM_Config.psc").read_text(encoding="utf-8")

    @cached_property
    def sync_psc(self):
        return (PAPYRUS / "SkyshardsQM_Sync.psc").read_text(encoding="utf-8")

    def psc(self, text, source):
        """`text` as written in the script: a literal (or code fragment) that must appear verbatim."""
        if text not in source:
            raise SystemExit(f"illustrations: {text!r} not found in the Papyrus source, update illustrations.py")
        return text

    def config(self, literal):
        return self.psc(f'"{literal}"', self.config_psc)[1:-1]

    def sync(self, literal):
        return self.psc(f'"{literal}"', self.sync_psc)[1:-1]

    @cached_property
    def holds(self):
        """[(display name, Skyshards)] in the HoldNames order of the patcher (Holds.cs)."""
        src = (SOURCES / "Skyshards" / "Holds.cs").read_text(encoding="utf-8")
        holds = [(name, int(n)) for name, n in re.findall(r'new\(Hold\.\w+, "\w+", "([^"]+)", (\d+),', src)]
        counts = {h: sum(r["hold"] == h for r in self.rows) for h, _ in holds}
        if len(holds) != 9 or any(counts[h] != n for h, n in holds):
            raise SystemExit(f"illustrations: Holds.cs {holds} does not match {MAPPING.name} {counts}")
        return holds

    @cached_property
    def version(self):
        """What Version() of the Sync script returns: the "Version" row of the MCM shows it."""
        m = re.search(r'String Function Version\(\)\s+Return "([^"]+)"\s+EndFunction', self.sync_psc)
        if m is None:
            raise SystemExit("illustrations: Version() not found in SkyshardsQM_Sync.psc, update illustrations.py")
        return m[1]

    def info_text(self, option):
        """SetInfoText of the MCM option whose id variable is `option` (OnOptionHighlight)."""
        m = re.search(rf'a_option == {option}\s+SetInfoText\("([^"]+)"\)', self.config_psc)
        if m is None:
            raise SystemExit(f"illustrations: no SetInfoText for {option} in SkyshardsQM_Config.psc")
        return m[1]

    @cached_property
    def built_for(self):
        """BuiltFor of the build whose mapping is used (docs/original): the Nexus name of its Skyshards."""
        src = (SOURCES / "Skyshards" / "SkyshardsVariant.cs").read_text(encoding="utf-8")
        return re.search(r'Original = new\(\s*"original",\s*"([^"]+)"', src)[1]

    def quest(self, hold):
        return self.quests[f"DMN_SkyshardsSkyrim{hold.replace(' ', '')}"]

    def hold_rows(self, hold):
        return [r for r in self.rows if r["hold"] == hold]


class State:
    """What the scenario gives on screen, derived once and checked for consistency."""

    def __init__(self, src, sc=SCENARIO):
        self.src, self.sc = src, sc
        total = dict(src.holds)
        for hold, found in sc.absorbed.items():
            indexes = {int(r["objective_index"]) for r in src.hold_rows(hold)}
            if not set(found) <= indexes or not 0 < len(found) < total[hold]:
                raise SystemExit(f"illustrations: {hold}: absorbed objectives {found} do not fit a running quest")
        self.to_find = {h: total[h] - len(f) for h, f in sc.absorbed.items()}
        self.running = [h for h, _ in src.holds if h in sc.absorbed]
        tracked_rows = src.hold_rows(sc.tracked)
        self.absorbed_rows = [r for r in tracked_rows if int(r["objective_index"]) in sc.absorbed[sc.tracked]]
        self.markers = [r for r in tracked_rows if r not in self.absorbed_rows]
        # The restore pass (SkyshardsQM_Sync.Scan) fills one alias per Skyshard still to find in a running quest.
        self.restored = sum(self.to_find.values())
        if len(self.markers) != self.to_find[sc.tracked]:
            raise SystemExit("illustrations: markers on the map do not match the tracked quest")

    def status(self, hold):
        """SkyshardsQM_Sync.HoldStatus for the scenario."""
        if hold in self.sc.absorbed:
            return f"{self.to_find[hold]}{self.src.sync(' to find')}"
        if hold in self.sc.completed:
            return self.src.sync("Completed")
        return self.src.sync("Not started")

    def marker_count(self, n):
        """SkyshardsQM_Sync.MarkerCount."""
        return self.src.sync("1 quest marker") if n == 1 else f"{n}{self.src.sync(' quest markers')}"

    @property
    def notification(self):
        """Debug.Notification of SkyshardsQM_Sync.Refresh after restoring the markers on load."""
        self.src.psc('Debug.Notification("Skyshards Quest Markers: " + MarkerCount(restored) + " restored.")',
                     self.src.sync_psc)
        return f"Skyshards Quest Markers: {self.marker_count(self.restored)} restored."


# ---------------------------------------------------------------- interface pieces
class Screen(Painter):
    """An image drawn in stage coordinates of the interface movies, scaled by `k` and shifted by `origin`."""

    def __init__(self, game, img, k, origin=(0, 0)):
        super().__init__(game, img)
        self.k, self.origin = k, origin

    def at(self, x, y):
        return self.origin[0] + x * self.k, self.origin[1] + y * self.k

    def piece(self, movie, cid, x, y, frame=0, sx=1.0, sy=1.0, cx=swf.CxForm(), target=None):
        """Character `cid` of `movie` with its origin at stage (x, y), as PlaceObject would put it."""
        im, (ox, oy) = swf.render_at(movie, cid, self.k, frame, swf.Matrix(sx, 0.0, 0.0, sy), cx)
        px, py = self.at(x, y)
        (target or self.img).alpha_composite(im, (round(px - ox), round(py - oy)))

    def field(self, x, y, width, s, size, colour, align="l", spacing=0.0, font=MEDIUM, shrink=False):
        """Text field of a movie at stage (x, y), `width` wide (2 px gutter, first baseline at gutter + ascent)."""
        f = self.game.fonts[font]
        if shrink:
            while size > 8 and self.measure(s, size, spacing, font) > width - 4:
                size -= 0.5
        baseline = y + 2 + f.ascent * size / f.em
        ax = {"l": x + 2, "m": x + width / 2, "r": x + width - 2}[align]
        self.text(self.at(ax, baseline), s, size * self.k, colour, font, align + "s", spacing / size)
        return size

    def measure(self, s, size, spacing=0.0, font=MEDIUM):
        """Ink width in stage px."""
        mask, _ = swf.text_mask(self.game.fonts[font], s, size * self.k, spacing / size)
        box = mask.getbbox()
        return (box[2] - box[0]) / self.k if box else 0

    def wrap(self, s, width, size, spacing=0.0, font=MEDIUM):
        lines, cur = [], ""
        for word in s.split():
            trial = f"{cur} {word}".strip()
            if cur and self.measure(trial, size, spacing, font) > width - 4:
                lines.append(cur)
                cur = word
            else:
                cur = trial
        return lines + [cur]


def backdrop(size, top=(26, 27, 29), bottom=(10, 11, 12)):
    """Neutral dark background: a vertical gradient and a vignette, no scene."""
    w, h = size
    t = np.linspace(0, 1, h)[:, None, None]
    rgb = np.array(top) * (1 - t) + np.array(bottom) * t
    img = Image.fromarray(np.broadcast_to(rgb, (h, w, 3)).round().astype(np.uint8), "RGB").convert("RGBA")
    darken(img, vignette(size, 120, 0.6))
    return img


def save(game, img, name, notice_size):
    """The only writer of illustrations: illustration-<name>.png, stamped with the notice (bottom right)."""
    p = Painter(game, img)
    w, h = img.size
    margin = round(notice_size * 0.9)
    p.text((w - margin, h - margin), NOTICE, notice_size, (205, 205, 200), LIGHT, "rs", 0.03, (DARK + (235,), 4))
    path = OUT / f"illustration-{name}.png"
    img.convert("RGB").save(path, optimize=True)
    print("wrote", path, hashlib.sha256(path.read_bytes()).hexdigest())


# ---------------------------------------------------------------- 1. world map
def world_map(game, src, st):
    """Top view of the tracked hold with the markers of its remaining Skyshards (the game's map is a tilted 3D view)."""
    w, h = 1920, 1080
    k = w / STAGE[0]
    xs = [r["x"] / CELL for r in src.hold_rows(st.sc.tracked)]
    ys = [r["y"] / CELL for r in src.hold_rows(st.sc.tracked)]
    cells_w = 54
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2 - 1.5
    x0, x1 = cx - cells_w / 2, cx + cells_w / 2
    span = cells_w * h / w
    terrain, proj = game.terrain(x0, x1, cy - span / 2, cy + span / 2, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 35))
    darken(img, vignette(img.size, 110, 0.7))
    sc = Screen(game, img, k)

    capital, cap_x, cap_y = game.capitals()[st.sc.tracked]
    em = game.emblem(capital, 46)
    sc.glyph(em, (em.width / 2, em.height / 2), proj(cap_x, cap_y))
    marker, origin = game.marker(46)
    bar_top = (STAGE[1] - 70) * k
    for r in sorted(st.markers, key=lambda r: (-r["y"], r["x"])):
        px, py = proj(r["x"], r["y"])
        if not (30 < px < w - 30 and 30 < py < bar_top - 30):
            raise SystemExit(f"illustration-map: marker of objective {r['objective_index']} off the view")
        sc.glyph(marker, origin, (px, py))

    # Bottom bar of map.swf ("Bottom": shape 687 at (0, 720)) and its buttons' labels (textField at (2, 2)).
    m = game.map_swf
    sc.piece(m, 687, 0, STAGE[1])
    for bx, key in ((85, "$Local Map"), (264, "$Journal"), (622, "$Current Location")):
        sc.field(bx + 2, STAGE[1] - 51 + 2, 148, game.tr(key), 20, WHITE, "l", 0.8)
    return img


# ---------------------------------------------------------------- 2. notification
def notification(game, src, st):
    """HUD message (MessagesBlock > MessageText > tf1 of hudmenu.swf): $EverywhereMediumFont 24, white, spacing 0.8."""
    w, h = 1280, 190
    img = backdrop((w, h))
    sc = Screen(game, img, 1.5, (40, 30))
    sc.field(0, 0, 800, st.notification, 24, (255, 255, 255), "l", 0.8)
    return img


# ---------------------------------------------------------------- 3. compass
def bearing(dx, dy):
    """Compass heading of a direction in game coordinates (x east, y north), degrees clockwise from north."""
    return math.degrees(math.atan2(dx, dy)) % 360


def compass(game, src, st):
    """Compass of hudmenu.swf (Compass sprite: CompassFrame, then DirectionRect masked by CompassMask_mc), facing the
    tracked hold's Skyshards from where the absorbed one stood, with the quest markers ("Compass Marker", Quest)."""
    hud = game.hud_swf
    k = 3.0
    w, h = 1240, 230
    img = backdrop((w, h))
    sc = Screen(game, img, k, (w / 2, 18 - 22 * k + 90))

    strip = hud.get(511)  # DirectionRect's letters N E S W N
    letters = sorted((min(x for x, _ in p) + max(x for x, _ in p)) / 2 / swf.TWIPS
                     for fill, polys, _ in strip.paths if fill.color[3] for p in polys)
    north, ppd = letters[0], (letters[-1] - letters[0]) / 360
    win_x0, win_w = -145.0, 290.9  # CompassMask_mc at (-145, -1), shape 509 0..290.9 wide
    half_deg = (win_w / 2 - 9) / ppd  # marker fully inside the window

    here = st.absorbed_rows[0]
    dist = {bearing(r["x"] - here["x"], r["y"] - here["y"]): math.hypot(r["x"] - here["x"], r["y"] - here["y"])
            for r in st.markers}
    bearings = sorted(dist)
    nearest = min(dist, key=dist.get)

    def rel(b, head):
        return (b - head + 180) % 360 - 180

    def seen(head):
        return [b for b in bearings if abs(rel(b, head)) <= half_deg]

    def readable(head):
        """Markers apart from each other and off the cardinal letters, letters whole (stage px)."""
        xs = sorted(rel(b, head) * ppd for b in seen(head))
        cardinals = [rel(a, head) * ppd for a in (0, 90, 180, 270)]
        return (all(b - a >= 26 for a, b in zip(xs, xs[1:]))
                and all(abs(x - c) >= 16 for x in xs for c in cardinals if abs(c) < win_w / 2)
                and not any(win_w / 2 - 10 < abs(c) < win_w / 2 + 10 for c in cardinals))  # no letter cut by the mask

    # Facing the nearest Skyshard left to find, turned as little as needed for a readable strip of up to 4 markers.
    heading = max((d for d in range(360) if readable(d)),
                  key=lambda d: (min(len(seen(d)), 4), -abs(rel(nearest, d)), -d))

    sc.piece(hud, 494, 1, 22)  # CompassFrame
    win = Image.new("RGBA", (round(win_w * k), h))
    wx, wy = sc.at(win_x0, 0)
    sub = Screen(game, win, k, (-win_x0 * k, sc.origin[1]))
    sub.piece(hud, 511, -(north + heading * ppd), 22, target=win)  # DirectionRect scrolled to the heading
    quest = hud.exports["Compass Marker"]
    for b in seen(heading):
        sub.piece(hud, quest, rel(b, heading) * ppd, 22, frame="Quest", target=win)
    img.alpha_composite(win, (round(wx), 0))
    return img, heading, len(seen(heading))


# ---------------------------------------------------------------- 4. journal
def journal(game, src, st):
    """Quests page of quest_journal.swf, laid out as its movie places the pieces; lists filled by hand."""
    j = game.journal_swf
    w, h = 1920, 1080
    k = w / STAGE[0]
    img = backdrop((w, h))
    sc = Screen(game, img, k)
    grey, light = (170, 170, 170), (221, 221, 221)

    sc.piece(j, 699, 157, 46)  # journal frame
    for i, (tx, key) in enumerate(((300, "$QUESTS"), (566, "$GENERAL STATS"), (830, "$SYSTEM"))):
        sc.field(tx + 2, 53 + 2, 152, game.tr(key), 24, WHITE, "m", 0.8)
        if i == 0:  # JournalTab "selected_up": arrows 668 at (160, 7) mirrored and (-5, 7)
            sc.piece(j, 668, tx + 160, 53 + 7, sx=-1.0)
            sc.piece(j, 668, tx - 5, 53 + 7)

    px, py = 193, 104  # QuestsFader
    sc.piece(j, 533, px + 254, py)  # Divider, frame Right
    sc.piece(j, 536, px + 358, py + 140)  # objectivesHeader
    sc.field(px + 358 + 181, py + 140 + 2, 122, game.tr("$OBJECTIVES"), 24, light, "m", 1.2)

    tracked = src.quest(st.sc.tracked)
    # questTitleEndpieces: the movie picks the frame by quest type (labels Main..DLC02 = types 1..11); the hold
    # quests are side quests (type 8): frame 8, label "Misc".
    sc.piece(j, 549, px + 598, py + 21, frame=7)
    sc.field(px + 490, py + 25, 218, tracked.name.upper(), 24, light, "m", 1.2, shrink=True)
    found = len(st.sc.absorbed[st.sc.tracked])
    log = tracked.logs[found * 10][0]
    for i, ln in enumerate(sc.wrap(log, 600, 24, 0.8)):
        sc.field(px + 301, py + 69 + i * 26, 600, ln, 24, light, "l", 0.8)

    # Title list (QuestTitleList, centred): the selected quest in Entry8, the others below it.
    lx, ly = px, py + 22
    sc.field(lx + 2, ly + 201 + 2, 228, tracked.name.upper(), 27, WHITE, "r", 0.8, shrink=True)
    sc.piece(j, 498, lx + 233, ly + 201 + 11)  # EquipIcon "Equipped": the tracked quest
    others = [hold for hold in st.running if hold != st.sc.tracked]
    for i, hold in enumerate(others):
        sc.field(lx + 2, ly + 239 + i * 25 + 3, 228, src.quest(hold).name.upper(), 16, WHITE, "r", 0.8, shrink=True)

    # Objectives (ObjectiveScrollingList at (300, 182)): rows 35 px apart, a riddle may wrap to a second line.
    ox, oy = px + 300, py + 182
    rows = sorted(src.hold_rows(st.sc.tracked), key=lambda r: int(r["objective_index"]))
    y, shown = 0.0, 0
    for r in rows:
        done = r in st.absorbed_rows
        lines = sc.wrap(r["objective_text"], 545, 24, 1.2)
        if shown == JOURNAL_ROWS or y + 35 + 26 * (len(lines) - 1) > JOURNAL_LIST_HEIGHT:
            break
        sc.piece(j, 510 if done else 516, ox, oy + y)  # bullet of frame "Completed" / "Active"
        for i, ln in enumerate(lines):
            sc.field(ox + 22, oy + y + 3 + i * 26, 545, ln, 24, (153, 153, 153) if done else grey, "l", 1.2)
        y += 35 + 26 * (len(lines) - 1)
        shown += 1
    sc.piece(j, 528, ox + 590, oy + 10, sy=1.49)  # scrollbar
    return img, shown


# ---------------------------------------------------------------- 5. MCM
def mcm(game, src, st):
    """Page of SkyshardsQM_Config, drawn plainly with the game's fonts: no SkyUI file is used."""
    w, h = 1600, 900
    img = backdrop((w, h), (30, 30, 32), (12, 12, 13))
    p = Painter(game, img)
    d = ImageDraw.Draw(img)
    rule, dim = (200, 200, 196, 120), (150, 150, 148)

    box = (90, 70, w - 90, h - 70)
    mask = Image.new("L", img.size)
    ImageDraw.Draw(mask).rectangle(box, fill=190)
    darken(img, mask)
    d.rectangle(box, outline=(200, 200, 196, 110), width=1)
    title = src.psc('ModName = "Skyshards Quest Markers"', src.config_psc).split('"')[1]
    p.text((w / 2, 140), title, 40, WHITE, UI, "ms", 0.06, upper=True)
    p.glow_rule(w / 2, 158, 560, 22, 0.9)

    cols = (150, 830)
    cw = 620
    row_h = 46

    def header(x, y, text):
        p.text((x, y), text, 27, WHITE, UI, "ls", 0.04)
        d.line((x, y + 14, x + cw, y + 14), fill=rule, width=1)

    def option(x, y, label, value, enabled=True, highlight=False):
        if highlight:
            hl = Image.new("L", img.size)
            ImageDraw.Draw(hl).rectangle((x - 12, y - 31, x + cw + 12, y + 13), fill=60)
            img.alpha_composite(Image.merge("RGBA", (*Image.new("RGB", img.size, (255, 255, 255)).split(), hl)))
        p.text((x, y), label, 25, WHITE if enabled else dim, LIGHT, "ls", 0.02)
        if isinstance(value, bool):
            checkbox(x + cw, y - 9, value, WHITE if enabled else dim)
        else:
            p.text((x + cw, y), value, 25, WHITE if enabled else dim, UI, "rs", 0.02)

    def checkbox(right, cy, checked, colour, size=20, ss=4):
        """Plain square box (ticked or not), right-aligned like the values, drawn here: no SkyUI art."""
        s = size * ss
        mark = Image.new("L", (s + 2 * ss, s + 2 * ss))
        md = ImageDraw.Draw(mark)
        md.rectangle((ss, ss, ss + s - 1, ss + s - 1), outline=255, width=2 * ss)
        if checked:
            md.line([(ss + s * 0.22, ss + s * 0.52), (ss + s * 0.43, ss + s * 0.74), (ss + s * 0.80, ss + s * 0.28)],
                    fill=255, width=3 * ss, joint="curve")
        mark = mark.resize((size + 2, size + 2), Image.Resampling.BOX)
        layer = Image.new("RGBA", mark.size, colour[:3] + (255,))
        layer.putalpha(mark)
        img.alpha_composite(layer, (round(right - size - 1), round(cy - size / 2 - 1)))

    x, y = cols[0], 240
    header(x, y, src.config("Quest markers"))
    # Scenario: markers shown (the default), the refresh option highlighted.
    option(x, y + row_h + 14, src.config("Show quest markers"), True)
    option(x, y + 2 * row_h + 14, src.config("Refresh quest markers"), src.config("Up to date"), highlight=True)
    y += 3 * row_h + 14 + row_h  # AddEmptyOption
    header(x, y, src.config("Installation"))
    for i, (label, value) in enumerate(((src.config("Quest system"), src.sync("Full")),
                                        (src.config("Built for"), src.built_for),
                                        (src.config("Version"), src.version))):
        option(x, y + (i + 1) * row_h + 14, label, value, enabled=False)

    x, y = cols[1], 240
    header(x, y, src.config("Hold quests"))
    for i, (hold, _) in enumerate(src.holds):
        option(x, y + (i + 1) * row_h + 14, hold, st.status(hold), enabled=False)

    info = src.info_text("refreshOption")
    d.line((box[0] + 40, 740, box[2] - 40, 740), fill=rule, width=1)
    lines = Screen(game, img, 1).wrap(info, w - 2 * 200, 22, 22 * 0.02, LIGHT)
    for i, ln in enumerate(lines):
        p.text((w / 2, 778 + i * 30), ln, 22, GREY, LIGHT, "ms", 0.02)
    return img


# ---------------------------------------------------------------- entry point
def main(assets=ROOT / "work" / "game-assets"):
    game = Game(assets)
    src = Sources()
    st = State(src)
    absorbed = st.absorbed_rows[0]
    print(f"scenario: {st.sc.tracked} tracked, objective {absorbed['objective_index']} absorbed "
          f"({absorbed['objective_text']}); {len(st.markers)} markers; running {st.running}; "
          f"notification: {st.notification}")
    OUT.mkdir(parents=True, exist_ok=True)
    save(game, world_map(game, src, st), "map-whiterun", 21)
    save(game, notification(game, src, st), "notification", 17)
    img, heading, seen = compass(game, src, st)
    print(f"compass: heading {heading} degrees, {seen} quest markers in view")
    save(game, img, "compass", 17)
    img, shown = journal(game, src, st)
    print(f"journal: {shown} objective rows")
    save(game, img, "journal", 21)
    save(game, mcm(game, src, st), "mcm", 19)


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "work" / "game-assets")
