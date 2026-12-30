; Reading source text, for the interpreter and the assembler

CWORD 's"', w_s_quote, IMMEDIATE

; Followed by the length and the characters, filled up to whole cells.
INNER '(s")', string_run, COMPILE_ONLY | HAS_OPERAND
    mov rcx, [rbx]
    add rbx, 8
    dpush rbx
    dpush rcx
    lea rbx, [rbx + rcx + 7]
    and rbx, -8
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

CWORD "error-about", w_error_about
CWORD "error", w_error

CWORD "evaluate", w_evaluate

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

CWORD "catch", w_catch
CWORD "throw", w_throw
