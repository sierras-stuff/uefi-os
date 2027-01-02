\ The picture behind the windows: the command, the application that the system runs for it, the copy in the process of the
\ desktop, and its line in settings.txt.
new
include applications/system/settings/settings.fs
default-words
look-inside system-words internals file-words internals driver-words internals ui-words internals gui-words internals desktop-words internals settings-words internals
: named? ( text length -- flag ) background-file text= ;
: pixel-at ( x y -- n ) background-wide * + 4 * background-pixels + l@ $ffffff and ;
T{ background-program 0<> background-pixels s" " named? -> true 0 true }T

\ The command brings the image to the size of the screen. What is too wide or too high is cut off on both sides, so
\ the middle stays in the middle. Each corner of this one has a colour of its own.
background shared:images/colours.png
T{ background-pixels 0<> background-wide background-high s" shared:images/colours.png" named? settings-state -> true screen-width screen-height true not-saved }T
T{ background-wide 2/ background-high 2/ pixel-at $827d87 colour>pixel = -> true }T
T{ 0 0 pixel-at 0 background-high 1- pixel-at = 0 0 pixel-at background-wide 1- 0 pixel-at = -> false false }T
\ After an error, the old one stays.
background shared:nothing.png
\ expect: error: there is no file of that name
background UEFI-OS:forth/load.fs
\ expect: error: this file is not an image that can be shown
T{ s" shared:images/colours.png" named? background-pixels 0<> -> true true }T

\ Other ways of placing it. Around what does not cover the screen is the plain colour.
: plain? ( pixel -- flag ) desktop-colour colour>pixel $ffffff and = ;
: middle ( -- n ) background-wide 2/ background-high 2/ pixel-at ;
: remade ( -- ) background-due? 0= abort" nothing has changed" make-background ;
choose placing stretch
T{ remade 0 0 pixel-at $0006ff colour>pixel = background-wide 1- background-high 1- pixel-at $faed1f colour>pixel = middle $827d87 colour>pixel = -> true true true }T
choose placing fit
T{ remade 0 0 pixel-at plain? 0 background-high 2/ pixel-at plain? middle $827d87 colour>pixel = -> true false true }T
choose placing centre
T{ remade 0 background-high 2/ pixel-at plain? middle plain? background-wide 2/ 30 - background-high 2/ pixel-at plain? -> true false true }T
choose desktop sand
T{ remade desktop-colour 0 0 pixel-at plain? -> $b8a78a true }T
choose desktop slate
choose placing tile
T{ remade 0 0 pixel-at $0006ff colour>pixel = 0 0 pixel-at 37 21 pixel-at = 0 0 pixel-at 37 0 pixel-at = 1 0 pixel-at 0 0 pixel-at = -> true true true false }T
choose placing fill
T{ remade 0 0 pixel-at plain? middle $827d87 colour>pixel = -> false true }T

\ It is only made again if there is a reason, such as another scale.
T{ background-due? job @ -> false 0 }T
0 value before
T{ background-change to before screen-scale 1+ set-scale background-due? check-background job @ 0<> -> true true }T
job @ 0 job ! execute
T{ background-wide background-high screen-width screen-height fits-screen? background-due? background-change before > -> screen-width screen-height true false true }T
0 set-scale
\ expect: error: that scale does not fit the screen
screen-scale 1- set-scale  make-background

\ A file that is gone, as at a start without its disk: the error comes once, and then there is the plain colour.
T{ s" shared:gone.png" use-background background-pixels 0<> background-due? -> true true }T
make-background
\ expect: error: there is no file of that name
T{ background-pixels background-wide background-due? s" shared:gone.png" named? -> 0 0 false true }T

\ The process of the desktop has a copy and draws it under everything else.
true canvas  5000 to frame-patience-ms
600 700 to mouse-y to mouse-x
: by-hand ( -- )
  0 0 frame-word desktop-process start-in-process  begin desktop-process process-finished @ 0= while do-work schedule-here repeat
  desktop-process finish-process ;
: frame-now ( -- ) need-desktop-process  desktop-process give-frame  by-hand  desktop-process take-frame ;
: at ( x y -- n ) screen-scale * screen-stride *  swap screen-scale * + 4 * screen + l@ $ffffff and ;
: low ( -- y ) screen-height 20 - ;
frame-now
T{ 10 low at desktop-colour colour>pixel $ffffff and = -> true }T
s" shared:images/colours.png" use-background make-background frame-now
T{ 10 low at 10 low pixel-at =  screen-width 10 - dup low at swap low pixel-at = -> true true }T
T{ ' own-background >body desktop-process get-value 0<> -> true }T
s" " use-background frame-now
T{ 10 low at desktop-colour colour>pixel $ffffff and =  ' own-background >body desktop-process get-value -> true 0 }T
\ The memory comes back. Starting and ending the process can keep a few pages.
: change-often 20 0 do s" shared:images/colours.png" use-background make-background frame-now s" " use-background frame-now loop ;
change-often pages-free value free-before change-often
T{ free-before pages-free - 20 < -> true }T
\ Only the process of the desktop gets it.
: in-another ( xt -- ) process { xt new } 0 0 xt new ['] in-process catch new end-process throw ;
: takes-background ( -- ) background-state 2drop drop ;
' takes-background in-another
\ expect: error: only the desktop can do this
end-desktop-process false canvas page  12 to frame-patience-ms

\ The pictures of the system need no disk and no folder, unless there is a file of that name on the main disk.
background yuefi.jpg
T{ s" UEFI-OS:backgrounds/yuefi.jpg" named? background-pixels 0<> -> true true }T
background nothing.jpg
\ expect: error: there is no file of that name

\ The name is saved with the other settings, and read at the next start.
: in-file? ( text length -- flag ) settings-name read-file { wanted size text length } false length size - 1+ 0 max 0 ?do text i + size wanted size text= or loop text length free-file ;
s" UEFI-OS:backgrounds/yuefi.jpg" use-background save-settings
T{ settings-state not-saved = s" system-background=backgrounds/yuefi.jpg" in-file? -> false true }T
T{ 0 background-name c! read-settings s" UEFI-OS:backgrounds/yuefi.jpg" named? -> true }T
\ Only pictures of the system are saved without the disk.
s" shared:images/colours.png" use-background save-settings
T{ s" background=shared:images/colours.png" in-file? 0 background-name c! read-settings s" shared:images/colours.png" named? -> true true }T
s" " use-background save-settings
T{ s" background=" in-file? read-settings s" " named? -> false true }T

\ A name cannot add a line of its own.
create two-lines char a c, 10 c, char b c,
two-lines 3 use-background
\ expect: error: a name has no such characters

\ The menu of the settings program has every picture of the system, with a readable name, and each can be shown.
find-pictures
T{ picture-count 11 > s" UEFI-OS:backgrounds/mountain-lake.jpg" title-of s" Mountain lake" text= -> true true }T
\ An image that is not from there gets a line of its own.
T{ current-picture line-count picture-count - s" shared:images/two.png" use-background current-picture picture-count - line-count picture-count - current-picture picture-line s" Two" text= -> 0 1 1 2 true }T
T{ 1 use-line current-picture 0 use-line current-picture -> 1 0 }T
T{ s" a.b.png" title-of s" A.b" text= s" x" title-of s" X" text= s" " title-of nip -> true true 0 }T
: shows-all? true picture-count 0 ?do i path-of use-background make-background background-pixels 0<> and loop ;
T{ shows-all? s" " use-background background-pixels -> true 0 }T
as-before to settings-state
