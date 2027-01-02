#!/usr/bin/env python3
"""Creates an image for a USB stick or another disk, from which a computer can start the OS.
Usage: make-stick.py FOLDER IMAGE MEGABYTES

It has a GPT with two partitions. The first has what is in FOLDER, build/esp. The second is a data disk
of that size, for files.
"""
import sys
from pathlib import Path
from runpy import run_path

from data_disk import KIND, write_empty
from fat import LABEL, SECTOR, SYSTEM_KIND, Volume, entry, store_folder, write_gpt

make_boot = run_path(str(Path(__file__).with_name("make-boot.py")))
SECTORS, NAME = make_boot["SECTORS"], make_boot["NAME"]     # so that one can replace the other
MEGABYTE = (1 << 20) // SECTOR


def make_stick(folder, image, megabytes):
    start = MEGABYTE                        # Flash memory works best with parts that begin at such places.
    data = -(-(start + SECTORS) // MEGABYTE) * MEGABYTE
    volume = Volume(16, SECTORS, 4, NAME, system="UEFIOS")
    root = entry(NAME.encode().ljust(11), LABEL, 0, 0) + store_folder(volume, folder)
    with image.open("wb") as file:
        volume.write(file, start, root)
        write_gpt(file, [(1, SYSTEM_KIND, "UEFI-OS system", start, SECTORS),
                         (2, KIND, "UEFI-OS data", data, megabytes * MEGABYTE)])
        write_empty(file, data * SECTOR, megabytes)


if __name__ == "__main__":
    make_stick(Path(sys.argv[1]), Path(sys.argv[2]), int(sys.argv[3]))
