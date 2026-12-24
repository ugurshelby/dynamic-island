"""Fail when a page or Markdown file points at something missing, or an image is too heavy."""
import re
import sys
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import unquote, urlparse

root = Path(__file__).resolve().parent.parent
site = "https://ugurshelby.github.io/dynamic-island/"
heaviest = 700_000
problems = []


class Page(HTMLParser):
    def __init__(self, text):
        super().__init__()
        self.links, self.ids, self.lang, self.bare = [], [], None, []
        self.feed(text)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "html":
            self.lang = attrs.get("lang")
        if "id" in attrs:
            self.ids.append(attrs["id"])
        if tag == "img" and ("alt" not in attrs or not attrs.get("width") or not attrs.get("height")):
            self.bare.append(attrs.get("src"))
        for key in ("href", "src", "poster"):
            if attrs.get(key):
                self.links.append(attrs[key])
        if attrs.get("srcset"):
            self.links += [part.split()[0] for part in attrs["srcset"].split(",")]
        if tag == "meta" and (attrs.get("content") or "").startswith(site):
            self.links.append(attrs["content"])


def check(source, link, ids):
    if link.startswith(site):
        base, link = root / "docs", link[len(site):]
    else:
        base = source.parent
    parts = urlparse(link)
    if parts.scheme or parts.netloc:
        return
    if not parts.path:
        if ids is not None and parts.fragment and parts.fragment not in ids:
            problems.append(f"{source.relative_to(root)}: no section #{parts.fragment}")
        return
    target = base / unquote(parts.path)
    if not target.exists() or target.is_dir() and base != source.parent and not (target / "index.html").exists():
        problems.append(f"{source.relative_to(root)}: missing {link}")


pages = {path: Page(path.read_text(encoding="utf-8")) for path in (root / "docs").rglob("*.html")}
for path, page in pages.items():
    if not page.lang:
        problems.append(f"{path.relative_to(root)}: no language")
    for duplicate in {i for i in page.ids if page.ids.count(i) > 1}:
        problems.append(f"{path.relative_to(root)}: repeated id {duplicate}")
    for image in page.bare:
        problems.append(f"{path.relative_to(root)}: {image} needs alt, width and height")
    for link in page.links:
        check(path, link, page.ids)

english, turkish = pages[root / "docs/index.html"], pages[root / "docs/tr/index.html"]
if english.ids != turkish.ids:
    problems.append("docs: the English and Turkish pages have different sections")

for path in root.rglob("*.md"):
    if {".work", "node_modules", "dist", ".build"} & set(path.relative_to(root).parts):
        continue
    text = re.sub(r"```.*?```", "", path.read_text(encoding="utf-8"), flags=re.S)
    for link in re.findall(r"\]\(([^)\s]+)\)", text) + re.findall(r'(?:src|srcset|href)="([^"]+)"', text):
        check(path, link, None)

for image in (root / "docs/images").rglob("*"):
    if image.is_file() and image.stat().st_size > heaviest:
        problems.append(f"{image.relative_to(root)}: {image.stat().st_size // 1000} kB, the limit is {heaviest // 1000} kB")

print("\n".join(problems) or f"Checked {len(pages)} pages and the Markdown files.")
sys.exit(bool(problems))
