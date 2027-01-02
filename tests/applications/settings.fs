\ The scale of the screen, the settings program, and the file that the loader reads. tools/testing/check-usb.py tests that it does.
new
include applications/system/settings/settings.fs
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

\ Settings with a few choices. Each has its usual one, and only the others are in the file.
: in-settings ( text length -- flag ) save-settings in-file? ;
T{ theme-choice s" theme" find-option nth-option option-choice s" nothing" find-option -> 0 0 -1 }T
choose theme dark
T{ theme-choice settings-state not-saved = s" theme=dark" in-settings s" accent=" in-file? -> 1 true true false }T
T{ 0 to theme-choice read-settings theme-choice window-colour text-colour > -> 1 false }T
choose theme light
T{ s" theme=" in-settings window-colour text-colour > -> false true }T
\ A line that makes no sense is as if it was not there.
T{ s" theme=pink" s" theme" find-option nth-option read-option theme-choice -> 0 }T
choose theme pink
\ expect: error: that setting has no such choice
choose nothing dark
\ expect: error: there is no such setting
9 0 use-option
\ expect: error: that setting has no such choice
0 99 use-option
\ expect: error: there is no such setting
choose double-click
\ expect: double-click: slow *normal fast
T{ s" fast" s" double-click" find-option nth-option find-choice s" double-click" find-option nth-option count-choices -> 2 3 }T
T{ $000000 $ffffff 50 mix-colours $102030 $405060 0 mix-colours $102030 $405060 100 mix-colours -> $808080 $102030 $405060 }T
\ With every theme and accent, the text stays readable: its colour is far from that of what is behind it.
: green-part 8 rshift 255 and ;
: apart? ( colour colour -- flag ) green-part swap green-part - abs 60 > ;
: readable-all? true 2 0 do 7 0 do i to accent-choice j to theme-choice use-colours
  text-colour window-colour apart? text-colour field-colour apart? text-colour selection-colour apart? text-colour hover-colour apart? and and and and loop loop ;
T{ readable-all? 0 to theme-choice 0 to accent-choice use-colours -> true }T

\ The mouse. What is less than a pixel is not lost, in both directions.
: moved-to ( right down times -- x y ) 300 300 0 mouse! 0 ?do 2dup 0 0 move-mouse loop 2drop mouse drop ;
T{ 3 -5 10 moved-to -> 330 250 }T
choose pointer slowest
T{ 1 -1 10 moved-to -> 304 296 }T
choose pointer fastest
T{ 2 -2 10 moved-to -> 350 250 }T
choose pointer normal
: turned { n -- n } mouse-wheel drop 0 0 0 n move-mouse mouse-wheel ;
T{ 2 turned choose wheel triple 2 turned choose wheel-direction reversed 2 turned -> 2 6 -6 }T
choose wheel normal
choose wheel-direction normal

\ The program in its process. The mouse opens the list for the scale and chooses the larger one, and the window moves so that all of it is
\ on the screen.
: settings-host ['] settings-window own-host ;
true canvas
' settings-window allow-commands
' settings-window new-app
: settings-frame-now top-so-far to top-window 0 to top-so-far begin-hosts settings-host host-process @ wait-for-process settings-host show-host false to mouse-pressed false to mouse-released ;
: press-at to mouse-y to mouse-x settings-frame-now true to mouse-down true to mouse-pressed mouse-x to press-x mouse-y to press-y top-so-far to press-window settings-frame-now ;
: release-now false to mouse-down true to mouse-released settings-frame-now ;
: there ( xt -- n ) >body settings-host host-process @ get-value ;
: frame-there ( n -- n ) cells settings-frame + settings-host host-process @ get-value ;
: at-panel ( x y -- x y ) 1 frame-there + title-height + swap 0 frame-there + panel-x + swap ;
: bottom settings-host host-picture @ settings-host host-length @ picture-rect rot + nip nip ;
T{ settings-frame-now settings-host host-length @ 0> bottom -> true 590 }T
: scale-list 40 45 at-panel ;
T{ scale-list press-at release-now ' list-word there 0<> -> true }T
\ The choice is a command, as if it had been typed.
scale-list row-height larger * 27 + + press-at release-now
T{ job @ 0<> screen-scale larger = -> true false }T
job @ 0 job ! execute
T{ screen-scale chosen-scale settings-state not-saved = -> larger larger true }T
T{ settings-frame-now bottom screen-height > -> false }T
0 choose-scale
settings-frame-now
\ A click on the list at the left shows another section, and the options there need no command.
: click-section ( n -- ) line-height * 20 + 1 frame-there + title-height + 0 frame-there 40 + swap press-at release-now ;
T{ 2 click-section section-state list-chosen settings-host host-process @ get-value -> 2 }T
T{ scale-list press-at release-now scale-list row-height 1 * 27 + + press-at release-now theme-choice job @ -> 1 0 }T
choose theme light
\ Each section can be drawn, also in the smallest window.
: all-sections section-count 0 do i click-section settings-frame-now loop settings-host host-error @ closed ;
T{ all-sections -> 0 false }T
' settings-window end-own  no-window  false canvas page
as-before to settings-state
