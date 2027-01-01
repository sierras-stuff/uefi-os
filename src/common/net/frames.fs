\ The memory that the driver of the network card (user/net/card.fs) shares with the server for the protocols: rooms for
\ frames, and a board on which the two tell each other about them. The counts on the board go up forever. The nth frame has
\ place "n QUEUE-LENGTH mod".
\
\ Each side checks what the other one has written.

32 constant queue-length                 \ frames in each direction
2048 constant frame-room                 \ memory for one frame, and for what is before it
12 constant before-frame                 \ bytes about features of the card that are not used

structure
  8 bytes: board-mac                     \ of the card
  cell: board-arrived                    \ how many frames have come
  cell: board-gone                       \ how many the card has sent
  cell: board-read                       \ how many of the ones that came are not needed any more
  cell: board-written                    \ how many there are to send
  queue-length 16 * bytes: board-arrivals          \ for each: the number of its room, and its length
  queue-length cells bytes: board-lengths          \ of the frames to send, which are in the rooms in order
end-structure board-size
queue-length frame-room * constant rooms-size
4096 offset: receive-rooms
4096 rooms-size + offset: send-rooms
rooms-size 2* 4096 / 1+ constant board-pages

: arrival     ( n board -- address ) board-arrivals swap queue-length mod 16 * + ;
: send-length ( n board -- address ) board-lengths swap queue-length mod cells + ;
