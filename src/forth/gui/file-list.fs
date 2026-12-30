\ A list of the files in a folder, for the file explorer and for dialogs.
\
\ It shows one folder at a time, as a list in memory. Around the disks, there is
\ one more folder that does not exist anywhere: the list of the disks.
\
\ The explorer has its list in a process and the dialogs have theirs in the kernel. Reading a folder
\ or the names of the disks is done by the kernel in both cases. All else is the same.

16 constant fx-rows
46 constant fx-columns
10 constant size-columns                 \ of these, for the size

\ The list. Each entry has a size, whether it is a folder, and the name. FX-ORDER has
\ their addresses in the order in which they are shown.

2000 constant fx-limit
0 value fx-entries  0 value fx-order     \ memory for them
0 value fx-count

: fx-entry   ( n -- entry ) cells fx-order + @ ;
structure
  cell: >fx-size
  cell: >fx-folder?
  256 bytes: >fx-name
end-structure fx-entry-size
: fx-size    ( entry -- n ) >fx-size @ ;
: fx-folder? ( entry -- flag ) >fx-folder? @ ;
: fx-name    ( entry -- text length ) >fx-name count ;

create fx-path max-path 1+ allot         \ what is shown; empty for the shared folder
false value fx-disks?                    \ or the list of the disks
0 value fx-selected                      \ number of the entry
variable fx-top                          \ the first one that is visible
0 value fx-changes                       \ DISK-CHANGES when the list was made
false value fx-sure                      \ the next click on Delete does it
create fx-status 65 allot                \ a message

\ The dialogs use the values above in the kernel. The process of the explorer has copies of them, but
\ no pages of the kernel, so it needs its own.
: fx-init ( -- )
  fx-limit fx-entry-size * 4096 / 1+ pages to fx-entries
  fx-limit cells 4096 / 1+ pages to fx-order
  0 fx-path c!  0 fx-status c!  false to fx-disks?
  0 to fx-count  0 to fx-selected  0 fx-top !  false to fx-sure ;
fx-init

\ The message under the list, until the next key, click or folder
: fx-quiet ( -- ) 0 fx-status c! ;
: fx-say ( text length -- ) 64 min fx-status place-text ;

\ Reading a folder. This is for the kernel, and a process has services with the same names. They fill
\ the memory at that address with up to FX-LIMIT entries, and return how many these are.

0 value entries                          \ where they go
0 value entry-count
: add-entry ( name length size folder? -- ) \ those that do not fit are left out
  entry-count fx-limit = if 2drop 2drop exit then
  entry-count fx-entry-size * entries +  { name length size folder? entry }
  size entry >fx-size !  folder? entry >fx-folder? !
  name length 255 min entry >fx-name place-text
  1 +to entry-count ;
: read-folder ( folder length address -- n )
  alone to entries  0 to entry-count  ['] add-entry each-file  entry-count ;

: disk-name ( n -- text length ) \ and makes it the current volume
  dup volume!  volume-name c@ if drop volume-name count else 1+ n>text then ;
: read-disks ( address -- n ) \ the names of the disks, as if they were folders
  alone to entries  0 to entry-count  find-volumes
  volume-count 0 ?do
    i disk-name  volume-sectors @ sector-bytes * true add-entry
  loop entry-count ;

: entries-for { address xt | block -- n }
  fx-limit fx-entry-size * dup service-memory to block  block swap erase
  block xt execute
  block address 2 pick fx-entry-size * to-caller ;
: read-folder-for ( folder length address -- n ) >r borrow r> ['] read-folder entries-for ;
3 1 ' read-folder-for service-by read-folder
: read-disks-for ( address -- n ) ['] read-disks entries-for ;
1 1 ' read-disks-for service-by read-disks

\ Folders come first, and then everything goes by the name.

: name-before? { name1 length1 name2 length2 | one other -- flag }
  length1 length2 min 0 ?do
    name1 i + c@ capital to one  name2 i + c@ capital to other
    one other <> if one other < exit then
  loop length1 length2 < ;
: entry-before? { one other -- flag }
  one fx-folder? other fx-folder? <> if one fx-folder? exit then
  one fx-name other fx-name name-before? ;

\ Sorts pieces that consist of every 1000th entry, then every 500th, and further down to every
\ entry. Entries get near their place in few steps, which is much faster than going through all
\ neighbours.
: sort-entries { | step place entry -- }
  fx-count 2/ to step
  begin step while
    fx-count step ?do
      i to place  i fx-entry to entry
      begin
        place step < if false else entry  place step - fx-entry  entry-before? then
      while
        place step - fx-entry  place cells fx-order + !  step negate +to place
      repeat
      entry place cells fx-order + !
    loop  step 2/ to step
  repeat ;

\ Making the list

: (list) ( -- )
  fx-disks? if fx-entries read-disks else fx-path count fx-entries read-folder then to fx-count
  fx-count 0 ?do i fx-entry-size * fx-entries + i cells fx-order + ! loop
  fx-disks? 0= if sort-entries then ;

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

: in-shared? ( -- flag ) \ whether the shared folder is shown, or one in it
  fx-path count [char] : scan nip 0= ;

\ Files of the shared folder are copied to the folder that was shown last on another disk that can
\ be changed. FX-OTHER ends in / or a colon, or is empty.
create fx-other max-path 1+ allot  0 fx-other c!
: remember-folder ( -- )
  in-shared?  fx-path c@ max-path = or if exit then
  fx-path count can-change? 0= if exit then
  fx-path count fx-other place-text
  at-start? 0= if [char] / fx-other append-char then ;

: go-to ( path length -- )
  plain-name fx-path place-text  false to fx-disks?  0 to fx-selected  fx-quiet refresh
  remember-folder ;
: go-to-disks ( -- ) true to fx-disks?  0 to fx-selected  fx-quiet refresh ;

\ The path of a file in the folder that is shown
create fx-file max-path 1+ allot
: path-to ( name length -- path length )
  dup fx-path c@ + max-path >= abort" that name is too long"
  fx-path count fx-file place-text
  at-start? 0= if [char] / fx-file append-char then
  fx-file append-text  fx-file count ;
: path-of ( entry -- path length ) fx-name path-to ;

: go-up ( -- )
  fx-disks? if exit then
  at-start? if go-to-disks exit then
  fx-path count name-start               \ after the last / or :
  dup if dup fx-path + c@ [char] / = if 1- then then  fx-path 1+ swap go-to ;

: enter-folder ( entry -- )
  fx-disks? if
    fx-name fx-file place-text  [char] : fx-file append-char  fx-file count go-to
  else path-of go-to then ;

: try ( xt -- ) catch if last-error fx-say then ;   \ shows an error in the window

\ Keys

: list-key ( key -- used? )
  true swap case
    key-up        of fx-selected 1- fx-select endof
    key-down      of fx-selected 1+ fx-select endof
    key-page-up   of fx-selected fx-rows - fx-select endof
    key-page-down of fx-selected fx-rows + fx-select endof
    nip false swap
  endcase ;

\ Drawing it

fx-rows line-height * constant fx-height

500 constant double-click-ms
0 value last-click
false value fx-open-next                 \ open the entry after drawing
: click-entry ( -- )
  fx-quiet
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
: draw-entry { row | y n entry -- }
  row line-height * 12 + to y  row fx-top @ + to n  n fx-entry to entry
  n fx-selected = if
    selection-colour origin-x 16 + y origin-y + fx-columns text-width line-height box
  then
  entry y 2 + draw-name
  entry fx-folder? 0= fx-disks? or if entry y 2 + draw-size then ;

: draw-entries ( focused? -- clicked? )
  16 12 fx-columns text-width fx-height place
  mouse-pressed hover? and dup if click-entry then
  swap pane
  fx-rows 0 do i fx-top @ + fx-count < if i draw-entry then loop ;

: draw-list ( focused? -- clicked? )
  disk-changes fx-changes <> if refresh then   \ a command may have changed something
  wheel-here ?dup if 3 * fx-top @ + fx-count fx-rows - min 0 max fx-top ! then
  fx-top fx-count fx-rows fx-columns text-width 28 + 10 fx-height 4 + scrollbar
  draw-entries ;

: fx-title ( -- text length )
  fx-disks? if s" Files: all disks" exit then
  s" Files: " fx-label place-text  in-shared? if s" shared:" fx-label append-text then
  fx-path count 60 min fx-label append-text  fx-label count ;
