#!/usr/bin/env python3
"""Makes doc/source/, a copy of the source code as web pages, and checks doc/ and learn/.

The pages in doc/ and learn/ are written by hand. They link to code by name, as in
source/src/kernel/memory/memory.c.html#pages_alloc, so that links survive when lines
move. This script gives every definition such an anchor, and fails if

- a link in doc/ or learn/ goes to something that does not exist (any more),
- the menu of a folder is not the same in all its pages, or a page is not in it,
- doc/words.html and the pages in doc/words/ do not have the same words,
- a source file is not mentioned in doc/, or
- a word in src/kernel/forth/words/, first.fs or core.fs is missing from doc/words.html.

It needs nothing but Python. Usage: make-docs.py, or just "make doc". With --pages FOLDER, it checks nothing and puts a copy of
doc/ and learn/ with the source pages there, for the disk of the OS.
"""
import posixpath
import re
import shutil
import sys
from html import escape
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import quote, unquote

ROOT = Path(__file__).resolve().parent.parent
DOC = ROOT / "doc"
PAGE_FOLDERS = ("doc", "doc/words", "learn")
OUTPUT = DOC / "source"
FOLDERS = ("src", "applications", "drivers", "libraries", "tests", "tools")
OTHER_FILES = ("Makefile", "linker.ld")
# The order in which Forth reads its files. Later definitions replace earlier
# ones, and some files are not part of the system.
LOAD = "src/load.fs"
FORTH_ORDER = re.findall(r'incbin "(.*?)"',
                         (ROOT / "src/kernel/forth/core.asm").read_text())


def forth_path(name):
    """Where a file of the folder forth comes from"""
    return name if name.startswith(("applications/", "drivers/", "libraries/")) else "src/" + name


def with_included(path):
    """A Forth file, and those that it includes, which can include others."""
    for name in re.findall(r"^include (\S+)", (ROOT / path).read_text(), re.M):
        yield from with_included(forth_path(name))
    yield path


FORTH_ORDER += with_included(LOAD)
# The process of an application or a driver loads its files on top of these, without those of others.
def loaded_by(file):
    """The files of the libraries that a program or a library uses, and then its own"""
    text = file.read_text()
    for name in re.findall(r"^uses:\s*(\S+)", text, re.M):
        yield from loaded_by(ROOT / f"libraries/{name}/{name}.lib")
    for name in re.findall(r"^load:\s*(\S+)", text, re.M):
        yield from with_included(forth_path(name))


PROGRAMS = [list(dict.fromkeys(loaded_by(file)))
            for file in sorted([*ROOT.glob("applications/*/*.app"), *ROOT.glob("drivers/*/*.driver")])]
WORDS_ASM = re.findall(r'%include "(.*?)"',
                       (ROOT / "src/kernel/forth/words.asm").read_text())
ALL_WORDS_DOCUMENTED = (*WORDS_ASM, "src/common/language/first.fs",
                        "src/common/language/core.fs")


def anchor(name):
    """No spaces, for the sake of "struct word"."""
    return name.replace(" ", "-")


def link_to(path, name=None, depth=0):
    """The address of a source page, as seen from `depth` folders below doc/."""
    place = "#" + quote(anchor(name), safe="") if name else ""
    return "../" * depth + "source/" + path + ".html" + place


# ---- Tokens: (kind, text) pairs that together make up the whole file

C_TOKEN = re.compile(r"""
    (?P<comment>/\*.*?\*/|//[^\n]*)
  | (?P<string>"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*')
  | (?P<keyword>\#\ *\w+)
  | (?P<name>[A-Za-z_]\w*)
  | (?P<other>\s+|->|\d\w*|.)""", re.X | re.S)
ASM_TOKEN = re.compile(r"""
    (?P<comment>;[^\n]*)
  | (?P<string>"[^"\n]*"|'[^'\n]*')
  | (?P<name>[A-Za-z_]\w*)
  | (?P<other>\s+|[%.\d][\w%+]*|.)""", re.X | re.S)
HASH_TOKEN = re.compile(r"""
    (?P<comment>(?:(?<=\s)|^)\#[^\n]*)
  | (?P<string>"(?:\\.|[^"\\\n])*"|'[^'\n]*')
  | (?P<other>\s+|\w+|.)""", re.X | re.S | re.M)
LINKER_TOKEN = re.compile(r"(?P<comment>/\*.*?\*/)|(?P<other>\s+|\w+|.)", re.S)

C_KEYWORDS = set("""auto bool break case char const continue default do double
    else enum extern false for goto if inline int long return short signed
    sizeof static struct switch true typedef union unsigned void volatile
    while""".split())
# These take the next word as it is, whatever it means otherwise.
TAKES_NAME = {"shown-as:", "kernel'", "[kernel']", ":", "'", "[']", "[char]", "char", "postpone", "to", "+to",
              "create", "variable", "constant", "value", "field:", "window:",
              "buffer:", "code", "see", "wordlist", "part", "forget",
              "include"}
DEFINES = {":", "create", "variable", "constant", "value", "field:", "window:",
           "buffer:", "code", "wordlist", "part", "table:", "offset:", "part-of:", "c:", "w:", "l:",
           "cell:", "bytes:", "end-structure", "names:", "items:", "register:", "tcp:", "volume-cell:",
           "procedure:", "function:", "test:", "c-word:", "(task-part:)"}
TAKES_NAME |= DEFINES
TAKES_TEXT = {'s"': '"', '."': '"', 'abort"': '"', ".(": ")"}


def forth_tokens(text):
    at, taking = 0, False
    in_code = False
    while at < len(text):
        space = re.compile(r"\s+").match(text, at)
        if space:
            yield "other", space[0]
            at = space.end()
            continue
        word = re.compile(r"\S+").match(text, at)[0]
        start, at = at, at + len(word)
        if taking:
            taking = False
            yield "name", word
        elif word == "\\" or in_code and word[0] == ";":
            end = text.find("\n", start)
            at = len(text) if end < 0 else end
            yield "comment", text[start:at]
        elif word == "{":                      # the names of values, which can be any words
            end = text.find("}", at)
            at = len(text) if end < 0 else end + 1
            yield "other", text[start:at]
        elif word == "for-tags:":              # the names of HTML tags follow, such as "code"
            end = text.find("\n", start)
            at = len(text) if end < 0 else end
            yield "name", word
            yield "string", text[start + len(word):at]
        elif word == "(" or word in TAKES_TEXT:
            end = text.find(TAKES_TEXT.get(word, ")"), at + 1)
            at = len(text) if end < 0 else end + 1
            yield "comment" if word == "(" else "string", text[start:at]
        else:
            taking = word.lower() in TAKES_NAME
            in_code = word == "code" or in_code and word != "end-code"
            yield "name", word


def tokens(path, text):
    if path.endswith(".fs"):
        yield from forth_tokens(text)
        return
    pattern = (C_TOKEN if path.endswith((".c", ".h")) else
               ASM_TOKEN if path.endswith(".asm") else
               LINKER_TOKEN if path.endswith(".ld") else HASH_TOKEN)
    for match in pattern.finditer(text):
        yield match.lastgroup, match[0]


def blank_comments(path, text):
    """The text with spaces for comments, so that positions stay the same."""
    return "".join(re.sub(r"\S", " ", t) if kind == "comment" else t
                   for kind, t in tokens(path, text))


# ---- Definitions: a dictionary from name to line number

def c_definitions(text):
    """What is defined, and what is only announced for elsewhere."""
    found, declared = {}, {}
    line_of = lambda at: text.count("\n", 0, at) + 1
    # A function has a body; without one it is only announced.
    for m in re.finditer(r"^(?!return|else|typedef|_Static)[A-Za-z_][\w \t*\n]*?"
                         r"\b(\w+)\([^;{]*?\)[^;{=]*([;{])", text, re.M):
        name, where = m[1], line_of(m.start(1))
        (found if m[2] == "{" else declared).setdefault(name, where)
    for m in re.finditer(r"^WORD\((\w+)\)", text, re.M):
        found.setdefault(m[1], line_of(m.start()))
    for m in re.finditer(r"^struct (\w+) \{", text, re.M):
        found.setdefault("struct " + m[1], line_of(m.start()))
    for m in re.finditer(r"^#define (\w+)", text, re.M):
        found.setdefault(m[1], line_of(m.start()))
    for m in re.finditer(r"\benum \{(.*?)\}", text, re.S):
        for item in re.finditer(r"\b([A-Z][A-Z0-9_]+)\b(?=\s*(?:=|,|$))", m[1]):
            found.setdefault(item[1], line_of(m.start(1) + item.start()))
    for m in re.finditer(r"^(?!return|typedef|struct \w+;)[a-zA-Z][\w \t*]*?"
                         r"\b(\w+)(?:\[[^\n]*?\])*(?: =|;)", text, re.M):
        (declared if m[0].startswith("extern") else found).setdefault(
            m[1], line_of(m.start(1)))
    return found, {n: at for n, at in declared.items() if n not in found}


def asm_definitions(text):
    """Labels and macros, and apart from them the Forth words."""
    names, words = {}, {}
    for number, line in enumerate(text.split("\n"), 1):
        if m := re.match(r"(?:%macro +)?([A-Za-z_]\w*)(?::| +equ\b)", line) or \
                re.match(r"%macro +(\w+)", line):
            names.setdefault(m[1], number)
        if m := re.match(r"""[A-Z_]+ (["'])(.+?)\1,""", line):
            words.setdefault(m[2].lower(), number)
    return names, words


def forth_definitions(text):
    found = {}
    line, defining, defines = 1, False, None
    for kind, token in forth_tokens(text):
        if kind == "name":
            if defines:
                found.setdefault(token.lower(), line)
                defining, defines = defines == ":", None
            elif defining:
                defining = token != ";"
            elif token.lower() in DEFINES:
                defines = token.lower()
        line += token.count("\n")
    return found


def other_definitions(path, text):
    pattern = (r"(?:def (?=\w+\())?(\w+)(?:\(| = )" if path.endswith(".py") else
               r"(\w+)\(\) *\{" if path.endswith(".sh") else
               r"([\w-]+)\s*:?\??[:=]" if path == "Makefile" else
               r"\s*(\.?\w+)\s*[:=]")
    found = {}
    for number, line in enumerate(text.split("\n"), 1):
        if m := re.match(pattern, line):
            found.setdefault(m[1], number)
    return found


class Source:
    def __init__(self, path):
        self.path = path
        self.text = (ROOT / path).read_text()
        self.words, self.announced = {}, {}
        if path.endswith((".c", ".h")):
            self.names, self.announced = c_definitions(
                blank_comments(path, self.text))
        elif path.endswith(".asm"):
            self.names, self.words = asm_definitions(self.text)
        elif path.endswith(".fs"):
            self.names = self.words = forth_definitions(self.text)
        else:
            self.names = other_definitions(path, self.text)

    def anchors(self):
        """The words are what others link to, so their names go first."""
        return {anchor(n): line
                for n, line in (self.announced | self.names
                                | self.words).items()}


def load():
    paths = [str(p.relative_to(ROOT)) for folder in FOLDERS
             for p in sorted((ROOT / folder).rglob("*"))
             if p.is_file() and p.suffix in (".c", ".h", ".asm", ".fs", ".sh",
                                             ".py", ".app", ".driver", ".lib")]
    return {p: Source(p) for p in [*paths, *OTHER_FILES]}


# ---- The source pages

class Linker:
    """Finds where the names in the code are defined."""

    def __init__(self, sources):
        self.sources = sources
        self.global_names = {}
        for attribute in "names", "announced":
            for path, source in sources.items():
                if path.endswith((".c", ".h", ".asm")):
                    for name in getattr(source, attribute):
                        self.global_names.setdefault(name, path)
        self.before = {}
        words = {w: path for path in WORDS_ASM for w in sources[path].words}
        for path in FORTH_ORDER:
            self.before[path] = dict(words)
            words |= dict.fromkeys(sources[path].words, path)
        self.at_end = words
        for files in PROGRAMS:
            words = dict(self.at_end)
            for path in files:
                self.before[path] = dict(words)
                words |= dict.fromkeys(sources[path].words, path)

    def find(self, path, name):
        own = self.sources[path].names
        if name in own:
            return path, name
        if name in self.global_names:
            return self.global_names[name], name
        return None

    def render(self, source, depth):
        """The tokens of a file as (class, text, address or None)."""
        path, previous, seen, definition = source.path, "", {}, False
        parts = list(tokens(path, source.text))
        for i, (kind, text) in enumerate(parts):
            where = None
            if kind == "string" and (included := text.strip('"')) and \
                    previous in ("#include", "%include", "incbin"):
                for candidate in (included, "src/kernel/" + included):
                    if candidate in self.sources:
                        where = candidate, None
            elif kind == "name" and path.endswith(".fs"):
                word = text.lower()
                if path in self.before and previous == "include" and forth_path(text) in self.sources:
                    where = forth_path(text), None
                elif previous.lower() in DEFINES:
                    if word in source.words:
                        seen[word] = path
                        definition = True
                elif previous in ("kernel'", "[kernel']"):
                    where = self.find(path, text)   # a function or variable in C
                elif word in seen:
                    where = path, word
                elif word in (known := self.before.get(path, self.at_end)):
                    where = known[word], word
                elif "_" in text:               # after FUNCTION: name
                    where = self.find(path, text)
            elif kind == "name" and path.endswith((".c", ".h")):
                if text in C_KEYWORDS:
                    kind = "keyword"
                elif previous == "struct":
                    where = self.find(path, "struct " + text)
                elif previous in (".", "->"):
                    pass                # a member of a struct
                elif i + 1 < len(parts) and parts[i + 1][1] == "(" or \
                        text.isupper() or "_" in text:
                    where = self.find(path, text)
            elif kind == "name" and path.endswith(".asm"):
                where = self.find(path, text)
            if definition:
                kind, definition = "defined", False
            if text.strip():
                previous = text
            yield kind, text, where and link_to(*where, depth)


def nav_of(page):
    match = re.search(r"<nav>.*?</nav>", page, re.S)
    return match[0] if match else ""


def source_page(source, linker, mentions, nav):
    depth = source.path.count("/") + 1
    up = "../" * depth
    lines, line = [], []
    for kind, text, address in linker.render(source, depth):
        for i, part in enumerate(text.split("\n")):
            if i:
                lines.append("".join(line))
                line = []
            if not part:
                continue
            html = escape(part, quote=False)
            if address:
                html = f'<a href="{escape(address)}">{html}</a>'
            if kind not in ("other", "name"):
                html = f'<span class="{kind}">{html}</span>'
            line.append(html)
    if line:
        lines.append("".join(line))

    anchors = {}
    for name, number in source.anchors().items():
        anchors.setdefault(number, []).append(name)
    body = []
    for number, html in enumerate(lines, 1):
        names = "".join(f'<i id="{escape(n)}"></i>'
                        for n in anchors.get(number, ()))
        body.append(f'<span class="line" id="L{number}">{names}'
                    f'<a class="number" href="#L{number}">{number}</a>{html}\n'
                    '</span>')
    about = ", ".join(f'<a href="{up}{page}">{escape(title)}</a>'
                      for page, title in mentions)
    nav = re.sub(r'href="(?!https?:)', f'href="{up}', nav)
    return f"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{escape(source.path)} - uefi-os</title>
<link rel="stylesheet" href="{up}style.css">
</head>
<body>
{nav}
<main class="source">
<h1>{escape(source.path)}</h1>
<p>Described in: {about}. This page is made from the file by <code>make doc</code>.</p>
<pre>{"".join(body)}</pre>
</main>
</body>
</html>
"""


# ---- Checking the pages in doc/ and learn/. Their names have the folder, as in doc/memory.html.

class Page(HTMLParser):
    ALONE = {"meta", "link", "br", "img", "hr"}

    def __init__(self, name, text):
        super().__init__()
        self.name, self.text = name, text
        self.ids, self.links, self.problems, self.open = set(), [], [], []
        self.title = ""
        self.feed(text)
        if self.open:
            self.problem(f"<{self.open[-1]}> is not closed")

    def problem(self, message):
        self.problems.append(f"{self.name}:{self.getpos()[0]}: {message}")

    def handle_starttag(self, tag, attributes):
        attributes = dict(attributes)
        if tag not in self.ALONE:
            self.open.append(tag)
        if (name := attributes.get("id")) is not None:
            if name in self.ids:
                self.problem(f"the id {name} is there twice")
            self.ids.add(name)
        for key in ("href", "src"):
            if key in attributes:
                self.links.append((self.getpos()[0], attributes[key]))

    def handle_endtag(self, tag):
        if not self.open or self.open.pop() != tag:
            self.problem(f"</{tag}> does not match")

    def handle_data(self, data):
        if self.open and self.open[-1] == "h1":
            self.title += data


def check_words(pages):
    """Every word is in the list of all words, and is described on the page to which that leads."""
    index = pages["doc/words.html"]
    listed = {unquote(link) for _, link in index.links if link.startswith("words/") and "#" in link}
    for name, page in pages.items():
        if posixpath.dirname(name) == "doc/words":
            described = {f"{name.removeprefix('doc/')}#{word}" for word in page.ids}
            for place in sorted(described - listed):
                yield f"doc/words.html: no link leads to {place}"
    for place in sorted(listed):
        if place.partition("#")[2] not in index.ids:
            yield f"doc/words.html: the link to {place} has no id"


def check(pages, sources):
    problems = [p for page in pages.values() for p in page.problems]
    mentions = {path: {} for path in sources}
    anchors = {path: s.anchors() for path, s in sources.items()}
    for folder in PAGE_FOLDERS:
        inside = [p for p in pages.values() if posixpath.dirname(p.name) == folder]
        navs = {nav_of(p.text) for p in inside}
        if len(navs) != 1:
            problems.append(f"{folder}/: the <nav> is not the same in all pages")
        for page in inside:
            if f'href="{posixpath.basename(page.name)}"' not in nav_of(page.text):
                problems.append(f"{page.name}: no link in the <nav> leads to this page")

    for page in pages.values():
        for line, link in page.links:
            if re.match(r"\w+:", link):
                continue
            target, _, name = link.partition("#")
            name = unquote(name)
            bad = f"{page.name}:{line}: broken link: {link}"
            target = posixpath.normpath(posixpath.join(posixpath.dirname(page.name), target)) \
                if target else page.name
            if target.startswith("doc/source/"):
                path = target[len("doc/source/"):].removesuffix(".html")
                if path not in sources:
                    problems.append(bad)
                    continue
                # A lesson does not replace a description in doc/.
                if page.name.startswith("doc/") and link not in nav_of(page.text):
                    mentions[path][page.name.removeprefix("doc/")] = page.title
                if name and name not in anchors[path]:
                    problems.append(bad)
            elif target in pages:
                if name and name not in pages[target].ids:
                    problems.append(bad)
            elif not (ROOT / target).is_file():
                problems.append(bad)

    problems += check_words(pages)
    for path, pages_with in mentions.items():
        if not pages_with:
            problems.append(f"{path}: no page in doc/ links to this file")
    for path in ALL_WORDS_DOCUMENTED:
        for word, line in sources[path].words.items():
            internal = word[0] == "(" and len(word) > 1
            if not internal and word not in pages["doc/words.html"].ids:
                problems.append(f"{path}:{line}: {word} is not in "
                                "doc/words.html")
    return problems, mentions


def main():
    sources = load()
    pages = {name: Page(name, (ROOT / name).read_text())
             for folder in PAGE_FOLDERS
             for name in sorted(f"{folder}/{p.name}" for p in (ROOT / folder).glob("*.html"))}
    problems, mentions = check(pages, sources)
    output = OUTPUT
    if sys.argv[1:2] == ["--pages"]:
        for folder in "doc", "learn":
            shutil.copytree(ROOT / folder, Path(sys.argv[2]) / folder, ignore=shutil.ignore_patterns("source", "*.css"))
        output = Path(sys.argv[2]) / "doc/source"
    elif problems:
        print("The pages in doc/ and learn/ need an update:", file=sys.stderr)
        print("\n".join(problems), file=sys.stderr)
        return 1

    linker = Linker(sources)
    nav = nav_of(pages["doc/index.html"].text)
    shutil.rmtree(output, ignore_errors=True)
    for path, source in sources.items():
        file = output / (path + ".html")
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(source_page(source, linker,
                                    sorted(mentions[path].items()), nav))
    print(f"doc: {len(pages)} pages, {len(sources)} source files, "
          f"{sum(len(p.links) for p in pages.values())} links checked")
    return 0


if __name__ == "__main__":
    sys.exit(main())
