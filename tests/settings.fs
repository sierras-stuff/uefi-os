\ The scale of the screen, the settings program, and the file that the loader reads. tools/check-usb.py tests that it does.
new
include applications/settings/settings.fs
default-words
look-inside system-words internals driver-words internals ui-words internals settings-words internals
screen-scale constant usual  screen-width constant usual-width  screen-height constant usual-height
usual 1+ constant larger

\ A scale has to be a number that leaves room for windows.
T{ 1 scale-fits? 0 scale-fits? -1 scale-fits? 1000 scale-fits? -> true false false false }T
T{ larger scale-fits? -> true }T
0 set-scale
\ expect: error: that scale does not fit the screen
1000 set-scale
\ expect: error: that scale does not fit the screen
T{ screen-scale screen-width -> usual usual-width }T

\ The pixels of the screen are still the same number. On the canvas, each is a larger square, and the edges are where they were.
: real ( x y -- n ) screen-stride * + 4 * screen + l@ $ffffff and ;
: corner full-width screen-scale mod - 1- ;
: red-corner page true canvas $ff00ff screen-width 1- screen-height 1- pixel show ;
: seen-corner ( n -- flag ) full-width over / screen-scale * drop screen-width screen-scale * swap - screen-height screen-scale * 1- real $ff00ff = ;
T{ red-corner 1 seen-corner usual seen-corner usual 1+ seen-corner -> true true false }T
\ The driver gives back the old canvas when it gets the next frame, and may keep a few page tables.
pages-free value free-before
: all-free? ( -- flag ) show free-before pages-free - abs 20 < ;
T{ larger set-scale screen-width screen-height -> full-width larger / full-height larger / }T
T{ red-corner 1 seen-corner larger seen-corner larger 1+ seen-corner -> true true false }T
T{ true canvas $00ff00 0 0 1 1 box show larger 1- 0 real larger 0 real = -> false }T
T{ usual set-scale screen-width screen-height all-free? -> usual-width usual-height true }T
\ It can change often, while others draw as well.
: many-scales 40 0 do larger set-scale $123456 0 0 screen-width screen-height box show usual set-scale $654321 0 0 screen-width screen-height box show loop ;
T{ many-scales all-free? 100 100 real -> true $654321 }T
false canvas page

\ The pointer stays at the same place of the screen, and windows can still be reached.
T{ 200 100 0 mouse! larger set-scale mouse drop usual set-scale -> 200 usual larger */ 100 usual larger */ }T
100 100 200 100 window: far
: moved ( x y -- x y ) far window-y ! far window-x ! far drag-window far window-x @ far window-y @ ;
T{ 0 to top-edge 5000 5000 moved -> screen-width seen-width - screen-height title-height - }T
T{ -5000 -5000 moved -> seen-width 200 - 0 }T

\ A picture that a process has drawn for the old size is not used, as it could go over the edges.
true canvas
: wide-app $ffffff 0 0 screen-width screen-height box ;
' wide-app new-app
' wide-app own-host value wide-host
: wide-frame begin-hosts wide-host host-process @ wait-for-process wide-host show-host ;
T{ wide-frame wide-host host-length @ 0> -> true }T
T{ begin-hosts larger set-scale wide-host show-host wide-host host-length @ -> 0 }T
T{ wide-frame wide-host host-length @ 0> wide-host host-picture @ 24 + l@ -> true screen-width }T
T{ usual set-scale wide-host host-length @ wide-frame wide-host host-picture @ 24 + l@ -> 0 usual-width }T
' wide-app end-own
\ A window that changes the scale itself is left out once, and nothing is drawn for the old size.
: changes-scale ( -- ) $ffffff 0 0 screen-width screen-height box  screen-scale larger = if usual else larger then set-scale ;
T{ ' changes-scale draw-window window-list? area list-start @ area list-end @ = screen-scale show -> false false true larger }T
T{ ' changes-scale draw-window drop ' wide-app draw-window drop add-window-picture show screen-scale 0 0 real -> usual $ffffff }T
false canvas page

\ What was chosen is only in the file after it has been saved. The disk is protected before and after that.
: system-disk ( -- n ) settings-name volume-of listed-drive @ ;
: in-file? ( text length -- flag ) settings-name read-file { wanted size text length } false length size - 1+ 0 max 0 ?do text i + size wanted size text= or loop text length free-file ;
T{ system-disk drive-writable? settings-state -> false as-before }T
T{ larger choose-scale screen-scale settings-state -> larger not-saved }T
T{ 0 resolution choose-resolution save-settings settings-state -> saved }T
T{ s" scale=" in-file? s" resolution=" in-file? -> true true }T
T{ system-disk drive-writable? -> false }T
1 1 choose-resolution
\ expect: error: the screen has no such resolution
T{ chosen-width chosen-height -> 0 resolution }T
T{ 0 choose-scale 0 0 choose-resolution screen-scale automatic-scale = save-settings -> true }T
T{ s" scale=" in-file? s" resolution=" in-file? -> false false }T
\ The list has each resolution once, with the largest first.
: sorted? true resolution-count 1 ?do i 1- resolution swap 65536 * + i resolution swap 65536 * + > and loop ;
T{ sorted? resolution-count 0> -> true true }T

\ The program in its process. The mouse opens the menu Scale and chooses the larger one, and the window moves so that all of it is
\ on the screen.
: settings-host ['] settings-window own-host ;
true canvas
' settings-window allow-commands
' settings-window new-app
: settings-frame-now top-so-far to top-window 0 to top-so-far begin-hosts settings-host host-process @ wait-for-process settings-host show-host false to mouse-pressed false to mouse-released ;
: press-at to mouse-y to mouse-x settings-frame-now true to mouse-down true to mouse-pressed mouse-x to press-x mouse-y to press-y top-so-far to press-window settings-frame-now ;
: release-now false to mouse-down true to mouse-released settings-frame-now ;
: bottom settings-host host-picture @ settings-host host-length @ picture-rect rot + nip nip ;
T{ settings-frame-now settings-host host-length @ 0> bottom -> true 412 }T
420 165 press-at release-now
\ The choice is a command, as if it had been typed.
420 192 24 larger * + press-at release-now
T{ job @ 0<> screen-scale larger = -> true false }T
job @ 0 job ! execute
T{ screen-scale chosen-scale settings-state -> larger larger not-saved }T
T{ settings-frame-now bottom screen-height > -> false }T
0 choose-scale
' settings-window end-own  no-window  false canvas page
