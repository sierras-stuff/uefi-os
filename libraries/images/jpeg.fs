\ JPEG files: their parts, and the way from the first byte to the pixels

\ ---- The frame, which says how large the image is and which components it has

0 value jpeg-wide  0 value jpeg-high
false value progressive?
4 component-size * buffer: components
0 value component-count
: nth-component ( n -- component ) component-size * components + ;
0 value most-across  0 value most-down   \ the largest COMPONENT-ACROSS and COMPONENT-DOWN
0 value groups-wide  0 value groups-high \ A group has some blocks of every component.
0 value blocks-between                   \ groups after which the codes start again, or 0
-1 value ink-kind                        \ what Adobe's programs say about the colours, or -1
1 value orientation                      \ how the camera was held, from 1 to 8
4 64 * 4 * buffer: factor-tables  4 buffer: factors-there

: up-to ( n size -- n ) tuck 1- + swap / ;               \ how many of this size are needed
: size-component { component -- }
  groups-wide component component-across @ * component component-wide !
  groups-high component component-down @ * component component-high !
  jpeg-wide component component-across @ * most-across up-to 8 up-to component component-own-wide !
  jpeg-high component component-down @ * most-down up-to 8 up-to component component-own-high ! ;
: frame-part { at length | component -- }
  component-count 0<> damaged-if  length 6 < damaged-if
  at small8 8 <> s" JPEG files with 12 bits are not supported" refuse-if
  at 1+ large16 to jpeg-high  at 3 + large16 to jpeg-wide  at 5 + small8 to component-count
  jpeg-wide 0= jpeg-high 0= or damaged-if
  component-count dup 1 = over 3 = or swap 4 = or 0= damaged-if  length component-count 3 * 6 + < damaged-if
  1 to most-across  1 to most-down
  component-count 0 do
    i nth-component to component  component component-size erase
    at 6 + i 3 * + small8 component component-id !
    at 7 + i 3 * + small8 16 /mod  dup component component-across !  over component component-down !
    2dup 1 5 within swap 1 5 within and 0= damaged-if
    most-across max to most-across  most-down max to most-down
    at 8 + i 3 * + small8 dup 3 > damaged-if component component-table !
  loop
  jpeg-wide most-across 8 * up-to to groups-wide  jpeg-high most-down 8 * up-to to groups-high
  jpeg-wide jpeg-high * pages-free 1024 * > no-memory-if
  component-count 0 do
    i nth-component to component  component size-component
    component component-wide @ component component-high @ * 128 * clean-work component component-blocks !
  loop ;

\ ---- Tables

: factors-part { at length | end number bytes -- } \ what each of the 64 numbers has to be multiplied by
  at length + to end
  begin at end < while
    at small8 16 /mod to bytes to number  1 +to at
    number 3 > bytes 1 > or  at 64 bytes 1+ * + end > or damaged-if
    64 0 do
      bytes if at i 2* + large16 else at i + small8 then
      factor-tables number 256 * + diagonal-order i + c@ 4 * + l!
    loop
    true factors-there number + c!  64 bytes 1+ * +to at
  repeat ;
: codes-part { at length | end kind symbols -- }
  at length + to end
  begin at end < while
    at small8 to kind  1 +to at
    kind 16 /mod 1 > swap 3 > or damaged-if
    0  16 0 do at i + small8 + loop to symbols
    at 16 + symbols + end > damaged-if
    at 16 symbols + at-file  kind 16 /mod 4 * + nth-codes  make-jpeg-codes
    symbols 16 + +to at
  repeat ;

\ Cameras store the image as the sensor sees it, and how the camera was held. This is one entry of a list as in TIFF files.
\ Its numbers can have either order of bytes.
0 value exif-start  false value exif-small?
: exif16 ( offset -- n ) exif-start + exif-small? if small16 else large16 then ;
: exif32 ( offset -- n ) exif-start + exif-small? if small32 else large32 then ;
: find-orientation { | list -- }
  exif-start large16 $4949 = to exif-small?
  4 exif32 to list
  list exif16 0 ?do
    list 2 + i 12 * + dup exif16 $112 = if
      8 + exif16 dup 1 9 within if to orientation else drop then leave
    then drop
  loop ;
: exif-part { at length -- }
  length 14 < if exit then
  at large32 $45786966 = if at 6 + to exif-start  ['] find-orientation catch refused? drop then ;
: adobe-part { at length -- }
  length 12 < if exit then
  at large32 $41646f62 = if at 11 + small8 to ink-kind then ;

\ ---- Scans. Each has the codes for some components, in pieces that can be read on their own. In them, a byte 255 is
\ followed by 0, because 255 begins a marker.

code join-codes ( source end address -- source address ) \ up to the next marker
  dpop rdi
  dpop rdx
  dpop rsi
.byte:
  cmp rsi, rdx
  jae .end
  mov al, [rsi]
  cmp al, 255
  je .mark
.take:
  mov [rdi], al
  inc rsi
  inc rdi
  jmp .byte
.mark:
  lea rcx, [rsi + 1]
  cmp rcx, rdx
  jae .end
  cmp byte [rcx], 255
  je .skip
  cmp byte [rcx], 0
  jne .end
  mov [rdi], al
  inc rdi
  inc rsi
.skip:
  inc rsi
  jmp .byte
.end:
  dpush rsi
  dpush rdi
  ret
end-code

4 cells buffer: scan-components
0 value scan-count                       \ how many components it has
0 value scan-groups                      \ and how many groups
0 value read-block                       \ block component --
: nth-scanned ( n -- component ) cells scan-components + @ ;
: block-at { x y component -- block } y component component-wide @ * x + 128 * component component-blocks @ + ;
: read-group { n | component x y -- }
  n groups-wide /mod to y to x
  scan-count 0 do
    i nth-scanned to component
    component component-down @ 0 do component component-across @ 0 do
      x component component-across @ * i +  y component component-down @ * j +  component block-at  component read-block execute
    loop loop
  loop ;
: read-single { n | component -- } \ If there is only one component, its blocks come row after row.
  0 nth-scanned to component
  n component component-own-wide @ /mod component block-at  component read-block execute ;
: scan-fails? ( -- flag ) codes-wrong @ 0<>  scan-place @ scan-bits @ > or ;
: read-groups { first count -- }
  0 scan-place !  0 ended-blocks !  0 codes-wrong !
  scan-count 0 do 0 i nth-scanned component-average ! loop
  first count + first ?do
    i scan-count 1 = if read-single else read-group then
    scan-fails? if true to image-damaged? leave then
  loop ;
: read-pieces { at | group count end -- next } \ A lost piece only costs its own blocks.
  begin
    at 0 at-file  file-length 0 at-file  scan-data @ join-codes to end
    0 0 at-file - to at
    end scan-data @ - 8 * scan-bits !  end 600 erase
    scan-groups group - blocks-between if blocks-between min then to count
    count 0> if group count read-groups then
    count +to group
    at 2 in-file? if at 1+ small8 $d0 $d8 within else false then
  while 2 +to at repeat
  group scan-groups < if true to image-damaged? then  at ;

: find-component { id -- component }
  component-count 0 ?do i nth-component dup component-id @ id = if unloop exit then drop loop damaged 0 ;
: keep-factors { component | table -- }
  component component-known @ if exit then
  component component-table @ to table  factors-there table + c@ 0= damaged-if
  factor-tables table 256 * + component component-factors 256 move  true component component-known ! ;
: choose-reader { first? -- word }
  progressive? 0= if ['] read-whole exit then
  scan-first @ if first? if ['] read-rest else ['] read-rest-bits then
  else first? if ['] read-average else ['] read-average-bit then then ;
: scan-part { at length | component low -- next }
  at small8 to scan-count
  scan-count 1 component-count 1+ within 0= damaged-if  length scan-count 2* 4 + < damaged-if
  scan-count 0 do
    at 1+ i 2* + small8 find-component to component  component scan-components i cells + !
    at 2 + i 2* + small8 16 /mod  2dup 3 > swap 3 > or damaged-if
    nth-codes component component-average-codes !  4 + nth-codes component component-rest-codes !
    component keep-factors
  loop
  at 1+ scan-count 2* + to low
  low small8 scan-first !  low 1+ small8 scan-last !
  low 2 + small8 16 /mod swap dup 13 > damaged-if scan-low !
  progressive? if
    scan-first @ scan-last @ >  scan-last @ 63 > or
    scan-first @ 0= if scan-last @ 0<> else scan-count 1 <> then or damaged-if
  else scan-first 1 cells erase 63 scan-last ! then
  0= choose-reader to read-block
  scan-count 1 = if 0 nth-scanned dup component-own-wide @ swap component-own-high @ else groups-wide groups-high then
  * to scan-groups
  at length + read-pieces ;

\ ---- The pixels. All processors take part, each with one row of groups.

0 value stretched                        \ for each row of groups, a row for each component
: repeated-row { component y row | source -- samples } \ of the image. ROW is that of the groups.
  y component component-down @ * most-down /  component component-wide @ 8 * *  component component-samples @ +  to source
  component component-across @ most-across = if source exit then
  row 4 * component components - component-size / +  jpeg-wide * stretched +
  source over jpeg-wide  component component-across @ same-size * most-across up-to  repeat-samples ;
: component-row ( n y row -- samples ) >r >r nth-component r> r> repeated-row ;
: inks? ( -- flag ) \ whether the components are red, green and blue, or what their opposites are for printing
  ink-kind 0< 0= if ink-kind 0= exit then
  component-count 4 = if true exit then
  0 nth-component component-id @ [char] R =  1 nth-component component-id @ [char] G = and ;
: samples>pixels { y row | address -- }
  y pixel-row to address
  component-count 1 = if 0 y row component-row address jpeg-wide 8 numbers>pixels exit then
  0 y row component-row  1 y row component-row  2 y row component-row  address jpeg-wide
  inks? if join-samples else colours>pixels then
  component-count 4 = if
    3 y row component-row  address jpeg-wide
    ink-kind 0< if 255 255 else inks? if 0 else 255 then 0 then  darken-pixels
  then
  red-low if address jpeg-wide exchange-ends then ;
: blocks>samples { component row | bytes y -- } \ for one row of groups
  component component-wide @ 8 * to bytes
  component component-down @ 0 do
    row component component-down @ * i + to y
    component component-wide @ 0 do
      i y component block-at  component component-factors
      component component-samples @ y 8 * bytes * + i 8 * +  bytes  block>samples
    loop
  loop ;
: group-row>pixels { row -- }
  component-count 0 do i nth-component row blocks>samples loop
  row 1+ most-down 8 * * jpeg-high min  row most-down 8 * *  ?do i row samples>pixels loop ;
: make-jpeg-pixels ( -- )
  component-count 0 do
    i nth-component dup component-known @ 0= if true to image-damaged? then
    dup component-wide @ over component-high @ * 64 * work swap component-samples !
  loop
  groups-high 4 * jpeg-wide * work to stretched
  8 fill-greys  jpeg-wide jpeg-high start-pixels
  groups-high 0 ['] group-row>pixels shared-loop ;

\ ---- Turning the image as the camera was

0 value turned  0 value turned-wide  0 value turned-high
: from-place { x y | right bottom -- x y } \ where the pixel for this place is
  pixels-wide 1- to right  pixels-high 1- to bottom
  orientation case
    2 of right x - y endof
    3 of right x - bottom y - endof
    4 of x bottom y - endof
    5 of y x endof
    6 of y bottom x - endof
    7 of right y - bottom x - endof
    8 of right y - x endof
    x y rot
  endcase ;
: pixel-place ( x y -- address ) pixel-row swap 4 * + ;
: turn-row { y | first -- }
  0 y from-place pixel-place to first
  first  1 y from-place pixel-place first -  y turned-wide * 4 * turned +  turned-wide  take-pixels ;
: turn-pixels ( -- )
  orientation 1 = if exit then
  pixels-wide pixels-high orientation 4 > if swap then to turned-high to turned-wide
  turned-wide turned-high image-pages some-pages to turned
  turned-high 0 ['] turn-row shared-loop
  pixels pixels-wide pixels-high free-image
  turned to pixels  turned-wide to pixels-wide  turned-high to pixels-high ;

\ ---- The parts of the file. Each begins with a marker, which is a byte 255 and a number.

: frame? ( marker -- flag ) \ also those that are not supported
  dup $c0 $d0 within  over $c4 <> and  over $c8 <> and  swap $cc <> and ;
: begin-frame { marker at length -- }
  marker $c2 > s" this kind of JPEG file is not supported" refuse-if
  marker $c2 = to progressive?  at length frame-part ;
: take-marked { marker at length -- }
  marker frame? if marker at length begin-frame exit then
  marker case
    $c4 of at length codes-part endof
    $db of at length factors-part endof
    $dd of at large16 to blocks-between endof
    $e1 of at length exif-part endof
    $ee of at length adobe-part endof
  endcase ;
: next-marker { at -- at } \ skips what does not belong to anything
  begin at 2 in-file? while
    at small8 255 = if at 1+ small8 dup 0<> swap 255 <> and if at exit then then  1 +to at
  repeat at ;
: take-parts { | at marker length -- }
  2 to at
  begin at next-marker to at  at 4 in-file? while
    at 1+ small8 to marker
    marker $d9 = if exit then
    marker $d0 $d9 within marker 1 = or if 2 +to at else
      at 2 + large16 to length  length 2 < damaged-if
      marker $da = if at 4 + length 2 - scan-part to at else
        marker at 4 + length 2 - take-marked  length 2 + +to at
      then
    then
  repeat ;
: decode-jpeg ( -- )
  components 4 component-size * erase    \ What is left of the last image must not be used after an error.
  0 to component-count  0 to blocks-between  -1 to ink-kind  1 to orientation  0 factors-there l!
  codes-bytes 8 * clean-work to jpeg-codes  file-length 608 + work scan-data !
  \ If something is wrong after some of the image, what came before it is shown.
  ['] take-parts catch refused? if
    component-count 0= if problem refuse then
    0 component-count 0 do i nth-component component-known @ or loop 0= if problem refuse then
    true to image-damaged?
  then
  component-count 0= damaged-if  make-jpeg-pixels turn-pixels ;
