#!/usr/bin/env python3
"""Makes the text that the word HELP shows from the pages in doc/words/. Usage: make-help.py FILE

An entry begins with a line that is not indented: the name of a word and what it does with the stack. The description
is indented by two blanks and the examples by four. There is also an entry for each subject, which lists its words, and
one for all subjects. src/common/files/help.fs and applications/help read the result.
"""
import re
import sys
import textwrap
from html.parser import HTMLParser
from pathlib import Path

DOC = Path(__file__).resolve().parent.parent / "doc"
WIDTH = 64              # characters in a line of the Forth window: TRANSCRIPT_COLUMNS in transcript.h
# The OS only has the characters of ASCII.
REPLACED = str.maketrans({"≤": "<=", "≥": ">=", "“": '"', "”": '"', "‘": "'", "’": "'", "…": "..."})


class WordPage(HTMLParser):
    """The title of a page, and its entries: (name, [[kind, text]]), where a kind is effect, p or pre."""

    def __init__(self, text):
        super().__init__()
        self.title, self.entries, self.kind = "", [], None
        # A key that is pressed looks like [Ctrl-C].
        self.feed(re.sub(r' ?<kbd class="key">(.*?)</kbd>', r" [\1]", text))

    def handle_starttag(self, tag, attributes):
        attributes = dict(attributes)
        if tag == "h1":
            self.kind = "title"
        elif tag == "h2":
            self.entries.append((attributes["id"], []))
        elif self.entries and (tag in ("p", "pre") or attributes.get("class") == "effect"):
            self.kind = "effect" if tag == "span" else tag
            self.entries[-1][1].append([self.kind, ""])

    def handle_endtag(self, tag):
        if tag in ("h1", "p", "pre", "span"):
            self.kind = None

    def handle_data(self, data):
        if self.kind == "title":
            self.title += data
        elif self.kind:
            self.entries[-1][1][-1][1] += data


def wrapped(text):
    return textwrap.fill(" ".join(text.split()), WIDTH, initial_indent="  ", subsequent_indent="  ",
                         break_long_words=False, break_on_hyphens=False)


def entry(name, parts):
    first, *rest = parts
    text = [f"{name}  {first[1]}".rstrip()]
    for kind, content in rest:
        text.append(wrapped(content) if kind == "p" else textwrap.indent(content.strip("\n"), "    "))
    return "\n\n".join(text)


def main():
    order = re.findall(r'<h2 id=.*?href="words/(\w+)\.html"', (DOC / "words.html").read_text())
    pages = {name: WordPage((DOC / f"words/{name}.html").read_text()) for name in order}
    column = max(map(len, pages)) + 2
    # Words come first. HELP-ABOUT stops at the entry "subjects", and HELP shows both entries of a name that is a
    # word and a subject, in this order.
    entries = [entry(*word) for page in pages.values() for word in page.entries]
    entries.append(entry("subjects", [
        ("effect", ""),
        ("p", "help and the name of a word shows what the word does, with examples. help and one of these "
              "subjects lists its words:"),
        ("pre", "\n".join(f"{name:{column}}{page.title}" for name, page in pages.items())),
        ("p", "help-about and a text lists the words whose descriptions mention it. The word words lists everything "
              "that is available, and see shows how a word is defined.")]))
    # The window for help relies on this: the title comes first, then the words, in the same order as their entries.
    for name, page in pages.items():
        entries.append(entry(name, [("effect", "(a subject)"), ("p", page.title + "."), ("p", " ".join(word for word, _ in page.entries))]))
    text = ("\n\n".join(entries) + "\n").translate(REPLACED)
    Path(sys.argv[1]).write_text(text, encoding="ascii")


if __name__ == "__main__":
    main()
