# uefi-os

A small x86-64 operating system that boots through UEFI, written in C and NASM
as a learning project.

It takes over the machine from the firmware and starts a Forth system, which is
both its command line and its programming language. You can type on the keyboard
or, through the serial port, in the terminal that started QEMU.

## Building and running

Requires GCC, GNU binutils, NASM, GNU make, and QEMU with its bundled UEFI
firmware.

| Command | What it does |
|---|---|
| `make` | Builds `build/esp/EFI/BOOT/BOOTX64.EFI` |
| `make run` | Boots it in a QEMU window, with serial output in the terminal |
| `make test` | Boots it without a window and runs `tests/forth.fs` in it |
| `make clean` | Deletes `build/` |

If your firmware files are not in `/usr/share/qemu`, pass their paths:
`make run OVMF_CODE=... OVMF_VARS=...`

## Using Forth

Forth reads words separated by spaces and runs them from left to right. Numbers
go on a stack, where other words find them:

```
2 3 + .                              prints 5
: square dup * ;                     defines a new word
12 square .                          prints 144
: stars 0 ?do [char] * emit loop ;   a counted loop
20 stars
$ff8000 100 300 200 50 box           draws (colour x y width height)
```

Numbers are decimal unless they start with `$` (hexadecimal) or `%` (binary).
`words` lists every word, `.s` shows the stack, and Ctrl-C stops a running
program. A mistake, even a bad memory access, returns you to the prompt and
clears the stack.

These words reach the system itself:

| Words | Purpose |
|---|---|
| `@ w@ l@ c@` and `! w! l! c!` | Read and write 64, 16, 32 and 8 bits of memory |
| `dump ( address length -- )` | Show memory |
| `pages ( n -- address )`, `free-pages ( address n -- )` | Allocate 4 KiB pages; the address is 0 if there are none |
| `pages-free ( -- n )` | Number of free pages |
| `port-c@ ( port -- byte )`, `port-c! ( byte port -- )` | Device ports |
| `map-device ( address size -- address )` | Make device registers accessible |
| `screen screen-width screen-height screen-stride` | The framebuffer, 32 bits per pixel |
| `pixel ( colour x y -- )`, `box`, `page` | Draw, and clear the screen |
| `uptime ( -- ms )`, `ms ( n -- )` | Time since boot, and waiting |
| `reboot` | Restart the computer |

The core is `src/forth.c`. The rest of the language, including `if` and `do`,
is written in Forth in `src/core.fs`, which runs at every start. Words you add
there become part of the OS.

## How it boots

The loader and the kernel are one EFI program.

1. The firmware loads `BOOTX64.EFI` and calls `efi_main` in `src/boot.c`.
2. `efi_main` fixes up its own pointers for the address it was loaded at, finds
   the framebuffer, fetches the memory map, and exits boot services. From here
   on the firmware no longer runs anything for us.
3. `enter_kernel` in `src/entry.asm` switches to our own stack and calls
   `kernel_main` in `src/kernel.c`.
4. The kernel starts the console, installs its own segment and interrupt tables
   (`src/cpu.c`), sets up the page allocator (`src/memory.c`), and
   switches to its own page tables (`src/paging.c`).
5. It starts the timer and input drivers, and then Forth (`src/forth.c`).

GNU ld is not used to write EFI files directly. The build links a
position-independent ELF file laid out by `linker.ld`, and `objcopy` converts
it. `build/kernel.elf` keeps the debug symbols.

## Memory

`pages_alloc` and `pages_free` hand out physical memory in 4 KiB pages, tracked
by a bitmap with one bit per page. The bitmap is built from the firmware's
memory map. The first MiB is never handed out.

RAM and the framebuffer are mapped at their physical addresses, using 2 MiB
pages where possible. Kernel code is read-only and nothing else is executable.
Page 0 is unmapped to catch NULL pointers, and so is the page below the kernel
stack to catch overflows.

The firmware's own page tables are in memory it used while booting. Once ours
are active, `memory_reclaim` gives that memory to the allocator.

## Interrupts

`src/acpi.c` finds the tables in which the firmware describes the hardware.
`src/apic.c` uses them to set up the interrupt controllers and a timer that
ticks every millisecond. Drivers call `irq_connect` to receive a device's
interrupts, and `map_device` to reach its registers.

Characters typed on the keyboard (`src/keyboard.c`) and received on the serial
port (`src/serial.c`) go into one queue (`src/input.c`).

## Current limits

- Programs you type are lost at shutdown: there is no disk or file support.
- Forth has full access to the machine. Reading or writing the wrong address can
  still crash the kernel, if that address is one the kernel uses.
- Only PS/2 keyboards work, with a US layout. There is no USB support.
- The display must use a 32-bit RGB or BGR framebuffer. Otherwise output goes to
  serial only.
