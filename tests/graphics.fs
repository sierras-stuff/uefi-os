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

\ On a canvas, nothing changes on the screen before SHOW.
true canvas
T{ $654321 900 700 pixel 900 700 at $654321 = show 900 700 at -> false $654321 }T
false canvas page
