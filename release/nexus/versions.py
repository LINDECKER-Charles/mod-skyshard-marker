"""Versions as `PatchSettings.Version` declares them, and the order of the X.Y.Z ones."""

import re

# Semantic Versioning, without build metadata: the version also names the archive and the Nexus version.
RELEASE_VERSION = re.compile(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z.-]+)?")


def release_version(text):
    if not isinstance(text, str) or not RELEASE_VERSION.fullmatch(text):
        raise ValueError(f"Version attendue sous la forme X.Y.Z : {text!r}.")
    return text


def version_key(text):
    """`1.2.3` → `(1, 2, 3)`; `None` for anything that is not a plain X.Y.Z version (pre-releases included)."""
    match = RELEASE_VERSION.fullmatch(text) if isinstance(text, str) else None
    return tuple(int(part) for part in match.groups()[:3]) if match and match.group(4) is None else None
