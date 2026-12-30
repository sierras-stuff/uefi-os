; Text output, and typed keys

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

RESULT "transcript-lines", transcript_lines, transcript_count

CODE "transcript-width", transcript_width
    mov eax, TRANSCRIPT_COLUMNS
    dpush rax
    ret
END_CODE
