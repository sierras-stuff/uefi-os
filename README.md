# uefi-os

A small x86-64 operating system that boots through UEFI, written in C, assembly
and Forth as a learning project.

It takes over the machine from the firmware and starts a graphical desktop with a
Forth system, which is both its command line and its programming language. It can run words in user mode. It has
a file system, an editor, a file explorer, a simple web page viewer, an assembler and a disassembler. It reads and writes FAT disks,
shares the folder `shared/` with your computer, and can use a network: messages, connections and names.

## Building and running

Requires GCC, GNU binutils, NASM, GNU make, Python 3, and QEMU with its bundled
UEFI firmware.

| Command | What it does |
|---|---|
| `make` | Builds the OS and the documentation |
| `make run` | Boots it in a QEMU window, with serial output in the terminal |
| `make test` | Boots it without a window and runs the tests in it (`doc/tests.html`) |
| `make clean` | Deletes what was built, but not your files in `disk.img` |

If your firmware files are not in `/usr/share/qemu`, pass their paths:
`make run OVMF_CODE=... OVMF_VARS=...`

Then try this in the Forth window:

```
2 3 + .                    prints 5
: square dup * ;           defines a new word
12 square .                prints 144
ping 10.0.2.2              asks the computer that runs QEMU for an answer
see square                 shows how it is defined
ui-demo                    shows what an interface can do; Esc closes it
shutdown
```

The kernel is `build/esp/EFI/BOOT/BOOTX64.EFI`. When it starts, it loads most of Forth from the
folder `forth` on the same disk, so copy all of `build/esp`. `build/boot.img` is such a disk, for QEMU. The disk has to be a SATA disk.

## Documentation

After `make`, open `doc/index.html` in a browser. It has a guide to using the OS, a
reference of the Forth words, and an explanation of how each part works, with
links to the code.

When you change the code, update the page about it. `doc/source.html` tells how,
and `make` reports broken links and code that is not documented.
