\ The command BACKGROUND, which shows an image behind the windows. The system uses it as well, after the start and when the
\ scale of the screen or the way in which images are placed has changed (kernel/gui/background.fs).

default-words file-words internals ui-words internals gui-words internals image-words internals binary-words internals
part background-words

0 value image  0 value image-wide  0 value image-high    \ the pixels of the file
0 value sheet                            \ the result, in the size of the screen
: some-memory ( width height -- address ) * 4 * bytes>pages pages dup 0= abort" there is not enough memory" ;
: new-sheet ( -- ) \ in the plain colour
  screen-width screen-height some-memory to sheet
  desktop-colour colour>pixel sheet screen-width screen-height * fill-pixels ;
: sheet-row ( x y -- address ) screen-width * + 4 * sheet + ;

\ The image in this scale, in the middle of the screen. What is too wide or too high is cut off, as much on one side as on the other.
: lay { step | wide high left top part-width part-height part -- }
  image-wide step scaled to wide  image-high step scaled to high
  wide screen-width min to part-width  high screen-height min to part-height
  part-width part-height some-memory to part
  image image-wide image-high step  wide part-width - 2/  high part-height - 2/  part part-width part-height scale-image
  screen-width part-width - 2/ to left  screen-height part-height - 2/ to top
  part-height 0 ?do  part i part-width * 4 * +  left top i + sheet-row  part-width 4 * move  loop ;
: across-step ( -- step ) image-wide same-size * screen-width / 1 max ;
: down-step   ( -- step ) image-high same-size * screen-height / 1 max ;
: lay-tiles { | y width -- } \ from the top left corner, in the size of the file
  screen-height 0 ?do
    i image-high mod to y
    screen-width 0 ?do
      image-wide screen-width i - min to width
      y image-wide * 4 * image +  i j sheet-row  width 4 * move
    image-wide +loop
  loop ;
: lay-image ( -- )
  placing-choice case
    0 of across-step down-step min lay endof          \ fill
    1 of across-step down-step max lay endof          \ fit
    2 of image image-wide image-high sheet screen-width screen-height stretch-image endof
    3 of same-size lay endof                          \ centre
    drop lay-tiles 0
  endcase ;
\ A name alone can also be that of a picture of the system: "yuefi.jpg"
: has-disk? ( name length -- flag ) [char] : scan nip 0<> ;
: on-main-disk? ( name length -- flag ) data-drive 0< shared-drive 0< and if 2drop false else file-exists? then ;
create folder-path max-path 1+ allot
: of-system ( name length -- path length ) \ unchanged if there is no such picture
  2dup has-disk? if exit then  2dup on-main-disk? if exit then
  dup 200 > if exit then
  s" backgrounds/" folder-path place-text  2dup folder-path append-text
  folder-path count on-system 2dup file-exists? if 2swap then 2drop ;
: show-background ( name length -- )
  dup 0= if use-background exit then
  of-system { name length }
  name length read-file decode-image  to image-high to image-wide to image
  image 0= abort" this file is not an image that can be shown"
  new-sheet lay-image  sheet screen-width screen-height name length give-background ;

export show-background
