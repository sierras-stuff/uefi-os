\ The applications that have a file (common/ui/app-files.fs). The kernel only reads the title and what the
\ application may do. The process of the window does the rest.

structure
  cell: place-system                     \ whether the file is in the folder of the system
  cell: place-rights
  cell: place-opens                      \ whether it can open something
  max-path 1+ bytes: place-file          \ empty if the place is free
end-structure place-size

\ A process can read the files of the system, to load its program. It gets a copy, which stays until it ends.
: read-part-for ( name length -- text length ) borrow read-part lend ;
2 2 ' read-part-for service-by read-part

\ Each place is a word, which stands for the window.
: app-place: ( "name" -- ) create here place-size allot place-size erase
  does> drop true abort" this window needs a process" ;
create app-places max-applications cells allot
: make-places ( -- ) max-applications 0 do s" app-place: app-place" evaluate  newest i cells app-places + ! loop ;
make-places
: nth-place ( n -- xt ) cells app-places + @ ;

: new-file-app { xt | new place -- }
  process to new  xt >body to place
  place place-rights @ new process-rights !
  xt ['] app-window new add-window
  place place-file count new mail  place place-system @  3 0 ['] set-app-file new in-process ;
: start-file-app ( xt -- )
  alone dup own-host ?dup if
    ['] app-focus >body swap host-process @ get-value ?dup if to focus then
  else app-count max-apps < if dup new-file-app then then  show-window ;
: open-with-app { text length xt | process -- }
  xt start-file-app
  xt own-host dup 0= if drop exit then  host-process @ to process
  text length process mail  2 0 ['] open-in-app process in-process ;

\ ---- Finding the files

: app-file? ( name length -- flag ) dup 4 > if dup 4 - /string s" .app" text= else 2drop false then ;
: same-place? { name length system? place -- flag }
  place place-system @ system? =  place place-file count name length text= and ;
: note-app { name length system? | free place -- } \ one that is known keeps its place, as its window may be open
  name length app-file? 0= if exit then
  max-applications 0 do
    i nth-place >body to place
    name length system? place same-place? if exit then
    free 0= place place-file c@ 0= and if place to free then
  loop
  free 0= abort" there are too many application files"
  system? free place-system !  name length free place-file place-text ;
: note-disk-app ( name length size folder? -- ) nip if 2drop else false note-app then ;
: note-all-apps { | file -- }
  first-file to file
  begin file while
    file file-text file file-name-length @ true note-app  file file-link @ to file
  repeat
  data-drive 0< shared-drive 0< and 0= if s" " ['] note-disk-app each-file then ;

: read-place { place | text length -- title length } \ The title stays in memory until the next one is read.
  place place-file count  place place-system @ if read-part else read-file then  to length to text
  text length s" may:" value-of-key s" run commands" text= if may-command else 0 then place place-rights !
  text length s" opens:" value-of-key nip 0<> place place-opens !
  text length s" title:" value-of-key max-title min app-title place-text
  place place-system @ 0= if text length free-file then
  app-title count ;
: register-place ( xt -- ) dup ['] start-file-app rot >body read-place register ;
: leave-menu { xt | n -- }
  begin n application-count < while
    n application entry-word @ xt = if n application-title unregister else 1 +to n then
  repeat ;
: free-places ( -- ) \ those without a window
  max-applications 0 do
    i nth-place dup leave-menu  dup opened? if drop else 0 swap >body place-file c! then
  loop ;
\ Reads all application files again. One that cannot be used is left out, and the error has been printed.
: read-applications ( -- )
  alone free-places  ['] note-all-apps catch drop
  max-applications 0 do
    i nth-place dup >body place-file c@ if
      ['] register-place catch if i nth-place >body place-file count type ."  is left out of the menu" cr drop then
    else drop then
  loop ;

export read-applications
