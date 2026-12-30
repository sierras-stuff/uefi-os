; Variables of the interpreter, and access to the dictionary and its wordlists

IN_WORDLIST "here", here, WORDLIST_HERE

CODE "allot", allot
    dpop rdi
    ccall allot
    ret
END_CODE

CODE "align", align
    ccall align_here
    ret
END_CODE

CODE ",", comma
    dpop rdi
    ccall comma
    ret
END_CODE

CODE "c,", c_comma
    mov rax, [task]
    mov rax, [rax + TASK_LIST]
    mov r13, [rax + WORDLIST_HERE]
    mov edi, 1
    ccall allot
    dpop rax
    mov [r13], al
    ret
END_CODE

CODE "unused", unused
    mov rcx, [task]
    mov rcx, [rcx + TASK_LIST]
    mov rax, [rcx + WORDLIST_END]
    sub rax, [rcx + WORDLIST_HERE]
    dpush rax
    ret
END_CODE

CODE ">body", to_body
    add qword [rbp], WORD_BODY
    ret
END_CODE

CODE "create", create
    lea rdi, [run_created]
    ccall create_parsed
    ret
END_CODE

CODE "variable", variable
    lea rdi, [run_created]
    ccall create_parsed
    xor edi, edi
    ccall comma
    ret
END_CODE

CODE "constant", constant
    dpop r13
    lea rdi, [run_constant]
    ccall create_parsed
    mov rdi, r13
    ccall comma
    ret
END_CODE

; ---- Wordlists

CWORD "wordlist", w_wordlist
CWORD "end-wordlist", w_end_wordlist
CWORD "export", w_export
CWORD "public", w_public
CWORD "forget", w_forget
CWORD "words", w_words
CWORD "wordlists", w_wordlists
TASK_VALUE "current-wordlist", current_wordlist, TASK_LIST

CODE "enter-wordlist", enter_wordlist   ; wordlist --
    dpop rdi
    ccall enter_wordlist
    ret
END_CODE

; Goes through all of them. 0 stands for the start and the end. The first cell of
; a wordlist is its newest word.
CODE "next-wordlist", next_wordlist     ; wordlist | 0 -- wordlist | 0
    mov rdi, [rbp]
    ccall next_wordlist
    mov [rbp], rax
    ret
END_CODE

CODE "word-exists?", word_exists        ; xt -- flag
    mov rdi, [rbp]
    ccall word_exists
    flag
    mov [rbp], rax
    ret
END_CODE
