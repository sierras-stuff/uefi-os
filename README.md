# uefi-os

A small x86-64 operating system that boots through UEFI, written in C and NASM
as a learning project.

It takes over the machine from the firmware and starts a graphical desktop with a
Forth system, which is both its command line and its programming language. You can
type on the keyboard or, through the serial port, in the terminal that started
QEMU.

## Building and running

Requires GCC, GNU binutils, NASM, GNU make, Python 3, and QEMU with its bundled UEFI
firmware.

| Command | What it does |
|---|---|
| `make` | Builds `build/esp/EFI/BOOT/BOOTX64.EFI` and the documentation |
| `make run` | Boots it in a QEMU window, with serial output in the terminal |
| `make test` | Boots it without a window and runs `tests/forth.fs` in it |
| `make doc` | Only checks the documentation, and makes the pages with the source |
| `make clean` | Deletes what was built |

If your firmware files are not in `/usr/share/qemu`, pass their paths:
`make run OVMF_CODE=... OVMF_VARS=...`

## Documentation

After `make`, open `doc/index.html` in a browser. It explains how each part works,
with links to the code, and lists the words of Forth. When you change the code,
update the page about it: `doc/source.html` tells how, and `make` reports broken
links and what is not documented.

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
`words` lists every word, `see` shows how one is defined, `.s` shows the stack, and Ctrl-C stops a running
program. A mistake, even a bad memory access, returns you to the prompt and
clears the stack. Programs can handle errors themselves with `catch` and `throw`.

### Saving your work

The OS remembers every line you enter that defines something. `save` writes
those lines to a file, and `load` runs them again, for example after a restart.

| Command | |
|---|---|
| `save name` | Save the program. Later, just `save` is enough |
| `load name` | Run a file and add it to the program |
| `program` | Show what `save` would write |
| `new` | Start an empty program. Words already defined keep working |
| `files`, `view name`, `delete name` | List, show and delete files |

A file called `startup` runs by itself when the OS starts. It can open windows
with `open-window` or `edit`. To protect your work,
`save` refuses to replace a file that you did not load or save before.

Lines that only change something, such as `5 count !`, are not saved, so put them
in a definition if a program needs them. `read-file` and `write-file` in
`src/forth/files.fs` let programs use files for anything else.

`make run` keeps the files in `disk.img`, which it creates when it is missing.
`make clean` does not delete it. To use another image, run
`make run DISK=other.img`.

### Editing files

`edit name` opens a file in an editor window, or starts a new one. It also works
at the text prompt, where it starts the desktop. `edit` alone goes back to the file
that is open.

| Key | |
|---|---|
| Ctrl-S | Save |
| Ctrl-R | Run the text. After an error, the cursor is where it happened |
| Ctrl-W | Switch between the editor and the Forth window |
| Arrows, Home, End, Page Up, Page Down | Move |

The editor keeps its text when its window is closed. `discard` goes
back to what is in the file, and `edit-as name` continues under another name. If
the file changes elsewhere while you edit it, the editor does not overwrite it.

### Words in assembly

Between `code name` and `end-code` you write x86-64 instructions instead of
Forth, with the syntax of NASM. The new word works like any other:

```
code sum-to ( n -- sum )
  dpop rcx              ; take n from the stack of Forth
  xor eax, eax
.next:                  ; labels start with a dot
  add rax, rcx
  dec rcx
  jnz .next
  dpush rax             ; leave the result
  ret
end-code
100 sum-to .                         prints 5050
```

- `rbp` points to the top of the Forth stack, which grows down in steps of 8
  bytes. `dpop` and `dpush` move a 64-bit register from and to it. You can also
  use `[rbp]`, `[rbp+8]` and so on.
- End with `ret`, with `rsp` as it was. All other registers are free to use.
- The names of constants and `value`s stand for their value at that moment, and
  those of variables for their address: `inc qword [count]`. `call` and `jmp`
  accept labels, and any word that works at the prompt: `call dup`, `call .`, or
  one that you wrote in Forth or assembly. `call execute` runs the word whose
  address (from `'`) is on the stack. A call can change all registers except
  `rbp` and `rsp`, so `push` what you still need. Constants and variables are not
  called; their value or address is used. Longer names that start with a dot,
  such as `.s`, are taken for labels; call them from a Forth word instead.
- `db`, `dw`, `dd` and `dq` put data in the code. It is read-only. Get its
  address with `lea rax, [.name]`.
- Several instructions can share a line. `;` and `\` start a comment.

Most instructions for whole numbers and the system are there, but none for
floating point, SSE or AVX: the kernel does not save those registers. A bad
memory access or a division by zero is reported as in Forth, and Ctrl-C stops
the code, unless it has turned interrupts off with `cli`.

`see name` shows the instructions, and `' name code-of dump` only the bytes. The
assembler is `src/forth/asm.fs`.

### Looking at words

`see name` shows how a word is defined, whether it is yours or part of the
system. A word in Forth appears as Forth:

```
see abs
: abs dup 0< if negate then ;
```

A word in assembly appears as instructions, with the bytes of each one:

```
see dup
code dup
  mov rax, [rbp]                  ; 488b4500
  dpush rax                       ; 488d6df848894500
  ret                             ; c3
end-code
```

For constants, variables and words made with `does>`, it shows the value, or
where the data is and the code that runs. A few words are written in C, and `see`
only says so.

The text is worked out from the compiled word, so it can differ from what was
typed:

- Comments and the names of labels are gone. Characters appear as numbers, and
  so do most constants in assembly.
- Some instructions have two names: `jz` appears as `je`. Data between
  instructions appears as instructions too, or as `db`.
- An unusual mix of jumps may appear with other words that do the same.

`see-word ( xt -- )` leaves the text in `see-text ( -- text length )` instead of
printing it. All of this is in `src/forth/see.fs`.

### Hardware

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
| `uptime ( -- ms )`, `ms ( n -- )` | Time since boot, and waiting |
| `disk-read`, `disk-write ( address bytes sector -- )`, `disk-size ( -- sectors )` | The disk, below the level of files. Overwriting sectors 0 to 16 loses all files |
| `shutdown`, `reboot` | Turn off or restart the computer. If something is not saved, you have to repeat the command |

The built-in words are assembly too, in `src/forth/words.asm`, together with the
inner interpreter that runs definitions. `src/forth/forth.c` has the outer
interpreter, which reads text, and a few words such as `:` and `catch`. The rest
of the language, including `if` and `do`, is written in Forth in
`src/forth/core.fs`, which runs at every start. Words you add there become part
of the OS.

## Graphics

The OS starts with a desktop that has Forth in a window. Up and Down recall
earlier lines, and the wheel, the scroll bar, Page Up and Page Down scroll. If you
close the window, a button at the top left brings it back. An error in a window
closes that window and nothing else.

`console` leaves the desktop for a text prompt on the whole screen, and `gui`
returns to it. The prompt also takes over by itself, on the serial port, if there
is no usable display. Messages from starting up are at the top of the Forth
window. If the kernel crashes, the report fills the screen.

Type `ui-demo` for an example of what the words in `src/forth/ui.fs` can do. If
the mouse does not move the pointer, click in the QEMU window first; Ctrl-Alt-G
releases the mouse again.

An interface is a word that draws everything, which `run-ui` calls whenever
something changes. `button` draws a button and returns whether it was just
clicked:

```
variable count
300 200 400 200 window: main
: counter
  s" Counter" main window
  count @ n>text 20 20 label
  s" Add" 20 60 120 40 button if 1 count +! then ;
' counter run-ui
```

This takes up the whole screen until you close it with Esc or the x in its title.
With `' counter open-window` it gets a window on the desktop instead. Lines in the
Forth window can be up to 200
characters long; definitions can span several.

| Widgets | |
|---|---|
| `window: ( x y width height "name" -- )` | Create a window |
| `window ( text length window -- )` | Draw it; what follows is placed inside it |
| `label ( text length x y -- )` | Text |
| `button ( text length x y width height -- clicked? )` | |
| `checkbox ( text length variable x y -- )` | Switches a variable on and off |
| `slider ( variable max x y width -- )` | Sets a variable from 0 to max |
| `field: ( size "name" -- )` | Create a text field |
| `text-field ( field x y width -- entered? )` | Draw and edit it; true when Enter is pressed |
| `field-text ( field -- text length )`, `clear-field` | What was typed |
| `scrollbar ( variable lines visible x y height -- )` | For lists; sets the number of lines above the visible ones |
| `progress ( n max x y width -- )` | A bar |
| `ui-key`, `close-ui` | The key just typed, or 0; and closing from a program |

| Drawing | |
|---|---|
| `pixel ( colour x y -- )` | |
| `line ( colour x1 y1 x2 y2 -- )` | |
| `box`, `frame ( colour x y width height -- )` | Filled, and only the outline |
| `draw-text ( text length colour x y -- )` | Characters are 16 pixels square |
| `n>text ( n -- text length )` | A number as text, until the next `n>text` |
| `mouse ( -- x y buttons )` | |
| `page` | Clear the screen |

The drawing words take screen coordinates; inside a window, add `origin-x` and
`origin-y`. They draw straight to the screen, except in `run-ui` or after
`true canvas`, when `show` makes the result visible.

## Source layout

| Folder | Contents |
|---|---|
| `src/boot/` | The UEFI loader, and `kernel_main`, which starts everything else |
| `src/cpu/` | Segments, exceptions and interrupt entry, port access |
| `src/platform/` | How the computer is put together: ACPI, interrupt controllers and timer, PCI |
| `src/memory/` | Page allocator, page tables, `memcpy` and similar |
| `src/drivers/` | Disk, keyboard, mouse, serial port, and the input queue |
| `src/display/` | Text console, font, drawing, and the record of printed text |
| `src/forth/` | The Forth interpreter, and what is written in Forth: files, widgets, desktop, editor |
| `doc/` | Documentation as HTML |
| `tests/` | What `make test` types into the OS |
| `tools/` | Scripts for creating the disk, running the tests and making the documentation |

The build picks up new `.c` and `.asm` files in these folders by itself. A new
`.fs` file also has to be listed in `src/forth/core.asm`. Includes start from
`src/`, as in `#include "memory/paging.h"`.

## How it boots

The loader and the kernel are one EFI program.

1. The firmware loads `BOOTX64.EFI` and calls `efi_main` in `src/boot/boot.c`.
2. `efi_main` fixes up its own pointers for the address it was loaded at, finds
   the framebuffer, fetches the memory map, and exits boot services. From here
   on the firmware no longer runs anything for us.
3. `enter_kernel` in `src/cpu/entry.asm` switches to our own stack and calls
   `kernel_main` in `src/boot/kernel.c`.
4. The kernel starts the console, installs its own segment and interrupt tables
   (`src/cpu/cpu.c`), sets up the page allocator (`src/memory/memory.c`), and
   switches to its own page tables (`src/memory/paging.c`).
5. It starts the timer and input drivers, and then Forth (`src/forth/forth.c`),
   which runs the file `startup`, if there is one, and shows the desktop.

GNU ld is not used to write EFI files directly. The build links a
position-independent ELF file laid out by `linker.ld`, and `objcopy` converts
it. `build/kernel.elf` keeps the debug symbols.

## Memory

`pages_alloc` and `pages_free` hand out physical memory in 4 KiB pages, tracked
by a bitmap with one bit per page. The bitmap is built from the firmware's
memory map. The first MiB is never handed out.

RAM and the framebuffer are mapped at their physical addresses, using 2 MiB
pages where possible. Kernel code is read-only and nothing else is executable,
except words written in assembly.
Page 0 is unmapped to catch NULL pointers, and so is the page below the kernel
stack to catch overflows. Interrupts and exceptions use stacks of their own, so
that they work even when that one is full.

Words in assembly go in an area that is made writable only while `end-code`
copies them there, and cannot run during that time.

The firmware's own page tables are in memory it used while booting. Once ours
are active, `memory_reclaim` gives that memory to the allocator.

## Interrupts

`src/platform/acpi.c` finds the tables in which the firmware describes the
hardware. `src/platform/apic.c` uses them to set up the interrupt controllers
and a timer that ticks every millisecond. Drivers call `irq_connect` to receive
a device's interrupts, and `map_device` to reach its registers.

Characters typed on the keyboard (`src/drivers/keyboard.c`) and received on the
serial port (`src/drivers/serial.c`) go into one queue (`src/drivers/input.c`).
`src/drivers/ps2.c` serves both the keyboard and the mouse.

## Disk

`src/drivers/disk.c` drives SATA disks through an AHCI controller, which
`src/platform/pci.c` finds. It only uses a disk that starts with the signature
that `tools/make-disk.sh` writes, so other disks in a computer are safe. The
file system is in `src/forth/files.fs`: a directory of up to 128 files, each in
consecutive sectors and with a checksum. Saving writes the new version next to
the old one and then switches over, so a crash in between does not lose the
file.

## Current limits

- The editor holds one file of up to 128 KiB, and cannot select, copy or undo.
- The host cannot read the files in `disk.img`, because the format is our own.
- NVMe and USB disks are not supported.
- Forth has full access to the machine. Reading or writing the wrong address can
  still crash the kernel, if that address is one the kernel uses.
- Only PS/2 keyboards, with a US layout, and PS/2 mice work. There is no USB
  support.
- The desktop waits while a command runs, and shows its output when it is done.
  Commands that wait for a key do not show anything while they do.
- The display must use a 32-bit RGB or BGR framebuffer. Otherwise output goes to
  serial only.
