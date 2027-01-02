\ Programs: the applications that have a file (user/ui/app-files.fs), and their windows. Nothing here knows a
\ certain application, and the system works without any. app-files.fs finds the files and fills in the table.

100 constant max-kinds
structure
  cell: program-system                   \ whether the file is in the folder of the system
  cell: program-rights
  cell: program-windowed                 \ whether it has a window
  cell: program-opens                    \ whether it can open something
  cell: program-windows                  \ how many windows it can have at once, or ANY-NUMBER
  max-kinds 1+ bytes: program-kinds      \ endings of the files that it is for, with blanks between them
  max-path 1+ bytes: program-file        \ empty if this place in the table is free
end-structure program-entry
16 program-entry table: nth-program
$7fffffffffffffff constant any-number

\ Each window has something like a word that stands for it, with this data. It is in use as long as it has a host. These words
\ are in a table instead of the dictionary, as there can be any number of them: FREE-PLACE begins each as a copy of A-WINDOW.
structure
  cell: place-program
  cell: place-number                     \ among the windows of the program, from 0
  cell: place-unused                     \ whether the window has nothing in it yet
  cell: place-copies                     \ while FOCUS is this, Ctrl-C is a key
  max-path 1+ bytes: place-shows         \ what it has opened, such as a file
end-structure place-size
: window-place: ( "name" -- ) create here place-size allot place-size erase
  does> drop true abort" this window needs a process" ;
window-place: a-window
0 >body constant word-header
16 word-header place-size + table: window-entry
: nth-place ( n -- xt ) window-entry ;
: place-room ( -- n ) ['] window-entry room-of ;

\ ---- Finding windows

: window-process ( xt -- process | 0 ) own-host dup if host-process @ then ;
: window-of? { xt program -- flag } xt >body place-program @ program =  xt own-host 0<> and ;
: place? ( xt -- flag ) ['] window-entry entry-number 0< 0= ;
: window-count { program -- n } 0 place-room 0 do i nth-place program window-of? if 1+ then loop ;
\ The one that was used last
: last-window { program | xt found used -- xt | 0 }
  -1 to used
  place-room 0 do
    i nth-place to xt
    xt program window-of? if xt when-used used > if xt to found  xt when-used to used then then
  loop found ;

\ A process that asks for a window does not count, as it waits for the answer.
: other-window-of? { xt program -- flag }
  xt program window-of? if  caller 0=  xt window-process caller <> or  else false then ;
: unused-window { program -- xt | 0 }
  place-room 0 do
    i nth-place program other-window-of? if i nth-place >body place-unused @ if i nth-place exit then then
  loop 0 ;
\ The text is only the name of a file if the windows of the application show files. Others get addresses or commands.
: window-showing { text length program | xt plain? -- xt | 0 }
  length 0= if 0 exit then
  place-room 0 do
    i nth-place to xt
    xt program other-window-of? if
      xt >body place-shows c@ if
        plain? 0= if text length plain-name to length to text  true to plain? then
        xt >body place-shows count text length text= if xt exit then
      then
    then
  loop 0 ;
\ The window of the process that a service works for
: caller-window ( -- xt | 0 )
  caller if place-room 0 do i nth-place window-process caller = if i nth-place unloop exit then loop then  0 ;

\ ---- Opening windows

: free-place ( -- xt )
  -1 place-room 0 do i nth-place own-host 0= if drop i leave then loop
  dup 0< if drop place-room then  ['] window-entry need-entry
  ['] a-window over word-header move ;
: number-taken? { n program | xt -- flag }
  place-room 0 do
    i nth-place to xt  xt program window-of? if xt >body place-number @ n = if true exit then then
  loop false ;
: free-number { program | n -- n } begin n program number-taken? while 1 +to n repeat n ;
: new-process { program | new -- process } \ that can load the program
  process to new  program program-rights @ new process-rights !  program new process-program !
  program program-file count new mail  program program-system @  3 0 ['] set-app-file new in-process  new ;
: new-window { program | xt place number new -- xt }
  program window-count program program-windows @ >=
  abort" that application cannot have more windows; close one"
  free-place to xt  xt >body to place  program free-number to number
  program new-process to new  number 1 0 ['] set-window-number new in-process
  xt ['] app-window new add-window
  place place-size erase  program place place-program !  number place place-number !  xt ;
: show-place ( xt -- ) \ with the keys where they were the last time
  ['] app-focus >body over window-process get-value ?dup if over own-host gives-focus else dup own-host to loading-host then
  show-window ;

\ From the menu. With several windows, this is for a new one.
: start-program ( program -- )
  alone { program | xt }
  program program-windows @ 1 = if program last-window else program unused-window then to xt
  xt if xt else program new-window then show-place ;
: show-program ( program -- ) alone dup last-window ?dup if nip else new-window then show-place ;

: open-in-window { text length xt | process -- }
  xt window-process to process  text length process mail  2 0 ['] open-in-app process in-process ;
\ A new window only stays if this works.
: open-with-program ( text length program -- )
  alone { text length program | xt new? }
  program program-opens @ 0= abort" that application cannot open anything"
  text length program window-showing to xt
  xt 0= if program unused-window to xt then
  xt 0=  program program-windows @ 1 = and if program last-window to xt then
  xt 0= if program new-window to xt  true to new? then
  text length xt ['] open-in-window catch ?dup if new? if xt end-own then throw then
  xt show-place ;

\ ---- What a window tells the desktop about itself

: shows-for { text length unused? | xt place -- }
  caller-window to xt  xt 0= if exit then  xt >body to place
  text length borrow max-path min place place-shows place-text  unused? place place-unused ! ;
: shows ( text length unused? -- ) true abort" only the process of a window can say what it shows" ;
3 0 ' shows-for service-by shows
: shown-elsewhere-for? ( text length -- flag )
  borrow caller-window dup if >body place-program @ window-showing 0<> else drop 2drop false then ;
: shown-elsewhere? ( text length -- flag ) 2drop false ;
2 1 ' shown-elsewhere-for? service-by shown-elsewhere?
: window-number ( -- n ) caller-window dup if >body place-number @ then ;
0 1 service window-number
: copies-at ( focus -- ) caller-window dup if >body place-copies ! else 2drop then ;
1 0 service copies-at
: key-copies? ( -- flag ) \ whether Ctrl-C is a key where the focus is
  focus if
    place-room 0 do
      i nth-place >body place-copies @ focus = if i nth-place own-host if true unloop exit then then
    loop
  then false ;

\ After the last window of a frame. TAKES-CTRL-C says whether Ctrl-C is a key.
: end-windows ( -- ) copies key-copies? or  busy? 0= and takes-ctrl-c ! ;

export end-windows
export shows shown-elsewhere? window-number copies-at
