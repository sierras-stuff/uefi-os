; Reading source text, for the interpreter and the assembler

%macro skip_to 1                ; delimiter
    sub rsp, 8
    mov edi, %1
    mov rsi, rsp
    call parse
    add rsp, 8
%endmacro

; Reading a name also takes the character after it. If that was the line end, the comment is
; empty and already over: skipping to a line end would lose the next line.
CODE "\", backslash, IMMEDIATE
    mov rax, [task]
    mov rcx, [rax + TASK_POSITION]
    dec rcx
    cmp rcx, [rax + TASK_SOURCE_LENGTH]
    jae .skip                   ; >IN can be anything
    mov rdx, [rax + TASK_SOURCE]
    cmp byte [rdx + rcx], 10
    je .done
.skip:
    skip_to 10
.done:
    ret
END_CODE

CODE "(", paren, IMMEDIATE
    skip_to ")"
    ret
END_CODE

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
INNER '(s")', string_run, COMPILE_ONLY | HAS_OPERAND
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

; For system/program.fs. An error changes these, too.
ADDRESS "program-length", program_length, program_length
ADDRESS "program-finished", program_finished, program_finished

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
