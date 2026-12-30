; Tasks. Most of the work is done by task.c, and the rest by system/tasks.fs.

CWORD "start-task", w_start_task
CWORD "pause", w_pause
CWORD "stop-task", w_stop_task
CWORD "wait-turn", w_wait_turn
CWORD "check-stop", w_check_stop
VALUE "this-task", this_task, task
ADDRESS "first-task", first_task, main_task
ADDRESS "key-task", key_task, key_task
ADDRESS "ui-task", ui_task, ui_task
ADDRESS "takes-ctrl-c", takes_ctrl_c, input_takes_control_c

; Prevents switching until the definition that it is at the start of ends. For
; that, it puts the address of ALONE_ENDS below everything that the definition
; will put on the return stack, so EXIT gets there first.
INNER "alone", alone, COMPILE_ONLY
    mov rax, [task]
    inc qword [rax + TASK_ALONE]
    lea rax, [alone_ends]
    rpush rax
    ret
END_CODE

INNER "(alone-ends)", alone_ends, COMPILE_ONLY
    mov rax, [task]
    dec qword [rax + TASK_ALONE]
    jnz .done
    mov al, [turn_owed]
    or [attention], al
.done:
    ret
END_CODE

; The same, but Ctrl-C has to wait as well. For words that would leave the system in
; pieces if they stopped in the middle. They must not run words of the user.
INNER "undisturbed", undisturbed, COMPILE_ONLY
    mov rax, [task]
    inc qword [rax + TASK_ALONE]
    inc qword [rax + TASK_UNDISTURBED]
    lea rax, [undisturbed_ends]
    rpush rax
    ret
END_CODE

INNER "(undisturbed-ends)", undisturbed_ends, COMPILE_ONLY
    mov rax, [task]
    dec qword [rax + TASK_UNDISTURBED]
    jmp do_alone_ends
END_CODE

[section .data]
align 8
alone_ends:
    dq word_alone_ends, word_exit
undisturbed_ends:
    dq word_undisturbed_ends, word_exit
__?SECT?__

; Variables that each task has for itself
TASK_ADDRESS "leaves", leaves, TASK_LEAVES
TASK_ADDRESS "loading", loading, TASK_LOADING
