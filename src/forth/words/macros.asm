; What the other files in this folder are written with: the layout of the structs
; that C shares with them, the names of C functions, and the macros that define
; words.

; Must match internal.h.
IMMEDIATE       equ 1
COMPILE_ONLY    equ 2
IS_CODE         equ 8
WORD_CODE       equ 8           ; offsets in struct word
WORD_DOES       equ 16
WORD_LENGTH     equ 16          ; the same field, for machine code
WORD_FLAGS      equ 36
WORD_BODY       equ 40
WORDLIST_LATEST equ 0           ; offsets in struct wordlist
WORDLIST_HERE   equ 8
WORDLIST_END    equ 16
WORDLIST_CODE   equ 24
TASK_SP         equ 0           ; offsets in struct task
TASK_RP         equ 8
TASK_IP         equ 16
TASK_STACK_BASE equ 24
TASK_SOURCE     equ 32
TASK_SOURCE_LENGTH equ 40
TASK_POSITION   equ 48
TASK_BASE       equ 56
TASK_COMPILING  equ 64
TASK_LIST       equ 72
TASK_ERROR_PLACE equ 80
TASK_CHANGES    equ 88
TASK_ALONE      equ 96
TASK_LEAVES     equ 104
TASK_LOADING    equ 112
TASK_UNDISTURBED equ 120
TASK_DEFINING   equ 184
TASK_NUMBER     equ 192
CODE_AREA_SIZE  equ 0x100000    ; code.c

; Offsets in struct framebuffer, boot.h
FB_WIDTH        equ 8
FB_HEIGHT       equ 12
FB_STRIDE       equ 16

; Names of functions and variables that SEE shows. Each has a link, the address,
; and the address and length of the name.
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

; State of the interpreter, see internal.h
EXTERN task, main_task, key_task, ui_task, display
EXTERN in_desktop, program_length, program_finished, code_area

; Functions in the C files of this folder
EXTERN attention, attend, turn_owed, claim_wordlist, fail, throw, allot, align_here, comma
EXTERN enter_wordlist, next_wordlist, free_code_blocks, catch_replace_wordlist
EXTERN create_parsed, find, parse, parse_name, parse_word, parse_number
EXTERN print

; Functions elsewhere in the kernel
EXTERN console_put, console_clear, console_capture, console_show_cursor, console_erase
EXTERN transcript_line, transcript_count
EXTERN graphics_box, graphics_text, graphics_use_canvas
EXTERN graphics_canvas_in_use, graphics_show, mouse_state, mouse_wheel
EXTERN input_takes_control_c, input_ready, input_take
EXTERN uptime_ms, pages_alloc, pages_free, pages_in_use, pages_available
EXTERN map_device, disk_count, disk_sectors, disk_read
EXTERN disk_write, disk_flush, disk_writable, disk_allow_writing
EXTERN our_disk_sectors, our_disk_read, our_disk_write
EXTERN acpi_power_off, cpu_reset, memmove

TRANSCRIPT_COLUMNS equ 64       ; transcript.h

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

; Takes a flag from the stack for a C function that expects a bool.
%macro pop_bool 0
    dpop rax
    xor edi, edi
    test rax, rax
    setnz dil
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

; CWORD name, function[, flags] defines a word that is written in C.
%macro CWORD 2-3 0
    extern %2
    HEADER %1, %2, %3, run_c, %2
section .text
%endmacro

section .text

; ---- For words that all do nearly the same

%macro VALUE 3-4 0              ; name, label, variable[, flags]
CODE %1, %2, %4
    mov rax, [%3]
    dpush rax
    ret
END_CODE
%endmacro

%macro ADDRESS 3                ; name, label, variable
CODE %1, %2
    lea rax, [%3]
    dpush rax
    ret
END_CODE
%endmacro

%macro TASK_VALUE 3             ; name, label, offset in struct task
CODE %1, %2
    mov rax, [task]
    mov rax, [rax + %3]
    dpush rax
    ret
END_CODE
%endmacro

%macro TASK_ADDRESS 3           ; name, label, offset in struct task
CODE %1, %2
    mov rax, [task]
    add rax, %3
    dpush rax
    ret
END_CODE
%endmacro

%macro IN_WORDLIST 3            ; name, label, offset
CODE %1, %2
    mov rax, [task]
    mov rax, [rax + TASK_LIST]
    mov rax, [rax + %3]
    dpush rax
    ret
END_CODE
%endmacro

%macro RESULT 3                 ; name, label, function
CODE %1, %2
    ccall %3
    dpush rax
    ret
END_CODE
%endmacro
