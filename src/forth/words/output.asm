; Text output, and typed characters

; Typed characters that nobody has taken. keys.fs says for whom they are.
CODE "typed?", typed
    ccall input_ready
    flag
    dpush rax
    ret
END_CODE

CODE "take-typed", take_typed   ; -- char, if there is one
    ccall input_take
    movzx eax, al
    dpush rax
    ret
END_CODE

CODE "show-cursor", show_cursor ; flag --
    pop_bool
    ccall console_show_cursor
    ret
END_CODE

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
    mov edi, 10
    ccall console_put
    ret
END_CODE

CODE "page", page
    ccall console_clear
    ret
END_CODE

CODE "erase-char", erase_char   ; removes the last one
    ccall console_erase
    ret
END_CODE

TASK_ADDRESS "number-buffer", number_buffer, TASK_NUMBER

CODE "capture", capture
    pop_bool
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
