#!/usr/bin/env python3
"""Boots the OS without a window, types the tests into it, and checks the output.

Usage: run-tests.py LOG [NAME...] -- QEMU FLAGS...

NAME is a file in a folder of tests/ without its ending. Without names, all of them run.
doc/tests.html explains how to write tests, and what the comments in them mean
that this script reads.
"""
import re
import subprocess
import sys
import time
from collections import Counter
from itertools import pairwise
from pathlib import Path

from test_network import Network

TESTS = Path(__file__).resolve().parents[2] / "tests"
# From the basic words to those that need them, so that the first failure is the
# one to look at. The last one restarts the OS and removes the assembler.
ORDER = """stack control defining tables errors system assembler machine-code graphics drivers touchpad
    widgets desktop forth-window completion menu order desktop-process files fat fat-write file-server sata nvme data attributes programs editor hex explorer see help help-window wordlists
    forget tasks switching task-words processors visits processes jobs helpers schedule servers direct shared whole-screen apps
    app-services applications places clock settings task-manager mandelbrot crypto signatures certificates images photos background stop devices network tcp tls web documentation ctrl-c restart""".split()

def file_of(name):
    """The names are different in all folders, so that the folder can be left out on the command line."""
    return next(TESTS.glob(f"**/{name}.fs"))


KEYS = {**{f"ctrl-{c}": chr(ord(c) & 0x1f) for c in "abcdefghijklmnopqrstuvwxyz"},
        "escape": "\33", "backspace": "\b"}

SEVERAL = {"processors", "helpers"}      # needs more than one, as with PROCESSORS=1 in the Makefile

SILENCE = 30            # seconds without any output, after which the script gives up
FLOOD = 1_000_000       # bytes of output; more means that an error repeats itself
READY = "Forth is ready.*"
REPORT = r"\d+ tests passed|\d+ of \d+ tests FAILED"


class Stuck(Exception):
    """The OS has stopped, so typing more has no effect."""


class Machine:
    """The OS in QEMU. All starts write to the same log, one after the other."""

    def __init__(self, command, log):
        self.command, self.log = command, log
        self.output, self.process = "", None
        self.position = 0           # what `wait_for` has already seen
        log.write_bytes(b"")

    def start(self):
        with self.log.open("ab") as log:
            self.process = subprocess.Popen(
                [*self.command, "-display", "none", "-monitor", "none",
                 "-serial", "stdio"],
                stdin=subprocess.PIPE, stdout=log, stderr=subprocess.STDOUT)
        self.wait_for(READY)

    def type(self, text):
        try:
            self.process.stdin.write(text.encode())
            self.process.stdin.flush()
        except BrokenPipeError:
            raise Stuck("QEMU has ended") from None

    def wait_for(self, pattern):
        """Waits for a whole line of output after the last one that was found."""
        line = re.compile(rf"^(?:{pattern})$", re.M)
        size, since = -1, time.monotonic()
        while True:
            ended = self.process.poll() is not None
            self.output = self.log.read_bytes().decode(errors="replace") \
                .replace("\r", "")
            # The last line may not be complete yet.
            complete = self.output.rfind("\n") + 1
            found = line.search(self.output, self.position, complete)
            # A crash can reset the computer, and then the rest would be typed into a
            # new start.
            start = re.compile(f"^{READY}$", re.M).search(
                self.output, self.position, found.start() if found else complete)
            if start and pattern != READY:
                raise Stuck("the OS has started again by itself")
            if found:
                self.position = found.end()
                return
            # Exception reports and kernel panics end with this line.
            if "\nSystem halted" in self.output:
                raise Stuck("the kernel has stopped")
            if ended:
                raise Stuck("QEMU has ended")
            if len(self.output) != size:
                size, since = len(self.output), time.monotonic()
            if size - self.position > FLOOD:
                raise Stuck("there is too much output")
            if time.monotonic() - since > SILENCE:
                raise Stuck(f"it still waits for this line: {pattern}")
            time.sleep(0.02)

    def shut_down(self):
        self.type("new\nshutdown\n")
        try:
            self.process.wait(10)
        except subprocess.TimeoutExpired:
            raise Stuck("it did not shut down") from None

    def reboot(self):
        self.type("new\nreboot\n")
        self.wait_for(READY)

    def stop(self):
        if self.process and self.process.poll() is None:
            self.process.kill()
            self.process.wait()


def run(machine, name):
    """Types a file. Returns the line numbers of its T{, for `check`."""
    tests, typed = [], []

    def flush():
        machine.type("".join(typed))
        typed.clear()

    def report():
        typed.append("report\n")
        flush()
        machine.wait_for(REPORT)

    text = file_of(name).read_text()
    for number, line in enumerate(text.split("\n"), 1):
        order, _, value = line.removeprefix("\\ ").partition(": ")
        if not line.startswith("\\ "):
            typed.append(line + "\n")
            tests += [number] * len(re.findall(r"(?<!: )\bT\{", line))
        elif order == "until":
            flush()
            machine.wait_for(re.escape(value))
        elif order == "wait":
            flush()
            time.sleep(float(value))
        elif order == "press":
            typed.append(KEYS.get(value, value))
            flush()
        elif line == "\\ restart":
            report()
            machine.shut_down()
            machine.start()
            typed.append("console\n")
        elif line == "\\ reboot":
            report()
            machine.reboot()
            typed.append("console\n")
        # Other comments are for people, or for `check`.
    # The tester defines REPORT itself, so this has to come last.
    report()
    return tests


def check(name, output, tests):
    """Compares the output of a file with what its comments expect."""
    lines = file_of(name).read_text().split("\n")
    printed = Counter(output.split("\n"))
    problems, wrong_results = [], []
    expected, any_error, allowed = Counter(), 0, set()

    # The tests of a file are counted across a restart, but the OS starts again.
    before = 0
    for match in re.finditer(r"^wrong result in test (\d+)|^(\d+)(?: of (\d+))? "
                             "tests", output, re.M):
        wrong, passed, count = match.groups()
        if wrong:
            number = tests[before + int(wrong) - 1]
            wrong_results.append((number, lines[number - 1]))
        else:
            before += int(count or passed)
    note = "wrong result"
    if before != len(tests):
        problems.append((1, f"only {before} of {len(tests)} tests have run"))
        note += " here or in a later test"
    problems += [(number, f"{note}: {line}") for number, line in wrong_results]

    for number, line in enumerate(lines, 1):
        if line.startswith("\\ expect some error"):
            any_error += 1
        elif line.startswith("\\ allow: "):
            allowed.add(line.removeprefix("\\ allow: "))
        elif line.startswith("\\ expect: "):
            wanted = line.removeprefix("\\ expect: ")
            expected[wanted] += 1
            if printed[wanted] < expected[wanted]:
                problems.append((number, f"this was not printed: {wanted}"))

    # An unexpected error may have skipped the rest of a line of tests.
    errors = Counter({line: count for line, count in printed.items()
                      if line.startswith("error: ") and line not in allowed}) - expected
    if errors.total() != any_error:
        problems += [(1, f"unexpected {line}") for line in errors.elements()] or \
                    [(1, "an error that some line expects did not happen")]
    return sorted(problems), expected.total() + any_error


def main():
    arguments = sys.argv[1:]
    split = arguments.index("--")
    log, *names = arguments[:split]
    files = {p.stem for p in TESTS.glob("*/*.fs")}
    if unknown := sorted(set(names) - files):
        sys.exit(f"There is no test file named {', '.join(unknown)}. "
                 f"There are: {' '.join(ORDER)}")
    if files != set(ORDER):
        sys.exit("ORDER in tools/testing/run-tests.py does not match the files in tests/: "
                 + " ".join(sorted(files ^ set(ORDER))))

    order = [n for n in ORDER if not names or n in names]
    if dict(pairwise(arguments)).get("-smp", "1") == "1":       # also the default of QEMU
        order = [n for n in order if n not in SEVERAL]

    network = Network(Path(log).resolve().parent)
    network.start()
    machine = Machine(arguments[split + 1:] + network.flags, Path(log))
    total, failed, name = 0, [], "tester"
    try:
        machine.start()
        for name in ["tester", *order]:
            start, began = machine.position, time.monotonic()
            if name != "tester":
                # This one starts in the same state, regardless of what the last file left.
                machine.type(f'default-words new cr ." == {name} ==" cr\n')
                machine.wait_for(f"== {name} ==")
            tests = run(machine, name)
            problems, checks = check(
                name, machine.output[start:machine.position], tests)
            total += len(tests)
            print(f"{'FAIL' if problems else 'ok  '} {name:13}"
                  f"{len(tests):4} tests {checks:4} lines of output "
                  f"{time.monotonic() - began:5.1f} s", flush=True)
            for number, problem in problems:
                print(f"  tests/{file_of(name).relative_to(TESTS)}:{number}: {problem}")
            if problems:
                failed.append(name)
        machine.shut_down()
    except Stuck as reason:
        print(f"FAIL {name}: {reason}. The end of the output:")
        print("\n".join(machine.output.split("\n")[-20:]))
        failed.append(name)
    finally:
        machine.stop()
    if failed:
        sys.exit(f"FAIL: {' '.join(failed)}. Full output: {log}")
    print(f"PASS: {total} tests")


if __name__ == "__main__":
    main()
