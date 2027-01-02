\ Selecting text with the mouse and copying it, in windows whose text cannot be typed, such as the output of the Forth window, a web
\ page or an entry of the help. The editor and the hex editor have a cursor, and select with that.

default-words file-words internals ui-words internals gui-words internals
part selection-words

include libraries/selection/selection.fs
include libraries/selection/rows.fs
