; What definitions are compiled to, and the words that compile them

CWORD ":", w_colon
CWORD ";", w_semicolon, IMMEDIATE | COMPILE_ONLY

INNER "exit", exit, COMPILE_ONLY
    rpop rbx
    ret
END_CODE

; The number follows in the definition.
INNER "(literal)", literal_run, COMPILE_ONLY | HAS_OPERAND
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
INNER "branch", branch, COMPILE_ONLY | HAS_OPERAND
    mov rbx, [rbx]
    ret
END_CODE

INNER "0branch", zero_branch, COMPILE_ONLY | HAS_OPERAND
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
    dpop rdi
    ccall compile_word
    ret
END_CODE

; ---- Named values, see locals.c. r15 points above them on the return stack, to the r15 of
; the caller.

CWORD "{", w_locals, IMMEDIATE | COMPILE_ONLY
CWORD "find-local", w_find_local

; Followed by a cell with how many values to take and how many to add, and by the names.
INNER "(locals)", locals_run, COMPILE_ONLY | HAS_OPERAND
    rpush r15
    mov r15, r12
    movzx ecx, byte [rbx]
    movzx edx, byte [rbx + 1]
    mov eax, [rbx + 4]
    lea rbx, [rbx + rax + 8]
    lea r8, [rbp + rcx * 8]
    neg rcx
    lea r12, [r12 + rcx * 8]
    jz .taken
.take:                          ; the first one is at the highest address on both stacks
    mov rax, [r8 + rcx * 8]
    mov [r15 + rcx * 8], rax
    inc rcx
    jnz .take
.taken:
    mov rbp, r8
    test edx, edx
    jz .done
.add:
    rpush rcx                   ; which is 0 now
    dec edx
    jnz .add
.done:
    ret
END_CODE

; These are followed by the distance from r15.
INNER "(local)", local_run, COMPILE_ONLY | HAS_OPERAND
    mov rax, [rbx]
    add rbx, 8
    mov rax, [r15 + rax]
    dpush rax
    ret
END_CODE

INNER "(to-local)", to_local, COMPILE_ONLY | HAS_OPERAND
    mov rcx, [rbx]
    add rbx, 8
    dpop rax
    mov [r15 + rcx], rax
    ret
END_CODE

INNER "(+to-local)", add_to_local, COMPILE_ONLY | HAS_OPERAND
    mov rcx, [rbx]
    add rbx, 8
    dpop rax
    add [r15 + rcx], rax
    ret
END_CODE

; EXIT in a definition with named values
INNER "(exit-locals)", exit_locals, COMPILE_ONLY
    mov r12, r15
    rpop r15
    rpop rbx
    ret
END_CODE

INNER "(drop-locals)", drop_locals, COMPILE_ONLY
    mov r12, r15
    rpop r15
    ret
END_CODE

; ---- More kinds of words, and compiling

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
    cmp ecx, 11
    jb .next
    xor ecx, ecx                ; built in, written in assembly
.done:
    ret
[section .data]
align 8
kinds: dq run_user, run_definition, run_constant, run_created, run_does, run_c
    dq run_wordlist, run_offset, run_part, run_table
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

CWORD "does>", w_does, IMMEDIATE | COMPILE_ONLY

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
INNER "(?do)", question_do, COMPILE_ONLY | HAS_OPERAND
    dpop rax
    dpop rcx
    cmp rax, rcx
    je do_branch
    start_loop
    add rbx, 8
    ret
END_CODE

; Followed by the start of the loop.
INNER "(loop)", loop, COMPILE_ONLY | HAS_OPERAND
    mov eax, 1
    jmp loop_step
END_CODE

INNER "(+loop)", plus_loop, COMPILE_ONLY | HAS_OPERAND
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
