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

; ---- Machine code, and DOES>

CWORD "start-code", w_start_code
CWORD "finish-code", w_finish_code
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
