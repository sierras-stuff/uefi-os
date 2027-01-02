\ The application Photos. Its words run here in the kernel, so that the tests can use its variables. The end is about the
\ process that a window really has, and about finding the application for a file. The images come from tests/images.
new
include libraries/binary/binary.fs
include libraries/deflate/deflate.fs
include libraries/images/main.fs
include applications/graphics/photos/main.fs
default-words
look-inside driver-words internals binary-words internals image-words internals photo-words internals

\ Names of images
T{ s" a.png" image-name? s" A.B.JPG" image-name? s" x.ico" image-name? s" png" image-name? s" a.pngs" image-name? -> true true true false false }T
T{ s" a." image-name? s" .bmp" image-name? s" " image-name? s" a.jpeg" image-name? s" a.longer" image-name? -> false true false true false }T

\ From one image of a folder to the next, in the order of the names. Other files and folders are left out.
begin-photos
: in-images ( name length -- path length ) s" shared:images/" photo-line place-text  photo-line append-text photo-line count ;
: shows? ( name length -- flag ) in-images photo-name count text= ;
s" grey.jpg" in-images load-photo
T{ photo-wide photo-high photo-kind count s" JPEG" text= fitted? -> 37 21 true true }T
T{ to-next show-step s" grey.png" shows? to-next show-step s" half.jpg" shows? -> true true }T
T{ to-previous show-step s" grey.png" shows? to-first show-step s" colours.bmp" shows? -> true true }T
T{ to-previous show-step s" colours.bmp" shows? photo-status c@ 0<> -> true true }T
T{ to-last show-step s" two.png" shows? to-next show-step s" two.png" shows? -> true true }T
T{ : count-steps 1 to-first show-step begin 0 photo-status c! to-next show-step photo-status c@ 0= while 1+ repeat ; count-steps -> 36 }T

\ A file that is no image can be passed. One that is missing is an error, and the last image stays.
s" shared:b.png" s" shared:a.png" s" no image" 2swap write-file  s" two.png" in-images read-file 2over write-file 2drop
s" shared:a.png" load-photo
T{ photo photo-problem count nip 0> photo-name count s" shared:a.png" text= -> 0 true true }T
T{ to-next show-step photo-wide photo-name count s" shared:b.png" text= -> 37 true }T
s" shared:c.png" ' load-photo catch 2drop
\ expect: error: there is no file of that name
T{ photo 0<> photo-name count s" shared:b.png" text= -> true true }T
delete shared:a.png
delete shared:b.png

\ The size. An image that is too large fits into the window at first, and a small one has its real size.
: pretend ( width height -- ) to photo-high to photo-wide  0 to view-left 0 to view-top whole-photo ;
100 to area-wide 80 to area-high
T{ 400 100 pretend view-step shown-wide shown-high margin-x margin-y -> 262144 100 25 0 27 }T
T{ 40 20 pretend view-step margin-x margin-y -> same-size 30 30 }T
\ Real size shows the middle. Moving the view stops at the edges.
400 400 pretend real-size
T{ view-step view-left view-top fitted? -> same-size 150 160 false }T
T{ 1000 -1000 move-view view-left view-top -7 5 move-view view-left view-top -> 300 0 293 5 }T
\ What is under the mouse stays there, and the sizes stop at 16 times and at the whole image.
: under ( x y -- across down ) view-top + margin-y - view-step * 16 rshift  swap view-left + margin-x - view-step * 16 rshift swap ;
: stays? { n x y | across down -- flag }
  x y under to down to across  n x y zoom  x y under down - abs 2 <  swap across - abs 2 <  and ;
whole-photo real-size
T{ 1 20 30 stays? 1 70 10 stays? -1 20 30 stays? -1 50 40 stays? -> true true true true }T
: many-times ( n -- ) 30 0 do dup 20 30 zoom loop drop ;
T{ 1 many-times view-step fitted? -1 many-times view-step fitting-step = fitted? -> least-step false true true }T
\ On the way, the real size is never left out.
T{ : finds-same 30 0 do 1 middle zoom view-step same-size = if true unloop exit then loop false ; 1234 400 pretend finds-same -> true }T
\ Another size of the window
T{ 400 400 pretend 50 to area-wide fit-photo view-step shown-wide real-size 1000 0 move-view view-left 90 to area-wide fit-photo view-left -> 524288 50 350 310 }T
37 to photo-wide 21 to photo-high

\ Keys, and what the window says
s" colours.png" in-images open-photo
T{ describe-photo s" 37 x 21, PNG, 100%" text= title-text s" Photos: shared:images/colours.png" text= -> true true }T
T{ char + photo-key view-step char 1 photo-key view-step char - photo-key view-step -> 52428 65536 65536 }T
T{ key-right photo-key s" deep.png" shows? key-left photo-key s" colours.png" shows? -> true true }T
T{ make-view part-wide part-high view-pixels l@ photo l@ = char + photo-key make-view part-wide -> 37 21 true 46 }T
\ An image that moves shows its next picture when it is time for that, and asks for a frame then.
s" moving.gif" in-images open-photo
T{ photo-moves 0<> next-picture frame-at uptime - 0 101 within make-view view-pixels 43 4 * + l@ -> true true $ff0000 colour>pixel }T
T{ 0 photo-moves moving-due ! next-picture make-view view-pixels 43 4 * + l@ -> $a000 colour>pixel }T
T{ s" colours.png" in-images open-photo photo-moves -> 0 }T
drop-photo

\ The window in its process, on the canvas. The image is in the middle, and dark pixels are around it.
true canvas
: begin-with-photo ( -- ) begin-photos s" shared:images/colours.png" open-photo ;
' begin-with-photo ' draw-photos open-prepared  photo-frame to focus
: host ( -- host ) ['] draw-photos own-host ;
: there ( xt -- n ) >body host host-process @ get-value ;
: next-frame ( -- )
  0 to top-window  begin-hosts host host-process @ wait-for-process  $123456 0 0 screen-width screen-height box  host show-host add-window-picture  paint-list ;
next-frame next-frame
: frame-value ( n -- n ) cells photo-frame + host host-process @ get-value ;
: corner ( -- x y ) \ of the image on the screen
  0 frame-value 1+  ['] area-wide there 37 - 2/ +  1 frame-value title-height + bar-height +  ['] area-high there 21 - 2/ + ;
s" colours.png" in-images load-photo
T{ corner canvas-place l@ photo l@ = corner 20 + swap 36 + swap canvas-place l@ photo 37 21 * 1- 4 * + l@ = -> true true }T
T{ corner 1- canvas-place l@ corner swap 1- swap canvas-place l@ over = swap behind-photo colour>pixel = -> true true }T
' draw-photos close-window
no-window  0 to focus  false canvas page

\ Which application is for a file. The ending decides, and capitals do not matter.
T{ s" shared:a/b.JPG" application-for s" Photos" text= s" letter" application-for nip s" a.xyz" application-for nip s" png" application-for nip -> true 0 0 0 }T

\ The process of a window
: program ( -- program ) s" Photos" check-application entry-word @ ;
: at-photos { text length out -- j*x }
  s" photo-words internals " photo-line place-text  text length photo-line append-text
  photo-line count program last-window window-process mail  2 out ['] evaluate program last-window window-process in-process ;
true in-desktop !  s" shared:images/half.jpg" s" Photos" open-with
T{ program window-count s" photo-wide photo-high photo 0<>" 3 at-photos -> 1 37 21 true }T
s" shared:images/hole.ico" s" Photos" open-with
T{ program window-count s" photo-wide" 1 at-photos -> 1 16 }T
false in-desktop !
: close-all ( -- ) place-room 0 do i nth-place program window-of? if i nth-place close-window then loop ;
close-all
T{ program window-count -> 0 }T
0 to focus
