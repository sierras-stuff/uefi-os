#!/usr/bin/env python3
"""Makes the web site: a copy of doc/ and learn/ whose pages also say what a link to them should look like.

Discord, Mastodon and other programs show a preview of a link, with a title, a description and an image. They take these from
<meta> elements (https://ogp.me). Addresses there have to be complete, so the elements can only be added when the address of the
site is known. The texts come from the pages themselves: the title, the first paragraph, and the first image that is large enough.

Usage: make-site.py FOLDER ADDRESS, after make-docs.py. The folder must not exist yet.
"""
import re
import shutil
import sys
from html import escape, unescape
from pathlib import Path
from urllib.parse import quote, urljoin

ROOT = Path(__file__).resolve().parent.parent
NAME = "uefi-os"
START = "doc/index.html"
LONGEST = 300                           # characters of a description. Programs shorten it further.
USUAL_IMAGE = ("doc/images/desktop.png", 1280, 800, "The desktop of uefi-os, with the Forth window and other applications")
COLOUR = "#3c6e9c"                      # of the titles of windows. Discord draws a line in this colour.


def plain(html):
    return " ".join(unescape(re.sub(r"<[^>]+>", "", html)).split())


def shorten(text):
    """Whole sentences if possible, and otherwise whole words"""
    if len(text) <= LONGEST:
        return text
    start = text[:LONGEST]
    end = start.rfind(". ")
    return start[:end + 1] if end > 0 else start[:start.rfind(" ")] + "…"


def image_of(name, main):
    """The first image that is wide enough for a preview: address, width, height and description, or None"""
    for tag in re.findall(r"<img\b[^>]*>", main):
        about = {key: unescape(value) for key, value in re.findall(r'(\w+)="([^"]*)"', tag)}
        width, height = int(about.get("width", 0)), int(about.get("height", 0))
        if width >= 600 and height and 1.1 <= width / height <= 2.2 and not about["src"].endswith(".svg"):
            return urljoin(name, about["src"]), width, height, about.get("alt", "")
    return None


def preview(name, page, site):
    """The elements for one page"""
    title = plain(re.search(r"<title>(.*?)</title>", page, re.S)[1])
    main = page[page.index("<main"):]
    if name.startswith("doc/source/"):
        path = name.removeprefix("doc/source/").removesuffix(".html")
        text, image = f"The source file {path} of {NAME}, with links from each name to its definition.", None
    else:
        text, image = shorten(plain(re.search(r"<p\b[^>]*>(.*?)</p>", main, re.S)[1])), image_of(name, main)
    if not title or not text:
        raise ValueError(f"{name} has no title or no first paragraph")
    picture, width, height, alt = image or USUAL_IMAGE
    if not (ROOT / picture).is_file():
        raise ValueError(f"{name}: there is no image {picture}")
    address = site + quote(name)
    # The name of the site has its own line in a preview.
    short = title.removesuffix(f" - {NAME}")
    # An image of the page itself is shown large, and the one that all others share is small.
    values = [("name", "description", text), ("name", "theme-color", COLOUR),
              ("property", "og:type", "website" if name == START else "article"),
              ("property", "og:site_name", NAME), ("property", "og:title", short), ("property", "og:description", text),
              ("property", "og:url", address), ("property", "og:image", site + quote(picture)),
              ("property", "og:image:width", width), ("property", "og:image:height", height),
              ("property", "og:image:alt", alt),
              ("name", "twitter:card", "summary_large_image" if image else "summary")]
    return "".join([f'<link rel="canonical" href="{escape(address)}">\n',
                    *(f'<meta {kind}="{key}" content="{escape(str(value))}">\n' for kind, key, value in values)])


def main():
    folder, site = Path(sys.argv[1]), sys.argv[2].rstrip("/") + "/"
    for part in "doc", "learn":
        shutil.copytree(ROOT / part, folder / part)
    count = 0
    for file in sorted(folder.rglob("*.html")):
        name, page = file.relative_to(folder).as_posix(), file.read_text()
        if page.count("</head>") != 1:
            raise ValueError(f"{name} needs one </head>")
        file.write_text(page.replace("</head>", preview(name, page, site) + "</head>"))
        count += 1
    # The address of the site itself leads to the documentation. Programs that make previews do not follow it, so it has the same elements.
    (folder / "index.html").write_text(f"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{NAME}</title>
<meta http-equiv="refresh" content="0; url={START}">
{preview(START, (ROOT / START).read_text(), site)}</head>
<body>
<p><a href="{START}">{NAME}</a></p>
</body>
</html>
""")
    print(f"site: {count} pages for {site}")


if __name__ == "__main__":
    main()
