\ Memory that a server shares with whoever asks it, for what is too much for messages, such as pictures
\ or sectors of a disk. It has the same address on both sides, so a message can say where something is.
\
\ Both can change it at any moment. So whoever does not trust the other side has to copy something before
\ checking it.

-1 constant for-kernel
structure
  cell: shared-address                   \ or 0
  cell: shared-pages
  cell: shared-maker                     \ a process, FOR-KERNEL, or 0 when it does not need it any more
  cell: shared-server                    \ the process of the server, or 0
end-structure shared-size
128 shared-size table: nth-shared

\ A server that waits for a change in this memory has to notice that there will be none.
: wake-waiting ( process -- )
  process-server @ dup if dup server-change-count @ if 1 over server-wake ! then then drop ;
\ Once nobody has it any more, the memory is free.
: free-unshared ( block -- )
  dup shared-maker @ 0=  over shared-server @ 0<> and if
    true over shared-server @ process-old-memory !  dup shared-server @ stir        \ It loses the memory if it waits for a message.
  then
  dup shared-maker @ 0=  over shared-server @ dup 0<> rot and if wake-waiting else drop then
  dup shared-maker @ over shared-server @ or if drop exit then
  dup shared-address @ over shared-pages @ free-pages  0 swap shared-address ! ;
: take-from { block process -- }
  process for-kernel <> if
    process interrupt-helpers
    block shared-address @ block shared-pages @ process device-loses
    block shared-address @ block shared-pages @ process unshare-pages
  then ;

\ Its maker decides how long it is needed. The server may be using it at that moment, so it only loses
\ it when it waits for the next message.
: drop-old { process | block -- } \ from the process of a server
  process process-old-memory @ 0= if exit then  false process process-old-memory !
  ['] nth-shared room-of 0 do
    i nth-shared to block
    block shared-address @ 0<>  block shared-maker @ 0= and  block shared-server @ process = and if
      block process take-from  0 block shared-server !  block free-unshared
    then
  loop ;

: share { n server maker | block -- address } \ SERVER can be 0, for memory that only the maker uses
  n 1 pages-free 1+ within 0= abort" there is not enough memory"
  server if
    server start-server  server server-process @ to server
    server maker = abort" a server cannot share with itself"
  then
  ['] nth-shared room-of 0 do i nth-shared shared-address @ 0= if i nth-shared to block leave then loop
  block 0= if ['] nth-shared another-entry to block then
  n  server if server  maker for-kernel = if 0 else maker then  else maker 0 then  (share-pages)
  dup 0= abort" there is not enough memory"  block shared-address !
  n block shared-pages !  maker block shared-maker !  server block shared-server !
  block shared-address @ ;
: unshare { address maker | block -- }
  ['] nth-shared room-of 0 do
    i nth-shared dup shared-address @ address =  over shared-maker @ maker = and
    if to block leave then drop
  loop
  block 0=  address 0= or abort" that memory is not shared"
  block maker take-from  0 block shared-maker !  block free-unshared ;

\ Whether all of these bytes are memory that MAKER shares with this server
: shared-with? { address bytes maker process | block -- flag }
  ['] nth-shared room-of 0 do
    i nth-shared to block
    block shared-maker @ maker =  block shared-server @ process = and if
      address block shared-address @ -  block shared-pages @ 4096 *  2dup u> 0= if
        swap - bytes u< 0= if true exit then
      else 2drop then
    then
  loop false ;

\ Whether the process can use all of these bytes because of one of these blocks, and will not lose them while it waits
: has-shared? { address bytes process | block -- flag }
  ['] nth-shared room-of 0 do
    i nth-shared to block
    block shared-address @ 0<>  block shared-maker @ 0<> and
    block shared-maker @ process =  block shared-server @ process = or and if
      address block shared-address @ -  block shared-pages @ 4096 *  2dup u> 0= if
        swap - bytes u< 0= if true exit then
      else 2drop then
    then
  loop false ;

\ Pages, filled with zeros
: share-pages ( n server -- address ) alone for-kernel share ;
: unshare-memory ( address -- ) alone for-kernel unshare ;
: share-pages-for ( n server -- address ) caller share ;
: unshare-memory-for ( address -- ) caller unshare ;
2 1 ' share-pages-for service-by share-pages
1 0 ' unshare-memory-for service-by unshare-memory

: drop-shared { process | block -- } \ of a process that ends
  ['] nth-shared room-of 0 do
    i nth-shared to block
    block shared-address @ if
      block shared-maker @ process = if block process take-from  0 block shared-maker ! then
      block shared-server @ process = if block process take-from  0 block shared-server ! then
      block free-unshared
    then
  loop ;
' drop-shared when-process-ends

export share-pages unshare-memory
