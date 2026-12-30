#!/bin/sh
# Creates an empty disk image for uefi-os. Usage: make-disk.sh FILE [SIZE]
#
# It starts with the signature that src/drivers/disk.c looks for, followed by
# zeros, which src/forth/files.fs reads as an empty directory.
file=$1
size=${2:-16M}

if [ -e "$file" ]; then
    echo "$file already exists; not overwriting it" >&2
    exit 1
fi
printf 'UEFIOSFS\001\000\000\000' >"$file" && truncate -s "$size" "$file"
