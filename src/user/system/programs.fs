\ Loading a program in the process that runs it: a driver, or an application. common/system/program-files.fs reads the file that
\ describes it.

\ ---- The process keeps the words that were noted, and loses the others.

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

\ What is not in the folder of the system needs the words for files, which come later (user/ui/app-files.fs).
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
: already-there? ( text length -- flag ) \ whether the system has loaded this library itself
  s" words:" value-of-key  dup if default-words find-word 0<> else nip then ;
: need-library { name length | before text size -- }
  name length loaded-libraries find-name if drop exit then
  0 name length loaded-libraries add-name  \ before it is loaded, in case two libraries need each other
  from-system to before
  name length find-library  library-file count program-part to size to text
  text size already-there? 0= if text size load-parts then
  before to from-system ;
' need-library to load-library

: load-described ( text length noted -- )
  only-noted-words  decimal  to own-length to own-text
  own-text own-length load-parts  default-words ;
: run-key ( i*x key length -- j*x ) \ runs the word that the line names
  own-text own-length 2swap value-of-key
  dup 0= abort" a line is missing in the file that describes the program"  evaluate ;
