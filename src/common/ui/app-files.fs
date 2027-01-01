\ Application files. Each describes an application with lines such as "title: Clock", and the desktop makes its
\ menu from them. Nothing of the application is loaded before it starts, and then only in its own process.
\
\   title:  the name in the menu
\   load:   a file with the program. There can be several of these lines.
\   start:  a word that prepares the window, and says with DRAW-WITH what draws it
\   opens:  a word that gets a text, such as the name of a file. This line is optional, and so is the next one.
\   may:    "run commands" if the application may run commands in the kernel
\
\ The files of the system are in its folder forth. A name after LOAD: is then one in that folder. Others are on
\ the main disk, with a name that ends in ".app".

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

\ ---- In the process of the application

create own-app-file max-path 1+ allot    \ which file describes it
false value app-of-system                \ whether that is in the folder of the system
0 value app-drawer                       \ the word that draws the window, once the program is loaded
0 value app-focus                        \ what gets the keys when the window is shown again
0 value own-app-text  0 value own-app-length

: draw-with ( xt -- ) to app-drawer ;
: set-app-file ( name length system? -- ) to app-of-system  own-app-file place-text ;
: app-part ( name length -- text length ) app-of-system if read-part else read-file then ;
: load-for-app ( name length -- )
  app-of-system if load-part exit then
  read-file { text length } text length evaluate  text length free-file ;
: run-key ( i*x key length -- j*x ) \ runs the word that the line names
  own-app-text own-app-length 2swap value-of-key
  dup 0= abort" a line is missing in the application file"  evaluate ;
: load-app ( -- )
  own-app-file count app-part to own-app-length to own-app-text
  own-app-text own-app-length s" load:" ['] load-for-app each-value
  default-words  s" start:" run-key
  app-drawer 0= abort" the application has not said what draws its window"  focus to app-focus ;
: app-window ( -- ) app-drawer 0= if load-app then  app-drawer execute ;
: open-in-app ( text length -- ) app-drawer 0= if load-app then  s" opens:" run-key ;

export draw-with
