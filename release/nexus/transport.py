"""HTTPS requests to Nexus Mods, without redirects.

The API key only goes to the API (`Session`). The presigned storage addresses only receive the bytes of the archive
(`Storage`): their signature is the authorisation, and no key is ever attached to them."""

import json
import urllib.error
import urllib.request
from urllib.parse import urlsplit

API_BASE = "https://api.nexusmods.com/v3"
JSON_TYPE = "application/json"
BINARY_TYPE = "application/octet-stream"
XML_TYPE = "application/xml"
# A generic client name: nothing that points to the account or the machine.
USER_AGENT = "mod-release"
REQUEST_TIMEOUT_SECONDS = 60
# Socket inactivity timeout, not a total duration: a part weighs tens of megabytes.
PART_TIMEOUT_SECONDS = 600
STORAGE_FAILURE = b"<Error>"


class NexusApiError(ValueError):
    """A refusal of the API, with the detail of its ProblemDetails."""

    def __init__(self, status, detail):
        super().__init__(f"Nexus Mods refuse la requête (HTTP {status}) : {detail}")
        self.status = status


class RefuseRedirects(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, request, fp, code, message, headers, new_url):
        return None


OPENER = urllib.request.build_opener(RefuseRedirects())


def problem_detail(error):
    try:
        body = json.loads(error.read().decode("utf-8"))
    except (OSError, ValueError):
        return error.reason
    if not isinstance(body, dict):
        return error.reason
    fields = [f"{item.get('pointer')} : {item.get('detail')}"
              for item in body.get("errors") or [] if isinstance(item, dict)]
    return "; ".join([str(body.get("detail") or body.get("title") or error.reason), *fields])


def exchange(opener, request, timeout, label):
    try:
        with opener.open(request, timeout=timeout) as response:
            return response.headers, response.read()
    except urllib.error.HTTPError as error:
        if label is None:
            raise NexusApiError(error.code, problem_detail(error)) from None
        raise ValueError(f"{label} refuse la requête (HTTP {error.code}).") from None
    except urllib.error.URLError as error:
        raise ValueError(f"Nexus Mods injoignable : {error.reason}") from None


class Session:
    """The calls of a single API key, which is never returned nor printed."""

    def __init__(self, key, opener=OPENER):
        if not isinstance(key, str) or not key.strip():
            raise ValueError("La clé d'API Nexus Mods (NEXUS_API_KEY) manque.")
        self._headers = {"apikey": key.strip(), "Accept": JSON_TYPE, "User-Agent": USER_AGENT}
        self._opener = opener

    def __repr__(self):
        return "Session(<clé masquée>)"

    def call(self, method, path, payload=None):
        headers = dict(self._headers)
        data = b"" if method == "POST" else None
        if payload is not None:
            data, headers["Content-Type"] = json.dumps(payload).encode("utf-8"), JSON_TYPE
        request = urllib.request.Request(f"{API_BASE}{path}", data=data, method=method, headers=headers)
        _, body = exchange(self._opener, request, REQUEST_TIMEOUT_SECONDS, None)
        return json.loads(body) if body.strip() else {}


def presigned(url):
    parts = urlsplit(url) if isinstance(url, str) else None
    if parts is None or parts.scheme != "https" or not parts.hostname:
        raise ValueError("Nexus Mods a rendu une adresse de stockage qui n'est pas HTTPS.")
    return url


class Storage:
    """The archive storage, reached only through the presigned addresses the API returned."""

    def __init__(self, opener=OPENER):
        self._opener = opener

    def put_part(self, url, data):
        request = urllib.request.Request(presigned(url), data=data, method="PUT",
                                         headers={"Content-Type": BINARY_TYPE, "User-Agent": USER_AGENT})
        headers, _ = exchange(self._opener, request, PART_TIMEOUT_SECONDS, "Le stockage")
        etag = (headers.get("ETag") or "").strip().strip('"')
        if not etag:
            raise ValueError("Le stockage n'a pas rendu l'ETag d'une partie de l'archive.")
        return etag

    def complete(self, url, document):
        request = urllib.request.Request(presigned(url), data=document.encode("utf-8"), method="POST",
                                         headers={"Content-Type": XML_TYPE, "User-Agent": USER_AGENT})
        _, body = exchange(self._opener, request, REQUEST_TIMEOUT_SECONDS, "Le stockage")
        # S3 may refuse the assembly with an HTTP 200, the error in the body.
        if STORAGE_FAILURE in body:
            raise ValueError("Le stockage refuse d'assembler les parties de l'archive.")
