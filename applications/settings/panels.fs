\ The sections of the settings. Each has a word that draws it at the right of the list.

228 constant panel-x                     \ where they begin
0 value panel-width  0 value panel-height        \ from there to the edge, and above the buttons
56 constant row-size                     \ for a label and the widget below it
: row-y ( n -- y ) row-size * 14 + ;
: line-at ( text length y -- ) \ cut off at the edge
  >r panel-width 16 - char-size / 0 max min  panel-x r> label ;
: list-width ( -- n ) panel-width 20 - 400 min ;

\ A drop-down list for one of the options of kernel/ui/options.fs
create choice-text 64 allot
: choice-line ( text length current? -- text length ) \ with a star for what is used now
  if s" * " else s"   " then choice-text place-text  choice-text append-text  choice-text count ;
0 value open-option                      \ the number of the one whose list is open
: option-items { | option -- }
  open-option nth-option to option
  option count-choices 0 ?do
    i option choice-name readable  i option option-choice =  choice-line  s" " menu-item if i open-option use-option then
  loop ;
: option-list { name length x y width | n -- }
  name length find-option to n
  n nth-option option-choice n nth-option choice-name readable  x y width ['] option-items drop-down if n to open-option then ;
: option-row { title title-length name length n -- }
  title title-length n row-y line-at  name length panel-x n row-y 20 + list-width option-list ;

\ ---- The screen

: scale-items ( -- )
  s" Automatic" chosen-scale 0= choice-line s" " menu-item if 0 use-scale then
  10 1 do
    i scale-fits? if  i scale-title  chosen-scale i =  choice-line s" " menu-item if i use-scale then  then
  loop ;
: resolution-items ( -- )
  s" Automatic" chosen-width 0= choice-line s" " menu-item if 0 0 use-resolution then
  resolution-count 0 ?do
    i resolution size-name  i resolution chosen-height = swap chosen-width = and  choice-line
    s" " menu-item if i resolution use-resolution then
  loop ;
: draw-screen ( -- )
  s" Scale" 0 row-y line-at
  chosen-scale if chosen-scale scale-title else s" Automatic" then
  panel-x 0 row-y 20 + list-width ['] scale-items drop-down drop
  s" Resolution after restart" 1 row-y line-at
  chosen-width if chosen-width chosen-height size-name else s" Automatic" then
  panel-x 1 row-y 20 + list-width ['] resolution-items drop-down drop
  s" Now: " begin-line  full-width full-height size-name add-line  line-text count 2 row-y 8 + line-at
  s" For windows: " begin-line  screen-width screen-height size-name add-line  line-text count 2 row-y 30 + line-at ;

\ ---- The background

create picture-state list-state allot  0 picture-state list-top !  -1 picture-state list-chosen !
: placing-text ( -- text length )
  placing-choice case
    0 of s" Fills it, edges cut off" endof
    1 of s" All, with a plain edge" endof
    2 of s" All, in another shape" endof
    3 of s" Real size, in the middle" endof
    drop s" Real size, repeated" 0
  endcase ;
: draw-background { | rows current half below -- }
  panel-height 148 - line-height / 3 max to rows
  rows line-height * 44 + to below
  current-picture to current
  current picture-state list-chosen @ <> if current picture-state list-chosen !  picture-state rows show-chosen then
  s" Picture" 14 line-at
  s" Other..." panel-x panel-width + 166 -  6 150 26 button if other-picture then
  line-count rows panel-x 6 + 38 panel-width 22 - ['] picture-line picture-state list-box if picture-state list-chosen @ use-line then
  panel-width 24 - 2/ to half
  s" Placement" below 4 + line-at  s" placing" panel-x below 24 + half option-list
  s" Plain colour" panel-x half + 8 + below 4 + label  s" desktop" panel-x half + 8 + below 24 + half option-list
  placing-text below 60 + line-at ;

\ ---- The others

: draw-colours ( -- )
  s" Windows" s" theme" 0 option-row
  s" Titles and selections" s" accent" 1 option-row ;
: draw-mouse ( -- )
  s" Speed of the pointer" s" pointer" 0 option-row
  s" Speed of the wheel" s" wheel" 1 option-row
  s" Direction of the wheel" s" wheel-direction" 2 option-row
  s" Speed of a double click" s" double-click" 3 option-row ;
: draw-clock ( -- )
  s" Clock in the menu bar" s" clock" 0 option-row
  s" The time comes from the" 1 row-y 8 + line-at  s" clock of the computer." 1 row-y 28 + line-at ;

false value places-gone?
: forget-places ( -- )
  s" windows.txt" 2dup file-exists? if ['] delete-file catch if 2drop else true to places-gone? then
  else 2drop true to places-gone? then ;
: draw-windows ( -- )
  s" Windows open where they" 14 line-at  s" were closed." 34 line-at
  s" Forget all places" panel-x 62 list-width 32 button if forget-places then
  places-gone? if s" The places are forgotten." 108 line-at then ;

: add-number ( n -- ) n>text add-line ;
: draw-about { | processors free disks running -- }
  system-facts to running to disks to free to processors
  s" uefi-os" 14 line-at
  s" Processors: " begin-line processors add-number line-text count 44 line-at
  s" Free memory: " begin-line free 256 / add-number s"  MiB" add-line line-text count 64 line-at
  s" Disks: " begin-line disks add-number line-text count 84 line-at
  s" Running for " begin-line running 60000 / add-number s"  minutes" add-line line-text count 104 line-at
  s" The mascot of the system" 144 line-at  s" is called Yuefi." 164 line-at
  s" Show Yuefi" panel-x 192 list-width 32 button if s" UEFI-OS:backgrounds/yuefi.jpg" use-background then ;
