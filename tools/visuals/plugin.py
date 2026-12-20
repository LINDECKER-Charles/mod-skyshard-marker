"""Read-only access to the quest texts of a Skyrim SE plugin (TES4 format), for the illustrations.

Only what the journal illustration quotes: the name of a quest (FULL), the log entry of each stage (INDX -> CNAM) and
the text of each objective (QOBJ -> NNAM). Strings must be inline (no localized plugin); compressed records are
inflated.
"""
import struct
import zlib
from dataclasses import dataclass, field

RECORD_HEADER = 24
COMPRESSED = 0x00040000
LOCALIZED = 0x00000080


@dataclass
class Quest:
    editor_id: str
    name: str = ""
    logs: dict = field(default_factory=dict)  # stage index -> log entries
    objectives: dict = field(default_factory=dict)  # objective index -> text


def _subrecords(data):
    pos, big = 0, None
    while pos < len(data):
        sig, size = struct.unpack_from("<4sH", data, pos)
        pos += 6
        if sig == b"XXXX":
            big = struct.unpack_from("<I", data, pos)[0]
            pos += size
            continue
        if big is not None:
            size, big = big, None
        yield sig, data[pos:pos + size]
        pos += size


def _text(raw):
    return raw.split(b"\0", 1)[0].decode("utf-8")


def _quest(editor_id, data):
    quest, stage, objective = Quest(editor_id), None, None
    for sig, raw in _subrecords(data):
        if sig == b"FULL":
            quest.name = _text(raw)
        elif sig == b"INDX":
            stage, objective = struct.unpack_from("<h", raw)[0], None
        elif sig == b"CNAM" and stage is not None:
            quest.logs.setdefault(stage, []).append(_text(raw))
        elif sig == b"QOBJ":
            objective, stage = struct.unpack_from("<h", raw)[0], None
        elif sig == b"NNAM" and objective is not None:
            quest.objectives[objective] = _text(raw)
        elif sig == b"ANAM":  # aliases follow the objectives
            stage = objective = None
    return quest


def quests(path):
    """{EditorID: Quest} of every QUST record of the plugin."""
    buf = open(path, "rb").read()
    if buf[:4] != b"TES4":
        raise ValueError(f"{path}: not a TES4 plugin")
    if struct.unpack_from("<I", buf, 8)[0] & LOCALIZED:
        raise ValueError(f"{path}: localized plugin, strings are not inline")
    out = {}
    pos = RECORD_HEADER + struct.unpack_from("<I", buf, 4)[0]
    stack = []
    while pos < len(buf):
        sig, size, flags = struct.unpack_from("<4sII", buf, pos)
        if sig == b"GRUP":
            stack.append(pos + size)
            pos += RECORD_HEADER
        else:
            data = buf[pos + RECORD_HEADER:pos + RECORD_HEADER + size]
            pos += RECORD_HEADER + size
            if sig == b"QUST":
                if flags & COMPRESSED:
                    data = zlib.decompress(data[4:])
                fields = dict(_subrecords(data))
                editor_id = _text(fields.get(b"EDID", b""))
                out[editor_id] = _quest(editor_id, data)
        while stack and pos >= stack[-1]:
            stack.pop()
    return out
