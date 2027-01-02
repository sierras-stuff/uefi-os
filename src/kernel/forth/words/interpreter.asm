; The inner interpreter: runs words, and does what each kind of word does.

%define OTHER_PROCESSOR_MARK 0x2b   ; Must match cpu.h.
%define PROCESSOR_TASK 112          ; in struct processor, see processors.c
%define PROCESSOR_VISITOR 120
%define PROCESSOR_RECALL 128

; Goes to a label if this is not the first processor.
%macro if_other 1
    mov eax, fs
    cmp eax, OTHER_PROCESSOR_MARK
    je %1
%endmacro

; Gets the address of the task whose words run here. On another processor, struct processor at gs has it.
%macro current_task 1
    if_other %%other
    mov %1, [task]
    jmp %%done
%%other:
    mov %1, [gs:PROCESSOR_TASK]
%%done:
%endmacro

; Notes in the task how far it is, for C functions and for FORGET.
%macro save_registers 0
    current_task rax
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    mov [rax + TASK_IP], rbx
%endmacro

; void execute(struct word *w)
; Runs a word to completion, and returns on the first processor. A definition saves the 0 in rbx as its return
; address, so rbx becomes 0 again when it is done. Words get their own address in
; rdi.
;
; The registers are saved in the task while C runs. It can get back here through
; a word like CATCH, so the saved rbx has to survive that. It is
; also put on the return stack, only so that FORGET finds all the definitions
; there that have yet to go on.
global execute:function hidden
execute:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    mov rax, [task]
    push qword [rax + TASK_IP]
    xor ebx, ebx
    mov rbp, [rax + TASK_SP]
    mov r12, [rax + TASK_RP]
    mov rax, [rax + TASK_IP]
    rpush rax
    call run_words
    if_other .return
.home:
    add r12, 8
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    pop qword [rax + TASK_IP]
    pop r15
    pop r14
    pop r13
    pop r12
    pop rbp
    pop rbx
    ret
.return:                        ; C goes on here, so that has to be the first processor.
    save_registers
    call go_home
    jmp .home

; Runs the word in rdi with the registers of the interpreter, and what it calls, until all of that is done.
; Only rbx is the same afterwards, as well as r12 and r15 if the words are right.
;
; There are two loops, because a task can change to another processor in the middle (see task.c). The one for the
; first processor looks for the end of a turn before each word. The other one looks whether the word needs the
; first processor, as RUN-ON cannot know what EXECUTE will get either.
run_words:
    push rbx
    xor ebx, ebx
    if_other .run_there
.run:
    call [rdi + WORD_CODE]
..@after_word:
    test rbx, rbx
    jz .done
.next:
    cmp byte [attention], 0
    jne .attend
.go:
    mov rdi, [rbx]
    add rbx, 8
    call [rdi + WORD_CODE]
    test rbx, rbx
    jnz .next
.done:
    pop rbx
    ret
.attend:
    save_registers
    call attend                 ; can take a while, throw an error, or return on another processor
    if_other .next_there
    jmp .go

.next_there:
    mov rdi, [rbx]
    add rbx, 8
.run_there:
    test byte [rdi + WORD_FLAGS], FIRST_ONLY
    jnz .leave
    cmp byte [gs:PROCESSOR_RECALL], 0
    jne .leave
    call [rdi + WORD_CODE]
    test rbx, rbx
    jz .done
    if_other .next_there        ; The word may have brought the task back.
    jmp .next
.leave:
    push rdi
    push rdi                    ; aligns the stack
    save_registers
    call go_home
    pop rdi
    pop rdi
    test al, al
    jnz .run
    int 48                      ; VECTOR_CALL. processors.c reports the word in rdi.

; cell *execute_elsewhere(struct word *w, cell *sp, cell *rp)
; The same for another processor, which has no task. Takes and returns the data stack.
global execute_elsewhere:function hidden
execute_elsewhere:
    push rbx
    push rbp
    push r12
    push r13
    push r14
    push r15
    sub rsp, 8                  ; aligns the stack
    mov rbp, rsi
    mov r12, rdx
    call run_words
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

; What the kinds of word do. C compares with these addresses.

run_c:
    if_other .other
.here:
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    mov [rax + TASK_IP], rbx
    ccall [rdi + WORD_DOES]
..@load_registers:                ; This name leaves the scope of .other as it is.
    mov rax, [task]
    mov rbp, [rax + TASK_SP]
    mov r12, [rax + TASK_RP]
    mov rbx, [rax + TASK_IP]
    ret
.other:                         ; Only ERROR and THROW get here.
    save_registers
    mov rsi, rbp
    push rdi
    call throw_elsewhere
    pop rdi
    test rax, rax
    jz .here
    mov rbp, rax
    ret

; The same for a function in C that does not access the stacks of Forth: its arguments and its
; result are cells. The body has its address and the number of arguments, up to five. No such
; function may come back here, as EXECUTE would not find the stacks where they are.
run_procedure:
    call take_arguments
    ccall rax
    ret

run_function:
    call take_arguments
    ccall rax
    dpush rax
    ret

; Returns a bool.
run_test:
    call take_arguments
    ccall rax
    flag
    dpush rax
    ret

; Returns the function in rax.
take_arguments:
    mov rax, [rdi + WORD_BODY]
    mov ecx, [rdi + WORD_BODY + 8]
    lea rdx, [.takes]
    jmp [rdx + rcx * 8]
.five:
    dpop r8
.four:
    dpop rcx
.three:
    dpop rdx
.two:
    dpop rsi
.one:
    dpop rdi
.none:
    ret
[section .data]
align 8
.takes: dq .none, .one, .two, .three, .four, .five
__?SECT?__

; A word that the user wrote in assembly. The body has the address of the code.
; That may change the registers of the interpreter.
global run_user:function hidden
run_user:
    push rbx
    push r12
    push r15                    ; This also aligns the stack.
    current_task rax
    mov [rax + TASK_RP], r12    ; for call_forth
    mov [rax + TASK_IP], rbx
    call [rdi + WORD_BODY]
    cld
    pop r15
    pop r12
    pop rbx
    ret

; Runs the word in rdi for the user's machine code, which may have changed the
; direction flag and r12, and may have any number of bytes on the stack.
call_forth:
    cld
    if_other .other
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov rbp, rsp
    and rsp, -16
    call execute
    mov rsp, rbp
    mov rax, [task]
    mov rbp, [rax + TASK_SP]
    ret
.other:
    mov rax, [gs:PROCESSOR_TASK]
    mov r12, [rax + TASK_RP]
    mov rax, rsp
    and rsp, -16
    push rax
    sub rsp, 8
    call run_words
    current_task rax
    mov [rax + TASK_RP], r12
    add rsp, 8
    pop rsp
    ret

global run_definition:function hidden
run_definition:
    rpush rbx
    lea rbx, [rdi + WORD_BODY]
    ret

global run_constant:function hidden
run_constant:
    mov rax, [rdi + WORD_BODY]
    dpush rax
    ret

global run_created:function hidden
run_created:
    add rdi, WORD_BODY
    dpush rdi
    ret

; A part of a structure adds its offset to the address of one.
global run_offset:function hidden
run_offset:
    mov rax, [rdi + WORD_BODY]
    add [rbp], rax
    ret

; Or it takes the address from a value, for structures of which one is the current one. TASK is the value for that of the
; first processor.
global run_part:function hidden
run_part:
    mov rcx, [rdi + WORD_BODY + 8]
    lea rdx, [task]
    cmp rcx, rdx
    je .of_task
    mov rcx, [rcx]
.add:
    add rcx, [rdi + WORD_BODY]
    dpush rcx
    ret
.of_task:
    current_task rcx
    jmp .add

; Takes a number, and gives the address of that entry of a table (common/language/tables.fs). The body has
; the size of an entry, how many are in the table itself, the room with all blocks, whether these are private, and where the blocks are.
; The address is 0 if there is no such entry.
TABLE_SIZE      equ WORD_BODY
TABLE_FIRST     equ WORD_BODY + 8
TABLE_BLOCKS    equ WORD_BODY + 32
MOST_BLOCKS     equ 24
TABLE_ENTRIES   equ TABLE_BLOCKS + 8 * MOST_BLOCKS
BLOCK_ENTRIES   equ 32
global run_table:function hidden
run_table:
    mov rax, [rbp]
    cmp rax, [rdi + TABLE_FIRST]
    jae .in_block
    imul rax, [rdi + TABLE_SIZE]
    lea rax, [rax + rdi + TABLE_ENTRIES]
    mov [rbp], rax
    ret
.in_block:
    ; Block n, from 1, has 2^n times as many as the table, and 2^n - 1 times as many come before it.
    xor edx, edx
    div qword [rdi + TABLE_FIRST]
    inc rax
    bsr rcx, rax
    jz .none
    cmp rcx, MOST_BLOCKS
    ja .none
    btr rax, rcx
    imul rax, [rdi + TABLE_FIRST]
    add rax, rdx
    imul rax, [rdi + TABLE_SIZE]
    mov rcx, [rdi + TABLE_BLOCKS - 8 + rcx * 8]
    test rcx, rcx
    jz .none
    lea rax, [rax + rcx + BLOCK_ENTRIES]
    mov [rbp], rax
    ret
.none:
    mov qword [rbp], 0
    ret

; Enters the wordlist that the word is the name of.
global run_wordlist:function hidden
run_wordlist:
    mov rax, [task]
    mov [rax + TASK_SP], rbp
    mov [rax + TASK_RP], r12
    mov [rax + TASK_IP], rbx
    mov rdi, [rdi + WORD_BODY]
    ccall enter_wordlist
    jmp ..@load_registers
