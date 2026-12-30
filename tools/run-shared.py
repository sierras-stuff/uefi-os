#!/usr/bin/env python3
"""Puts a folder on a disk for the OS, runs QEMU, and brings the changes back.

Usage: run-shared.py FOLDER NAME -- COMMAND...

NAME.img is the disk, which COMMAND has to give to QEMU, and NAME.json says what was on it
at the start. QEMU could show the folder as a disk by itself, but its writing to such a
disk is known to damage files.

Nothing in the folder is lost by this. The old version of a file that the OS has replaced
or deleted goes to FOLDER.old, and a file that has changed on both sides is kept twice.
If this script is stopped before it has brought the changes back, the next run does it.
"""
import fcntl
import hashlib
import json
import os
import shutil
import signal
import subprocess
import sys
import time
from pathlib import Path

from fat import FOLDER, LABEL, SECTOR, Disk, Volume, entry, long_entries

CLUSTER_SECTORS = 8
CLUSTER = CLUSTER_SECTORS * SECTOR
FREE = 64 << 20                 # room for new files, in bytes
LEAST_CLUSTERS = 66000          # With fewer, it would not be FAT32.
LARGEST_FILE = (1 << 32) - 1
ARCHIVE = 0x20
NOT_ALLOWED = set('"*:<>?|\\')
SHORT = set("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789$%'-_@~`!(){}^#&")


def say(text):
    try:
        print(f"shared folder: {text}", flush=True)
    except OSError:
        pass                    # The terminal may be closed already.


def digest(data):
    return hashlib.sha256(data).hexdigest()


def digest_of(path):
    """None if there is no such file."""
    try:
        return digest(path.read_bytes())
    except FileNotFoundError:
        return None


# ---- From the folder to the disk

def short_name(name, used):
    """The 8 and 3 characters for a name, different from those in USED."""
    first, dot, ending = name.upper().rpartition(".")
    if not first:
        first, ending = name.upper().strip("."), ""

    def clean(text):
        return "".join(c if c in SHORT else "_" for c in text if c not in ". ")

    start, ending = clean(first), clean(ending)[:3]
    plain = f"{start}.{ending}" if ending else start
    short, n = start, 0
    if plain != name.upper() or len(start) > 8:
        short, n = f"{start[:6]}~1", 1
    while (result := (short.ljust(8) + ending.ljust(3)).encode()) in used:
        n += 1
        short = f"{start[:7 - len(str(n))]}~{n}"
    used.add(result)
    return result


def scan(folder, path=""):
    """What can go to the disk: [(name, path, contents of a folder or None)]"""
    result, seen = [], set()
    for item in sorted(os.scandir(folder / path), key=lambda item: item.name):
        name, where = item.name, path + item.name
        problem = None
        if NOT_ALLOWED & set(name) or name[-1] in ". " or not name.isprintable() or \
                len(name.encode("utf-16-le")) > 510:
            problem = "FAT disks do not allow that name"
        elif name.upper() in seen:
            problem = "another name differs only in upper and lower case"
        elif item.is_dir(follow_symlinks=False):
            seen.add(name.upper())
            result.append((name, where, scan(folder, where + "/")))
            continue
        elif not item.is_file():
            problem = "this is not a file"
        elif item.stat().st_size > LARGEST_FILE:
            problem = "it is too large"
        elif not os.access(folder / where, os.R_OK):
            problem = "it cannot be read"
        if problem:
            say(f"left out {where}: {problem}")
        else:
            seen.add(name.upper())
            result.append((name, where, None))
    return result


def clusters_for(folder, items):
    count = 1
    for name, where, inside in items:
        # Up to 21 entries of 32 bytes for a name
        count += 21 * 32 / CLUSTER
        count += clusters_for(folder, inside) if inside is not None else \
            (folder / where).stat().st_size // CLUSTER + 1
    return int(count) + 1


def fat_time(seconds):
    t = time.localtime(max(seconds, 315619200))     # It starts in 1980.
    return {"time": t.tm_hour << 11 | t.tm_min << 5 | t.tm_sec // 2,
            "date": min(t.tm_year - 1980, 127) << 9 | t.tm_mon << 5 | t.tm_mday}


def add(volume, image, folder, items, digests, here=None, above=0):
    """Returns the entries of a folder. Files go to the image at once."""
    used, entries = set(), []
    if here is not None:
        entries += [entry(b".".ljust(11), FOLDER, here, 0),
                    entry(b"..".ljust(11), FOLDER, above, 0)]
    for name, where, inside in items:
        when = fat_time((folder / where).stat().st_mtime)
        short = short_name(name, used)
        entries.append(long_entries(name, short))
        if inside is None:
            data = (folder / where).read_bytes()
            digests[where] = digest(data)
            entries.append(entry(short, ARCHIVE, volume.store(data), len(data), **when))
            volume.write_contents(image)
        else:
            # A folder needs a cluster before what is in it. More of them follow later.
            first = volume.store(bytes(CLUSTER))
            data = b"".join(add(volume, image, folder, inside, digests, first, here or 0))
            volume.contents[first] = data[:CLUSTER]
            if len(data) > CLUSTER:
                volume.table[first] = volume.store(data[CLUSTER:])
            entries.append(entry(short, FOLDER, first, 0, **when))
            volume.write_contents(image)
    return entries


def make_disk(folder, image_path, state_path):
    items = scan(folder)
    clusters = max(LEAST_CLUSTERS, clusters_for(folder, items) + FREE // CLUSTER)
    # The table needs 4 bytes for each cluster, twice.
    sectors = 64 + clusters * CLUSTER_SECTORS + 2 * (clusters // 128 + 2)
    volume = Volume(32, sectors, CLUSTER_SECTORS, "SHARED", system="UEFIOSRW")
    digests = {}
    with image_path.open("wb") as image:
        label = entry(b"SHARED".ljust(11), LABEL, 0, 0)
        root = b"".join([label, *add(volume, image, folder, items, digests)])
        volume.write(image, 0, root)
    # Without the second file, the image is nothing to bring back.
    state = {"folder": str(folder), "files": digests}
    new = state_path.with_suffix(".new")
    new.write_text(json.dumps(state))
    new.replace(state_path)


# ---- And back

class Folder:
    def __init__(self, path):
        self.path = path
        self.old = path.with_name(path.name + ".old") / time.strftime("%Y-%m-%d %H.%M.%S")

    def put_away(self, path):
        """Moves a file to the old versions."""
        target = free_name(self.old / path)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.move(self.path / path, target)

    def write(self, path, data):
        """The file is complete at any time, even if this is interrupted."""
        target = self.path / path
        target.parent.mkdir(parents=True, exist_ok=True)
        part = free_name(target.with_name(".new-from-uefi-os"))
        try:
            part.write_bytes(data)
            if target.exists():
                old = free_name(self.old / path)
                old.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target, old)
                shutil.copymode(target, part)
            part.replace(target)
        finally:
            part.unlink(missing_ok=True)


def free_name(path):
    result, n = path, 1
    while os.path.lexists(result):
        n += 1
        result = path.with_name(f"{path.stem} {n}{path.suffix}")
    return result


def safe(path):
    """The image could be damaged, so its names must not lead out of the folder."""
    return all(part not in ("", ".", "..") and "\0" not in part
               for part in path.split("/"))


def bring_back(image_path, state_path):
    state = json.loads(state_path.read_text())
    folder, before = Folder(Path(state["folder"])), state["files"]
    with image_path.open("rb") as image:
        disk = Disk(image)
        for path in sorted(disk.files):
            data = disk.read(path)
            now = digest(data)
            if now == before.get(path) or not safe(path):
                continue
            target = folder.path / path
            here = digest_of(target)
            if here == now:
                continue
            if here == before.get(path):
                folder.write(path, data)
                say(f"{'changed' if here else 'new'}: {path}")
            else:
                other = target.with_name(f"{target.stem} (from uefi-os){target.suffix}")
                if digest_of(other) == now:
                    continue            # An interrupted run has done this one.
                other = free_name(other)
                folder.write(str(other.relative_to(folder.path)), data)
                say(f"{path} has changed on both sides. The other version is {other.name}")
        lost = [p for p in before if p not in disk.files]
        if not disk.problems:
            for path in lost:
                if digest_of(folder.path / path) == before[path]:
                    folder.put_away(path)
                    say(f"deleted: {path}")
    if folder.old.exists():
        say(f"the old versions are in {folder.old}")
    if disk.problems:
        # What is missing may be missing by mistake, so nothing was deleted.
        kept = free_name(image_path.with_name(image_path.stem + "-damaged.img"))
        image_path.rename(kept)
        say(f"the disk is damaged. It is kept as {kept}")
        for problem in disk.problems[:10]:
            say(f"  {problem}")
    state_path.unlink()
    return not disk.problems


def finish(image, state):
    """Whether all went well. If not, the next run tries again."""
    try:
        return bring_back(image, state)
    except OSError as problem:
        say(f"cannot bring back the changes: {problem}")
        say(f"They are in {image}. The next run tries again, unless you delete {state}")
        return False


def main():
    split = sys.argv.index("--")
    folder, name = (Path(a).absolute() for a in sys.argv[1:split])
    command = sys.argv[split + 1:]
    image, state = (name.with_name(name.name + end) for end in (".img", ".json"))
    folder.mkdir(parents=True, exist_ok=True)

    # QEMU gets this file as well, so that the lock lasts as long as it runs.
    lock = open(name.with_name(name.name + ".lock"), "w")
    try:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError:
        sys.exit(f"{image} is in use. Is the OS running already?")

    if state.exists() and image.exists():
        say("bringing back the changes of the last run, which did not end properly")
        if not finish(image, state) and state.exists():
            sys.exit(1)
    make_disk(folder, image, state)

    # Whatever ends QEMU must not end this script, as the changes still have to come back.
    # Ctrl-C reaches both by itself.
    process = subprocess.Popen(command, pass_fds=[lock.fileno()])
    signal.signal(signal.SIGINT, lambda *_: None)
    for number in (signal.SIGTERM, signal.SIGHUP):
        signal.signal(number, lambda *_: process.terminate())
    code = process.wait()
    fine = finish(image, state)
    sys.exit(code if code > 0 else 128 - code if code < 0 else 0 if fine else 1)


main()
