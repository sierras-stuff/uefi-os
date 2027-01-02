\ The picture behind the windows. The system does not know the formats of images, so an application with the line
\ "job: background" reads the file, and returns the pixels in the size of the screen. The process of the desktop has a copy of
\ them and draws it (user/desktop/background.fs). The name of the file is one of the settings (kernel/ui/settings.fs).

0 value background-pixels  0 value background-wide  0 value background-high     \ the pixels, or 0
0 value background-change                \ another number for each picture
0 value asked-wide  0 value asked-high   \ the size of the screen that the application was last asked for, or 0
: background-bytes ( -- n ) background-wide background-high * 4 * ;
: drop-background ( -- )
  background-pixels if background-pixels background-bytes free-file then
  0 to background-pixels  0 to background-wide  0 to background-high  1 +to background-change  frame-soon ;

\ A name with a line end could add other settings to the file.
: check-file-name ( name length -- name length )
  dup max-path > abort" that name is too long"
  2dup bounds ?do i c@ bl < abort" a name has no such characters" loop ;
\ The old picture stays until the next one is there. An empty name is for none.
: use-background ( name length -- )
  alone check-file-name
  2dup background-name count text= 0= if not-saved to settings-state then
  background-name place-text  0 to asked-wide
  background-name c@ 0= if drop-background then ;
: use-background-for ( name length -- ) borrow use-background ;
2 0 ' use-background-for service-by use-background
: background-file ( -- name length ) background-name count ;
: background-file-for ( -- name length ) background-file answer ;
0 2 ' background-file-for service-by background-file

\ If the scale has changed in the meantime, the application is asked again.
: fits-screen? ( width height -- flag ) screen-height = swap screen-width = and ;
: give-background ( pixels width height name length -- ) true abort" only an application can do this" ;
: give-background-for ( pixels width height name length -- )
  alone { pixels width height name length }
  name length borrow use-background
  width height fits-screen? 0= if exit then
  pixels width height * 4 * caller from-process drop  drop-background to background-pixels
  width to background-wide  height to background-high  width to asked-wide  height to asked-high ;
5 0 ' give-background-for service-by give-background

\ ---- How the image is placed, and the plain colour, which is also around an image that does not cover the whole screen

0 value placing-choice  0 value desktop-choice
: place-again ( -- ) 0 to asked-wide ;
: use-desktop-colour ( -- )
  desktop-choice case
    0 of $20303c endof  1 of $000000 endof  2 of $4a5056 endof  3 of $1f3f66 endof  4 of $234a3a endof  5 of $3a2c55 endof
    $b8a78a swap
  endcase to desktop-colour  place-again ;
' placing-choice ' place-again option: placing fill fit stretch centre tile
' desktop-choice ' use-desktop-colour option: desktop slate black grey blue green purple sand
publish placing-choice  publish desktop-choice
' read-settings catch drop

\ ---- Running the application: when the desktop appears for the first time, and when the scale has changed

: background-due? ( -- flag )
  background-name c@ 0<> background-program 0<> and if asked-wide asked-high fits-screen? 0= else false then ;
: make-background ( -- )
  screen-width to asked-wide  screen-height to asked-high
  background-file background-program ['] run-with-file catch dup if drop-background then  throw ;
: check-background ( -- ) alone background-due? busy? 0= and if ['] make-background job ! then ;

export use-background background-file give-background
