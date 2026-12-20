"""The Nexus Mods files that releases are added to, declared in `release/nexus.json`.

`modId` and each `fileId` are the numeric identifiers the file's *Advanced* tab shows: `modId` is not the number in the
page address. Until the mod page is created, `page` and `modId` are both `null`, and so is every `fileId`: everything
else is checked, nothing is published. There is one main file per build of `Skyshards.esp` the patch targets (`esl`,
`original`), each one the archive CI builds from the committed `dist/<variant>/` folder and adds to the GitHub release;
the workflow `nexus.yml` sends every one of them. A file whose first version has not been uploaded by hand yet has no
`fileId` (`null`): it is checked, never published. The templates only know `{version}`. Each `description` names,
relative to the repository, the text of the file's manual upload, so that both never drift apart."""

import json
import re
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DECLARATION = ROOT / "release/nexus.json"
# Nexus game domain of Skyrim Special Edition, the only game the patch targets.
GAME_DOMAIN = "skyrimspecialedition"
FIELDS = frozenset({"page", "modId", "files"})
FILE_FIELDS = frozenset({"fileId", "displayName", "archiveName", "description"})
FILE_KEY = re.compile(r"[a-z][a-z0-9-]*")
NEXUS_ID = re.compile(r"[1-9][0-9]{0,19}")
PAGE = re.compile(rf"https://www\.nexusmods\.com/{GAME_DOMAIN}/mods/[1-9][0-9]*")
ARCHIVE_NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9._+-]*\.zip")
# Nexus limits: beyond them, the version would be refused once the archive is sent. The file name follows the
# upload form, stricter than API v3: 50 characters at most, made of letters, digits, spaces and _ ' ( ) . -
MAX_DESCRIPTION_LENGTH = 255
MAX_DISPLAY_NAME_LENGTH = 50
DISPLAY_NAME = re.compile(r"[A-Za-z0-9 _'().-]+")
# A version of the usual shape, to try the templates as soon as they are read.
SAMPLE_VERSION = "1.0.0"


@dataclass(frozen=True)
class NexusDeclaration:
    key: str
    page: str | None
    mod_id: str | None
    file_id: str | None
    display_name: str
    archive_name: str
    description: str

    def display_name_of(self, version):
        name = bounded(self.display_name.format(version=version), MAX_DISPLAY_NAME_LENGTH, "Le nom")
        if not DISPLAY_NAME.fullmatch(name):
            raise ValueError(f"Nom de fichier Nexus refusé : {name} (lettres, chiffres, espaces et _ ' ( ) . -).")
        return name

    def archive_name_of(self, version):
        name = self.archive_name.format(version=version)
        if not ARCHIVE_NAME.fullmatch(name):
            raise ValueError(f"Nom d'archive refusé : {name}")
        return name


def bounded(text, limit, label):
    if not text.strip() or len(text) > limit:
        raise ValueError(f"{label} de la version Nexus doit tenir en 1 à {limit} caractères.")
    return text


def read_declarations(path=DECLARATION, root=ROOT):
    """Every declared file, by key, once all of them are valid: a broken one fails whichever is asked."""
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if not isinstance(data, dict) or set(data) != FIELDS:
        raise ValueError(f"La fiche Nexus déclare exactement : {', '.join(sorted(FIELDS))}.")
    files, page, mod_id = data["files"], data["page"], data["modId"]
    named = isinstance(page, str) and isinstance(mod_id, str)
    if not (named or (page is None and mod_id is None)) or not isinstance(files, dict):
        raise ValueError("La fiche Nexus porte une page et un modId (tous deux null avant la création de la page), et "
                         "ses fichiers.")
    if not files or not all(FILE_KEY.fullmatch(key) for key in files):
        raise ValueError("La fiche Nexus déclare au moins un fichier, sous des clés en minuscules.")
    declarations = {key: file_declaration(page, mod_id, key, entry, Path(root))
                    for key, entry in files.items()}
    distinct(declarations)
    return declarations


def read_declaration(file, path=DECLARATION, root=ROOT):
    return declared(read_declarations(path, root), file)


def declared(declarations, file):
    if file not in declarations:
        raise ValueError(f"Fichier Nexus inconnu : {file} (déclarés : {', '.join(sorted(declarations))}).")
    return declarations[file]


def file_declaration(page, mod_id, key, entry, root):
    if not isinstance(entry, dict) or set(entry) != FILE_FIELDS:
        raise ValueError(f"Le fichier Nexus « {key} » déclare exactement : {', '.join(sorted(FILE_FIELDS))}.")
    if (entry["fileId"] is not None and not isinstance(entry["fileId"], str)) \
            or not all(isinstance(entry[field], str) for field in FILE_FIELDS - {"fileId"}):
        raise ValueError(f"Le fichier Nexus « {key} » ne porte que des textes (fileId : null avant son premier envoi).")
    text = bounded(description_file(root, entry["description"]).read_text(encoding="utf-8").strip(),
                   MAX_DESCRIPTION_LENGTH, "La description")
    return validated(NexusDeclaration(key, page, mod_id, entry["fileId"], entry["displayName"], entry["archiveName"], text))


def description_file(root, relative):
    """A file of the repository, never one outside it."""
    base = root.resolve()
    path = (base / relative).resolve()
    if Path(relative).is_absolute() or not path.is_relative_to(base) or not path.is_file():
        raise ValueError(f"Description introuvable dans le dépôt : {relative}")
    return path


def validated(declaration):
    if declaration.page is None:
        if declaration.file_id is not None:
            raise ValueError("Un fichier Nexus n'a pas de fileId tant que la page du mod n'existe pas.")
    elif not PAGE.fullmatch(declaration.page):
        raise ValueError(f"La page du mod doit être une adresse www.nexusmods.com/{GAME_DOMAIN}/mods/.")
    if (declaration.mod_id is not None and not NEXUS_ID.fullmatch(declaration.mod_id)) \
            or (declaration.file_id is not None and not NEXUS_ID.fullmatch(declaration.file_id)):
        raise ValueError("modId et fileId sont les identifiants numériques de l'onglet Advanced du fichier.")
    try:
        declaration.display_name_of(SAMPLE_VERSION)
        declaration.archive_name_of(SAMPLE_VERSION)
    except (KeyError, IndexError, ValueError) as error:
        raise ValueError(f"Gabarit de la fiche Nexus refusé : {error}") from None
    return declaration


def distinct(declarations):
    """Two files never share a Nexus file nor an archive: one would overwrite the other's versions."""
    file_ids = [d.file_id for d in declarations.values() if d.file_id is not None]
    archives = [d.archive_name for d in declarations.values()]
    if len(set(file_ids)) != len(file_ids) or len(set(archives)) != len(archives):
        raise ValueError("Deux fichiers Nexus déclarent le même fileId ou le même nom d'archive.")
