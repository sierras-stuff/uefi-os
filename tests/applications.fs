\ Applications with a file: the menu from these files, loading in the process, and what happens if something is wrong.
new
look-inside driver-words internals system-words internals gui-words internals
first-process @ constant before

\ Lines of an application file. Only the first one with a key counts for most keys, and blanks around a value do not.
create lines 1000 allot  0 value lines-length
: lines: ( "text" -- ) 10 parse { text length } text lines lines-length + length move  length +to lines-length  10 lines lines-length + c!  1 +to lines-length ;
: value-is ( key length text length -- flag ) 2swap lines lines-length 2swap value-of-key text= ;
lines: title:  Some app  
lines: load: a
lines: load: b c
lines: may: run commands
T{ s" title:" s" Some app" value-is s" load:" s" a" value-is s" opens:" s" " value-is -> true true true }T
variable loads  0 loads !  create last-load 20 allot
: count-load 1 loads +! last-load place-text ;
T{ lines lines-length s" load:" ' count-load each-value loads @ last-load count s" b c" text= -> 2 true }T

\ The system has loaded nothing of its applications, and the menu has all of them.
: listed? ( title length -- flag ) find-application 0< 0= ;
T{ s" Clock" listed? s" Mandelbrot" listed? s" Settings" listed? s" Files" listed? s" Web" listed? -> true true true true true }T
: known? ( name length -- flag ) forth-list find-in 0<> ;
T{ s" clock-words" known? s" page-words" known? s" gui-words" known? -> false false true }T

\ Starting each of them, with frames by hand
true canvas
: window-of ( title length -- xt ) check-application entry-word @ ;
: host-of-app ( title length -- host ) window-of own-host ;
: frame-of { host -- } begin-hosts host host-process @ wait-for-process host show-host ;
: works? { title length -- flag } \ draws something, and ends with its window
  title length start-application  title length host-of-app frame-of  title length host-of-app frame-of
  title length host-of-app host-length @ 300 >  title length window-of close-window ;
T{ s" Clock" works? s" Mandelbrot" works? s" Settings" works? s" Files" works? s" Web" works? -> true true true true true }T
T{ first-process @ before = s" clock-words" known? -> true false }T
\ Only those whose files say so may run commands.
: rights-of { title length -- n } title length start-application title length host-of-app host-process @ process-rights @ title length window-of close-window ;
T{ s" Settings" rights-of s" Clock" rights-of -> may-command 0 }T

\ An application of the user is on the main disk. It can have machine code, and can open a text.
: to-file ( "name" -- ) lines lines-length parse-name write-file  0 to lines-length ;
0 to lines-length
lines: part own-words
lines: variable got  0 got !
lines: code six ( -- n )
lines:   mov eax, 6
lines:   dpush rax
lines:   ret
lines: end-code
lines: : own-window six 6 = if $ff00ff 10 10 20 20 box then ;
lines: : own-open nip got !  got @ 77 pass-key drop ;
lines: : own-start ['] own-window draw-with ;
lines: export own-start own-open
to-file own-program
lines: title: Own
lines: load: own-program
lines: start: own-start
lines: opens: own-open
to-file own.app
T{ s" Own" listed? read-applications s" Own" listed? s" Clock" listed? -> false true true }T
: own-host-now ( -- host ) s" Own" host-of-app ;
start Own
T{ own-host-now frame-of own-host-now frame-of own-host-now host-length @ -> command-bytes }T
: no-keys ( -- ) begin passed-key 0= until ;
no-keys
T{ s" pear" s" Own" open-with passed-key -> 77 }T
s" Own" window-of close-window
T{ s" pear" s" Own" open-with passed-key s" Own" window-of close-window -> 77 }T
s" pear" s" Clock" open-with
\ expect: error: that application cannot open anything
T{ s" own-words" known? first-process @ before = -> false true }T

\ The code of a process is on pages that it cannot write to, and it cannot put code anywhere else.
: own-code s" part x-words code five mov eax, 5 end-code 0 ' five >body @ c!" evaluate ;
safely own-code
\ expect some error
: other-place here code-area 2 (put-code) ;
safely other-place
\ expect: error: the process has no memory for code there

\ Mistakes in the files. The window closes after an error in the program, and the others stay.
lines: title: Broken
lines: load: no-such-file
lines: start: nothing
to-file broken.app
lines: load: own-program
to-file no-title.app
read-applications
\ expect: error: an application needs a name of 1 to 24 characters
\ expect: no-title.app is left out of the menu
start Broken
T{ s" Broken" host-of-app dup begin-hosts host-process @ wait-for-process ' show-host catch nip 0<> s" Broken" listed? -> true true }T
\ expect: error: there is no file of that name
s" Broken" window-of close-window
lines: title: Broken
lines: load: own-program
lines: start: drop-nothing
to-file broken2.app

\ Without the files, they leave the menu.
delete own.app
delete own-program
delete broken.app
delete broken2.app
delete no-title.app
T{ read-applications s" Own" listed? s" Broken" listed? s" Clock" listed? -> false false true }T
T{ first-process @ before = -> true }T
false canvas page
0 to raise-word  0 to focus
