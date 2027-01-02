#!/usr/bin/env python3
"""Creates disk images in the FAT format for the tests. Usage: make-fat.py FOLDER

There is one for each kind: fat12.img, fat16.img, which has an old partition table, and
fat32.img, which has a GPT. All have the same files, and with them what makes the format difficult: chains
that jump around, long names, deleted files and leftovers of old systems.

It also makes the folder test-shared, with the images of the tests, which tools/run-shared.py puts on a disk of its own,
and test-data.img, an empty data disk.

The files "short chain" and "circle" are damaged on purpose. With the option --clean,
they are left out, so that fsck.fat can check the rest.
"""
import shutil
import sys
from pathlib import Path

sys.path.append(str(Path(__file__).resolve().parents[1]))    # for the modules in tools/
from data_disk import create
from fat import END, FOLDER, LABEL, SECTOR, SYSTEM_KIND, Volume, entry, long_entries, write_gpt, write_mbr


def folder(volume, entries, inside=None):
    """INSIDE is the first cluster of the folder that this one is in."""
    if inside is None:
        return b"".join(entries)
    here = volume.next_free
    dots = [entry(b".".ljust(11), FOLDER, here, 0),
            entry(b"..".ljust(11), FOLDER, inside, 0)]
    return volume.store(b"".join(dots + entries))


def fill(volume, clean):
    def file(short, data, name=None, scattered=False, kind=0x20, **more):
        cluster = volume.store(data, scattered)
        long = long_entries(name, short) if name else b""
        return long + entry(short, kind, cluster, len(data), **more)

    big = bytes((i * 7 ^ i >> 8) & 0xff for i in range(200003))
    text = f"This is FAT{volume.bits}.\n".encode()

    # Folders come before what is in them, so this first gives them a cluster.
    docs, letters = volume.next_free, volume.next_free + 1
    volume.next_free += 2
    first = file(b"FIRST   TXT", b"Dear reader\n")

    def place(cluster, data):
        volume.contents[cluster] = data
        volume.table[cluster] = END[volume.bits]
        return entry

    place(letters, entry(b".".ljust(11), FOLDER, letters, 0) +
          entry(b"..".ljust(11), FOLDER, docs, 0) + first)
    place(docs, entry(b".".ljust(11), FOLDER, docs, 0) +
          entry(b"..".ljust(11), FOLDER, 0, 0) +
          entry(b"LETTERS    ", FOLDER, letters, 0))
    # More files than one cluster has room for
    many = folder(volume, [file(f"{i}".ljust(8).encode() + b"TXT", f"{i}\n".encode())
                           for i in range(150)], 0)

    deleted = bytearray(file(b"XELETED TXT", b"")) 
    deleted[0] = 0xe5
    long_name = "A name with more than twenty-six characters.text"
    entries = [
        entry(volume.label.ljust(11).encode(), LABEL, 0, 0),
        file(b"KIND    TXT", text),
        bytes(deleted),
        file(b"BIG     BIN", big, scattered=True),
        file(b"EMPTY      ", b""),
        file(b"LOWER   TXT", b"small letters\n", case=0x18),
        file(b"ANAMEW~1TEX", b"a long name\n", long_name),
        file(b"GR__E~1 TXT", b"not ASCII\n", "Gr\u00fc\u00dfe.txt"),
        entry(b"DOCS       ", FOLDER, docs, 0),
        long_entries("Many files", b"MANYFI~1   ") +
        entry(b"MANYFI~1   ", FOLDER, many, 0),
        file(b"FIXED   TXT", b"protected\n", kind=0x21),
        file(b"FORTH   FS ", b": from-fat 99 ;\r\n: more-from-fat from-fat 1+ ;\r\n"),
    ]
    if not clean:
        # An old system replaced the file but not its long name.
        entries.append(long_entries("not my name.txt", b"RENAMED TXT", True))
        entries.append(file(b"RENAMED TXT", b"renamed\n"))
        short = volume.store(b"x" * volume.per_cluster * SECTOR)
        entries.append(entry(b"SHORT      ", 0x20, short, 100000))
        circle = volume.store(b"\xe5" * volume.per_cluster * SECTOR)
        volume.table[circle] = circle
        entries.append(entry(b"CIRCLE     ", FOLDER, circle, 0))
    return folder(volume, entries)


def shared_folder(path):
    (path / "docs").mkdir(parents=True)
    (path / "docs/read me.txt").write_text("from outside")
    (path / "change me").write_text("not changed\n")
    (path / "delete me").write_text("not deleted\n")
    (path / "keep me").write_text("kept\n")
    for folder in "images", "certificates":
        shutil.copytree(Path(__file__).resolve().parents[2] / "tests/data" / folder, path / folder)


def main():
    clean = "--clean" in sys.argv
    target = Path([a for a in sys.argv[1:] if a != "--clean"][0])
    for bits, sectors, cluster_sectors, label, start in [
            (12, 2880, 1, "TWELVE", 0),
            (16, 20000, 4, "SIXTEEN", 63),
            (32, 70000, 1, "THIRTYTWO", 2048)]:
        volume = Volume(bits, sectors, cluster_sectors, label)
        root = fill(volume, clean)
        with (target / f"fat{bits}.img").open("wb") as file:
            volume.write(file, start, root)
            if bits == 32:
                write_gpt(file, [(5, SYSTEM_KIND, "", start, sectors)])
            elif start:
                write_mbr(file, start, sectors, 6)
    shared_folder(target / "test-shared")
    # A small catalog, so that the tests fill it
    data = target / "test-data.img"
    data.unlink(missing_ok=True)
    create(data, 32, 64)
    with (target / "test-nvme.img").open("wb") as file:
        file.write(b"an NVMe disk")
        file.truncate(2 << 20)


main()
