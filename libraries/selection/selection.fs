\ What is selected lies between two spots. A spot is a number that stands for a place between two characters, and is larger for a place
\ further down. What else the numbers mean is up to the window.

-1 value select-from                     \ where the mouse button went down, or -1
0 value select-to
: selection ( -- start end ) select-from select-to 2dup min -rot max ;
: selected? ( -- flag ) select-from 0< 0=  select-from select-to <>  and ;
: select-nothing ( -- ) -1 to select-from ;

\ ---- The mouse

0 value spot-here                        \ a word: -- spot, under the mouse or the nearest one
0 value scroll-rows                      \ a word: n --, back if N is negative
: selects-with ( spot-word scroll-word -- ) to scroll-rows to spot-here ;
\ A hand is never quite still during a click, so the first few pixels do not count.
4 constant still-pixels
false value dragging
: moved-far? ( -- flag ) mouse-x press-x - abs  mouse-y press-y - abs  max still-pixels > ;
\ Above and below the text, dragging scrolls, and the faster the further away the mouse is.
: scroll-along ( -- )
  mouse-y ry < if ry mouse-y - line-height / 1+ negate scroll-rows execute then
  mouse-y ry rh + >= if mouse-y ry rh + - line-height / 1+ scroll-rows execute then ;
: select-with-mouse ( focus -- ) \ in the rectangle of the text, which then gets this focus
  mouse-pressed hover? and if
    to focus  false to dragging  spot-here execute dup to select-from to select-to exit
  then drop
  held? select-from 0< 0= and 0= if exit then
  moved-far? if true to dragging then
  dragging if scroll-along  spot-here execute to select-to then ;

\ ---- Copying. While something is selected, Ctrl-C is a key.

0 value copying                          \ what COPIES-AT has been told
: tell-copies ( focus -- ) \ in each frame
  selected? 0= if drop 0 then  dup copying = if drop exit then  dup to copying copies-at ;

memory: copied  0 value copied-length
: copy-nothing ( -- ) 0 to copied-length ;
: add-copied { text length -- }
  copied-length length + copied need-memory copied-length +  text swap length move
  length +to copied-length ;
create copied-char 1 allot
: add-copied-char ( char -- ) copied-char c!  copied-char 1 add-copied ;
: clip-copied ( -- ) copied-length if copied memory-at @ copied-length clip! then ;
