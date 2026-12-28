"""Exercise both release ESPs. No game files or installed MO2 required."""
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import types
import unittest
from unittest.mock import patch
import zlib

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "mo2"))
import skyshards_text as addon
from skyshards_text.quest_text import BASE, MARKERS, synchronize


def marker(variant):
    return (ROOT / "dist" / variant / MARKERS).read_bytes()


def field(tag, data):
    return struct.pack("<4sH", tag, len(data)) + data


def fixture(variant, prefix=b"ES: ", compressed=False, wrong_index=False):
    """Independently construct mock sources and the expected whole binary."""
    patch_data = marker(variant)
    start = patch_data.index(b"GRUP")
    header = patch_data[:start]
    group = patch_data[start:start + 24]
    master = field(b"MAST", b"Skyrim.esm\0")
    src = [b"TES4" + struct.pack("<II", len(master), 512 if variant == "esl" else 0)
           + bytes(12) + master]
    expected, records = [], []
    pos = start + 24
    while pos < len(patch_data):
        h = patch_data[pos:pos + 24]
        stop = pos + 24 + int.from_bytes(h[4:8], "little")
        assert h[:4] == b"QUST" and stop <= len(patch_data)
        if h[15] != 1:
            expected.append(patch_data[pos:stop])
            pos = stop
            continue
        pos += 24
        out, fake = [], []
        while pos < stop:
            tag, length = struct.unpack_from("<4sH", patch_data, pos)
            value = patch_data[pos + 6:pos + 6 + length]
            pos += 6 + length
            if tag in (b"NNAM", b"CNAM", b"FULL"):
                value = prefix + value
            out.append(field(tag, value))
            if tag in (b"EDID", b"FULL", b"INDX", b"QOBJ", b"NNAM", b"CNAM"):
                if wrong_index and tag == b"QOBJ" and value == b"\x0a\0":
                    value = b"\xff\0"
                fake.append(field(tag, value))
        changed = b"".join(out)
        expected.append(h[:4] + struct.pack("<I", len(changed)) + h[8:] + changed)
        raw = b"".join(fake)
        if compressed:
            raw = struct.pack("<I", len(raw)) + zlib.compress(raw)
        records.append(b"QUST" + struct.pack("<II", len(raw), 0x40000 if compressed else 0) + h[12:] + raw)

    def wrap(entries):
        data = b"".join(entries)
        return b"GRUP" + struct.pack("<I", len(data) + 24) + group[8:] + data

    return src[0] + wrap(reversed(records)), header + wrap(expected)


class TextTests(unittest.TestCase):
    def test_exact_bytes_and_idempotence(self):
        for variant in ("original", "esl"):
            for prefix in (b"", b"\xbfD\xf3nde? ", "Éclats célestes ".encode()):
                for compressed in (True, False):
                    with self.subTest(variant=variant, prefix=prefix, compressed=compressed):
                        base, expected = fixture(variant, prefix, compressed)
                        result = synchronize(base, marker(variant))
                        self.assertEqual(expected, result)
                        self.assertEqual(result, synchronize(base, result))
                        self.assertEqual(108, result.count(b"QSTA"))
                        # Each of the two technical quests also has a player alias.
                        self.assertEqual(108 + 2, result.count(b"ALFR"))
                        if prefix:
                            self.assertEqual(252, result.count(prefix))

    def test_mismatch_and_damage(self):
        base, _ = fixture("original")
        for bad in (base[:-1], base[:25], base[:8] + b"\x80" + base[9:],
                    base.replace(b"Eastmarch", b"WrongName", 1),
                    fixture("esl")[0], fixture("original", wrong_index=True)[0]):
            with self.assertRaises(ValueError):
                synchronize(bad, marker("original"))

    def test_standalone(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            src, dst = root / BASE, root / MARKERS
            content, expected = fixture("esl")
            src.write_bytes(content)
            dst.write_bytes(marker("esl"))
            cmd = [sys.executable, str(ROOT / "mo2/skyshards_text/quest_text.py"), str(src), str(dst)]
            subprocess.run(cmd + [str(root / "output")], check=True, capture_output=True)
            self.assertEqual(expected, (root / "output" / MARKERS).read_bytes())
            self.assertNotEqual(0, subprocess.run(cmd + [str(root)], capture_output=True).returncode)
            self.assertEqual(content, src.read_bytes())
            self.assertEqual(marker("esl"), dst.read_bytes())

    def test_profile_launch(self):
        ns = types.SimpleNamespace
        mobase = ns(IPluginFileMapper=object, PluginState=ns(ACTIVE=1),
                    Mapping=lambda *a: a, VersionInfo=lambda *a, **kw: a, ReleaseType=ns(BETA=2))
        warnings = []
        modules = {"mobase": mobase, "PyQt6.QtCore": ns(qWarning=warnings.append, qInfo=lambda _: None)}
        with tempfile.TemporaryDirectory() as tmp, patch.dict(sys.modules, modules):
            root = Path(tmp)
            game_data = root / "Data"
            enabled = {BASE: 1, MARKERS: 1}
            launches = []
            mo = ns(onAboutToRun=lambda fn: launches.append(fn) or True,
                    pluginList=lambda: ns(state=enabled.get),
                    resolvePath=lambda name: str(root / name), profilePath=lambda: str(root),
                    managedGame=lambda: ns(dataDirectory=lambda: ns(absolutePath=lambda: str(game_data))))
            obj = addon.createPlugin()
            self.assertTrue(obj.init(mo))
            launch = launches[0]
            patch_data = marker("original")
            (root / MARKERS).write_bytes(patch_data)
            for prefix, exe in [(b"ES:", "skse64_loader.exe"), (b"FR:", "SkyrimSE.exe")]:
                src, expected = fixture("original", prefix)
                (root / BASE).write_bytes(src)
                self.assertTrue(launch(exe))
                [(cached, destination, directory, create)] = obj.mappings()
                self.assertEqual(expected, Path(cached).read_bytes())
                self.assertEqual((str(game_data / MARKERS), False, False), (destination, directory, create))
                self.assertEqual(src, (root / BASE).read_bytes())
                self.assertEqual(patch_data, (root / MARKERS).read_bytes())
                self.assertTrue(launch("SSEEdit.exe"))
                self.assertEqual([], obj.mappings())
            launch("SkyrimSE.exe")
            enabled[MARKERS] = 0
            self.assertEqual([], obj.mappings())
            enabled[MARKERS] = 1
            (root / BASE).write_bytes(fixture("original", b"")[0])
            self.assertEqual([], obj.mappings())
            self.assertFalse(warnings)
            (root / BASE).write_bytes(b"broken")
            self.assertEqual([], obj.mappings())
            self.assertEqual(1, len(warnings))


if __name__ == "__main__":
    unittest.main()
