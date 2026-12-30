; Runs the machine code of words defined in assembly.
bits 64

section .text

; cell *call_code(const void *code, cell *sp)
; The code gets the stack of Forth in rbp, and may change every other register.
global call_code:function hidden
call_code:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    sub rsp, 8              ; keeps the stack aligned to 16 bytes
    mov rbp, rsi
    call rdi
    cld
    mov rax, rbp
    add rsp, 8
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret

section .note.GNU-stack progbits noalloc noexec nowrite
