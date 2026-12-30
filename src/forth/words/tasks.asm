; Tasks. Most of the work is done by task.c.

CWORD "start-task", w_start_task
CWORD "pause", w_pause
CWORD "stop-task", w_stop_task
CWORD "tasks", w_tasks
CWORD "task-exists?", w_task_exists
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

[section .data]
align 8
alone_ends:
    dq word_alone_ends, word_exit
__?SECT?__

; Variables that each task has for itself
TASK_ADDRESS "leaves", leaves, TASK_LEAVES
TASK_ADDRESS "loading", loading, TASK_LOADING
