\ The names of the processes that work for windows, jobs and commands, and ending them by the number of the process. The application
\ Task Manager uses this.

128 buffer: whole-name
: begin-name ( text length -- ) 60 min whole-name place-text ;
: add-to-name ( text length -- ) 60 min whole-name append-text ;
: file-title ( path length -- text length ) \ of an application without a title: the name of its file
  begin 2dup [char] / first-of over < while 2dup [char] / first-of 1+ /string repeat
  2dup [char] . first-of nip ;
: program-title { program -- text length }
  application-count 0 ?do i application entry-word @ program = if i application-title unloop exit then loop
  program program-file count file-title ;

: process-window { process -- xt | 0 }
  app-count 0 ?do
    i app app-word @ own-host dup if host-process @ process = then if i app app-word @ unloop exit then
  loop 0 ;
: window-name { process | xt -- text length kind }
  process process-window to xt
  xt 0= if s" " other-kind exit then
  xt place? 0= if xt word-name window-kind exit then
  process process-program @ program-title begin-name
  xt >body place-shows count dup if s" : " add-to-name add-to-name else 2drop then  whole-name count window-kind ;
' window-name names-processes

: process-job { process -- n | -1 }
  ['] nth-job room-of 0 do i nth-job job-process @ process = if i unloop exit then loop -1 ;
: job-name { process | n -- text length kind }
  process process-job to n  n 0< if s" " other-kind exit then
  s" job " begin-name  n 1+ n>text add-to-name  s" : " add-to-name
  n nth-job dup job-text @ swap job-length @ add-to-name  whole-name count job-kind ;
' job-name names-processes

\ A command of an application, or a word that runs with SAFELY
: command-name-of ( process -- text length kind )
  dup process-program @ ?dup if nip program-title command-kind exit then
  key-reader = if s" safely" command-kind else s" " other-kind then ;
' command-name-of names-processes

\ ---- Ending one

: numbered-process { number -- process | 0 }
  first-process @ begin dup while dup process-number @ number = if exit then process-next @ repeat ;
: may-end? ( process -- flag )
  dup process-window over process-job 0< 0= or  swap key-reader = or 0<> ;
0 value process-to-end                   \ its number, or 0
\ The task of the desktop does this between two frames. A window gets a signal first, as if its x had been clicked, and a command is
\ stopped like with Ctrl-C.
: end-one { process | xt n -- }
  process process-window to xt  process process-job to n
  xt if xt may-close? if xt drop-window then exit then
  n 0< 0= if n remove-job exit then
  process key-reader = if 1 interrupted c! then ;
: end-wanted ( -- )
  alone process-to-end 0= frame-process or if exit then
  process-to-end numbered-process  0 to process-to-end  ?dup if end-one then ;
: end-numbered ( number -- )
  dup numbered-process dup 0= abort" there is no such process"
  may-end? 0= abort" only windows, jobs and commands can be ended"  to process-to-end frame-soon ;
: end-numbered-for ( number -- ) check-commands end-numbered ;
1 0 ' end-numbered-for service-by end-numbered

export end-numbered
