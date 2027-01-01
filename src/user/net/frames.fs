\ Frames, as the server for the protocols sees them. The driver of the card does the rest (common/drivers/network-cards.fs).

0 value our-board                        \ the memory that the driver shares, or 0 before the start
0 value lost-frame                       \ a room for frames that will not be sent
0 value frames-read  0 value frames-written
: our-mac ( -- address ) our-board board-mac ;

\ Words that are not done yet say LATER, and the request is made again (common/net/requests.fs).
4096 constant later-error
: later ( -- ) later-error throw ;

: need-card ( -- )
  our-board if exit then
  card-driver 0= abort" there is no network card"
  1 pages dup 0= abort" there is not enough memory"  to lost-frame
  here 0 0 card-driver ask-server to our-board 2drop ;

: frame-here? ( -- flag ) our-board board-arrived @ frames-read <> ;
: next-frame ( -- frame length )
  frames-read our-board arrival dup @ queue-length mod frame-room * our-board receive-rooms + before-frame +
  swap cell+ @ 0 max frame-room before-frame - min ;
: frame-done ( -- ) 1 +to frames-read  frames-read our-board board-read ! ;

\ A frame is put together at FRAME, and then sent. If the card still has all that it was given,
\ the frame is lost, as can happen anywhere in a network. What can wait for room looks before.
0 value frame
: room? ( -- flag ) frames-written our-board board-gone @ - queue-length < ;
: new-frame ( -- )
  room? if our-board send-rooms frames-written queue-length mod frame-room * + else lost-frame then
  before-frame + to frame ;
: send-frame { length -- }
  frame before-frame - lost-frame = if exit then
  length 60 < if frame length + 60 length - erase  60 to length then     \ no frame is shorter
  length frames-written our-board send-length !  1 +to frames-written
  frames-written our-board board-written ! ;             \ The driver can send it from here on.
