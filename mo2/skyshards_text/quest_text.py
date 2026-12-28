"""Copy embedded Skyrim quest strings without decoding or re-encoding them."""
from __future__ import annotations

import argparse
from pathlib import Path
import struct
import zlib

BASE = "Skyshards.esp"
MARKERS = "SkyshardsQuestMarkers.esp"
LIMIT = 16 * 1024 * 1024
COMPRESSED = 0x40000
TEXT = (b"FULL", b"CNAM", b"NNAM")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read_plugin(path):
    with Path(path).open("rb") as stream:
        data = stream.read(LIMIT + 1)
    require(len(data) <= LIMIT, "Unexpected plugin size")
    return data


def records(data):
    pos = 0
    while pos < len(data):
        require(pos + 24 <= len(data), "Truncated record")
        kind, size = struct.unpack_from("<4sI", data, pos)
        end = pos + size + (0 if kind == b"GRUP" else 24)
        require(pos + 24 <= end <= len(data), "Invalid record size")
        yield data[pos:pos + 24], data[pos + 24:end]
        pos = end


def body(header, payload):
    if not struct.unpack_from("<I", header, 8)[0] & COMPRESSED:
        return payload
    require(len(payload) >= 4, "Missing compressed size")
    size = int.from_bytes(payload[:4], "little")
    require(size <= 1024 * 1024, "Oversized quest")
    stream = zlib.decompressobj()
    raw = stream.decompress(payload[4:], size + 1)
    require(stream.eof and not stream.unused_data and len(raw) == size, "Invalid zlib data")
    return raw


def fields(raw):
    pos = 0
    while pos < len(raw):
        require(pos + 6 <= len(raw), "Truncated field")
        kind, size = struct.unpack_from("<4sH", raw, pos)
        pos += 6
        require(kind != b"XXXX" and pos + size <= len(raw), "Unsupported or truncated field")
        yield kind, raw[pos:pos + size]
        pos += size


def plugin(data):
    require(len(data) <= LIMIT, "Oversized file")
    parts = list(records(data))
    require(parts and parts[0][0][:4] == b"TES4", "Missing TES4 header")
    header, payload = parts[0]
    flags = int.from_bytes(header[8:12], "little")
    require(not flags & 0x80, "External STRINGS files are not supported")
    masters = [v.lower() for k, v in fields(payload) if k == b"MAST"]
    groups = [i for i, (h, _) in enumerate(parts) if h[:4] == b"GRUP" and h[8:16] == b"QUST\0\0\0\0"]
    require(len(groups) == 1, "Expected one quest group")
    return parts, groups[0], masters, flags


def indexed(items):
    # A title, a journal entry per stage and an objective per index in these nine quests.
    # Reject ambiguous duplicates instead of guessing from text or file order.
    keys = {}
    stage = objective = None
    for pos, (tag, value) in enumerate(items):
        if tag in (b"INDX", b"QOBJ"):
            require(len(value) == (4 if tag == b"INDX" else 2), "Invalid index")
            if tag == b"INDX":
                stage = value[:2]
            else:
                objective = value
        elif tag in TEXT:
            key = (tag, {b"CNAM": stage, b"NNAM": objective, b"FULL": b""}[tag])
            require(key[1] is not None and key not in keys, "Missing or ambiguous index")
            require(value.endswith(b"\0") and b"\0" not in value[:-1], "Invalid string")
            keys[key] = pos
    return keys


def resized(header, data):
    size = len(data) + (24 if header[:4] == b"GRUP" else 0)
    return header[:4] + struct.pack("<I", size) + header[8:] + data


def synchronize(source, patch):
    src, si, masters, flags = plugin(source)
    dst, di, deps, _ = plugin(patch)
    require(deps == masters + [b"skyshards.esp\0"], "Master list mismatch")
    group, quests = dst[di]
    targets = list(records(quests))
    ids = {h[12:16] for h, _ in targets if h[15] == len(masters)}
    require(len(ids) == 9, "Expected nine hold quests")
    light_ids = all(int.from_bytes(fid[:3], "little") <= 0xFFF for fid in ids)
    require(bool(flags & 0x200) == light_ids, "Original / ESLed flag mismatch")
    originals = {}
    for h, data in records(src[si][1]):
        fid = h[12:16]
        if fid in ids:
            require(h[:4] == b"QUST" and fid not in originals, "Duplicate or invalid quest")
            require(not int.from_bytes(h[8:12], "little") & 0x20, "Deleted quest")
            originals[fid] = list(fields(body(h, data)))
    require(ids == originals.keys(), "Quest IDs differ. Check the Original / ESLed build")
    result = []
    count = 0
    for h, data in targets:
        fid = h[12:16]
        if fid not in ids:
            result.append(h + data)
            continue
        require(fid in originals, "Duplicate override")
        base = originals.pop(fid)
        raw = body(h, data)
        current = list(fields(raw))
        require(current and base, "Empty quest")
        edid = current[0][1]
        require(h[:4] == b"QUST" and current[0] == base[0] and current[0][0] == b"EDID"
                and edid.startswith(b"DMN_SkyshardsSkyrim"), "Quest identity mismatch")
        src_keys, dst_keys = indexed(base), indexed(current)
        require(src_keys.keys() == dst_keys.keys() and (b"FULL", b"") in src_keys,
                "Different journal or objective indices")
        for key, pos in dst_keys.items():
            current[pos] = base[src_keys[key]]
        count += len(dst_keys)
        updated = b"".join(struct.pack("<4sH", k, len(v)) + v for k, v in current)
        if updated == raw:
            result.append(h + data)
        else:
            if int.from_bytes(h[8:12], "little") & COMPRESSED:
                updated = struct.pack("<I", len(updated)) + zlib.compress(updated)
            result.append(resized(h, updated))
    require(not originals and count == 252, "Unexpected quest text count")
    return b"".join(resized(group, b"".join(result)) if i == di else h + data
                    for i, (h, data) in enumerate(dst))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help=BASE)
    parser.add_argument("markers", type=Path, help=MARKERS)
    parser.add_argument("output", type=Path, help="New or empty destination folder")
    args = parser.parse_args()
    try:
        output = synchronize(read_plugin(args.source), read_plugin(args.markers))
        args.output.mkdir(parents=True, exist_ok=True)
        target = args.output / MARKERS
        with target.open("xb") as stream:
            stream.write(output)
        print(f"9 quests, 252 strings. Install with higher file priority: {target}")
    except (OSError, ValueError, zlib.error, IndexError, KeyError) as error:
        parser.error(str(error))


if __name__ == "__main__":
    main()
