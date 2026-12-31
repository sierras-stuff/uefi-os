#!/usr/bin/env python3
"""The data disk of the OS: creating, reading and checking one. doc/data.html describes the format.

Usage: data_disk.py create IMAGE MEGABYTES [BLOCKS OF AN AREA]
       data_disk.py list IMAGE
       data_disk.py extract IMAGE NAME FILE
       data_disk.py check IMAGE

IMAGE can also be a disk with a data partition, such as /dev/sdb.

This shares no code with the Forth words for the same format (src/user/files/), so each can find the
mistakes of the other.
"""
import struct
import sys
import uuid
from pathlib import Path

BLOCK, SECTOR = 4096, 512
KIND = uuid.UUID("ec6d0a7c-3e8e-4421-9ea5-208d6bc5d694")      # of a data partition
MARK, AREA_MARK = b"UEFIOSDB", b"CATALOG "
FIRST = struct.Struct("<3x8s5xIIQ")         # mark, version, blocks of an area, blocks of the disk
AREA = struct.Struct("<8sQQ")               # mark, sequence, stamp
RECORD = struct.Struct("<IIIHHQQIIHxxI")
FILE, DELETED = 1, 2
MAX_RECORD = 2000 * 8 + 1900 + RECORD.size + 8


def checksum(data):
    """FNV-1a"""
    n = 0x811c9dc5
    for byte in data:
        n = (n ^ byte) * 0x01000193 & 0xffffffff
    return n


def with_sum(data):
    return data + struct.pack("<I", checksum(data))


def create(path, megabytes, area=None):
    with open(path, "xb") as file:          # never replaces one
        file.truncate(megabytes << 20)
        write_empty(file, 0, megabytes, area)


def write_empty(file, start, megabytes, area=None):
    """Writes what makes a place of zeros, which begins at byte START, an empty data disk."""
    blocks = (megabytes << 20) // BLOCK
    area = area or min(max(blocks // 256, 64), 1024)
    file.seek(start + BLOCK)
    file.write(with_sum(AREA.pack(AREA_MARK, 1, 1)))
    file.seek(start)
    file.write(with_sum(FIRST.pack(MARK, 1, area, blocks)))


def find_start(image):
    """Where the data disk begins: at 0, or at a partition of the right kind"""
    image.seek(SECTOR)
    header = image.read(SECTOR)
    if header[:8] == b"EFI PART":
        table, count, size = struct.unpack_from("<QII", header, 72)
        for i in range(count):
            image.seek(table * SECTOR + i * size)
            entry = image.read(size)
            if entry[:16] == KIND.bytes_le:
                return struct.unpack_from("<Q", entry, 32)[0] * SECTOR
    return 0


class Damaged(Exception):
    pass


class File:
    def __init__(self, data):
        (_, _, self.number, self.kind, places, self.size, self.stamp, self.date, self.time,
         pairs, self.sequence) = RECORD.unpack_from(data)
        at = RECORD.size
        self.places = [struct.unpack_from("<II", data, at + 8 * i) for i in range(places)]
        at += 8 * places
        self.pairs = []
        for _ in range(pairs):
            texts = []
            for _ in range(2):
                texts.append(data[at + 1:at + 1 + data[at]].decode("latin-1"))
                at += 1 + data[at]
            self.pairs.append(tuple(texts))
        if at > len(data):
            raise Damaged("a record is too short")

    @property
    def name(self):
        return self.pairs[0][1]


class DataDisk:
    """The files are in `files`, by name, and what is wrong in `problems`."""

    def __init__(self, image):
        self.image, self.problems, self.files = image, [], {}
        self.start = find_start(image)
        first = self.at(0, FIRST.size + 4)
        mark, version, self.area, self.blocks = FIRST.unpack_from(first)
        if mark != MARK or first != with_sum(first[:-4]) or version != 1:
            raise Damaged("this is not a data disk")
        areas = []
        for n in range(2):
            header = self.at(1 + n * self.area, AREA.size + 4)
            mark, sequence, stamp = AREA.unpack_from(header)
            if mark == AREA_MARK and header == with_sum(header[:-4]):
                areas.append((sequence, stamp, n))
        if not areas:
            raise Damaged("there is no catalog")
        self.sequence, self.stamp, self.current = max(areas)
        self.read_records(self.at(1 + self.current * self.area, self.area * BLOCK))
        self.check()

    def at(self, block, size):
        self.image.seek(self.start + block * BLOCK)
        return self.image.read(size)

    def record(self, data, at):
        """The bytes of the one there, or None"""
        if at + RECORD.size > len(data):
            return None
        total, length = struct.unpack_from("<II", data, at)
        if length % 8 or not RECORD.size <= length <= min(MAX_RECORD, len(data) - at):
            return None
        record = data[at:at + length]
        right = RECORD.unpack_from(record)[-1] == self.sequence & 0xffffffff
        return record if right and checksum(record[4:]) == total else None

    def read_records(self, data):
        by_number, at, self.records = {}, BLOCK, 0
        while record := self.record(data, at):
            file = File(record)
            by_number[file.number] = file
            self.stamp = max(self.stamp, file.stamp + 1)
            self.records += 1
            at += len(record)
        self.used = at
        for other in range(at, min(at + MAX_RECORD, len(data)), 8):
            if self.record(data, other):
                self.problems.append(f"there is a record at {other}, after the end at {at}")
        self.by_number = {n: f for n, f in by_number.items() if f.kind == FILE}

    def check(self):
        taken, stamps = {}, set()
        for number, file in self.by_number.items():
            if not file.pairs or file.pairs[0][0] != "name":
                self.problems.append(f"file {number} has no name")
                continue
            name = file.name
            if name.upper() in (n.upper() for n in self.files):
                self.problems.append(f"{name}: there are two files of that name")
            names = [key.upper() for key, _ in file.pairs]
            if len(set(names)) != len(names):
                self.problems.append(f"{name}: an attribute is there twice")
            if file.stamp in stamps:
                self.problems.append(f"{name}: another file has the same stamp")
            stamps.add(file.stamp)
            self.files[name] = file
            if sum(count for _, count in file.places) != (file.size + BLOCK - 1) // BLOCK:
                self.problems.append(f"{name}: the size does not fit the blocks")
            for start, count in file.places:
                if not (2 * self.area + 1 <= start and count and start + count <= self.blocks):
                    self.problems.append(f"{name}: blocks {start} to {start + count} are not for files")
                    continue
                for block in range(start, start + count):
                    if block in taken:
                        self.problems.append(f"{name}: shares blocks with {taken[block]}")
                        break
                    taken[block] = name

    def read(self, name):
        file = self.files[name]
        return b"".join(self.at(start, count * BLOCK) for start, count in file.places)[:file.size]


def main():
    arguments = sys.argv[2:]
    match sys.argv[1:2]:
        case ["create"] if len(arguments) in (2, 3):
            create(arguments[0], *map(int, arguments[1:]))
            return
        case ["list" | "check"] if len(arguments) == 1:
            pass
        case ["extract"] if len(arguments) == 3:
            pass
        case _:
            sys.exit(__doc__)
    with open(arguments[0], "rb") as image:
        disk = DataDisk(image)
        if sys.argv[1] == "list":
            for name, file in sorted(disk.files.items()):
                more = " ".join(f'{key}="{value}"' for key, value in file.pairs[1:])
                print(f"{file.size:10} {file.date} {file.time:06} {name}  {more}".rstrip())
        elif sys.argv[1] == "extract":
            if arguments[1] not in disk.files:
                sys.exit(f"there is no file called {arguments[1]}")
            with Path(arguments[2]).open("xb") as file:
                file.write(disk.read(arguments[1]))
        else:
            print(f"{len(disk.files)} files, {disk.records} records, {disk.used} bytes of the catalog")
        if disk.problems:
            sys.exit("the disk is damaged: " + "\n  ".join(disk.problems))


if __name__ == "__main__":
    try:
        main()
    except (Damaged, FileExistsError) as problem:
        sys.exit(f"{problem}")
