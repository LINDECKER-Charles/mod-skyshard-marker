"""The only Nexus Mods API v3 calls that adding a version needs."""

import re
from xml.sax.saxutils import escape

UPLOAD_ID = re.compile(r"[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")
NEXUS_ID = re.compile(r"[1-9][0-9]{0,19}")
CHANGELOG_PAGE_SIZE = 50


def nexus_id(value):
    if not isinstance(value, str) or not NEXUS_ID.fullmatch(value):
        raise ValueError("Identifiant Nexus Mods attendu.")
    return value


def upload_id(value):
    if not isinstance(value, str) or not UPLOAD_ID.fullmatch(value):
        raise ValueError("Nexus Mods a rendu un identifiant d'envoi inattendu.")
    return value


def data_of(response, kind):
    data = response.get("data") if isinstance(response, dict) else None
    if not isinstance(data, kind):
        raise ValueError("Nexus Mods a rendu une réponse sans ses données.")
    return data


def completion_document(etags):
    """The XML document that assembles the parts, in their order (S3 specification)."""
    parts = "".join(f"<Part><PartNumber>{number}</PartNumber><ETag>{escape(etag)}</ETag></Part>"
                    for number, etag in enumerate(etags, start=1))
    return f"<CompleteMultipartUpload>{parts}</CompleteMultipartUpload>"


class NexusApi:
    def __init__(self, session, storage):
        self._session, self._storage = session, storage

    def versions(self, file_id):
        data = data_of(self._session.call("GET", f"/mod-files/{nexus_id(file_id)}/versions"), dict)
        versions = data.get("versions")
        if not isinstance(versions, list) or not all(isinstance(v, dict) for v in versions):
            raise ValueError("Nexus Mods a rendu une liste de versions illisible.")
        return versions

    def changelogs(self, mod_id):
        """Every entry, page after page."""
        entries, page = [], 1
        while True:
            response = self._session.call(
                "GET", f"/mods/{nexus_id(mod_id)}/changelogs?page={page}&page_size={CHANGELOG_PAGE_SIZE}")
            batch = data_of(response, list)
            entries.extend(entry for entry in batch if isinstance(entry, dict))
            total = (response.get("meta") or {}).get("total_count")
            if not batch or not isinstance(total, int) or len(entries) >= total:
                return entries
            page += 1

    def start_upload(self, filename, size):
        return data_of(self._session.call("POST", "/uploads/multipart",
                                          {"filename": filename, "size_bytes": size}), dict)

    def put_part(self, url, data):
        return self._storage.put_part(url, data)

    def complete_upload(self, url, etags):
        self._storage.complete(url, completion_document(etags))

    def finalise(self, upload):
        self._session.call("POST", f"/uploads/{upload_id(upload)}/finalise")

    def upload_state(self, upload):
        return data_of(self._session.call("GET", f"/uploads/{upload_id(upload)}"), dict).get("state")

    def create_version(self, file_id, request):
        return data_of(self._session.call("POST", f"/mod-files/{nexus_id(file_id)}/versions", request), dict)

    def add_changelog(self, mod_id, version, changelog):
        self._session.call("POST", f"/mods/{nexus_id(mod_id)}/changelogs",
                           {"version": version, "changelog": changelog})
