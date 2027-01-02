\ Data that windows share with the commands (src/kernel/ui/shared.fs). The frames are drawn by hand, without the desktop.
new
look-inside system-words internals
5000 to frame-patience-ms                \ No window is late.
shared-words constant words-before
true canvas
: one-frame ( xt -- ) begin-hosts own-host show-host ;
: in-window ( address xt -- n ) own-host host-process @ get-value ;

\ The window gets what a command has changed, and the command sees what the window has changed.
variable both-ways  shared  5 both-ways !
variable alone-there  5 alone-there !
: adds ( -- ) 1 both-ways +!  1 alone-there +! ;
' adds open-window
T{ ' adds one-frame both-ways @ alone-there @ -> 6 5 }T
100 both-ways !  100 alone-there !
T{ ' adds one-frame both-ways @ alone-there @ alone-there ' adds in-window -> 101 100 7 }T

\ A value, an array whose size is no multiple of 8, and a text
7 value level  shared
create bytes-there 13 allot  shared  bytes-there 13 erase
create some-name 32 allot  shared  s" first" some-name place-text
0 value seen-length
: changes ( -- ) 1 +to level  12 bytes-there 12 + c!  3 bytes-there c!  some-name c@ to seen-length  s" from the window" some-name place-text ;
' changes open-window
T{ ' changes one-frame level bytes-there c@ bytes-there 1+ c@ bytes-there 12 + c@ -> 8 3 0 12 }T
T{ some-name count s" from the window" text= ' seen-length >body ' changes in-window -> true 5 }T
\ What lies after the array is no part of it.
T{ bytes-there 13 + c@ bytes-there 13 + ' changes in-window 255 and = -> true }T

\ While a window draws, commands go on. The change of the command stays, and so does what the window did elsewhere.
create pair 0 , 0 ,  shared
: slow-change ( -- ) 50 ms 1 pair !  1 pair cell+ ! ;
' slow-change open-window
: meanwhile ( -- ) begin-hosts ['] slow-change own-host start-host  9 pair !  ['] slow-change own-host show-host ;
T{ meanwhile pair @ pair cell+ @ -> 9 1 }T
T{ ' slow-change one-frame pair @ -> 1 }T

\ Changes before an error count as well.
: changes-and-fails ( -- ) 77 both-ways !  1 0 / drop ;
' changes-and-fails open-window
T{ ' changes-and-fails ' one-frame catch nip both-ways @ -> -1 77 }T
\ expect: error: divide error
' changes-and-fails close-window
true canvas                              \ An error turns it off.

\ A window only knows what was defined before it was opened. Its process has no such word.
variable later  shared  3 later !
T{ ' adds one-frame later @ -> 3 }T

\ Only data can be shared. The same word is only noted once, and a new one of the same name is another one.
: no-data ;  shared
\ expect: error: only a variable, a value or other data can be shared
8 16 table: nth-thing  shared
\ expect: error: only a variable, a value or other data can be shared
true canvas
T{ shared-words  variable once  shared shared  shared-words swap - -> 1 }T
5 once !  variable once  shared  6 once !
: reads-once ( -- ) 1 once +! ;
' reads-once open-window
T{ ' reads-once one-frame once @ -> 7 }T

\ FORGET ends the sharing. An open window then goes on with its copy, and the place in the table is free.
forth wordlist passing-words
variable passing-by  shared  1 passing-by !
: passes ( -- ) 1 passing-by +! ;  ' passes open-window
T{ ' passes one-frame passing-by @ -> 2 }T
look-inside system-words internals
passing-words ' passes passing-by forth forget passing-words  look-inside system-words internals
constant old-place  constant passes-word
T{ passes-word one-frame passes-word one-frame old-place @ old-place passes-word in-window -> 2 4 }T
passes-word close-window
T{ shared-words  variable after-that  shared  shared-words = -> true }T

\ Without the windows, their memory is free again.
' adds close-window  ' changes close-window  ' slow-change close-window  ' reads-once close-window
pages-free constant free-now
: opens-and-closes ( -- ) 20 0 do ['] adds dup open-window dup one-frame close-window loop ;
T{ opens-and-closes free-now pages-free - 4 < -> true }T

\ The line with SHARED is a part of the program.
new
variable kept  shared
save keeps-shared
look-inside
T{ program-text 1- s" variable kept  shared" text= -> true }T
delete keeps-shared
12 to frame-patience-ms  0 to focus  no-window
false canvas page
new
