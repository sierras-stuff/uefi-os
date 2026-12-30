\ The file explorer: a window with the files of all disks.
\
\ It shows one folder at a time, as a list in memory. Around our disk and the FAT disks,
\ there is one more folder that does not exist anywhere: the list of the disks.

wordlist explorer-words

16 constant fx-rows
46 constant fx-columns
10 constant size-columns                 \ of these, for the size

\ The list. Each entry has a size, whether it is a folder, and the name. FX-ORDER has
\ their addresses in the order in which they are shown.

2000 constant fx-limit
272 constant fx-entry-size
fx-limit fx-entry-size * 4096 / 1+ pages constant fx-entries
create fx-order fx-limit cells allot
0 value fx-count

: fx-entry   ( n -- entry ) cells fx-order + @ ;
0 offset: >fx-size  8 offset: >fx-folder?  16 offset: >fx-name
: fx-size    ( entry -- n ) >fx-size @ ;
: fx-folder? ( entry -- flag ) >fx-folder? @ ;
: fx-name    ( entry -- text length ) >fx-name count ;

create fx-path max-path 1+ allot  0 fx-path c!   \ what is shown; empty for our disk
false value fx-disks?                    \ or the list of the disks
0 value fx-selected                      \ number of the entry
variable fx-top                          \ the first one that is visible
0 value fx-changes                       \ DISK-CHANGES when the list was made
false value fx-sure                      \ the next click on Delete does it
create fx-status 65 allot  0 fx-status c!

\ The message under the list, until the next key, click or folder
: fx-quiet ( -- ) 0 fx-status c! ;
: fx-say ( text length -- ) 64 min fx-status place-text ;

: add-entry ( name length size folder? -- ) \ those that do not fit are left out
  fx-count fx-limit = if 2drop 2drop exit then
  fx-count fx-entry-size * fx-entries +  dup fx-count cells fx-order + !
  >r  r@ >fx-folder? !  r@ >fx-size !  255 min r> >fx-name place-text
  1 +to fx-count ;

\ Folders come first, and then everything goes by the name.

: name-before? ( text length text length -- flag )
  2 pick over - >r                       \ the difference of the lengths
  rot min 0 ?do                          \ both texts
    over i + c@ capital  over i + c@ capital
    2dup = if 2drop else < nip nip unloop r> drop exit then
  loop 2drop r> 0< ;
: entry-before? ( entry entry -- flag )
  over fx-folder? over fx-folder? 2dup <> if drop nip nip exit then 2drop
  >r fx-name r> fx-name name-before? ;

\ Sorts pieces that consist of every 1000th entry, then every 500th and so on. Entries get
\ near their place in few steps, which is much faster than going through all neighbours.
0 value sort-step
: sort-entries ( -- )
  fx-count 2/ to sort-step
  begin sort-step while
    fx-count sort-step ?do
      i fx-entry i                       \ entry place
      begin
        dup sort-step < if false else
          2dup sort-step - fx-entry entry-before? then
      while
        dup sort-step - dup fx-entry rot cells fx-order + !
      repeat cells fx-order + !
    loop  sort-step 2/ to sort-step
  repeat ;

\ Making the list

: disk-name ( n -- text length ) \ and makes it the current volume
  dup volume!  volume-name c@ if drop volume-name count else 1+ n>text then ;
: list-disks ( -- )
  find-volumes
  disk-size if s" your disk" disk-size sector-bytes * true add-entry then
  volume-count 0 ?do
    i disk-name  volume-sectors @ sector-bytes * true add-entry
  loop ;
: (list) ( -- )
  fx-disks? if list-disks else
    fx-path count ['] add-entry each-file  sort-entries
  then ;

: fx-select ( n -- ) \ the nearest that there is, and scrolls to it
  fx-count 1- min 0 max to fx-selected  false to fx-sure
  fx-top @ fx-selected min  fx-selected fx-rows - 1+ max  fx-top ! ;
: refresh ( -- )
  0 to fx-count  disk-changes to fx-changes
  ['] (list) catch if 0 to fx-count last-error fx-say then
  fx-selected fx-select ;

\ Going from folder to folder

: at-start? ( -- flag ) \ of a disk
  fx-path c@ if fx-path count last-char [char] : = else true then ;

\ Files of our disk are copied to the folder that was shown last on a disk that can be
\ changed. FX-OTHER ends in / or a colon, or is empty.
create fx-other max-path 1+ allot  0 fx-other c!
: remember-folder ( -- )
  fx-path c@ dup 0= swap max-path = or if exit then
  volume-drive @ drive-writable? 0= if exit then
  fx-path count fx-other place-text
  at-start? 0= if [char] / fx-other append-char then ;

: go-to ( path length -- )
  fx-path place-text  false to fx-disks?  0 to fx-selected  fx-quiet refresh
  remember-folder ;
: go-to-disks ( -- ) true to fx-disks?  0 to fx-selected  fx-quiet refresh ;

\ The path of a file in the folder that is shown
create fx-file max-path 1+ allot
: path-of ( entry -- path length )
  dup fx-name nip fx-path c@ + max-path >= abort" that name is too long"
  fx-path count fx-file place-text
  at-start? 0= if [char] / fx-file append-char then
  fx-name fx-file append-text  fx-file count ;

: go-up ( -- )
  fx-disks? if exit then
  at-start? if go-to-disks exit then
  fx-path count name-start               \ after the last / or :
  dup fx-path + c@ [char] / = if 1- then  fx-path 1+ swap go-to ;

: enter-folder ( entry -- )
  fx-disks? if
    dup 0 fx-entry = disk-size 0<> and if drop s" " go-to exit then
    fx-name fx-file place-text  [char] : fx-file append-char  fx-file count go-to
  else path-of go-to then ;

\ What can be done with the selected entry. An error is shown in the window.

: try ( xt -- ) catch if last-error fx-say then ;
: chosen ( -- entry )
  fx-selected fx-count < 0= abort" there is nothing here"  fx-selected fx-entry ;
: chosen-file ( -- path length )
  chosen dup fx-folder? abort" that is a folder"  path-of ;

: (open) ( -- )
  chosen dup fx-folder? if enter-folder exit then
  ed-running? abort" the editor is running its text"
  path-of open-text show-editor ;

\ Types the command to load the file, so that it can be seen and repeated.
create fx-command max-line allot
: (run) ( -- )
  busy? abort" a command is still running"
  chosen-file dup 8 + max-line > abort" that name is too long"
  s" load " fx-command place-text  [char] " fx-command append-char
  fx-command append-text  [char] " fx-command append-char
  show-forth fx-command count enter-line ;

: find-other ( -- ) \ the first disk that can be changed, if no folder was shown
  fx-other c@ if exit then
  find-volumes volume-count 0 ?do
    i disk-name  volume-drive @ drive-writable? if
      fx-other place-text  [char] : fx-other append-char  leave
    else 2drop then
  loop fx-other c@ 0= abort" there is no other disk that can be changed" ;
: (copy) ( -- )
  chosen-file fx-path c@ if
    s" " in-folder copy-file  s" copied to your disk" fx-say
  else
    find-other  fx-other count in-folder copy-file
    s" copied to " fx-file place-text  fx-other count 50 min fx-file append-text
    fx-file count fx-say
  then ;

\ Deleting takes two clicks, as nothing brings the file back.
: (delete) ( -- )
  chosen-file check-writable
  fx-sure 0= if 2drop true to fx-sure s" click again to delete it" fx-say exit then
  delete-program refresh  s" deleted" fx-say ;

\ Keys

: fx-key ( key -- )
  fx-quiet case
    key-up        of fx-selected 1- fx-select endof
    key-down      of fx-selected 1+ fx-select endof
    key-page-up   of fx-selected fx-rows - fx-select endof
    key-page-down of fx-selected fx-rows + fx-select endof
    key-home      of 0 fx-select endof
    key-end       of fx-count fx-select endof
    key-enter     of ['] (open) try endof
    key-backspace of go-up endof
    key-switch    of show-forth endof
  endcase ;

\ The window

fx-rows line-height * constant fx-height
224 90 fx-columns text-width 56 + fx-height 126 + window: explorer-frame

500 constant double-click-ms
0 value last-click
false value fx-open-next                 \ open the entry after drawing
: click-entry ( -- )
  fx-path to focus  fx-quiet
  mouse-y ry - line-height / fx-top @ +
  dup fx-count < 0= if drop exit then
  dup fx-selected = uptime last-click - double-click-ms < and to fx-open-next
  uptime to last-click  fx-select ;

create fx-label 80 allot
\ Large sizes are in KiB.
: size-text ( n -- text length )
  dup 10000000 < if n>text else
    1024 / n>text fx-label place-text  [char] K fx-label append-char  fx-label count then ;
: draw-name ( entry y -- )
  >r dup fx-name fx-columns size-columns - 1- min fx-label place-text
  fx-folder? if [char] / fx-label append-char then
  fx-label count 16 r> label ;
: draw-size ( entry y -- ) \ at the right
  >r fx-size size-text
  dup fx-columns swap - text-width 16 + r> label ;
: draw-entry ( row -- )
  dup line-height * 12 +  swap fx-top @ +                \ y number
  dup fx-selected = if
    selection-colour origin-x 16 + 3 pick origin-y + fx-columns text-width line-height box
  then
  fx-entry swap 2 +                                      \ entry y
  2dup draw-name
  over fx-folder? fx-disks? 0= and if 2drop else draw-size then ;

: draw-entries ( -- )
  16 12 fx-columns text-width fx-height place
  mouse-pressed hover? and if click-entry then
  focus fx-path = pane
  fx-rows 0 do i fx-top @ + fx-count < if i draw-entry then loop ;

: fx-title ( -- text length )
  fx-disks? if s" Files: all disks" exit then
  fx-path c@ 0= if s" Files: your disk" exit then
  s" Files: " fx-label place-text
  fx-path count 60 min fx-label append-text  fx-label count ;

: draw-buttons ( -- )
  s" Up"      10 fx-height 22 +  80 32 button if go-up then
  s" Open"   100 fx-height 22 + 100 32 button if true to fx-open-next then
  s" Run"    210 fx-height 22 +  80 32 button if ['] (run) try then
  s" Copy"   300 fx-height 22 + 100 32 button if ['] (copy) try then
  fx-sure if s" Sure?" else s" Delete" then
  410 fx-height 22 + 120 32 button if ['] (delete) try then ;

: explorer-window ( -- )
  fx-title explorer-frame window
  \ A command may have changed something.
  disk-changes fx-changes <> if refresh then
  fx-path key-for? if ui-key fx-key  0 to ui-key then
  wheel-here ?dup if 3 * fx-top @ + fx-count fx-rows - min 0 max fx-top ! then
  fx-top fx-count fx-rows fx-columns text-width 28 + 10 fx-height 4 + scrollbar
  draw-entries draw-buttons
  fx-status count 12 fx-height 64 + label
  fx-open-next if false to fx-open-next ['] (open) try then ;

: show-explorer ( -- )
  refresh  ['] explorer-window show-window  fx-path to focus ;
' show-explorer ' execute s" Files" register

forth
