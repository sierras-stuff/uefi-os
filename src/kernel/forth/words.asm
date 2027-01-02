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
;   r15  the named values of the definition (see locals.c)
; Words here may change all other registers. Users may also change these last three,
; because run_user saves them.
;
; CWORD defines the few words that are written in C.
;
; Both stacks lie between unmapped pages, so using a missing item causes a page
; fault, which errors.c reports. That is why a word has to read even an item that
; it only drops.
bits 64
default rel

; In this order the words get into the dictionary, where SEE and WORDS find them.
%include "src/kernel/forth/words/macros.asm"
%include "src/kernel/forth/words/interpreter.asm"
%include "src/kernel/forth/words/stack.asm"
%include "src/kernel/forth/words/arithmetic.asm"
%include "src/kernel/forth/words/memory.asm"
%include "src/kernel/forth/words/tasks.asm"
%include "src/kernel/forth/words/errors.asm"
%include "src/kernel/forth/words/processes.asm"
%include "src/kernel/forth/words/compiling.asm"
%include "src/kernel/forth/words/source.asm"
%include "src/kernel/forth/words/functions.asm"

section .data
global last_built_in:data hidden
align 8
last_built_in: dq previous

    NAME execute
    NAME call_forth
    NAME take_arguments
    NAME run_c
    NAME run_procedure
    NAME run_function
    NAME run_test
    NAME run_user
    NAME run_definition
    NAME run_constant
    NAME run_created
    NAME run_wordlist
    NAME run_offset
    NAME run_part
    NAME run_table
    NAME loop_step
    NAME same_text
all_names: dq previous_name

section .note.GNU-stack progbits noalloc noexec nowrite
