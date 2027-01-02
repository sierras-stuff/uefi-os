\ The command BACKGROUND, which shows an image behind the windows. The system uses it as well, after the start and when the
\ scale of the screen has changed (kernel/gui/background.fs).

default-words image-words binary-words internals
part background-words

\ The image covers the whole screen. What is too wide or too high is cut off, as much on one side as on the other.
: step-to-cover { width height -- step }
  width same-size * screen-width /  height same-size * screen-height /  min 1 max ;
: too-much ( n step size -- n ) >r scaled r> - 2/ 0 max ;
: covering { pixels width height | step address -- address }
  width height step-to-cover to step
  screen-width screen-height * 4 * bytes>pages pages to address  address 0= abort" there is not enough memory"
  pixels width height step  width step screen-width too-much  height step screen-height too-much
  address screen-width screen-height scale-image  address ;
: show-background { name length | pixels width height -- }
  length 0= if s" " use-background exit then
  name length read-file decode-image to height to width to pixels
  pixels 0= if true abort" this file is not an image that can be shown" then
  pixels width height covering  screen-width screen-height name length give-background ;

export show-background
