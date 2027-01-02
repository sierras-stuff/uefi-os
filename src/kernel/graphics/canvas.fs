\ The kernel's side of drawing. The process of the desktop and that of RUN-UI have a canvas (user/ui/canvas.fs). The kernel has
\ another one for commands that use CANVAS and SHOW, and leaves the pictures of the windows for the desktop.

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

: use-canvas ( flag -- )
  dup canvas-in-use @ <> if clear-list then
  canvas-in-use !  true to redraw ;      \ Text may have changed the screen.
: canvas ( flag -- )
  alone >bool { flag }
  flag area canvas-pixels @ 0= and if
    graphics-driver 0= abort" there is no screen with a driver"  screen-scale new-canvas
  then flag use-canvas ;
\ The same for the desktop and for RUN-UI, whose canvas is in a process. What BOX draws in the kernel meanwhile does not get to the screen.
: process-has-screen ( -- ) alone true use-canvas ;
: show ( -- ) \ the canvas, with the mouse pointer on top
  undisturbed
  canvas? area canvas-pixels @ 0<> and 0= if exit then
  mouse drop show-at ;

\ Another scale. What has been drawn in this frame is lost, so the next one has to follow soon.
: change-scale ( n -- )
  undisturbed { scale | old -- }
  area canvas-pixels @ to old
  old if scale new-canvas then
  scale use-scale  clear-list  true to redraw
  old if old unshare-memory then
  scale set-console-scale ;

\ ---- Pictures of windows (common/graphics/pictures.fs). The kernel leaves one at a time for the desktop, which adds it to its
\ canvas. All of them are valid.

0 value left-picture  0 value left-length
0 value left-process                     \ has the pixels of its images
0 enum: in-time delayed hung             \ whether this is only the last picture that the window has made, and for a long time
in-time value picture-state
: leave-picture ( address length process -- ) to left-process to left-length to left-picture  in-time to picture-state ;
: no-picture ( -- ) 0 to left-length  in-time to picture-state ;
: picture-length ( -- n ) left-length ;
\ A command can close the window before the desktop has copied its picture. Then there is nothing to copy.
: copy-picture ( address length -- copied? )
  dup left-length <> if 2drop false exit then  left-picture -rot move  true ;

\ The pixels of an image are in the memory of the window, which the desktop cannot read. So the kernel copies them, but only
\ for a command that is in the picture.
: left-image { offset | at -- command }
  begin at offset < at left-length < and while  left-picture at + command-size l@ +to at  repeat
  at offset =  at left-length < and if left-picture at + command-length l@ image-length = else false then
  0= abort" there is no such image"  left-picture at + ;
\ If the process does not have the memory any more, the image is left out. That can happen to a window that is late,
\ as its last picture stays.
: copy-image { offset pixels | command -- } \ to the canvas with these pixels
  offset left-image to command
  command image-source @  command image-row @
  pixels command command-y l@ area canvas-row @ * + command command-x l@ 4 * +  area canvas-row @
  command command-width l@ 4 *  command command-height l@
  left-process process-exists? if left-process copy-rows drop else 2drop 2drop 2drop then ;

\ Which process may draw on the screen, and get these pictures. Numbers of processes are not used again, as addresses are.
0 value drawing-process                  \ its number, or 0
: may-draw? ( sender -- flag ) dup 0= swap drawing-process = or ;
1 1 service may-draw?  for-any-processor
: check-drawing ( -- ) caller process-number @ may-draw? 0= abort" this process cannot use the screen" ;
: picture-length-for ( -- n ) check-drawing picture-length ;
: picture-state-for ( -- n ) check-drawing picture-state ;
0 1 ' picture-state-for service-by picture-state
: copy-picture-for ( address length -- copied? )
  check-drawing  dup left-length <> if 2drop false exit then  left-picture -rot to-caller  true ;
\ The same goes for its images.
: copy-image-for ( offset pixels -- )
  check-drawing
  left-length 0= if 2drop exit then
  dup area canvas-row @ screen-height * caller has-shared? 0= abort" that is no canvas"  copy-image ;
0 1 ' picture-length-for service-by picture-length
2 1 ' copy-picture-for service-by copy-picture
2 0 ' copy-image-for service-by copy-image

\ ---- The driver. If there is none, the computer has no screen, and nothing uses the words above.
: take-screen ( server -- ) graphics-driver if drop exit then  to graphics-driver make-list ;
' take-screen s" screen" driver-jobs add-name

export canvas process-has-screen show no-picture
