; Processes. Most of the work is done by process.c, and the rest by kernel/system/processes.fs.

CWORD "(run-process)", w_go_on, COMPILE_ONLY
CWORD "(report)", w_report, COMPILE_ONLY

; code.c and wordlists.c use these. In a process, they are services.
CWORD "(code-pages)", w_code_pages, COMPILE_ONLY
CWORD "(more-pages)", w_more_pages, COMPILE_ONLY
CWORD "(put-code)", w_put_code, COMPILE_ONLY

; What a process calls when it is done. The kernel looks for it before all others.
CODE "(leave-process)", leave_process, COMPILE_ONLY
    FAIL "this is not a process"
END_CODE
