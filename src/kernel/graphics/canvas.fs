\ The kernel's side of drawing. The desktop has a canvas in its process (user/desktop/canvas.fs). The kernel has another one for
\ interfaces of RUN-UI, and leaves the pictures of the windows for the desktop.

\ ---- Drawing without a canvas

: list-request ( -- scale n text length ) screen-scale 1 list-text ;
: draw-and-wait ( -- )
  graphics-driver 0= abort" there is no screen with a driver"
  list-text nip if list-request graphics-draw graphics-driver ask-with 2drop drop then  clear-list ;
' draw-and-wait to draw-list
\ For a process, without waiting, as the kernel cannot wait for one process while it works for another.
: draw-for-caller ( -- )
  list-text nip 0= if exit then
  list-request make-request graphics-draw graphics-driver false this-task post 0= if not-yet then ;
: box-for ( colour x y width height -- ) alone canvas? if (box) exit then  clear-list (box) draw-for-caller ;
: draw-text-for ( text length colour x y -- )
  alone >r >r >r borrow r> r> r>
  canvas? if (draw-text) exit then  clear-list (draw-text) draw-for-caller ;
5 0 ' box-for service-by box
5 0 ' draw-text-for service-by draw-text

\ ---- The canvas of the kernel

\ A window that the kernel draws gets a list of its own, like a process, so OTHER-AREA has the other one of the two.
area-size buffer: other-area  other-area area-size erase
false value window-list?                 \ whether BOX and DRAW-TEXT add to that of a window
: swap-cells ( address address -- ) 2dup @ swap @ rot ! swap ! ;
: swap-both ( offset -- ) dup area + swap other-area + swap-cells ;
: switch-lists ( -- )
  0 canvas-pixels swap-both  0 list-start swap-both  0 list-end swap-both  0 list-limit swap-both
  window-list? 0= to window-list? ;
\ For what has to reach the canvas even then. The flag says what to go back to.
: to-canvas ( -- flag ) window-list? dup if switch-lists then ;
: from-canvas ( flag -- ) window-list? <> if switch-lists then ;

: use-canvas ( flag -- )
  dup canvas-in-use @ <> if clear-list then
  canvas-in-use !  true to redraw ;      \ Text may have changed the screen.
: canvas ( flag -- )
  alone >bool { flag }
  flag area canvas-pixels @ 0= and if
    graphics-driver 0= abort" there is no screen with a driver"  screen-scale new-canvas
  then flag use-canvas ;
\ The same for the desktop, whose canvas is in its process. What BOX draws in the kernel meanwhile does not get to the screen.
: desktop-has-screen ( -- ) alone true use-canvas ;
: show ( -- ) \ the canvas, with the mouse pointer on top
  undisturbed
  canvas? area canvas-pixels @ 0<> and 0= if exit then
  mouse drop show-at ;

\ Another scale. What has been drawn in this frame is lost, so the next one has to follow soon.
: change-scale ( n -- )
  undisturbed { scale | old window? -- }
  to-canvas to window?  area canvas-pixels @ to old
  old if scale new-canvas then
  scale use-scale  clear-list  true to redraw
  old if old unshare-memory then
  scale set-console-scale  window? from-canvas ;

\ ---- Pictures of windows (common/graphics/pictures.fs). The kernel leaves one at a time for the desktop, which adds it to its
\ canvas. All of them are valid.

0 value left-picture  0 value left-length
0 value left-process                     \ has the pixels of its images. It is 0 for the kernel.
: leave-picture ( address length process -- ) to left-process to left-length to left-picture ;
: no-picture ( -- ) 0 to left-length ;
: picture-length ( -- n ) left-length ;
: copy-picture ( address -- ) left-picture swap left-length move ;

\ The pixels of an image are in the memory of the window, which the desktop cannot read. So the kernel copies them, but only
\ for a command that is in the picture.
: left-image { offset | at -- command }
  begin at offset < at left-length < and while  left-picture at + command-size l@ +to at  repeat
  at offset =  at left-length < and if left-picture at + command-length l@ image-length = else false then
  0= abort" there is no such image"  left-picture at + ;
: copy-own-rows { source row target target-row bytes rows -- }
  rows 0 ?do  source i row * +  target i target-row * +  bytes move  loop ;
\ If the process does not have the memory any more, the image is left out. That can happen to a window that is late,
\ as its last picture stays.
: copy-image { offset pixels | command -- } \ to the canvas with these pixels
  offset left-image to command
  command image-source @  command image-row @
  pixels command command-y l@ area canvas-row @ * + command command-x l@ 4 * +  area canvas-row @
  command command-width l@ 4 *  command command-height l@
  left-process 0= if copy-own-rows exit then
  left-process process-exists? if left-process copy-rows drop else 2drop 2drop 2drop then ;

\ Which process may draw on the screen, and get these pictures. Numbers of processes are not used again, as addresses are.
0 value drawing-process                  \ its number, or 0
: may-draw? ( sender -- flag ) dup 0= swap drawing-process = or ;
1 1 service may-draw?
: check-drawing ( -- ) caller process-number @ may-draw? 0= abort" this process cannot use the screen" ;
: picture-length-for ( -- n ) check-drawing picture-length ;
: copy-picture-for ( address -- ) check-drawing  left-picture swap left-length to-caller ;
: copy-image-for ( offset pixels -- )
  check-drawing  dup area canvas-row @ screen-height * caller has-shared? 0= abort" that is no canvas"  copy-image ;
0 1 ' picture-length-for service-by picture-length
1 0 ' copy-picture-for service-by copy-picture
2 0 ' copy-image-for service-by copy-image

\ The picture of a window that the kernel draws. One list is enough for all of them, as the desktop takes each picture
\ at once. Every picture of a process fits there. What does not fit is missing once, as the list then grows.
0 value window-list-start  0 value window-list-bytes  false value window-list-full?
: grow-window-list ( -- )
  window-list-bytes picture-bytes max 2* { bytes | new }
  bytes 4096 / pages to new  new 0= if exit then
  window-list-bytes if window-list-start window-list-bytes 4096 / free-pages then
  new to window-list-start  bytes to window-list-bytes ;
: use-window-list ( -- )
  no-picture
  window-list-bytes 0= window-list-full? or if grow-window-list  false to window-list-full? then
  window-list-bytes 0= abort" there is not enough memory"
  0 other-area canvas-pixels !
  window-list-start other-area list-start !  window-list-start other-area list-end !
  window-list-start window-list-bytes + longest-command - other-area list-limit !  switch-lists ;
: draw-window ( i*x xt -- j*x full? ) \ runs the word, and leaves what it draws as a picture
  alone use-window-list { word | scale thrown length }
  screen-scale to scale
  word catch to thrown
  true from-canvas  list-text to length drop  area list-end @ area list-limit @ u< 0= to window-list-full?
  false from-canvas  thrown throw
  \ With another scale, the picture could go over the edges of the canvas.
  screen-scale scale = if window-list-start length 0 leave-picture then
  window-list-full? ;
: copy-to-window { address length -- } \ adds all of a picture to that of the window
  address area list-end @ length move  length area list-end +! ;

\ ---- The driver. If there is none, the computer has no screen, and nothing uses the words above.
: take-screen ( server -- ) graphics-driver if drop exit then  to graphics-driver make-list ;
' take-screen s" screen" driver-jobs add-name

export canvas desktop-has-screen show draw-window copy-to-window no-picture to-canvas from-canvas
