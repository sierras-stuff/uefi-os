; Time, pages of memory, the screen, and what drivers in Forth need

RESULT "uptime", uptime, uptime_ms

; Registers of devices that are not in memory but at ports, for 8, 16 and 32 bits
%macro PORT_FETCH 3             ; name, label, register
CODE %1, %2                     ; port -- n
    mov rdx, [rbp]
    xor eax, eax
    in %3, dx
    mov [rbp], rax
    ret
END_CODE
%endmacro
%macro PORT_STORE 3
CODE %1, %2                     ; n port --
    dpop rdx
    dpop rax
    out dx, %3
    ret
END_CODE
%endmacro
PORT_FETCH "port-c@", port_c_fetch, al
PORT_STORE "port-c!", port_c_store, al
PORT_FETCH "port-w@", port_w_fetch, ax
PORT_STORE "port-w!", port_w_store, ax
PORT_FETCH "port-l@", port_l_fetch, eax
PORT_STORE "port-l!", port_l_store, eax

; Counts so fast that nobody can tell what the lowest digits will be.
CODE "cycles", cycles           ; -- n
    rdtsc
    shl rdx, 32
    or rax, rdx
    dpush rax
    ret
END_CODE

CODE "pages", pages
    mov rdi, [rbp]
    ccall pages_alloc
    mov [rbp], rax
    ret
END_CODE

CODE "free-pages", free_pages   ; address count --
    dpop r14
    dpop r13
    mov rdi, r13
    mov rsi, r14
    ccall pages_in_use
    test al, al
    jz .not_allocated
    mov rdi, r13
    mov rsi, r14
    ccall pages_free
    ret
.not_allocated:
    FAIL "those pages are not allocated"
END_CODE

RESULT "pages-free", pages_free, pages_available

CODE "map-device", map_device   ; address size -- address
    dpop rsi
    mov rdi, [rbp]
    ccall map_device
    mov [rbp], rax
    ret
END_CODE

CODE "acpi-table", acpi_table    ; name n -- table, or 0
    dpop rsi
    mov rdi, [rbp]
    ccall acpi_find_table
    mov [rbp], rax
    ret
END_CODE

%macro SCREEN 3                 ; name, label, offset
CODE %1, %2
    mov rax, [display]
    mov eax, [rax + %3]
    dpush rax
    ret
END_CODE
%endmacro
CODE "screen", screen
    mov rax, [display]
    mov rax, [rax]
    dpush rax
    ret
END_CODE
SCREEN "screen-width", screen_width, FB_WIDTH
SCREEN "screen-height", screen_height, FB_HEIGHT
SCREEN "screen-stride", screen_stride, FB_STRIDE

CODE "checksum", checksum       ; text length -- n, the FNV-1a hash
    dpop rcx
    mov rdx, [rbp]
    mov eax, 2166136261
    test rcx, rcx
    jle .done
.next:
    movzx r8d, byte [rdx]
    xor eax, r8d
    imul eax, eax, 16777619
    inc rdx
    dec rcx
    jnz .next
.done:
    mov [rbp], rax
    ret
END_CODE

CODE "(reboot)", reboot, COMPILE_ONLY
    call cpu_reset
END_CODE
