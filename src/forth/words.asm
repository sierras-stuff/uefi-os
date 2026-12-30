; The built-in words of Forth, and the inner interpreter that runs them.
;
; They work like words that users write with CODE and END-CODE: rbp points to the
; top of the data stack, which grows down, and `ret` ends the word. They are here
; rather than in a .fs file because the assembler is itself written in Forth and
; needs them.
;
; The interpreter keeps its state in registers that C functions preserve:
;   rbp  the data stack
;   r12  the return stack
;   rbx  the next cell to run in a definition, or 0
; Words here may change all other registers. Users may also change r12 and rbx,
; because run_user saves them.
;
; A few words stay in C. CWORD lists them.
;
; Both stacks lie between unmapped pages, so using a missing item causes a page
; fault, which errors.c reports. That is why a word has to read even an item that
; it only drops.
bits 64
default rel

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
EXTERN in_desktop, program, program_length, program_finished, line_is_in_program

; Functions in the C files of this folder
EXTERN attention, attend, turn_owed, claim_wordlist, fail, throw, allot, align_here, comma
EXTERN enter_wordlist, next_wordlist, word_exists
EXTERN create_parsed, find, parse, parse_name, parse_word, parse_number
EXTERN print, print_number, key_available, add_to_program

; Functions elsewhere in the kernel
EXTERN console_put, console_clear, console_capture
EXTERN transcript_line, transcript_count
EXTERN graphics_box, graphics_text, graphics_use_canvas
EXTERN graphics_canvas_in_use, graphics_show, mouse_state, mouse_wheel
EXTERN uptime_ms, pages_alloc, pages_free, pages_in_use, pages_available
EXTERN map_device, disk_sectors, disk_read, disk_write
EXTERN acpi_power_off, cpu_reset, memmove

TRANSCRIPT_COLUMNS equ 64       ; transcript.h

; ---- Macros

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

; ---- The inner interpreter

; void execute(struct word *w)
; Runs a word to completion. A definition saves the 0 in rbx as its return
; address, so rbx becomes 0 again when it is done. Words get their own address in
; rdi.
;
; The registers are saved in the task while C runs. It can get back here through
; a word like CATCH, so the saved rbx has to survive that. It is
; also put on the return stack, only so that FORGET finds all the definitions
; there that have yet to go on.
global execute:function hidden
execute:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    mov rax, [task]
    push qword [rax + TASK_IP]
    xor ebx, ebx
    mov rbp, [rax + TASK_SP]
    mov r12, [rax + TASK_RP]
    mov rax, [rax + TASK_IP]
    rpush rax
    call [rdi + WORD_CODE]
    jmp .check
.next:
    cmp byte [attention], 0
    jne .attend
.go:
    mov rdi, [rbx]
    add rbx, 8
    call [rdi + WORD_CODE]
.check:
    test rbx, rbx
    jnz .next
    add r12, 8
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    pop qword [rax + TASK_IP]
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret
.attend:
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    mov [rax + TASK_IP], rbx
    call attend                 ; can take a while, or throw an error
    jmp .go

; What the kinds of word do. C compares with these addresses.

run_c:
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    mov [rax + TASK_IP], rbx
    ccall [rdi + WORD_DOES]
    mov rax, [task]
    mov rbp, [rax + TASK_SP]
    mov r12, [rax + TASK_RP]
    mov rbx, [rax + TASK_IP]
    ret

; A word that the user wrote in assembly. The body has the address of the code.
global run_user:function hidden
run_user:
    push rbx
    push r12
    mov rax, [task]
    mov [rax + TASK_RP], r12    ; for call_forth
    mov [rax + TASK_IP], rbx
    ccall [rdi + WORD_BODY]
    cld
    pop r12
    pop rbx
    ret

; Runs the word in rdi for the user's machine code, which may have changed the
; direction flag and r12, and may have any number of bytes on the stack.
call_forth:
    cld
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov rbp, rsp
    and rsp, -16
    call execute
    mov rsp, rbp
    mov rax, [task]
    mov rbp, [rax + TASK_SP]
    ret

global run_definition:function hidden
run_definition:
    rpush rbx
    lea rbx, [rdi + WORD_BODY]
    ret

global run_constant:function hidden
run_constant:
    mov rax, [rdi + WORD_BODY]
    dpush rax
    ret

global run_created:function hidden
run_created:
    add rdi, WORD_BODY
    dpush rdi
    ret

; Enters the wordlist that the word is the name of.
global run_wordlist:function hidden
run_wordlist:
    mov rdi, [rdi + WORD_BODY]
    ccall enter_wordlist
    ret

run_does:
    rpush rbx
    mov rbx, [rdi + WORD_DOES]
    add rdi, WORD_BODY
    dpush rdi
    ret

; ---- Stack

CODE "dup", dup
    mov rax, [rbp]
    dpush rax
    ret
END_CODE

CODE "drop", drop
    dpop rax
    ret
END_CODE

CODE "swap", swap
    mov rax, [rbp]
    mov rcx, [rbp + 8]
    mov [rbp + 8], rax
    mov [rbp], rcx
    ret
END_CODE

CODE "over", over
    mov rax, [rbp + 8]
    dpush rax
    ret
END_CODE

CODE "nip", nip
    dpop rax
    mov rcx, [rbp]              ; only to check that it is there
    mov [rbp], rax
    ret
END_CODE

CODE "rot", rot                 ; a b c -- b c a
    mov rcx, [rbp]
    mov rdx, [rbp + 8]
    mov rax, [rbp + 16]
    mov [rbp + 16], rdx
    mov [rbp + 8], rcx
    mov [rbp], rax
    ret
END_CODE

CODE "-rot", minus_rot          ; a b c -- c a b
    mov rcx, [rbp]
    mov rdx, [rbp + 8]
    mov rax, [rbp + 16]
    mov [rbp + 16], rcx
    mov [rbp + 8], rax
    mov [rbp], rdx
    ret
END_CODE

CODE "2dup", 2dup
    mov rax, [rbp]
    mov rcx, [rbp + 8]
    dpush rcx
    dpush rax
    ret
END_CODE

CODE "2drop", 2drop
    dpop rax
    dpop rax
    ret
END_CODE

CODE "?dup", question_dup
    mov rax, [rbp]
    test rax, rax
    jz .zero
    dpush rax
.zero:
    ret
END_CODE

CODE "pick", pick
    mov rax, [rbp]
    mov rax, [rbp + rax * 8 + 8]
    mov [rbp], rax
    ret
END_CODE

CODE "depth", depth
    mov rax, [task]
    mov rax, [rax + TASK_STACK_BASE]
    sub rax, rbp
    sar rax, 3
    dpush rax
    ret
END_CODE

INNER ">r", to_r, COMPILE_ONLY
    dpop rax
    rpush rax
    ret
END_CODE

INNER "r>", r_from, COMPILE_ONLY
    rpop rax
    dpush rax
    ret
END_CODE

INNER "r@", r_fetch, COMPILE_ONLY
    mov rax, [r12]
    dpush rax
    ret
END_CODE

; ---- Arithmetic

%macro BINARY 3                 ; name, label, instruction
CODE %1, %2
    dpop rax
    %3 [rbp], rax
    ret
END_CODE
%endmacro

BINARY "+", add, add
BINARY "-", subtract, sub

CODE "*", multiply
    dpop rax
    imul rax, [rbp]
    mov [rbp], rax
    ret
END_CODE

; Division rounds towards zero.
%macro DIVIDE 5     ; name, label, how to extend rax, instruction, result
CODE %1, %2
    dpop rcx
    mov rax, [rbp]
    %3
    %4 rcx
    mov [rbp], %5
    ret
END_CODE
%endmacro

DIVIDE "/", divide, cqo, idiv, rax
DIVIDE "mod", mod, cqo, idiv, rdx
DIVIDE "u/", u_divide, {xor edx, edx}, div, rax
DIVIDE "umod", u_mod, {xor edx, edx}, div, rdx

; a b c -- remainder a*b/c, with a 128-bit product
CODE "*/mod", star_slash_mod
    dpop rcx
    dpop rax
    imul qword [rbp]
    idiv rcx
    mov [rbp], rdx
    dpush rax
    ret
END_CODE

CODE "negate", negate
    neg qword [rbp]
    ret
END_CODE

BINARY "and", and, and
BINARY "or", or, or
BINARY "xor", xor, xor

CODE "invert", invert
    not qword [rbp]
    ret
END_CODE

; The CPU uses only six bits of the count.
%macro SHIFT 3                  ; name, label, instruction
CODE %1, %2
    dpop rcx
    mov rax, [rbp]
    %3 rax, cl
    cmp rcx, 64
    jb .done
    xor eax, eax
.done:
    mov [rbp], rax
    ret
END_CODE
%endmacro

SHIFT "lshift", lshift, shl
SHIFT "rshift", rshift, shr

CODE "2/", 2_slash
    sar qword [rbp], 1
    ret
END_CODE

; Comparison. True is -1, so that the bitwise words also work on flags.
%macro COMPARE 3                ; name, label, condition
CODE %1, %2
    dpop rcx
    cmp [rbp], rcx
    set%3 al
    flag
    mov [rbp], rax
    ret
END_CODE
%endmacro

COMPARE "=", equal, e
COMPARE "<>", not_equal, ne
COMPARE "<", less, l
COMPARE ">", greater, g
COMPARE "u<", u_less, b
COMPARE "u>", u_greater, a

CODE "0=", zero_equal
    cmp qword [rbp], 0
    sete al
    flag
    mov [rbp], rax
    ret
END_CODE

CODE "0<", zero_less
    sar qword [rbp], 63
    ret
END_CODE

; ---- Memory

%macro FETCH 4                  ; name, label, instruction, size
CODE %1, %2
    mov rcx, [rbp]
    %3, %4 [rcx]
    mov [rbp], rax
    ret
END_CODE
%endmacro
%macro STORE 3                  ; name, label, register
CODE %1, %2
    dpop rcx
    dpop rax
    mov [rcx], %3
    ret
END_CODE
%endmacro

FETCH "@", fetch, {mov rax}, qword
STORE "!", store, rax
FETCH "l@", l_fetch, {mov eax}, dword
STORE "l!", l_store, eax
FETCH "w@", w_fetch, {movzx eax}, word
STORE "w!", w_store, ax
FETCH "c@", c_fetch, {movzx eax}, byte
STORE "c!", c_store, al

CODE "+!", plus_store
    dpop rcx
    dpop rax
    add [rcx], rax
    ret
END_CODE

CODE "move", move               ; from to length --
    dpop rdx
    dpop rdi
    dpop rsi
    test rdx, rdx
    jle .done
    ccall memmove
.done:
    ret
END_CODE

CODE "fill", fill               ; address length byte --
    dpop rax
    dpop rcx
    dpop rdi
    test rcx, rcx
    jle .done
    rep stosb
.done:
    ret
END_CODE

; ---- Dictionary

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
IN_WORDLIST "here", here, WORDLIST_HERE

CODE "allot", allot
    dpop rdi
    ccall allot
    ret
END_CODE

CODE "align", align
    ccall align_here
    ret
END_CODE

CODE ",", comma
    dpop rdi
    ccall comma
    ret
END_CODE

CODE "c,", c_comma
    mov rax, [task]
    mov rax, [rax + TASK_LIST]
    mov r13, [rax + WORDLIST_HERE]
    mov edi, 1
    ccall allot
    dpop rax
    mov [r13], al
    ret
END_CODE

CODE "unused", unused
    mov rcx, [task]
    mov rcx, [rcx + TASK_LIST]
    mov rax, [rcx + WORDLIST_END]
    sub rax, [rcx + WORDLIST_HERE]
    dpush rax
    ret
END_CODE

CODE ">body", to_body
    add qword [rbp], WORD_BODY
    ret
END_CODE

CODE "create", create
    lea rdi, [run_created]
    ccall create_parsed
    ret
END_CODE

CODE "variable", variable
    lea rdi, [run_created]
    ccall create_parsed
    xor edi, edi
    ccall comma
    ret
END_CODE

CODE "constant", constant
    dpop r13
    lea rdi, [run_constant]
    ccall create_parsed
    mov rdi, r13
    ccall comma
    ret
END_CODE

; ---- Wordlists

CWORD "wordlist", w_wordlist
CWORD "end-wordlist", w_end_wordlist
CWORD "export", w_export
CWORD "public", w_public
CWORD "forget", w_forget
CWORD "words", w_words
CWORD "wordlists", w_wordlists
TASK_VALUE "current-wordlist", current_wordlist, TASK_LIST

CODE "enter-wordlist", enter_wordlist   ; wordlist --
    dpop rdi
    ccall enter_wordlist
    ret
END_CODE

; Goes through all of them. 0 stands for the start and the end. The first cell of
; a wordlist is its newest word.
CODE "next-wordlist", next_wordlist     ; wordlist | 0 -- wordlist | 0
    mov rdi, [rbp]
    ccall next_wordlist
    mov [rbp], rax
    ret
END_CODE

CODE "word-exists?", word_exists        ; xt -- flag
    mov rdi, [rbp]
    ccall word_exists
    flag
    mov [rbp], rax
    ret
END_CODE

; ---- Tasks

CWORD "start-task", w_start_task
CWORD "pause", w_pause
CWORD "stop-task", w_stop_task
CWORD "tasks", w_tasks
CWORD "task-exists?", w_task_exists
VALUE "this-task", this_task, task
ADDRESS "first-task", first_task, main_task
ADDRESS "key-task", key_task, key_task
ADDRESS "ui-task", ui_task, ui_task

; Prevents switching until the definition that it is at the start of ends. For
; that, it puts the address of ALONE_ENDS below everything that the definition
; will put on the return stack, so EXIT gets there first.
INNER "alone", alone, COMPILE_ONLY
    mov rax, [task]
    inc qword [rax + TASK_ALONE]
    lea rax, [alone_ends]
    rpush rax
    ret
END_CODE

INNER "(alone-ends)", alone_ends, COMPILE_ONLY
    mov rax, [task]
    dec qword [rax + TASK_ALONE]
    jnz .done
    mov al, [turn_owed]
    or [attention], al
.done:
    ret
END_CODE

[section .data]
align 8
alone_ends:
    dq word_alone_ends, word_exit
__?SECT?__

; Variables that each task has for itself
TASK_ADDRESS "leaves", leaves, TASK_LEAVES
TASK_ADDRESS "loading", loading, TASK_LOADING

; ---- Compiling

CWORD ":", w_colon
CWORD ";", w_semicolon, IMMEDIATE | COMPILE_ONLY

INNER "exit", exit, COMPILE_ONLY
    rpop rbx
    ret
END_CODE

; The number follows in the definition.
INNER "(literal)", literal_run, COMPILE_ONLY
    mov rax, [rbx]
    add rbx, 8
    dpush rax
    ret
END_CODE

CODE "literal", literal, IMMEDIATE | COMPILE_ONLY
    dpop r13
    lea rdi, [word_literal_run]
    ccall comma
    mov rdi, r13
    ccall comma
    ret
END_CODE

; So does the address to continue at.
INNER "branch", branch, COMPILE_ONLY
    mov rbx, [rbx]
    ret
END_CODE

INNER "0branch", zero_branch, COMPILE_ONLY
    dpop rax
    test rax, rax
    jz do_branch
    add rbx, 8
    ret
END_CODE

INNER "execute", execute
    dpop rdi
    jmp [rdi + WORD_CODE]
END_CODE

CODE "compile,", compile_comma
    jmp do_comma
END_CODE

CWORD "start-code", w_start_code
CWORD "finish-code", w_finish_code
IN_WORDLIST "code-origin", code_origin, WORDLIST_CODE

; Returns in ecx what kind of word rax is. SEE has names for the numbers.
word_kind:
    lea rdx, [kinds]
    mov r8, [rax + WORD_CODE]
    mov ecx, 1
.next:
    cmp r8, [rdx + rcx * 8 - 8]
    je .done
    inc ecx
    cmp ecx, 8
    jb .next
    xor ecx, ecx                ; built in, written in assembly
.done:
    ret
[section .data]
align 8
kinds: dq run_user, run_definition, run_constant, run_created, run_does, run_c
    dq run_wordlist
__?SECT?__

CODE "word-kind", word_kind     ; xt -- n
    mov rax, [rbp]
    call word_kind
    mov [rbp], rcx
    ret
END_CODE

IN_WORDLIST "newest", newest, WORDLIST_LATEST
VALUE "(kernel-names)", kernel_names, all_names

; Returns the address of the machine code of the word in rax.
code_address:
    lea rdx, [run_user]
    mov rcx, [rax + WORD_CODE]
    cmp rcx, rdx
    jne .built_in
    mov rcx, [rax + WORD_BODY]
.built_in:
    mov rax, rcx
    ret

; The machine code of a word, for example for DUMP
CODE "code-of", code_of         ; xt -- address length
    mov rax, [rbp]
    call word_kind
    cmp ecx, 2
    jae .not_code
    mov r13, [rax + WORD_LENGTH]
    call code_address
    mov [rbp], rax
    dpush r13
    ret
.not_code:
    FAIL "that word is not written in assembly"
END_CODE

CODE "does>", does, IMMEDIATE | COMPILE_ONLY
    lea rdi, [word_does_run]
    ccall comma
    ret
END_CODE

; Ends the definition that contains it. The newest word will do the rest of it.
INNER "(does>)", does_run, COMPILE_ONLY
    mov rax, [task]
    mov rax, [rax + TASK_LIST]
    mov rax, [rax + WORDLIST_LATEST]
    lea rcx, [run_does]
    mov [rax + WORD_CODE], rcx
    mov [rax + WORD_DOES], rbx
    jmp do_exit
END_CODE

%macro SET_FLAG 3               ; name, label, flag
CODE %1, %2
    mov r13, [task]
    mov r13, [r13 + TASK_LIST]
    mov rdi, r13
    ccall claim_wordlist
    mov rax, [r13 + WORDLIST_LATEST]
    or dword [rax + WORD_FLAGS], %3
    mov rax, [task]
    inc qword [rax + TASK_CHANGES]
    ret
END_CODE
%endmacro
SET_FLAG "immediate", immediate, IMMEDIATE
SET_FLAG "compile-only", compile_only, COMPILE_ONLY

CODE "[", left_bracket, IMMEDIATE
    mov rax, [task]
    mov qword [rax + TASK_COMPILING], 0
    ret
END_CODE

CODE "]", right_bracket
    mov rax, [task]
    mov qword [rax + TASK_COMPILING], 1
    ret
END_CODE

CODE "recurse", recurse, IMMEDIATE | COMPILE_ONLY
    mov rdi, [task]
    mov rdi, [rdi + TASK_LIST]
    mov rdi, [rdi + WORDLIST_LATEST]
    ccall comma
    ret
END_CODE

CODE "'", tick
    ccall parse_word
    dpush rax
    ret
END_CODE

; Compiles a word, or for one that is not immediate, code that compiles it.
CODE "postpone", postpone, IMMEDIATE | COMPILE_ONLY
    ccall parse_word
    mov r13, rax
    test dword [r13 + WORD_FLAGS], IMMEDIATE
    jnz .immediate
    lea rdi, [word_literal_run]
    ccall comma
    mov rdi, r13
    ccall comma
    lea r13, [word_compile_comma]
.immediate:
    mov rdi, r13
    ccall comma
    ret
END_CODE

; ---- Counted loops keep the limit on the return stack, and on top the index.

%macro start_loop 0             ; limit in rcx, index in rax
    rpush rcx
    rpush rax
%endmacro

INNER "(do)", do, COMPILE_ONLY
    dpop rax
    dpop rcx
    start_loop
    ret
END_CODE

; Followed by where to go if there is nothing to do.
INNER "(?do)", question_do, COMPILE_ONLY
    dpop rax
    dpop rcx
    cmp rax, rcx
    je do_branch
    start_loop
    add rbx, 8
    ret
END_CODE

; Followed by the start of the loop.
INNER "(loop)", loop, COMPILE_ONLY
    mov eax, 1
    jmp loop_step
END_CODE

INNER "(+loop)", plus_loop, COMPILE_ONLY
    dpop rax
    jmp loop_step
END_CODE

; Adds the step in rax. The loop is done when the index crosses from limit - 1
; to limit or back: the distance changes its sign, and not because of a step in
; the same direction overflowing.
loop_step:
    mov rcx, [r12]              ; index
    mov r8, rcx
    sub r8, [r12 + 8]           ; its distance from the limit
    lea r9, [r8 + rax]
    xor r9, r8
    xor r8, rax
    test r9, r8
    js .done
    add rcx, rax
    mov [r12], rcx
    mov rbx, [rbx]
    ret
.done:
    add r12, 16
    add rbx, 8
    ret

INNER "unloop", unloop, COMPILE_ONLY
    rpop rax
    rpop rax
    ret
END_CODE

INNER "i", i, COMPILE_ONLY
    mov rax, [r12]
    dpush rax
    ret
END_CODE

INNER "j", j, COMPILE_ONLY       ; the index of the loop around this one
    mov rax, [r12 + 16]
    dpush rax
    ret
END_CODE

; ---- Source text

%macro SKIP_TO 4                ; name, label, delimiter, flags
CODE %1, %2, %4
    sub rsp, 8
    mov edi, %3
    mov rsi, rsp
    call parse
    add rsp, 8
    ret
END_CODE
%endmacro
SKIP_TO "\", backslash, 10, IMMEDIATE
SKIP_TO "(", paren, ")", IMMEDIATE

CODE "parse", parse             ; delimiter -- text length
    sub rsp, 8
    movzx edi, byte [rbp]
    mov rsi, rsp
    call parse
    mov [rbp], rax
    pop rax
    dpush rax
    ret
END_CODE

CODE "char", char
    sub rsp, 8
    mov rdi, rsp
    call parse_name
    pop rcx
    test rcx, rcx
    jz .missing
    movsx rax, byte [rax]
    dpush rax
    ret
.missing:
    FAIL "a character is missing"
END_CODE

CWORD 's"', w_s_quote, IMMEDIATE

; Followed by the length and the characters, filled up to whole cells.
INNER '(s")', string_run, COMPILE_ONLY
    mov rcx, [rbx]
    add rbx, 8
    dpush rbx
    dpush rcx
    lea rbx, [rbx + rcx + 7]
    and rbx, -8
    ret
END_CODE

TASK_ADDRESS "state", state, TASK_COMPILING
TASK_ADDRESS "base", base, TASK_BASE
TASK_ADDRESS ">in", to_in, TASK_POSITION

CODE "parse-name", parse_name
    sub rsp, 8
    mov rdi, rsp
    call parse_name
    dpush rax
    pop rax
    dpush rax
    ret
END_CODE

; bool same_text(const char *a, cell length_a, const char *b, cell length_b)
; Compares two texts, taking upper and lower case as the same.
%macro lower 2                  ; register, one to use
    lea %2, [%1 - 'A']
    cmp %2, 26
    jae %%done
    add %1, 32
%%done:
%endmacro
global same_text:function hidden
same_text:
    cmp rsi, rcx
    jne .different
    test rsi, rsi
    jle .same
.next:
    movzx eax, byte [rdi]
    movzx ecx, byte [rdx]
    cmp eax, ecx
    je .equal
    lower eax, r8d
    lower ecx, r8d
    cmp eax, ecx
    jne .different
.equal:
    inc rdi
    inc rdx
    dec rsi
    jnz .next
.same:
    mov eax, 1
    ret
.different:
    xor eax, eax
    ret

CODE "text=", text_equal        ; text length text length -- flag
    dpop rcx
    dpop rdx
    dpop rsi
    mov rdi, [rbp]
    call same_text
    flag
    mov [rbp], rax
    ret
END_CODE

CODE "source", source
    mov rax, [task]
    mov rcx, [rax + TASK_SOURCE]
    dpush rcx
    mov rcx, [rax + TASK_SOURCE_LENGTH]
    dpush rcx
    ret
END_CODE

CODE "text>n", text_to_number   ; text length -- n true | false
    sub rsp, 8
    dpop rsi
    dpop rdi
    mov rdx, rsp
    call parse_number
    pop rcx
    test al, al
    jz .invalid
    dpush rcx
.invalid:
    flag
    dpush rax
    ret
END_CODE

; Gives the assembler the value of a constant, the address of a variable, or the
; address of machine code.
CODE "word-value", word_value   ; name length -- n true | false
    dpop rsi
    dpop rdi
    ccall find
    test rax, rax
    jz .none
    test dword [rax + WORD_FLAGS], IS_CODE
    jnz .code
    mov rcx, [rax + WORD_CODE]
    lea rdx, [run_constant]
    cmp rcx, rdx
    je .constant
    lea rdx, [run_created]
    cmp rcx, rdx
    jne .none
    lea rcx, [rax + WORD_BODY]
    jmp .found
.constant:
    mov rcx, [rax + WORD_BODY]
    jmp .found
.code:
    call code_address
    mov rcx, rax
.found:
    dpush rcx
    mov rax, -1
    dpush rax
    ret
.none:
    xor eax, eax
    dpush rax
    ret
END_CODE

; Finds a word that machine code can run with (call-forth).
CODE "find-callable", find_callable     ; name length -- xt | 0
    dpop rsi
    mov rdi, [rbp]
    ccall find
    test rax, rax
    jz .done
    test dword [rax + WORD_FLAGS], COMPILE_ONLY
    jz .done
    xor eax, eax
.done:
    mov [rbp], rax
    ret
END_CODE

; The address of code that runs the word in rdi
ADDRESS "(call-forth)", call_forth, call_forth

CWORD "error-about", w_error_about
CWORD "error", w_error
CWORD "interpret-line", w_interpret_line

CODE "program-text", program_text
    mov rax, [program]
    dpush rax
    mov rax, [program_finished]
    dpush rax
    ret
END_CODE

CODE "clear-program", clear_program
    mov qword [program_length], 0
    mov qword [program_finished], 0
    ret
END_CODE

CODE "add-to-program", add_to_program
    dpop rsi
    dpop rdi
    ccall add_to_program
    mov byte [line_is_in_program], 1
    ret
END_CODE

CWORD "evaluate", w_evaluate

CODE "abort", abort
    mov rdi, -1                 ; THROW_ERROR
    call throw
END_CODE

TASK_VALUE "error-place", error_place, TASK_ERROR_PLACE
TASK_ADDRESS "definition-changes", definition_changes, TASK_CHANGES

CODE "scan", scan               ; text length char -- text length
    dpop rax
    mov rcx, [rbp]
    mov rdx, [rbp + 8]
.next:
    test rcx, rcx
    jle .done
    cmp [rdx], al
    je .done
    inc rdx
    dec rcx
    jmp .next
.done:
    mov [rbp + 8], rdx
    mov [rbp], rcx
    ret
END_CODE

CODE "count-char", count_char   ; text length char -- n
    dpop rax
    dpop rcx
    mov rdx, [rbp]
    xor r8d, r8d
    test rcx, rcx
    jle .done
.next:
    cmp [rdx], al
    jne .other
    inc r8
.other:
    inc rdx
    dec rcx
    jnz .next
.done:
    mov [rbp], r8
    ret
END_CODE

CWORD "catch", w_catch
CWORD "throw", w_throw

; ---- Input and output

CWORD "key", w_key

CODE "key?", key_question
    ccall key_available
    flag
    dpush rax
    ret
END_CODE

CWORD "accept", w_accept
CWORD "pass-key", w_pass_key
CWORD "passed-key", w_passed_key

%macro print_char 1
    mov edi, %1
    ccall console_put
%endmacro

CODE "emit", emit
    dpop rax
    movsx edi, al
    ccall console_put
    ret
END_CODE

CODE "type", type
    dpop rsi
    dpop rdi
    ccall print
    ret
END_CODE

CODE "cr", cr
    print_char 10
    ret
END_CODE

CODE "page", page
    ccall console_clear
    ret
END_CODE

%macro print_signed 0           ; number in rdi, width in rdx
    xor esi, esi
    test rdi, rdi
    sets sil
    ccall print_number
%endmacro

CODE ".", dot
    dpop rdi
    xor edx, edx
    print_signed
    print_char ' '
    ret
END_CODE

CODE "u.", u_dot
    dpop rdi
    xor esi, esi
    xor edx, edx
    ccall print_number
    print_char ' '
    ret
END_CODE

CODE ".r", dot_r                ; n width --
    dpop rdx
    dpop rdi
    print_signed
    ret
END_CODE

CODE "u.r", u_dot_r
    dpop rdx
    dpop rdi
    xor esi, esi
    ccall print_number
    ret
END_CODE

CWORD ".s", w_dot_s
CWORD "n>text", w_number_to_text

CODE "capture", capture
    dpop rax
    xor edi, edi
    test rax, rax
    setnz dil
    ccall console_capture
    ret
END_CODE

CODE "transcript", transcript   ; line -- text length
    sub rsp, 8
    mov rdi, [rbp]
    mov rsi, rsp
    call transcript_line
    mov [rbp], rax
    pop rax
    mov eax, eax                ; it has 32 bits
    dpush rax
    ret
END_CODE

%macro RESULT 3                 ; name, label, function
CODE %1, %2
    ccall %3
    dpush rax
    ret
END_CODE
%endmacro
RESULT "transcript-lines", transcript_lines, transcript_count

CODE "transcript-width", transcript_width
    mov eax, TRANSCRIPT_COLUMNS
    dpush rax
    ret
END_CODE

; ---- Graphics

ADDRESS "in-desktop", in_desktop, in_desktop

CODE "canvas?", canvas_question
    ccall graphics_canvas_in_use
    flag
    dpush rax
    ret
END_CODE

CODE "box", box                 ; colour x y width height --
    dpop r8
    dpop rcx
    dpop rdx
    dpop rsi
    dpop rdi
    ccall graphics_box
    ret
END_CODE

CODE "draw-text", draw_text     ; text length colour x y --
    dpop r8
    dpop rcx
    dpop rdx
    dpop rsi
    dpop rdi
    ccall graphics_text
    ret
END_CODE

CODE "canvas", canvas
    dpop rax
    xor edi, edi
    test rax, rax
    setnz dil
    ccall graphics_use_canvas
    test al, al
    jz .failed
    ret
.failed:
    FAIL "there is no screen, or no memory for a canvas"
END_CODE

CODE "show", show
    ccall graphics_show
    ret
END_CODE

CODE "mouse", mouse             ; -- x y buttons
    ccall mouse_state           ; x and y come in rax, buttons in edx
    movsxd rcx, eax
    dpush rcx
    sar rax, 32
    dpush rax
    mov edx, edx
    dpush rdx
    ret
END_CODE

CODE "mouse-wheel", mouse_wheel
    ccall mouse_wheel
    movsxd rax, eax
    dpush rax
    ret
END_CODE

; ---- Hardware

CWORD "ms", w_ms
RESULT "uptime", uptime, uptime_ms

CODE "port-c@", port_c_fetch
    mov rdx, [rbp]
    xor eax, eax
    in al, dx
    mov [rbp], rax
    ret
END_CODE

CODE "port-c!", port_c_store
    dpop rdx
    dpop rax
    out dx, al
    ret
END_CODE

CODE "pages", pages
    mov rdi, [rbp]
    ccall pages_alloc
    mov [rbp], rax
    ret
END_CODE

CODE "free-pages", free_pages   ; address count --
    dpop r14
    dpop r13
    mov rdi, r13
    mov rsi, r14
    ccall pages_in_use
    test al, al
    jz .not_allocated
    mov rdi, r13
    mov rsi, r14
    ccall pages_free
    ret
.not_allocated:
    FAIL "those pages are not allocated"
END_CODE

RESULT "pages-free", pages_free, pages_available

CODE "map-device", map_device   ; address size -- address
    dpop rsi
    mov rdi, [rbp]
    ccall map_device
    mov [rbp], rax
    ret
END_CODE

%macro SCREEN 3                 ; name, label, offset
CODE %1, %2
    mov rax, [display]
    mov eax, [rax + %3]
    dpush rax
    ret
END_CODE
%endmacro
CODE "screen", screen
    mov rax, [display]
    mov rax, [rax]
    dpush rax
    ret
END_CODE
SCREEN "screen-width", screen_width, FB_WIDTH
SCREEN "screen-height", screen_height, FB_HEIGHT
SCREEN "screen-stride", screen_stride, FB_STRIDE

; Sizes are in bytes, and the place on the disk is a sector number.
RESULT "disk-size", disk_size, disk_sectors

%macro DISK 4                   ; name, label, function, message
CODE %1, %2                     ; address bytes sector --
    dpop rdx
    dpop rsi
    dpop rdi
    ccall %3
    test al, al
    jz .failed
    ret
.failed:
    FAIL %4
END_CODE
%endmacro
DISK "disk-read", disk_read, disk_read, "cannot read from the disk"
DISK "disk-write", disk_write, disk_write, "cannot write to the disk"

CODE "checksum", checksum       ; text length -- n, the FNV-1a hash
    dpop rcx
    mov rdx, [rbp]
    mov eax, 2166136261
    test rcx, rcx
    jle .done
.next:
    movzx r8d, byte [rdx]
    xor eax, r8d
    imul eax, eax, 16777619
    inc rdx
    dec rcx
    jnz .next
.done:
    mov [rbp], rax
    ret
END_CODE

CODE "(reboot)", reboot, COMPILE_ONLY
    call cpu_reset
END_CODE

CODE "(shutdown)", shutdown, COMPILE_ONLY
    ccall acpi_power_off
    FAIL "this computer cannot be turned off by software"
END_CODE

section .data
global last_built_in:data hidden
align 8
last_built_in: dq previous

    NAME execute
    NAME call_forth
    NAME run_definition
    NAME run_constant
    NAME run_created
    NAME run_does
    NAME run_wordlist
    NAME loop_step
    NAME same_text
    NAME word_kind
    NAME code_address
    NAME kinds
all_names: dq previous_name

section .note.GNU-stack progbits noalloc noexec nowrite
