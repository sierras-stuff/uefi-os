; Processes. Most of the work is done by process.c, and the rest by system/processes.fs.

CWORD "new-process", w_new_process
CWORD "end-process", w_end_process
CWORD "run-process", w_run_process
CWORD "(run-process)", w_go_on, COMPILE_ONLY
CWORD "copy-to-process", w_copy_to_process
CWORD "copy-from-process", w_copy_from_process
CWORD "process-pages", w_process_pages
CWORD "free-process-pages", w_free_process_pages
CWORD "(report)", w_report, COMPILE_ONLY
ADDRESS "call-handler", call_handler, call_handler
ADDRESS "first-process", first_process, first_process

; In a process, the words that the kernel has to carry out have this as their code.
; The address of the word is in rdi, and the kernel finds the numbers for it with rbp.
VECTOR_CALL     equ 48          ; cpu.h
run_in_kernel:
    int VECTOR_CALL
    ret
ADDRESS "runs-in-kernel", runs_in_kernel, run_in_kernel

; What a process calls when it is done. The kernel looks for it before all others.
CODE "(leave-process)", leave_process, COMPILE_ONLY
    FAIL "this is not a process"
END_CODE
