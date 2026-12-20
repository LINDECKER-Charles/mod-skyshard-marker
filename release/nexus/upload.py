"""Sends the archive in several parts.

The API opens a session and returns one presigned address per part; each part is sent as is, read along the file,
then the storage assembles them and the API waits for the archive to be available before a version claims it. The
same path serves every size: it is the one proven against Nexus Mods, and the only one allowed above 100 MiB."""

import math
import time
from pathlib import Path

AVAILABLE = "available"
POLL_SECONDS = 5
# Ten minutes: Nexus checks the archive before it becomes available.
AVAILABILITY_POLLS = 120


def upload_archive(api, archive, wait=time.sleep):
    """The identifier of an available upload, ready to become a version."""
    path = Path(archive)
    size = path.stat().st_size
    session = api.start_upload(path.name, size)
    part_size, urls = checked_parts(session, size)
    etags = []
    with path.open("rb") as stream:
        for url in urls:
            etags.append(api.put_part(url, stream.read(part_size)))
    api.complete_upload(session.get("complete_presigned_url"), etags)
    api.finalise(session.get("id"))
    await_available(api, session.get("id"), wait)
    return session["id"]


def checked_parts(session, size):
    """One address per part of `part_size_bytes`, the last one possibly shorter."""
    part_size, urls = session.get("part_size_bytes"), session.get("part_presigned_urls")
    if type(part_size) is not int or part_size <= 0 or not isinstance(urls, list):
        raise ValueError("Nexus Mods a rendu une session d'envoi sans découpage lisible.")
    if len(urls) != math.ceil(size / part_size):
        raise ValueError(f"Nexus Mods attend {len(urls)} partie(s) pour {size} octets découpés par {part_size}.")
    return part_size, urls


def await_available(api, upload, wait):
    for _ in range(AVAILABILITY_POLLS):
        if api.upload_state(upload) == AVAILABLE:
            return
        wait(POLL_SECONDS)
    raise ValueError("L'archive envoyée n'est pas devenue disponible sur Nexus Mods.")
