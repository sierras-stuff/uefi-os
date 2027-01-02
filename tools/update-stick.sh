#!/bin/sh
# Installs the current version of the OS on a stick that has an older one. Files and settings on the stick are kept.
# Usage: tools/update-stick.sh /dev/NAME, the stick or its partition with the system. lsblk shows the names.
set -eu

fail() {
    echo "update-stick: $1" >&2
    exit 1
}

[ $# -eq 1 ] || fail "usage: tools/update-stick.sh /dev/NAME (lsblk shows the names)"
disk=$1
[ -b "$disk" ] || fail "$disk is not a disk"
cd "$(dirname "$0")/.."

# The system is on the first FAT partition, unless one was named.
part=$(lsblk -nrpo NAME,TYPE,FSTYPE "$disk" | awk '$2 == "part" && $3 == "vfat" { print $1; exit }')
[ -n "$part" ] || fail "$disk has no FAT partition; see \"Starting on a real computer\" in doc/using.html"

make

lsblk -o NAME,SIZE,LABEL,MODEL "$disk"
# A folder of its own, as /mnt can be in use
place=$(mktemp -d)
mounted=
finish() {
    if [ -n "$mounted" ]; then sudo umount "$place" || echo "update-stick: $part is still mounted at $place" >&2; fi
    rmdir "$place" 2>/dev/null || true
}
trap finish EXIT
trap 'exit 1' HUP INT TERM
sudo mount -t vfat "$part" "$place"
mounted=yes

# Other systems also keep a file EFI/BOOT/BOOTX64.EFI on such a partition, which must not be replaced.
sudo test -f "$place/forth/load.fs" || fail "$part does not have uefi-os, so nothing was changed"
echo "Copying to $part ..."
# All of this folder belongs to the system. Files of older versions in it would be loaded as well.
sudo rm -rf "$place/forth"
sudo cp -r build/esp/. "$place"
sudo umount "$place"                    # This writes what Linux still has in memory, and can take a while.
mounted=
echo "$part is up to date, and the stick can be removed."
