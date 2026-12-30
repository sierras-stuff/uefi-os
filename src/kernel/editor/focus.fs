\ Ctrl-W goes through all texts and then to the Forth window.
: show-text ( editor -- )
  dup show-window  dup to current-editor  text-focus to focus ;
: next-text { editor | seen this -- editor | 0 } \ the one after it, or the first if it is 0
  editor 0= to seen
  max-editors 0 do
    i nth-editor to this
    seen if this editor-process @ if this exit then then
    this editor = if true to seen then
  loop 0 ;
\ The kernel takes over FOCUS once the window has been drawn, so the process has to set it as well.
: next-window ( -- focus )
  caller-editor dup if next-text then
  ?dup if show-text else show-forth then  focus ;
0 1 service next-window
\ A new text, which gets the keys in the same way. The word comes later.
0 value new-text-word
: new-window ( -- focus ) new-text-word execute focus ;
0 1 service new-window
