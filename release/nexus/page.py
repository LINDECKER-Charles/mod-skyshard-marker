"""The text of the Nexus Mods page (`docs/nexus/`): checked offline, and rendered as a standalone preview.

`check_page` reads the summary, the description and the sticky post the way the Nexus editor would: only BBCode tags
the editor knows, balanced and properly nested, no placeholder left, `http(s)` links, `https` images, and every
address of this repository's raw files naming a file the checkout holds. `render_preview` turns the same text into a
single HTML page (inline CSS, no script, no external resource) so the page can be read before anything is pasted into
the form. All text is escaped: nothing in the BBCode becomes markup of its own."""

import html
import os
import re
from dataclasses import dataclass, field
from pathlib import Path
from urllib.parse import quote, unquote, urlsplit

from .declaration import ROOT, read_declarations

NEXUS_DIRECTORY = "docs/nexus"
MOD_NAME = "Skyshards Quest Markers"
MAX_SUMMARY_LENGTH = 350
RAW_PREFIX = "https://raw.githubusercontent.com/LINDECKER-Charles/mod-skyshard-marker/main/"
DEFAULT_PREVIEW = Path("work/nexus-preview/index.html")

# tag -> whether it takes an argument ("=value"): never, always, or optionally. `*` and `line` have no content.
NEVER, ALWAYS, OPTIONAL = "never", "always", "optional"
TAGS = {"b": NEVER, "i": NEVER, "u": NEVER, "s": NEVER, "center": NEVER, "left": NEVER, "right": NEVER,
        "size": ALWAYS, "color": ALWAYS, "font": ALWAYS, "url": OPTIONAL, "img": NEVER, "list": OPTIONAL,
        "*": NEVER, "line": NEVER, "spoiler": OPTIONAL, "quote": OPTIONAL, "code": NEVER, "youtube": NEVER,
        "heading": NEVER}
VOID_TAGS = frozenset({"*", "line"})
BLOCK_TAGS = frozenset({"center", "left", "right", "list", "line", "spoiler", "quote", "code", "heading"})
TAG = re.compile(r"\[(/?)([a-z*]+)(?:=([^\]\n]*))?\]", re.IGNORECASE)
PLACEHOLDER = re.compile(r"\{\{[^}\n]*\}\}")
COLOR = re.compile(r"#[0-9a-fA-F]{3}|#[0-9a-fA-F]{6}|[a-zA-Z]{3,20}")
SIZES = {"1": "0.7em", "2": "0.85em", "3": "1em", "4": "1.15em", "5": "1.4em", "6": "1.7em", "7": "2em"}


class PageError(ValueError):
    """A fault of the page text, located by the line it was found on."""

    def __init__(self, line, message):
        super().__init__(message)
        self.line = line
        self.message = message


@dataclass
class Text:
    value: str
    line: int


@dataclass
class Node:
    name: str
    arg: str | None
    line: int
    children: list = field(default_factory=list)

    def text(self):
        return "".join(child.value for child in self.children if isinstance(child, Text)).strip()


def parse_bbcode(source):
    """The tree of a BBCode text, or a `PageError` at the first fault."""
    root = Node("", None, 1)
    stack = [root]
    position = 0
    for match in TAG.finditer(source):
        line = source.count("\n", 0, match.start()) + 1
        add_text(stack[-1], source[position:match.start()], source, position)
        position = match.end()
        closing, name, arg = match.group(1) == "/", match.group(2).lower(), match.group(3)
        if name not in TAGS:
            raise PageError(line, f"balise BBCode inconnue : [{name}]")
        if closing:
            close_tag(stack, name, line)
        else:
            open_tag(stack, name, arg, line)
    add_text(stack[-1], source[position:], source, position)
    if len(stack) > 1:
        raise PageError(stack[-1].line, f"balise [{stack[-1].name}] non fermée")
    return root


def add_text(parent, value, source, start):
    if value:
        parent.children.append(Text(value, source.count("\n", 0, start) + 1))


def open_tag(stack, name, arg, line):
    rule = TAGS[name]
    if (rule == NEVER and arg is not None) or (rule == ALWAYS and not (arg or "").strip()):
        raise PageError(line, f"[{name}] {'attend' if rule == ALWAYS else 'n’accepte pas'} un argument (=valeur)")
    node = Node(name, arg, line)
    if name == "*" and stack[-1].name != "list":
        raise PageError(line, "[*] hors d'une liste")
    stack[-1].children.append(node)
    if name not in VOID_TAGS:
        stack.append(node)


def close_tag(stack, name, line):
    if name in VOID_TAGS:
        raise PageError(line, f"[{name}] se ferme tout seul : pas de [/{name}]")
    if stack[-1].name == name:
        stack.pop()
    elif any(node.name == name for node in stack[1:]):
        raise PageError(line, f"[/{name}] mal imbriquée : [{stack[-1].name}] (ligne {stack[-1].line}) est encore ouverte")
    else:
        raise PageError(line, f"[/{name}] sans [{name}] ouverte")


def repository_file(url, root):
    """The path of a raw file of this repository that `url` names, `None` for any other address."""
    if not url.startswith(RAW_PREFIX):
        return None
    relative = unquote(url[len(RAW_PREFIX):].split("?")[0].split("#")[0])
    path = (root / relative).resolve()
    if not relative or ".." in Path(relative).parts or not path.is_relative_to(root.resolve()) or not path.is_file():
        raise ValueError(f"le fichier {relative or url} n'existe pas dans le dépôt")
    return relative


def checked_url(url, schemes, root):
    parts = urlsplit(url)
    if parts.scheme not in schemes or not parts.netloc or re.search(r"\s", url):
        raise ValueError(f"adresse refusée ({' ou '.join(sorted(schemes))} attendu) : {url}")
    repository_file(url, root)


def check_tree(node, root):
    for child in node.children:
        if isinstance(child, Text):
            continue
        try:
            check_node(child, root)
        except ValueError as error:
            raise PageError(child.line, str(error)) from None
        check_tree(child, root)


def check_node(node, root):
    if node.name in ("img", "youtube", "code") and any(isinstance(c, Node) for c in node.children):
        raise ValueError(f"[{node.name}] ne contient que du texte")
    if node.name == "img":
        checked_url(node.text(), {"https"}, root)
    elif node.name == "url":
        checked_url(node.arg if node.arg is not None else node.text(), {"http", "https"}, root)


def check_text(source):
    for number, line in enumerate(source.splitlines(), start=1):
        found = PLACEHOLDER.search(line)
        if found:
            raise PageError(number, f"placeholder à renseigner : {found.group(0)}")


def check_bbcode(source, root=ROOT):
    check_text(source)
    tree = parse_bbcode(source)
    check_tree(tree, Path(root))
    return tree


def check_summary(source):
    text = source.strip()
    if not text:
        raise PageError(1, "résumé vide")
    if "\n" in text:
        raise PageError(2, "le résumé tient en une seule ligne")
    if len(text) > MAX_SUMMARY_LENGTH:
        raise PageError(1, f"résumé de {len(text)} caractères, {MAX_SUMMARY_LENGTH} au plus")
    check_text(text)


def page_files(root=ROOT):
    folder = Path(root) / NEXUS_DIRECTORY
    return {"summary": folder / "summary.txt", "description": folder / "description.bbcode",
            "sticky": folder / "sticky-post.bbcode"}


def check_page(root=ROOT):
    """Raises a `ValueError` naming the file and the line of the first fault of the page text."""
    files = page_files(root)
    for key, path in files.items():
        try:
            source = path.read_text(encoding="utf-8")
            check_summary(source) if key == "summary" else check_bbcode(source, root)
        except PageError as error:
            raise ValueError(f"{path.relative_to(Path(root))}:{error.line} : {error.message}") from None
        except OSError as error:
            raise ValueError(f"Texte de la page illisible : {path} ({error.strerror})") from None


@dataclass(frozen=True)
class Renderer:
    """Turns a checked tree into HTML. Images of this repository point at the checkout, relative to the page."""
    root: Path
    directory: Path

    def render(self, node):
        parts, after_block = [], False
        for child in node.children:
            if isinstance(child, Text):
                value = child.value[1:] if after_block and child.value.startswith("\n") else child.value
                parts.append(html.escape(value).replace("\n", "<br>\n"))
                after_block = False
            else:
                parts.append(self.element(child))
                after_block = child.name in BLOCK_TAGS
        return "".join(parts)

    def element(self, node):
        handler = getattr(self, f"tag_{node.name.replace('*', 'item')}", None)
        inner = "" if node.name in VOID_TAGS or handler is None else self.render(node)
        return handler(node, inner) if handler else self.render(node)

    def tag_b(self, node, inner):
        return f"<strong>{inner}</strong>"

    def tag_i(self, node, inner):
        return f"<em>{inner}</em>"

    def tag_u(self, node, inner):
        return f"<u>{inner}</u>"

    def tag_s(self, node, inner):
        return f"<s>{inner}</s>"

    def tag_center(self, node, inner):
        return f'<div class="center">{inner}</div>'

    def tag_right(self, node, inner):
        return f'<div class="right">{inner}</div>'

    def tag_size(self, node, inner):
        return f'<span style="font-size:{SIZES.get(node.arg.strip(), "1em")}">{inner}</span>'

    def tag_color(self, node, inner):
        color = node.arg.strip()
        return f'<span style="color:{color}">{inner}</span>' if COLOR.fullmatch(color) else inner

    def tag_heading(self, node, inner):
        return f"<h3>{inner}</h3>"

    def tag_line(self, node, inner):
        return "<hr>"

    def tag_quote(self, node, inner):
        who = f"<cite>{html.escape(node.arg)}</cite>" if node.arg else ""
        return f"<blockquote>{who}{inner}</blockquote>"

    def tag_code(self, node, inner):
        return f"<pre>{html.escape(node.text())}</pre>"

    def tag_spoiler(self, node, inner):
        title = html.escape(node.arg.strip()) if node.arg and node.arg.strip() else "Spoiler"
        return f"<details><summary>{title}</summary>{inner}</details>"

    def tag_url(self, node, inner):
        target = node.arg if node.arg is not None else node.text()
        return f'<a href="{html.escape(target, quote=True)}" rel="noopener noreferrer">{inner}</a>'

    def tag_youtube(self, node, inner):
        return f'<a href="{html.escape(node.text(), quote=True)}">{html.escape(node.text())}</a>'

    def tag_img(self, node, inner):
        return f'<img src="{html.escape(self.image(node.text()), quote=True)}" alt="">'

    def tag_list(self, node, inner):
        items, current = [], None
        for child in node.children:
            if isinstance(child, Node) and child.name == "*":
                current = []
                items.append(current)
            elif current is not None:
                current.append(child)
        tag = "ol" if node.arg and node.arg.strip() == "1" else "ul"
        body = "".join(f"<li>{self.trimmed(Node('', None, 0, item))}</li>" for item in items)
        return f"<{tag}>{body}</{tag}>"

    def trimmed(self, node):
        return re.sub(r"^(\s|<br>)+|(\s|<br>)+$", "", self.render(node))

    def image(self, url):
        relative = repository_file(url, self.root)
        if relative is None:
            return url
        target = self.root / relative
        try:
            return quote(Path(os.path.relpath(target, self.directory)).as_posix(), safe="/.-_~")
        except ValueError:  # another drive: no relative path exists
            return target.as_uri()


STYLE = """
body{font:16px/1.55 system-ui,sans-serif;max-width:860px;margin:0 auto;padding:1.5rem;color:#222;background:#f6f6f4}
h1{margin:0 0 .3rem}h2{margin:2rem 0 .6rem;padding-bottom:.25rem;border-bottom:1px solid #bbb;font-size:1.1rem;
text-transform:uppercase;letter-spacing:.04em;color:#555}
section{background:#fff;border:1px solid #ddd;border-radius:6px;padding:1rem 1.3rem;margin-bottom:1rem}
img{max-width:100%;height:auto}.center{text-align:center}.right{text-align:right}
details{border:1px solid #ccc;border-radius:4px;padding:.4rem .8rem;margin:.6rem 0;background:#fafafa}
summary{cursor:pointer;font-weight:600}blockquote{margin:.6rem 0;padding:.2rem .9rem;border-left:3px solid #aaa}
pre{overflow:auto;background:#eee;padding:.6rem}hr{border:0;border-top:1px solid #ccc;margin:1rem 0}
dl{margin:0}dt{font-weight:600;margin-top:.8rem}dd{margin:.1rem 0 0}code{background:#eee;padding:0 .25rem}
.note{color:#666;font-size:.85rem}
"""


def render_preview(version, out, root=ROOT):
    """Writes the preview page of a version to `out` and returns its path; the text is checked first."""
    root, out = Path(root).resolve(), Path(out).resolve()
    check_page(root)
    files = page_files(root)
    renderer = Renderer(root, out.parent)
    summary = html.escape(files["summary"].read_text(encoding="utf-8").strip())
    bodies = {key: renderer.render(parse_bbcode(files[key].read_text(encoding="utf-8")))
              for key in ("description", "sticky")}
    uploads = "".join(file_entry(declaration, version) for declaration in read_declarations(root=root).values())
    page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{html.escape(MOD_NAME)} {html.escape(version)} - preview</title><style>{STYLE}</style></head><body>
<p class="note">Local preview of the Nexus page text (branch checkout). Not the rendering of Nexus Mods itself.</p>
<h1>{html.escape(MOD_NAME)}</h1><p><strong>{summary}</strong></p>
<h2>Description</h2><section>{bodies["description"]}</section>
<h2>Files</h2><section><dl>{uploads}</dl></section>
<h2>Sticky post</h2><section>{bodies["sticky"]}</section>
</body></html>
"""
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(page, encoding="utf-8")
    return out


def file_entry(declaration, version):
    return (f"<dt>{html.escape(declaration.display_name_of(version))} <span class=\"note\">(version "
            f"{html.escape(version)})</span></dt><dd>{html.escape(declaration.description)}</dd>"
            f"<dd class=\"note\">Archive : <code>{html.escape(declaration.archive_name_of(version))}</code></dd>")
