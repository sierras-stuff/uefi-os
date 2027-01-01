\ Description files. Each has lines such as "title: Clock", and describes an application (common/ui/app-files.fs), a driver
\ (kernel/system/drivers.fs) or a library. In all of them, these lines name the program:
\
\   uses:     a library that the program needs
\   load:     a file with the program
\
\ There can be several of both. The file of the library http is libraries/http/http.lib, and has no other lines.
\
\ The program is loaded in the process that runs it, and nowhere else. The files of the system are in its folder
\ forth, and the names after LOAD: are then those in that folder. Others are on the main disk, where the names of
\ libraries end with ".lib".

: trim ( text length -- text length ) \ without blanks around it
  begin dup if over c@ bl <= else false then while 1 /string repeat
  begin dup if 2dup last-char bl <= else false then while 1- repeat ;

\ Runs a word for each line that begins with this key: "value length --"
: each-value { text length key size xt | line line-length -- }
  begin length while
    text length 10 split to line-length to line  to length to text
    line-length size < 0= if
      line size key size text= if line line-length size /string trim xt execute then
    then
  repeat ;
0 value found-value  0 value found-length
: note-value ( value length -- ) found-length 0= if to found-length to found-value else 2drop then ;
: value-of-key ( text length key length -- value length ) \ the first one, or an empty text
  0 to found-length  ['] note-value each-value  found-value found-length ;

\ ---- The words that a program gets. Its process has a copy of the dictionary, where the user may have defined
\ words with the same names as others that the program uses. So it only keeps what was there at an earlier time: for drivers
\ when they started first, and for applications when the system was complete.

structure
  cell: noted-list                       \ 0 after the last one
  cell: noted-word                       \ the newest word in it
end-structure noted-size
64 noted-size table: words-for-drivers
64 noted-size table: words-for-applications
: note-words { noted | list n -- } \ NOTED is one of these tables.
  0 to n  0 to list
  begin list next-wordlist to list
    list  n noted need-entry noted-list !
  list while
    list @  n noted execute noted-word !  1 +to n
  repeat ;
: noted-place { list noted | n -- address | 0 } \ Like the list itself, this leads to its words, but only to those of that time.
  0 to n
  begin n noted execute dup noted-list @ while
    dup noted-list @ list = if noted-word exit then  drop 1 +to n
  repeat drop 0 ;
: noted-newest ( list noted -- word | 0 ) noted-place dup if @ then ;
\ FORGET can have freed a list of the system, and its address can be that of another one now. Then the word is not in it.
: forget-newer { list noted | word -- }
  list noted noted-newest to word
  word 0= if 0 list ! exit then  word list link-to if word list ! then ;
\ The program does not search these either.
: forget-parts { noted | n list -- }
  part-count to n
  begin n while  -1 +to n  n >part @ to list  list noted noted-newest 0= if list drop-part then  repeat ;
\ A program about words, such as SEE, still needs all of them at times. WITH-ALL-WORDS runs a word while the lists are as they
\ were in the kernel.
64 noted-size table: words-before
: change-lists { | n list -- }
  begin n words-before noted-list @ to list  list while
    list @  n words-before noted-word @ list !  n words-before noted-word !  1 +to n
  repeat ;
: with-all-words ( i*x xt -- j*x ) change-lists catch change-lists throw ;
: only-noted-words { noted | list -- } \ in the process
  ['] words-before note-words
  0 to list  begin list next-wordlist to list  list while list noted forget-newer repeat  noted forget-parts ;

\ ---- Loading the program, in its process

false value from-system                  \ whether what is being loaded is in the folder of the system
0 value own-text  0 value own-length     \ the file that describes the program
names: loaded-libraries
255 constant max-library-file
create library-file max-library-file 1+ allot

\ What is not in the folder of the system needs the words for files, which come later (common/ui/app-files.fs).
0 value user-reader                      \ name length -- text length
0 value user-file?                       \ name length -- flag
: program-part ( name length -- text length ) from-system if read-part else user-reader execute then ;
: load-program-file ( name length -- ) from-system if load-part else program-part evaluate then ;

\ A library is loaded once, even if several others need it. One of the system comes before one of the user.
0 value load-library                     \ a word, as libraries can use others: name length --
: load-parts ( text length -- ) \ of a program or a library
  2dup s" uses:" load-library each-value
  default-words  s" load:" ['] load-program-file each-value ;
: find-library { name length -- } \ sets LIBRARY-FILE and FROM-SYSTEM
  length 1 41 within 0= abort" the name of a library has 1 to 40 characters"
  s" libraries/" library-file place-text  name length library-file append-text  [char] / library-file append-char
  name length library-file append-text  s" .lib" library-file append-text
  library-file count system-file? to from-system
  from-system 0= if
    name length library-file place-text  s" .lib" library-file append-text
    user-file? dup if library-file count rot execute then
    0= if name length s" is not a library" error-about then
  then ;
: need-library { name length | before -- }
  name length loaded-libraries find-name if drop exit then
  0 name length loaded-libraries add-name  \ before it is loaded, in case two libraries need each other
  from-system to before
  name length find-library  library-file count program-part load-parts
  before to from-system ;
' need-library to load-library

: load-described ( text length noted -- )
  only-noted-words  decimal  to own-length to own-text
  own-text own-length load-parts  default-words ;
: run-key ( i*x key length -- j*x ) \ runs the word that the line names
  own-text own-length 2swap value-of-key
  dup 0= abort" a line is missing in the file that describes the program"  evaluate ;

export trim
