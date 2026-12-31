"""Disks in the FAT format: creating, reading and checking them.

This shares no code with the Forth words for the same format (src/common/files/ and
src/user/files/), so each can find the mistakes of the other.
"""
import struct
import uuid
import zlib

SECTOR = 512
END = {12: 0xfff, 16: 0xffff, 32: 0xfffffff}
FOLDER, LABEL, LONG = 0x10, 0x08, 0x0f
# In a folder entry, the places of the 13 characters of a long name
PLACES = [1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30]


class Volume:
    def __init__(self, bits, sectors, cluster_sectors, label, system="TESTDISK"):
        self.bits, self.sectors, self.label = bits, sectors, label
        self.system = system.encode()       # the name of what made the disk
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
            "<3s8sHBHBHHBHHHII", b"\xeb\x3c\x90", self.system, SECTOR,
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
        self.write_contents(file, start)
        file.truncate((start + self.sectors) * SECTOR)

    def write_contents(self, file, start=0):
        """Can also be used earlier, so that not all files are in memory at once."""
        for cluster, data in self.contents.items():
            file.seek((start + self.data + (cluster - 2) * self.per_cluster) * SECTOR)
            file.write(data)
        self.contents.clear()


def entry(short, kind, cluster, size, case=0, time=0x6000, date=0x5c21):
    return struct.pack("<11sBBBHHHHHHHI", short, kind, case, 0, 0, 0, 0,
                       cluster >> 16, time, date, cluster & 0xffff, size)


def checksum(short):
    total = 0
    for byte in short:
        total = ((total & 1) << 7) + (total >> 1) + byte & 0xff
    return total


def long_entries(name, short, wrong_sum=False):
    total = checksum(short) ^ wrong_sum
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


def short_names(names):
    """A made up short name for each, which no other file in the folder has"""
    for i, name in enumerate(sorted(names)):
        base, _, kind = name.partition(".")
        if name.upper() == name and len(base) <= 8 and len(kind) <= 3:
            yield name, base.ljust(8).encode() + kind.ljust(3).encode()
        else:
            yield name, f"FILE~{i}".ljust(8).encode() + kind[:3].upper().ljust(3).encode()


def store_folder(volume, folder, inside=None):
    """Puts a folder of this computer on the volume. Returns its first cluster or, for the outermost
    one, its contents."""
    here, room = None, []
    if inside is not None:              # It has to be known to the folders in it.
        count = 3 * sum(1 for _ in folder.iterdir()) + 2
        size = -(-count * 32 // (volume.per_cluster * 512))
        here = volume.next_free
        room = list(range(here, here + size))
        volume.next_free += size
    entries = [] if here is None else [entry(b".".ljust(11), FOLDER, here, 0),
                                       entry(b"..".ljust(11), FOLDER, inside, 0)]
    for name, short in short_names(p.name for p in folder.iterdir()):
        path = folder / name
        entries.append(long_entries(name, short))
        if path.is_dir():
            entries.append(entry(short, FOLDER, store_folder(volume, path, here or 0), 0))
        else:
            data = path.read_bytes()
            entries.append(entry(short, 0x20, volume.store(data), len(data)))
    data = b"".join(entries)
    if here is None:
        return data
    step = volume.per_cluster * 512
    for i, cluster in enumerate(room):
        volume.contents[cluster] = data[i * step:(i + 1) * step].ljust(step, b"\0")
        volume.table[cluster] = room[i + 1] if i + 1 < len(room) else END[volume.bits]
    return here


class Damaged(Exception):
    pass


def write_mbr(file, start, sectors, kind):
    """Writes the older partition table, with one partition."""
    file.seek(446)
    file.write(struct.pack("<B3xB3xII", 0, kind, start, sectors))
    file.seek(510)
    file.write(b"\x55\xaa")


SYSTEM_KIND = uuid.UUID("c12a7328-f81f-11d2-ba4b-00a0c93ec93b")


def write_gpt(file, partitions):
    """Writes the partition table of UEFI, and a copy of it after the last partition.
    PARTITIONS has for each: number, kind, name, first sector, sectors."""
    end = max(start + sectors for *_, start, sectors in partitions) + 32
    table = bytearray(128 * 128)
    for number, kind, name, start, sectors in partitions:
        struct.pack_into("<16s16sQQQ72s", table, (number - 1) * 128, kind.bytes_le, uuid.uuid4().bytes_le,
                         start, start + sectors - 1, 0, name.encode("utf-16-le"))
    disk = uuid.uuid4().bytes_le

    def header(here, other, table_at):
        text = struct.pack("<8sIIIIQQQQ16sQIII", b"EFI PART", 0x10000, 92, 0, 0, here, other,
                           34, end - 33, disk, table_at, 128, 128, zlib.crc32(table))
        return text[:16] + struct.pack("<I", zlib.crc32(text)) + text[20:]

    first = struct.pack("<B3sB3sII", 0, b"\0\2\0", 0xee, b"\xff" * 3, 1, end)
    for sector, data in [(0, bytes(446) + first + bytes(48) + b"\x55\xaa"),
                         (1, header(1, end, 2)), (2, table), (end - 32, table),
                         (end, header(end, 1, end - 32).ljust(SECTOR, b"\0"))]:
        file.seek(sector * SECTOR)
        file.write(data)


class Disk:
    """What is on a disk image. PROBLEMS has a line for all that is wrong with it."""

    def __init__(self, file):
        self.file, self.start, self.problems = file, 0, []
        first = self.sectors(0, 1)
        if first[11:13] != b"\0\2":           # not 512 bytes in a sector
            self.start = struct.unpack_from("<I", first, 454)[0]
            if first[450] == 0xee:              # the first partition in a GPT
                table = self.sectors(1, 32)
                self.start = next(struct.unpack_from("<Q", table, at + 32)[0]
                                  for at in range(0, len(table), 128) if any(table[at:at + 16]))
            first = self.sectors(0, 1)
        (self.per_cluster, reserved, copies, root_entries, small, length) = \
            struct.unpack_from("<BHBHHxH", first, 13)
        length = length or struct.unpack_from("<I", first, 36)[0]
        total = small or struct.unpack_from("<I", first, 32)[0]
        self.root_start = reserved + copies * length
        self.root_sectors = root_entries * 32 // SECTOR
        self.data = self.root_start + self.root_sectors
        self.limit = (total - self.data) // self.per_cluster + 2
        self.bits = 12 if self.limit < 4087 else 16 if self.limit < 65527 else 32
        self.root = struct.unpack_from("<I", first, 44)[0]
        tables = [self.sectors(reserved + i * length, length) for i in range(copies)]
        if tables.count(tables[0]) != copies:
            self.problems.append("the copies of the table differ")
        self.table = self.numbers(tables[0])
        self.owner = {}                 # path of the file that a cluster belongs to
        self.files = {}                 # path: (chain, size)
        self.folders = []
        self.walk("", None if self.root_sectors else self.root)
        lost = sum(1 for i in range(2, self.limit)
                   if self.table[i] and i not in self.owner)
        if lost:
            self.problems.append(f"{lost} clusters belong to no file")

    def sectors(self, sector, count):
        self.file.seek((self.start + sector) * SECTOR)
        return self.file.read(count * SECTOR)

    def numbers(self, data):
        if self.bits == 12:
            data += b"\0"
            return [int.from_bytes(data[i * 3 // 2:i * 3 // 2 + 2], "little")
                    >> i % 2 * 4 & 0xfff for i in range(self.limit)]
        kind = "H" if self.bits == 16 else "I"
        return [n & 0xfffffff for n in
                struct.unpack_from(f"<{self.limit}{kind}", data)]

    def chain(self, cluster, path):
        """The clusters from this one on. Remembers whose they are."""
        chain = []
        while True:
            if not 2 <= cluster < self.limit:
                raise Damaged(f"{path}: its chain leads to cluster {cluster}")
            if cluster in self.owner:
                raise Damaged(f"{path}: shares clusters with {self.owner[cluster]}")
            self.owner[cluster] = path
            chain.append(cluster)
            cluster = self.table[cluster]
            if cluster >= END[self.bits] & ~7:
                return chain

    def read_chain(self, chain):
        return b"".join(self.sectors(self.data + (c - 2) * self.per_cluster,
                                     self.per_cluster) for c in chain)

    def read(self, path):
        chain, size = self.files[path]
        return self.read_chain(chain)[:size]

    def walk(self, path, cluster):
        try:
            data = self.sectors(self.root_start, self.root_sectors) if cluster is None \
                else self.read_chain(self.chain(cluster, path or "/"))
        except Damaged as problem:
            self.problems.append(str(problem))
            return
        pieces, seen, shorts = [], set(), set()
        for at in range(0, len(data), 32):
            item = data[at:at + 32]
            if item[0] == 0:
                break
            if item[0] == 0xe5:
                pieces = []
            elif item[11] & 0x3f == LONG:
                pieces = [item] if item[0] & 0x40 else [*pieces, item]
            elif item[11] & LABEL or item[0] == ord("."):
                pieces = []
            else:
                name = long_name(pieces, item[:11]) or short_name(item)
                pieces = []
                if name.upper() in seen or item[:11] in shorts:
                    self.problems.append(f"{path}{name}: there are two of these")
                seen.add(name.upper())
                shorts.add(item[:11])
                high, low, size = struct.unpack_from("<H4xHI", item, 20)
                first = low | (high << 16 if self.bits == 32 else 0)
                if item[11] & FOLDER:
                    self.folders.append(path + name)
                    self.walk(f"{path}{name}/", first)
                else:
                    self.add_file(path + name, first, size)

    def add_file(self, path, cluster, size):
        bytes_in = self.per_cluster * SECTOR
        try:
            chain = self.chain(cluster, path) if cluster else []
        except Damaged as problem:
            self.problems.append(str(problem))
            return
        if len(chain) != (size + bytes_in - 1) // bytes_in:
            self.problems.append(f"{path}: {size} bytes in {len(chain)} clusters")
            return
        self.files[path] = chain, size


def long_name(pieces, short):
    count = len(pieces)
    if not count or [p[0] & 0x3f for p in pieces] != list(range(count, 0, -1)) or \
            {p[13] for p in pieces} != {checksum(short)}:
        return None
    text = b"".join(p[i:i + 2] for p in reversed(pieces) for i in PLACES)
    codes = struct.unpack(f"<{len(text) // 2}H", text)
    codes = codes[:codes.index(0)] if 0 in codes else codes
    return struct.pack(f"<{len(codes)}H", *codes).decode("utf-16-le", "replace")


def short_name(item):
    first, ending = (item[a:b].decode("cp437").rstrip() for a, b in ((0, 8), (8, 11)))
    first = first.lower() if item[12] & 8 else first
    ending = ending.lower() if item[12] & 16 else ending
    return f"{first}.{ending}" if ending else first
