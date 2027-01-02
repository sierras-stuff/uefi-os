; CATCH. THROW and what comes with an error are in errors.c.

; CATCH ( xt -- 0 | code ) puts a struct catcher on the return stack, and lets the interpreter go on inside that, where
; the word and (CATCH-ENDS) come one after the other. Nothing of this is on the kernel stack, so the task can change to
; another processor in between. What comes first is the highest address, so that a stack overflow reaches the guard page.
CATCHER_PREVIOUS    equ 16
CATCHER_KERNEL_SP   equ 24
CATCHER_RP          equ 32
CATCHER_SP          equ 40
CATCHER_IP          equ 48
CATCHER_LOCALS      equ 56

INNER "catch", catch
    current_task rcx
    if_other .other
.start:
    dpop rdi
    mov rdx, r12
    mov r8, [rcx + TASK_ORDER]
    mov r9, [rcx + TASK_ORDER + 8]
.list:
    dec r9
    js .listed
    mov rax, [r8 + r9 * 8]
    rpush rax
    jmp .list
.listed:
%macro keep 1
    mov rax, [rcx + %1]
    rpush rax
%endmacro
    keep TASK_ORDER + 8
    keep TASK_UNDISTURBED
    keep TASK_ALONE
    keep TASK_CHANGES
    keep TASK_SOURCE + 16
    keep TASK_SOURCE + 8
    keep TASK_SOURCE
    rpush r15
    rpush rbx
    rpush rbp
    rpush rdx
    lea rax, [rsp + 8]          ; as it is after RET
    rpush rax
    keep TASK_CATCHER
    lea rax, [word_catch_ends]
    rpush rax
    rpush rdi
    mov [rcx + TASK_CATCHER], r12
    mov rbx, r12
    ret
.other:
    ; Work that is no task has nobody who could go on after an exception.
    cmp qword [gs:PROCESSOR_VISITOR], 0
    jne .start
    int 48                      ; as in run_words
END_CODE

INNER "(catch-ends)", catch_ends, COMPILE_ONLY
    current_task rcx
    mov rdx, [rcx + TASK_CATCHER]
    mov rax, [rdx + CATCHER_PREVIOUS]
    mov [rcx + TASK_CATCHER], rax
    mov r12, [rdx + CATCHER_RP]
    mov rbx, [rdx + CATCHER_IP]
    mov r15, [rdx + CATCHER_LOCALS]
    xor eax, eax
    dpush rax
    ret
END_CODE

; void go_on_after(const struct catcher *catcher)
; Goes on after CATCH on the first processor. errors.c has restored the task, and put the code on the stack.
global go_on_after:function hidden
go_on_after:
    mov rax, [task]
    mov rbp, [rax + TASK_SP]
    mov r12, [rdi + CATCHER_RP]
    mov rbx, [rdi + CATCHER_IP]
    mov r15, [rdi + CATCHER_LOCALS]
    mov rsp, [rdi + CATCHER_KERNEL_SP]
    cld
    jmp ..@after_word
