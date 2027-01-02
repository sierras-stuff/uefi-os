; Reading and writing memory

%macro FETCH 4                  ; name, label, instruction, size
CODE %1, %2
    mov rcx, [rbp]
    %3, %4 [rcx]
    mov [rbp], rax
    ret
END_CODE
%endmacro
%macro STORE 3                  ; name, label, register
CODE %1, %2
    dpop rcx
    dpop rax
    mov [rcx], %3
    ret
END_CODE
%endmacro

FETCH "@", fetch, {mov rax}, qword
STORE "!", store, rax
FETCH "l@", l_fetch, {mov eax}, dword
STORE "l!", l_store, eax
FETCH "w@", w_fetch, {movzx eax}, word
STORE "w!", w_store, ax
FETCH "c@", c_fetch, {movzx eax}, byte
STORE "c!", c_store, al

CODE "+!", plus_store
    dpop rcx
    dpop rax
    lock add [rcx], rax         ; Another processor may do the same.
    ret
END_CODE

CODE "move", move               ; from to length --
    dpop rdx
    dpop rdi
    dpop rsi
    test rdx, rdx
    jle .done
    ccall memmove
.done:
    ret
END_CODE

CODE "fill", fill               ; address length byte --
    dpop rax
    dpop rcx
    dpop rdi
    test rcx, rcx
    jle .done
    rep stosb
.done:
    ret
END_CODE

; Registers of devices that are at ports instead of in memory. pci.fs needs these two before the
; assembler is there, and common/language/code-words.fs has those for fewer bits.
CODE "port-l@", port_l_fetch, FIRST_ONLY    ; port -- n
    mov rdx, [rbp]
    xor eax, eax
    in eax, dx
    mov [rbp], rax
    ret
END_CODE

CODE "port-l!", port_l_store, FIRST_ONLY    ; n port --
    dpop rdx
    dpop rax
    out dx, eax
    ret
END_CODE
