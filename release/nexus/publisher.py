"""Adds the archive of a release to the declared Nexus file, once per version.

A version the file already carries is never sent again: a rerun, a later push or a version uploaded by hand leaves
Nexus as it is. The changelog is likewise only added to a version that has none yet, as the API only appends. The
version sent archives the previous one and becomes the version of the mod; installation through mod managers follows
the choice of the latest version uploaded. A quarantine by the antivirus scan is reported without failing: only the
support of Nexus lifts it."""

import time
from collections.abc import Mapping
from dataclasses import dataclass
from decimal import Decimal, InvalidOperation
from pathlib import Path

from .changelog import changelog_since
from .declaration import NexusDeclaration
from .upload import upload_archive
from .versions import version_key

MAIN_CATEGORY = "main"
SCAN_REPORTS = {
    "cleared": "Analyse antivirus de Nexus Mods : version {version} validée.",
    "pending": "::notice::Analyse antivirus de Nexus Mods en cours pour la version {version}.",
    "unverified": "::notice::La version {version} attend l'analyse antivirus de Nexus Mods.",
    "quarantined": "::warning::Nexus Mods a mis la version {version} en quarantaine : elle ne se télécharge qu'une "
                   "fois levée par son support.",
}


@dataclass(frozen=True)
class NexusPlan:
    declaration: NexusDeclaration
    version: str
    archive: Path | None  # None for `check`, which sends nothing
    changes: Mapping[str, tuple[str, ...]]


def publish(api, plan, report, wait=time.sleep):
    declaration, version = plan.declaration, plan.version
    if version_key(version) is None:
        raise ValueError(f"La version {version} est une pré-release : elle remplacerait la version principale de "
                         "Nexus Mods, elle n'y est pas publiée.")
    versions = api.versions(declaration.file_id)
    published = find_version(versions, version)
    if published is None:
        refuse_downgrade(versions, version)
        upload = upload_archive(api, plan.archive, wait)
        api.create_version(declaration.file_id, version_request(plan, versions, upload))
        report(f"Version {version} ajoutée au fichier Nexus Mods {declaration.file_id} ({declaration.page}).")
        published = confirmed_version(api, plan)
    else:
        report(f"::notice::La version {version} est déjà sur Nexus Mods : rien à envoyer.")
    publish_changelog(api, plan, previous_version(versions, version), report)
    report(SCAN_REPORTS.get(published.get("security_scan_status"),
                            "::notice::État de l'analyse antivirus de la version {version} inconnu.")
           .format(version=version))


def refuse_downgrade(versions, version):
    """A version below one the file already carries would archive it and bring the page back down."""
    current = version_key(version)
    later = [entry["version"] for entry in versions
             if (key := version_key(entry.get("version"))) is not None and key > current]
    if later:
        raise ValueError(f"Le fichier Nexus Mods porte déjà la version {max(later, key=version_key)}, supérieure à "
                         f"{version} : pas de retour en arrière.")


def find_version(versions, version):
    return next((entry for entry in versions if entry.get("version") == version), None)


def latest_version(versions):
    """The latest version uploaded, according to its position in the file."""
    def position(entry):
        try:
            return Decimal(str(entry.get("position")))
        except InvalidOperation:
            return Decimal("-Infinity")
    return max(versions, key=position, default=None)


def previous_version(versions, version):
    """The highest X.Y.Z version of the file below the one sent; `None` without it."""
    current = version_key(version)
    if current is None:
        return None
    earlier = [entry["version"] for entry in versions
               if (key := version_key(entry.get("version"))) is not None and key < current]
    return max(earlier, key=version_key, default=None)


def version_request(plan, versions, upload):
    declaration, version = plan.declaration, plan.version
    request = {"upload_id": upload, "name": declaration.display_name_of(version),
               "description": declaration.description, "version": version, "file_category": MAIN_CATEGORY,
               "archive_existing_file": True, "update_mod_version": True}
    latest = latest_version(versions)
    if latest is not None and isinstance(latest.get("supports_mod_managers"), bool):
        request["allow_mod_manager_download"] = latest["supports_mod_managers"]
    return request


def confirmed_version(api, plan):
    """The created version, read again: it must carry exactly the archive sent."""
    created = find_version(api.versions(plan.declaration.file_id), plan.version)
    if created is None:
        raise ValueError(f"Nexus Mods ne liste pas la version {plan.version} créée.")
    if created.get("size_in_bytes") != plan.archive.stat().st_size:
        raise ValueError(f"La version {plan.version} de Nexus Mods ne pèse pas le poids de l'archive envoyée.")
    return created


def publish_changelog(api, plan, previous, report):
    declaration, version = plan.declaration, plan.version
    if any(entry.get("version") == version for entry in api.changelogs(declaration.mod_id)):
        report(f"::notice::Les nouveautés de la {version} sont déjà sur Nexus Mods.")
        return
    changelog = changelog_since(plan.changes, previous, version)
    api.add_changelog(declaration.mod_id, version, changelog)
    report(f"Nouveautés de la {version} ajoutées sur Nexus Mods ({len(changelog.splitlines())} ligne(s)).")
