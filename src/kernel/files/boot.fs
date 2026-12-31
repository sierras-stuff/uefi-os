\ Loads the rest of Forth from the disk that the system starts from. This is the last file
\ that is a part of the kernel.
\
\ The firmware has read only the kernel. Its disk has to be found again: it is the first
\ one with both the kernel and the list of Forth files. The Makefile puts them there.

-1 value system-volume                   \ its number

: system-here? ( -- flag ) \ on the current volume
  s" efi/boot/bootx64.efi" fat-exists?  s" forth/load.fs" fat-exists? and ;
: look-for-system ( -- )
  find-volumes
  volume-count 0 ?do
    i volume!  ['] system-here? catch 0= if if i to system-volume unloop exit then then
  loop ;
\ Some USB disks take several seconds to start.
10000 constant longest-start
: find-system ( -- )
  look-for-system
  begin system-volume 0<  usb-controllers 0<> and  uptime longest-start < and while
    drives  settle-usb  drives <> if
      false to volumes-known  0 to volume-count  look-for-system
    then
  repeat
  false to accepts-disks
  system-volume 0< abort" no disk has the files of Forth, in the folder forth" ;

\ The server for files is one of the files that this has to load. From then on, it reads them, and
\ PROGRAMS.FS changes the value READS-PART.
: with-fat ( path length -- text length true | false )
  fat-path 2dup fat-exists? if fat-read true else 2drop false then ;
' with-fat value reads-part
create part-path 256 allot
: read-part ( name length -- text length )
  alone  dup 200 > abort" that name is too long"
  s" 0:forth/" part-path place-text  2dup part-path append-text
  system-volume [char] 1 + part-path 1+ c!
  part-path count reads-part execute 0= if s" is not on the disk of the system" error-about then
  2swap 2drop ;

\ An error message does not say where the error was, so this does. A part can include others,
\ and then only the innermost one matters.
false value place-told
: line-of-error ( text length -- n )
  \ The error was noticed after the word and the blank or line end that follows it.
  error-place 1- 2 pick - 0 max min      \ text and what is before the error
  1 -rot bounds ?do i c@ 10 = if 1+ then loop ;
: tell-place ( text length name length -- )
  place-told if 2drop 2drop exit then  true to place-told
  ." in forth/" type ." , line " line-of-error 0 .r cr ;

: load-part { name length | text size -- }
  false to place-told
  name length read-part to size to text
  text size ['] evaluate catch           \ code, and what it leaves instead of the text after an error
  dup if text size name length tell-place then
  text size free-file throw ;
\ INCLUDE loads a file of the folder forth, such as "user/web/page.fs". LOAD.FS and the MAIN.FS of each
\ folder consist of these.
0 value included                         \ how many files
: include ( "name" -- ) included 1+ to included  parse-name load-part ;

: load-all ( -- )
  find-system  0 to included  s" load.fs" load-part
  \ An empty file has no errors, but without the others there is not even a prompt.
  included 0= abort" forth/load.fs does not include any files" ;
: load-system ( -- )
  ['] load-all catch
  default-words                          \ also after an error in the middle of a list
  dup if ." Forth is not complete." cr then throw ;

export include
load-system
