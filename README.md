# uefi-os

A small x86-64 operating system that boots through UEFI, written in C, assembly
and Forth as a learning project.

It takes control of the machine from the firmware and starts a graphical desktop. Its command line and its programming language
are both Forth. Words can also run in user mode. The OS includes a file system, an editor, a hex editor, a file explorer,
a web page viewer that shows text and images, a photo viewer, a help window, an assembler and a disassembler. Its files are on a data disk without folders, where they
have attributes and are found by queries. It also reads and writes FAT disks, exchanges files with the folder
`shared/` of the computer that runs QEMU, and supports UDP, TCP and DNS.

![The desktop with the Forth window, a clock and the file explorer](doc/images/desktop.png)

## Yuefi

<img src="doc/images/yuefi.svg" width="200" alt="Yuefi, a girl with blue and turquoise hair who carries a stack of blocks">

Yuefi is the mascot of the OS. `doc/yuefi.html` explains her name, her hair clips and the blocks. She is also one of the pictures that
the desktop can show behind its windows.

## Building and running

Requires GCC, GNU binutils, NASM, GNU make, Python 3, and QEMU with its bundled
UEFI firmware.

| Command | What it does |
|---|---|
| `make` | Builds the OS and the documentation |
| `make run` | Boots it in a QEMU window, with serial output in the terminal. The first time, this creates the data disk `data.img` |
| `make release` | Creates the two files that GitHub offers for download: a packed image for sticks, and a ZIP file for updating them |
| `make stick` | Creates `build/stick.img`, from which a real computer can start. It has a partition for files |
| `make test` | Boots it without a window and runs the tests in it (`doc/tests.html`) |
| `make learn` | Checks only the examples of the lessons and the word reference |
| `make clean` | Deletes what was built, but keeps `data.img` and the files in `shared/` |

If the firmware files are not in `/usr/share/qemu`, pass their paths:
`make run OVMF_CODE=... OVMF_VARS=...`

Examples for the Forth window:

```
2 3 + .                    prints 5
: square dup * ;           defines a new word
12 square .                prints 144
ping 10.0.2.2              asks the computer that runs QEMU for an answer
see square                 shows how it is defined
start Widgets              shows the widgets
shutdown
```

The kernel is `build/esp/EFI/BOOT/BOOTX64.EFI`. When it starts, it loads most of Forth from the
folder `forth` on the same disk, so copy all of `build/esp`. `build/boot.img` is an image of such a disk for QEMU. The OS can
start from SATA, USB and NVMe disks.

To start the OS on a real computer, run `make stick` and write the result to a USB stick. This deletes everything on the stick:
`sudo dd if=build/stick.img of=/dev/NAME bs=4M conv=fsync`.
Later, `tools/update-stick.sh /dev/NAME` installs a newer version and keeps the files on the stick.

The [current version](https://github.com/sierras-stuff/uefi-os/releases/tag/current) on GitHub has a finished image, and a ZIP file that updates a stick.
The section "Starting on a real computer" of `doc/using.html` has the details. The OS supports xHCI controllers with hubs, disks, keyboards and mice. Nearly all testing is done in QEMU.

## Folders

| Folder | Contents |
|---|---|
| `src` | The kernel, and what processes and the desktop need, sorted by where the code runs |
| `applications` | The applications, in a folder for each category |
| `drivers`, `libraries` | Programs for devices, and code that several programs use |
| `tests` | The tests, in a folder for each subject, with their `data` |
| `tools` | Scripts for building. Those in `testing` check the OS, and those in `resources` make pictures and lists |
| `resources` | The backgrounds, and the list of trusted authorities |
| `doc`, `learn` | The documentation and the lessons |

## Lessons

![A word in machine code: its definition, its result, and its bytes in memory](doc/images/machine-code.png)

`learn/index.html` is the start of a course about how a computer works, with this OS as the example. It begins with bits, memory
and the processor, and continues with how an OS takes control of the machine. The examples are typed in the Forth window. Run
`make` before opening the course in a browser, because the lessons have links to the documentation.

## Documentation

The documentation and the lessons are on the disk of the OS as well, as the applications Documentation and Lessons.
A click on an example there puts the example in the Forth window.

After `make`, open `doc/index.html` in a browser. The documentation contains a guide to using the OS, a
reference of the Forth words, and an explanation of how each part works, with
links to the code.

GitHub Actions publishes `doc/` and `learn/` with GitHub Pages after each push to `main` (`.github/workflows/pages.yml`).

After a change to the code, update the page that describes it. `doc/source.html` explains how. `make` reports broken links and
source files that no page mentions.
