\ The dialogs of an editor: Find, Replace, and Go to line. They are small windows that its
\ process draws after its own. Unlike the dialogs of ASK, they do not block other work.

\ Keys

: field-enter ( -- )
  ed-dialog line-dialog = if go-to-line exit then
  focus replace-field = if replace-next else find-next then ;
: other-field ( -- )
  ed-dialog replace-dialog = if
    focus find-field = if replace-field else find-field then to focus
    false to find-fresh
  then ;
\ Those that are not for the text in the field
: find-key ( key -- taken? )
  true swap case
    key-enter     of field-enter endof
    9             of other-field endof
    key-down      of find-next endof
    key-up        of find-previous endof
    key-escape    of close-ed-dialog endof
    key-find      of ed-dialog find-dialog = if find-next else start-finding then endof
    key-replace   of replace-dialog open-ed-dialog endof
    key-find-next of find-next endof
    key-undo      of ed-undo show-cursor endof
    key-redo      of ed-redo show-cursor endof
    key-open      of job-open file-job endof
    key-save      of ed-save endof
    key-run       of true to ed-run-next endof
    key-switch    of leave-editor endof
    nip false swap
  endcase ;

\ Typing in the field finds at once.
: typed-in-field ( key -- )
  find-fresh if
    dup printable? over key-paste = or if find-field clear-field then
    false to find-fresh
  then
  find-typed ;
: dialog-focus? ( -- flag )
  focus find-field =  focus replace-field = or  focus line-field = or ;
: dialog-keys ( -- )
  ui-key 0= dialog-focus? 0= or if exit then
  ui-key dup find-key if drop false to find-fresh else
    focus find-field = if typed-in-field else focus to field edit-field then
  then 0 to ui-key ;

\ The windows

\ A field would take the focus if nothing has it. Only the Forth window may do that.
: dialog-field ( field x y width -- )
  focus >r  focus 0= if editor-frame to focus then
  text-field drop
  r> 0= focus editor-frame = and if 0 to focus then ;
: draw-find-field ( x y width -- )
  >r >r >r focus find-field r> r> r> dialog-field
  find-field <> focus find-field = and if       \ it was clicked
    selection drop to find-from  false to find-fresh then ;
: draw-status ( y -- ) >r ed-status count 36 min 16 r> label ;

: draw-find-dialog ( -- )
  16 16 592 draw-find-field
  s" Next" 16 60 100 32 button if find-next then
  s" Previous" 126 60 160 32 button if find-previous then
  104 draw-status ;
: draw-replace-dialog ( -- )
  s" Find" 16 24 label  144 16 464 draw-find-field
  s" Replace" 16 64 label  replace-field 144 56 464 dialog-field
  s" Next" 16 100 100 32 button if find-next then
  s" Replace" 126 100 144 32 button if replace-next then
  s" Replace all" 280 100 208 32 button if replace-all then
  144 draw-status ;
: draw-line-dialog ( -- )
  s" Line" 16 24 label  line-field 144 16 160 dialog-field
  s" Go" 320 16 80 32 button if go-to-line then ;

: dialog-kind ( -- title length height xt )
  ed-dialog case
    find-dialog    of s" Find" 132 ['] draw-find-dialog endof
    replace-dialog of s" Replace" 172 ['] draw-replace-dialog endof
    line-dialog    of s" Go to line" 64 ['] draw-line-dialog endof
  endcase ;
\ CLOSED must keep what it says about the window of the text.
: draw-ed-dialog ( -- )
  ed-dialog no-dialog = if exit then
  closed >r false to closed
  dialog-kind >r title-height + dialog-place window-height !
  dialog-place window  r> execute
  closed if close-ed-dialog then  r> to closed ;
