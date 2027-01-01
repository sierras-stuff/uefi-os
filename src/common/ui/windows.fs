\ "x y width height window: name" creates a window. A program at the prompt does this in the kernel, and a process draws the
\ window (user/ui/windows.fs).

structure                                \ the place of a window, and its size
  cell: window-x
  cell: window-y
  cell: window-width
  cell: window-height
end-structure window-size
\ After these, it has the same values once more: while it fills the screen, those that it will return to. The width is 0
\ there at other times.
: window-normal ( window -- address ) window-size + ;
\ The last two say how much of the width and the height is missing because the screen is too small, for a larger one.
: window-cut-width  ( window -- address ) window-size 2* + ;
: window-cut-height ( window -- address ) window-cut-width 8 + ;
: window: ( x y width height "name" -- )
  create 2swap swap , , swap , ,  here window-size 16 + dup allot erase ;
: maximised? ( window -- flag ) window-normal window-width @ 0<> ;

export window: window-width window-height
