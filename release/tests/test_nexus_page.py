"""The text of the Nexus page is checked offline, and rendered as an escaped, standalone preview."""

import tempfile
import unittest
from pathlib import Path

from release.nexus.declaration import ROOT
from release.nexus.page import (RAW_PREFIX, PageError, check_bbcode, check_page, check_summary, page_files,
                                parse_bbcode, render_preview, Renderer)


def fault(test, source, expected, root=ROOT):
    with test.assertRaises(PageError) as raised:
        check_bbcode(source, root)
    test.assertIn(expected, raised.exception.message)
    return raised.exception


class BBCodeTests(unittest.TestCase):
    def test_well_formed_text_is_accepted(self):
        check_bbcode("[center][b]a[/b] [url=https://example.org/x]b[/url][/center]\n[line]\n"
                     "[list=1]\n[*]one\n[*]two [i]x[/i]\n[/list]\n[spoiler=More]\n[list][*]a[/list]\n[/spoiler]")

    def test_unknown_tag(self):
        self.assertEqual(fault(self, "a\n[blink]x[/blink]", "inconnue").line, 2)

    def test_unclosed_tag(self):
        self.assertEqual(fault(self, "[b]a\nb", "non fermée").line, 1)

    def test_misnested_tags(self):
        fault(self, "[b][i]a[/b][/i]", "mal imbriquée")

    def test_closing_without_opening(self):
        fault(self, "a[/b]", "sans [b]")

    def test_item_outside_list(self):
        fault(self, "[b][*]a[/b]", "hors d'une liste")
        fault(self, "[*]a", "hors d'une liste")

    def test_line_is_empty(self):
        fault(self, "[line]a[/line]", "pas de [/line]")
        fault(self, "[line=3]", "n’accepte pas")

    def test_required_argument(self):
        fault(self, "[size]a[/size]", "attend un argument")

    def test_placeholder(self):
        self.assertEqual(fault(self, "ok\n{{AUTHOR_NEXUS_NAME}}", "placeholder").line, 2)

    def test_links_are_http_only(self):
        fault(self, "[url=javascript:alert(1)]x[/url]", "adresse refusée")
        fault(self, "[url]ftp://example.org/a[/url]", "adresse refusée")
        check_bbcode("[url]http://example.org/a[/url]")

    def test_images_are_https_only(self):
        fault(self, "[img]http://example.org/a.png[/img]", "adresse refusée")

    def test_repository_image_must_exist(self):
        check_bbcode(f"[img]{RAW_PREFIX}docs/images/nexus-cover.png[/img]")
        fault(self, f"[img]{RAW_PREFIX}docs/images/absent.png[/img]", "n'existe pas dans le dépôt")
        fault(self, f"[url]{RAW_PREFIX}../etc/passwd[/url]", "n'existe pas dans le dépôt")


class SummaryTests(unittest.TestCase):
    def test_valid(self):
        check_summary("x" * 350 + "\n")

    def test_too_long(self):
        with self.assertRaises(PageError):
            check_summary("x" * 351)

    def test_empty_or_multiline(self):
        for text in ("  \n", "a\nb"):
            with self.assertRaises(PageError):
                check_summary(text)


class RenderTests(unittest.TestCase):
    def render(self, source, directory=ROOT / "work/nexus-preview"):
        return Renderer(ROOT, directory).render(parse_bbcode(source))

    def test_text_is_escaped(self):
        rendered = self.render("<script>alert(1)</script> & <Hold>")
        self.assertNotIn("<script>", rendered)
        self.assertIn("&lt;script&gt;", rendered)
        self.assertIn("&amp; &lt;Hold&gt;", rendered)

    def test_link_target_is_escaped(self):
        self.assertIn('href="https://example.org/?a=1&amp;b=&quot;"',
                      self.render('[url=https://example.org/?a=1&b="]x[/url]'))

    def test_spoiler_becomes_details(self):
        rendered = self.render("[spoiler=How it <works>]hidden[/spoiler]")
        self.assertIn("<details><summary>How it &lt;works&gt;</summary>hidden</details>", rendered)

    def test_list_items(self):
        self.assertIn("<ol><li>a</li><li>b</li></ol>", self.render("[list=1]\n[*]a\n[*]b\n[/list]"))

    def test_repository_image_is_rewritten_to_the_checkout(self):
        rendered = self.render(f"[img]{RAW_PREFIX}docs/images/nexus-cover.png[/img]")
        self.assertIn('src="../../docs/images/nexus-cover.png"', rendered)
        self.assertNotIn("githubusercontent", rendered)

    def test_other_image_is_kept(self):
        self.assertIn('src="https://example.org/a.png"', self.render("[img]https://example.org/a.png[/img]"))

    def test_bad_color_is_dropped(self):
        self.assertNotIn("style", self.render('[color=red;background:url(x)]a[/color]'))


class ShippedPageTests(unittest.TestCase):
    def test_shipped_text_is_valid(self):
        check_page()

    def test_missing_file_is_named(self):
        with tempfile.TemporaryDirectory() as folder:
            with self.assertRaisesRegex(ValueError, "summary.txt"):
                check_page(Path(folder))

    def test_error_names_file_and_line(self):
        with tempfile.TemporaryDirectory() as folder:
            for path in page_files(Path(folder)).values():
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text("ok", encoding="utf-8")
            page_files(Path(folder))["sticky"].write_text("a\n[b]x", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, r"sticky-post\.bbcode:2 : .*non fermée"):
                check_page(Path(folder))

    def test_preview_is_standalone(self):
        with tempfile.TemporaryDirectory() as folder:
            out = render_preview("1.0.0", Path(folder) / "index.html")
            page = out.read_text(encoding="utf-8")
        for expected in ("Skyshards Quest Markers - Tweaks and ESLed", "SkyshardsQuestMarkers-1.0.0-original.zip",
                         "<details>", "docs/images/nexus-cover.png"):
            self.assertIn(expected, page)
        for forbidden in ("<script", "githubusercontent.com/LINDECKER-Charles/mod-skyshard-marker/main"):
            self.assertNotIn(forbidden, page)
        self.assertLess(page.index("<h1>"), page.index("Files</h2>"))
        self.assertLess(page.index("Files</h2>"), page.index("Sticky post"))


if __name__ == "__main__":
    unittest.main()
