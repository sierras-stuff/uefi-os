; Time, pages of memory, the screen, the disk, and turning the computer off

CWORD "ms", w_ms
RESULT "uptime", uptime, uptime_ms

CODE "port-c@", port_c_fetch
    mov rdx, [rbp]
    xor eax, eax
    in al, dx
    mov [rbp], rax
    ret
END_CODE

CODE "port-c!", port_c_store
    dpop rdx
    dpop rax
    out dx, al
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

; Sizes are in bytes, and the place on the disk is a sector number.
RESULT "disk-size", disk_size, disk_sectors

%macro DISK 4                   ; name, label, function, message
CODE %1, %2                     ; address bytes sector --
    dpop rdx
    dpop rsi
    dpop rdi
    ccall %3
    test al, al
    jz .failed
    ret
.failed:
    FAIL %4
END_CODE
%endmacro
DISK "disk-read", disk_read, disk_read, "cannot read from the disk"
DISK "disk-write", disk_write, disk_write, "cannot write to the disk"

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

CODE "(shutdown)", shutdown, COMPILE_ONLY
    ccall acpi_power_off
    FAIL "this computer cannot be turned off by software"
END_CODE
