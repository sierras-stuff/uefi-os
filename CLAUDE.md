# uefi-os

A small x86-64 UEFI OS in C, NASM and Forth. One EFI program is loader and kernel.
It boots to a graphical desktop with a Forth system, which is the command line and
the programming language. Details: `doc/*.html`, starting with `doc/index.html`.

## Style

- No Comma splices
- Professional language in comments and docs
- Avoid use of phrasing like "not x, not y, but z"
- No personal language such as "we", "you" and "I" in comments, docs and program output
- Docs describe the OS. They do not advertise it
- In docs and program output, use the name of a thing rather than "it", unless the same sentence or dialog has already mentioned the name
- No unnecessary bulleted lists. A list is for steps, or for items that a reader looks up one by one

## Commands

- `make`: OS and docs. `make run`: QEMU window. `make doc`: only the docs.
- `make stick`: `build/stick.img` for a real computer, with a data partition. `tools/update-stick.sh /dev/NAME` updates such a stick and keeps its files. Only the user runs this.
- `make release`: a packed image and a ZIP file for updates, which `.github/workflows/stick.yml` puts into the release `current` after each push.
- `make site`: the web site in `build/site`, as GitHub publishes it. `tools/make-site.py` adds the elements for link previews, with the first paragraph of each page as the description.
- `make learn`: types the examples of `learn/` and `doc/words/` into the OS. `make learn LESSONS="numbers words/stack"` runs only these. `make test` includes it.
- `make test`: checks the docs, boots without a window and types the files of `tests/`
  over serial. `make test TESTS="files editor"` runs only these. `ACCEL=tcg`,
  `MEMORY=6G` and `PROCESSORS=1` change the machine, which has 4 processors otherwise.
  `IOMMU=amd` has the IOMMU of AMD computers, and `IOMMU=` none.
- Check that `make` succeeded before trusting a test: a failed build leaves the old kernel.

## Rules

- This folder is its own git repository, like every folder in `Learning/Claude`.
- Commit each finished, tested step without asking. Do not push.
- Update `doc/` in the same commit as the code, and this file, too. `make` finds broken links, source files
  no page mentions, and words of `src/kernel/forth/words/`, `first.fs` and `core.fs` missing from `doc/words.html`.
  A word for users needs an entry with examples on the page of its subject in `doc/words/`, and a link to it in `doc/words.html`. `help` and the help window (`applications/help/help`) show these entries, which begin with a sentence that makes sense in a list. A `pre` element there that is not typed has the class `output`.
  It cannot tell whether the text is still true, so reread the pages on what changed.
- `data.img` holds the user's files on the data disk, `shared/` those of the shared folder, and `shared.old/` old versions of them. `disk.img` has files in a format that
  the OS no longer supports.
  Never delete or overwrite these; tests use their own.
- Comments and docs: short, plain English that says why.

- `learn/` has lessons for readers without experience. `doc/` describes, and `learn/` teaches with examples to try. After a change to what a lesson
  shows, correct the lesson in the same commit. How examples are marked is in `doc/tests.html`. Output in `<var>` is not compared, so check it in `build/learn.log`.

## Layout

- The folder in `src/` says where code runs: `kernel/` in kernel mode, `user/` in a process, `common/` in both, each with its own
  variables. Words of `user/` and `common/` cannot reach the memory of the kernel. A file in `user/` may end with
  the words that start its process, which run in the kernel.
- `src/kernel`: `boot` loader and `kernel_main`; `cpu` interrupts and faults; `platform` ACPI, APIC; `memory`; `display` console
  and font; `forth` the C and assembly parts of Forth, with the built-in words in `words/`; `drivers`; `graphics` the kernel's canvas and the pictures of windows; `system` tasks, processes, servers and disks; `files`;
  `ui` windows of processes; `gui` the kernel's part of the desktop, and its services for applications and for the desktop.
- `src/common`: `language`, `system` (talking to servers, description files), `graphics` (drawing), `net`, `files`, `ui`. `src/user`: `net`, `files`, `desktop`, which is the desktop itself, `ui` (what processes with windows need: widgets, drawing windows, menus and the list of files), `system` (loading programs) and `drivers` (registers, partitions, and what drivers share with other servers).
  What only processes use goes in `user/`, and `common/` is for what the kernel or the prompt needs as well.
- `applications/` has a folder for each category, such as `files` or `internet`, and in it one for each application, with its program and `.app` file. New applications go there. Only the line `category:` decides in which submenu of the menu Applications it is, so the folder has to agree with it. That line of a `.driver` file says where `drivers` lists it. Use one that exists if it fits. System has a menu of its own. Some have windows, and others are commands without one, such as `download`, `dig`, `see`, `help` and `files`. Each of these runs in a new process, which takes about 5 milliseconds.
  A command that only prints something is such an application, and not a word of `src/`.
  `drivers/` has a folder for each driver, with its program and a `.driver` file that says which hardware it is for (`doc/servers.html#driver-files`). New drivers go there.
  Code that several applications or drivers need goes in a library in `libraries/`, with a `.lib` file, which they name with `uses:`. `src/` must not depend on any application, driver or library, except for the assembler:
  what the system needs itself is generic and stays in `src/`.
  Split a file when it has several topics, not because it is long.
- New `.c` files, and `.asm` files directly in a folder, are built
  automatically. A new file in `words/` goes in `words.asm`, and a new `.fs` file in
  the `main.fs` of its folder, which sets the wordlists and includes the other files. `load.fs` includes each `main.fs`,
  except that `common/language/main.fs` includes that of the library `assembler` and `kernel/system/main.fs` that of `kernel/drivers` and `user/system/programs.fs`, between their own files.
- Only the `.fs` files in `core.asm` are in the kernel. The loader reads the others into memory with the firmware (`boot/files.c`), from the folder `forth` of
  the disk it started from, `build/boot.img`, where `make` puts them. `kernel/files/boot.fs` loads them. Its files cannot use words that come later, such as `ms` and `key`.
- Includes start from `src/kernel/`: `"memory/paging.h"`.

## Constraints

- Kernel C is freestanding, without SSE or red zone, and `-Werror`.
- Memory is mapped at its physical address and is never both writable and executable.
- Forth registers: `rbp` data stack, `r12` return stack, `rbx` next cell, `r15` named values. In
  `src/kernel/forth/words/`, use `CODE` for words, `INNER` if they use `rbx`, `r12` or `r15`, and `CWORD`
  for words in C.
- Name the values of a definition with `{ a b | c -- d }` when it would need more than a little `swap` and `over`:
  that is faster, too. `exit` then needs no `unloop`, and `alone` has to come first (`locals.c`).
- Describe data with `structure`, `table:` and `enum:` (`core.fs`), and count offsets by hand only where C or a
  device decides them. Network messages are written with the `put-` words of `user/net/messages.fs`.
  Names that lead to values or words are lists (`names:`, `common/language/names.fs`), as for HTML tags. Menus are lists of `items:`.
- Numbers of things have no fixed limit, unless hardware, a protocol or a format on a disk sets it. A `table:` grows with `need-entry` and `another-entry`, without moving its entries,
  and `memory:` with `need-memory`, which moves (`common/language/tables.fs`). A counted table adds with `count ['] nth-x need-entry`, and a search for a free entry goes through `['] nth-x room-of`, then `another-entry`.
  Processes get a copy of the blocks, unless `stays-in-kernel` follows the definition. Lengths of names, messages and buffers for what arrives may be limited.
- A word for a function in C is one line, `1 procedure: emit console_put`, in `common/language/functions.fs`, or in `first.fs`
  if the kernel's own files need it. The function has to be on an `EXTERN` line in `words/macros.asm`. Use `c-word:`
  for C that works with the stacks itself. Assembly goes in `common/language/code-words.fs`, with `inner` if it uses `rbx`, `r12`
  or `r15`, and in `words/` only what is needed before the assembler.
- The registers of Forth are not saved in the task during a function called with `procedure:` or `function:`, so such a function must not `push`, `pop` or run a word. That needs `c-word:`.
- The assembler is the library `libraries/assembler`, which the system loads for its own machine code. Programs with `code` say `uses: assembler`. Its line `words: asm-words` keeps a process that has
  this list from loading it again, so it is loaded only after `forget asm-words`. Any other library that the system would load itself needs such a line, too.
- The assembler only knows the final address of the code in `end-code` (`code-room`), so distances to fixed addresses are `fixup` entries, like labels.
- `first.fs` is the first file, and defines even comments, `if` and `constant`: a line there can only use what is above it.
- Words do not check the stack: unmapped pages around it cause a fault that is
  reported. So a word must read even an item that it only drops.
- `struct word`, `struct wordlist` and `struct task` in `internal.h` must match the
  offsets in `words/macros.asm`, `first.fs`, `common/language/wordlists.fs` and `kernel/system/tasks.fs`.
- New code goes in user mode if at all possible: in a server, a process or an application. The kernel has only what needs its rights, such as interrupts and page tables,
  and no second version of a driver for the case that the server fails. The system may crash then.
- New code goes in Forth if it can. C is for what runs before Forth, in interrupts and
  faults. What handles every pixel is machine code, in Forth files. Forth that must not stop halfway begins
  with `undisturbed`.
- Processes (`doc/processes.html`) run words in user mode, on a copy of the dictionary and of the
  kernel's variables. A word that needs the real ones must be a `service`, and one that takes an
  address needs `service-by` with `borrow` or `lend`. The kernel never uses an address of a process.
- A driver is a server in user mode (`kernel/system/servers.fs`, `doc/servers.html`). `kernel/system/drivers.fs` makes a server for each device that fits a `.driver` file,
  whose lines also say what the driver may use (`driver-files.fs`). Its process loads the program (`run-driver`), so the kernel has none of its words. The kernel knows drivers only by their jobs (`driver-jobs`), such as
  `clock-driver` and `graphics-driver`, which are 0 without a driver. A part of the kernel that offers a job or a right adds it to these lists.
  Other servers are defined with `server:` and lines such as `uses-disks`. Others call `ask-server`. A service must not wait. It says `not-yet`, before it has changed anything, and runs again later.
  While a word of the kernel waits for a server, only servers go on, not services for other processes (`help-servers`).
  A server gets no time during an endless loop in machine code. That is acceptable, and Ctrl-C from the keyboard
  does not have to work then. Only the serial port has a word of the kernel, named with `collects`, that runs in the interrupt and looks for Ctrl-C. `watch-server` starts a driver again after errors.
- Jobs (`meanwhile`, `kernel/gui/jobs.fs`) run a line in a process while the prompt goes on. Commands of applications without a window also work in processes, by the service `ask-for-command`, which starts another process
  for the command (`process-command`). `memory:` inside the entries of a table is not copied to processes, so these need a service such as `kind-of`.
- `kernel/system/usage.fs` lists the time and memory of all processes for the Task Manager (`applications/system/task-manager`). A part of the kernel that starts processes of a new kind gives them names with `names-processes`.
- Several processes can run at once (`kernel/system/schedule.fs`). Other processors only run them until an interrupt, and all else about them
  happens on the first one, in `schedule`. A word that waits for a process has to call `schedule-here`. Only services marked with `for-any-processor` are done by the processor that
  calls them (`doc/processes.html#any-processor`). They read numbers that can change at any moment, and must not use `caller`, wait, cause an error or change anything. What says that something else is ready has to be written last.
  Requests to servers do not need the first processor either (`kernel/system/direct.fs`, `doc/servers.html#direct`): `done-there-by` names a word for a service that other processors run, which returns 0 to leave the work to the first one.
  States of messages, and taking over a process that waits, need `take-lock`, with `alone` before it on the first processor. Nothing may wait or cause an error while it is held.
- The editor is an application whose windows each have a process. In `tests/applications/editor.fs`, `at-editor` runs a text in the last one, and the words that the tests have
  included into the kernel (`tests/tester.fs`) have other variables.
- The editor shows rows, of which a long line has several (`make-rows`, `applications/files/editor/text.fs`). `ed-top`, scrolling and the arrows count rows, and only the numbers at the left and `cursor-line` count lines. Code that changes the text without `put-text` or `take-text` sets `rows-for` to 0.
  The Forth window (`row-fits` in `output.fs`) and the console of the kernel (`wrap` in `console.c`) keep words whole as well.
- A window that the mouse can resize calls `resizable` before `window` in each frame, and then counts its rows and columns from `window-width` and `window-height` (`fit-editor`), which are values and never constants.
  A double click on the title maximises it, and `window-normal` has the values to return to. Nothing may be drawn with the old size. Kernel tests share these values with later ones, so they set the size back.
- The process of an application remembers the place of the window that it draws first (`user/ui/places.fs`), in `windows.txt` on the main disk. So a word that prepares a window has no effect on its place if there is a line for it.
  A test that drags a window of an application has to delete this file.
- Windows (`kernel/ui/hosts.fs`) are drawn in processes on any processor, and may be late.
  They must not wait: for the network, they use `try-address`, `try-open` and `connected?`, and ask for the next frame with `frame-soon`.
  A value that such a window changes has to be in `shared-values`. In a frame made by hand in a test, call `begin-hosts` first.
- The kernel compares addresses, such as that of a window or `focus`. What processes load themselves has different addresses in each of them, but words of the kernel's dictionary have the same.
- A process starts with the kernel's values of all variables, which tests may have changed, and without the kernel's pages. The word that
  prepares an application has to allocate memory and set what matters (`fx-init`, `begin-web`). Tests do this with `open-prepared`.
- Every window has a process, also that of `open-window`. Variables of a program are only the same in the window and at the prompt if `shared` follows
  their definition (`kernel/ui/shared.fs`). Tests of windows read others with `get-value`, and set `frame-patience-ms` so that no window is late.
- Applications are not in `load.fs`. Each has an application file (`applications/system/clock/clock.app`, `doc/using.html#app-files`), which names files as they are in the folder `forth` of the disk, and its process loads the program (`user/ui/app-files.fs`). The kernel has none of these words,
  so it cannot use their addresses. The process only has the words of the system, without those that the user has defined (`only-noted-words`). Tests that look inside an application or a driver `include` it into the kernel first, after its libraries. The process of a driver then still has its own copy of these words, unless the test sets `server-main` to a word of the kernel. `kernel/gui/app-windows.fs` has the windows, and `app-files.fs` the commands that the files declare.
- The Forth window is an application, too (`applications/programming/forth`). The system finds it by the line `job: prompt` (`show-forth`, `kernel/gui/commands.fs`), and keeps the output, the lines and the completers.
  The kernel keeps the output in pieces of 64 characters and knows nothing about the width of the window, which has a copy and breaks it into rows (`applications/programming/forth/output.fs`). What has to stay with a text uses a `spot`, with the number of the piece, and never a row.
  Words that print lists use `output-width`.
  Keys reach a window with each frame, and wait while the window with the focus is late (`keys-wait?`), or while nothing has the focus and a command runs (`must-wait?`). Whoever sets `focus` for a window of a process calls `gives-focus`.
- The clipboard belongs to the kernel. Words that also run in processes use `clip!`, `clip-size` and `clip@`, which are services there, and never `clipboard` or `clip-length`.
- The library `documents` has what applications with a file have in common: its name, unsaved changes, saving, and the questions about them. The editor and the hex editor (`applications/files/hex`) say with
  `document-kind` how it gets their contents. Its words begin with `doc-`. `tests/tester.fs` includes it into the kernel, together with the editor.
- The library `selection` selects and copies text with the mouse in windows whose text cannot be changed: the Forth window, Web and Help. A window with rows calls `selects-rows` when it starts and `select-nothing` before it makes other rows. A click only counts if nothing is `selected?`.
- The library `images` decodes PNG, JPEG, GIF, BMP and ICO (`doc/images.html`) with the libraries `deflate` and `binary`. The last one is for any file that cannot be trusted: read numbers with `small32`, `large16` and so on, which check the
  place, get memory with `work`, and give up with `refuse`, which prints nothing. Put other things that are generally useful in libraries of their own, too. A GIF moves with `moving-image` and `move-on` (`moving.fs`), and a window then asks for its next frame with `frame-in`. `tests/data/images/` comes from `tools/testing/make-test-images.py`, which needs Pillow. `make test` does not.
- The libraries `crypto`, `certificates` and `tls` (`doc/encryption.html`) are for TLS 1.3. Applications use `tls`, which checks with `certificates` who the server is. Nothing may go around that check. Web and `download` use `tls` through the library `http`, which ends an answer when its announced length is there and refuses to be led from `https` to `http`. Tests of both include all these libraries, and call `use-authorities` with the authority of the tests (`tests/applications/web.fs`). Messages that Web shows have at most 64 characters. Results are compared with the examples of the standards in `tests/libraries/crypto.fs`. Code there must not jump or read a table depending on a secret. That does not hold for signatures, as only public numbers are needed to check them. Never compare binary data with `text=`, which ignores capitals, but with `same-bytes?` or `same-data?`. QEMU needs `-cpu qemu64,+rdrand` for `random-bytes`.
  `resources/authorities/authorities.der` is Mozilla's list of trusted authorities, made by `tools/resources/make-authorities.py`. After a new list, correct the number and the month in `doc/encryption.html` and the number in `tests/libraries/certificates.fs`.
  The files in `tests/data/certificates/` come from `tools/testing/make-test-certificates.py`, which needs the Python library `cryptography`. `make test` does not. After running it, compare the numbers in `tests/libraries/signatures.fs` and `tests/libraries/certificates.fs`.
- The page viewer (`applications/internet/web`) also shows pages on disks (`disk-pages.fs`). `make` copies `doc/`, `learn/` and the pages with source code to the disk that the OS starts from (`tools/make-docs.py --pages`), and the applications
  Documentation and Lessons open them. So HTML there has to work without style sheets: `page.fs` knows the tags and some classes, `tables.fs` the tables, and `examples.fs` makes examples clickable, but only on the disk of the system. Images have to be PNG, JPEG, GIF, BMP or ICO.
  `tests/applications/documentation.fs` opens every page and checks every link.
- The line `kinds:` of an application file lists the endings of the files that it is for. The explorer asks with `application-for`, so it does not know Photos (`applications/graphics/photos`).
- The picture behind the windows (`doc/desktop.html#background`): `kernel/gui/background.fs` has its name and pixels, and runs the application with `job: background` (`applications/graphics/background`) as a command if they are missing or have another
  size than the screen. The process of the desktop has a copy (`user/desktop/background.fs`). The pictures in `resources/backgrounds/` come from `tools/resources/make-backgrounds.py FOLDER NAME...` (`doc/backgrounds.html`), which needs NumPy, Pillow, pycairo and rsvg-convert. `make` copies them to the folder `backgrounds` of the disk
  that the OS starts from, whose label can be anything. So never write its name in code: `s" doc/index.html" on-system` gives the whole name (`common/files/volumes.fs`). The loader notes the first sector of the volume that the firmware started from, and the server for files looks for it (`system-mark`).
- Yuefi is the mascot (`doc/yuefi.html`, `doc/images/yuefi.svg`). After a change to the SVG, make `yuefi.png` again: `rsvg-convert -w 400 -h 560`. She is drawn for all ages.
  `tools/resources/make-lesson-pictures.py learn/images [NAME...]` draws her in the lessons, and with `doc/images` on the pages of `doc/`, with parts of the same SVG, so run both again, too. It needs Pillow and rsvg-convert. Each picture is a function, and shows the same numbers and names as the text of its page, so change both together.
- What an application needs from the desktop, such as an answer of the user (`ask-user`) or a command, is a service of `kernel/gui/services.fs`. Its process cannot wait,
  so it gives a word that runs when the answer is there.
- The desktop itself (`user/desktop`) is a process with the order of the windows, the menu bar and the dialogs. It only uses words that `kernel/gui` exports, and nothing else uses its words.
  It repeats `run-frames` (`user/ui/frames.fs`), as that of `run-ui` does, and waits for input with the service `next-input` (`kernel/ui/frames.fs`).
  `kernel/gui/desktop-process.fs` makes the exported words services, which begin with `check-desktop`. One that starts processes or calls `schedule`
  goes through `in-frame`, so that the task of the desktop does the work (`desktop-turn`). That task is not `alone` during a frame, so commands go on. What the desktop or a window learns with two services can
  change between them, so it has to come in one answer. A command that removes what a frame uses, such as a window, goes through `between-frames`. A value that both sides change during a frame has to be named with `comes-back` (`kernel/ui/frames.fs`).
  The kernel leaves numbered requests and questions that the desktop looks at in each frame (`show-window`, `open-question`). It knows windows by numbers. A new process gets everything that it needs from the kernel.
  Tests can run `draw-desktop` in the kernel (`tests/desktop/order.fs`), or one frame in the process by hand (`frame-in-process`, `tests/desktop/desktop-process.fs`). `console` ends the process.
- The list of files (`user/ui/file-list.fs`) is used by the dialogs in the process of the desktop and by the explorer in its own. In tests that run both in the kernel, they
  share the variables, so words of the explorer change the list of the dialogs.
- `shutdown` sends each process `stop-signal`. A process with work to save says with `on-signal` what to do, and asks
  the user with `ask-user`, as it cannot wait. Kernel words use `ask`. Tests answer at the text prompt: `1name`.
- The dictionary, C and the drivers belong to the first processor, because nothing has locks. The others
  (`kernel/drivers/processors.fs`) run processes, tasks, and words that need none of these (`run-on`). A word in assembly that does need them says `first-only`. The assembler adds this flag itself for instructions such as `cli`, `hlt` and `in` (`processor-instructions`).
  Those for C functions have that flag already, and `any-processor` removes it. C for the others (`cpu/processors.c`) must not use
  what the first one changes.
- The driver of the screen is a server (`drivers/graphics/graphics.fs`), and shares a canvas and a list with whoever draws whole frames (`common/graphics/canvas.fs`): the process of the
  desktop or of `run-ui` (`user/ui/canvas.fs`), and the kernel for commands that use `canvas` and `show` (`kernel/graphics/canvas.fs`). Only the kernel and `drawing-process` may draw (`may-draw?`). `box` and `draw-text`
  only add to the list (`common/graphics/drawing.fs`). `show` asks the driver to draw it, with helpers, so the machine code for that can only use registers and the rows it has taken.
  The kernel leaves the picture of one window at a time, and the desktop puts it on its canvas (`add-window-picture`), also in tests after `show-host`.
  The kernel copies the pixels of images.
  Without a canvas, each command is a message, about 35 microseconds. `draw-together` sends many at once.
- `screen-width` and `screen-height` count enlarged pixels, `screen-stride` and `screen` real ones (`screen-scale`, `boot/screen.c`). Only what writes to
  the framebuffer may know the difference: `drivers/graphics/graphics.fs`, `console.c`, and tests with `at`.
- `set-scale` (`kernel/ui/scale.fs`) changes these values while the OS runs, even in the middle of a frame. Machine code reads them from `area`, and windows of processes get
  them with `shared-values`. `settings.txt` is on the disk of the system, as only the loader can change the resolution (`boot/settings.c`). `read-settings` takes the others from it. A setting with a few choices is one line with `option:` (`kernel/ui/options.fs`), which gives it a line in that file, `choose` and a drop-down list (`option-list`).
  Colours of windows change with the theme, so an application mixes its own from them while it draws (`mix-colours`), and never has them as constants. The offsets of `struct framebuffer` are also in
  `functions.fs`, `common/graphics/drawing.fs` and `kernel/ui/settings.fs`.
- What the CPU uses during interrupts goes in `.data.cpu` or `.bss.cpu`, which user mode page tables have.
- Tasks that only calculate visit other processors (`task.c`, `doc/forth.html#visits`): at the end of a turn in a word of the user, never in one of the system, and until a word with the flag `first-only` comes. `catch` (`words/errors.asm`) and the variables of a task work on every processor. In C, only `current_task()` is the right task there.
  So words of the user can run at the same time as any other word. Words that share variables need `alone`, also those that only read, as only definitions with `alone` exclude each other. `+!` is a single step for all processors.
  A word in C or assembly that uses the task, and any other that needs the first processor, must have the flag. C code is always back on the first processor after `execute`. `bring-tasks-home` is for words that look at the stacks of other tasks.
- State that belongs to one thread of work goes in `struct task`. Tasks switch between
  any two words of a definition, so assembly and C need no locks. Forth words that share
  variables begin with `alone`.
- Commands always run in the first task. The desktop has a task of its own, which waits for its process and
  gives the first task words to run (`job` in `kernel/gui/apps.fs`).
- A driver connects a word to an interrupt with `connect-irq` (`kernel/drivers/interrupts.fs`). It must be short and must not wait,
  change the dictionary, or cause errors. What it shares with other words has to be right at any moment, as they do not turn interrupts off.
- Touchpads on an I2C bus (`drivers/i2c-touchpad`, `doc/devices.html#touchpad`) are for the ThinkPad of the user, and QEMU has nothing like them. `tests/drivers/touchpad.fs` acts as the controller and the touchpad, by replacing words such as `read-register`.
  The command `touchpad` shows the notes of the driver, which are the only way to learn what happened there. The library `hid` reads report descriptors, and `touchpad` turns fingers into clicks and movements.
  The programs of the firmware (AML) are only searched, never run (`kernel/system/acpi-programs.fs`). A driver must not send anything to a bus that the firmware has named for something else.
- USB: each controller has a server (`drivers/usb`). It waits for its device with `pause-ms` or
  `use-next-event`, and has all rings, also those for keyboards and mice. The kernel only takes the controllers over from the firmware (`kernel/drivers/firmware.fs`) and permits their interrupts (`message-interrupts.fs`).
  `tools/testing/check-usb.py` tests it on many computers, also only some: names go before the `--`. Locals hide words of the same name, such as `drive`.
- The controller may look at memory as soon as a register has its address, so `device-may-use` comes first. Errors are printed even if they are caught, so a word that only looks for something returns a number.
- Network: the protocols are a server (`user/net`), which must not wait. A request that is not ready says `later`, before it has changed
  anything that matters, and `common/net/network.fs` sends it again. Find the card with `mac-for`, which may say `later`, before putting the
  frame together. Compare every length in a frame with what arrived.
- Files are the work of a server (`user/files`), and `common/files` has the words for them, in the kernel and in processes. Only the server
  reads FAT and partition tables. Others ask it with `volumes` and `volume-of` (`common/files/volumes.fs`). The server has copies of the list of disks, `data-drive` and
  `shared-drive`, and gets new ones only after `disk-changes` has changed, so a test that changes these has to stop the server. What the server remembers is right until `disk-changes` is another number.
- Names without a disk are on the data disk, or in the shared folder if there is none (`main-disk`). Tests that need folders say `shared:`.
- The data disk (`doc/data.html`, `user/files/data.fs`) has no folders. It can be a partition, which is a drive of its own (`user/drivers/partitions.fs`). Its catalog is a list of records that are never changed. A new record has
  to be the last thing that a change writes, and what the server has in memory changes after that.
  The Python code for it (`tools/data_disk.py`) shares nothing with the Forth words.
- The server can end in the middle of writing. So the order in `fat-write.fs` and `data.fs` has to be safe at any point, as for a power failure.
- A server that uses an address from a message has to check it with `shared-by-sender?`. Messages with numbers and a text are made by `ask-with`
  and read with `number` and `data-after` (`common/system/requests.fs`).
- The driver of the network card is a server, too (`drivers/virtio-net`). It shares the memory of the frames with the protocols, and both check what the other one writes there.
- PCI devices of servers (`uses-pci`, `kernel/system/devices.fs`) only reach memory from `device-pages`, if there is an IOMMU. `iommu.fs` has what Intel and AMD have in common,
  and `intel-iommu.fs` and `amd-iommu.fs` fill in the words of `unit-kind`. Test changes to it with `IOMMU=amd`, too.
- Disks are driven by servers (`drivers/sata`, `nvme`, `usb`, with the library `disk-driver` in common), one for each controller. Each finds its disks, and the kernel adds
  them to its list (`find-disks`), in the order of the lines `order:` in the driver files, so that the numbers stay the same. The kernel knows a disk by `drive-place`, which the driver chooses, and which has to be the same after it starts again.
  In a driver, the words for disks use a list with only its own disks. `common/system/disks.fs` sends commands to them, and the kernel checks each one (`kernel/system/disks.fs`).
  USB disks can come and go: the driver calls `new-disk` and `lose-disk`. A removed disk stays in the list with `drive-gone`, and comes back with the same number. Use `drive-size`, which is 0 then, or `gone?`,
  and never take `data-drive` or a number below `drives` as proof that the disk is there. FAT volumes keep their numbers, too (`keep-numbers`).
  A driver that is busy for seconds says so with `takes-time`. `tests/drivers/sata.fs`, `tests/drivers/nvme.fs` and `check-usb.py` test the drivers.
- A process that waits tries its service again in each `schedule`, which costs time. So a service sets `process-quiet` before `not-yet`, to a time or -1 for a message, and whoever has what it waits for calls `stir`.
  Interrupts and changes in memory also end this (`server-stirred?`). An idle server that uses `ms` is not woken, as nothing calls `schedule` for it. It needs a service that sets `server-wake`.
- The dictionary is a tree of wordlists (`struct wordlist`), and each task has a search order of those that are
  available. Each folder is a `part`: a list in `forth` for the words that others use, and in it `internals` for the
  rest. `main.fs` of a folder names the lists it uses, after `default-words`. Words for others go on the
  `export` lines at the end of a file. Only basic words go to `forth`, and those about wordlists to the outermost list
  (`only`), with `move-words`.
- C finds a word by name with `find_anywhere`, as `only` may have made its list unavailable.
- In `.fs` files a later definition hides an earlier one of the same name, also across
  files. Older words keep the old one.

## Tests

- `T{ code -> results }T`. `\ expect: ` needs an exact whole line of output. Every
  `error: ` line has to be announced with `\ expect: error: ...` or `\ expect some error`.
- One file per topic, each able to run alone. `tests/tester.fs` has what they share. A
  comment above each group says what it tests. All about it: `doc/tests.html`.
- A new file goes in the folder of its subject in `tests/`, in `ORDER` in `tools/testing/run-tests.py` and in the table of `doc/tests.html`.
- The variables of the network are in its process. Tests look at them with `there@`, and run words with `there`. These words have to be
  defined before `test-network`, and `normal-network` comes last (`tests/tester.fs`).
- `network`, `tcp`, `tls` and `web` tests talk to `tools/testing/test_network.py`, `test_tcp.py`, `test_tls.py` and `test_pages.py`, never to a real network.
- Keep typed lines under 200 characters.
- Before a commit, run `make test` once in one piece: files can disturb later ones, which runs of some of them do not show.
  A change that cannot affect the tests, such as to pictures, the text of pages or tools that they do not use, only needs the checks for what it touches: `make doc` for pages, and `make learn LESSONS="..."` for changed examples.
- After changes to timing, interrupts or the interpreter, also test with `ACCEL=tcg`
  and with `MEMORY=6G`. After changes to processors or processes, also test with `PROCESSORS=1`.
