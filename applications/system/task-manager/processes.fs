\ The command PROCESSES, which prints the table of the Task Manager.

default-words system-words internals file-words internals driver-words internals ui-words internals gui-words internals
task-manager-words internals

: show-row ( row -- )
  s" " row-text place-text  dup row-processor @ processor-text 3 add-right
  dup row-cycles @ time-text 11 add-right  dup row-pages @ memory-text 11 add-right
  row-text count type 2 spaces  row-name count type cr ;
: show-processes ( -- ) \ with the time since the start, as there is only one list
  by-time to row-order  update-rows
  cr ." CPU       time     memory  name" cr  row-count 0 ?do i nth-sorted show-row loop ;

export show-processes
