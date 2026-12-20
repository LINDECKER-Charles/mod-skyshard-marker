"""The declared Nexus files name the archives of a release and only carry what the API accepts."""

import copy
import json
import tempfile
import unittest
from pathlib import Path

from release.nexus.declaration import DECLARATION, ROOT, read_declaration, read_declarations

PAGE = "https://www.nexusmods.com/skyrimspecialedition/mods/1"


def published(data):
    """The shipped declaration once its page exists and its files are uploaded: sample identifiers where it has none."""
    data = copy.deepcopy(data)
    data["page"] = data["page"] or PAGE
    data["modId"] = data["modId"] or "11"
    for number, entry in enumerate(data["files"].values(), start=22):
        entry["fileId"] = entry["fileId"] or str(number)
    return data


class DeclarationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)
        self.shipped = published(json.loads(DECLARATION.read_text(encoding="utf-8")))
        for entry in self.shipped["files"].values():
            copied = self.folder / entry["description"]
            copied.parent.mkdir(parents=True, exist_ok=True)
            copied.write_text((ROOT / entry["description"]).read_text(encoding="utf-8"), encoding="utf-8")

    def declare(self, data, file="esl"):
        path = self.folder / "nexus.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return read_declaration(file, path, self.folder)

    def changed(self, file="esl", **changes):
        data = copy.deepcopy(self.shipped)
        data["files"][file].update(changes)
        return data

    def test_the_shipped_declaration_names_the_archive_of_each_variant_and_nothing_else(self):
        declarations = read_declarations()
        self.assertEqual(list(declarations), ["esl", "original"])
        for key, declaration in declarations.items():
            self.assertEqual(declaration.key, key)
            self.assertEqual(declaration.archive_name_of("1.2.0"), f"SkyshardsQuestMarkers-1.2.0-{key}.zip")
            self.assertEqual(declaration.description,
                             (ROOT / f"docs/nexus/{key}-description.txt").read_text(encoding="utf-8").strip())
        self.assertEqual(declarations["esl"].display_name_of("1.2.0"), "Skyshards Quest Markers - Tweaks and ESLed")
        self.assertEqual(declarations["original"].display_name_of("1.2.0"),
                         "Skyshards Quest Markers - Original Skyshards")

    def test_refuses_what_nexus_would_refuse_once_the_archive_is_sent(self):
        description = self.folder / self.shipped["files"]["esl"]["description"]
        for text in ("", "x" * 256):
            description.write_text(text, encoding="utf-8")
            with self.assertRaises(ValueError):
                self.declare(self.shipped)
        with self.assertRaises(ValueError):
            self.declare(self.changed(displayName="x" * 51))

    def test_names_a_file_as_the_upload_form_of_nexus_allows(self):
        for name in ("Skyshards Quest Markers {version} — ESL", "Skyshards Quest Markers: ESL"):
            with self.assertRaises(ValueError):
                self.declare(self.changed(displayName=name))
        esl = self.declare(self.changed(displayName="x" * 40 + " {version}"))
        self.assertEqual(esl.display_name_of("1.0.0"), "x" * 40 + " 1.0.0")
        with self.assertRaises(ValueError):
            esl.display_name_of("1.0.0-beta.10")

    def test_refuses_a_page_of_another_game_or_identifiers_that_are_not_nexus_ones(self):
        for data in ({**self.shipped, "page": "https://example.test/mods/1"},
                     {**self.shipped, "page": "https://www.nexusmods.com/skyrim/mods/1"},
                     {**self.shipped, "modId": "0"}, {**self.shipped, "modId": 11},
                     self.changed(fileId="12a"), self.changed(fileId=22)):
            with self.assertRaises(ValueError):
                self.declare(data)

    def test_refuses_unknown_fields_and_templates(self):
        for data in ({**self.shipped, "extra": "x"}, self.changed(extra="x"),
                     self.changed(archiveName="../{version}.zip"),
                     *(self.changed(displayName=template) for template in ("{build}", "{0}", "{"))):
            with self.assertRaises(ValueError):
                self.declare(data)

    def test_a_broken_file_fails_every_file(self):
        with self.assertRaises(ValueError):
            self.declare(self.changed(file="original", displayName="{build}"), "esl")

    def test_a_file_not_uploaded_yet_has_no_file_id_and_is_still_checked(self):
        self.assertIsNone(self.declare(self.changed(fileId=None)).file_id)
        self.assertEqual(self.declare(self.changed(fileId=None), "original").file_id,
                         self.shipped["files"]["original"]["fileId"])

    def test_refuses_a_description_outside_the_repository(self):
        outside = self.folder.parent / f"{self.folder.name}-outside.txt"
        outside.write_text("outside", encoding="utf-8")
        self.addCleanup(outside.unlink)
        for path in (f"../{outside.name}", str(outside), "docs/nexus/missing.txt"):
            with self.assertRaises(ValueError):
                self.declare(self.changed(description=path))

    def test_refuses_two_files_on_the_same_nexus_file_or_archive(self):
        original = self.shipped["files"]["original"]
        for changes in ({"fileId": original["fileId"]}, {"archiveName": original["archiveName"]}):
            with self.assertRaises(ValueError):
                self.declare(self.changed(**changes))

    def test_a_mod_without_page_yet_is_checked_without_page_nor_file_ids(self):
        unpublished = copy.deepcopy(self.shipped)
        unpublished.update(page=None, modId=None)
        for entry in unpublished["files"].values():
            entry["fileId"] = None
        esl = self.declare(unpublished)
        self.assertEqual((esl.page, esl.mod_id, esl.file_id), (None, None, None))
        for changes in ({"modId": "11"}, {"page": self.shipped["page"]}):
            with self.assertRaises(ValueError):
                self.declare({**unpublished, **changes})
        uploaded = copy.deepcopy(unpublished)
        uploaded["files"]["esl"]["fileId"] = "22"
        with self.assertRaises(ValueError):
            self.declare(uploaded)

    def test_refuses_an_unknown_file_and_a_declaration_without_files(self):
        with self.assertRaises(ValueError):
            self.declare(self.shipped, "ready")
        with self.assertRaises(ValueError):
            self.declare({**self.shipped, "files": {}})
        with self.assertRaises(ValueError):
            self.declare({**self.shipped, "files": {"ESL": self.shipped["files"]["esl"]}}, "ESL")


if __name__ == "__main__":
    unittest.main()
