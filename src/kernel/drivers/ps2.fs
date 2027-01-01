\ Keyboard and mouse: the part of the driver that has to be in the kernel. The rest is a server in user mode
\ (user/drivers/ps2.fs), and gets no time while a word runs that lets nothing else in, such as an
\ endless loop in machine code. Ctrl-C has to stop that, too. So this fetches the bytes during the
\ interrupt, looks only for Ctrl-C, and keeps the rest until the driver asks for it.

$60 constant ps2-data
$64 constant ps2-status                  \ and commands, for writing
 1 constant output-full  2 constant input-full  $20 constant from-mouse  \ bits of the status

$1d constant control-key     $2e constant c-key
$e0 constant extended-code               \ comes before the codes of some keys, see user/drivers/keyboard.fs
128 constant released                    \ added to the code of a key

2048 constant kept-size                  \ two for each: the byte, and its source. All have to fit in an ANSWER.
\ The source is FALSE for the older keyboard, TRUE for the older mouse, and otherwise one of these.
1 constant usb-mouse  64 constant usb-keyboards          \ plus the place in the table of these
kept-size buffer: kept
variable kept-in  0 kept-in !            \ count up forever. Only the interrupt writes this one,
variable kept-out  0 kept-out !          \ and only the driver this one.
: kept-place ( n -- address ) kept-size mod kept + ;
: kept-count ( -- n ) kept-in @ kept-out @ - ;
: kept-room ( -- n ) kept-size kept-count - ;
: keep-byte ( byte source -- )
  kept-room 0= if 2drop exit then
  kept-in @ kept-place 1+ c!  kept-in @ kept-place c!  2 kept-in +! ;

variable control-held  0 control-held !
variable last-code     0 last-code !
: ctrl-c-code? ( code -- flag ) \ also remembers what it needs
  dup control-key = if true control-held ! then
  dup control-key released + = if false control-held ! then
  dup c-key =  control-held @ and  last-code @ extended-code <> and  swap last-code ! ;
\ If it stops a command, the driver does not get it.
: keep-key ( code -- )
  dup ctrl-c-code? if press-ctrl-c 0= if drop exit then then  false keep-byte ;

\ Both devices share one data port, so either interrupt handles both.
: collect-ps2 ( -- )
  begin ps2-status port-c@ dup output-full and  over $ff <> and while    \ $ff: there is no controller
    ps2-data port-c@  swap from-mouse and if true keep-byte else keep-key then
  repeat drop ;
