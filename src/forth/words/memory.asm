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

; Networks send the highest byte of a number first.

CODE "net-w@", net_w_fetch
    mov rcx, [rbp]
    movzx eax, word [rcx]
    xchg al, ah
    mov [rbp], rax
    ret
END_CODE

CODE "net-w!", net_w_store
    dpop rcx
    dpop rax
    xchg al, ah
    mov [rcx], ax
    ret
END_CODE

CODE "net-l@", net_l_fetch
    mov rcx, [rbp]
    mov eax, [rcx]
    bswap eax
    mov [rbp], rax
    ret
END_CODE

CODE "net-l!", net_l_store
    dpop rcx
    dpop rax
    bswap eax
    mov [rcx], eax
    ret
END_CODE

CODE "+!", plus_store
    dpop rcx
    dpop rax
    add [rcx], rax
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
