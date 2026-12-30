\ The keys of an editor. All of this runs in its process, except for NEXT-WINDOW.

false value ed-run-next                  \ run the text after drawing

19 constant key-save  18 constant key-run     \ Ctrl-S and Ctrl-R
15 constant key-open  11 constant key-replace   \ Ctrl-O and Ctrl-K
 6 constant key-find   7 constant key-find-next  \ Ctrl-F and Ctrl-G

: ed-vertical ( lines -- )
  cursor-line + 0 max ed-lines 1- min ed-goal cursor-to ;

: move-cursor ( key -- moved? )
  true swap case
    key-up        of -1 ed-vertical endof
    key-down      of 1 ed-vertical endof
    key-page-up   of 1 ed-rows - ed-vertical endof
    key-page-down of ed-rows 1- ed-vertical endof
    key-left      of ed-cursor 1- 0 max to ed-cursor set-goal endof
    key-right     of ed-cursor 1+ ed-length min to ed-cursor set-goal endof
    key-home      of ed-cursor line-start to ed-cursor set-goal endof
    key-end       of ed-cursor line-end to ed-cursor set-goal endof
    nip false swap
  endcase ;

\ With Shift, moving selects. Without, Left and Right go to that end of the
\ selection.
: selecting-key ( key -- moved? )
  ed-mark 0< if ed-cursor to ed-mark then  unshifted move-cursor ;
: leave-selection ( key -- moved? )
  selection rot case
    key-left  of drop to ed-cursor true endof
    key-right of nip to ed-cursor true endof
    >r 2drop false r>
  endcase
  dup if select-none set-goal then ;
: moving-key ( key -- moved? )
  dup key-shift and if selecting-key exit then
  selected? if dup leave-selection if drop true exit then then
  move-cursor dup if select-none then ;

: changing-key ( key -- )
  case
    key-backspace of
      backspace-step new-step
      selected? 0= if ed-cursor 1- 0 max to ed-mark then
      remove-selection endof
    key-delete of
      delete-step new-step
      selected? 0= if ed-cursor 1+ ed-length min to ed-mark then
      remove-selection endof
    key-enter of typing-step new-step  key-enter ed-type  end-step endof
    9         of typing-step new-step  s"   " ed-replace endof
    key-cut   of ed-cut endof
    key-delete key-shift + of ed-cut endof
    key-paste of ed-paste endof
    key-undo  of ed-undo endof
    key-redo  of ed-redo endof
    dup printable? if typing-step new-step  dup ed-type then
  endcase
  set-goal ;

\ Ctrl-W goes through all texts and then to the Forth window.
: show-text ( editor -- )
  dup show-window  dup to current-editor  text-focus to focus ;
: next-text ( editor | 0 -- editor | 0 ) \ the one after it, or the first
  dup 0=                                 \ whether we have passed it
  max-editors 0 do
    i nth-editor                         \ editor passed? this
    2dup editor-process @ and if nip nip unloop exit then
    2 pick = or
  loop 2drop 0 ;
\ FOCUS is ours as soon as the window has been drawn, so the process has to set it as well.
: next-window ( -- focus )
  caller-editor dup if next-text then
  ?dup if show-text else show-forth then  focus ;
0 1 service next-window
\ A new text, which gets the keys in the same way. The word comes later.
0 value new-text-word
: new-window ( -- focus ) new-text-word execute focus ;
0 1 service new-window
: leave-editor ( -- ) next-window to focus ;
: ed-key ( key -- )
  case
    key-save   of ed-save endof
    key-run    of true to ed-run-next endof
    key-switch of leave-editor endof
    key-copy   of ed-copy endof
    key-open   of job-open file-job endof
    key-find   of start-finding endof
    key-replace of replace-dialog start-search endof
    key-find-next of find-next endof
    dup moving-key if end-step else dup changing-key then
    show-cursor
  endcase ;
