; Moving items on the data stack and the return stack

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

; The tops of the three stacks, without what these words add
CODE "sp@", sp_fetch
    mov rax, rbp
    dpush rax
    ret
END_CODE
INNER "rp@", rp_fetch, COMPILE_ONLY
    dpush r12
    ret
END_CODE
CODE "kernel-sp", kernel_sp
    lea rax, [rsp + 8]
    dpush rax
    ret
END_CODE
