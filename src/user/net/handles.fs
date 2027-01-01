\ Who has a socket or a connection. Others cannot use it, and it is closed when its process has ended.

0 value asker                            \ who has sent the request: a process, or 0 for the kernel
-1 constant for-server                   \ stands for the server itself
0 value handle-count
\ Connections have the even places, and sockets the odd ones. So both can have any number of them.
0 enum: for-connection for-socket
32 16 table: handle-entry                \ for each place: the handle, or 0, and its owner
: handle-owner ( place -- address ) handle-entry cell+ ;
: new-handle { place owner -- handle }
  1 +to handle-count  handle-count handle-step * place +
  dup  place ['] handle-entry need-entry  !  owner place handle-owner ! ;
: free-handle ( place -- ) 0 swap handle-entry ! ;

\ The number of the connection or socket, if the asker has such a one
: check-handle { handle kind | place -- n true | false }
  handle handle-place to place
  place 2 mod kind =  place ['] handle-entry room-of < and 0= if false exit then
  place handle-entry @ handle =  handle 0<> and  place handle-owner @ asker = and
  if place 2/ true else false then ;
