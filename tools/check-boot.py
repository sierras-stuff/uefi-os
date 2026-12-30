#!/usr/bin/env python3
"""Starts the OS from disks where something is wrong with the files of Forth, and checks that it
says what. Usage: check-boot.py FOLDER -- QEMU FLAGS...

FOLDER is the one with the finished system, build. The copies go to FOLDER/boot-tests. All start at
the same time, as each takes only a moment. One of them is not damaged, but on a disk like those of
real computers: with a GPT, and FAT32.
"""
import shutil
import subprocess
import sys
import time
from pathlib import Path

from fat import END, FOLDER, Volume, entry, long_entries, write_gpt

PATIENCE = 60


def remove_all(forth):
    shutil.rmtree(forth)


def remove_one(forth):
    (forth / "net/udp.fs").unlink()


def change(name, text):
    """Puts a new first line in a file."""
    def do(forth):
        (forth / name).write_text(text + "\n" + (forth / name).read_text())
    return do


# What is wrong, and the lines that have to appear in this order
NO_PROMPT = "there is no prompt yet, as its files could not be loaded"
CASES = {
    "no-files": (remove_all, ["error: no SATA disk has the files of Forth, in the folder forth",
                              "Forth is not complete.", NO_PROMPT]),
    "one-missing": (remove_one, ["error: net/udp.fs is not on the disk of the system",
                                 "in forth/load.fs, line ", "Forth is not complete.", "3  ok"]),
    "early": (change("system/keys.fs", "oops"),
              ["error: oops is not defined", "in forth/system/keys.fs, line 1",
               "Forth is not complete.", NO_PROMPT]),
    # The prompt is there by then, and works.
    "late": (change("web/page.fs", "oops"),
             ["error: oops is not defined", "in forth/web/page.fs, line 1", "Forth is not complete.", "3  ok"]),
    "gpt": (lambda forth: None, ["Forth is ready.", "3  ok"]),
}


def short_names(names):
    """A made up short name for each, which no other file in the folder has"""
    for i, name in enumerate(sorted(names)):
        base, _, kind = name.partition(".")
        if name.upper() == name and len(base) <= 8 and len(kind) <= 3:
            yield name, base.ljust(8).encode() + kind.ljust(3).encode()
        else:
            yield name, f"FILE~{i}".ljust(8).encode() + kind[:3].upper().ljust(3).encode()


def store(volume, folder, inside=None):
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
            entries.append(entry(short, FOLDER, store(volume, path, here or 0), 0))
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


def gpt_disk(folder, image):
    volume = Volume(32, 70000, 1, "START")
    root = store(volume, folder)
    with image.open("wb") as file:
        volume.write(file, 2048, root)
        write_gpt(file, 2048, 70000, 1)


def start(name, damage, build, command):
    here = build / "boot-tests" / name
    shutil.copytree(build / "esp", here / "esp")
    shutil.copy(build / "vars.fd", here)
    damage(here / "esp/forth")
    disk = str(build / "esp")
    flags = [f.replace(str(build / "vars.fd"), str(here / "vars.fd")) for f in command]
    if name == "gpt":
        gpt_disk(here / "esp", here / "disk.img")
        flags = [f"format=raw,file={here / 'disk.img'}" if f.endswith("dir=" + disk) else f
                 for f in flags]
    else:
        flags = [f.replace("dir=" + disk, "dir=" + str(here / "esp")) for f in flags]
    log = (here / "log").open("wb")
    return here / "log", subprocess.Popen(
        [*flags, "-display", "none", "-monitor", "none", "-serial", "stdio"],
        stdin=subprocess.PIPE, stdout=log, stderr=subprocess.STDOUT)


def missing(output, wanted):
    """The first line that is not there, or None"""
    at = 0
    for line in wanted:
        at = output.find(line, at)
        if at < 0:
            return line
    return None


def main():
    split = sys.argv.index("--")
    build, command = Path(sys.argv[1]), sys.argv[split + 1:]
    shutil.rmtree(build / "boot-tests", ignore_errors=True)
    running = {name: start(name, damage, build, command)
               for name, (damage, _) in CASES.items()}
    failed = False
    try:
        end, typed = time.time() + PATIENCE, set()
        while True:
            outputs = {name: log.read_bytes().decode(errors="replace").replace("\r", "")
                       for name, (log, _) in running.items()}
            for name, output in outputs.items():
                # Typed keys that come before the system reads them are lost.
                if name not in typed and "timer: running" in output and (
                        "not complete" in output or "is ready" in output):
                    typed.add(name)
                    time.sleep(.2)
                    try:
                        running[name][1].stdin.write(b"1 2 + .\n")
                        running[name][1].stdin.flush()
                    except OSError:
                        pass
            left = {name: line for name, output in outputs.items()
                    if (line := missing(output, CASES[name][1]))}
            if not left or time.time() > end:
                break
            time.sleep(.1)
        for name, line in left.items():
            failed = True
            print(f"FAIL: starting with \"{name}\" did not print: {line}")
            print(f"  See {running[name][0]}, which ends with:")
            print("\n".join(outputs[name].split("\n")[-12:]))
    finally:
        for _, process in running.values():
            process.kill()
            process.wait()
    if failed:
        sys.exit(1)
    print(f"PASS: the OS starts from a GPT disk, and explains {len(CASES) - 1} kinds of damage")


main()
