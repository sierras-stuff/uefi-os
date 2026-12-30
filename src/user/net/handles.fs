\ Who has a socket or a connection. Others cannot use it, and it is closed when its process has ended.

0 value asker                            \ who has sent the request: a process, or 0 for the kernel
-1 constant for-server                   \ stands for the server itself
0 value handle-count
max-handles 16 * buffer: handles         \ for each place: the handle, or 0, and its owner
: handle-entry ( place -- entry ) 16 * handles + ;
: handle-owner ( place -- address ) handle-entry cell+ ;
: new-handle { place owner -- handle }
  1 +to handle-count  handle-count handle-step * place +
  dup place handle-entry !  owner place handle-owner ! ;
: free-handle ( place -- ) 0 swap handle-entry ! ;

: check-handle { handle low high | place -- place true | false } \ if the asker has such a one
  handle handle-place to place
  place low high within 0= if false exit then
  place handle-entry @ handle =  handle 0<> and  place handle-owner @ asker = and
  if place true else false then ;
