\ Application files. Each describes an application with lines such as "title: Clock", and the system makes its
\ menu and some of its commands from them. Nothing of the application is loaded before it starts, and then only in
\ its own process.
\
\   uses:     a library that the program needs
\   load:     a file with the program (common/system/program-files.fs)
\   command:  a word for the prompt, and what it takes (kernel/gui/app-files.fs)
\   offers:   what Tab can add to the line of a command
\   category: the menu that has the application, such as Files
\   may:      "run commands" if the application may run commands in the kernel
\
\ An application with a window also has these. One without START: only has commands.
\
\   start:    a word that prepares the window, and says with DRAW-WITH what draws it
\   title:    the name in the menu
\   opens:    a word that gets a text, such as the name of a file
\   job:      "prompt" if this is the window for commands, or "background" if its first command shows a file behind the windows, which
\             needs no window. Of several, the first one is.
\   windows:  how many windows it can have at once, each with a process of its own. Without this line, it is one.
\
\ There can be several lines with USES:, LOAD: and COMMAND:.

\ ---- In the process of the application

create own-app-file max-path 1+ allot    \ which file describes it
0 value app-drawer                       \ the word that draws the window, once the program is loaded
0 value app-focus                        \ what gets the keys when the window is shown again

: draw-with ( xt -- ) to app-drawer ;
: set-app-file ( name length system? -- ) to from-system  own-app-file place-text ;
\ Applications and libraries can also be on the main disk. Their text stays in memory as long as the process.
' read-file to user-reader  ' file-exists? to user-file?
: load-program ( -- ) own-app-file count program-part ['] words-for-applications load-described ;
\ The kernel tells the process of a window its number, so that each is a little higher and further left than the one before.
: set-window-number ( n -- ) -20 * to window-shift ;
: load-app ( -- )
  load-program  own-app-file count recall-place  s" start:" run-key
  app-drawer 0= abort" the application has not said what draws its window"  focus to app-focus ;
: app-window ( -- ) app-drawer 0= if load-app then  app-drawer execute  own-app-file count save-place ;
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
