\ Application files. Each describes an application with lines such as "title: Clock", and the system makes its
\ menu and some of its commands from them. Nothing of the application is loaded before it starts, and then only in
\ its own process.
\
\   uses:     a library that the program needs
\   load:     a file with the program
\   command:  a word for the prompt, and what it takes (kernel/gui/app-files.fs)
\   may:      "run commands" if the application may run commands in the kernel
\
\ An application with a window also has these. One without START: only has commands.
\
\   start:    a word that prepares the window, and says with DRAW-WITH what draws it
\   title:    the name in the menu
\   opens:    a word that gets a text, such as the name of a file
\   windows:  how many windows it can have at once, each with a process of its own. Without this line, it is one.
\
\ There can be several lines with USES:, LOAD: and COMMAND:.
\
\ A library has a file, too, with lines for USES: and LOAD:. That of the library http is libraries/http/http.lib.
\
\ The files of the system are in its folder forth, and the names after LOAD: are then those in that folder. Others are
\ on the main disk, where the names of these files end with ".app" and ".lib".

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

\ ---- The words that an application gets. Its process has a copy of the dictionary, where the user may have defined
\ words with the same names as others that the application uses. So it only keeps what was there when the system had started.

128 constant max-noted
max-noted 16 * buffer: noted-lists       \ for each list, its address and its newest word
0 value noted-count
: note-system-words ( -- )
  0 to noted-count  0
  begin next-wordlist dup while
    noted-count max-noted = abort" the system has too many wordlists"
    dup noted-lists noted-count 16 * + !  dup @ noted-lists noted-count 16 * + cell+ !  1 +to noted-count
  repeat drop ;
: noted-newest { list -- word | 0 }
  noted-count 0 ?do  noted-lists i 16 * + dup @ list = if cell+ @ unloop exit then drop  loop 0 ;
\ FORGET can have freed a list of the system, and its address can be that of another one now. Then the word is not in it.
: forget-newer { list | word -- }
  list noted-newest to word
  word 0= if 0 list ! exit then  word list link-to if word list ! then ;
: only-system-words ( -- ) \ in the process
  0 begin next-wordlist dup while dup forget-newer repeat drop ;

\ ---- In the process of the application

create own-app-file max-path 1+ allot    \ which file describes it
false value from-system                  \ whether what is being loaded is in the folder of the system
0 value app-drawer                       \ the word that draws the window, once the program is loaded
0 value app-focus                        \ what gets the keys when the window is shown again
0 value own-app-text  0 value own-app-length
names: loaded-libraries
create library-file max-path 1+ allot

: draw-with ( xt -- ) to app-drawer ;
: set-app-file ( name length system? -- ) to from-system  own-app-file place-text ;
: app-part ( name length -- text length ) from-system if read-part else read-file then ;
: load-for-app ( name length -- )
  from-system if load-part exit then
  read-file { text length } text length evaluate  text length free-file ;

\ A library is loaded once, even if several others need it. One of the system comes before one of the user.
0 value load-library                     \ a word, as libraries can use others: name length --
: load-parts ( text length -- ) \ of an application or a library
  2dup s" uses:" load-library each-value
  default-words  s" load:" ['] load-for-app each-value ;
: find-library { name length -- } \ sets LIBRARY-FILE and FROM-SYSTEM
  length 1 41 within 0= abort" the name of a library has 1 to 40 characters"
  s" libraries/" library-file place-text  name length library-file append-text  [char] / library-file append-char
  name length library-file append-text  s" .lib" library-file append-text
  library-file count system-file? to from-system
  from-system 0= if
    name length library-file place-text  s" .lib" library-file append-text
    library-file count file-exists? 0= if name length s" is not a library" error-about then
  then ;
: need-library { name length | before -- }
  name length loaded-libraries find-name if drop exit then
  0 name length loaded-libraries add-name  \ before it is loaded, in case two libraries need each other
  from-system to before
  name length find-library  library-file count app-part load-parts
  before to from-system ;
' need-library to load-library

: run-key ( i*x key length -- j*x ) \ runs the word that the line names
  own-app-text own-app-length 2swap value-of-key
  dup 0= abort" a line is missing in the application file"  evaluate ;
: load-program ( -- )
  only-system-words  decimal
  own-app-file count app-part to own-app-length to own-app-text
  own-app-text own-app-length load-parts  default-words ;
: load-app ( -- )
  load-program  s" start:" run-key
  app-drawer 0= abort" the application has not said what draws its window"  focus to app-focus ;
: app-window ( -- ) app-drawer 0= if load-app then  app-drawer execute ;
: need-app ( -- ) app-drawer 0= if load-app then ;
\ The word can choose what gets the keys.
: open-in-app ( text length -- ) need-app  app-focus to focus  s" opens:" run-key  focus to app-focus ;
\ For commands. The name of the word and its N arguments are counted texts, one after the other.
: run-with-arguments { address n | action -- }
  address to action
  n 0 ?do address count + to address  address count loop
  action count evaluate ;
: run-in-app ( address n -- ) need-app run-with-arguments ;
: run-program ( address n -- ) load-program run-with-arguments ;    \ without a window

export draw-with
