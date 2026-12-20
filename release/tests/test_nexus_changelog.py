"""Nexus Mods lists, under a version, one line per change of the changelog since the version it already carries."""

import unittest

from release.nexus.changelog import changelog_since, parse_changelog, read_changelog
from release.nexus.versions import release_version, version_key

CHANGELOG = """# Changelog

Intro paragraph, not a change.

## [Unreleased]

- Not released yet.

## [1.2.0] - 2026-12-20

Release summary, not a change.

### Added

- Markers on the `DMN_SkyshardsSkyrimWhiterun` objectives, see
  [the mapping](docs/esl/mapping.csv).
- **Bold** start,
lazy continuation.

### Fixed

* Starred bullet.
  - Nested bullet.

## [1.1.0] - 2026-12-10

- Middle.

## [1.0.0] - 2026-12-02

- First.

[1.2.0]: https://example.test/compare/v1.1.0...v1.2.0
"""


class ParseTests(unittest.TestCase):
    def test_one_plain_line_per_bullet_without_headings_nor_paragraphs(self):
        changes = parse_changelog(CHANGELOG)
        self.assertEqual(changes["1.2.0"], (
            "Markers on the DMN_SkyshardsSkyrimWhiterun objectives, see the mapping.",
            "Bold start, lazy continuation.",
            "Starred bullet.",
            "Nested bullet."))
        self.assertEqual(changes["1.0.0"], ("First.",))
        self.assertEqual(list(changes), ["Unreleased", "1.2.0", "1.1.0", "1.0.0"])

    def test_refuses_a_version_declared_twice(self):
        with self.assertRaises(ValueError):
            parse_changelog("## [1.0.0]\n\n- a\n\n## [1.0.0]\n\n- b\n")

    def test_a_heading_without_version_closes_the_previous_section(self):
        self.assertEqual(parse_changelog("## [1.0.0]\n\n- a\n\n## Notes\n\n- b\n"), {"1.0.0": ("a",)})

    def test_the_shipped_changelog_lists_changes_for_each_version(self):
        changes = read_changelog()
        self.assertTrue(changes["1.0.0"])
        self.assertTrue(all(line and "\n" not in line for lines in changes.values() for line in lines))


class SinceTests(unittest.TestCase):
    def setUp(self):
        self.changes = parse_changelog(CHANGELOG)

    def test_covers_every_version_since_the_previous_one_newest_first(self):
        self.assertEqual(changelog_since(self.changes, "1.0.0", "1.2.0").splitlines()[-1], "Middle.")
        self.assertEqual(len(changelog_since(self.changes, "1.0.0", "1.2.0").splitlines()), 5)

    def test_only_the_current_version_without_a_known_previous_one(self):
        self.assertEqual(changelog_since(self.changes, None, "1.1.0"), "Middle.")
        self.assertEqual(changelog_since(self.changes, "custom", "1.1.0"), "Middle.")

    def test_refuses_a_version_without_changes(self):
        with self.assertRaises(ValueError):
            changelog_since(self.changes, None, "2.0.0")
        with self.assertRaises(ValueError):
            changelog_since(parse_changelog("## [1.0.0]\n\nOnly a paragraph.\n"), None, "1.0.0")


class VersionTests(unittest.TestCase):
    def test_orders_plain_versions_only(self):
        self.assertEqual(version_key("1.10.2"), (1, 10, 2))
        self.assertIsNone(version_key("1.1.0-beta.1"))
        self.assertIsNone(version_key("v1.0.0"))

    def test_accepts_the_versions_of_patch_settings_only(self):
        self.assertEqual(release_version("1.1.0-beta.1"), "1.1.0-beta.1")
        for refused in ("1.0", "01.0.0", "1.0.0+build", "../1.0.0", None):
            with self.assertRaises(ValueError):
                release_version(refused)


if __name__ == "__main__":
    unittest.main()
