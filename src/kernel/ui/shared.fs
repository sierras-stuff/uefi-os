\ Data that the commands and the windows share. A window has copies of all variables, as it is in a process. SHARED after the
\ definition of a variable keeps the two sides the same: a window gets what the kernel has before it draws, and what it has
\ changed comes back afterwards.
\
\ Both sides can change something meanwhile, as commands go on while a window draws. So each cell is compared with what the
\ window got. It only comes back if the window has changed it and the kernel has not.

structure
  cell: shared-word                      \ or 0, if the place is free
  cell: shared-length
end-structure shared-size
16 shared-size table: nth-shared  stays-in-kernel
0 value shared-words                     \ how many places have been used

: find-shared ( word -- place | 0 )
  shared-words 0 ?do dup i nth-shared shared-word @ = if drop i nth-shared unloop exit then loop drop 0 ;
: shared-room ( -- place )
  0 find-shared ?dup 0= if shared-words ['] nth-shared need-entry  1 +to shared-words then ;
: has-data? ( word -- flag ) word-kind  dup kind-created = over kind-constant = or  swap kind-does = or ;
: shared ( -- ) \ what has been defined last
  user-mode c@ if exit then              \ The program of an application is only in the process.
  part-of-program  newest { word | place }
  word has-data? 0= abort" only a variable, a value or other data can be shared"
  word find-shared to place  place 0= if shared-room to place then
  here word >body - place shared-length !  word place shared-word ! ;

\ The table must not keep a word in use that is only there.
: forget-shared ( -- )
  shared-words 0 ?do
    i nth-shared dup shared-word @ dup if forgotten? then if shared-size erase else drop then
  loop ;
' forget-shared to before-freeing

\ ---- What one window got. It only gets what was shared when its process began, as it knows nothing of later definitions. After
\ these entries comes the same room again, for what the process has at the end.

structure
  cell: copy-place                       \ in the table
  cell: copy-word
  cell: copy-length
end-structure copy-size
structure
  cell: copies-pages
  cell: copies-room                      \ the bytes of all entries with their data
end-structure copies-header
: copy-data ( copy -- address ) copy-size + ;
: next-copy ( copy -- copy ) dup copy-length @ 7 + -8 and +  copy-size + ;
: copies-bounds ( copies -- end start ) dup copies-header + swap copies-room @ over + swap ;
: still-shared? { copy | place -- flag }
  copy copy-place @ nth-shared to place
  place shared-word @ copy copy-word @ =  place shared-length @ copy copy-length @ = and ;

: room-for-copies ( -- bytes )
  0 shared-words 0 ?do i nth-shared dup shared-word @ if shared-length @ 7 + -8 and copy-size + + else drop then loop ;
: new-copies { | room count copies at place -- copies | 0 }
  room-for-copies to room  room 0= if 0 exit then
  room 2* copies-header + 4095 + 4096 / to count
  count pages to copies  copies 0= abort" there is not enough memory"
  count copies copies-pages !  room copies copies-room !
  copies copies-header + to at
  shared-words 0 ?do
    i nth-shared to place
    place shared-word @ if
      i at copy-place !  place shared-word @ at copy-word !  place shared-length @ at copy-length !  at next-copy to at
    then
  loop copies ;
: free-copies ( copies | 0 -- ) ?dup if dup copies-pages @ free-pages then ;

: give-shared { copies process | at end -- }
  copies 0= if exit then  copies copies-bounds to at to end
  begin at end < while
    at still-shared? if
      at copy-word @ >body  dup at copy-data at copy-length @ move
      at copy-data swap at copy-length @ process copy-to-process
    then  at next-copy to at
  repeat ;
: merge-cell { given after address -- }
  after @ given @ <>  address @ given @ = and if after @ address ! then ;
: merge-byte { given after address -- }
  after c@ given c@ <>  address c@ given c@ = and if after c@ address c! then ;
: merge { given after address length | whole -- }
  length -8 and to whole
  whole 0 ?do  given i +  after i +  address i +  merge-cell  8 +loop
  length whole ?do  given i +  after i +  address i +  merge-byte  loop ;
: take-shared ( copies process -- )
  alone { copies process | at end room -- }
  copies 0= if exit then  copies copies-bounds to at to end  copies copies-room @ to room
  begin at end < while
    at still-shared? if
      at copy-word @ >body  at copy-data room +  at copy-length @ process copy-from-process
      at copy-data  dup room +  at copy-word @ >body  at copy-length @  merge
    then  at next-copy to at
  repeat ;

export shared
