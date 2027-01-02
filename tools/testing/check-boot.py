#!/usr/bin/env python3
"""Starts the OS from disks where something is wrong with the files of Forth, and checks that it
says what, or starts if nothing is. Usage: check-boot.py FOLDER -- QEMU FLAGS...

FOLDER is the one with the finished system, build. The copies go to FOLDER/boot-tests. All start at
the same time, as each takes only a moment. One is on a disk like those of real computers: with a GPT,
and FAT32. One has a data disk with a damaged catalog. In another, the OS itself changes the list of its files and starts again.
"""
import shutil
import subprocess
import sys
import time
from pathlib import Path
from runpy import run_path

sys.path.append(str(Path(__file__).resolve().parents[1]))    # for the modules in tools/
from data_disk import BLOCK, create
from fat import SYSTEM_KIND, Disk, Volume, store_folder, write_gpt

make_boot = run_path(str(Path(__file__).resolve().parents[1] / "make-boot.py"))["make_boot"]
PATIENCE = 60


def remove_all(forth):
    shutil.rmtree(forth)


def remove_applications(forth):
    """The system does not need any of them, but drivers need other libraries."""
    shutil.rmtree(forth / "applications")
    shutil.rmtree(forth / "libraries/http")


def remove_drivers(forth):
    """Only the serial port is left, as the kernel can receive from it alone."""
    shutil.rmtree(forth / "drivers")


def remove_one(forth):
    (forth / "user/net/udp.fs").unlink()


def change(name, text):
    """Puts a new first line in a file."""
    def do(forth):
        (forth / name).write_text(text + "\n" + (forth / name).read_text())
    return do


def only(wanted):
    """Keeps the lines of load.fs that WANTED accepts."""
    def do(forth):
        file = forth / "load.fs"
        file.write_text("".join(line for line in file.read_text().splitlines(True) if wanted(line)))
    return do


def leave_as_is(forth):
    pass


def shorten(forth):
    """What to type to remove the end of load.fs, from the desktop on"""
    text = (forth / "load.fs").read_bytes()
    keep = text.index(b"include kernel/gui/")
    return ("allow-writing 1:\n"
            f's" 1:forth/load.fs" read-file drop {keep} s" 1:forth/load.fs" write-file\n'
            "reboot\n")


# What is wrong, and the lines that have to appear in this order
NO_PROMPT = "there is no prompt yet, as its files could not be loaded"
NO_DOWNLOAD = "error: download is not defined"
CASES = {
    "no-files": (remove_all, ["error: the disk of the system has no folder forth with files",
                              "Forth is not complete.", NO_PROMPT]),
    "one-missing": (remove_one, ["error: user/net/udp.fs is not in the folder forth",
                                 "in forth/user/net/main.fs, line ", "Forth is not complete.", "3  ok"]),
    "early": (change("kernel/system/keys.fs", "oops"),
              ["error: oops is not defined", "in forth/kernel/system/keys.fs, line 1",
               "Forth is not complete.", NO_PROMPT]),
    # The prompt is there by then, and works.
    "late": (change("kernel/gui/stop.fs", "oops"),
             ["error: oops is not defined", "in forth/kernel/gui/stop.fs, line 1", "Forth is not complete.", "3  ok"]),
    "empty": (only(lambda line: False), ["error: forth/load.fs does not include any files",
                                         "Forth is not complete.", NO_PROMPT]),
    # What nothing else needs can be left out.
    "no-applications": (remove_applications, ["Forth is ready.", "3  ok", NO_DOWNLOAD]),
    "no-drivers": (remove_drivers, ["disks: 0", "Forth is ready.", "3  ok"]),
    # A driver whose file has a mistake is left out.
    "bad-driver": (change("drivers/ps2/ps2.driver", "for: toaster"),
                   ["error: toaster is unknown in the file of a driver", "The driver ps2 is not used.", "disks: 1", "Forth is ready.", "3  ok"]),
    # These also load the assembler.
    "no-desktop": (only(lambda line: "language/" in line or "system/" in line),
                   ["Forth is ready.", "3  ok", NO_DOWNLOAD]),
    "changed-inside": (leave_as_is, ["Forth is ready.", "Forth is ready.", "3  ok", NO_DOWNLOAD]),
    # The file startup could be there, so the OS looks at that disk when it starts.
    "bad-data": (leave_as_is, ["Forth is ready.", "error: the catalog of the data disk is damaged", "3  ok"]),
    # This disk has another label, which stays its name. The OS finds its own files there.
    "gpt": (leave_as_is, ["Forth is ready.", "3  ok", "or START:", "found START -1  ok"]),
}


def gpt_disk(folder, image):
    volume = Volume(32, 70000, 1, "START")
    root = store_folder(volume, folder)
    with image.open("wb") as file:
        volume.write(file, 2048, root)
        write_gpt(file, [(1, SYSTEM_KIND, "", 2048, 70000)])


def bad_data_disk(path):
    create(path, 32)
    with path.open("r+b") as file:
        file.seek(BLOCK)
        file.write(bytes(BLOCK))


def start(name, damage, build, command):
    here = build / "boot-tests" / name
    shutil.copytree(build / "esp", here / "esp")
    shutil.copy(build / "vars.fd", here)
    damage(here / "esp/forth")
    flags = [f.replace(str(build / "vars.fd"), str(here / "vars.fd")) for f in command]
    if name == "gpt":
        gpt_disk(here / "esp", here / "boot.img")
    else:
        make_boot(here / "esp", here / "boot.img")
    # Without the option for a temporary copy, as this already is one
    boot = f"format=raw,file={build / 'boot.img'}"
    flags = [f"format=raw,file={here / 'boot.img'}" if f.split(",snapshot")[0] == boot else f
             for f in flags]
    if name == "bad-data":
        bad_data_disk(here / "data.img")
        flags += ["-drive", f"format=raw,file={here / 'data.img'}"]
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
        end, typed = time.time() + PATIENCE, dict.fromkeys(CASES, 0)
        while True:
            outputs = {name: log.read_bytes().decode(errors="replace").replace("\r", "")
                       for name, (log, _) in running.items()}
            for name, output in outputs.items():
                # Typed keys that come before the system reads them are lost.
                starts = output.count("Forth is not complete") + output.count("Forth is ready")
                if starts > typed[name]:
                    typed[name] = starts
                    text = "1 2 + .\ndownload\n"
                    if name == "changed-inside" and starts == 1:
                        text = shorten(build / "esp/forth")
                    elif NO_DOWNLOAD not in CASES[name][1]:
                        text = "1 2 + .\n"
                    if name == "gpt":
                        text += 'disks\n.( found ) system-disk type space s" learn/index.html" on-system file-exists? .\n'
                    time.sleep(.2)
                    try:
                        running[name][1].stdin.write(text.encode())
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
    with (build / "boot-tests/changed-inside/boot.img").open("rb") as image:
        for problem in Disk(image).problems:
            failed = True
            print(f"FAIL: changing a file on the boot disk has damaged it: {problem}")
    if failed:
        sys.exit(1)
    explained = sum("Forth is not complete." in wanted for _, wanted in CASES.values())
    print(f"PASS: the OS starts from {len(CASES) - explained} other disks, "
          f"and explains {explained} kinds of damage")


main()
