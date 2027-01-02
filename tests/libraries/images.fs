\ The libraries for images, for unpacking, and for reading binary files, which run here in the kernel. The files come from
\ tools/testing/make-test-images.py, which also compares them with what other programs show.
new
include libraries/binary/binary.fs
include libraries/deflate/deflate.fs
include libraries/images/main.fs
default-words
look-inside binary-words internals deflate-words internals image-words internals

\ Numbers of a file. Nothing outside of it can be read, whatever the offset is.
create bytes 1 c, 2 c, 3 c, $84 c, 5 c,
bytes 5 use-bytes
T{ 0 small8 0 small16 0 small32 0 large16 0 large32 1 large32 -> 1 $201 $84030201 $102 $1020384 $2038405 }T
T{ 0 signed32 4 left-after 9 left-after -> $84030201 $100000000 - 1 0 }T
: refuses? ( offset xt -- flag ) catch refused? nip ;
T{ 2 ' small32 refuses? problem s" the file is damaged" text= 5 ' small8 refuses? -1 ' small8 refuses? -> true true true true }T
T{ 1 63 lshift 1- ' small16 refuses? 1 4 in-file? 1 5 in-file? 5 0 in-file? -1 2 in-file? -> true true false true false }T
\ Errors of another kind are not hidden.
: other-error ( -- ) ['] throw catch refused? ;
5 ' other-error catch 2drop
T{ work-count 5000 work drop 100 clean-work 99 + c@ work-count free-work work-count -> 0 0 2 0 }T

\ Every format, and every kind of it. The result is a sum over all pixels, with white behind what one can see through.
create file-name 80 allot
: read-image ( name length -- text length )
  s" shared:images/" file-name place-text  file-name append-text  file-name count read-file ;
: in-order ( address count -- ) red-low if exchange-ends else 2drop then ;   \ as it is on most screens
: pixel-sum { p w h -- w h sum } p w h * in-order  w h  p w h * 4 * checksum  p w h free-image ;
: decoded ( name length -- width height sum )
  read-image { text length }  text length decode-image  text length free-file  pixel-sum ;
T{ s" colours.png" decoded -> 37 21 $60ba2a1d }T
T{ s" not-packed.png" decoded -> 37 21 $60ba2a1d }T
T{ s" faded.png" decoded -> 37 21 $6d80176d }T
T{ s" grey.png" decoded -> 37 21 $ac0d10f7 }T
T{ s" faded-grey.png" decoded -> 37 21 $917d916d }T
T{ s" two.png" decoded -> 37 21 $bafa5725 }T
T{ s" table.png" decoded -> 37 21 $8723a1a1 }T
T{ s" one-hidden.png" decoded -> 37 21 $5493f5cf }T
T{ s" passes.png" decoded -> 37 21 $6d80176d }T
T{ s" passes-two.png" decoded -> 37 21 $bafa5725 }T
T{ s" deep.png" decoded -> 37 21 $6d80176d }T

T{ s" colours.bmp" decoded -> 37 21 $60ba2a1d }T
T{ s" table.bmp" decoded -> 37 21 $6dd5d76 }T
T{ s" two.bmp" decoded -> 37 21 $bafa5725 }T
T{ s" packed.bmp" decoded -> 37 21 $6dd5d76 }T
T{ s" halves.bmp" decoded -> 37 21 $4e5f7f2 }T
T{ s" faded.bmp" decoded -> 37 21 $6d80176d }T
T{ s" sizes.ico" decoded -> 32 32 $b45eccdb }T
T{ s" faded.ico" decoded -> 16 16 $97e5e623 }T
T{ s" hole.ico" decoded -> 16 16 $e21cf804 }T

T{ s" colours.gif" decoded -> 37 21 $6dd5d76 }T
T{ s" two.gif" decoded -> 37 21 $bafa5725 }T
T{ s" mixed.gif" decoded -> 37 21 $6dd5d76 }T
T{ s" hidden.gif" decoded -> 37 21 $f1eee866 }T
T{ s" noise.gif" decoded -> 150 101 $1bb83446 }T
T{ s" moving.gif" decoded -> 20 12 $f7d5845 }T

T{ s" colours.jpg" decoded -> 37 21 $f619248c }T
T{ s" half.jpg" decoded -> 37 21 $8bf0d11c }T
T{ s" odd.jpg" decoded -> 37 21 $3224adfb }T
T{ s" pieces.jpg" decoded -> 37 21 $8bf0d11c }T
T{ s" grey.jpg" decoded -> 37 21 $dbabec7 }T
T{ s" red-green-blue.jpg" decoded -> 37 21 $568751e0 }T
T{ s" progressive.jpg" decoded -> 37 21 $797eea7b }T
T{ s" progressive-pieces.jpg" decoded -> 37 21 $8bf0d11c }T
T{ s" inks.jpg" decoded -> 37 21 $1176a18d }T
T{ s" turned.jpg" decoded -> 21 37 $cde45930 }T

\ The first bytes decide what a file is, and not its name.
: kind? ( name length kind length -- flag )
  2swap read-image { kind size text length }
  text length image-kind kind size text=  text length free-file ;
T{ s" two.png" s" PNG" kind? s" half.jpg" s" JPEG" kind? s" two.bmp" s" BMP" kind? s" hole.ico" s" ICO" kind? s" two.gif" s" GIF" kind? -> true true true true true }T
T{ s" some text" image-kind nip s" " image-kind nip -> 0 0 }T
T{ s" some text" decode-image problem s" this is no PNG, JPEG, GIF, BMP or ICO file" text= -> 0 0 0 true }T

\ Another background for what one can see through. Such a part of this icon begins at column 2 of row 3.
: corner ( name length -- pixel )
  read-image { text length | p w h -- }
  text length decode-image to h to w to p  text length free-file  p w 3 * 2 + 4 * + l@  p w h free-image ;
T{ s" hole.ico" corner $ff to image-background s" hole.ico" corner $ffffff to image-background -> $ffffff $ff colour>pixel }T

\ Half a file: its rows are there, and the rest is the background. The rows of a BMP file begin with the last one.
: half-of ( name length -- damaged? first-row? last-row-empty? )
  read-image { text length | p w h sum -- }
  text length decode-image to h to w to p  p w checksum to sum  p w h free-image
  text length 2/ decode-image to h to w to p  text length free-file
  image-damaged?  p w checksum sum =
  true w 0 do p w h 1- * i + 4 * + l@ $ffffff = and loop  p w h free-image ;
T{ s" colours.png" half-of s" colours.bmp" half-of -> true true true true false false }T

\ Damaged files. Each is the same in every run. None of them may read or write outside of its memory, or keep any.
variable chance
: random ( n -- n ) chance @ 1103515245 * 12345 + $7fffffff and dup chance !  8 rshift swap mod ;
: damage { text length -- } \ most of it at the beginning, where the sizes are
  4 random 1+ 0 do 256 random  2 random if length else length 60 min then random text + c! loop ;
: decode-damaged { text length | copy -- }
  length bytes>pages pages to copy
  60 0 do
    text copy length move  copy length damage
    copy length 4 random 0= if random then decode-image free-image
  loop copy length bytes>pages free-pages ;
: damaged-image ( name length -- ) read-image 2dup decode-damaged free-file ;
: leaves-memory? ( xt -- flag ) >r pages-free r> execute pages-free - 8 < ;   \ The server can keep a little for the files.
1 chance !
: damaged-pngs ( -- )
  s" colours.png" damaged-image s" not-packed.png" damaged-image s" faded.png" damaged-image
  s" grey.png" damaged-image s" faded-grey.png" damaged-image s" two.png" damaged-image s" table.png" damaged-image
  s" one-hidden.png" damaged-image s" passes.png" damaged-image s" passes-two.png" damaged-image
  s" deep.png" damaged-image ;
: damaged-others ( -- )
  s" colours.bmp" damaged-image s" table.bmp" damaged-image s" two.bmp" damaged-image s" packed.bmp" damaged-image
  s" halves.bmp" damaged-image s" faded.bmp" damaged-image s" sizes.ico" damaged-image s" faded.ico" damaged-image
  s" hole.ico" damaged-image s" colours.gif" damaged-image s" two.gif" damaged-image s" mixed.gif" damaged-image
  s" hidden.gif" damaged-image s" noise.gif" damaged-image ;
: damaged-jpegs ( -- )
  s" colours.jpg" damaged-image s" half.jpg" damaged-image s" odd.jpg" damaged-image s" pieces.jpg" damaged-image
  s" grey.jpg" damaged-image s" red-green-blue.jpg" damaged-image s" progressive.jpg" damaged-image
  s" progressive-pieces.jpg" damaged-image s" inks.jpg" damaged-image s" turned.jpg" damaged-image ;
T{ ' damaged-pngs leaves-memory? ' damaged-others leaves-memory? ' damaged-jpegs leaves-memory? -> true true true }T
T{ work-count -> 0 }T

\ Images that move. The pictures cover parts of the image, and leave the background or what was there before when they go. This file shows all of
\ them twice. The time is turned forward here.
0 value moves
: open-moving ( name length -- ) \ in PIXELS
  read-image { text length }  text length 2dup decode-image moving-image to moves  text length free-file ;
: moving-sum ( -- sum ) pixels 20 12 * { p n } p n in-order  p n 4 * checksum  p n in-order ;
: soon ( -- changed? ) 0 moves moving-due !  moves move-on ;
s" moving.gif" open-moving
T{ moves until-next swap 50 100 within moves move-on moving-sum -> true true false $f7d5845 }T
T{ soon moving-sum moves moving-due @ uptime - 50 71 within -> true $7f518885 true }T
T{ soon moving-sum soon moving-sum -> true $a136ea87 true $5bbb1391 }T
T{ soon moving-sum soon moving-sum soon moving-sum -> true $f7d5845 true $7f518885 true $a136ea87 }T
T{ soon moving-sum soon moving-sum moves until-next soon -> true $5bbb1391 false $5bbb1391 false false }T
moves end-moving  pixels 20 12 free-image
\ Files with one picture, or of another kind, do not move.
: moves? ( name length -- flag ) open-moving  moves end-moving  pixels pixels-wide pixels-high free-image  moves 0<> ;
T{ s" colours.gif" moves? s" colours.png" moves? s" moving.gif" moves? s" none" drop 0 0 0 0 moving-image -> false false true 0 }T
\ A picture that is completely outside changes nothing, also when it goes. The place of the second one is at offset 255 of the file.
: put-outside { text length place -- } 300 text place + w!  300 text place 2 + + w!  text length 2dup decode-image moving-image to moves ;
s" moving.gif" read-image 2dup 255 put-outside free-file
T{ soon moving-sum soon moving-sum -> true $f7d5845 true $38dfdc75 }T
moves end-moving  pixels 20 12 free-image
\ Damaged ones: whatever they do, all memory comes back.
: move-damaged { text length | copy some p w h -- }
  length bytes>pages pages to copy
  200 0 do
    text copy length move  copy length damage
    length 4 random 0= if random then to some
    copy some decode-image to h to w to p
    copy some p w h moving-image to moves
    moves if 12 0 do soon drop loop then  moves end-moving  p w h free-image
  loop copy length bytes>pages free-pages ;
: damaged-moving ( -- ) s" moving.gif" read-image 2dup move-damaged free-file ;
T{ ' damaged-moving leaves-memory? work-count -> true 0 }T

\ Another size. The step says how many pixels become one, in units of 1/65536.
T{ 100 50 200 200 step-for 100 50 50 50 step-for 100 50 100 10 step-for -> 32768 131072 327680 }T
T{ 100 32768 scaled 100 131072 scaled 3 655360 scaled -> 200 50 1 }T
: pixel, ( n -- ) here 4 allot l! ;
create small $102030 pixel, $506070 pixel, $908040 pixel, 0 pixel,   \ 2 * 2 pixels
create scaled-pixels 64 allot
: shown-pixel ( n -- pixel ) 4 * scaled-pixels + l@ ;
: whole ( step width height -- ) { step width height } small 2 2 step 0 0 scaled-pixels width height scale-image ;
\ Smaller: the average. Larger: each pixel several times. Neither changes an image of the same size.
T{ 131072 1 1 whole 0 shown-pixel -> $3c4038 }T
T{ 32768 4 4 whole 0 shown-pixel 5 shown-pixel 2 shown-pixel 12 shown-pixel 15 shown-pixel -> $102030 $102030 $506070 $908040 0 }T
T{ 65536 2 2 whole 0 shown-pixel 3 shown-pixel -> $102030 0 }T
\ Only a part of the result, here its last column
T{ small 2 2 32768 3 0 scaled-pixels 1 4 scale-image 0 shown-pixel 1 shown-pixel 2 shown-pixel -> $506070 $506070 0 }T
\ An image with fewer columns than one step becomes one pixel wide.
T{ small 1 4 262144 0 0 scaled-pixels 1 1 scale-image 0 shown-pixel -> $3c4038 }T
\ To an exact size: wider and as high, narrower and higher, and a single pixel
: stretched ( width height -- ) { width height } small 2 2 scaled-pixels width height stretch-image ;
T{ 4 2 stretched 0 shown-pixel 1 shown-pixel 3 shown-pixel 4 shown-pixel 7 shown-pixel -> $102030 $102030 $506070 $908040 0 }T
T{ 1 4 stretched 0 shown-pixel 1 shown-pixel 3 shown-pixel -> $304050 $304050 $484020 }T
T{ 1 1 stretched 0 shown-pixel -> $3c4038 }T
T{ 3 1 stretched 0 shown-pixel 2 shown-pixel -> $505038 $283038 }T
T{ 7 0 shown-pixel drop 0 0 stretched -> 7 }T
