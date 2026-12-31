#!/usr/bin/env python3
"""Starts the OS on computers with USB, and checks that it finds what is connected.
Usage: check-usb.py FOLDER VARIABLES -- QEMU FLAGS...

FOLDER is the one with the finished system, build. What this creates goes to FOLDER/usb-tests. The
computers run at the same time, a few at once. None of them changes the disk that they start from.
VARIABLES are the unused settings of the firmware. Those in FOLDER already have a list of disks to start from.
"""
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from data_disk import create

PATIENCE = 60
# After these, nothing more will come. The second is what the firmware shows if it finds no disk.
HOPELESS = ["System halted", "Shell>", "error: "]
AT_ONCE = 4

READY = "Forth is ready."
# Long enough to need several requests, and to go over the end of the buffer for all disks
FILES = """create big 200000 allot
: fill-big 200000 0 do i 7 * i 8 rshift + big i + c! loop ;
: same? ( text length -- flag ) 200000 = swap 200000 0 do dup i + c@ big i + c@ = rot and swap loop drop ;
fill-big  big 200000 s" big" write-file
s" from a stick" s" letter" write-file
s" letter" read-file type cr
s" big" read-file same? .
.( the end) cr
"""
FILES_WORK = ["from a stick", "-1  ok", "the end"]


def usb(drive, *more):
    return ["-device", ",".join([f"usb-storage,drive={drive}", *more])]


START = usb("start")
SATA = ["-device", "ide-hd,drive=start,bus=ide.0"]
XHCI = ["-device", "qemu-xhci,id=xhci"]

# The devices, what to type, and the lines that have to appear in this order
CASES = {
    "stick": ([*XHCI, *START, *usb("data")], FILES, ["disks: 2", READY, *FILES_WORK]),
    # Another controller, with older kinds of ports
    "nec": (["-device", "nec-usb-xhci,id=xhci", *START, *usb("data")], FILES, ["disks: 2", READY, *FILES_WORK]),
    "hub": ([*XHCI, "-device", "usb-hub,port=1", *usb("start", "port=1.2"), *usb("data", "port=1.3")],
            FILES, ["disks: 2", READY, *FILES_WORK]),
    # The firmware of QEMU cannot start from there, but the OS can use the disk.
    "two-hubs": ([*XHCI, *SATA, "-device", "usb-hub,port=1", "-device", "usb-hub,port=1.4", *usb("data", "port=1.4.2")],
                 FILES, ["disks: 2", READY, *FILES_WORK]),
    "two-controllers": ([*XHCI, "-device", "qemu-xhci,id=other", *usb("start", "bus=other.0"),
                         *usb("data", "bus=xhci.0")], FILES, ["disks: 2", READY, *FILES_WORK]),
    # What is no disk must not be in the way.
    "others": ([*XHCI, "-drive", "if=none,id=dvd,media=cdrom", *usb("dvd"), "-device", "usb-uas,id=uas",
                "-device", "usb-audio", *START], "1 2 + .\n", ["disks: 1", READY, "3  ok"]),
    "empty": ([*XHCI, *SATA], "1 2 + .\n", ["disks: 1", READY, "3  ok"]),
}


def flags_for(name, here, build, command):
    """The flags of the Makefile, but with the first disk not connected yet"""
    flags = [f.replace(str(build / "vars.fd"), str(here / "vars.fd")) for f in command]
    boot = f"format=raw,file={build / 'boot.img'}"
    at = next(i for i, f in enumerate(flags) if f.split(",snapshot")[0] == boot)
    flags[at] = boot + ",snapshot=on,if=none,id=start"
    devices = CASES[name][0]
    if any("drive=data" in d for d in devices):
        create(here / "data.img", 32)
        flags += ["-drive", f"format=raw,file={here / 'data.img'},if=none,id=data"]
    return [*flags, *devices]


def missing(output, wanted):
    """The first line that is not there, or None"""
    at = 0
    for line in wanted:
        found = output.find(line, at)
        if found < 0:
            return line
        at = found + len(line)
    return None


def run(name, build, variables, command):
    """What is wrong, or None"""
    here = build / "usb-tests" / name
    here.mkdir(parents=True)
    shutil.copyfile(variables, here / "vars.fd")
    _, text, wanted = CASES[name]
    path = here / "log"
    with path.open("wb") as log:
        process = subprocess.Popen(
            [*flags_for(name, here, build, command), "-display", "none", "-monitor", "none", "-serial", "stdio"],
            stdin=subprocess.PIPE, stdout=log, stderr=subprocess.STDOUT)
    try:
        end, typed = time.time() + PATIENCE, False
        while True:
            output = path.read_bytes().decode(errors="replace").replace("\r", "")
            line = missing(output, wanted)
            if line is None:
                return None
            if time.time() > end or process.poll() is not None or any(h in output for h in HOPELESS):
                return (f"FAIL: the computer \"{name}\" did not print: {line}\n  See {path}, which ends with:\n"
                        + "\n".join(output.split("\n")[-12:]))
            if not typed and READY in output:
                typed = True
                time.sleep(.2)          # Keys that come before the system reads them are lost.
                process.stdin.write(b"console\n" + text.encode())
                process.stdin.flush()
            time.sleep(.1)
    finally:
        process.kill()
        process.wait()


def main():
    split = sys.argv.index("--")
    build, variables, command = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[split + 1:]
    shutil.rmtree(build / "usb-tests", ignore_errors=True)
    with ThreadPoolExecutor(AT_ONCE) as pool:
        problems = [p for p in pool.map(lambda name: run(name, build, variables, command), CASES) if p]
    for problem in problems:
        print(problem)
    if problems:
        sys.exit(1)
    print(f"PASS: the OS starts on {len(CASES)} computers with USB")


main()
