\ The images of a page. Each takes lines of its own. A page is shown at once, and its images come one after the other, so the
\ lines are made again when one has arrived.

0 enum: image-waits image-there image-fails
structure
  cell: image-source                     \ the address as it is in the page, which stays in memory as long as this table is used
  cell: image-source-length
  cell: image-state
  cell: image-pixels  cell: image-wide  cell: image-high
  cell: image-moves                      \ for one that moves, or 0
  cell: image-picture                    \ counts its pictures
end-structure web-image-size
32 web-image-size table: web-image
0 value image-count
: find-image { text length | entry -- entry } \ An image that the page has several times is loaded once.
  image-count 0 ?do
    i web-image to entry
    entry image-source @ entry image-source-length @ text length text= if entry unloop exit then
  loop
  image-count ['] web-image need-entry to entry  1 +to image-count
  entry web-image-size erase  text entry image-source !  length entry image-source-length !  entry ;
: free-web-image { entry -- }
  entry image-moves @ end-moving  entry image-pixels @ entry image-wide @ entry image-high @ free-image ;

\ The places of images in the page. The same image can be in several places, with different links and sizes. The places are found
\ again each time that the lines are made, and keep what has been scaled if that is still right.
structure
  cell: place-image
  cell: place-wide  cell: place-high     \ on the screen
  cell: place-link                       \ or 0
  cell: place-step                       \ the scale, for SCALE-IMAGE
  cell: place-scaled                     \ the pixels in the size that is shown, or 0
  cell: place-scaled-wide  cell: place-scaled-high
  cell: place-picture                    \ which picture of an image that moves that is
end-structure image-place-size
32 image-place-size table: image-place
0 value place-count
0 value places-used                      \ the same, but with those that an earlier layout had
: free-scaled { place -- }
  place place-scaled @ place place-scaled-wide @ place place-scaled-high @ free-image  0 place place-scaled ! ;
: forget-images ( -- )
  places-used 0 ?do i image-place dup free-scaled image-place-size erase loop  0 to places-used  0 to place-count
  image-count 0 ?do i web-image free-web-image loop  0 to image-count ;

\ ---- Sizes. The page can say how large an image is, and then there is room for it before it has arrived.

2 constant least-shown                   \ Such small images only count visitors, or are meant as empty space.
: limit-size { wide high most -- wide high } \ with the same proportions
  wide most > if most  high most wide */ 1 max else wide high then ;
\ ASKED-WIDE and ASKED-HIGH are what the page says, or 0. If both are there, the width counts.
: wanted-width { entry asked-wide asked-high -- n }
  asked-wide if asked-wide exit then
  asked-high if entry image-wide @ asked-high entry image-high @ */ 1 max exit then
  entry image-wide @ ;
: step-to-show { entry asked-wide asked-high most -- step }
  entry image-wide @ same-size *  entry asked-wide asked-high wanted-width most min  /  4096 max ;
\ Sets the size of a place. It is 0 if only the text for the image can be shown.
: size-place { entry asked-wide asked-high most place | step -- }
  0 place place-wide !  0 place place-high !
  entry image-state @ image-there = if
    entry asked-wide asked-high most step-to-show to step
    entry place place-image @ <>  step place place-step @ <> or if place free-scaled then
    step place place-step !  entry image-wide @ step scaled most min place place-wide !  entry image-high @ step scaled place place-high !
  then
  entry image-state @ image-waits =  asked-wide 0<> and  asked-high 0<> and if
    asked-wide asked-high most limit-size  place place-high !  place place-wide !
  then
  entry place place-image ! ;

\ ---- The pixels in the size that is shown, which are made when they are drawn for the first time

: scale-place { place | entry wide high address -- }
  place place-image @ to entry
  place place-step @ same-size = if exit then
  place place-scaled @ if
    place place-picture @ entry image-picture @ = if exit then  place free-scaled
  then
  entry image-wide @ place place-step @ scaled to wide  entry image-high @ place place-step @ scaled to high
  wide high * 4 * bytes>pages pages to address  address 0= if exit then
  entry image-pixels @ entry image-wide @ entry image-high @  place place-step @ 0 0  address wide high  scale-image
  entry image-picture @ place place-picture !
  address place place-scaled !  wide place place-scaled-wide !  high place place-scaled-high ! ;
: shown-pixels { place | entry -- address row } \ The address is 0 if there is no memory for it.
  place scale-place  place place-image @ to entry
  place place-step @ same-size = if entry image-pixels @ entry image-wide @ else place place-scaled @ place place-scaled-wide @ then ;
