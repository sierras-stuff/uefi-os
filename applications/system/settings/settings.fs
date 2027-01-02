\ The settings program: a list of sections at the left, and the settings of the chosen one at the right. It has a process. What only
\ the kernel can do, such as changing the scale, it enters as commands (kernel/ui/settings.fs).

default-words system-words internals file-words internals driver-words internals ui-words internals gui-words internals
part settings-words

190 90 860 500 window: settings-frame

\ Texts

create size-text 24 allot
: size-name ( width height -- text length )
  swap n>text size-text place-text  [char] x size-text append-char  n>text size-text append-text  size-text count ;
create line-text 64 allot
: begin-line ( text length -- ) line-text place-text ;
: add-line ( text length -- ) line-text append-text ;
create scale-text 48 allot
: scale-title { n -- text length } \ with the size of the desktop that results
  n n>text scale-text place-text  n 1 = if s"  time, " else s"  times, " then scale-text append-text
  full-width n / full-height n / size-name scale-text append-text  scale-text count ;

\ Commands. The values change after they have run, and each frame has the current ones.

false value had-to-wait                  \ whether the last choice came while another command was running
: order ( text length -- ) busy? dup to had-to-wait  if 2drop else enter-line then ;
: use-scale ( n -- ) n>text begin-line  s"  choose-scale" add-line  line-text count order ;
: use-resolution ( width height -- )
  swap n>text begin-line  s"  " add-line  n>text add-line  s"  choose-resolution" add-line  line-text count order ;
: keep-settings ( -- ) s" save-settings" order ;
: restart-soon ( -- ) show-forth s" reboot" order ;       \ There may be messages.

include applications/system/settings/backgrounds.fs
include applications/system/settings/panels.fs

\ The sections

: section-names ( -- text length ) s" Screen Background Colours Mouse Clock Windows About" ;
create section-words
  ' draw-screen ,  ' draw-background ,  ' draw-colours ,  ' draw-mouse ,  ' draw-clock ,  ' draw-windows ,  ' draw-about ,
here section-words - 8 / constant section-count
create section-state list-state allot  0 section-state list-top !  0 section-state list-chosen !
: section-name ( n -- text length ) section-names rot nth-part ;
: draw-sections { | rows -- }
  panel-height 16 - line-height / to rows
  section-count rows 14 12 196 ['] section-name section-state list-box drop ;
: section-key { | rows -- } \ UI-KEY
  ui-key section-count section-state move-chosen 0= if exit then
  0 to ui-key  section-state panel-height 16 - line-height / show-chosen ;

\ The window

52 constant foot-height                  \ for the buttons below
: state-text ( -- text length )
  had-to-wait if s" A command is running" exit then
  settings-state case
    not-saved of s" Not saved yet" endof
    saved     of s" Saved" endof
    drop s" " 0
  endcase ;
: draw-foot { | y right -- }
  panel-height 10 + to y  settings-frame window-width @ to right
  edge-colour origin-x  origin-y panel-height +  right 1 box
  state-text 14 y 8 + label
  s" Save" right 270 - y 110 32 button if keep-settings then
  s" Restart" right 150 - y 136 32 button if restart-soon then ;

\ At the start and after a change of the scale, all of the window has to be on the screen, so that the scale can be changed back.
0 value width-before
: stay-visible ( -- )
  screen-width width-before = if exit then  screen-width to width-before
  settings-frame window-x dup @  screen-width settings-frame window-width @ - min  0 max  swap !
  settings-frame window-y dup @  screen-height settings-frame window-height @ - min  0 max  swap ! ;

19 constant save-key                     \ Ctrl-S
: settings-window ( -- )
  600 340 settings-frame resizable  stay-visible
  s" Settings" settings-frame window
  settings-frame window-width @ panel-x - to panel-width
  settings-frame window-height @ title-height - foot-height - to panel-height
  mouse-pressed press-window settings-frame = and if settings-frame to focus then
  begin-lists
  focus settings-frame = if
    ui-key save-key = if 0 to ui-key  keep-settings then  section-key
  then
  draw-sections  section-state list-chosen @ cells section-words + @ execute
  draw-foot draw-open-list ;
: show-settings ( -- ) find-pictures  ['] settings-window draw-with  settings-frame to focus ;

export show-settings
