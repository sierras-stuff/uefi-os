#!/usr/bin/env python3
"""Types the examples of learn/ into the OS and compares the output with that in the pages.

Usage: check-lessons.py LOG [NAME...] -- QEMU FLAGS...

NAME is a page in learn/ without its ending. Without names, all of them are checked, in the order of
their links in learn/index.html. doc/tests.html explains how examples are written:

- <pre class="session"> has lines to type, in <kbd>, and the output as it appears. What differs from one run
  or computer to another is in <var>. A line with only <var>...</var> stands for any number of lines.
  <kbd class="key"> is a key that is pressed while something runs.
- <pre class="code"> is typed as it is, and has to be accepted without output.

Each lesson has a wordlist for itself, so it cannot depend on words from the one before.
"""
import importlib.util
import re
import sys
import time
from html.parser import HTMLParser
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LEARN = ROOT / "learn"

# The name of that file is not one that import accepts.
spec = importlib.util.spec_from_file_location("run_tests", ROOT / "tools/run-tests.py")
run_tests = importlib.util.module_from_spec(spec)
spec.loader.exec_module(run_tests)

BEFORE_KEY = 0.5        # seconds until a key is pressed, so that what it interrupts has begun
NEEDS_DESKTOP = {"windows"}            # The others use the text prompt.
READS_KEYS = {"letter"}               # The next line has to wait until the one before is done.
NEEDS_PROCESSORS = {"processors": 3}   # Its examples give work to number 1 and 2.


class Examples(HTMLParser):
    """The examples of a page: (line, class, parts), where parts are (kind, text)."""

    def __init__(self, text):
        super().__init__()
        self.found, self.kind = [], None
        self.feed(text)

    def handle_starttag(self, tag, attributes):
        name = dict(attributes).get("class")
        if tag == "pre" and name in ("session", "code"):
            self.found.append((self.getpos()[0], name, []))
            self.kind = "output" if name == "session" else "typed"
        elif self.kind and tag == "kbd":
            self.kind = "key" if name == "key" else "typed"
        elif self.kind and tag == "var":
            self.kind = "varies"

    def handle_endtag(self, tag):
        if tag == "pre":
            self.kind = None
        elif self.kind and tag in ("kbd", "var"):
            self.kind = "output"

    def handle_data(self, data):
        if self.kind:
            self.found[-1][2].append((self.kind, data))


def tidy(text):
    """Without the differences in blanks that nobody sees."""
    return "\n".join(re.sub(" +", " ", line).strip() for line in text.strip("\n").split("\n")).strip()


def pattern(kind, parts):
    """A regular expression for what the OS should print, after `tidy`."""
    if kind == "code":
        text = "".join(t for _, t in parts)
        return "\n".join(re.escape(tidy(line)) + " ?(ok|compiled)"
                         for line in text.strip("\n").split("\n"))
    # What varies is a character that no page has, until the rest has been escaped.
    text = ""
    for part, content in parts:
        if part == "key":
            continue
        text += "\0" if part == "varies" and content == "..." else \
                "\1" if part == "varies" else content
    text = re.escape(tidy(re.sub(r"\n\s*\n", "\n", text))).replace(r"\ ", " ")
    return text.replace(re.escape("\0"), r"(?:.|\n)*?").replace(re.escape("\1"), r"[^\n]+?")


def type_example(machine, parts, patient):
    for part, content in parts:
        if part == "key":
            time.sleep(BEFORE_KEY)
            machine.type(run_tests.KEYS.get(content.lower(), content))
        elif part == "typed":
            for text in content.strip("\n").split("\n"):
                machine.type(text + "\n")
                if patient:
                    machine.wait_for(r"(?:.* )?(?:ok|compiled)")


def processors(machine):
    """How many the OS has started."""
    start = machine.position
    machine.type("processor-count .\n")
    machine.wait_for(r"processor-count \. +\d+ +ok")
    return int(re.search(r"processor-count \. +(\d+)", machine.output[start:machine.position])[1])


def check_lesson(machine, name):
    """Returns what is wrong, and how many examples there are."""
    examples = Examples((LEARN / f"{name}.html").read_text()).found
    if name in NEEDS_DESKTOP:
        machine.type("gui\n")
    machine.type(f"default-words decimal new wordlist lesson-{name}\n")
    outputs = []
    for number, (_, kind, parts) in enumerate(examples):
        machine.type(f"( example {number} )\n")
        machine.wait_for(rf"\( example {number} \) +ok")
        start = machine.position
        type_example(machine, parts, name in READS_KEYS)
        machine.type("( done )\n")
        machine.wait_for(r"(?:.* )?\( done \) +ok")
        output = machine.output[start:machine.position]
        outputs.append(tidy(output[:output.rindex("( done )")]))
        if kind == "code" and not re.fullmatch(pattern(kind, parts), outputs[-1]):
            break                       # Whatever follows needs it.
    if name in NEEDS_DESKTOP:
        machine.type("console\n")
        machine.wait_for("Type gui to return to the desktop\\.")
    problems = []
    for (line, kind, parts), output in zip(examples, outputs):
        output = re.sub(r"\n\s*\n", "\n", output)
        if not re.fullmatch(pattern(kind, parts), output):
            problems.append((line, output))
    return problems, len(examples)


def main():
    arguments = sys.argv[1:]
    split = arguments.index("--")
    log, *names = arguments[:split]
    index = (LEARN / "index.html").read_text()
    order = list(dict.fromkeys(re.findall(r'href="([\w-]+)\.html"', index)))
    if unknown := sorted(set(names) - set(order)):
        sys.exit(f"There is no page named {', '.join(unknown)}. There are: {' '.join(order)}")

    machine = run_tests.Machine(arguments[split + 1:], Path(log))
    total, failed, name = 0, [], "start"
    try:
        machine.start()
        machine.type("console\n")
        there = processors(machine)
        for name in order:
            if names and name not in names:
                continue
            if there < (needed := NEEDS_PROCESSORS.get(name, 1)):
                print(f"skip {name:13} needs {needed} processors, and there are {there}", flush=True)
                continue
            began = time.monotonic()
            problems, count = check_lesson(machine, name)
            total += count
            print(f"{'FAIL' if problems else 'ok  '} {name:13}{count:4} examples "
                  f"{time.monotonic() - began:5.1f} s", flush=True)
            for line, output in problems:
                print(f"  learn/{name}.html:{line}: the OS printed something else:")
                print("\n".join("    " + text for text in output.split("\n")))
            if problems:
                failed.append(name)
        machine.shut_down()
    except run_tests.Stuck as reason:
        print(f"FAIL {name}: {reason}. The end of the output:")
        print("\n".join(machine.output.split("\n")[-20:]))
        failed.append(name)
    finally:
        machine.stop()
    if failed:
        sys.exit(f"FAIL: {' '.join(failed)}. Full output: {log}")
    print(f"PASS: {total} examples in learn/")


if __name__ == "__main__":
    main()
