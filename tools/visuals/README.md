# Visuals

Two generators, both deterministic:

| Script | Produces | Needs |
|---|---|---|
| `render.py` | `skyshards-map.svg`, `how-it-works.svg`, `pipeline.svg` from `docs/original/mapping.csv` | Python standard library |
| `compose.py` | `banner.png`, `nexus-cover.png` from the cover art of Skyshards | Python 3.13 + Pillow, Windows system fonts, network on first run |

    python tools/visuals/render.py
    python -I tools/visuals/compose.py      # -I: the script parses a downloaded image

`rasterize.sh` (Git Bash) turns the three SVGs into PNGs with headless Edge (Chrome as a fallback):

    bash tools/visuals/rasterize.sh                 # every SVG
    bash tools/visuals/rasterize.sh how-it-works    # only the listed ones

| Image | Size | Made by | Used by |
|---|---|---|---|
| `banner` | 1280x400 | `compose.py` | README header |
| `nexus-cover` | 1920x1080 | `compose.py` | Nexus main image |
| `skyshards-map` | 1600x1200 | `render.py` + `rasterize.sh` | README, Nexus gallery |
| `how-it-works` | 1600x900 | `render.py` + `rasterize.sh` | README, Nexus gallery |
| `pipeline` | 1600x500 | `render.py` + `rasterize.sh` | README |

## Source image of `compose.py`

The cover art of Skyshards (Deadmano) is **not** in the repository. `compose.py` declares its URL and pins its SHA-256:

- `https://staticdelivery.nexusmods.com/mods/1704/images/60748/82660-0-1489160674.jpg` (1920x987, served as WEBP)
- SHA-256 `25807840345c1573241f001cc2b2bdb11775f49b91317d87d68eaba4bd518740`

On first run it downloads the file into `work/visuals-src/nexus-cover/` (gitignored), with a generic User-Agent and
`Accept: */*`. It then checks the hash on every run. On a mismatch it stops and composes nothing: the CDN may have
re-encoded the image. Check the new file by eye, then update the pin. `--src-dir DIR` uses another cache folder.

Only the composed PNGs are versioned. The five images share one palette: the night blue of the Skyshards cover, gold
for the quest marker and for what the patch adds. `compose.py` imports the gold and text colors from `render.py`; its
other colors (veil navy, glow blue) only exist on the raster images.

## Reproducibility

- `compose.py` is byte-reproducible for a given source, Pillow version (last run: Pillow 13.0.0, Python 3.13) and set
  of font files (Palatino Linotype and Segoe UI from `C:/Windows/Fonts`). Two runs produce identical PNGs.
- `render.py` writes byte-identical SVGs.
- Browsers do not produce byte-identical PNGs from one run to the next: rasterize only the SVGs that changed.
