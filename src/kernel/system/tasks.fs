\ Tasks. Switching between them, starting and stopping is in task.c.

\ The parts of a task. See struct task in internal.h.
  0 offset: task-sp                      \ while it is not running
  8 offset: task-rp
 16 offset: task-ip
 24 offset: task-stack-base
 32 offset: task-source
 72 offset: task-list                    \ its current wordlist
 80 offset: task-error-place
 96 offset: task-alone
128 offset: task-next                    \ they form a ring
136 offset: task-word                    \ what it was started with, or 0
144 offset: task-return-base
160 offset: task-kernel-sp               \ while it is not running
168 offset: task-kernel-guard            \ the kernel stack is from here
176 offset: task-kernel-top              \ to here
184 offset: task-defining
336 offset: task-away                    \ not 0 while another processor runs it

: task-exists? ( task -- flag )
  alone this-task begin                  \ task other
    2dup = if 2drop true exit then
    task-next @ dup this-task =
  until 2drop false ;

: tasks ( -- ) \ in the order of their turns
  alone this-task begin
    cr ." $" dup base @ swap hex 0 u.r base ! ." : "
    dup task-word @ ?dup if .word else ." the first task" then
    dup this-task = if ."  (running)" then
    dup task-away @ if ."  (on another processor)" then
    task-next @ dup this-task =
  until drop cr ;

\ Between the words of this loop, Ctrl-C can stop it. In a process, SLEEP-UNTIL is a service.
: sleep-until ( time -- ) begin dup uptime > while wait-turn repeat drop ;
: ms ( n -- ) uptime + sleep-until ;

forth-list move-words ms
export task-exists? tasks sleep-until
