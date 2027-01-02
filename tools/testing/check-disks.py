#!/usr/bin/env python3
"""Looks at the disks that the tests have changed. Usage: check-disks.py FOLDER

The tests see them through the OS. This reads them with tools/fat.py, and also
looks for damage that the OS would not notice. The data disk is read with tools/data_disk.py. FOLDER is
the one of make-fat.py.
"""
import sys
from pathlib import Path

sys.path.append(str(Path(__file__).resolve().parents[1]))    # for the modules in tools/
from data_disk import DataDisk
from fat import Disk

BIG = bytes((i * 7 ^ i >> 8) & 0xff for i in range(200003))
# What tests/files/fat-write.fs leaves behind on every disk
MADE = {
    "HELLO.TXT": b"Hello", "NOTHING": b"", "copy of big.bin": BIG,
    "Letter to one.text": b"one", "Letter to two.text": b"two",
    "thirteen.char": b"13", ".hidden": b".x", "n" * 250: b"longest",
    "lower.txt": b"short", "DOCS/LETTERS/second.txt": b"Dear writer",
    "DOCS/again": b"again",
}
# On the way there, in the folder: contents, or None if it must not be there
SHARED = {
    "docs/New File.txt": b"from inside", "docs/read me.txt": b"from outside",
    "change me": b"changed", "keep me": b"kept\n", "delete me": None, "big": BIG,
}
# What tests/files/data.fs leaves on the data disk
DATA = {"letter": b"Bye", "big": BIG, "last": b"the end"}
# And tests/files/attributes.fs
PAIRS = {"t-one": [("name", "t-one"), ("set", "t1"), ("kind", "text"), ("year", "3"), ("pages", "10")]}
OLD = {"change me": b"not changed\n", "delete me": b"not deleted\n"}


def left_by_cuts(problem):
    """tests/files/file-server.fs ends the server in the middle of writing, on the largest disk."""
    return problem.endswith("clusters belong to no file") or problem == "the copies of the table differ"


def damage(bits, written):
    """The damage that make-fat.py has made on purpose."""
    result = {"CIRCLE/: shares clusters with CIRCLE/"}
    if not (written and bits == 12):        # The test deletes this one.
        result.add("SHORT: 100000 bytes in 1 clusters")
    return result


def main():
    folder = Path(sys.argv[1])
    log = (folder / "serial.log").read_text(errors="replace")
    written, cut = "== fat-write ==" in log, "== file-server ==" in log
    wrong = []
    for bits in (12, 16, 32):
        name = f"fat{bits}.img"
        with (folder / name).open("rb") as file:
            disk = Disk(file)
            wrong += [f"{name}: {p}"
                      for p in set(disk.problems) ^ damage(bits, written)
                      if not (cut and bits == 32 and left_by_cuts(p))]
            wanted = {"BIG.BIN": BIG, **(MADE if written else {})}
            wrong += [f"{name}: {path} is wrong" for path, data in wanted.items()
                      if path not in disk.files or disk.read(path) != data]
    with (folder / "test-data.img").open("rb") as file:
        disk = DataDisk(file)
        wrong += [f"test-data.img: {p}" for p in disk.problems]
        wanted = DATA if "== data ==" in log else {}
        wrong += [f"test-data.img: {name} is wrong" for name, data in wanted.items()
                  if name not in disk.files or disk.read(name) != data]
        wanted = PAIRS if "== attributes ==" in log else {}
        wrong += [f"test-data.img: the attributes of {name} are wrong" for name, pairs in wanted.items()
                  if name not in disk.files or disk.files[name].pairs != pairs]
    if written:
        shared = folder / "test-shared"
        old = next(iter((folder / "test-shared.old").glob("*")), folder / "none")
        for place, files in (shared, SHARED), (old, OLD):
            for path, data in files.items():
                file = place / path
                if (file.read_bytes() if file.exists() else None) != data:
                    wrong.append(f"{file} is wrong")
    if wrong:
        sys.exit("FAIL: " + "\n      ".join(wrong))
    print("PASS: the disks are undamaged" +
          (", and the shared folder has the changes" if written else ""))


main()
