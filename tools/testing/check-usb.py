#!/usr/bin/env python3
"""Starts the OS on computers with USB or NVMe, and checks that it finds what is connected. One has an older mouse instead.
Usage: check-usb.py FOLDER VARIABLES [NAMES] -- QEMU FLAGS...

FOLDER is the one with the finished system, build. What this creates goes to FOLDER/usb-tests. The
computers run at the same time, a few at once. None of them changes the disk that they start from.
VARIABLES are the unused settings of the firmware. Those in FOLDER already have a list of disks to start from.
"""
import json
import shutil
import socket
import struct
import subprocess
import sys
import tempfile
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from runpy import run_path

sys.path.append(str(Path(__file__).resolve().parents[1]))    # for the modules in tools/
from data_disk import BLOCK, DataDisk, create

make_stick = run_path(str(Path(__file__).resolve().parents[1] / "make-stick.py"))["make_stick"]
PATIENCE = 60
# After these, nothing more will come. The second is what the firmware shows if it finds no disk.
HOPELESS = ["System halted", "Shell>", "error: "]
# What the kernel prints if a driver cannot be used, or has not found out about its disks
NO_DRIVER = "The driver "
AT_ONCE = 4
MEGABYTES = 512                 # the memory of each computer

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

KEYBOARD = ["-device", "usb-kbd,id=keys"]
MOUSE = ["-device", "usb-mouse,id=mouse"]

def stick_device(image):
    return {"driver": "usb-storage", "id": image, "drive": f"{image}-disk", "serial": image}    # QEMU would put the port into the number.


NO_OLD_CONTROLLER = "q35,i8042=off"

# What happens at the keyboard and the mouse, after the OS has started. Each step can wait for a line.
WRITING = [("type", 'console\n'), ("await", "Type gui"), ("type", ': Two 2 ; 1 Two + .\n'), ("await", "3  ok")]
INPUT = [*WRITING, ("type", ': forever begin again ;\nforever\n'), ("pause", 0.3), ("press", "ctrl", "c"), ("await", "stopped"),
         ("hold", "x", 1.0), ("type", "\n"), ("await", "xxxxx"), ("await", " is not defined"),
         ("type", "mouse 2drop constant before\n"), ("move", 30, 0), ("pause", 0.2),
         ("type", "mouse 2drop before - .\n"), ("await", "30  ok"),
         ("button", "left", True), ("pause", 0.2), ("type", "mouse . 2drop\n"), ("await", "1  ok"), ("button", "left", False),
         ("pause", 0.2), ("type", "mouse . 2drop mouse-wheel drop\n"), ("await", "0  ok"),
         ("button", "wheel-down", True), ("button", "wheel-down", False), ("pause", 0.2),
         ("type", "mouse-wheel .\n"), ("await", "1  ok")]
# While a key is held, the keyboard goes. The key must not repeat forever, and another keyboard works.
PLUGGING = [("plug", {"driver": "usb-kbd", "id": "one"}), ("pause", 1.5), *WRITING,
            ("down", "y"), ("pause", 0.8), ("unplug", "one"), ("pause", 1.0),
            ("plug", {"driver": "usb-kbd", "id": "two"}), ("pause", 1.5), ("type", "\n"), ("await", "yyy"), ("await", " is not defined"),
            ("type", "7 8 * .\n"), ("await", "56  ok"), ("type", "usb\n"), ("await", "keyboard")]

# An older mouse that moves while its driver starts: its messages come between the answers that the driver waits for.
RESTART = [("type", "300 ms driver ps2 dup stop-server watch-server\n"), ("wiggle", 1.2),
           ("type", "mouse 2drop constant before\n"), ("move", 30, 0), ("pause", 0.2),
           ("type", "mouse 2drop before - .\n"), ("await", "30  ok")]
BUSY_MOUSE = [*WRITING, *(RESTART * 6)]

# The place of a stick goes to another one, which also has a data disk. That is the one that is used then.
REMOVED = [("type", "console\n"), ("await", "Type gui"), ("unplug", "stick"), ("pause", 0.6),
           ("plug", {"driver": "usb-storage", "id": "other", "drive": "other"}), ("pause", 1.5),
           ("type", 's" from a stick" s" letter" write-file\n'), ("await", "ok"),
           ("type", 's" letter" read-file type\n'), ("await", "from a stick ok"),
           ("type", "drives .\n"), ("await", "3  ok"), ("type", "usb\n"), ("await", "disk")]
# A stick with files is connected while the OS runs, removed and connected again, also while there is no driver. Each volume keeps its number.
LATER = [("serial", 'console\n: there? ( name length -- ) [\'] file-exists? catch if 2drop ." gone" else . then ;\n'
                    'drives . data-drive .\n'), ("await", "1 -1  ok"),
         ("plug", stick_device("both")), ("pause", 2), ("serial", 's" from a stick" s" letter" write-file disks\n'),
         ("await", "data: (can be changed)"), ("await", "2:"),
         ("plug", stick_device("late")), ("pause", 2), ("serial", 's" 3:forth/load.fs" there?\n'), ("await", "-1  ok"),
         ("serial", 'allow-writing 2:\ns" 2:forth/load.fs" there?\n'), ("await", "-1  ok"),
         ("unplug", "both"), ("pause", 1), ("serial", "disks\n"), ("await", "3:"),
         ("serial", 's" 2:forth/load.fs" there? s" 3:forth/load.fs" there?\n'), ("await", "gone-1  ok"),
         ("serial", 's" letter" read-file\n'), ("await", "error: the data disk was removed"),
         ("serial", 's" 2:settings.txt" read-file\n'), ("await", "error: that disk was removed"),
         ("plug", stick_device("both")), ("pause", 2), ("serial", 's" letter" read-file type s" 2:forth/load.fs" there?\n'),
         ("await", "from a stick-1  ok"), ("serial", "0 drive-writable? 1 drive-writable? 2 drive-writable? . . . drives .\n"), ("await", "-1 0 0 4  ok"),
         ("serial", "system-words internals driver-words internals driver usb constant usb-driver default-words\n"),
         # The server ends at this moment, and the next one sees what has changed meanwhile.
         ("serial", "system-words internals : without-driver usb-driver stop-server 2000 ms usb-driver watch-server 2500 ms ; default-words without-driver\n"),
         ("pause", .3), ("unplug", "both"), ("pause", 5),
         ("serial", 's" letter" read-file\n'), ("await", "error: the data disk was removed"), ("serial", "without-driver\n"), ("pause", .3),
         ("plug", stick_device("both")), ("pause", 5), ("serial", 's" letter" read-file type drives .\n'), ("await", "from a stick4  ok")]
# A stick is pulled out while the OS writes to it. The command ends with an error, and the files on the stick are complete afterwards, old or new.
FILL = ("serial", "console\n" + FILES.split("fill-big  ")[0] + "fill-big\n")
PULLED = [FILL, ("plug", stick_device("both")), ("pause", 2),
          ("serial", 's" from a stick" s" letter" write-file big 200000 s" big" write-file\n: write-on begin big 200000 s" big" write-file again ;\n'),
          *[step for n in range(4) for step in (
              ("serial", "write-on\n"), ("pause", .3 + n / 7), ("unplug", "both"), ("await", "error: "), ("serial", f"1000 {n} + .\n"), ("await", f"100{n}  ok"),
              ("plug", stick_device("both")), ("pause", 2), ("serial", 's" big" read-file same? .\n'), ("await", "-1  ok"))],
          ("serial", "disks\n"), ("await", "data: (can be changed)")]
# Sticks that come and go must not disturb what happens on another disk.
BESIDE = [FILL, ("serial", ': both-right? big 200000 s" big" write-file s" big" read-file 2dup same? -rot free-file ;\n'
                           ': write-many 0 swap 0 do both-right? if 1+ then loop ;\n400 write-many .\n'),
          *[("plug", stick_device("late")), ("pause", 1.3), ("unplug", "late"), ("pause", .7)] * 5, ("await", "400  ok"),
          ("serial", "drives .\n"), ("await", "3  ok")]
# While a word lets nothing else run, no driver gets time. Many reports come, more than fit in the ring of events, and all has to work after that.
ENDLESS = [*WRITING, ("type", ": busy undisturbed uptime 8000 + begin dup uptime < until drop ;\nbusy\n"), ("pause", 0.3),
           *([("move", 1, 0), ("move", -1, 0)] * 600), ("type", "abcdefgh" * 20), ("pause", 3),
           ("type", "\n6 7 * .\n"), ("await", "42  ok")]
# The driver ends, and the next one finds the keyboard and the mouse again.
AGAIN = [*WRITING, ("type", "system-words internals driver-words internals\ndriver usb constant usb-driver\n: end usb-driver server-process @ end-process 2500 ms ;\nend\n"), ("pause", 3),
         ("type", "default-words\n"), *INPUT[len(WRITING):]]
# IN-DRIVER runs a word in the driver of the USB controller, which only knows those that were defined before it started.
# The device refuses a request, a disk a command, and each channel begins again. After each, all has to work as before.
ERRORS = """include libraries/input/main.fs
include libraries/disk-driver/disk-driver.fs
include drivers/usb/main.fs
default-words system-words internals driver-words internals disk-driver-words internals usb-words internals
driver usb constant usb-driver
: tried ( text length code -- text length status )
dup 100 = if drop begin-request 0 number execute here 0 rot else usb-reply then ;
: run-tried begin-usb ['] tried attend-usb ;
: stick 0 usb-device ;
: refused $55 8 stick read-description ;
: described 1 18 stick read-description drop usb-memory c@ ;
: again for-disk-in stick find-purpose recover for-disk-out stick find-purpose recover 5 ;
: resets stick reset-disk 6 ;
' run-tried usb-driver server-main ! usb-driver stop-server
: in-driver ( xt -- n ) 1 here 0 100 usb-driver ask-with nip nip ;
create sector 512 allot  : mark sector 512 0 0 drive-read sector 510 + w@ u. ;
mark
' refused in-driver .
' described in-driver .
disk-read 99999999 1 0 run-command .
' again in-driver . mark
' resets in-driver . mark
.( the end) cr
"""
# The driver ends at many moments while it starts, or during a command. Each time, the next one has to read the right data.
CUTS = """system-words internals driver-words internals
driver usb constant usb-driver
s" letter" read-file type cr
create sector 512 allot  : good? sector 512 erase sector 512 0 0 drive-read sector 510 + w@ $aa55 = ;
: cut ( time -- ) alone uptime + begin schedule-servers drop dup uptime < until drop usb-driver stop-server ;
: start usb-driver stop-server disk-read 0 1 0 0 5 here 0 0 usb-driver post-with forget-message ;
: cuts 0 24 0 do start i 25 * cut good? if 1+ then loop ;
cuts .
: short-cuts 0 200 0 do usb-driver start-server here drop disk-read 0 1 0 0 5 here 0 0 usb-driver post-with forget-message i 50 mod 0= if usb-driver stop-server then good? if 1+ then loop ;
short-cuts .
"""

# A disk refuses what lies after its end. The kernel only sends such a command if it has a wrong size for the disk.
# The controller can be started again, also after it has stopped without a reason.
NVME_ERRORS = """include libraries/disk-driver/disk-driver.fs
include drivers/nvme/nvme.fs
default-words system-words internals driver-words internals disk-driver-words internals nvme-words internals
driver nvme constant nvme-driver
1 drive drive-sectors @ 99999999999 1 drive drive-sectors !
disk-read 99999999 1 1 run-command .  1 drive drive-sectors !
create sector 512 allot  : mark sector 512 0 1 drive-read sector 3 + 8 type ;  mark
: again undisturbed rest-disks ;  again mark
: stop-it 1 nvme-registers nvme-control bits-off ;
: tried ( text length code -- text length status ) dup 100 = if drop 2drop stop-it here 0 0 else disk-reply then ;
: run-tried begin-nvme ['] tried serve-messages ;
' run-tried nvme-driver server-main ! nvme-driver stop-server
here 0 100 nvme-driver ask-server 2drop drop mark
mark
s" letter" read-file type cr
"""

# Creating a data disk. The first lines only show what is possible, and the last ones start again.
NEW_DISK = ("create-data-disk\ncreate-data-disk 1\ncreate-data-disk 1 erase\n" + FILES + "disks\nreboot\n2")
HOW = ["This erases all ", "enter create-data-disk 1 erase", "The data disk is ready"]

# After a restart, the loader has read these.
SETTINGS = "1920 1080 choose-resolution 2 choose-scale save-settings\nreboot\n"
SETTINGS_WORK = ["display: 960x540", "enlarged 2 times", "settings.txt has been read", READY]

# The devices, what to type at the serial port or the steps above, and the lines that have to appear in this order
CASES = {
    "stick": ([*XHCI, *START, *usb("data")], FILES, ["disks: 2", READY, *FILES_WORK]),
    # One stick with a partition for files. Everything else on it has to stay protected.
    "one-stick": ([*XHCI, *usb("both")], FILES + "drives . 0 drive-writable? . 1 drive-writable? .\n",
                  ["disks: 1 and a data partition", READY, *FILES_WORK, "2 0 -1  ok"]),
    "one-disk": (["-device", "ide-hd,drive=both,bus=ide.0"], FILES, ["disks: 1 and a data partition", READY, *FILES_WORK]),
    # Data partitions that end after the disk, begin in the partition table, or have never been prepared
    "bad-parts": ([*XHCI, *SATA, *usb("late"), *usb("early"), *usb("empty")], "drives . data-drive .\n",
                  ["disks: 4", READY, "4 -1  ok"]),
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
    "input": ([*XHCI, *START, *KEYBOARD, *MOUSE], INPUT, ["disks: 1", READY]),
    "nec-input": (["-device", "nec-usb-xhci,id=xhci", *SATA, *KEYBOARD, *MOUSE], INPUT, [READY]),
    # The two ways in which a controller can interrupt, and none
    "msi": (["-device", "qemu-xhci,msi=on,msix=off", *START, *KEYBOARD, *MOUSE], INPUT, ["disks: 1", READY]),
    "no-messages": (["-device", "qemu-xhci,msi=off,msix=off", *START, *KEYBOARD, *MOUSE], INPUT, ["disks: 1", READY]),
    "hub-input": ([*XHCI, *SATA, "-device", "usb-hub,port=1", "-device", "usb-kbd,port=1.1", "-device", "usb-mouse,port=1.2"],
                  INPUT, [READY]),
    "busy-mouse": (SATA, BUSY_MOUSE, [READY]),
    "plugging": ([*XHCI, *START], PLUGGING, ["disks: 1", READY]),
    "removed": ([*XHCI, *SATA, *usb("data", "id=stick"), *KEYBOARD], REMOVED, ["disks: 2", READY]),
    "later": ([*XHCI, *SATA], LATER, ["disks: 1", READY]),
    "pulled": ([*XHCI, *SATA], PULLED, ["disks: 1", READY]),
    "beside": ([*XHCI, *SATA, "-device", "ide-hd,drive=data,bus=ide.1"], BESIDE, ["disks: 2", READY]),
    "errors": ([*XHCI, *START], ERRORS, ["disks: 1", READY, "mark 43605  ok", "' refused in-driver . 0  ok", "' described in-driver . 18  ok",
                                         "run-command . 0  ok", "in-driver . mark 5 43605  ok", "in-driver . mark 6 43605  ok"]),
    "endless": ([*XHCI, *START, *KEYBOARD, *MOUSE], ENDLESS, ["disks: 1", READY]),
    "again": ([*XHCI, *START, *KEYBOARD, *MOUSE], AGAIN, ["disks: 1", READY]),
    "cuts": ([*XHCI, *START, *usb("data")], FILES + CUTS, ["disks: 2", READY, *FILES_WORK, "from a stick", "cuts . 24  ok", "short-cuts . 200  ok"]),
    "settings": (SATA, SETTINGS, [READY, *SETTINGS_WORK]),
    # The 2 answers the question whether to save the new words.
    "stick-settings": ([*XHCI, *usb("both")], FILES + SETTINGS + "2", [READY, *FILES_WORK, *SETTINGS_WORK]),
    # The three ways to restart. In the last one, the computer has neither a register for it nor the old controller.
    "restart": (SATA, "reboot\n", [READY, "uefi-os", READY]),
    "restart-keys": (SATA, "system-words internals restart-by-keyboard\n", [READY, "uefi-os", READY]),
    "restart-last": (["-machine", "i8042=off", *SATA], "system-words internals : last restart-by-keyboard restart-by-exception ;\nlast\n",
                     [READY, "uefi-os", READY]),
    # NVMe disks: to start from, and for files. The second can only move 8 KiB at once, and the third has one partition for each.
    "nvme": (["-device", "nvme,serial=1,drive=start", "-device", "nvme,serial=2,drive=data"], FILES, ["disks: 2", READY, *FILES_WORK]),
    "nvme-small": ([*SATA, "-device", "nvme,serial=2,drive=data,mdts=1"], FILES, ["disks: 2", READY, *FILES_WORK]),
    "nvme-part": (["-device", "nvme,serial=1,drive=both"], FILES + "drives . 0 drive-writable? . 1 drive-writable? .\n",
                  ["disks: 1 and a data partition", READY, *FILES_WORK, "2 0 -1  ok"]),
    # Several disks of one controller, of which one has other sectors
    "nvme-disks": ([*SATA, "-device", "nvme,id=nvme,serial=1", "-device", "nvme-ns,nsid=1,drive=late,logical_block_size=4096,physical_block_size=4096",
                    "-device", "nvme-ns,nsid=3,drive=data"], FILES + NVME_ERRORS,
                   ["without sectors of 512 bytes", "disks: 2", READY, *FILES_WORK, "run-command .  1 drive drive-sectors ! 0  ok", "mark UEFIOSDB ok",
                    "again mark UEFIOSDB ok",
                    "error: cannot read from that disk", "mark UEFIOSDB ok", "from a stick"]),
    # An empty disk. On the others, only one byte at the start or at the end is not 0, so these must not be offered.
    "new-disk": ([*XHCI, *SATA, *usb("used-start"), *usb("blank"), *usb("used-end")], NEW_DISK,
                 ["disks: 4", READY, "  1       40 MiB  a USB disk, empty\nTo use one", *HOW, *FILES_WORK, "40960 KiB  data: (can be changed)", "disks: 4", READY]),
    "new-nvme": ([*SATA, "-device", "nvme,serial=2,drive=blank"], NEW_DISK,
                 ["disks: 2", READY, "  1       40 MiB  an NVMe disk, empty\nTo use one", *HOW, *FILES_WORK, "disks: 2", READY]),
    # A partition for it, where another system had its files before
    "new-part": ([*XHCI, *usb("junk")], NEW_DISK,
                 ["disks: 1 \n", READY, "  1       32 MiB  a partition on a USB disk, with other data\nTo use one", *HOW, *FILES_WORK,
                  "disks: 1 and a data partition", READY]),
    "empty": ([*XHCI, *SATA], "1 2 + .\n", ["disks: 1", READY, "3  ok"]),
}


def change_partition(first, sectors):
    def do(path):
        with path.open("r+b") as image:
            image.seek(2 * 512 + 128 + 32)          # the places in the second entry of the partition table
            image.write(struct.pack("<QQ", first, first + sectors - 1))
            if first < 34:                          # so that only its place is wrong
                image.seek(first * 512 + 3)
                image.write(b"UEFIOSDB")
            image.seek(-512, 2)                     # The firmware would repair the table from its copy.
            image.write(bytes(512))
    return do


def clear_mark(path):
    with path.open("rb") as image:
        start = DataDisk(image).start
    with path.open("r+b") as image:
        image.seek(start)
        image.write(bytes(BLOCK))


def fill_partition(path):
    with path.open("rb") as image:
        start = DataDisk(image).start
    with path.open("r+b") as image:
        image.seek(start)
        image.write(b"junk" * (10 << 18))


def disk_with(*places):
    """Creates a disk that has only zeros, except at these places."""
    def do(path):
        with path.open("wb") as image:
            image.truncate(BLANK)
            for place in places:
                image.seek(place)
                image.write(b"x")
    return do


BLANK = 40 << 20
DISKS = {"blank": disk_with(), "used-start": disk_with(1080), "used-end": disk_with(BLANK - 1)}
STICKS = {"both": lambda path: None, "junk": fill_partition, "late": change_partition(102400, 32 * 2048 + 34), "early": change_partition(33, 65536),
          "empty": clear_mark}


def wrong_files(here):
    """Whether the OS has written the files where this computer finds them, and nothing on other disks"""
    for name in ("used-start", "used-end"):
        if (path := here / f"{name}.img").exists():
            DISKS[name](here / "wanted")
            if path.read_bytes() != (here / "wanted").read_bytes():
                return f"FAIL: the OS has changed {path}"
    paths = [here / f"{name}.img" for name in ("both", "junk", "blank")]
    path = next((p for p in paths if p.exists()), None)
    if not path:
        return None
    with path.open("rb") as image:
        disk = DataDisk(image)
        big = bytes(i * 7 + (i >> 8) & 255 for i in range(200000))
        if bool(disk.start) == (path.name != "blank.img") and not disk.problems and disk.read("letter") == b"from a stick" and disk.read("big") == big:
            return None
    return f"FAIL: the files on the data disk in {path} are not right"


def fill_memory(path):
    """The memory of a computer that is turned on is not empty, as it would be in QEMU."""
    with path.open("wb") as memory:
        for _ in range(MEGABYTES):
            memory.write(bytes([0xa5, 0x5a, 0xc3, 0x3c]) * (1 << 18))


def flags_for(name, here, build, command):
    """The flags of the Makefile, but with the first disk not connected yet"""
    flags = [f.replace(str(build / "vars.fd"), str(here / "vars.fd")) for f in command]
    boot = f"format=raw,file={build / 'boot.img'}"
    at = next(i for i, f in enumerate(flags) if f.split(",snapshot")[0] == boot)
    flags[at] = boot + ",snapshot=on,if=none,id=start"
    devices, steps, _ = CASES[name]
    if not isinstance(steps, str) and steps is not BUSY_MOUSE:
        flags = [NO_OLD_CONTROLLER if f == "q35" else f for f in flags]
    if any("drive=data" in d for d in devices):
        create(here / "data.img", 32)
        flags += ["-drive", f"format=raw,file={here / 'data.img'},if=none,id=data"]
    for image, damage in STICKS.items():
        if any(f"drive={image}" in d for d in devices):
            make_stick(build / "esp", here / f"{image}.img", 32)
            damage(here / f"{image}.img")
            flags += ["-drive", f"format=raw,file={here / image}.img,if=none,id={image}"]
    for image, make in DISKS.items():
        if any(f"drive={image}" in d for d in devices):
            make(here / f"{image}.img")
            flags += ["-drive", f"format=raw,file={here / image}.img,if=none,id={image}"]
    if name == "removed":
        create(here / "other.img", 32)
        flags += ["-drive", f"format=raw,file={here / 'other.img'},if=none,id=other"]
    flags[flags.index("-m") + 1] = f"{MEGABYTES}M"
    if name in ("later", "pulled", "beside"):
        for image in ("both", "late"):
            make_stick(build / "esp", here / f"{image}.img", 32)
            STICKS[image](here / f"{image}.img")
            # Unlike a -drive, this stays when the device is removed.
            flags += ["-blockdev", f"driver=raw,node-name={image}-disk,file.driver=file,file.filename={here / image}.img"]
    memory = f"memory-backend-file,id=memory,size={MEGABYTES}M,mem-path={build / 'usb-tests/memory'},share=off"
    return [*flags, "-object", memory, "-machine", "memory-backend=memory", *devices]


class Remote:
    """Controls QEMU, for what a person does with the computer"""
    KEYS = {" ": "spc", '"': "shift apostrophe", "\n": "ret", ";": "semicolon", "-": "minus", ".": "dot", "+": "shift equal", ":": "shift semicolon",
            "*": "shift 8", "=": "equal", "<": "shift comma", "'": "apostrophe", "@": "shift 2"}

    def __init__(self, path):
        self.socket = socket.socket(socket.AF_UNIX)
        self.socket.settimeout(10)
        self.socket.connect(path)
        self.lines = self.socket.makefile("r")
        self.lines.readline()
        self.command("qmp_capabilities")

    def command(self, name, **arguments):
        self.socket.sendall(json.dumps({"execute": name, "arguments": arguments}).encode())
        while True:
            answer = json.loads(self.lines.readline())
            if "error" in answer:
                raise RuntimeError(answer["error"]["desc"])
            if "return" in answer:
                return

    def event(self, kind, **data):
        self.command("input-send-event", events=[{"type": kind, "data": data}])

    def key(self, name, down):
        self.event("key", down=down, key={"type": "qcode", "data": name})

    def press(self, *names):
        for name in names:
            self.key(name, True)
            time.sleep(.015)
        for name in reversed(names):
            self.key(name, False)
            time.sleep(.015)

    def do(self, kind, *what):
        if kind == "type":
            for c in what[0]:
                self.press(*(["shift", c.lower()] if c.isupper() else self.KEYS.get(c, c).split()))
        elif kind == "press":
            self.press(*what)
        elif kind == "down":
            self.key(what[0], True)
        elif kind == "hold":
            self.key(what[0], True)
            time.sleep(what[1])
            self.key(what[0], False)
        elif kind == "move":
            for axis, value in zip("xy", what):
                self.event("rel", axis=axis, value=value)
        elif kind == "wiggle":
            end = time.time() + what[0]
            while time.time() < end:
                for step in (1, -1) * 10:
                    self.event("rel", axis="x", value=step)
                    time.sleep(.001)
                self.key("shift", True)
                self.key("shift", False)
        elif kind == "button":
            self.event("btn", down=what[1], button=what[0])
        elif kind == "plug":
            self.command("device_add", **what[0])
        elif kind == "unplug":
            self.command("device_del", id=what[0])
        elif kind == "pause":
            time.sleep(what[0])


def missing(output, wanted):
    """The first line that is not there, or None"""
    at = 0
    for line in wanted:
        found = output.find(line, at)
        if found < 0:
            return line
        at = found + len(line)
    return None


def read(path):
    return path.read_bytes().decode(errors="replace").replace("\r", "")


def failure(name, line, path):
    return (f"FAIL: the computer \"{name}\" did not print: {line}\n  See {path}, which ends with:\n"
            + "\n".join(read(path).split("\n")[-12:]))


def run(name, build, variables, command):
    """What is wrong, or None"""
    here = build / "usb-tests" / name
    here.mkdir(parents=True)
    shutil.copyfile(variables, here / "vars.fd")
    _, steps, wanted = CASES[name]
    path = here / "log"
    with tempfile.TemporaryDirectory() as short, path.open("wb") as log, \
            (here / "qemu-errors").open("wb") as errors:                 # The name of a socket cannot be long.
        process = subprocess.Popen(
            [*flags_for(name, here, build, command), "-display", "none", "-monitor", "none", "-serial", "stdio",
             "-qmp", f"unix:{short}/qmp,server=on,wait=off"],
            stdin=subprocess.PIPE, stdout=log, stderr=errors)
        try:
            by_hand = not isinstance(steps, str)
            remote = connect(f"{short}/qmp") if by_hand else None
            meanwhile = (lambda: remote.do("wiggle", .1)) if steps is BUSY_MOUSE else (lambda: time.sleep(.1))
            line = wait(process, path, wanted, None if by_hand else steps, meanwhile)
            if line or not by_hand:
                if line:
                    return failure(name, line, path)
                return wrong_files(here)
            at = len(read(path))
            time.sleep(.5)
            for kind, *what in steps:
                if kind == "serial":
                    process.stdin.write(what[0].encode())
                    process.stdin.flush()
                    continue
                if kind != "await":
                    remote.do(kind, *what)
                    continue
                end = time.time() + 10
                while (found := read(path).find(what[0], at)) < 0:
                    if time.time() > end:
                        return failure(name, what[0], path)
                    time.sleep(.05)
                at = found + len(what[0])
            return wrong_files(here) if name == "pulled" else None
        finally:
            process.kill()
            process.wait()


def connect(path):
    for _ in range(100):
        try:
            return Remote(path)
        except OSError:                 # QEMU has not created it yet.
            time.sleep(.05)
    return Remote(path)


def wait(process, path, wanted, text, meanwhile):
    """Waits for the lines, and types the text when the OS is ready. Returns the line that did not come, or None."""
    end, typed = time.time() + PATIENCE, False
    hopeless = [*HOPELESS, NO_DRIVER]
    while True:
        output = read(path)
        line = missing(output, wanted)
        if line is None:
            return None
        unexpected = output
        for error in (w for w in wanted if w.startswith("error: ")):
            unexpected = unexpected.replace(error, "")      # More may come after these.
        if time.time() > end or process.poll() is not None or any(h in unexpected for h in hopeless):
            return line
        if text and not typed and READY in output:
            typed = True
            time.sleep(.2)              # Keys that come before the system reads them are lost.
            process.stdin.write(b"console\n" + text.encode())
            process.stdin.flush()
        meanwhile()


def main():
    split = sys.argv.index("--")
    build, variables, command = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[split + 1:]
    wanted = sys.argv[3:split]
    shutil.rmtree(build / "usb-tests", ignore_errors=True)
    (build / "usb-tests").mkdir()
    fill_memory(build / "usb-tests/memory")
    names = [n for n in CASES if not wanted or n in wanted]
    with ThreadPoolExecutor(AT_ONCE) as pool:
        problems = [p for p in pool.map(lambda name: run(name, build, variables, command), names) if p]
    (build / "usb-tests/memory").unlink()
    for problem in problems:
        print(problem)
    if problems:
        sys.exit(1)
    print(f"PASS: the OS starts on {len(names)} computers with USB or NVMe")


main()
