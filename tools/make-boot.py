#!/usr/bin/env python3
"""Creates the disk that the OS starts from. Usage: make-boot.py FOLDER IMAGE

FOLDER has what goes on it, build/esp. QEMU could show the folder as a disk by itself, but when the
OS changes a file on such a disk, the file can disappear.
"""
import sys
from pathlib import Path

from fat import LABEL, Volume, entry, store_folder, write_mbr

START, SECTORS = 63, 100000             # 50 MB, most of it free
SYSTEM_PARTITION = 0xef
NAME = "UEFI-OS"                        # A label for the user. The OS recognises the disk without it.


def make_boot(folder, image):
    volume = Volume(16, SECTORS, 4, NAME, system="UEFIOS")
    root = entry(NAME.encode().ljust(11), LABEL, 0, 0) + store_folder(volume, folder)
    # The new image replaces the old one at once, so that an OS that is still running keeps its own.
    new = image.with_name(image.name + ".new")
    with new.open("wb") as file:
        volume.write(file, START, root)
        write_mbr(file, START, SECTORS, SYSTEM_PARTITION)
    new.replace(image)


if __name__ == "__main__":
    make_boot(Path(sys.argv[1]), Path(sys.argv[2]))
