\ Words for functions and variables of the kernel. kernel.fs explains PROCEDURE: and the others,
\ and has those that are needed before the disk can be read.

\ Typed characters that no task has taken. keys.fs says for whom they are.
0 test: typed? input_ready
0 function: (take-typed) input_take
: take-typed  ( -- char ) (take-typed) 255 and ;         \ if there is one

\ Output, and the lines that were printed last
1 procedure: (show-cursor) console_show_cursor
1 procedure: (capture) console_capture
: show-cursor ( flag -- ) >bool (show-cursor) ;
: capture     ( flag -- ) >bool (capture) ;
0 procedure: page console_clear
0 procedure: erase-char console_erase    \ removes the last one
2 function: (transcript) transcript_line
: transcript  ( line -- text length ) 0 swap sp@ cell+ (transcript) swap ;
0 function: transcript-lines transcript_count
64 constant transcript-width             \ see transcript.h

\ The screen. See struct framebuffer in boot.h.
kernel' display @
dup      @  constant screen
dup  8 + l@ constant screen-width
dup 12 + l@ constant screen-height
    16 + l@ constant screen-stride

\ Drawing
0 test: canvas? graphics_canvas_in_use
1 test: (canvas) graphics_use_canvas
: canvas      ( flag -- )
  >bool (canvas) 0= abort" there is no screen, or no memory for a canvas" ;
5 procedure: box graphics_box            \ colour x y width height --
5 procedure: draw-text graphics_text     \ text length colour x y --
0 procedure: show graphics_show
: pixel       ( colour x y -- ) 1 1 box ;        \ colours are $rrggbb
kernel' in_desktop constant in-desktop

\ The mouse. The numbers have 32 bits, so x and y are in one cell.
1 procedure: (mouse) mouse_state
: mouse       ( -- x y buttons )
  0 0 sp@ (mouse)  dup $ffffffff and swap 32 rshift rot ;
0 function: mouse-wheel mouse_wheel

\ Tasks
c-word: start-task w_start_task
c-word: pause w_pause
c-word: stop-task w_stop_task
c-word: wait-turn w_wait_turn
c-word: check-stop w_check_stop
kernel' main_task constant first-task
kernel' key_task constant key-task
kernel' ui_task constant ui-task
kernel' input_takes_control_c constant takes-ctrl-c

\ Processes
kernel' call_handler constant call-handler
kernel' first_process constant first-process
c-word: new-process w_new_process
c-word: end-process w_end_process
c-word: run-process w_run_process
c-word: copy-to-process w_copy_to_process
c-word: copy-from-process w_copy_from_process
c-word: process-pages w_process_pages
c-word: free-process-pages w_free_process_pages

\ Memory for machine code, and what FORGET needs
kernel' code_area @ constant code-area
$100000 constant code-area-size          \ CODE_AREA_PAGES in internal.h
: code-origin ( -- address ) current-wordlist 24 + @ ;   \ where the next code will be
1 procedure: free-code-blocks free_code_blocks           \ wordlist --
2 procedure: replace-in-catch catch_replace_wordlist     \ old new --
0 function: pages-free pages_available

\ The program. An error changes these, too.
kernel' program_length constant program-length
kernel' program_finished constant program-finished

2 function: acpi-table acpi_find_table   \ name n -- table | 0
3 test: (text>n) parse_number
: text>n      ( text length -- n true | false )
  0 -rot  sp@ cell+ cell+ (text>n) dup 0= if nip then ;
0 procedure: (reboot) cpu_reset compile-only

public typed? take-typed show-cursor capture page erase-char transcript transcript-lines
public transcript-width screen screen-width screen-height screen-stride canvas? canvas box
public draw-text show pixel in-desktop mouse mouse-wheel first-task key-task ui-task takes-ctrl-c
public start-task pause stop-task wait-turn check-stop new-process end-process run-process
public copy-to-process copy-from-process process-pages free-process-pages
public call-handler first-process code-area code-area-size code-origin
public free-code-blocks replace-in-catch pages-free program-length program-finished acpi-table
public text>n (reboot)
