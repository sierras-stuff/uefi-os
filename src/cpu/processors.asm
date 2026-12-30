; What another processor runs when it starts. It begins like the first PC, in 16-bit mode, and
; has to get to the 64-bit mode of the kernel.
default rel

extern starting_processor
extern processor_main

; Must match cpu.c.
%define CODE_SELECTOR 0x08
%define DATA_SELECTOR 0x10
%define CODE32_SELECTOR 0x18

%define CR0_PROTECTED 1
%define MSR_EFER 0xc0000080

section .rodata

; processors.c copies this to a page in the first MiB, as only that can be reached at first,
; and fills in what is at the end. Addresses are therefore offsets from the start of the page.
%define AT(label) (label - start_code)

align 16
global start_code:data hidden
global start_code_end:data hidden
start_code:
bits 16
    cli
    cld
    mov ax, cs
    mov ds, ax
    xor ebx, ebx
    mov bx, ax
    shl ebx, 4                      ; the address of the page
    o32 lgdt [AT(gdt_register)]
    mov eax, cr0
    or al, CR0_PROTECTED
    mov cr0, eax
    jmp far dword [AT(protected_pointer)]

bits 32
protected:
    mov ax, DATA_SELECTOR
    mov ds, ax
    mov es, ax
    mov ss, ax
    ; 64-bit mode begins when paging is turned on, with the page tables of the kernel.
    mov eax, [ebx + AT(first_cr4)]
    mov cr4, eax
    mov eax, [ebx + AT(page_tables)]
    mov cr3, eax
    mov ecx, MSR_EFER
    mov eax, [ebx + AT(efer)]
    xor edx, edx
    wrmsr
    mov eax, [ebx + AT(cr0_value)]
    mov cr0, eax
    jmp far dword [ebx + AT(long_pointer)]

bits 64
long_mode:
    mov ebx, ebx                    ; clears the upper half
    mov rax, [rbx + AT(cr4_value)]
    mov cr4, rax
    jmp [rbx + AT(entry)]

align 8
gdt:
    dq 0
    dq 0x00af9b000000ffff           ; 64-bit code
    dq 0x00cf93000000ffff           ; data
    dq 0x00cf9b000000ffff           ; 32-bit code
gdt_end:

; struct start_data in processors.c
align 8
global start_data:data hidden
start_data:
entry:             dq 0
cr4_value:         dq 0
page_tables:       dd 0
cr0_value:         dd 0
first_cr4:         dd 0
efer:              dd 0
protected_pointer: dd AT(protected)     ; processors.c adds the address of the page to these
                   dw CODE32_SELECTOR
long_pointer:      dd AT(long_mode)
                   dw CODE_SELECTOR
gdt_register:      dw gdt_end - gdt - 1
                   dd AT(gdt)
start_code_end:

section .text
bits 64
; Goes on here, in the kernel, and gets a stack.
global processor_entry:function hidden
processor_entry:
    mov rdi, [starting_processor]
    mov rsp, [rdi]
    xor ebp, ebp
    call processor_main
    ud2

; void *run_code(void *code, void *sp)
; Calls machine code as RUN_USER in interpreter.asm does, but without the registers of the
; interpreter. Takes and returns the data stack.
global run_code:function hidden
run_code:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    sub rsp, 8                      ; aligns the stack
    mov rbp, rsi
    call rdi
    cld
    mov rax, rbp
    add rsp, 8
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret

section .note.GNU-stack progbits noalloc noexec nowrite
