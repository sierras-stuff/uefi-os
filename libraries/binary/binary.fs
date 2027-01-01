\ Reading files that consist of numbers, such as images. Nothing in them can be trusted, so each number is only read after a
\ look at the length of the file, and a mistake ends the work without a message.
\
\   text length use-bytes     what the words for reading work on
\   8 small32                 the number at offset 8, whose lowest byte comes first. LARGE32 is for the opposite order.
\   1000 work                 memory until FREE-WORK
\   ' word catch refused?     whether WORD has given up, and then PROBLEM says why

default-words
part binary-words

\ ---- Giving up. The code of THROW is positive, so nothing is printed, and the application decides what to do.

1 constant refused
create problem-text 80 allot  0 problem-text c!
: problem ( -- text length ) problem-text count ;    \ why the last one was given up
: refuse ( text length -- ) problem-text place-text  refused throw ;
: refuse-if ( flag text length -- ) rot if refuse else 2drop then ;
: damaged ( -- ) s" the file is damaged" refuse ;
: damaged-if ( flag -- ) if damaged then ;
: no-memory-if ( flag -- ) s" there is not enough memory" refuse-if ;
: refused? ( code -- flag ) \ for the result of CATCH. Other errors go on.
  dup 0<> over refused <> and if throw then  0<> ;

\ ---- Memory that is only needed until a file has been read

structure
  cell: work-address
  cell: work-pages
end-structure work-size
8 work-size table: nth-work
0 value work-count
: bytes>pages ( n -- n ) 4095 + 4096 / 1 max ;
: some-pages { n -- address }
  n 1 pages-free 1+ within 0= no-memory-if  n pages dup 0= no-memory-if ;
: work { bytes | address entry -- address } \ It can have any contents.
  bytes bytes>pages some-pages to address
  work-count ['] nth-work need-entry to entry
  address entry work-address !  bytes bytes>pages entry work-pages !  1 +to work-count
  address ;
: clean-work ( bytes -- address ) dup work dup rot erase ;
: free-work ( -- )
  work-count 0 ?do i nth-work dup work-address @ swap work-pages @ free-pages loop  0 to work-count ;

\ ---- The file. Everything that is read from it is checked first.

0 value file-start  0 value file-length
: use-bytes ( address length -- ) to file-length to file-start ;
: in-file? { offset length -- flag }
  offset 0< length 0< or if false exit then
  offset file-length > if false else length file-length offset - > 0= then ;
: at-file ( offset length -- address ) \ where these bytes are
  over swap in-file? 0= damaged-if  file-start + ;
: left-after ( offset -- n ) file-length swap - 0 max ;
\ Numbers that begin with the lowest byte, and those that begin with the highest one
: small8  ( offset -- n ) 1 at-file c@ ;
: small16 ( offset -- n ) 2 at-file w@ ;
: small32 ( offset -- n ) 4 at-file l@ ;
: signed32 ( offset -- n ) small32 dup $7fffffff > if $100000000 - then ;
: large16 ( offset -- n ) 2 at-file net-w@ ;
: large32 ( offset -- n ) 4 at-file net-l@ ;

export problem refuse refuse-if damaged damaged-if no-memory-if refused?
export bytes>pages some-pages work clean-work free-work
export file-length use-bytes in-file? at-file left-after small8 small16 small32 signed32 large16 large32
