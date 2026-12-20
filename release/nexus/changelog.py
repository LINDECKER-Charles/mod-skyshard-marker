"""What Nexus Mods lists under a version, taken from .github/CHANGELOG.md.

CHANGELOG.md (Keep a Changelog) is the source, as for the notes of the GitHub release (`release/notes.ps1`). The
version sent lists one line per bullet of every version released since the highest one the Nexus file carries, newest
first: a version that never reached Nexus is not lost. Headings, paragraphs and link definitions are left out; inline
Markdown (links, code, bold) is reduced to its text."""

import re
from pathlib import Path

from .versions import version_key

CHANGELOG = Path(__file__).resolve().parents[2] / ".github" / "CHANGELOG.md"
SECTION = re.compile(r"## \[([^\]]+)\]")
BULLET = re.compile(r"\s*[-*+]\s+(.*)")
HEADING = re.compile(r"#{1,6}\s")
LINK = re.compile(r"\[([^\]]+)\](?:\([^)]*\)|\[[^\]]*\])")
CODE = re.compile(r"`([^`]+)`")
STRONG = re.compile(r"\*\*(.+?)\*\*")


def read_changelog(path=CHANGELOG):
    return parse_changelog(Path(path).read_text(encoding="utf-8"))


def parse_changelog(text):
    """Each `## [version]` section: its changes, one line per bullet, in the order of the file."""
    sections, items, bullet = {}, None, None
    for line in text.splitlines():
        if line.startswith("## "):
            section = SECTION.match(line)
            version = section.group(1) if section else None
            if version in sections:
                raise ValueError(f"CHANGELOG.md a deux sections [{version}].")
            items = sections.setdefault(version, []) if version else None
            bullet = None
        elif items is None:
            continue
        elif start := BULLET.fullmatch(line):
            bullet = [start.group(1)]
            items.append(bullet)
        elif bullet is not None and line.strip() and not HEADING.match(line):
            bullet.append(line.strip())
        else:
            bullet = None
    return {version: tuple(line for parts in items if (line := plain(" ".join(parts))))
            for version, items in sections.items()}


def plain(text):
    for pattern in (LINK, CODE, STRONG):
        text = pattern.sub(r"\1", text)
    return " ".join(text.split())


def changes_of(changes, version):
    lines = changes.get(version)
    if not lines:
        raise ValueError(f"CHANGELOG.md ne liste aucun changement sous [{version}].")
    return lines


def changelog_since(changes, previous, current):
    """The lines of the versions in `(previous, current]`, newest first; those of `current` alone when either is not
    an X.Y.Z version."""
    changes_of(changes, current)
    upper, lower = version_key(current), version_key(previous)
    if upper is None or lower is None:
        covered = [current]
    else:
        covered = sorted((version for version in changes
                          if (key := version_key(version)) is not None and lower < key <= upper),
                         key=version_key, reverse=True)
    return "\n".join(line for version in covered for line in changes[version])
