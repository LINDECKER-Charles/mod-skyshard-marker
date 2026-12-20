#!/usr/bin/env python3
"""Regenerate every image of docs/images/ from the installed Skyrim Special Edition.

Usage (from anywhere; -I because the script parses files read from the game):
    python -I tools/visuals/build.py [--game DIR] [--skip-extract]

1. GameAssets (tools/visuals/GameAssets, C# + Mutagen) reads the game, read-only: it copies the archive files listed in
   game.ARCHIVE_PATTERNS and exports the Tamriel heightmap, water levels and map markers of Skyrim.esm into
   work/game-assets/ (gitignored). Without --game, the game folder comes from work/environment.json.
2. render.py composes the logo and the five visuals from those files, docs/original/mapping.csv and the Skyshard model
   of Deadmano's repository (skyshard.py: a clone in work/skyrim-se-skyshards, files pinned by SHA-256).
3. illustrations.py renders the illustration-*.png (interface of the game showing the patch, stamped as illustrations).
Nothing read from the game or from the Skyshards repository is written to this one: only the rendered PNGs are.
"""
import argparse
import os
import shutil
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import game  # noqa: E402
import illustrations  # noqa: E402
import render  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "tools" / "visuals" / "GameAssets"
ASSETS = ROOT / "work" / "game-assets"


def game_assets(*args, game_dir=None):
    dotnet = shutil.which("dotnet") or sys.exit("dotnet not found: the .NET SDK is needed to read the game files")
    cmd = [dotnet, "run", "--project", str(PROJECT), "-c", "Release", "--", *args]
    if game_dir:
        cmd += ["--game", str(game_dir)]
    subprocess.run(cmd, cwd=ROOT, check=True, env={**os.environ, "DOTNET_CLI_TELEMETRY_OPTOUT": "1"})


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--game", type=Path, help="Skyrim Special Edition folder (default: work/environment.json)")
    ap.add_argument("--skip-extract", action="store_true", help="reuse work/game-assets/ as it is")
    args = ap.parse_args()
    if not args.skip_extract:
        if ASSETS.exists():
            shutil.rmtree(ASSETS)
        game_assets("extract", "--out", str(ASSETS), *game.ARCHIVE_PATTERNS, game_dir=args.game)
        game_assets("world", "--out", str(ASSETS / "world"), game_dir=args.game)
    render.main(ASSETS)
    illustrations.main(ASSETS)


if __name__ == "__main__":
    main()
