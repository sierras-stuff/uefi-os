\ Words for functions and variables of the kernel. first.fs explains PROCEDURE: and the others,
\ and has those that are needed before the disk can be read.

\ Output, and the lines that were printed last
1 procedure: (show-cursor) console_show_cursor
1 procedure: (capture) console_capture
: show-cursor ( flag -- ) >bool (show-cursor) ;
: capture     ( flag -- ) >bool (capture) ;
0 procedure: page console_clear
0 procedure: erase-char console_erase    \ removes the last one
2 function: (transcript) transcript_line
: transcript  ( line -- text length ) 0 swap sp@ cell+ (transcript) swap ;
0 function: transcript-lines transcript_count  any-processor
0 function: transcript-newest transcript_newest  any-processor         \ the number of that line, which no other one gets
1 test: transcript-continues? transcript_continues  any-processor      \ line -- flag
64 constant transcript-width             \ see transcript.h
64 value output-width                    \ how long a line can be without being broken in the Forth window

\ The screen. See struct framebuffer in boot.h. Each pixel of the width and the height is SCREEN-SCALE by
\ SCREEN-SCALE pixels at SCREEN, and SCREEN-STRIDE counts the latter. SET-SCALE (kernel/ui/scale.fs) changes
\ the values.
kernel' display @
dup constant framebuffer
dup      @  constant screen
dup  8 + l@ value screen-width
dup 12 + l@ value screen-height
dup 16 + l@ constant screen-stride
    24 + l@ 1 max value screen-scale     \ 0 without a screen
1 procedure: set-console-scale console_set_scale        \ also clears the screen

kernel' in_desktop constant in-desktop

\ Tasks
c-word: start-task w_start_task
c-word: pause w_pause
c-word: stop-task w_stop_task
c-word: wait-turn w_wait_turn
c-word: check-stop w_check_stop
0 test: bring-tasks-home tasks_bring_home       \ from other processors; false if one does not come
kernel' processors_wanted constant processors-wanted     \ until when no task may leave
kernel' main_task constant first-task
kernel' key_task constant key-task
kernel' ui_task constant ui-task
kernel' input_takes_control_c constant takes-ctrl-c

\ Processes
kernel' call_handler constant call-handler
kernel' first_process constant first-process
c-word: new-process w_new_process
c-word: (end-process) w_end_process
c-word: new-helper w_new_helper
c-word: (start-helper) w_start_helper
c-word: (in-process) w_run_process
c-word: (start-in-process) w_start_process
c-word: (attend-process) w_attend_process
c-word: end-run w_end_run
c-word: finish-process w_finish_process
2 procedure: add-processor-tables process_add_tables     \ process tables --
1 function: run-slice process_run_slice  any-processor   \ process -- word | 0
4 test: give-process process_give  any-processor         \ process to from length -- flag
4 test: take-process process_take  any-processor         \ process from to length -- flag
2 test: has-tables? process_has_tables  any-processor    \ process tables -- flag
0 procedure: wake-first processors_wake_first  any-processor
c-word: copy-to-process w_copy_to_process
c-word: copy-from-process w_copy_from_process
c-word: copy-rows w_copy_rows
c-word: process-pages w_process_pages
c-word: own-pages w_own_pages             \ process -- n
c-word: free-process-pages w_free_process_pages
c-word: process-code w_process_code
c-word: write-code w_write_code
c-word: allow-ports w_allow_ports
c-word: allow-device w_allow_device
c-word: allow-screen w_allow_screen
c-word: (share-pages) w_share_pages
c-word: unshare-pages w_unshare_pages

\ Memory for machine code, and what FORGET needs
kernel' code_area @ constant code-area
$100000 constant code-area-size          \ CODE_AREA_PAGES in internal.h
c-word: code-room w_code_room            \ length -- address : where code of this length will be
1 procedure: free-code-pages free_code_pages             \ wordlist --
1 function: available nth_available                      \ n -- wordlist | 0
2 function: available-to available_to                    \ task n -- wordlist | 0
1 procedure: drop-wordlist drop_wordlist                 \ wordlist --
0 procedure: remember-line-order remember_line_order
0 function: pages-free pages_available

\ The program. An error changes these, too.
kernel' program_length constant program-length
kernel' program_finished constant program-finished

2 function: acpi-table acpi_find_table   \ name n -- table | 0
1 function: (connect-interrupt) connect_interrupt        \ irq -- vector, see kernel/drivers/interrupts.fs
0 function: this-cpu apic_id  any-processor

\ Other processors, see kernel/drivers/processors.fs
2 test: send-request apic_send           \ id request -- flag
0 function: prepare-processors processors_prepare        \ -- address | 0
0 procedure: finish-processors processors_finish
0 function: new-processor processor_new  \ -- memory | 0
1 procedure: reset-processor processor_reset             \ memory --
kernel' starting_processor constant starting-processor
3 test: (text>n) parse_number  any-processor
: text>n      ( text length -- n true | false )
  0 -rot  sp@ cell+ cell+ (text>n) dup 0= if nip then ;

export show-cursor capture erase-char transcript transcript-lines transcript-newest transcript-continues?
export transcript-width output-width screen screen-width screen-height screen-stride screen-scale in-desktop first-task key-task ui-task takes-ctrl-c
export bring-tasks-home processors-wanted
export start-task pause stop-task wait-turn check-stop new-process
export copy-to-process copy-from-process copy-rows process-pages own-pages free-process-pages process-code write-code
export call-handler first-process code-area code-area-size code-room
export free-code-pages available pages-free program-length program-finished acpi-table
forth-list move-words page text>n
