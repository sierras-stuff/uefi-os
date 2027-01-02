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
: window-of ( title length -- xt ) check-application entry-word @ last-window ;
: host-of-app ( title length -- host ) window-of own-host ;
: frame-of { host -- } begin-hosts host host-process @ wait-for-process host show-host ;
: works? { title length -- flag } \ draws something, and ends with its window
  title length start-application  title length host-of-app frame-of  title length host-of-app frame-of
  title length host-of-app host-length @ 300 >  title length window-of close-window ;
T{ s" Clock" works? s" Mandelbrot" works? s" Settings" works? s" Files" works? s" Web" works? s" Editor" works? s" Hex editor" works? -> true true true true true true true }T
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
\ Without the line CATEGORY: it is in Programs. The line can also make a new one.
: category-name ( title length -- text length ) check-application entry-category @ category count ;
T{ s" Own" listed? read-applications s" Own" listed? s" Clock" listed? -> false true true }T
T{ s" Own" category-name s" Programs" text= s" Clock" category-name s" System" text= s" Web" category-name s" Internet" text= -> true true true }T
lines: title: Own
lines: category: Toys
lines: load: own-program
lines: start: own-start
lines: opens: own-open
lines: command: own-command own-start
to-file own.app
T{ read-applications s" Own" category-name s" Toys" text= -> true }T
\ The command APPLICATIONS lists it there, with its commands.
cr applications
\ expect: Toys
\ expect:   Own             own-command 
\ expect: System
: own-host-now ( -- host ) s" Own" host-of-app ;
start Own
T{ own-host-now frame-of own-host-now frame-of own-host-now host-length @ -> command-bytes }T
: no-keys ( -- ) begin passed-key 0= until ;
no-keys
T{ s" pear" s" Own" open-with passed-key -> 77 }T
s" Own" window-of close-window
T{ s" pear" s" Own" open-with passed-key s" Own" window-of close-window -> 77 }T
\ The text does not have to be the name of a file, so it can have a colon.
T{ s" : pear ;" s" Own" open-with passed-key  s" http://pear" s" Own" open-with passed-key  s" Own" window-of close-window -> 77 77 }T
s" pear" s" Clock" open-with
\ expect: error: that application cannot open anything
T{ s" own-words" known? first-process @ before = -> false true }T

\ An application can have several windows, which know their numbers. One that shows a text already is used for it
\ again, and so is one that has nothing in it. A new window only stays if it can open the text.
lines: part own-words
lines: create own-text 40 allot  create own-number 0 ,
lines: : own-window $ff00ff 10 10 20 20 box ;
lines: : own-open dup 0= abort" nothing to open" own-text place-text own-text count false shows ;
lines: : own-start window-number own-number !  s" " true shows  ['] own-window draw-with ;
lines: : own-say own-text place-text own-text 1+ c@ pass-key ;
lines: : own-fail 1 abort" that is all" ;
lines: export own-start own-open own-say own-fail
to-file own-program
lines: title: Own
lines: load: own-program
lines: start: own-start
lines: opens: own-open
lines: windows: 3
lines: command: own-show file
lines: command: own-tell address own-say
lines: command: own-stop nothing own-fail
to-file own.app
read-applications
: own ( -- program ) s" Own" check-application entry-word @ ;
: open-own ( text length -- window ) s" Own" open-with own last-window ;
T{ s" pear" open-own s" plum" open-own = s" PEAR" open-own s" pear" open-own = own window-count -> false true 2 }T
own start-program
own last-window window-process constant newest
0 0 ' need-app newest in-process
T{ s" fig" open-own window-process newest = own window-count -> true 3 }T
s" apple" open-own
\ expect: error: that application cannot have more windows; close one
: numbers ( -- n ) 0 place-room 0 do i nth-place dup own window-of? if >body place-number @ 1 swap lshift or else drop then loop ;
T{ numbers -> 7 }T
T{ s" plum" open-own close-window numbers own window-count -> 5 2 }T
\ The next one gets the number that is free.
T{ s" apple" open-own >body place-number @ -> 1 }T

\ The commands of an application are words of the system, in a list of their own. One with an action runs it in the window
\ that was used last, and its name stays when the application is gone.
T{ own-tell Hello passed-key -> char H }T
own-stop
\ expect: error: that is all
T{ s" own-show" command-list find-in 0<> s" edit" command-list find-in 0<> definition-changes @ read-applications definition-changes @ = -> true true true }T
: close-own ( -- ) place-room 0 do i nth-place own window-of? if i nth-place close-window then loop ;
close-own
own-tell Hello
\ expect: error: no window of this application is open
lines: title: Own
lines: load: own-program
lines: start: own-start
lines: command: words file
to-file own.app
read-applications
\ expect: error: a command has the name of a word of the system
\ expect: own.app is left out of the menu
own-show pear
\ expect: error: the application of this command is gone
lines: title: Own
lines: load: own-program
lines: start: own-start
lines: command: own-show fruit salad
to-file own.app
read-applications
\ expect: error: a command has a name, its arguments and the name of a word
\ expect: own.app is left out of the menu
delete own.app
T{ first-process @ before = -> true }T

\ Libraries. Each is loaded once, also if two others need it or if two need each other. A library of the system
\ comes first. An application without a window only has commands, and its words run in a process of their own.
lines: ." base "
lines: part base-words
lines: : six 6 ;
lines: export six
to-file base-program
lines: uses: middle
lines: load: base-program
to-file base.lib
lines: part middle-words
lines: : seven six 1+ ;
lines: export seven
to-file middle-program
lines: uses: base
lines: load: middle-program
to-file middle.lib
lines: : tell type space type space seven . ;
lines: : ask-key key emit key . ;
lines: create answer-text 20 allot
lines: : ask-line answer-text 20 accept answer-text swap type ;
lines: : fail-here 1 abort" it did not work" ;
lines: : hang-here begin again ;
lines: : say-ten 8 2 + . ;
lines: : say-rest [char] < emit type [char] > emit ;
to-file tool-program
lines: uses: middle
lines: uses: base
lines: uses: http
lines: load: tool-program
lines: command: tell-two address file tell
lines: command: tell-key nothing ask-key
lines: command: tell-line nothing ask-line
lines: command: tell-error nothing fail-here
lines: command: tell-never nothing hang-here
lines: command: tell-ten nothing say-ten
lines: command: tell-rest line say-rest
lines: offers: tell-rest red green
to-file tool.app
T{ application-count read-applications application-count = -> true }T
\ A command can have a name that the user has given to another word, which comes first at the prompt.
: hex-edit 12 ;
T{ application-count read-applications application-count = hex-edit -> true 12 }T
T{ s" hex-edit" system-word? s" dup" system-word? -> false true }T
cr tell-two one "a b" 5 .
\ expect: base a b one 7 5  ok
\ What follows can be for the command.
cr tell-two one
\ expect: base  one 7  ok
\ An argument can be the rest of the line, with all that is in it.
cr tell-rest one  "a b" 5 .
\ expect: base <one  "a b" 5 .> ok
cr tell-rest
\ expect: base <> ok
cr ." keys:" tell-key
x
\ expect: keys:base x10  ok
cr tell-line
some words
\ expect: base some words some words ok
tell-error
\ expect: error: it did not work
cr ." hangs" cr tell-never
\ until: hangs
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ first-process @ before = key-reader s" six" known? -> true 0 false }T
\ Only such a process and that of SAFELY can read keys.
0 value other
process to other
0 1 ' key? other in-process
\ expect: error: only the process of a command can read keys
T{ key-reader other end-process -> 0 }T
: look-for-key key? drop ;
T{ ' look-for-key run-apart key-reader -> 0 }T
\ Words that the user has defined, and the number base, do not matter to an application.
' accept constant first-accept
: accept 2drop 0 ;  hex
cr tell-line
some words
\ expect: base some words some words ok
cr tell-ten
\ expect: base 10  ok
\ A process can use commands, too. Their errors are thrown there, and they can read keys if it can. Afterwards, nothing is left.
cr safely tell-ten
\ expect: base 10  ok
decimal  : accept first-accept execute ;
: tell-twice cr s" tell-two one two" evaluate ['] tell-error catch cr ." caught " . cr ;
safely tell-twice
\ expect: base two one 7 base 
\ expect: error: it did not work
\ expect: caught -1 
: tell-keys cr ." keys:" tell-key ;
safely tell-keys
x
\ expect: keys:base x10  ok
: hang-there cr ." hangs inside" cr tell-never ;
safely hang-there
\ until: hangs inside
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ first-process @ before = key-reader -> true 0 }T
safely edit
\ expect: error: a process can only run commands without a window
lines: uses: no-such-library
lines: load: tool-program
lines: command: tell-error nothing fail-here
to-file tool.app
read-applications
tell-error
\ expect: error: no-such-library is not a library
lines: load: tool-program
lines: command: tell-error nothing
to-file tool.app
read-applications
\ expect: error: a command without a window needs the name of a word
\ expect: tool.app is left out of the menu
lines: load: tool-program
lines: command: tell-error nothing fail-here
lines: offers: tell-nothing red
to-file tool.app
read-applications
\ expect: error: the line offers: needs a command of this file
\ expect: tool.app is left out of the menu
delete tool.app
delete tool-program
delete base.lib
delete base-program
delete middle.lib
delete middle-program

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
lines: start: own-start
to-file no-title.app
lines: load: own-program
to-file nothing.app
read-applications
\ expect: error: an application needs a line with start or command
\ expect: nothing.app is left out of the menu
\ expect: error: an application needs a name of 1 to 24 characters
\ expect: no-title.app is left out of the menu
start Broken
\ The first picture can be late on a slow computer, and the error then comes with a later one.
: show-until-error { host | code -- flag }
  100 0 do
    host ['] show-host catch dup to code  if drop leave then
    begin-hosts host host-process @ wait-for-process
  loop code 0<> ;
T{ s" Broken" host-of-app show-until-error s" Broken" listed? -> true true }T
\ expect: error: there is no file of that name
s" Broken" window-of close-window
lines: title: Broken
lines: load: own-program
lines: start: drop-nothing
to-file broken2.app

\ Without the files, they leave the menu.
delete own-program
delete broken.app
delete broken2.app
delete no-title.app
delete nothing.app
T{ read-applications s" Own" listed? s" Broken" listed? s" Clock" listed? -> false false true }T
T{ first-process @ before = -> true }T
false canvas page
0 to focus
