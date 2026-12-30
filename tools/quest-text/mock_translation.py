"""Makes a Skyshards.esp that passes for a translation, to see in game where the hold quests take their texts from.

Every title, objective and journal entry of the quests gets a mark instead of its first letters: the sizes do not
change, so the plugin stays valid. It holds the work of Deadmano: for local tests, never to be shared.
"""
import argparse
from pathlib import Path
import struct

MARK = "[TEST é] ".encode()
TEXTS = (b"FULL", b"CNAM", b"NNAM")
COMPRESSED = 0x40000


def records(data, start, end):
    while start < end:
        kind, size, flags = struct.unpack_from("<4sII", data, start)
        stop = start + (size if kind == b"GRUP" else size + 24)
        yield kind, flags, start + 24, stop
        start = stop


def mark_quest(data, start, end):
    count = 0
    while start < end:
        kind, size = struct.unpack_from("<4sH", data, start)
        start += 6
        if kind in TEXTS and size > len(MARK) + 1:
            data[start:start + len(MARK)] = MARK
            count += 1
        start += size
    return count


def mark(plugin):
    data = bytearray(plugin)
    count = 0
    for kind, label, start, end in records(data, 0, len(data)):
        if kind == b"GRUP" and struct.pack("<I", label) == b"QUST":
            for _, flags, first, last in records(data, start, end):
                if flags & COMPRESSED:
                    raise ValueError("compressed quest")
                count += mark_quest(data, first, last)
    return bytes(data), count


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", type=Path, help="Skyshards.esp of the load order")
    parser.add_argument("output", type=Path, help="Skyshards.esp to write, in another mod folder")
    args = parser.parse_args()
    if args.output.exists():
        parser.error(f"{args.output} exists")
    plugin, count = mark(args.source.read_bytes())
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_bytes(plugin)
    print(f"{count} texts marked: {args.output}")


if __name__ == "__main__":
    main()
