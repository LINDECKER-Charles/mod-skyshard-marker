# Visuals

The SVGs in `docs/images/` are generated from `docs/original/mapping.csv` (Python standard library only,
deterministic output):

    python tools/visuals/render.py

`rasterize.sh` (Git Bash) turns them into the PNGs used by the README and the Nexus page, with headless Edge
(Chrome as a fallback):

    bash tools/visuals/rasterize.sh                 # every image
    bash tools/visuals/rasterize.sh how-it-works    # only the listed ones

| Image | Size | Used by |
|---|---|---|
| `banner` | 1280x400 | README header |
| `nexus-cover` | 1920x1080 | Nexus main image |
| `skyshards-map` | 1600x1200 | README, Nexus gallery |
| `how-it-works` | 1600x900 | README, Nexus gallery |
| `pipeline` | 1600x500 | README |

Browsers do not produce byte-identical PNGs from one run to the next: rasterize only the images whose SVG changed.
