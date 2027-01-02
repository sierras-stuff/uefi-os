\ The image, and which part of it is visible at which size

0 value photo                            \ its pixels, or 0
0 value photo-wide  0 value photo-high
create photo-kind 8 allot                \ such as JPEG
create photo-problem 80 allot  0 photo-problem c!        \ why there is none
false value photo-damaged?
0 value photo-moves                      \ for an image that moves, or 0
0 value photo-number                     \ counts them, for SHOWN-VIEW

600 value area-wide  400 value area-high \ the room for it in the window
true value fitted?                       \ whether it changes its size with the window
same-size value view-step                \ The scale: how many pixels become one, in units of 1/65536
0 value view-left  0 value view-top      \ what is hidden at the left and above, in pixels of the screen
4096 constant least-step                 \ 16 times as large

: shown-wide ( -- n ) photo-wide view-step scaled ;      \ all of the image, also what is hidden
: shown-high ( -- n ) photo-high view-step scaled ;
: margin-x ( -- n ) area-wide shown-wide - 2/ 0 max ;    \ A small image is in the middle.
: margin-y ( -- n ) area-high shown-high - 2/ 0 max ;
: keep-in-photo ( -- )
  view-left  shown-wide area-wide - min 0 max to view-left
  view-top  shown-high area-high - min 0 max to view-top ;
: fitting-step ( -- step ) photo-wide photo-high area-wide area-high step-for same-size max ;     \ Small images stay small.
: fit-photo ( -- ) \ after another size of the window, or another image
  photo 0= if exit then
  fitted? if fitting-step to view-step then  keep-in-photo ;

\ The place X Y of the area still shows the same part afterwards.
: change-step { step x y | across down -- }
  view-left x + margin-x - view-step * to across  view-top y + margin-y - view-step * to down
  step least-step max fitting-step min to view-step
  view-step fitting-step = to fitted?
  across view-step / x - margin-x + to view-left  down view-step / y - margin-y + to view-top
  keep-in-photo ;
: middle ( -- x y ) area-wide 2/ area-high 2/ ;
: past-same-size { old new -- step } \ stops at the real size on the way
  old same-size > new same-size < and  old same-size < new same-size > and or if same-size else new then ;
: zoom { n x y -- } \ N is 1 for larger and -1 for smaller
  photo if view-step dup n 0> if 4 5 */ else 5 4 */ 1+ then past-same-size  x y change-step then ;
: real-size ( -- ) photo if same-size middle change-step then ;
: whole-photo ( -- ) true to fitted? fit-photo ;
: move-view ( x y -- ) +to view-top +to view-left  photo if keep-in-photo then ;

\ ---- What is on the screen is calculated only after a change.

0 value view-pixels  0 value view-pages
: need-view { count | more -- } \ memory for so many pixels
  count 4 * 4095 + 4096 / to more
  more view-pages > 0= if exit then
  view-pages if view-pixels view-pages free-pages  0 to view-pages then
  more pages to view-pixels  view-pixels 0= abort" there is not enough memory for the image"
  more to view-pages ;
6 cells constant view-bytes
create shown-view view-bytes allot       \ what VIEW-PIXELS has: the image, the scale, and which part
create new-view view-bytes allot
: part-wide ( -- n ) shown-wide area-wide min ;
: part-high ( -- n ) shown-high area-high min ;
: describe-view ( -- )
  photo-number new-view !  view-step new-view cell+ !  view-left new-view 2 cells + !  view-top new-view 3 cells + !
  part-wide new-view 4 cells + !  part-high new-view 5 cells + ! ;
: make-view ( -- )
  describe-view  new-view view-bytes shown-view view-bytes text= if exit then
  part-wide part-high * need-view
  photo photo-wide photo-high  view-step view-left view-top  view-pixels part-wide part-high  scale-image
  new-view shown-view view-bytes move ;

: next-picture ( -- ) \ of an image that moves
  photo-moves 0= if exit then
  photo-moves move-on if 1 +to photo-number then
  photo-moves until-next if frame-in then ;

\ ---- Another image

: drop-photo ( -- ) photo-moves end-moving  0 to photo-moves  photo photo-wide photo-high free-image  0 to photo ;
: load-photo { name length | text size -- } \ A file that is no image is not an error here, so that one can go on to the next.
  name length read-file to size to text
  drop-photo  1 +to photo-number  name length photo-name place-text
  text size image-kind photo-kind place-text
  text size decode-image to photo-high to photo-wide to photo
  text size photo photo-wide photo-high moving-image to photo-moves  text size free-file
  image-damaged? to photo-damaged?  photo if s" " else problem then photo-problem place-text
  0 to view-left  0 to view-top  whole-photo ;
