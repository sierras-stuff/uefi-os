\ Drawing on the screen, directly and on a canvas that is shown later.

\ PIXEL ignores places that are not on the screen, and PAGE clears it.
T{ $ff0000 5 6 pixel screen 6 screen-stride * 5 + 4 * + l@ -> $ff0000 }T
T{ $ff0000 900 700 pixel page screen 700 screen-stride * 900 + 4 * + l@ $ff0000 = -> false }T
T{ 1 -1 0 pixel 1 0 screen-height pixel -> }T

\ AT reads a pixel, to see what the words below have drawn.
: at screen-stride * + 4 * screen + l@ ;

\ Boxes, lines and frames are cut off at the edges of the screen, even if their
\ numbers are so large that adding them overflows.
T{ 0 0 10 1 1 box  $ff0000 1 63 lshift 10 -1 5 box  0 10 at -> 0 }T
T{ $123456 -10 -10 20 20 box 9 9 at 10 9 at $123456 = -> $123456 false }T
T{ $123456 100 500 110 505 line 100 500 at 110 505 at 104 502 at -> $123456 $123456 $123456 }T
T{ $123456 100 520 100 520 line 100 520 at 101 520 at $123456 = -> $123456 false }T
T{ $abcdef 300 500 20 10 frame 300 500 at 319 509 at 310 505 at $abcdef = -> $abcdef $abcdef false }T

\ Characters are 16 pixels wide and high, and are cut off in the same way. SAME-AS compares a part of
\ the screen with one that has all of the text. Bytes that are not printable look like a question mark.
: same-as { x y from-x from-y w h | same -- flag }
  true to same
  h 0 do w 0 do x i + y j + at  from-x i + from-y j + at  <> if false to same then loop loop same ;
s" Forth?" $ffcc00 100 600 draw-text  s" Forth?" $ffcc00 -7 600 draw-text
T{ 0 600 107 600 89 16 same-as -> true }T
s" Forth?" $ffcc00 screen-width 25 - screen-height 9 - draw-text
T{ screen-width 25 - screen-height 9 - 100 600 25 9 same-as -> true }T
create odd-text 200 c,  odd-text 1 $ffcc00 400 600 draw-text
T{ 400 600 180 600 16 16 same-as  400 600 164 600 16 16 same-as -> true false }T
\ The console prints at the top, so this line is on its own.
page s" Forth?" $ffcc00 500 -5 draw-text s" Forth?" $ffcc00 100 600 draw-text T{ 500 0 100 605 96 11 same-as -> true }T
T{ s" Forth?" $ffcc00 1 63 lshift 200 draw-text  s" Forth?" $ffcc00 1 63 lshift invert 200 draw-text -> }T
T{ odd-text 0 $ffcc00 5 5 draw-text  odd-text -1 $ffcc00 5 5 draw-text -> }T

\ On a canvas, nothing changes on the screen before SHOW.
true canvas
T{ $654321 900 700 pixel 900 700 at $654321 = show 900 700 at -> false $654321 }T
false canvas page
