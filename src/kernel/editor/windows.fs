\ The windows of the editors, which their processes draw

: end-editor ( editor -- )
  alone dup find-host ?dup if drop-host then
  dup editor-process dup @ dup if end-process else drop then  0 swap !
  current-editor = if 0 next-text to current-editor then ;

0 value close-editor                     \ a word that gets the editor whose x was clicked
: host-of { editor | process host -- host } \ makes one if needed
  editor process-of to process  editor find-host to host
  host if host host-process @ process = if host exit then  host drop-host then
  editor ['] draw-editor process new-host ;
: draw-window ( n -- )
  nth-editor dup used? if dup to current-editor then
  dup text-focus focus = if true to copies then
  { editor | host }
  ed-separate if
    editor host-of to host  host show-window-of
    \ If it does not respond, it cannot say whether there is something to save.
    closed host unresponsive? and if editor end-editor exit then
  else draw-editor then
  closed if false to closed editor close-editor execute then ;
' draw-window to draw-editor-window
