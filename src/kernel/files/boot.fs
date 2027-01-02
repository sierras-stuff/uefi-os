\ Loads the rest of Forth. This is the last file that is a part of the kernel. The loader has read all files of the folder
\ forth into memory (boot/files.c), where they stay, so a file can be included at any time.

default-words part file-words

structure                                \ see struct boot_file in boot.h
  cell: file-link                        \ the next one
  cell: file-name-length
  cell: file-bytes
  0 bytes: file-text                     \ the name, and then the contents
drop
kernel' boot_files @ constant first-file
: find-part { name length | file -- file | 0 }
  first-file to file
  begin file while
    file file-text file file-name-length @ name length text= if file exit then  file file-link @ to file
  repeat 0 ;
\ Before the applications are loaded, the process of each one asks where its libraries are.
: system-file? ( name length -- flag ) find-part 0<> ;
: read-part { name length | file -- text length }
  name length find-part to file
  file 0= if name length s" is not in the folder forth" error-about then
  file file-text file file-name-length @ +  file file-bytes @ ;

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
  dup if text size name length tell-place then  throw ;

\ INCLUDE loads a file of the folder forth, such as "applications/internet/web/page.fs". LOAD.FS and the MAIN.FS of each
\ folder consist of these.
0 value included                         \ how many files
: include ( "name" -- ) included 1+ to included  parse-name load-part ;

: load-all ( -- )
  first-file 0= abort" the disk of the system has no folder forth with files"
  0 to included  s" load.fs" load-part
  \ An empty file has no errors, but without the others there is not even a prompt.
  included 0= abort" forth/load.fs does not include any files" ;
: load-system ( -- )
  ['] load-all catch
  default-words                          \ also after an error in the middle of a list
  dup if ." Forth is not complete." cr then throw ;

export include
load-system
