\ The settings program: a window with menus for the scale and the resolution of the screen, and the picture behind the windows. It
\ has a process, and enters commands (kernel/ui/settings.fs) for what most menus do.

default-words system-words internals file-words internals driver-words internals ui-words internals gui-words internals
part settings-words

280 120 620 320 window: settings-frame

\ Texts

create size-text 24 allot
: size-name ( width height -- text length )
  swap n>text size-text place-text  [char] x size-text append-char  n>text size-text append-text  size-text count ;
create line-text 64 allot
: begin-line ( text length -- ) line-text place-text ;
: add-line ( text length -- ) line-text append-text ;
: add-scale ( n -- ) dup n>text add-line  1 = if s"  time" else s"  times" then add-line ;
: begin-choice ( chosen? -- ) if s" * " else s"   " then begin-line ;    \ a star for what is used now

\ The menus. The values change after the command has run, and each frame has the current ones.

false value had-to-wait                  \ whether the last choice came while another command was running
: order ( text length -- ) busy? dup to had-to-wait  if 2drop else enter-line then ;
: use-scale ( n -- ) n>text begin-line  s"  choose-scale" add-line  line-text count order ;
: use-resolution ( width height -- )
  swap n>text begin-line  s"  " add-line  n>text add-line  s"  choose-resolution" add-line  line-text count order ;
: keep-settings ( -- ) s" save-settings" order ;
: restart-soon ( -- ) show-forth s" reboot" order ;       \ There may be messages.
: automatic-item ( chosen? -- flag ) begin-choice s" Automatic" add-line  line-text count s" " menu-item ;
: scale-items ( -- )
  chosen-scale 0= automatic-item if 0 use-scale then
  10 1 do
    i scale-fits? if
      chosen-scale i = begin-choice  i add-scale
      line-text count  full-width i / full-height i / size-name  menu-item if i use-scale then
    then
  loop ;
: resolution-items ( -- )
  chosen-width 0= automatic-item if 0 0 use-resolution then
  resolution-count 0 ?do
    i resolution chosen-height = swap chosen-width = and begin-choice  i resolution size-name add-line
    line-text count s" " menu-item if i resolution use-resolution then
  loop ;
include applications/settings/backgrounds.fs

: close-settings ( -- ) true to closed ;
items: settings-file-items
  ' keep-settings  runs: Save|Ctrl-S
  ' restart-soon   runs: Restart...
  ' close-settings runs: Close
: no-press ( key -- ) drop ;
: draw-settings-menus ( -- )
  settings-frame window-width @ menu-bar
  s" File" menu if settings-file-items ['] no-press menu-items then
  s" Scale" menu if scale-items then
  s" Resolution" menu if resolution-items then
  s" Background" menu if background-items then ;

\ The window

: row ( text length n -- ) line-height 8 + * bar-height + 20 +  20 swap label ;
: show-values ( -- )
  s" Scale:       " begin-line  screen-scale add-scale  chosen-scale 0= if s" , automatic" add-line then
  line-text count 0 row
  s" For windows: " begin-line  screen-width screen-height size-name add-line  line-text count 1 row
  s" Resolution:  " begin-line  full-width full-height size-name add-line  line-text count 2 row
  s" Next start:  " begin-line
  chosen-width if chosen-width chosen-height size-name else s" automatic" then add-line  line-text count 3 row
  s" Background:  " begin-line
  background-file dup if title-of else 2drop s" none" then add-line  line-text count 4 row
  had-to-wait if s" A command is still running" 6 row exit then
  settings-state case
    not-saved of s" Not saved yet" endof
    saved     of s" Saved in settings.txt" endof
    s" " rot
  endcase 6 row ;

\ At the start and after a change of the scale, all of the window has to be on the screen, so that the scale can be changed back.
0 value width-before
: stay-visible ( -- )
  screen-width width-before = if exit then  screen-width to width-before
  settings-frame window-x dup @  screen-width settings-frame window-width @ - min  0 max  swap !
  settings-frame window-y dup @  screen-height settings-frame window-height @ - min  0 max  swap ! ;

19 constant save-key                     \ Ctrl-S
: settings-window ( -- )
  s" Settings" settings-frame window  stay-visible
  mouse-pressed press-window settings-frame = and if settings-frame to focus then
  focus settings-frame =  ui-key save-key = and if 0 to ui-key  keep-settings then
  show-values draw-settings-menus ;
: show-settings ( -- ) find-pictures  ['] settings-window draw-with  settings-frame to focus ;

export show-settings
