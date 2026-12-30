; Low-level CPU entry points that cannot be written in C.
bits 64
default rel

extern kernel_main
extern interrupt_dispatch

; Must match cpu.h.
%define VECTOR_COUNT 50
%define FRAME_CS 18 * 8            ; offset in struct interrupt_frame

section .text

; void enter_kernel(const struct boot_info *info)
; Leaves the firmware's stack for that of the kernel.
global enter_kernel:function hidden
enter_kernel:
    cli
    cld
    lea rsp, [stack_top]
    xor ebp, ebp
    call kernel_main
    ud2

; void restart_stack(void (*function)(void))
; Forgets everything on the kernel stack, then calls a function that must not
; return.
global restart_stack:function hidden
restart_stack:
    lea rsp, [stack_top]
    xor ebp, ebp
    call rdi
    ud2

; void switch_stack(uint64_t **old, uint64_t *new)
; Goes on where the new stack was left. Returns when something switches back. C
; functions expect only these registers to survive a call.
global switch_stack:function hidden
switch_stack:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    mov [rdi], rsp
    mov rsp, rsi
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret

; void load_gdt(const void *descriptor, uint16_t code, uint16_t data,
;               uint16_t tss)
global load_gdt:function hidden
load_gdt:
    lgdt [rdi]
    mov ds, dx
    mov es, dx
    mov fs, dx
    mov gs, dx
    mov ss, dx
    ltr cx
    ; CS can only be changed by a far transfer: turn this return into one.
    pop rax
    movzx esi, si
    push rsi
    push rax
    retfq

; One stub per interrupt vector. Each leaves the stack in the same shape: vector
; number on top of an error code (zero when the CPU does not supply one).
%assign i 0
%rep VECTOR_COUNT
stub_%+i:
  %if !(i == 8 || (i >= 10 && i <= 14) || i == 17 || i == 21 || i == 29 || i == 30)
    push 0
  %endif
    push i
    jmp save_and_dispatch
  %assign i i+1
%endrep

; Builds a struct interrupt_frame (cpu.h) and passes it to C.
save_and_dispatch:
    push rax
    push rbx
    push rcx
    push rdx
    push rsi
    push rdi
    push rbp
    push r8
    push r9
    push r10
    push r11
    push r12
    push r13
    push r14
    push r15
    cld
    ; In user mode, other page tables are in use, which lack most of the kernel. These
    ; stacks are in both.
    test byte [rsp + FRAME_CS], 3
    jz .dispatch
    mov rax, [kernel_tables]
    mov cr3, rax
.dispatch:
    mov rdi, rsp
    call interrupt_dispatch
; Expects the page tables to go on with in rax, or 0 for those of the kernel.
restore_and_return:
    test rax, rax
    jz .restore
    mov cr3, rax
.restore:
    pop r15
    pop r14
    pop r13
    pop r12
    pop r11
    pop r10
    pop r9
    pop r8
    pop rbp
    pop rdi
    pop rsi
    pop rdx
    pop rcx
    pop rbx
    pop rax
    add rsp, 16             ; vector and error code
    iretq

; void enter_user_mode(struct interrupt_frame *frame, uint64_t tables, uint64_t *kernel_sp)
; Goes on in user mode with the registers in the frame and these page tables, which need to have
; the frame. Returns when interrupt_dispatch makes its frame return to leave_user_mode, with the
; stack pointer that this has stored. Interrupts have to be off.
global enter_user_mode:function hidden
enter_user_mode:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    mov [rdx], rsp
    mov rsp, rdi
    mov rax, rsi
    jmp restore_and_return

global leave_user_mode:function hidden
leave_user_mode:
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret

section .bss.cpu nobits alloc noexec write align=8
global kernel_tables:data hidden
kernel_tables: resq 1

section .data
align 8
global interrupt_stubs:data hidden
interrupt_stubs:
%assign i 0
%rep VECTOR_COUNT
    dq stub_%+i
  %assign i i+1
%endrep

section .bss
; paging.c unmaps the guard page, so that a stack overflow faults instead of
; overwriting other data.
alignb 4096
global stack_guard:data hidden
stack_guard:
    resb 4096
    resb 64 * 1024
global stack_top:data hidden
stack_top:

; PE base relocation block with two no-op entries.
section .reloc progbits alloc noexec nowrite align=4
    dd 0, 12
    dw 0, 0

section .note.GNU-stack progbits noalloc noexec nowrite
