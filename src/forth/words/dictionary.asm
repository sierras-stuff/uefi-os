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

; For parts of structures, see core.fs. These are the kinds of words that run_offset and
; run_part are for.
CODE "offset:", offset                  ; n "name" --
    dpop r13
    lea rdi, [run_offset]
    ccall create_parsed
    mov rdi, r13
    ccall comma
    ret
END_CODE

CODE "part-of:", part_of                ; n address "name" --
    lea rdi, [run_part]
    ccall create_parsed
    mov rdi, [rbp + 8]
    ccall comma
    dpop rdi
    ccall comma
    dpop rax
    ret
END_CODE

; The size of each structure is first, then their number, and then all of them.
CODE "(table:)", table                  ; n size "name" --
    lea rdi, [run_table]
    ccall create_parsed
    dpop rdi
    ccall comma
    dpop rdi
    ccall comma
    ret
END_CODE

; ---- Wordlists

; Most of this is in system/wordlists.fs and system/forget.fs.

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

CODE "claim-wordlist", claim_wordlist   ; wordlist --, before adding to it
    dpop rdi
    ccall claim_wordlist
    ret
END_CODE

TASK_ADDRESS "defining", defining, TASK_DEFINING

; ---- What FORGET needs to know about the kernel

; Looks at every address for a cell that has a number from low up to high. Without one,
; it returns the end twice.
CODE "next-pointer", next_pointer       ; address end low high -- address end
    dpop rcx
    dpop rdx
    mov rsi, [rbp]
    mov rdi, [rbp + 8]
    sub rcx, rdx
    lea r8, [rsi - 8]
.next:
    cmp rdi, r8
    ja .none
    mov rax, [rdi]
    sub rax, rdx
    cmp rax, rcx
    jb .done
    inc rdi
    jmp .next
.none:
    mov rdi, rsi
.done:
    mov [rbp + 8], rdi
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

; The memory for all machine code of the user
VALUE "code-area", code_area, code_area
CODE "code-area-size", code_area_size
    mov eax, CODE_AREA_SIZE
    dpush rax
    ret
END_CODE

CODE "free-code-blocks", free_code_blocks       ; wordlist --
    dpop rdi
    ccall free_code_blocks
    ret
END_CODE

CODE "replace-in-catch", replace_in_catch       ; old new --
    dpop rsi
    dpop rdi
    ccall catch_replace_wordlist
    ret
END_CODE
