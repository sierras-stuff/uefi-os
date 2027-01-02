\ Images that move. DECODE-IMAGE returns the first picture of a GIF. If there are more, MOVING-IMAGE remembers what is needed for
\ the others, and MOVE-ON draws the next one into the same pixels when it is time for that. Only one picture is in memory, as long ones would
\ need too much.

structure
  cell: moving-file  cell: moving-length                 \ a copy of the file
  cell: moving-pixels  cell: moving-wide  cell: moving-high
  cell: moving-saved                     \ what was below the last picture, or 0
  cell: moving-back                      \ the background, as a pixel
  cell: moving-at                        \ the next part of the file
  cell: moving-first                     \ and the one after the header
  cell: moving-plays                     \ how often the pictures still come, with this time, or 0 for no end
  cell: moving-ended
  cell: moving-due                       \ when the next one is shown
  cell: moving-after                     \ what happens to the last one, as in GIF-AFTER
  cell: moving-left  cell: moving-top  cell: moving-part-wide  cell: moving-part-high    \ and where that is
end-structure moving-size

: file-pages ( moving -- n ) moving-length @ bytes>pages ;
: save-pages ( moving -- n ) dup moving-wide @ swap moving-high @ image-pages ;
: end-moving { moving -- } \ also with 0. The pixels stay, as they belong to the image.
  moving 0= if exit then
  moving moving-saved @ dup if moving save-pages free-pages else drop then
  moving moving-file @ moving file-pages free-pages  moving moving-size bytes>pages free-pages ;

: note-picture { moving -- }
  gif-after moving moving-after !  gif-at moving moving-at !  uptime gif-ms + moving moving-due !
  gif-left moving moving-left !  gif-top moving moving-top !  gif-wide moving moving-part-wide !  gif-high moving moving-part-high ! ;
: second-picture? ( -- flag ) read-gif-header  next-picture? if skip-picture next-picture? else false then ;
: moving-image { text length address wide high | new -- moving | 0 } \ for a file, and what DECODE-IMAGE has made of it
  address 0= if 0 exit then
  text length use-bytes  gif? 0= if 0 exit then
  ['] second-picture? catch refused? if false then 0= if 0 exit then
  moving-size bytes>pages pages to new  new 0= if 0 exit then  new moving-size erase
  length bytes>pages pages new moving-file !
  new moving-file @ 0= if new moving-size bytes>pages free-pages 0 exit then
  text new moving-file @ length move  length new moving-length !
  address new moving-pixels !  wide new moving-wide !  high new moving-high !
  image-background colour>pixel new moving-back !
  read-gif-header  gif-at new moving-first !  next-picture? drop  skip-picture  new note-picture  gif-plays new moving-plays !
  \ There was nothing below the first one.
  gif-after gif-restores = if gif-erases new moving-after ! then  new ;

: erase-part { moving | wide high -- } \ It can be partly or completely outside of the image.
  moving moving-part-wide @  pixels-wide moving moving-left @ - min to wide
  moving moving-part-high @  pixels-high moving moving-top @ - min to high
  wide 1 < high 1 < or if exit then
  high 0 do back-pixel  moving moving-top @ i + pixel-row moving moving-left @ 4 * +  wide  fill-pixels loop ;
: pixel-bytes ( -- n ) pixels-wide pixels-high * 4 * ;
: undo-picture { moving -- } \ the last one
  moving moving-after @ case
    gif-erases of moving erase-part endof
    gif-restores of moving moving-saved @ pixels pixel-bytes move endof
  endcase ;
: save-below { moving -- } \ Without memory for it, the picture stays.
  moving moving-saved @ 0= if moving save-pages pages moving moving-saved ! then
  moving moving-saved @ if pixels moving moving-saved @ pixel-bytes move else 0 to gif-after then ;
: begin-again { moving -- flag } \ false if this was the last time
  moving moving-plays @ 1 = if false exit then
  moving moving-plays @ if -1 moving moving-plays +! then
  back-pixel pixels pixels-wide pixels-high * fill-pixels
  moving moving-first @ to gif-at  next-picture? ;
: draw-next { moving -- flag }
  read-gif-header  moving moving-at @ to gif-at
  next-picture? if moving undo-picture else moving begin-again 0= if false exit then then
  gif-after gif-restores = if moving save-below then
  draw-picture  moving note-picture  true ;

: move-on { moving -- changed? }
  moving moving-ended @  uptime moving moving-due @ < or if false exit then
  moving moving-file @ moving moving-length @ use-bytes
  moving moving-pixels @ to pixels  moving moving-wide @ to pixels-wide  moving moving-high @ to pixels-high
  moving moving-back @ to back-pixel
  moving ['] draw-next catch  free-work  refused? if drop false then
  dup 0= if true moving moving-ended ! then ;
: until-next { moving -- ms true | false } \ how long the picture stays, or false if it is the last one
  moving moving-ended @ if false else moving moving-due @ uptime - 0 max true then ;

export moving-image move-on until-next end-moving
