; What the other files in this folder are written with: the layout of the structs
; that C shares with them, the names of C functions, and the macros that define
; words.

; Must match internal.h. common/language/wordlists.fs, first.fs and others have the rest.
IMMEDIATE       equ 1
COMPILE_ONLY    equ 2
IS_CODE         equ 8
HAS_OPERAND     equ 64
FIRST_ONLY      equ 128         ; Other processors cannot run it.
WORD_CODE       equ 8           ; offsets in struct word
WORD_DOES       equ 16
WORD_FLAGS      equ 36
WORD_BODY       equ 40
TASK_SP         equ 0           ; offsets in struct task
TASK_RP         equ 8
TASK_IP         equ 16
TASK_ALONE      equ 96
TASK_UNDISTURBED equ 120
TASK_SOURCE     equ 32
TASK_CHANGES    equ 88
TASK_CATCHER    equ 152
TASK_ORDER      equ 344         ; the address of the lists, and how many there are

; Names of functions and variables, for KERNEL' in first.fs, and for SEE. Each has a link, the
; address, and the address and length of the name.
%define previous_name 0
%macro NAME 1
    %defstr %%text %1
    %strlen %%length %%text
[section .rodata]
%%string: db %%text
[section .data]
align 8
%%entry: dq previous_name, %1, %%string, %%length
    %xdefine previous_name %%entry
__?SECT?__
%endmacro
%macro EXTERN 1-*
  %rep %0
    extern %1
    NAME %1
    %rotate 1
  %endrep
%endmacro

section .text

; State of the interpreter (see internal.h)
EXTERN task, main_task, key_task, ui_task, display, boot_files, boot_sector
EXTERN call_handler, first_process, in_desktop, canvas_in_use, program_length, program_finished, code_area

; Functions in the C files of this folder
EXTERN input_interrupted, input_takes_control_c, interrupt_word, connect_interrupt
EXTERN attention, attend, turn_owed, claim_wordlist, fail, throw, allot, align_here, comma
EXTERN compile_word, enter_wordlist, next_wordlist, free_code_pages, drop_wordlist
EXTERN end_wordlist, nth_available, available_to, remember_line_order
EXTERN create, create_parsed, find, parse, parse_name, parse_word, parse_number
EXTERN print, throw_elsewhere, go_home

; Functions that are words (see C-WORD: in first.fs)
EXTERN w_error, w_throw, w_evaluate, w_locals, w_find_local, w_start_code, w_finish_code
EXTERN tasks_bring_home, processors_wanted
EXTERN w_start_task, w_pause, w_stop_task, w_wait_turn, w_check_stop
EXTERN w_new_process, w_end_process, w_run_process, w_start_process, w_attend_process
EXTERN w_new_helper, w_start_helper, w_copy_rows
EXTERN w_end_run, w_finish_process, process_add_tables, process_run_slice, process_give, process_take, process_has_tables, processors_wake_first, w_copy_to_process, w_copy_from_process
EXTERN idle_time, used_before, w_own_pages, w_process_pages, w_process_code, w_write_code, w_code_pages, w_more_pages, w_enter_wordlist, w_code_room, w_put_code, w_free_process_pages, w_allow_ports, w_allow_device, w_allow_screen, w_share_pages, w_unshare_pages

; Functions elsewhere in the kernel
EXTERN console_put, console_clear, console_capture, console_show_cursor, console_erase, console_set_scale
EXTERN transcript_line, transcript_count, transcript_continues, transcript_newest
EXTERN font_glyphs, serial_present, apic_id, apic_send
EXTERN processors_prepare, processors_finish, processor_new, processor_reset, starting_processor
EXTERN uptime_ms, pages_alloc, pages_free, pages_in_use, pages_available
EXTERN table_blocks, user_mode
EXTERN map_device, acpi_find_table, memmove

; ---- For the code of words

%macro dpop 1
    mov %1, [rbp]
    lea rbp, [rbp + 8]
%endmacro
%macro dpush 1
    lea rbp, [rbp - 8]
    mov [rbp], %1
%endmacro
%macro rpush 1
    lea r12, [r12 - 8]
    mov [r12], %1
%endmacro
%macro rpop 1
    mov %1, [r12]
    lea r12, [r12 + 8]
%endmacro

; Calls C with the stack aligned as it expects.
%macro ccall 1
    sub rsp, 8
    call %1
    add rsp, 8
%endmacro

; Turns the bool in al into a flag, 0 or -1.
%macro flag 0
    movzx eax, al
    neg rax
%endmacro

%macro FAIL 1
    lea rdi, [%%message]
    call fail                   ; does not return
[section .rodata]
%%message: db %1, 0
__?SECT?__
%endmacro

; ---- For defining words

%define previous 0

; HEADER name, label, flags, code, second field
%macro HEADER 5
    %strlen %%length %1
[section .rodata]
%%name: db %1
[section .data]
align 8
global word_%2:data hidden
word_%2:
    dq previous, %4, %5, %%name
    dd %%length, %3
    %xdefine previous word_%2
%endmacro

; CODE name, label[, flags] ... END_CODE defines a word.
%macro CODE 2-3 0
    HEADER %1, %2, %3 | IS_CODE, do_%2, end_%2 - do_%2
    %xdefine current %2
section .text
align 16
do_%2:
%endmacro
%macro END_CODE 0
end_%[current]:
%endmacro

; The same for a word that uses rbx or r12. Users' code may have changed those, so
; it cannot call such a word directly.
%macro INNER 2-3 0
    HEADER %1, %2, %3, do_%2, end_%2 - do_%2
    %xdefine current %2
section .text
align 16
do_%2:
%endmacro

; CWORD name, function[, flags] defines a word that is written in C, like C-WORD: in first.fs,
; for the few that are needed before it, or by C itself.
%macro CWORD 2-3 0
    extern %2
    HEADER %1, %2, %3 | FIRST_ONLY, run_c, %2
section .text
%endmacro

; FUNCTION name, label, function, inputs and PROCEDURE, which returns nothing, define a word for
; a function in C that takes and returns cells. first.fs does the same in Forth, so here are
; only those that it needs for that.
%macro DEFINE_FUNCTION 5
    HEADER %1, %2, FIRST_ONLY, %5, 0
    dq %3, %4                   ; the body
section .text
%endmacro
%macro FUNCTION 4
    DEFINE_FUNCTION %1, %2, %3, %4, run_function
%endmacro
%macro PROCEDURE 4
    DEFINE_FUNCTION %1, %2, %3, %4, run_procedure
%endmacro

section .text
