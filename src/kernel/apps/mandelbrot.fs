\ The Mandelbrot set on the whole screen. It shows how much faster a loop is that all processors share.
\
\ For each pixel, z starts at 0 and becomes z*z + c again and again, where c is the place of the pixel. The set
\ consists of the places for which z stays small forever, and is black. The colour of the others says how many
\ steps it takes until z is more than 2 away from 0. All rows can be calculated on their own, so SHARED-LOOP can
\ divide them. That only works in the kernel, so this has no process.

default-words system-words internals driver-words internals ui-words internals gui-words internals
part mandelbrot-words

\ Numbers with a fraction are whole numbers of 2^-55. They have to hold z*z, which can be about 100.
55 constant fraction-bits
: hundredths ( n -- fraction ) 1 fraction-bits lshift 100 */ ;

\ The colours repeat after 64 steps. Between those in the list, they change evenly.
64 constant colour-count
create colour-stops  $000764 , $206bcb , $edffff , $ffaa00 , $400020 , $000764 ,   \ 5 parts, and the start again
: mix { from to n shift -- part } \ of one of the three basic colours. N is from 0 to 63.
  from shift rshift 255 and  64 n - *  to shift rshift 255 and  n * +  64 /  shift lshift ;
: colour ( n -- colour )
  5 * 64 /mod cells colour-stops + dup @ swap cell+ @ { n from to }
  from to n 0 mix  from to n 8 mix or  from to n 16 mix or ;
: screen-order ( colour -- pixel )
  red-first if dup 16 rshift  over $ff00 and or  swap 255 and 16 lshift or then ;
create palette  colour-count 4 * allot
: fill-palette ( -- ) colour-count 0 do i colour screen-order  i 4 * palette + l! loop ;
fill-palette

\ One row of pixels, from left to right. X and y are those of the first pixel. The part of z that belongs to x
\ is in r8 and the other in r9, their squares are in rsi and rbx, and c is in r10 and r11.
code calculate-row ( address pixels x y step limit -- )
  dpop rcx
  dpop r14
  dpop r11
  dpop r10
  dpop r13
  dpop rdi
  push rbx
  push rcx
.pixel:
  xor r8d, r8d
  xor r9d, r9d
  mov rcx, [rsp]
.step:
  mov rax, r8                            ; The product has 128 bits, of which 110 are the fraction.
  imul r8
  shl rdx, 9
  shr rax, 55
  or rax, rdx
  mov rsi, rax
  mov rax, r9
  imul r9
  shl rdx, 9
  shr rax, 55
  or rax, rdx
  mov rbx, rax
  add rax, rsi                           ; the square of the distance from 0
  shr rax, 57                            ; Is it 4 or more?
  jnz .outside
  mov rax, r8
  imul r9
  shl rdx, 10                            ; one bit more, as this is needed twice
  shr rax, 54
  or rax, rdx
  add rax, r11
  mov r9, rax
  sub rsi, rbx
  add rsi, r10
  mov r8, rsi
  dec rcx
  jnz .step
  xor eax, eax
  jmp .store
.outside:
  mov rax, [rsp]
  sub rax, rcx
  and eax, 63
  mov rdx, palette
  mov eax, [rdx + rax*4]
.store:
  mov [rdi], eax
  add rdi, 4
  add r10, r14
  dec r13
  jnz .pixel
  pop rcx
  pop rbx
  ret
end-code

\ The picture is calculated in memory of its own, because each frame draws the canvas again.
0 value image                            \ its address
0 value image-width  0 value image-height
0 value image-left  0 value image-top    \ the place of the first pixel
0 value image-zoom                       \ how often the picture has become twice as large
0 value rows-ready                       \ how many rows are done, from the top
0 value time-taken                       \ for these, in milliseconds
true value all-help                      \ whether all processors work on it

\ The first picture has all of the set. Its step can be halved without a remainder until a step is too small.
40 constant max-zoom
0 value first-step  0 value first-left  0 value first-top
: image-step ( -- fraction ) first-step image-zoom rshift ;
: steps-limit ( -- n ) image-zoom 30 * 200 + ;           \ Details need more steps.
: start-image ( -- ) 0 to rows-ready  0 to time-taken ;
: measure-image ( width height -- )
  to image-height to image-width
  350 hundredths image-width /  260 hundredths image-height /  max
  max-zoom rshift 1+ max-zoom lshift to first-step
  -75 hundredths  first-step image-width * 2/ -  dup to first-left to image-left
  first-step image-height * 2/ negate  dup to first-top to image-top
  0 to image-zoom  start-image ;

: draw-row { y -- }
  y image-width * 4 * image +  image-width  image-left  y image-step * image-top +
  image-step  steps-limit  calculate-row ;
: draw-rows ( end start -- )
  all-help if ['] draw-row shared-loop else ?do i draw-row loop then ;
\ A frame calculates only for a while, so that the mouse keeps moving.
32 constant rows-at-once  25 constant frame-time
: continue-image ( -- )
  uptime { start }
  begin rows-ready image-height <  uptime start - frame-time < and while
    rows-ready rows-at-once + image-height min  dup rows-ready draw-rows  to rows-ready
  repeat
  uptime start - +to time-taken ;

\ Changing the size. The place under the mouse stays where it is, if the first picture has all of the new one.
: keep-inside { place first pixels -- place }
  place first max  first pixels first-step image-step - * +  min ;
: change-zoom { n | before -- }
  image-step to before
  image-zoom n + 0 max max-zoom min to image-zoom
  image-step before = if exit then
  image-left  before image-step - mouse-x * +  first-left image-width keep-inside to image-left
  image-top   before image-step - mouse-y * +  first-top image-height keep-inside to image-top
  start-image ;
: change-help ( -- ) all-help 0= to all-help  start-image ;
: read-changes ( -- )
  mouse-pressed if 1 change-zoom then
  wheel if wheel 0< if 1 else -1 then change-zoom then
  ui-key case
    [char] + of 1 change-zoom endof
    [char] - of -1 change-zoom endof
    [char] p of change-help endof
  endcase ;

\ What it shows

create state-text 100 allot
: add-state ( text length -- ) state-text append-text ;
: describe ( -- text length )
  time-taken n>text state-text place-text  s"  ms with " add-state
  all-help if processor-count else 1 then
  dup n>text add-state  1 = if s"  processor" else s"  processors" then add-state
  s" , 2^" add-state  image-zoom n>text add-state  s"  times larger" add-state  state-text count ;
: draw-state ( -- )
  window-colour 0 screen-height 48 - screen-width 48 box
  describe text-colour 8 screen-height 44 - draw-text
  s" + - or mouse: size   p: processors   Esc: end" text-colour 8 screen-height 20 - draw-text ;
: show-image ( -- ) \ on the canvas, over the background
  paint-list  image area canvas-pixels @  image-width image-height * 4 * move ;
: draw-mandelbrot ( -- )
  read-changes
  rows-ready image-height < if continue-image frame-soon then
  show-image draw-state ;

: image-pages ( -- n ) image-width image-height canvas-pages ;
: make-image ( width height -- )
  measure-image  image-pages pages to image  image 0= abort" there is not enough memory for the picture"
  image image-pages 4096 * erase ;
: free-image ( -- ) image ?dup if image-pages free-pages  0 to image then ;
: mandelbrot ( -- )
  check-screen  screen 0= abort" there is no screen"
  screen-width screen-height make-image  true to all-help
  ['] draw-mandelbrot ['] run-ui catch  dup if nip then  free-image throw ;
' mandelbrot ' start-command s" Mandelbrot" register

export mandelbrot
