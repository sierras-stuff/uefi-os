\ What the kernel asks the driver of the screen (drivers/graphics/graphics.fs). The answer is 0, or UNSHARED-CANVAS.

0 enum: graphics-show graphics-draw
\ GRAPHICS-SHOW draws a list of commands on a canvas and copies that to the screen. The numbers are the address of the
\ canvas, the scale, the place of the mouse pointer, whether the screen may have changed since the last time, and the
\ address and length of the list.
\ GRAPHICS-DRAW draws a list of commands on the screen. Its number is the scale.
1 constant unshared-canvas               \ The driver does not have that memory.
