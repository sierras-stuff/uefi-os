#!/usr/bin/env python3
"""Creates disk images in the FAT format for the tests. Usage: make-fat.py FOLDER

There is one for each kind: fat12.img, fat16.img, which has a partition table, and
fat32.img. All have the same files, and with them what makes the format difficult: chains
that jump around, long names, deleted files and leftovers of old systems.

The files "short chain" and "circle" are damaged on purpose. With the option --clean,
they are left out, so that fsck.fat can check the rest.
"""
import struct
import sys
from pathlib import Path

SECTOR = 512
END = {12: 0xfff, 16: 0xffff, 32: 0xfffffff}
FOLDER, LABEL, LONG = 0x10, 0x08, 0x0f
# In a folder entry, the places of the 13 characters of a long name
PLACES = [1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30]


class Volume:
    def __init__(self, bits, sectors, cluster_sectors, label):
        self.bits, self.sectors, self.label = bits, sectors, label
        self.per_cluster = cluster_sectors
        self.reserved = 32 if bits == 32 else 1
        self.root_entries = 0 if bits == 32 else 224
        fixed = self.reserved + self.root_entries * 32 // SECTOR
        clusters = (sectors - fixed) // cluster_sectors
        self.fat_sectors = ((clusters + 2) * bits // 8 + SECTOR - 1) // SECTOR
        self.data = fixed + 2 * self.fat_sectors
        self.clusters = (sectors - self.data) // cluster_sectors
        self.table = {0: END[bits] & ~0xff | 0xf8, 1: END[bits]}
        self.contents = {}
        self.next_free = 2

    def store(self, data, scattered=False):
        """Puts data in clusters, and returns the first. 0 if it is empty."""
        size = self.per_cluster * SECTOR
        count = (len(data) + size - 1) // size
        chain = list(range(self.next_free, self.next_free + count))
        self.next_free += count
        if scattered:
            # Pairs in the wrong order: 2 3 0 1 6 7 4 5 ...
            chain = [c for i in range(0, count, 4)
                     for c in chain[i + 2:i + 4] + chain[i:i + 2]]
        for i, cluster in enumerate(chain):
            self.contents[cluster] = data[i * size:(i + 1) * size]
            self.table[cluster] = (chain + [END[self.bits]])[i + 1]
        return chain[0] if chain else 0

    def table_bytes(self):
        if self.bits == 12:
            number = sum(n << 12 * i for i, n in self.table.items())
            data = number.to_bytes(self.fat_sectors * SECTOR + 1, "little")
            return data[:self.fat_sectors * SECTOR]
        data = bytearray(self.fat_sectors * SECTOR)
        for i, n in self.table.items():
            struct.pack_into("<H" if self.bits == 16 else "<I", data,
                             i * self.bits // 8, n)
        return data

    def first_sector(self, root, hidden):
        small = self.sectors < 0x10000
        data = struct.pack(
            "<3s8sHBHBHHBHHHII", b"\xeb\x3c\x90", b"TESTDISK", SECTOR,
            self.per_cluster, self.reserved, 2, self.root_entries,
            self.sectors if small else 0, 0xf8,
            0 if self.bits == 32 else self.fat_sectors, 32, 64, hidden,
            0 if small else self.sectors)
        if self.bits == 32:
            data += struct.pack("<IHHIHH12x", self.fat_sectors, 0, 0, root, 1, 0)
        data += struct.pack("<BBBI11s8s", 0x80, 0, 0x29, 0x12345678,
                            self.label.ljust(11).encode(),
                            f"FAT{self.bits}".ljust(8).encode())
        return data.ljust(510, b"\0") + b"\x55\xaa"

    def write(self, file, start, root):
        def put(sector, data):
            file.seek((start + sector) * SECTOR)
            file.write(data)

        if self.bits == 32:
            root = self.store(root, scattered=True)
            put(1, (b"RRaA".ljust(484, b"\0") + b"rrAa" + b"\xff" * 8)
                .ljust(510, b"\0") + b"\x55\xaa")
        else:
            put(self.data - self.root_entries * 32 // SECTOR, root)
        put(0, self.first_sector(root if self.bits == 32 else 0, start))
        for copy in range(2):
            put(self.reserved + copy * self.fat_sectors, self.table_bytes())
        for cluster, data in self.contents.items():
            put(self.data + (cluster - 2) * self.per_cluster, data)
        file.truncate((start + self.sectors) * SECTOR)


def entry(short, kind, cluster, size, case=0):
    return struct.pack("<11sBBBHHHHHHHI", short, kind, case, 0, 0, 0, 0,
                       cluster >> 16, 0x6000, 0x5c21, cluster & 0xffff, size)


def long_entries(name, short, wrong_sum=False):
    total = 0
    for byte in short:
        total = ((total & 1) << 7) + (total >> 1) + byte & 0xff
    if wrong_sum:
        total ^= 1
    text = name.encode("utf-16-le")
    codes = list(struct.unpack(f"<{len(text) // 2}H", text))
    if len(codes) % 13:
        codes.append(0)
    codes += [0xffff] * (-len(codes) % 13)
    pieces = []
    for i in range(0, len(codes), 13):
        piece = bytearray(32)
        piece[0], piece[11], piece[13] = i // 13 + 1, LONG, total
        for place, code in zip(PLACES, codes[i:i + 13]):
            struct.pack_into("<H", piece, place, code)
        pieces.append(piece)
    pieces[-1][0] |= 0x40
    return b"".join(reversed(pieces))


def folder(volume, entries, inside=None):
    """INSIDE is the first cluster of the folder that this one is in."""
    if inside is None:
        return b"".join(entries)
    here = volume.next_free
    dots = [entry(b".".ljust(11), FOLDER, here, 0),
            entry(b"..".ljust(11), FOLDER, inside, 0)]
    return volume.store(b"".join(dots + entries))


def fill(volume, clean):
    def file(short, data, name=None, scattered=False, **more):
        cluster = volume.store(data, scattered)
        long = long_entries(name, short) if name else b""
        return long + entry(short, 0x20, cluster, len(data), **more)

    big = bytes((i * 7 ^ i >> 8) & 0xff for i in range(200003))
    kind = f"This is FAT{volume.bits}.\n".encode()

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
        file(b"KIND    TXT", kind),
        bytes(deleted),
        file(b"BIG     BIN", big, scattered=True),
        file(b"EMPTY      ", b""),
        file(b"LOWER   TXT", b"small letters\n", case=0x18),
        file(b"ANAMEW~1TEX", b"a long name\n", long_name),
        file(b"GR__E~1 TXT", b"not ASCII\n", "Gr\u00fc\u00dfe.txt"),
        entry(b"DOCS       ", FOLDER, docs, 0),
        long_entries("Many files", b"MANYFI~1   ") +
        entry(b"MANYFI~1   ", FOLDER, many, 0),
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


def main():
    clean = "--clean" in sys.argv
    target = Path([a for a in sys.argv[1:] if a != "--clean"][0])
    for bits, sectors, cluster_sectors, label, start in [
            (12, 2880, 1, "TWELVE", 0),
            (16, 20000, 4, "SIXTEEN", 63),
            (32, 70000, 1, "THIRTYTWO", 0)]:
        volume = Volume(bits, sectors, cluster_sectors, label)
        root = fill(volume, clean)
        with (target / f"fat{bits}.img").open("wb") as file:
            volume.write(file, start, root)
            if start:
                file.seek(446)
                file.write(struct.pack("<B3xB3xII", 0, 6, start, sectors))
                file.seek(510)
                file.write(b"\x55\xaa")


main()
