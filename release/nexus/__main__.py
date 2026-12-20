"""Checks, then adds the archive of a release to one of its Nexus Mods files.

`check` reads the declaration (`release/nexus.json`), the text of the page (`docs/nexus/`) and the changes of a
version, offline: CI runs it on every build,
so a version that Nexus would refuse fails on its pull request. It checks every declared file, or the one named by
`--file`. `publish` adds an archive to the declared file named by `--file`: one of the archives CI built from the
committed `dist/` folders and added to the GitHub release, which the workflow `nexus.yml` downloads and sends, file
after file. The API key only comes from the environment (`NEXUS_API_KEY`): never as an argument, never written, never
printed. `preview` writes a standalone HTML page of the page text, to read it before pasting it into Nexus."""

import argparse
import os
import sys
import time
from pathlib import Path

from .api import NexusApi
from .changelog import changes_of, read_changelog
from .declaration import declared, read_declarations
from .page import DEFAULT_PREVIEW, check_page, render_preview
from .publisher import NexusPlan, publish
from .transport import Session, Storage
from .versions import release_version

API_KEY_VARIABLE = "NEXUS_API_KEY"
VERSION_HELP = "version du mod (PatchSettings.Version)"


def parse_arguments(argv):
    parser = argparse.ArgumentParser(prog="python -m release.nexus",
                                     description="Publication d'une release sur Nexus Mods.")
    commands = parser.add_subparsers(dest="command", required=True)
    check = commands.add_parser("check", help="vérifie la fiche Nexus et les nouveautés d'une version, sans réseau")
    check.add_argument("--version", required=True, help=VERSION_HELP)
    check.add_argument("--file", help="fichier de release/nexus.json (défaut : tous)")
    preview = commands.add_parser("preview", help="génère un aperçu HTML hors ligne du texte de la page Nexus")
    preview.add_argument("--version", required=True, help=VERSION_HELP)
    preview.add_argument("--out", type=Path, default=DEFAULT_PREVIEW, help=f"fichier produit (défaut : {DEFAULT_PREVIEW})")
    send = commands.add_parser("publish", help="ajoute l'archive d'une version à un fichier Nexus Mods")
    send.add_argument("--version", required=True, help=VERSION_HELP)
    send.add_argument("--file", required=True, help="fichier de release/nexus.json")
    send.add_argument("--archive", required=True, type=Path, help="archive de cette version pour ce fichier")
    return parser.parse_args(argv)


def plans_of(options):
    """One plan per file to check, or the single plan of the file to publish."""
    version = release_version(options.version)
    declarations, changes = read_declarations(), read_changelog()
    changes_of(changes, version)
    if options.command == "check":
        files = [declared(declarations, options.file)] if options.file is not None else list(declarations.values())
        return [NexusPlan(declaration, version, None, changes) for declaration in files]
    declaration = declared(declarations, options.file)
    if declaration.mod_id is None:
        raise ValueError("La page Nexus Mods du mod n'existe pas encore : la créer (docs/nexus/README.md), puis "
                         "reporter page, modId et fileId dans release/nexus.json.")
    if declaration.file_id is None:
        raise ValueError(f"Le fichier « {options.file} » n'a pas encore de fileId : déposer sa première version à la "
                         "main sur Nexus Mods, puis reporter l'identifiant de son onglet Advanced dans "
                         "release/nexus.json.")
    archive = verified_archive(options.archive, declaration.archive_name_of(version))
    return [NexusPlan(declaration, version, archive, changes)]


def verified_archive(path, expected_name):
    if path.is_symlink() or not path.is_file() or path.stat().st_size == 0:
        raise ValueError(f"L'archive {path} n'est pas un fichier ordinaire non vide.")
    if path.name != expected_name:
        raise ValueError(f"L'archive de cette version s'appelle {expected_name}, pas {path.name}.")
    return path


def describe(plan):
    declaration, version = plan.declaration, plan.version
    target = f"fichier {declaration.file_id}" if declaration.file_id else "fichier à créer à la main"
    return (f"Nexus Mods, fichier {declaration.key} : « {declaration.display_name_of(version)} » "
            f"({declaration.archive_name_of(version)}), {len(changes_of(plan.changes, version))} changement(s), "
            f"{target} de {declaration.page or 'la page à créer'}.")


def connect_to_nexus(api_key):
    return NexusApi(Session(api_key), Storage())


def main(argv=None, environ=os.environ, connect=connect_to_nexus, wait=time.sleep):
    options = parse_arguments(argv)
    try:
        if options.command == "preview":
            print(f"Aperçu de la page Nexus Mods : {render_preview(release_version(options.version), options.out)}")
            return 0
        plans = plans_of(options)
        if options.command == "check":
            check_page()
        api = connect(environ.get(API_KEY_VARIABLE, "")) if options.command == "publish" else None
        for plan in plans:
            print(describe(plan))
            if api is not None:
                publish(api, plan, print, wait)
    except (OSError, ValueError, TypeError, KeyError) as error:
        print(f"Publication Nexus Mods refusée : {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
